using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using WRLDZ.Core;
using WRLDZ.Data;
using WRLDZ.Presentation;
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
        public const string PackPath = MenuV6Art.Root + "Bag/pack_v3";   // Q5: split along its own seams (Tools/menu/bake_pack2.py)
        public const string PackPathQ2 = MenuV6Art.Root + "Bag/pack_v2";  // the q2b flap cut (a clone without pack_v3)
        public const string AlbedoPath = MenuV6Art.Root + "Bag/pack_albedo";
        public const string IconPath = MenuV6Art.Root + "Bag/bag_icon";
        public const int SortOrder = 85;

        // the timeline (s). Q5 (owner 2026-11-02: "increase the intricacies of the backpack opening animation and interaction
        // with the backpack overall to fit the model's design and pockets"): the pack rises and settles three-quarters, each
        // closure strap flicks out of its buckle (the right, then the left, a clink each), the rolled top swings back on its
        // fold with the straps riding on it, and the camera settles over the open mouth: the rim (RimAt). Q9l: the strap ends
        // stay on the pack (the 2026-11-12 bake keeps them on the body: under them the model had only cloth painted with the
        // strap's colours); the clinks stay, the lid's straps slide out as it swings. The bag waits there:
        // the case is a tap away (the dive, RimAt..Inside), and so is each pocket (its flap lifts, what it holds rises out).
        public const float RiseEnd = .45f, SettleEnd = .70f, StrapR0 = .70f, StrapL0 = .82f, StrapDur = .25f, FlapStart = 1.10f,
            FlapEnd = 1.85f, TurnStart = 1.45f, RimAt = 2.30f, DiveStart = RimAt, Inside = 3.0f, InsideSettled = 3.8f,
            PocketDur = .45f;

        // the pack's mouth (a q2 pack: the cut plane's middle and its normal; a q5 pack measures its own from the lid's base)
        static readonly Vector3 MouthLocalQ2 = new(0f, .56f, -.16f);
        static readonly Vector3 MouthNormal = new Vector3(0f, .977f, -.212f).normalized;
        Vector3 _mouthLocal = MouthLocalQ2;

        /// <summary>Q5: a pocket of the pack — its flap on its hinge, and what it holds (owner 2026-11-02: front-left the
        /// Artifact Deck Box, front-right the wallet, left side the unsecured cards, right side empty until tools exist).</summary>
        sealed class Pocket
        {
            public string Name, Title, Line;
            public Transform Hinge, Content;
            public Renderer Flap;
            public float Deg;
            public bool Open;
            public float T0 = -100f, From, FromEase;
            public Vector3 ContentRest, ContentUp, LabelAt;
            public Text Label;
            public RectTransform Chip;   // the wallet's currency strip
            public float Shown;
        }

        readonly List<Pocket> _pockets = new();
        Transform _strapL, _strapR;
        float _strapLDeg = 38f, _strapRDeg = 38f, _lidDeg = 118f;
        float _dive0 = -1f, _closeFrom, _closeDur = 1.7f, _lastM = -1f;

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

        /// <summary>Tests / captures: the master time (0..RimAt the opening, ..InsideSettled the dive; after CLOSE, run it back
        /// down to 0). A capture starts the dive with <see cref="DiveNow"/> first, as a tap does.</summary>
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
        Button _detailGo;
        Text _sub;
        Vector3 _insideCam, _insideLook;
        static readonly int FadeId = Shader.PropertyToID("_Fade"), HoverId = Shader.PropertyToID("_Hover"),
            DimId = Shader.PropertyToID("_Dim"), ColorId = Shader.PropertyToID("_Color");

        float _rimDist = -1f;
        Vector3 _rimShift;

        /// <summary>Q9l: the rim's camera distance fitted to the open bag: the pack at its rim pose with the top swung back
        /// and every pocket open (what it holds risen, its name over it) inside the frame between the title and the
        /// buttons (Q5c's fixed distance cut the swung-back top off at the screen's top edge). Never closer than before.</summary>
        void FitRim()
        {
            if (_pack == null || _cam == null || _root == null) return;
            var pos = _pack.localPosition;
            var rot = _pack.localRotation;
            var scl = _pack.localScale;
            _pack.localPosition = Vector3.zero;
            _pack.localRotation = Quaternion.Euler(0f, 6f, 0f);
            _pack.localScale = Vector3.one;
            if (_lidPivot != null)
            {
                if (_axes.ContainsKey(_lidPivot)) Pose(_lidPivot, _lidDeg);
                else _lidPivot.localRotation = Quaternion.Euler(125f, 0f, 0f);
            }

            foreach (var p in _pockets)
            {
                Pose(p.Hinge, p.Deg);
                if (p.Content != null) p.Content.localPosition = p.ContentUp;
            }

            Pose(_strapL, _strapLDeg);   // an older bake that still splits the strap ends (null on today's pack: no-op)
            Pose(_strapR, _strapRDeg);
            var pts = new List<Vector3>();
            foreach (var r in _packRenderers)
                if (r != null)
                    AddCorners(pts, r);
            foreach (var p in _pockets) pts.Add(_root.InverseTransformPoint(_pack.TransformPoint(p.LabelAt + Vector3.up * .12f)));
            var tanH = Mathf.Tan(15f * Mathf.Deg2Rad) * Mathf.Max(.1f, _cam.aspect);
            var R = _pack.localRotation;
            var mouth = R * _mouthLocal;
            var look = mouth + R * new Vector3(0f, -.55f, -.35f);
            var cam0 = mouth + R * (new Vector3(0f, 2.9f, -3.9f) * Mathf.Max(1f, 1.05f / (4.86f * tanH)));
            var (d, shift) = Fit(look, cam0 - look, pts, SafeArea, (cam0 - look).magnitude, 60f);
            _rimDist = d;
            _rimShift = shift;
            // back as it was (Apply poses every part each frame)
            _pack.localPosition = pos;
            _pack.localRotation = rot;
            _pack.localScale = scl;
            foreach (var p in _pockets)
            {
                Pose(p.Hinge, 0f);
                if (p.Content != null) p.Content.localPosition = p.ContentRest;
            }

            if (_lidPivot != null) Pose(_lidPivot, 0f);
            Pose(_strapL, 0f);
            Pose(_strapR, 0f);
        }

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
            BuildPocketContents();
            BuildUi();
            FitRim();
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
            if (data == null) data = Resources.Load<TextAsset>(PackPathQ2);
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

                if (_packMesh.Parts.Count > 0) BuildParts(mat);
                else
                {
                    Add(_pack, "Body", _packMesh.Body, mat, Vector3.zero, Quaternion.identity, Vector3.one, _packRenderers);
                    _lidPivot = new GameObject("FlapHinge").transform;
                    _lidPivot.SetParent(_pack, false);
                    _lidPivot.localPosition = _packMesh.Hinge;
                    if (_packMesh.Lid != null)
                        Add(_lidPivot, "Flap", _packMesh.Lid, mat, -_packMesh.Hinge, Quaternion.identity, Vector3.one, _packRenderers);
                }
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

        /// <summary>Q5: the pack's parts, each on its hinge (a hinge node at the part's pivot, the part's mesh offset back by it);
        /// the strap ends hang from the lid's hinge, so they ride with it. The mouth is measured from the lid's base.</summary>
        void BuildParts(Material mat)
        {
            var hinges = new Transform[_packMesh.Parts.Count];
            for (var i = 0; i < _packMesh.Parts.Count; i++)
            {
                var part = _packMesh.Parts[i];
                if (part.Parent < 0)
                {
                    Add(_pack, "Body", part.Mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, _packRenderers);
                    hinges[i] = _pack;
                    continue;
                }

                var parentPart = part.Parent < _packMesh.Parts.Count ? _packMesh.Parts[part.Parent] : null;
                var parent = hinges[part.Parent] != null ? hinges[part.Parent] : _pack;
                var parentPivot = parentPart != null && parentPart.Parent >= 0 ? parentPart.Pivot : Vector3.zero;
                var h = new GameObject("Hinge_" + part.Name).transform;
                h.SetParent(parent, false);
                h.localPosition = part.Pivot - parentPivot;
                hinges[i] = h;
                var r = Add(h, part.Name, part.Mesh, mat, -part.Pivot, Quaternion.identity, Vector3.one, _packRenderers);
                if (part.Mesh != null && part.Mesh != _packMesh.Lid) _meshes.Add(part.Mesh);   // body and lid are listed in BuildPack
                if (part.Name.StartsWith("~web."))
                {
                    // Q9l2: the hinge web (Tools/menu/bake_pack3.py hinge_web): its second half of vertices follows the lid
                    // each frame (UpdateWeb), so the slit the lid's corners leave as they lift shows a dark crease, not sky
                    if (part.Mesh != null && part.Mesh.vertexCount >= 4)
                    {
                        _webMesh = part.Mesh;
                        _webRest = part.Mesh.vertices;
                        _webVerts = (Vector3[])_webRest.Clone();
                        _webRenderer = r;
                        part.Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 6f);   // it moves: never culled by a stale box
                    }
                }

                if (part.Name.StartsWith("~"))
                {
                    // a lining / patch piece ("~kind.group": a part's underside, a pocket's inside, the open mouth, a strap end's
                    // imprint): it rides its parent and shows only while its group's part is open, so the shut pack draws
                    // exactly the owner's model (a lining at rest would show through the sculpt's folds)
                    var dot = part.Name.IndexOf('.');
                    _covers.Add((r, dot > 0 ? part.Name.Substring(dot + 1) : ""));
                    r.enabled = false;
                    continue;
                }

                _hingeOf[part.Name] = h;
                switch (part.Name)
                {
                    case "lid":
                        _lidPivot = h;
                        _lidDeg = part.OpenDeg;
                        var lb = part.Mesh.bounds;
                        _mouthLocal = new Vector3(lb.center.x, lb.min.y + .02f, lb.center.z);
                        break;
                    case "strap_l":
                        _strapL = h;
                        _strapLDeg = part.OpenDeg;
                        break;
                    case "strap_r":
                        _strapR = h;
                        _strapRDeg = part.OpenDeg;
                        break;
                    default:
                        if (part.Name.StartsWith("pocket_"))
                            _pockets.Add(new Pocket { Name = part.Name, Hinge = h, Flap = r, Deg = part.OpenDeg });
                        break;
                }

                _axes[h] = part.Axis.sqrMagnitude > 1e-6f ? part.Axis.normalized : Vector3.right;
            }
        }

        /// <summary>Q5: each hinge's opening axis (the pack's frame).</summary>
        readonly Dictionary<Transform, Vector3> _axes = new();

        Mesh _webMesh;
        Vector3[] _webRest, _webVerts;
        Renderer _webRenderer;

        /// <summary>Q9l2: the hinge web's lid side (its second half) where the lid is now (mesh frame = the pack's).</summary>
        void UpdateWeb()
        {
            if (_webMesh == null || _webRenderer == null || _lidPivot == null || !_webRenderer.enabled) return;
            var lid = _packMesh != null ? _packMesh.Find("lid") : null;
            var pivot = lid != null ? lid.Pivot : Vector3.zero;
            var h = _webRest.Length / 2;
            var wt = _webRenderer.transform;
            for (var i = h; i < _webRest.Length; i++)
                _webVerts[i] = wt.InverseTransformPoint(_lidPivot.TransformPoint(_webRest[i] - pivot));
            _webMesh.vertices = _webVerts;
        }

        /// <summary>Q5c: the moving parts' hinges by name, and the lining / patch pieces with the part each one waits for.</summary>
        readonly Dictionary<string, Transform> _hingeOf = new();
        readonly List<(Renderer R, string Group)> _covers = new();

        /// <summary>Q5c: a lining piece shows once its part has moved off its rest (half a degree).</summary>
        void ShowCovers()
        {
            foreach (var (r, group) in _covers)
            {
                if (r == null) continue;
                var on = _hingeOf.TryGetValue(group, out var hg) && hg != null &&
                         Quaternion.Angle(hg.localRotation, Quaternion.identity) > .5f;
                if (r.enabled != on) r.enabled = on;
            }
        }

        void Pose(Transform hinge, float deg)
        {
            if (hinge == null) return;
            hinge.localRotation = Quaternion.AngleAxis(deg, _axes.TryGetValue(hinge, out var ax) ? ax : Vector3.right);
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
            // the bag's own back wall rises behind the case and its floor runs out past the frame, so the view is inside the
            // pack. Q9l: the two tall side walls are gone (seen edge-on, the rim light lit them as olive slabs floating
            // beside the case) and the floor runs on toward the camera (its front edge cut a hard line under the case)
            // (both run far enough that no fitted frame reaches their edges: FitInside's distance is capped at 80, where the frame's
            // top ray meets the back wall at y ~25; a 10-wide case on a tall or folding portrait screen sits near d 50-62)
            b.Box(new Vector3(0f, 20f, H * .5f + .3f), new Vector3(W + 80f, 40.2f, .1f), BagModels.LeatherDark);
            b.Box(new Vector3(-W * .5f - .3f, .35f, 0f), new Vector3(.1f, .9f, H + .7f), BagModels.LeatherDark);
            b.Box(new Vector3(W * .5f + .3f, .35f, 0f), new Vector3(.1f, .9f, H + .7f), BagModels.LeatherDark);
            b.Box(new Vector3(0f, -.08f, (H * .5f + .6f - 70f) * .5f), new Vector3(W + 80f, .1f, H * .5f + .6f + 70f), BagModels.LeatherDark);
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
                        case BackpackItemKind.SoulCard when _pockets.Count > 0:
                            _unsecured++;   // Q5: in the left side pocket (owner 2026-11-02), not on the case's floor
                            break;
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

            // Q5 (owner 2026-11-02): on the split pack the deck boxes stay worn in the outfit's holsters (DECK BOXES opens them)
            // and the Artifact Deck Box rides in the front-left pocket; a q2 pack keeps them beside the case
            if (_pockets.Count == 0)
            {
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
            }

            _caseW = W;
            _caseH = H;
            FitInside();
        }

        int _caseW, _caseH;

        /// <summary>Q9l: the view down into the case, fitted (not guessed) so the case, what stands beside it and every
        /// label sit inside the frame between the title and the buttons (Q5c's guess ran the case off both sides).</summary>
        void FitInside()
        {
            if (_cam == null || _interior == null) return;
            const float pitch = 54f * Mathf.Deg2Rad;
            var look = _interior.localPosition + new Vector3(0f, 0f, -.25f);
            var dir = new Vector3(0f, Mathf.Sin(pitch), -Mathf.Cos(pitch));
            var pts = new List<Vector3>();
            float hw = _caseW * .5f + .4f, hh = _caseH * .5f + .4f;
            foreach (var x in new[] { -hw, hw })
            foreach (var z in new[] { -hh, hh })
            foreach (var y in new[] { 0f, .3f })
                pts.Add(_interior.localPosition + new Vector3(x, y, z));
            foreach (var r in _insideRenderers)
                if (r != null && r.name != "Case")
                    AddCorners(pts, r);
            foreach (var t in _things) pts.Add(_interior.localPosition + t.LabelAt + Vector3.up * .25f);
            var d0 = 6f;
            var (d, shift) = Fit(look, dir, pts, SafeArea, d0, 80f);
            _insideLook = look + shift;
            _insideCam = _insideLook + dir * d;
        }

        const float FitFov = 30f;

        /// <summary>Q9l: the frame the 3D view keeps clear (viewport fractions): under the title and its line, over the
        /// buttons and the detail plate, a little in from the sides.</summary>
        static readonly Rect SafeArea = Rect.MinMaxRect(.04f, .16f, .96f, .82f);

        /// <summary>A renderer's mesh in the rig's frame (works while it is hidden): about 400 of its own vertices (a box's
        /// corners stood far off the rolled top swung back), else its box's 8 corners.</summary>
        void AddCorners(List<Vector3> pts, Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var m = mf.sharedMesh;
            var tr = r.transform;
            if (m.isReadable && m.vertexCount > 0)
            {
                var vs = m.vertices;
                var step = Mathf.Max(1, vs.Length / 400);
                for (var i = 0; i < vs.Length; i += step) pts.Add(_root.InverseTransformPoint(tr.TransformPoint(vs[i])));
                return;
            }

            var b = m.bounds;
            for (var i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                pts.Add(_root.InverseTransformPoint(tr.TransformPoint(c)));
            }
        }

        /// <summary>Q9l: the camera distance along <paramref name="dir"/> (from <paramref name="look"/>, the rig's frame) at which
        /// every point projects inside <paramref name="safe"/>, at least <paramref name="dMin"/>, and the shift (along the
        /// camera's up) that centres them there vertically.</summary>
        (float, Vector3) Fit(Vector3 look, Vector3 dir, List<Vector3> pts, Rect safe, float dMin, float dMax)
        {
            dir = dir.normalized;
            var rot = Quaternion.LookRotation(-dir, Vector3.up);
            var inv = Quaternion.Inverse(rot);
            var up = rot * Vector3.up;
            var tanV = Mathf.Tan(FitFov * .5f * Mathf.Deg2Rad);   // the rim and the case are shown at 30 deg (the dive narrows it)
            var tanH = tanV * Mathf.Max(.1f, _cam.aspect);
            var shift = Vector3.zero;

            bool Fits(float d, Vector3 sh, out float y0, out float y1)
            {
                y0 = 1f;
                y1 = 0f;
                var cam = look + sh + dir * d;
                foreach (var p in pts)
                {
                    var v = inv * (p - cam);
                    if (v.z <= .05f) return false;
                    var x = v.x / (v.z * tanH) * .5f + .5f;
                    var y = v.y / (v.z * tanV) * .5f + .5f;
                    y0 = Mathf.Min(y0, y);
                    y1 = Mathf.Max(y1, y);
                    if (x < safe.xMin || x > safe.xMax || y < safe.yMin || y > safe.yMax) return false;
                }

                return true;
            }

            float Solve(Vector3 sh)
            {
                if (Fits(dMin, sh, out _, out _)) return dMin;
                float lo = dMin, hi = dMax;
                if (!Fits(hi, sh, out _, out _)) return hi;
                for (var i = 0; i < 24; i++)
                {
                    var m = (lo + hi) * .5f;
                    if (Fits(m, sh, out _, out _)) hi = m;
                    else lo = m;
                }

                return hi;
            }

            var dist = Solve(shift);
            for (var it = 0; it < 3; it++)
            {
                Fits(dist * 1.5f, shift, out var y0, out var y1);   // where they sit (from far enough that all are in front)
                var mid = (y0 + y1) * .5f;
                var want = (safe.yMin + safe.yMax) * .5f;
                // a viewport offset at the points' own depth: from the far probe's projection, scaled to world units there
                var cam = look + shift + dir * dist * 1.5f;
                var zc = 0f;
                foreach (var p in pts) zc += (inv * (p - cam)).z;
                zc /= Mathf.Max(1, pts.Count);
                shift += up * ((mid - want) * 2f * tanV * zc);
                dist = Solve(shift);
            }

            return (dist, shift);
        }

        static Vector3 Cell(int x, int y, int W, int H) => new(x + .5f - W * .5f, 0f, H * .5f - (y + .5f));

        int _unsecured;

        /// <summary>Q5: what each pocket holds, waiting inside it (the owner's choice, 2026-11-02): front-left the Artifact Deck
        /// Box (when owned), front-right the wallet (Digizeni, Duel Coin, Set Energy as the map shows them), left side the
        /// unsecured cards, right side nothing yet. Each rises out of its pocket's mouth when the flap lifts.</summary>
        void BuildPocketContents()
        {
            if (_pockets.Count == 0) return;
            var acc = AppSession.Ensure().Account;
            var inv = acc != null ? acc.inventory : null;
            var prog = acc != null ? acc.progress : null;
            foreach (var p in _pockets)
            {
                var top = _pack.InverseTransformPoint(p.Hinge.position);
                var side = p.Name == "pocket_sl" || p.Name == "pocket_sr";
                var outward = p.Name == "pocket_sl" ? Vector3.left : p.Name == "pocket_sr" ? Vector3.right : Vector3.back;
                p.ContentRest = top + Vector3.down * .16f - outward * .08f;
                p.ContentUp = top + Vector3.up * (side ? .40f : .46f) + outward * .10f;
                p.LabelAt = p.ContentUp + Vector3.up * .28f;
                var holder = new GameObject("Holds_" + p.Name).transform;
                holder.SetParent(_pack, false);
                holder.localPosition = p.ContentRest;
                holder.gameObject.SetActive(false);
                p.Content = holder;
                switch (p.Name)
                {
                    case "pocket_fl":
                    {
                        var abox = inv != null ? inv.artifactDeckBox : null;
                        if (abox != null && abox.owned)
                        {
                            var am = BagModels.ArtifactBox(out var asz);
                            _meshes.Add(am);
                            var k = .40f / Mathf.Max(.01f, Mathf.Max(asz.x, asz.z));
                            Add(holder, "ArtifactBox", am, _gold != null ? _gold : _prop, Vector3.zero, Quaternion.Euler(0f, 14f, 0f),
                                Vector3.one * k, _packRenderers);
                            var arts = abox.instances != null ? abox.instances.Length : 0;
                            p.Title = "Artifact Deck Box";
                            p.Line = "endless · " + arts + " artifact cards · always with you";
                        }
                        else
                        {
                            p.Title = "Front pocket";
                            p.Line = "the Artifact Deck Box goes here once you have it";
                        }

                        break;
                    }
                    case "pocket_fr":
                        p.Title = "Wallet";
                        p.Line = "Đ " + (prog != null ? prog.digizeni : 0).ToString("N0") + "   ·   DC " +
                                 (prog != null ? prog.duelCoin : 0).ToString("N0") + "   ·   SE " +
                                 (prog != null ? prog.setEnergy : 0).ToString("N0");
                        p.Chip = WalletChip(prog);
                        break;
                    case "pocket_sl":
                    {
                        var n = Mathf.Min(3, _unsecured);
                        for (var c = 0; c < n; c++)
                        {
                            var m = BagModels.SoulCard(out var sz);
                            _meshes.Add(m);
                            var k = .30f / Mathf.Max(.01f, Mathf.Max(sz.x, sz.z));
                            Add(holder, "SoulCard" + c, m, _prop, new Vector3((c - (n - 1) * .5f) * .06f, c * .02f, 0f),
                                Quaternion.Euler(-70f, 0f, (c - (n - 1) * .5f) * 12f), Vector3.one * k, _packRenderers);
                        }

                        p.Title = _unsecured == 1 ? "1 unsecured card" : _unsecured + " unsecured cards";
                        p.Line = _unsecured > 0 ? "soul cards on a timer · secure them before it runs out" : "nothing unsecured";
                        break;
                    }
                    default:
                        p.Title = "Side pocket";
                        p.Line = "empty · tools go here later";
                        break;
                }

                // its name over it while it is open, on the 3D view (placed from the camera each frame)
                var l = new GameObject("PocketLabel_" + p.Name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                l.transform.SetParent(_view.transform, false);
                l.text = p.Title;
                l.rectTransform.anchorMin = l.rectTransform.anchorMax = new Vector2(.5f, .5f);
                l.rectTransform.sizeDelta = LabelFit.Size;
                l.alignment = TextAnchor.MiddleCenter;
                l.horizontalOverflow = HorizontalWrapMode.Overflow;
                l.verticalOverflow = VerticalWrapMode.Overflow;
                l.raycastTarget = false;
                AnimeType.Title(l, 26, 1.6f, tracking: 1.2f, upper: false);
                l.gameObject.SetActive(false);
                p.Label = l;
            }
        }

        /// <summary>Q5: the wallet's strip (the map's own currency icons, as the map's top wallet shows them) on cosmos glass.</summary>
        RectTransform WalletChip(PlayerProgress prog)
        {
            var go = new GameObject("WalletChip", typeof(RectTransform));
            go.transform.SetParent(_view.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(430f, 64f);
            var plate = new GameObject("Plate", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
            plate.transform.SetParent(rt, false);
            UiTheme.Stretch(plate.GetComponent<RectTransform>());
            var cp = plate.GetComponent<CosmosPlate>();
            cp.Chamfer = 12f;
            cp.raycastTarget = false;
            var items = new (Sprite icon, long n)[]
            {
                (ImagineAssets.IconDigizeni(), prog != null ? prog.digizeni : 0),
                (ImagineAssets.IconDuelCoin(), prog != null ? prog.duelCoin : 0),
                (ImagineAssets.IconSetEnergy(), prog != null ? prog.setEnergy : 0),
            };
            var amounts = new Text[items.Length];
            for (var i = 0; i < items.Length; i++)
            {
                float x0 = .03f + i * .325f, x1 = x0 + .31f;
                var ico = new GameObject("Icon" + i, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                ico.transform.SetParent(rt, false);
                ico.sprite = items[i].icon;
                ico.preserveAspect = true;
                ico.raycastTarget = false;
                ico.enabled = ico.sprite != null;
                var ir = ico.rectTransform;
                ir.anchorMin = new Vector2(x0, .18f);
                ir.anchorMax = new Vector2(x0 + .09f, .82f);
                ir.offsetMin = ir.offsetMax = Vector2.zero;
                var t = new GameObject("Amount" + i, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                t.transform.SetParent(rt, false);
                t.text = items[i].n.ToString("N0");
                t.alignment = TextAnchor.MiddleLeft;
                t.raycastTarget = false;
                AnimeType.Sub(t, 22);
                var tr = t.rectTransform;
                tr.anchorMin = new Vector2(x0 + .10f, 0f);
                tr.anchorMax = new Vector2(x1, 1f);
                tr.offsetMin = tr.offsetMax = Vector2.zero;
                // Q9a: an amount stays on one line (a wrapped "9,999,99 / 9" read as two numbers)
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                amounts[i] = t;
            }

            // ...and the three step down together until the widest fits its column, so the strip keeps one size
            var size = 22;
            foreach (var a in amounts)
            {
                TextFx.FitWidth(a, a.rectTransform.rect.width, 14);
                size = Mathf.Min(size, a.fontSize);
            }

            foreach (var a in amounts) a.fontSize = size;

            go.SetActive(false);
            return rt;
        }

        Thing AddThing(Renderer r, string title, string line, string kind, Vector3 labelAt)
        {
            var t = new Thing { R = r, B = new MaterialPropertyBlock(), Title = title, Line = line, Kind = kind, LabelAt = labelAt,
                Base = r != null ? r.transform.localPosition : Vector3.zero };
            _things.Add(t);
            return t;
        }

        /// <summary>Q5 (owner 2026-11-02: the old menus in the new style): the bag's words in the universe's anime lettering, its
        /// buttons on cosmos glass (CLOSE, MANAGE, DECK BOXES gold: the deck boxes are worn, never packed), the detail plate in
        /// glass with a gold rim. Shown at the rim and inside the case.</summary>
        void BuildUi()
        {
            _ui = new GameObject("BagUi", typeof(RectTransform));
            _ui.transform.SetParent(_canvas, false);
            UiTheme.Stretch(_ui.GetComponent<RectTransform>());
            var cg = _ui.AddComponent<CanvasGroup>();
            cg.alpha = 0f;

            var head = UiText(_ui.transform, "BagTitle", "BAG", .04f, .89f, .5f, .975f);
            AnimeType.Title(head, 58, 2.6f, tracking: 2f);
            head.alignment = TextAnchor.MiddleLeft;
            _sub = UiText(_ui.transform, "BagSub", "", .04f, .845f, .8f, .895f);
            AnimeType.Sub(_sub, 22);
            _sub.alignment = TextAnchor.MiddleLeft;

            UiButton(_ui.transform, "BagClose", "CLOSE", Close, CosmosPlate.Style.Glass, .84f, .9f, .97f, .97f);
            UiButton(_ui.transform, "BagManage", "MANAGE", () =>
            {
                FreeUiKit.PlaySelect();
                _manage?.Invoke();
            }, CosmosPlate.Style.Glass, .80f, .03f, .97f, .11f);
            if (_pockets.Count > 0)
                UiButton(_ui.transform, "BagDeckBoxes", "DECK BOXES", () =>
                {
                    FreeUiKit.PlaySelect();
                    _openDecks?.Invoke();
                }, CosmosPlate.Style.Gold, .03f, .03f, .22f, .11f);

            var plateGo = new GameObject("BagDetail", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
            plateGo.transform.SetParent(_ui.transform, false);
            var prt = (RectTransform)plateGo.transform;
            GoTheme.Place(prt, .25f, .03f, .77f, .135f);
            var plate = plateGo.GetComponent<CosmosPlate>();
            plate.Chamfer = 14f;
            plate.raycastTarget = false;
            _detail = UiText(prt, "DetailTitle", "", .04f, .5f, .7f, .95f);
            AnimeType.Title(_detail, 30, 1.8f, tracking: 1.2f, upper: false);
            _detail.alignment = TextAnchor.MiddleLeft;
            _detailLine = UiText(prt, "DetailLine", "", .04f, .06f, .96f, .5f);
            AnimeType.Sub(_detailLine, 19);
            _detailLine.alignment = TextAnchor.MiddleLeft;
            _detailGo = UiButton(prt, "BagDeckBoxes", "DECK BOXES", () =>
            {
                FreeUiKit.PlaySelect();
                _openDecks?.Invoke();
            }, CosmosPlate.Style.Gold, .72f, .52f, .97f, .94f);   // a q2 pack's deck box: the deck screen
            _detailGo.gameObject.SetActive(false);
            plateGo.SetActive(false);

            foreach (var t in _things)
            {
                // on the 3D view itself (it covers the screen), placed from the camera each frame
                var l = UiText(_view.transform, "Label_" + t.Kind, t.Title, 0f, 0f, 0f, 0f);
                l.rectTransform.anchorMin = l.rectTransform.anchorMax = new Vector2(.5f, .5f);
                l.rectTransform.sizeDelta = LabelFit.Size;
                // Q9a: a thing's name in the anime lettering, as the pockets' names (not the serif caption face); a flat face,
                // so the per-frame colour (gold when picked) still shows
                AnimeType.Title(l, 22, 1.6f, tracking: 1f, upper: false, noBands: true);
                l.alignment = TextAnchor.MiddleCenter;
                // Q2c: a line taller than its box is dropped by Truncate (the q2b capture: active, placed, alpha 1, not drawn)
                l.verticalOverflow = VerticalWrapMode.Overflow;
                l.raycastTarget = false;
                t.Label = l;
            }
        }

        static Text UiText(Transform parent, string name, string text, float x0, float y0, float x1, float y1)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            GoTheme.Place(t.rectTransform, x0, y0, x1, y1);
            return t;
        }

        static Button UiButton(Transform parent, string name, string title, Action onClick, CosmosPlate.Style look,
            float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var hit = go.GetComponent<Image>();
            hit.sprite = UiFoundation.WhiteSprite();
            hit.color = new Color(1f, 1f, 1f, 0f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            var rt = (RectTransform)go.transform;
            GoTheme.Place(rt, x0, y0, x1, y1);
            var pg = new GameObject("Plate", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
            pg.transform.SetParent(rt, false);
            UiTheme.Stretch(pg.GetComponent<RectTransform>());
            var plate = pg.GetComponent<CosmosPlate>();
            plate.Look = look;
            plate.Chamfer = 12f;
            plate.raycastTarget = false;
            go.AddComponent<CosmosPlateHover>().Plate = plate;
            var t = UiText(rt, "Title", title, 0f, 0f, 1f, 1f);
            if (look == CosmosPlate.Style.Gold)
                AnimeType.Title(t, 24, 1.4f, CosmosPaint.InkBands, tracking: 1.2f, keyline: AnimeType.Cream);
            else AnimeType.Title(t, 24, 1.6f, tracking: 1.2f);
            t.alignment = TextAnchor.MiddleCenter;
            return btn;
        }

        // ------------------------------------------------------------------ the timeline

        /// <summary>The master time: the opening (0..RimAt, where it waits), the dive (RimAt..InsideSettled) once the case is
        /// tapped, and on CLOSE the same timeline played back from where it got to.</summary>
        float Now
        {
            get
            {
                if (ClockOverride.HasValue) return ClockOverride.Value;
                if (Closing) return _closeFrom * (1f - S((Time.unscaledTime - _c0) / _closeDur));
                if (_dive0 < 0f) return Mathf.Min(Time.unscaledTime - _t0, RimAt);
                return Mathf.Min(RimAt + (Time.unscaledTime - _dive0), InsideSettled);
            }
        }

        /// <summary>At the rim (the opening done, no dive): the pockets and the case take taps.</summary>
        public bool AtRim => !Closing && _dive0 < 0f && Now >= RimAt - .02f;

        /// <summary>CLOSE: the pockets shut, the camera backs out of the case and off the rim, the top swings shut, the straps
        /// re-buckle (a clink each), the pack sinks — the same timeline played back from where it got to.</summary>
        public void Close()
        {
            if (Closing) return;
            FreeUiKit.PlayClick();
            _closeFrom = Mathf.Clamp(Now, 0f, InsideSettled);   // how far the opening got (read before Closing flips the clock)
            Closing = true;
            _closeDur = Mathf.Lerp(.5f, 1.9f, _closeFrom / InsideSettled);
            _c0 = Time.unscaledTime;
            foreach (var p in _pockets)
                if (p.Open) TogglePocket(p, false);
            Select(null);
        }

        /// <summary>The case was tapped at the rim: the camera dives in.</summary>
        void Dive()
        {
            if (_dive0 >= 0f || Closing) return;
            FreeUiKit.PlayConfirm();
            _dive0 = Time.unscaledTime;
            foreach (var p in _pockets)
                if (p.Open) TogglePocket(p, false);
            SelectPocket(null);
            Select(null);
        }

        /// <summary>The beats' sounds as the master time crosses them, either way (closing re-buckles with a clink each).</summary>
        void PlayBeats(float m)
        {
            if (_lastM < 0f || ClockOverride.HasValue)
            {
                _lastM = m;
                return;
            }

            bool Crossed(float at) => (_lastM < at && m >= at) || (_lastM > at && m <= at);
            if (Crossed(StrapR0 + .05f) || Crossed(StrapL0 + .05f)) FreeUiKit.PlayClick();
            if (Crossed(FlapStart + .08f)) FreeUiKit.PlaySelect();
            _lastM = m;
        }

        /// <summary>Open or shut a pocket (its flap lifts on its hinge, what it holds rises out of it).</summary>
        void TogglePocket(Pocket p, bool open)
        {
            if (p == null || p.Open == open) return;
            p.FromEase = p.Open ? OutBack(p.Shown) : S(p.Shown);   // where the flap is now: the new motion starts there
            p.From = p.Shown;
            p.Open = open;
            p.T0 = Time.unscaledTime;
        }

        /// <summary>Tests / captures: open (or shut) a pocket by name ("pocket_fl" …); false when the pack has no such pocket.</summary>
        public bool SetPocket(string name, bool open)
        {
            foreach (var p in _pockets)
                if (p.Name == name)
                {
                    TogglePocket(p, open);
                    ShowPocket(p);
                    return true;
                }

            return false;
        }

        /// <summary>Tests / captures: the case tapped at the rim (the dive starts as a tap starts it).</summary>
        public void DiveNow() => Dive();

        /// <summary>After a pocket opens or shuts: the plate shows it (opened), or the next open pocket (the shown one shut).</summary>
        void ShowPocket(Pocket p)
        {
            if (p.Open) SelectPocket(p);
            else if (_selPocket == p) SelectPocket(_pockets.Find(q => q.Open));
        }

        public int PocketCount => _pockets.Count;

        void PosePockets(float m)
        {
            foreach (var p in _pockets)
            {
                var u = (Time.unscaledTime - p.T0) / PocketDur;
                p.Shown = Mathf.Clamp01(p.Open ? p.From + u : p.From - u);
                var span = p.Open ? 1f - p.From : p.From;
                var k = span <= 1e-4f ? 1f : Mathf.Clamp01(Mathf.Abs(p.Shown - p.From) / span);
                var ease = p.Open ? Mathf.LerpUnclamped(p.FromEase, 1f, OutBack(k)) : Mathf.Lerp(p.FromEase, 0f, S(k));
                Pose(p.Hinge, p.Deg * ease);
                var rise = S((p.Shown - .35f) / .65f);
                if (p.Content != null)
                {
                    p.Content.gameObject.SetActive(rise > .001f);
                    p.Content.localPosition = Vector3.Lerp(p.ContentRest, p.ContentUp, rise);
                }
            }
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
            if (Screen.width != _sw || Screen.height != _sh)
            {
                EnsureTexture();
                FitRim();   // Q9l: the frames follow the new aspect
                FitInside();
            }
            if (!_ready)
            {
                // the Editor: nothing drawn (no async-compile placeholder) until the bag's passes are compiled, and the rise
                // waits for them (P7 rule; a player is always ready)
                _ready = CosmosShaders.PassesReady(_prop, 2) && (_gold == null || CosmosShaders.PassesReady(_gold, 2)) &&
                         CosmosShaders.PassesReady(_viewMat, 1);
                _view.enabled = _ready;
                if (!_ready && !Closing) _t0 = Time.unscaledTime;
                // Q5: Battery Saver opens straight at the rim (a 0.2 s fade, as the menu's entrance does in saver)
                if (_ready && !Closing && WrldzTheme.BatterySaver)
                {
                    _t0 = Time.unscaledTime - (RimAt - .2f);
                    _lastM = -1f;   // no beat sounds for the beats it jumped over
                }
            }
            var t = Now;
            Apply(t);
            if (Closing && ClockOverride == null && Time.unscaledTime - _c0 >= _closeDur)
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
            // t is the master time (Now): the opening runs to the rim and waits there; a tap on the case runs the dive on to
            // Inside; CLOSE plays it all back from wherever it got to
            float open = t;
            var dimA = .62f;
            dimA *= S(t / .35f);   // closing, the master time runs back down: the dim goes as the pack sinks
            PlayBeats(open);

            var inside = open >= Inside;
            dimA = Mathf.Lerp(dimA, .94f, S((open - (Inside - .35f)) / .35f));   // diving in, the world goes away (and comes back on the way out)
            _dim.color = new Color(0f, 0f, 0f, dimA);
            _pack.gameObject.SetActive(!inside);
            _interior.gameObject.SetActive(inside);

            if (!inside)
            {
                // the rise, then a settle to three-quarters front
                var rise = OutBack(open / RiseEnd);
                _pack.localPosition = new Vector3(0f, Mathf.Lerp(-2.4f, 0f, rise), 0f);
                _pack.localRotation = Quaternion.Euler(0f, Mathf.Lerp(34f, 14f, S(open / RiseEnd)) - 8f * S((open - RiseEnd) / (SettleEnd - RiseEnd)), 0f);
                _pack.localScale = Vector3.one * Mathf.Lerp(.8f, 1f, S(open / RiseEnd));
                // the unbuckle: each strap end flicks out of its buckle (overshoot, settle), the right first
                Pose(_strapR, _strapRDeg * OutBack((open - StrapR0) / StrapDur));
                Pose(_strapL, _strapLDeg * OutBack((open - StrapL0) / StrapDur));
                // the rolled top swings back on its fold (the strap ends ride on it)
                var flap = OutBack((open - FlapStart) / (FlapEnd - FlapStart));
                if (_lidPivot != null)
                {
                    if (_axes.ContainsKey(_lidPivot)) Pose(_lidPivot, _lidDeg * Mathf.Clamp(flap, 0f, 1.08f));
                    else _lidPivot.localRotation = Quaternion.Euler(125f * Mathf.Clamp(flap, 0f, 1.1f), 0f, 0f);   // a q2 pack
                }

                PosePockets(open);
                ShowCovers();
                UpdateWeb();

                // the camera: the front view, then the rim (above the open mouth, the front pockets in frame), then the dive
                var look0 = new Vector3(0f, .1f, 0f);
                // a narrow (portrait) screen: the cameras back off along their own lines until the pack's width with its side
                // pockets and their labels (half-width ~1.05) fits across (landscape: unchanged)
                var tanH = Mathf.Tan(15f * Mathf.Deg2Rad) * Mathf.Max(.1f, _cam.aspect);
                var cam0 = look0 + new Vector3(0f, .4f, -6.6f) * Mathf.Max(1f, 1.0f / (6.6f * tanH));
                var mouth = _pack.localPosition + _pack.localRotation * Vector3.Scale(_mouthLocal, _pack.localScale);
                var nrm = _pack.localRotation * MouthNormal;
                var rimLook = mouth + _pack.localRotation * new Vector3(0f, -.55f, -.35f);
                var rimCam = mouth + _pack.localRotation * (new Vector3(0f, 2.9f, -3.9f) * Mathf.Max(1f, 1.05f / (4.86f * tanH)));
                if (_rimDist > 0f)
                {
                    var rd = (rimCam - rimLook).normalized;
                    rimLook += _rimShift;
                    rimCam = rimLook + rd * _rimDist;
                }
                var turn = Ease((open - TurnStart) / (RimAt - TurnStart));
                var dive = Mathf.Pow(Mathf.Clamp01((open - DiveStart) / (Inside - DiveStart)), 1.8f);
                var camR = Vector3.Lerp(cam0, rimCam, turn);
                var lookR = Vector3.Lerp(look0, rimLook, turn);
                var cam = Vector3.Lerp(camR, mouth - nrm * .25f, dive);
                var look = Vector3.Lerp(lookR, mouth, dive);
                _cam.transform.localPosition = cam;
                _cam.transform.localRotation = Quaternion.LookRotation((look - cam).sqrMagnitude > 1e-6f ? look - cam : -nrm, Vector3.up);
                _cam.fieldOfView = Mathf.Lerp(30f, 20f, dive);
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

            // the words and buttons: at the rim (the pockets and the case wait for a tap) and inside the case
            var rimShow = !inside && _dive0 < 0f && open >= RimAt - .3f ? S((open - RimAt + .3f) / .3f) : 0f;
            var showUi = Closing ? 0f : Mathf.Max(inside ? S((open - Inside - .3f) / .4f) : 0f, rimShow);
            if (_sub != null)
                _sub.text = inside ? "the case · " + Grid.x + " × " + Grid.y + " · tap a thing to read it"
                    : _pockets.Count > 0 ? "tap the open top to look in the case · tap a pocket to open it"
                    : "tap the open top to look in the case";
            if (_ui != null && _ui.TryGetComponent<CanvasGroup>(out var cg))
            {
                cg.alpha = showUi;
                cg.blocksRaycasts = showUi > .5f;
            }

            // Q5: the pockets at the rim: a flap under the pointer lights; an open pocket's name (or the wallet's strip) floats
            // over what rose out of it
            var rimUi = !inside && !Closing && _dive0 < 0f && open >= RimAt - .3f;
            foreach (var p in _pockets)
            {
                if (p.Flap != null)
                {
                    var b = new MaterialPropertyBlock();
                    p.Flap.GetPropertyBlock(b);
                    b.SetFloat(HoverId, rimUi && (p == _hoverPocket || p == _selPocket) ? .6f : 0f);
                    p.Flap.SetPropertyBlock(b);
                }

                var a = rimUi ? S((p.Shown - .55f) / .45f) : 0f;
                var at = p.LabelAt;
                if (p.Label != null)
                {
                    p.Label.gameObject.SetActive(a > .01f);
                    if (a > .01f) Place(p.Label.rectTransform, at, a, p.Label);
                }

                if (p.Chip != null)
                {
                    p.Chip.gameObject.SetActive(a > .01f);
                    // Q9l2: the strip sits over the wallet's name (under it, it lay across the Artifact Deck Box)
                    if (a > .01f) Place(p.Chip, at + Vector3.up * .15f, a, null);
                }
            }

            if (rimUi) ResolveRimTags();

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

        readonly List<RectTransform> _rimTags = new();

        /// <summary>Q9l: the open pockets' names and the wallet's strip never overlap each other or leave the frame (Q5c's
        /// "0 unsecured cards" ran off the left edge, "Side pocket" sat on the Millennium Eye, the strip lay over the
        /// Artifact Deck Box's name): overlapping tags are pushed apart along their shorter overlap, then kept between the
        /// title's line and the buttons.</summary>
        void ResolveRimTags()
        {
            _rimTags.Clear();
            foreach (var p in _pockets)
            {
                if (p.Label != null && p.Label.gameObject.activeSelf) _rimTags.Add(p.Label.rectTransform);
                if (p.Chip != null && p.Chip.gameObject.activeSelf) _rimTags.Add(p.Chip);
            }

            if (_rimTags.Count == 0) return;
            var area = _view.rectTransform.rect;

            Rect Box(RectTransform rt)
            {
                var size = rt.rect.size;
                // Q9l2: a wider gap between two names ("Artifact Deck Box" and "Wallet" read as one line 27 px apart)
                if (rt.TryGetComponent<Text>(out var t)) size = new Vector2(t.preferredWidth + 48f, Mathf.Max(36f, t.preferredHeight) + 8f);
                return new Rect(rt.anchoredPosition - size * .5f, size);
            }

            void Keep(RectTransform rt)
            {
                var b = Box(rt);
                var x0 = area.xMin + 10f + b.width * .5f;
                var x1 = area.xMax - 10f - b.width * .5f;
                var y0 = area.yMin + area.height * SafeArea.yMin + b.height * .5f;
                var y1 = area.yMin + area.height * SafeArea.yMax - b.height * .5f;
                var c = rt.anchoredPosition;
                rt.anchoredPosition = new Vector2(x0 <= x1 ? Mathf.Clamp(c.x, x0, x1) : 0f, y0 <= y1 ? Mathf.Clamp(c.y, y0, y1) : c.y);
            }

            foreach (var rt in _rimTags) Keep(rt);
            for (var it = 0; it < 8; it++)
            {
                var moved = false;
                for (var i = 0; i < _rimTags.Count; i++)
                for (var j = i + 1; j < _rimTags.Count; j++)
                {
                    var a = Box(_rimTags[i]);
                    var b = Box(_rimTags[j]);
                    if (!a.Overlaps(b)) continue;
                    var oy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    var ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    var push = oy <= ox
                        ? new Vector2(0f, (a.center.y >= b.center.y ? 1f : -1f) * (oy * .5f + 2f))
                        : new Vector2((a.center.x >= b.center.x ? 1f : -1f) * (ox * .5f + 2f), 0f);
                    _rimTags[i].anchoredPosition += push;
                    _rimTags[j].anchoredPosition -= push;
                    moved = true;
                }

                foreach (var rt in _rimTags) Keep(rt);
                if (!moved) break;
            }
        }

        /// <summary>A UI element over a point of the pack (its frame), from the camera; <paramref name="a"/> its alpha.</summary>
        void Place(RectTransform rt, Vector3 packLocal, float a, Text t)
        {
            var vp = _cam.WorldToViewportPoint(_pack.TransformPoint(packLocal));
            if (vp.z <= 0f) a = 0f;   // behind the camera
            var rect = _view.rectTransform.rect;
            var half = Mathf.Max(0f, rect.width * .5f - rt.rect.width * .5f - 8f);
            rt.anchoredPosition = new Vector2(Mathf.Clamp((vp.x - .5f) * rect.width, -half, half), (vp.y - .5f) * rect.height);
            if (t != null) t.color = new Color(1f, 1f, 1f, a);
            else
            {
                var cg = rt.GetComponent<CanvasGroup>();
                if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = a;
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
            // a tap during the opening skips to the rim
            if (_dive0 < 0f && !ClockOverride.HasValue && Now < RimAt - .02f)
            {
                _t0 = Time.unscaledTime - RimAt;
                _lastM = -1f;   // the skipped beats make no sound
                return;
            }

            if (_dive0 < 0f)
            {
                var (pocket, mouth) = PickRim(e);
                if (pocket != null)
                {
                    FreeUiKit.PlaySelect();
                    TogglePocket(pocket, !pocket.Open);
                    ShowPocket(pocket);
                }
                else if (mouth) Dive();
                return;
            }

            var t = Pick(e);
            if (t != null) FreeUiKit.PlaySelect();
            Select(t);
        }

        /// <summary>Q5: at the rim, which pocket's flap (or the open mouth: the case) is under the pointer.</summary>
        (Pocket, bool) PickRim(PointerEventData e)
        {
            if (_cam == null || _pack == null || !_pack.gameObject.activeSelf) return (null, false);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_view.rectTransform, e.position, e.pressEventCamera, out var lp))
                return (null, false);
            var r = _view.rectTransform.rect;
            var ray = _cam.ViewportPointToRay(new Vector3((lp.x - r.xMin) / r.width, (lp.y - r.yMin) / r.height, 0f));
            Pocket best = null;
            var bestD = float.MaxValue;
            foreach (var p in _pockets)
            {
                if (p.Flap == null) continue;
                var b = p.Flap.bounds;
                b.Expand(.06f);
                if (b.IntersectRay(ray, out var d) && d < bestD)
                {
                    bestD = d;
                    best = p;
                }
            }

            // the mouth: a box over the opening, in the pack's frame
            var mouthW = _pack.TransformPoint(_mouthLocal);
            var mb = new Bounds(mouthW, Vector3.Scale(new Vector3(1.15f, .35f, .95f), _pack.lossyScale));
            var mouth = mb.IntersectRay(ray, out var md) && md < bestD;
            return mouth ? (null, true) : (best, false);
        }

        public void OnPointerMove(PointerEventData e)
        {
            if (Closing)
            {
                _hover = null;
                _hoverPocket = null;
                return;
            }

            if (_dive0 < 0f)
            {
                var (pocket, mouth) = AtRim ? PickRim(e) : (null, false);
                _hoverPocket = pocket;
                _hoverMouth = mouth;
                return;
            }

            _hover = Pick(e);
        }

        Pocket _hoverPocket, _selPocket;
        bool _hoverMouth;

        /// <summary>A pocket's detail on the plate (what it holds), or nothing.</summary>
        void SelectPocket(Pocket p)
        {
            _selPocket = p;
            if (_detail == null) return;
            var plate = _detail.transform.parent.gameObject;
            plate.SetActive(p != null);
            if (p == null) return;
            _detail.text = p.Title;
            _detailLine.text = p.Line;
            if (_detailGo != null) _detailGo.gameObject.SetActive(false);
        }

        public void OnPointerExit(PointerEventData e)
        {
            _hover = null;
            _hoverPocket = null;
            _hoverMouth = false;
        }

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
