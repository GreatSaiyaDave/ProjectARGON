using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using WRLDZ.Core;
using WRLDZ.Data;
using WRLDZ.UI.Eldritch;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q2 (owner, 2026-11-01): "There are backpack models I downloaded from Meshy, pick the basic brown one. The inventory
    /// menu should open when the users tap on an icon version of the back[pack]. An animation should start having the
    /// backpack open and the screen zooms in revealing the interior as a 3D grid for the players inventory."
    /// <para>
    /// The pack is the owner's Meshy "Wanderer's Pack" as it is (its faces, UVs and base colour; only its top flap is cut
    /// free on one plane so it can hinge open, and the cut is lined dark: <see cref="PackMesh"/>). It rises, its flap swings
    /// open, the camera turns down into its mouth and dives in; out of the dark comes the case: the backpack's real grid
    /// (<see cref="BackpackState"/>: width × height cells) laid in leather with stitched dividers, the sleeve boxes,
    /// binders and soul cards on their cells (<see cref="BagModels"/>), the play deck boxes standing in the outfit's
    /// pockets on the right, the Artifact Deck Box on the left. Tap a thing to read it; MANAGE opens the inventory ledger
    /// (InventoryScreen, every action of today); CLOSE plays it all back out.
    /// </para>
    /// Drawn by its own camera (layer <see cref="Layer"/>, far from the scene) into a RenderTexture on its own canvas.
    /// <see cref="ClockOverride"/> holds the timeline for captures.
    /// </summary>
    public sealed class BagStage : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler
    {
        public const int Layer = 25;
        public const string PackPath = MenuV6Art.Root + "Bag/pack_v2";   // the flap re-cut (q2b)
        public const string AlbedoPath = MenuV6Art.Root + "Bag/pack_albedo";
        public const string IconPath = MenuV6Art.Root + "Bag/bag_icon";
        public const int SortOrder = 85;

        // the timeline (s)
        public const float RiseEnd = .45f, FlapEnd = 1.25f, TurnStart = .8f, DiveStart = 1.35f, Inside = 2.0f, InsideSettled = 2.8f;
        public const float CloseOut = .3f, CloseFlap = .9f, CloseSink = 1.4f, CloseEnd = 1.7f;

        // the pack's mouth (Unity frame of the bake: the cut plane's middle and its normal, up and toward the front)
        static readonly Vector3 MouthLocal = new(0f, .56f, -.16f);
        static readonly Vector3 MouthNormal = new Vector3(0f, .977f, -.212f).normalized;

        sealed class Thing
        {
            public string Title, Line, Kind;
            public int DeckIndex = -1;
            public Renderer R;
            public MaterialPropertyBlock B;
            public Text Label;
            public Vector3 LabelAt;
            public float Hover;
            public Vector3 Base;
        }

        /// <summary>Tests / captures: the timeline's time (s since open; after a close: <see cref="CloseClock"/>).</summary>
        [NonSerialized] public float? ClockOverride;

        public bool Closing { get; private set; }
        public bool OwnerPack { get; private set; }
        public int ThingCount => _things.Count;
        public Vector2Int Grid { get; private set; }
        public RenderTexture Texture => _rt;

        Action _manage, _openDecks, _closed;
        RectTransform _canvas;
        RawImage _view;
        Image _dim;
        Camera _cam;
        RenderTexture _rt;
        Transform _root, _pack, _lidPivot, _interior;
        Material _prop, _gold, _viewMat;
        Texture2D _kraft;
        PackMesh _packMesh;
        readonly List<Mesh> _meshes = new();
        readonly List<Material> _mats = new();
        readonly List<Thing> _things = new();
        readonly List<Renderer> _packRenderers = new();
        readonly List<Renderer> _insideRenderers = new();
        float _t0, _c0;
        bool _ready;
        Thing _hover, _selected;
        GameObject _ui;
        Text _detail, _detailLine;
        ArcaneButton _detailGo;
        Vector3 _insideCam, _insideLook;
        static readonly int FadeId = Shader.PropertyToID("_Fade"), HoverId = Shader.PropertyToID("_Hover"),
            DimId = Shader.PropertyToID("_Dim"), ColorId = Shader.PropertyToID("_Color");

        /// <summary>Is the 3D bag possible here (play mode, its shaders)?</summary>
        public static bool Available => Application.isPlaying && CosmosShaders.Get("WRLDZ/MenuPropLit") != null &&
                                        CosmosShaders.Get(PuzzleRig.ViewShader) != null;

        /// <summary>Open the bag. <paramref name="manage"/>: the inventory ledger; <paramref name="openDecks"/>: the deck
        /// screen (a deck box's OPEN DECK); <paramref name="closed"/>: after CLOSE has played out.</summary>
        public static BagStage Open(Action manage, Action openDecks, Action closed)
        {
            if (!Available) return null;
            UiFoundation.EnsureEventSystem();
            var canvas = WrldzTheme.Canvas("BagCanvas", SortOrder, aspect: true);
            var go = new GameObject("BagView", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(canvas, false);
            var stage = go.AddComponent<BagStage>();
            stage._canvas = canvas;
            stage._manage = manage;
            stage._openDecks = openDecks;
            stage._closed = closed;
            try
            {
                stage.Build();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] the 3D bag failed to build: " + ex);
                Destroy(canvas.gameObject);
                return null;
            }

            return stage;
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            var dimGo = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(_canvas, false);
            dimGo.transform.SetSiblingIndex(0);
            UiTheme.Stretch(dimGo.GetComponent<RectTransform>());
            _dim = dimGo.GetComponent<Image>();
            _dim.sprite = UiFoundation.WhiteSprite();
            _dim.color = new Color(0f, 0f, 0f, 0f);
            _dim.raycastTarget = true;   // the menu under it takes no taps while the bag is open

            _view = GetComponent<RawImage>();
            UiTheme.Stretch(_view.rectTransform);
            _viewMat = CosmosShaders.Make(CosmosShaders.Get(PuzzleRig.ViewShader), "BagView");
            _view.material = _viewMat;
            _view.raycastTarget = true;

            _prop = CosmosShaders.Make(CosmosShaders.Get("WRLDZ/MenuPropLit"), "BagProps");
            var goldShader = CosmosShaders.Get(PuzzleRig.GoldShader);
            _gold = goldShader != null ? CosmosShaders.Make(goldShader, "BagGold") : null;
            _kraft = BagModels.KraftTexture();

            _root = new GameObject("WRLDZ_BagRig3D").transform;
            _root.gameObject.hideFlags = HideFlags.DontSave;
            _root.position = new Vector3(600f, -400f, 0f);

            var camGo = new GameObject("BagCam", typeof(Camera));
            camGo.layer = Layer;
            camGo.transform.SetParent(_root, false);
            _cam = camGo.GetComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.fieldOfView = 30f;
            _cam.nearClipPlane = .02f;
            _cam.farClipPlane = 80f;
            _cam.cullingMask = 1 << Layer;
            _cam.depth = -44;
            _cam.allowHDR = false;
            _cam.allowMSAA = true;
            EnsureTexture();

            BuildPack();
            BuildInside();
            BuildUi();
            _t0 = Time.unscaledTime;
            Apply(0f);
            _view.enabled = false;   // until the passes are compiled (Update)
        }

        int _sw, _sh;   // the screen size the texture was made for

        void EnsureTexture()
        {
            _sw = Screen.width;
            _sh = Screen.height;
            float sw = Mathf.Max(1, _sw), sh = Mathf.Max(1, _sh);
            var k = Mathf.Min(1f, Mathf.Min(3840f / sw, 2400f / sh));   // one factor: the screen's aspect is kept
            var w = Mathf.Max(64, Mathf.RoundToInt(sw * k));
            var h = Mathf.Max(64, Mathf.RoundToInt(sh * k));
            if (_rt != null && _rt.width == w && _rt.height == h) return;
            var old = _rt;
            _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
            {
                name = "BagRT", antiAliasing = Application.isMobilePlatform ? 2 : 4, hideFlags = HideFlags.DontSave
            };
            _rt.Create();
            _cam.targetTexture = _rt;
            _cam.aspect = w / (float)h;
            _view.texture = _rt;
            if (old != null)
            {
                old.Release();
                Destroy(old);
            }
        }

        Renderer Add(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale,
            List<Renderer> into)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = Layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            into?.Add(mr);
            return mr;
        }

        void BuildPack()
        {
            _pack = new GameObject("Pack").transform;
            _pack.SetParent(_root, false);
            _pack.gameObject.layer = Layer;
            var data = Resources.Load<TextAsset>(PackPath);
            var albedo = Resources.Load<Texture2D>(AlbedoPath);
            _packMesh = data != null ? PackMesh.Load(data.bytes, albedo) : null;
            OwnerPack = _packMesh != null;
            var mat = _prop;
            if (OwnerPack)
            {
                _meshes.Add(_packMesh.Body);
                if (_packMesh.Lid != null) _meshes.Add(_packMesh.Lid);
                if (albedo != null)
                {
                    mat = new Material(_prop) { name = "BagPack", hideFlags = HideFlags.HideAndDontSave };
                    mat.SetTexture("_MainTex", albedo);
                    _mats.Add(mat);
                }

                Add(_pack, "Body", _packMesh.Body, mat, Vector3.zero, Quaternion.identity, Vector3.one, _packRenderers);
                _lidPivot = new GameObject("FlapHinge").transform;
                _lidPivot.SetParent(_pack, false);
                _lidPivot.localPosition = _packMesh.Hinge;
                if (_packMesh.Lid != null)
                    Add(_lidPivot, "Flap", _packMesh.Lid, mat, -_packMesh.Hinge, Quaternion.identity, Vector3.one, _packRenderers);
            }
            else
            {
                // no baked pack (a clone without the art): a plain leather pack of boxes, the flap on its hinge
                var b = new BagModels.Builder();
                b.Box(new Vector3(0f, -.15f, 0f), new Vector3(1.5f, 1.5f, .9f), new Color(.45f, .30f, .18f));
                b.Box(new Vector3(0f, -.55f, -.5f), new Vector3(1.1f, .6f, .2f), new Color(.40f, .26f, .15f));
                var body = b.Build("PackPlain");
                _meshes.Add(body);
                Add(_pack, "Body", body, _prop, Vector3.zero, Quaternion.identity, Vector3.one, _packRenderers);
                var hinge = new Vector3(0f, .6f, .45f);
                _lidPivot = new GameObject("FlapHinge").transform;
                _lidPivot.SetParent(_pack, false);
                _lidPivot.localPosition = hinge;
                var l = new BagModels.Builder();
                l.Box(new Vector3(0f, .7f, -.02f) - hinge, new Vector3(1.55f, .22f, .98f), new Color(.38f, .24f, .14f));
                var lid = l.Build("PackPlainFlap");
                _meshes.Add(lid);
                Add(_lidPivot, "Flap", lid, _prop, Vector3.zero, Quaternion.identity, Vector3.one, _packRenderers);
            }
        }

        static Vector2Int FootprintOf(BackpackItem it) => new(Mathf.Max(1, it.gridW), Mathf.Max(1, it.gridH));

        void BuildInside()
        {
            _interior = new GameObject("Inside").transform;
            _interior.SetParent(_root, false);
            _interior.localPosition = new Vector3(0f, -60f, 0f);

            var acc = AppSession.Ensure().Account;
            PlayerInventory inv = null;
            if (acc != null)
            {
                acc.EnsureInventory();
                inv = acc.inventory;
            }

            if (inv != null)
            {
                inv.EnsureValid();
                inv.SyncBackpackOccupancy();
            }

            var pack = inv != null ? inv.backpack : null;
            var W = pack != null ? Mathf.Max(1, pack.width) : 6;
            var H = pack != null ? Mathf.Max(1, pack.height) : 5;
            Grid = new Vector2Int(W, H);

            // the case: leather floor, lined walls, a recessed cell per square, stitched dividers
            var b = new BagModels.Builder();
            b.Box(new Vector3(0f, -.06f, 0f), new Vector3(W + .7f, .12f, H + .7f), BagModels.Leather);
            // the bag's own walls rise round the case (the back one tallest), so the view is inside the pack
            b.Box(new Vector3(0f, 1.25f, H * .5f + .3f), new Vector3(W + 6.5f, 2.7f, .1f), BagModels.LeatherDark);
            b.Box(new Vector3(-W * .5f - .3f, .35f, 0f), new Vector3(.1f, .9f, H + .7f), BagModels.LeatherDark);
            b.Box(new Vector3(W * .5f + .3f, .35f, 0f), new Vector3(.1f, .9f, H + .7f), BagModels.LeatherDark);
            b.Box(new Vector3(-W * .5f - 3.2f, .9f, 0f), new Vector3(.1f, 2.0f, H + .7f), BagModels.LeatherDark);
            b.Box(new Vector3(W * .5f + 3.2f, .9f, 0f), new Vector3(.1f, 2.0f, H + .7f), BagModels.LeatherDark);
            b.Box(new Vector3(0f, -.08f, 0f), new Vector3(W + 6.5f, .1f, H + 1.2f), BagModels.LeatherDark);
            b.Box(new Vector3(0f, .12f, -H * .5f - .3f), new Vector3(W + .7f, .36f, .1f), BagModels.LeatherDark);
            for (var x = 0; x < W; x++)
            for (var y = 0; y < H; y++)
                b.Box(Cell(x, y, W, H) + new Vector3(0f, .004f, 0f), new Vector3(.9f, .008f, .9f),
                    Color.Lerp(BagModels.LeatherDark, BagModels.Leather, .35f));
            for (var x = 0; x <= W; x++)
                b.Box(new Vector3(x - W * .5f, .02f, 0f), new Vector3(.035f, .03f, H), BagModels.Stitch);
            for (var y = 0; y <= H; y++)
                b.Box(new Vector3(0f, .02f, H * .5f - y), new Vector3(W, .03f, .035f), BagModels.Stitch);
            var caseMesh = b.Build("BagCase");
            _meshes.Add(caseMesh);
            Add(_interior, "Case", caseMesh, _prop, Vector3.zero, Quaternion.identity, Vector3.one, _insideRenderers);

            var kraftMat = new Material(_prop) { name = "BagKraft", hideFlags = HideFlags.HideAndDontSave };
            kraftMat.SetTexture("_MainTex", _kraft);
            _mats.Add(kraftMat);

            // the case's contents, on their cells
            if (pack != null && pack.items != null)
                foreach (var it in pack.items)
                {
                    if (it == null) continue;
                    var fp = FootprintOf(it);
                    var centre = Cell(it.gridX, it.gridY, W, H) + new Vector3((fp.x - 1) * .5f, 0f, -(fp.y - 1) * .5f);
                    switch (it.Kind)
                    {
                        case BackpackItemKind.StorageBox:
                        {
                            var box = inv.storageBoxes != null && it.refIndex >= 0 && it.refIndex < inv.storageBoxes.Length
                                ? inv.storageBoxes[it.refIndex] : null;
                            var m = BagModels.SleeveBox(fp, out var size);
                            _meshes.Add(m);
                            var r = Add(_interior, "SleeveBox", m, kraftMat, centre, Quaternion.identity, Vector3.one, _insideRenderers);
                            var used = box != null ? box.UsedSlots() : 0;
                            var cap = box == null ? "" : box.infinite ? "∞" : box.capacity.ToString("N0");
                            AddThing(r, box != null ? box.name : "Sleeve box", "cardboard sleeve box · " + used.ToString("N0") +
                                                                              (cap.Length > 0 ? " / " + cap : "") + " cards", "box", centre + Vector3.up * (size.y + .25f));
                            break;
                        }
                        case BackpackItemKind.Binder:
                        {
                            var m = BagModels.Binder(fp, out var size);
                            _meshes.Add(m);
                            var r = Add(_interior, "Binder", m, _prop, centre, Quaternion.identity, Vector3.one, _insideRenderers);
                            var bd = inv.binders != null && it.refIndex >= 0 && it.refIndex < inv.binders.Length ? inv.binders[it.refIndex] : null;
                            AddThing(r, bd != null && !string.IsNullOrEmpty(bd.name) ? bd.name : "Card binder",
                                bd != null ? bd.UsedSlots() + " cards" : "", "binder", centre + Vector3.up * (size.y + .25f));
                            break;
                        }
                        case BackpackItemKind.SoulCard:
                        {
                            var m = BagModels.SoulCard(out var size);
                            _meshes.Add(m);
                            var r = Add(_interior, "SoulCard", m, _prop, centre, Quaternion.Euler(0f, 8f, 0f), Vector3.one, _insideRenderers);
                            AddThing(r, string.IsNullOrEmpty(it.label) ? "Soul card" : it.label, "a soul card · timed copy", "soul",
                                centre + Vector3.up * .3f);
                            break;
                        }
                    }
                }

            // the outfit's pockets on the right: the play deck boxes it carries
            var pocketCount = inv != null && inv.pockets != null ? Mathf.Clamp(inv.pockets.pocketCount, 1, 6) : 1;
            var px = W * .5f + 1.45f;
            for (var p = 0; p < pocketCount; p++)
            {
                var z = (pocketCount - 1) * .7f - p * 1.4f;
                var pb = new BagModels.Builder();
                pb.Box(new Vector3(0f, .05f, 0f), new Vector3(1.05f, .1f, 1.2f), BagModels.Leather);
                pb.Box(new Vector3(0f, .3f, -.62f), new Vector3(1.05f, .6f, .06f), BagModels.LeatherDark);
                var pm = pb.Build("Pocket");
                _meshes.Add(pm);
                Add(_interior, "Pocket" + p, pm, _prop, new Vector3(px, 0f, z), Quaternion.identity, Vector3.one, _insideRenderers);
                var di = inv != null && inv.pockets != null && inv.pockets.pocketDeckBoxIndex != null &&
                         p < inv.pockets.pocketDeckBoxIndex.Length ? inv.pockets.pocketDeckBoxIndex[p] : -1;
                if (inv == null || inv.deckBoxes == null || di < 0 || di >= inv.deckBoxes.Length || inv.deckBoxes[di] == null) continue;
                var deck = inv.deckBoxes[di];
                var dm = BagModels.DeckBox(BagModels.DeckColor(deck.iconId, di), out var ds);
                _meshes.Add(dm);
                var at = new Vector3(px, .1f, z + .05f);
                var dr = Add(_interior, "DeckBox" + p, dm, _prop, at, Quaternion.Euler(0f, -12f, 0f), Vector3.one, _insideRenderers);
                var cards = (deck.main != null ? deck.main.Length : 0) + (deck.extra != null ? deck.extra.Length : 0);
                var t = AddThing(dr, inv.DeckBoxDisplayName(di), "deck box · " + cards + " cards · pocket " + (p + 1), "deck",
                    at + Vector3.up * (ds.y + .25f));
                t.DeckIndex = di;
            }

            // the endless Artifact Deck Box, on you (left): only when owned, as the ledger shows it
            var abox = inv != null ? inv.artifactDeckBox : null;
            if (abox != null && abox.owned)
            {
                var am = BagModels.ArtifactBox(out var asz);
                _meshes.Add(am);
                var aAt = new Vector3(-W * .5f - 1.45f, 0f, 0f);
                var ar = Add(_interior, "ArtifactBox", am, _gold != null ? _gold : _prop, aAt, Quaternion.Euler(0f, 14f, 0f),
                    Vector3.one, _insideRenderers);
                var arts = abox.instances != null ? abox.instances.Length : 0;   // as InventoryService counts them
                AddThing(ar, "Artifact Deck Box", "endless · " + arts + " artifact cards · on you", "artifact",
                    aAt + Vector3.up * (asz.y + .3f));
            }

            // the view down into the case: everything (the case, the pockets, the box) in frame
            var span = W + 4.6f;
            var depth = H + 1.4f;
            var vf = _cam.fieldOfView * Mathf.Deg2Rad * .5f;
            var hf = Mathf.Atan(Mathf.Tan(vf) * Mathf.Max(.3f, _cam.aspect));
            var d = Mathf.Max(span * .5f / Mathf.Tan(hf), depth * .62f / Mathf.Tan(vf)) * 1.08f;
            const float pitch = 54f * Mathf.Deg2Rad;
            _insideLook = _interior.localPosition + new Vector3(0f, 0f, -.25f);
            _insideCam = _insideLook + new Vector3(0f, Mathf.Sin(pitch) * d, -Mathf.Cos(pitch) * d);
        }

        static Vector3 Cell(int x, int y, int W, int H) => new(x + .5f - W * .5f, 0f, H * .5f - (y + .5f));

        Thing AddThing(Renderer r, string title, string line, string kind, Vector3 labelAt)
        {
            var t = new Thing { R = r, B = new MaterialPropertyBlock(), Title = title, Line = line, Kind = kind, LabelAt = labelAt,
                Base = r != null ? r.transform.localPosition : Vector3.zero };
            _things.Add(t);
            return t;
        }

        void BuildUi()
        {
            _ui = new GameObject("BagUi", typeof(RectTransform));
            _ui.transform.SetParent(_canvas, false);
            UiTheme.Stretch(_ui.GetComponent<RectTransform>());
            var cg = _ui.AddComponent<CanvasGroup>();
            cg.alpha = 0f;

            var head = GoTheme.Label(_ui.transform, "BagTitle", "BAG", 34, WrldzAnimePalette.GoldLit, TextAnchor.MiddleLeft);
            GoTheme.Place(head.rectTransform, .04f, .9f, .5f, .97f);
            var sub = GoTheme.Label(_ui.transform, "BagSub", "the case · " + Grid.x + " × " + Grid.y + " · tap a thing to read it",
                16, WrldzAnimePalette.Calc, TextAnchor.MiddleLeft, bold: false);
            GoTheme.Place(sub.rectTransform, .04f, .86f, .6f, .9f);

            var close = ArcaneButton.Create(_ui.transform, "CLOSE", Close, EldritchTier.Tertiary, null, null, 20, false, false, quiet: true);
            close.name = "BagClose";
            GoTheme.Place(close.Rect, .84f, .9f, .97f, .97f);
            var manage = ArcaneButton.Create(_ui.transform, "MANAGE", () =>
            {
                FreeUiKit.PlaySelect();
                _manage?.Invoke();
            }, EldritchTier.Secondary, "the ledger", null, 20, false, false, quiet: true);
            manage.name = "BagManage";
            GoTheme.Place(manage.Rect, .80f, .03f, .97f, .11f);

            var plate = GlassPlate.At(_ui.GetComponent<RectTransform>(), "BagDetail", new Rect(0f, 0f, 1f, 1f), new Rect(0f, 0f, 1f, 1f));
            GoTheme.Place(plate.rectTransform, .25f, .03f, .75f, .13f);
            _detail = GoTheme.Label(plate.transform, "DetailTitle", "", 22, WrldzAnimePalette.Gyp, TextAnchor.MiddleLeft);
            GoTheme.Place(_detail.rectTransform, .04f, .5f, .7f, .95f);
            _detailLine = GoTheme.Label(plate.transform, "DetailLine", "", 15, WrldzAnimePalette.Calc, TextAnchor.MiddleLeft, bold: false);
            GoTheme.Place(_detailLine.rectTransform, .04f, .06f, .96f, .5f);
            _detailGo = ArcaneButton.Create(plate.transform, "DECK BOXES", () =>
            {
                FreeUiKit.PlaySelect();
                _openDecks?.Invoke();
            }, EldritchTier.Primary, null, null, 18, false, false, quiet: true);
            _detailGo.name = "BagDeckBoxes";   // the deck screen (its deck boxes; the active deck opens first)
            GoTheme.Place(_detailGo.Rect, .72f, .52f, .97f, .94f);
            _detailGo.gameObject.SetActive(false);
            plate.gameObject.SetActive(false);

            foreach (var t in _things)
            {
                // on the 3D view itself (it covers the screen), placed from the camera each frame
                var l = GoTheme.Label(_view.transform, "Label_" + t.Kind, t.Title, 17, WrldzAnimePalette.Gyp);
                l.rectTransform.anchorMin = l.rectTransform.anchorMax = new Vector2(.5f, .5f);
                l.rectTransform.sizeDelta = LabelFit.Size;
                // Q2c: a line taller than its box is dropped by Truncate (the q2b capture: active, placed, alpha 1, not drawn)
                l.verticalOverflow = VerticalWrapMode.Overflow;
                l.raycastTarget = false;
                var sh = l.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, .85f);
                sh.effectDistance = new Vector2(1.5f, -1.5f);
                t.Label = l;
            }
        }

        // ------------------------------------------------------------------ the timeline

        float Now => ClockOverride ?? (Time.unscaledTime - (Closing ? _c0 : _t0));

        /// <summary>CLOSE: the case goes dark, the camera backs out of the mouth, the flap shuts, the pack sinks.</summary>
        public void Close()
        {
            if (Closing) return;
            FreeUiKit.PlayClick();
            var reached = Mathf.Clamp(Now, 0f, InsideSettled);   // how far the opening got (read before Closing flips the clock)
            Closing = true;
            // the played-back timeline starts where the opening stopped (a back press mid-rise does not jump inside)
            float lo = 0f, hi = CloseEnd;
            for (var i = 0; i < 24; i++)
            {
                var mid = (lo + hi) * .5f;
                if (CloseOpen(mid) > reached) lo = mid;
                else hi = mid;
            }

            _c0 = Time.unscaledTime - lo;
            Select(null);
        }

        /// <summary>A closing time mapped onto the opening timeline, played back (monotonic: InsideSettled to 0).</summary>
        static float CloseOpen(float t)
        {
            if (t < CloseOut) return Mathf.Lerp(InsideSettled, Inside, S(t / CloseOut));
            if (t < CloseFlap) return Mathf.Lerp(Inside, DiveStart, S((t - CloseOut) / (CloseFlap - CloseOut)));
            if (t < CloseSink) return Mathf.Lerp(DiveStart, RiseEnd, S((t - CloseFlap) / (CloseSink - CloseFlap)));
            return Mathf.Lerp(RiseEnd, 0f, S((t - CloseSink) / (CloseEnd - CloseSink)));
        }

        static float S(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        static float Ease(float x)
        {
            x = Mathf.Clamp01(x);
            return x < .5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * .5f;
        }

        static float OutBack(float x)
        {
            x = Mathf.Clamp01(x);
            const float c1 = 1.4f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        void Update()
        {
            if (_cam == null) return;
            if (Screen.width != _sw || Screen.height != _sh) EnsureTexture();
            if (!_ready)
            {
                // the Editor: nothing drawn (no async-compile placeholder) until the bag's passes are compiled, and the rise
                // waits for them (P7 rule; a player is always ready)
                _ready = CosmosShaders.PassesReady(_prop, 2) && (_gold == null || CosmosShaders.PassesReady(_gold, 2)) &&
                         CosmosShaders.PassesReady(_viewMat, 1);
                _view.enabled = _ready;
                if (!_ready && !Closing) _t0 = Time.unscaledTime;
            }
            var t = Now;
            Apply(t);
            if (Closing && t >= CloseEnd && ClockOverride == null)
            {
                var cb = _closed;
                _closed = null;
                Destroy(_canvas.gameObject);
                cb?.Invoke();
            }
        }

        /// <summary>The whole pose at time <paramref name="t"/> (opening: since open; closing: since CLOSE).</summary>
        void Apply(float t)
        {
            // map a closing time onto the opening timeline, played back
            float open = t;
            var dimA = .62f;
            if (Closing)
            {
                open = CloseOpen(t);
                if (t >= CloseSink) dimA *= 1f - S((t - CloseSink) / (CloseEnd - CloseSink));
            }
            else dimA *= S(t / .35f);

            var inside = open >= Inside;
            dimA = Mathf.Lerp(dimA, .94f, S((open - (Inside - .35f)) / .35f));   // diving in, the world goes away (and comes back on the way out)
            _dim.color = new Color(0f, 0f, 0f, dimA);
            _pack.gameObject.SetActive(!inside);
            _interior.gameObject.SetActive(inside);

            if (!inside)
            {
                var rise = OutBack(open / RiseEnd);
                _pack.localPosition = new Vector3(0f, Mathf.Lerp(-2.4f, 0f, rise), 0f);
                _pack.localRotation = Quaternion.Euler(0f, Mathf.Lerp(34f, 14f, S(open / RiseEnd)) - 14f * S((open - RiseEnd) / .8f), 0f);
                _pack.localScale = Vector3.one * Mathf.Lerp(.8f, 1f, S(open / RiseEnd));
                var flap = OutBack((open - RiseEnd) / (FlapEnd - RiseEnd));
                if (_lidPivot != null) _lidPivot.localRotation = Quaternion.Euler(125f * Mathf.Clamp(flap, 0f, 1.1f), 0f, 0f);

                var look0 = new Vector3(0f, .1f, 0f);
                var cam0 = new Vector3(0f, .5f, -6.6f);
                var mouth = _pack.localPosition + _pack.localRotation * Vector3.Scale(MouthLocal, _pack.localScale);
                var nrm = _pack.localRotation * MouthNormal;
                var cam1 = mouth + nrm * 3.4f;
                var turn = Ease((open - TurnStart) / (DiveStart + .1f - TurnStart));
                var dive = Mathf.Pow(Mathf.Clamp01((open - DiveStart) / (Inside - DiveStart)), 1.8f);
                var cam = Vector3.Lerp(Vector3.Lerp(cam0, cam1, turn), mouth - nrm * .25f, dive);
                var look = Vector3.Lerp(look0, mouth, turn);
                _cam.transform.localPosition = cam;
                _cam.transform.localRotation = Quaternion.LookRotation((look - cam).sqrMagnitude > 1e-6f ? look - cam : -nrm, Vector3.up);
                _cam.fieldOfView = Mathf.Lerp(30f, 18f, dive);
                var fade = S((open - (Inside - .32f)) / .3f);
                foreach (var r in _packRenderers) Fade(r, fade);
            }
            else
            {
                var k = S((open - Inside) / (InsideSettled - Inside));
                var cam = Vector3.Lerp(_insideLook + (_insideCam - _insideLook) * .72f, _insideCam, Ease((open - Inside) / .9f));
                _cam.transform.localPosition = cam;
                _cam.transform.localRotation = Quaternion.LookRotation(_insideLook - cam, Vector3.up);
                _cam.fieldOfView = 30f;
                var fade = 1f - k;
                foreach (var r in _insideRenderers) Fade(r, fade);
            }

            var showUi = inside && !Closing ? S((open - Inside - .3f) / .4f) : 0f;
            if (_ui != null && _ui.TryGetComponent<CanvasGroup>(out var cg))
            {
                cg.alpha = showUi;
                cg.blocksRaycasts = showUi > .5f;
            }

            foreach (var th in _things)
            {
                var target = th == _selected ? 1f : th == _hover ? .6f : 0f;
                th.Hover += (target - th.Hover) * (1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f));
                if (th.R != null)
                {
                    th.R.GetPropertyBlock(th.B);
                    th.B.SetFloat(HoverId, th.Hover);
                    th.R.SetPropertyBlock(th.B);
                    th.R.transform.localPosition = th.Base + Vector3.up * (.22f * th.Hover);   // a picked thing lifts
                }

                if (th.Label == null) continue;
                th.Label.gameObject.SetActive(inside && showUi > 0f);
                if (!inside) continue;
                var wp = _interior.parent.TransformPoint(_interior.localPosition + th.LabelAt);
                var vp = _cam.WorldToViewportPoint(wp);
                var rect = _view.rectTransform.rect;
                th.Label.rectTransform.anchoredPosition = new Vector2((vp.x - .5f) * rect.width, (vp.y - .5f) * rect.height);
                var lc = th == _selected ? WrldzAnimePalette.GoldLit : WrldzAnimePalette.Gyp;
                th.Label.color = new Color(lc.r, lc.g, lc.b, showUi);
            }
        }

        static void Fade(Renderer r, float f)
        {
            if (r == null) return;
            var b = new MaterialPropertyBlock();
            r.GetPropertyBlock(b);
            b.SetFloat(FadeId, f);
            b.SetFloat(DimId, f);
            r.SetPropertyBlock(b);
        }

        // ------------------------------------------------------------------ taps

        Thing Pick(PointerEventData e)
        {
            if (_cam == null || _interior == null || !_interior.gameObject.activeSelf) return null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_view.rectTransform, e.position, e.pressEventCamera, out var lp))
                return null;
            var r = _view.rectTransform.rect;
            var vp = new Vector2((lp.x - r.xMin) / r.width, (lp.y - r.yMin) / r.height);
            var ray = _cam.ViewportPointToRay(new Vector3(vp.x, vp.y, 0f));
            Thing best = null;
            var bestD = float.MaxValue;
            foreach (var t in _things)
            {
                if (t.R == null) continue;
                var b = t.R.bounds;
                b.Expand(.15f);
                if (b.IntersectRay(ray, out var d) && d < bestD)
                {
                    bestD = d;
                    best = t;
                }
            }

            return best;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (Closing) return;
            var t = Pick(e);
            if (t != null) FreeUiKit.PlaySelect();
            Select(t);
        }

        public void OnPointerMove(PointerEventData e) => _hover = Closing ? null : Pick(e);

        public void OnPointerExit(PointerEventData e) => _hover = null;

        void Select(Thing t)
        {
            _selected = t;
            if (_detail == null) return;
            var plate = _detail.transform.parent.gameObject;
            plate.SetActive(t != null);
            if (t == null) return;
            _detail.text = t.Title;
            _detailLine.text = t.Line;
            _detailGo.gameObject.SetActive(t.Kind == "deck" && _openDecks != null);
        }

        /// <summary>Q2c: a bag label's box: tall enough for the font's whole line (Truncate drops a line that does not fit).</summary>
        public static class LabelFit
        {
            public static readonly Vector2 Size = new(320f, 52f);
        }

        /// <summary>Captures: the first labels' state (where they are, whether they draw).</summary>
        public string LabelReport() => LabelProbe.Report(this);

        /// <summary>Q2b: the labels' probe for the capture notes.</summary>
        public static class LabelProbe
        {
            public static string Report(BagStage s) => s == null ? "no bag" : s.Labels();
        }

        string Labels()
        {
            var sb = new System.Text.StringBuilder();
            var n = 0;
            foreach (var t in _things)
            {
                if (n++ >= 3) break;
                var l = t.Label;
                if (l == null)
                {
                    sb.Append(t.Kind + ": no label; ");
                    continue;
                }

                sb.Append(t.Kind + ": '" + l.text + "' active " + l.gameObject.activeInHierarchy + " at " + l.rectTransform.anchoredPosition +
                          " size " + l.rectTransform.rect.size + " a " + l.color.a.ToString("0.00") + " font " + (l.font != null) +
                          " cr " + l.canvasRenderer.GetAlpha().ToString("0.00") + "; ");
            }

            return sb.ToString();
        }

        /// <summary>Tests / captures: select the first thing of a kind ("box", "deck", "artifact", "binder", "soul"); any other
        /// kind clears the selection.</summary>
        public bool SelectKind(string kind)
        {
            foreach (var t in _things)
                if (t.Kind == kind)
                {
                    Select(t);
                    return true;
                }

            Select(null);   // no such thing: nothing selected
            return false;
        }

        void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
            foreach (var m in _meshes)
                if (m != null)
                    Destroy(m);
            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
            }

            foreach (var m in new[] { _prop, _gold, _viewMat })
                if (m != null)
                    Destroy(m);
            foreach (var m in _mats)
                if (m != null)
                    Destroy(m);
            if (_kraft != null) Destroy(_kraft);
        }
    }
}
