using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q1 (owner, 2026-11-01): "interactive menus using the different pieces of the millennium puzzle and menu buttons with
    /// unique text, active pieces being used as button in the forefront focused on the left, right, or center of the
    /// screen. The inactive puzzle pieces darkened and floating in a random loop in front of the background. Transitions
    /// should have the puzzle form as a whole piece and screen flashes once before the puzzle disassembles revealing the
    /// new menu."
    /// <para>
    /// The pieces are the owner's 3D-print puzzle (<see cref="PuzzlePieces"/>), drawn by WRLDZ/MenuPuzzleGold from the rig's
    /// own camera (layer <see cref="Layer"/>, far from the scene) into a RenderTexture shown by this RawImage on the stage,
    /// between the sky and the slates. <see cref="Mode.Main"/>: each <see cref="Slot"/> (a menu button) holds one piece at
    /// its place, turned to face the player, swaying; the rest float darkened in slow loops behind them.
    /// <see cref="Mode.Away"/> (a sheet or a hub screen is over the menu): every piece floats. <see cref="Transition"/>:
    /// every piece flies to its place in the whole puzzle, the puzzle charges, the screen flashes once (the next menu opens
    /// at the flash), and the pieces fly out to the next layout. Closing a sheet comes back the same way (the rig sees
    /// <see cref="Covered"/> go false). The button hit areas stay the menu's own controls (names, handlers, tests).
    /// </para>
    /// <para>
    /// Q3 (owner, 2026-11-01): the pieces turn slowly about their own leaning axes (the eye piece sways, so the eye stays
    /// with the player); a highlighted piece (pointer or selection) turns to face the player, a gold aura opens behind it
    /// (<see cref="PuzzleAuras"/>) and a shine sweeps across it; <see cref="Slot.Shown"/> / <see cref="BagShown"/> tell the
    /// labels and the bag when the pieces are at their places (they fade in as the transition settles); the flash bursts
    /// from the assembled puzzle's eye (WRLDZ/UI/PuzzleFlash, centred on the eye's place on screen).
    /// </para>
    /// Every pose is a function of <see cref="MenuV6Clock.Now"/> (frozen in captures) except the pointer's hover easing.
    /// Edit mode (MenuSmokeTest) builds no camera, no texture and no meshes.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class PuzzleRig : MonoBehaviour
    {
        public const int Layer = 26;
        public const string GoldShader = "WRLDZ/MenuPuzzleGold";
        public const string ViewShader = "WRLDZ/UI/PuzzleView";
        public const string AuraShader = "WRLDZ/UI/PuzzleAura";
        public const string FlashShader = "WRLDZ/UI/PuzzleFlash";

        /// <summary>Q3: the piece whose relief is the eye, and the eye's centre on it (the owner's model, measured from
        /// puzzle_pieces.bytes: the pupil's rings, in the piece's own frame, pivot = its centroid).</summary>
        public const string EyePiece = "key-front-1";

        internal static readonly Vector3 OwnerEyeLocal = new(0f, -0.0337f, -0.1062f);

        // a transition's beats (s from its start)
        public const float AssembleEnd = 0.80f, FlashAt = 0.94f, RevealStart = 1.00f, End = 1.90f;
        public const float FlashUp = 0.14f, FlashDown = 0.46f, FlashPeak = 0.9f;   // Q3c: the shine grows out of the eye
        public const float SoftBlend = 0.8f;

        public enum Mode
        {
            Main,
            Away
        }

        /// <summary>A menu button with a piece: its stage-px centre and box (the piece's longest side), its control.</summary>
        public sealed class Slot
        {
            public string Id, Piece;
            public Vector2 Centre;
            public float Box;
            public Selectable Button;
            public float HoverTarget, Hover, Press;

            /// <summary>Q3: the hero (DUEL): it sways instead of turning round.</summary>
            public bool Hero;

            /// <summary>Q3: the piece's own lean (deg about x and z) and its slow turn (deg / s about the leaning axis).</summary>
            public Vector2 Tilt;

            public float Spin;

            /// <summary>Q3: keyboard / gamepad selection (it lights the piece like the pointer).</summary>
            public bool Selected;

            /// <summary>Q3 (read): 1 when the piece rests at its place, 0 while it is away or in flight (the label's alpha).</summary>
            public float Shown = 1f;

            /// <summary>Q3 (read): the piece's float this frame (stage px, y down): the label floats with it.</summary>
            public float Bob;

            public float BobSeed;
        }

        sealed class Item
        {
            public PuzzlePiece P;
            public Transform T;
            public MeshRenderer R;
            public MaterialPropertyBlock B;
            public int Slot = -1;
            public float Seed, Delay, FloatPx, Spin;
            public Vector3 C, A, W, Ph, Axis;
            public Quaternion Rot0;
        }

        struct Pose
        {
            public Vector3 P;
            public Quaternion R;
            public float S, Dim, Hover;
        }

        public readonly List<Slot> Slots = new();

        /// <summary>True while a sheet / popover / hub screen is over the menu (DuelDiskMenuUI.SomethingOver).</summary>
        public Func<bool> Covered;

        /// <summary>Q9l (owner 2026-11-12: the backpack's glitches): the profile card's own group. It fades out (0.35 s, as
        /// the constellations do) while the pieces are away under a sheet, a popover, the bag or a hub screen, and back as
        /// the window goes: in portrait it stood over every sheet's title (BAG's header ran into "Great SaiyaDave" and its
        /// X into the companion's line), in landscape a sheet's frame cut it in two. Snapped in captures and under Battery
        /// Saver.</summary>
        public CanvasGroup Profile;
        float _profileA = 1f;

        void UpdateProfile()
        {
            if (Profile == null) return;
            var cov = false;
            if (Current == Mode.Away)
                try
                {
                    cov = Covered != null && Covered();
                }
                catch
                {
                    cov = false;
                }

            var target = cov ? 0f : 1f;
            var v = MenuV6Clock.Frozen || WrldzTheme.BatterySaver ? target
                : Mathf.MoveTowards(_profileA, target, Time.unscaledDeltaTime / .35f);
            if (Mathf.Abs(v - _profileA) < 1e-4f && Mathf.Abs(Profile.alpha - v) < 1e-4f) return;
            _profileA = v;
            Profile.alpha = v;
        }

        public Mode Current { get; private set; } = Mode.Main;
        public bool Busy => !float.IsNaN(_tStart);
        public bool OwnerModel { get; private set; }
        public int PieceCount => _items.Count;
        public RenderTexture Texture => _rt;

        /// <summary>Q7 (owner, 2026-11-08: "Make sure none of the floating pieces obscure the blinking Umbrax eye on the main
        /// menu"): the stage rect (px, y down) no floating piece may enter, his eye in its breach; set before <see cref="Begin"/>
        /// (an empty rect: none). Each floating loop that would cross it is moved clear once, at build (<see cref="KeepOut"/>),
        /// so the loops stay smooth.</summary>
        public Rect KeepClear;

        /// <summary>Q3: the highlighted pieces' aura (null without its shader).</summary>
        public PuzzleAuras Auras => _auras;
        public Camera Cam => _cam;
        public float FlashAlphaNow { get; private set; }

        /// <summary>Q3: 1 when the menu has settled at rest (the bag fades in as a transition into the menu ends).</summary>
        public float BagShown { get; private set; } = 1f;

        /// <summary>Q3: the flash's centre (screen px) at the last flash frame: the eye's place.</summary>
        public Vector2 FlashCentre { get; private set; }

        /// <summary>Q3: the flash bursts from the eye (false: the plain full-screen flash, its shader missing / compiling).</summary>
        public bool EyeFlash => _burstReady && _burst != null;

        /// <summary>Navigation can run the assemble-and-flash (play mode, the rig built, not Battery Saver).</summary>
        public bool CanTransition => Application.isPlaying && _cam != null && isActiveAndEnabled && !WrldzTheme.BatterySaver;

        /// <summary>Q8: the pieces draw (their shaders compiled) and the view shows them.</summary>
        public bool Drawn => _goldReady && _viewReady && _cam != null && _items.Count > 0;

        Rect _stage;
        MenuLayoutKind _kind;
        RawImage _view;
        Camera _cam;
        RenderTexture _rt;
        Transform _root;
        Material _gold, _viewMat;
        bool _goldReady, _viewReady;
        readonly List<Item> _items = new();
        GameObject _flashGo;
        Image _flash, _blocker;
        PuzzleFlashGraphic _burst;
        Material _burstMat;
        bool _burstReady;
        PuzzleAuras _auras;
        Item _eye;
        float _tStart = float.NaN, _softStart = float.NaN, _awaySince = float.NaN;
        Mode _from, _to, _softFrom;
        Action _atFlash;
        Func<bool> _hold;
        bool _flashed, _pullBack;
        int _rtCheck;
        static readonly Vector3[] Corners = new Vector3[4];
        static readonly int DimId = Shader.PropertyToID("_Dim"), HoverId = Shader.PropertyToID("_Hover"),
            GlowId = Shader.PropertyToID("_Glow"), ShineId = Shader.PropertyToID("_Shine"),
            ExtentId = Shader.PropertyToID("_Extent"), CentreId = Shader.PropertyToID("_Centre"),
            FlashId = Shader.PropertyToID("_Flash"), BurstId = Shader.PropertyToID("_Burst"), ChargeId = Shader.PropertyToID("_Charge");

        // the camera: 22 deg vertical at 9 units; the stage's height is _h0 world units on the z = 0 plane
        const float Dist = 9f, Fov = 22f;
        float _h0;

        float AsmPx => _kind == MenuLayoutKind.Portrait ? 560f : 430f;
        float AsmY => _kind == MenuLayoutKind.Portrait ? .45f : .47f;
        const float AsmZ = -0.5f;

        // ------------------------------------------------------------------ build

        /// <summary>The view on <paramref name="stage"/> at <paramref name="sibling"/> (a stage-sized node); the 3D side is
        /// built by <see cref="Begin"/> once the slots are set.</summary>
        public static PuzzleRig Create(RectTransform stage, Rect stageRect, MenuLayoutKind kind, int sibling)
        {
            var go = new GameObject("PuzzleView", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(stage, false);
            if (sibling >= 0) go.transform.SetSiblingIndex(sibling);
            var rt = go.GetComponent<RectTransform>();
            UiTheme.Stretch(rt);
            var raw = go.GetComponent<RawImage>();
            raw.raycastTarget = false;
            raw.enabled = false;
            var rig = go.AddComponent<PuzzleRig>();
            // Q3: the highlighted pieces' aura, right behind the pieces (its own canvas: it is rebuilt while a piece is lit)
            var auraShader = Application.isPlaying ? CosmosShaders.Get(AuraShader) : null;
            if (auraShader != null)
            {
                rig._auras = PuzzleAuras.Create(stage, auraShader, stageRect, rig);
                rig._auras.transform.SetSiblingIndex(go.transform.GetSiblingIndex());
            }
            rig._view = raw;
            rig._stage = stageRect;
            rig._kind = kind;
            rig._h0 = 2f * Dist * Mathf.Tan(Fov * .5f * Mathf.Deg2Rad);
            return rig;
        }

        public Slot AddSlot(string id, string piece, Vector2 centre, float box, Selectable button)
        {
            var s = new Slot { Id = id, Piece = piece, Centre = centre, Box = box, Button = button, Hero = id == "duel" };
            Slots.Add(s);
            if (button != null) button.gameObject.AddComponent<PuzzleHover>().Bind(s);
            return s;
        }

        /// <summary>Play mode: the camera, the texture, the pieces, the flash. <paramref name="intro"/>: the pieces gather
        /// into the whole puzzle, flash and fly out into the menu (an entrance), else they are at rest in the menu.</summary>
        public void Begin(bool intro)
        {
            if (!Application.isPlaying) return;
            var goldShader = CosmosShaders.Get(GoldShader);
            var viewShader = CosmosShaders.Get(ViewShader);
            if (goldShader == null || viewShader == null)
            {
                Debug.LogWarning("[WRLDZ MenuV6] puzzle shaders missing: the menu keeps its labels without the pieces");
                return;
            }

            _gold = CosmosShaders.Make(goldShader, "PuzzleGold");
            _viewMat = CosmosShaders.Make(viewShader, "PuzzleView");
            _view.material = _viewMat;

            var pieces = PuzzlePieces.Load(out var owner);
            OwnerModel = owner;
            _root = new GameObject("WRLDZ_PuzzleRig3D").transform;
            _root.gameObject.hideFlags = HideFlags.DontSave;
            _root.position = new Vector3(-600f, 400f, 0f);
            _root.gameObject.layer = Layer;

            var camGo = new GameObject("PuzzleCam", typeof(Camera));
            camGo.layer = Layer;
            camGo.transform.SetParent(_root, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -Dist);
            _cam = camGo.GetComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.orthographic = false;
            _cam.fieldOfView = Fov;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 40f;
            _cam.cullingMask = 1 << Layer;
            _cam.depth = -45;
            _cam.allowHDR = false;
            _cam.allowMSAA = true;
            _cam.useOcclusionCulling = false;
            _cam.aspect = _stage.width / Mathf.Max(1f, _stage.height);

            var rng = new System.Random(2026);
            float R() => (float)rng.NextDouble();
            var cols = _kind == MenuLayoutKind.Portrait ? 3 : 5;
            var rows = _kind == MenuLayoutKind.Portrait ? 6 : 3;
            for (var i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];
                var go = new GameObject("Piece_" + p.Name, typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = Layer;
                go.transform.SetParent(_root, false);
                go.GetComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _gold;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                mr.allowOcclusionWhenDynamic = false;
                mr.enabled = false;   // until the gold's passes are compiled (Editor)
                // the floating loop: a jittered grid over the stage, behind the buttons' plane
                var cell = i % (cols * rows);
                var cx = (cell % cols + .2f + .6f * R()) / cols;
                var cy = (cell / cols + .2f + .6f * R()) / rows;
                var it = new Item
                {
                    P = p, T = go.transform, R = mr, B = new MaterialPropertyBlock(), Seed = R(), Delay = .18f * R(),
                    C = new Vector3(cx * _stage.width, cy * _stage.height, 1.0f + 4.5f * R()),
                    A = new Vector3(40f + 80f * R(), 30f + 60f * R(), .3f + .5f * R()),
                    W = new Vector3(Mathf.PI * 2f / (40f + 50f * R()), Mathf.PI * 2f / (40f + 50f * R()),
                        Mathf.PI * 2f / (30f + 40f * R())),
                    Ph = new Vector3(R() * 6.2832f, R() * 6.2832f, R() * 6.2832f),
                    Axis = new Vector3(R() - .5f, R() - .5f, R() - .5f).normalized,
                    Spin = (5f + 7f * R()) * (R() < .5f ? -1f : 1f),
                    Rot0 = Quaternion.Euler(R() * 360f, R() * 360f, R() * 360f),
                    FloatPx = 90f + 80f * R()
                };
                if (it.Axis.sqrMagnitude < 1e-4f) it.Axis = Vector3.up;
                if (KeepClear.width > 0f && KeepClear.height > 0f)
                    it.C = KeepOut.Clear(it.C, it.A, KeepOut.Reach(it.FloatPx, p.Radius), KeepClear, _stage);
                _items.Add(it);
            }

            // the buttons take their pieces by name; a slot whose piece is missing takes the next free one
            for (var s = 0; s < Slots.Count; s++)
                foreach (var it in _items)
                    if (it.Slot < 0 && it.P.Name == Slots[s].Piece)
                    {
                        it.Slot = s;
                        break;
                    }

            for (var s = 0; s < Slots.Count; s++)
            {
                var taken = false;
                foreach (var it in _items)
                    if (it.Slot == s)
                        taken = true;
                if (taken) continue;
                foreach (var it in _items)
                    if (it.Slot < 0 && !IsReserved(it.P.Name))
                    {
                        it.Slot = s;
                        break;
                    }
            }

            foreach (var it in _items)
            {
                if (it.Slot >= 0 && it.Slot < Slots.Count) Slots[it.Slot].BobSeed = it.Seed;
                if (it.P.Name == EyePiece) _eye = it;
            }

            BuildFlash();
            EnsureTexture(true);
            if (intro)
            {
                Current = Mode.Away;
                _tStart = .3f;
                _from = Mode.Away;
                _to = Mode.Main;
                _flashed = false;
            }

            Apply(MenuV6Clock.Now);
        }

        /// <summary>
        /// From the map's assembled puzzle: start already whole, pull the camera back, and let the pieces
        /// fly out to their menu places. The flash has already happened on the map, so this half does not flash again.
        /// Q8: <paramref name="pullBack"/> false keeps the camera where it rests (the whole puzzle at its assembled place and
        /// size: the sky ascent's puzzle hands over there); while <paramref name="hold"/> returns true the puzzle waits whole
        /// (the ascent's white still covers the menu), and the pieces leave once it returns false.
        /// </summary>
        public void PlayDisassemble(bool pullBack = true, Func<bool> hold = null)
        {
            if (!Application.isPlaying || _cam == null || _items.Count == 0 || MenuV6Clock.Frozen) return;
            _from = Mode.Away;
            _to = Mode.Main;
            Current = Mode.Main;
            _flashed = true;
            _atFlash = null;
            _pullBack = pullBack;
            _hold = hold;
            _softStart = float.NaN;
            _tStart = MenuV6Clock.Now - RevealStart;
            Apply(MenuV6Clock.Now);
        }

        bool IsReserved(string piece)
        {
            foreach (var s in Slots)
                if (s.Piece == piece)
                    return true;
            return false;
        }

        void BuildFlash()
        {
            _flashGo = new GameObject("PuzzleFlash", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            _flashGo.hideFlags = HideFlags.DontSave;
            var cv = _flashGo.GetComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 96;   // over the hub screens (MenuShellOverlay 80): the flash covers the screen that opens
            _flash = NewImage(_flashGo.transform, "Flash", new Color(1f, .96f, .86f, 0f), false);
            _blocker = NewImage(_flashGo.transform, "Blocker", new Color(0f, 0f, 0f, 0f), false);
            // Q3: the burst from the eye (the plain flash stays as the fallback while its shader compiles or is missing)
            var fs = CosmosShaders.Get(FlashShader);
            if (fs != null)
            {
                _burstMat = CosmosShaders.Make(fs, "PuzzleFlash");
                var go = new GameObject("FlashBurst", typeof(RectTransform), typeof(CanvasRenderer), typeof(PuzzleFlashGraphic));
                go.transform.SetParent(_flashGo.transform, false);
                go.transform.SetSiblingIndex(_flash.transform.GetSiblingIndex() + 1);
                UiTheme.Stretch(go.GetComponent<RectTransform>());
                _burst = go.GetComponent<PuzzleFlashGraphic>();
                _burst.raycastTarget = false;
                _burst.material = _burstMat;
                _burst.enabled = false;
            }
        }

        static Image NewImage(Transform parent, string name, Color c, bool ray)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            UiTheme.Stretch(go.GetComponent<RectTransform>());
            var img = go.GetComponent<Image>();
            img.sprite = UiFoundation.WhiteSprite();
            img.color = c;
            img.raycastTarget = ray;
            return img;
        }

        void EnsureTexture(bool force)
        {
            if (_cam == null || _view == null) return;
            _view.rectTransform.GetWorldCorners(Corners);
            var hpx = (Corners[1] - Corners[0]).magnitude;   // overlay canvas: world = screen px
            if (hpx < 2f) hpx = Screen.height;
            var h = Mathf.Clamp(Mathf.RoundToInt(hpx), 256, 2160);
            var w = Mathf.Max(64, Mathf.RoundToInt(h * _stage.width / Mathf.Max(1f, _stage.height)));
            if (!force && _rt != null && Mathf.Abs(_rt.height - h) <= 4) return;
            var old = _rt;
            _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
            {
                name = "PuzzleRT",
                antiAliasing = Application.isMobilePlatform ? 2 : 4,
                hideFlags = HideFlags.DontSave
            };
            _rt.Create();
            _cam.targetTexture = _rt;
            _view.texture = _rt;
            if (old != null)
            {
                old.Release();
                Destroy(old);
            }
        }

        // ------------------------------------------------------------------ navigation

        /// <summary>The puzzle forms whole, the screen flashes once, <paramref name="atFlash"/> runs at the flash (open the
        /// next menu there), and the pieces fly out into <paramref name="target"/>. Already running: before its flash the
        /// action joins it; after the flash it runs now. Without the rig (edit mode, saver): it runs now.</summary>
        public void Transition(Action atFlash, Mode target)
        {
            if (!CanTransition)
            {
                Current = target;
                atFlash?.Invoke();
                return;
            }

            var now = MenuV6Clock.Now;
            if (Busy)
            {
                if (!_flashed)
                {
                    _atFlash += atFlash;
                    _to = target;
                    return;
                }

                // after the flash: the next layout is this one, the action runs now
                _to = target;
                Current = target;
                atFlash?.Invoke();
                return;
            }

            _from = SettledMode();
            _to = target;
            _atFlash = atFlash;
            _flashed = false;
            _softStart = float.NaN;
            _tStart = now;
        }

        Mode SettledMode() => Current;

        void Update()
        {
            if (!Application.isPlaying || _cam == null) return;
            var now = MenuV6Clock.Now;
            var dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            foreach (var s in Slots)
            {
                var target = Mathf.Max(s.HoverTarget, s.Selected ? 1f : 0f) * (s.Shown > .5f ? 1f : 0f);
                s.Hover += (target - s.Hover) * (1f - Mathf.Exp(-dt * 12f));
                if (s.Press > 0f && s.HoverTarget <= 0f) s.Press = 0f;
            }

            if (_hold != null)
            {
                // Q8: the disassemble's clock waits at its start (the puzzle whole) while the hold lasts
                var h = false;
                try
                {
                    h = Busy && _hold();
                }
                catch
                {
                    h = false;
                }

                if (h) _tStart = now - RevealStart;
                else _hold = null;
            }

            if (Busy)
            {
                var u = now - _tStart;
                if (!_flashed && u >= FlashAt)
                {
                    _flashed = true;
                    Current = _to;
                    var cb = _atFlash;
                    _atFlash = null;
                    try
                    {
                        cb?.Invoke();
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[WRLDZ MenuV6] the menu behind the flash failed to open: " + ex);
                    }
                }

                if (u >= End) _tStart = float.NaN;
            }
            else
            {
                var cov = false;
                try
                {
                    cov = Covered != null && Covered();
                }
                catch
                {
                    cov = false;
                }

                if (Current == Mode.Main && cov)
                {
                    // something opened without the gate: the pieces drift away under it (no flash)
                    _softFrom = Mode.Main;
                    _softStart = now;
                    Current = Mode.Away;
                    _awaySince = float.NaN;
                }
                else if (Current == Mode.Away && !cov)
                {
                    if (float.IsNaN(_awaySince)) _awaySince = now;
                    else if (now - _awaySince > .12f)
                    {
                        _awaySince = float.NaN;
                        Transition(null, Mode.Main);
                    }
                }
                else _awaySince = float.NaN;
            }

            if (++_rtCheck % 30 == 0) EnsureTexture(false);
            Apply(now);
            UpdateProfile();
        }

        // ------------------------------------------------------------------ poses

        Vector3 World(float sx, float sy, float z)
        {
            var k = (Dist + z) / Dist;
            return new Vector3((sx - _stage.width * .5f) / _stage.height * _h0 * k,
                (_stage.height * .5f - sy) / _stage.height * _h0 * k, z);
        }

        float PerPx(float z) => _h0 / _stage.height * (Dist + z) / Dist;

        /// <summary>The rotation that turns a piece's outward face to the camera (a face that looks straight up or down
        /// is shown three-quarters, so the top-ring piece and the tip read as what they are).</summary>
        public static Quaternion Present(Vector3 face)
        {
            var f = face.sqrMagnitude > 1e-6f ? face.normalized : Vector3.back;
            if (Mathf.Abs(f.y) > .8f) f = (new Vector3(f.x, f.y * .6f, 0f) + Vector3.back * .8f).normalized;
            var up = Mathf.Abs(Vector3.Dot(f, Vector3.up)) > .95f ? Vector3.forward : Vector3.up;
            return Quaternion.Inverse(Quaternion.LookRotation(-f, up));
        }

        /// <summary>Q3b: a resting piece's slow turn (in camera space, before its face is presented): the eye piece sways
        /// (about 26 deg side to side, 6 deg up and down), every other piece turns round in the screen's plane at its
        /// <see cref="Slot.Spin"/> with a gentle wobble (Q3c: 10 deg / 18 deg, so no face swings into the key light and
        /// whites out), so it never stands edge-on under its title.</summary>
        public static class Turn
        {
            public static Quaternion Of(Slot s, float seed, float t)
            {
                if (s.Hero)
                    return Quaternion.Euler(Mathf.Sin(t * .31f + seed * 4f) * 6f + s.Tilt.x,
                        Mathf.Sin(t * .23f + seed * 7f) * 26f, Mathf.Sin(t * .37f + seed * 3f) * 3f + s.Tilt.y);
                return Quaternion.Euler(s.Tilt.x + Mathf.Sin(t * .29f + seed * 5f) * 10f,
                    Mathf.Sin(t * .21f + seed * 7f) * 18f, s.Tilt.y + t * s.Spin + seed * 360f);
            }
        }

        /// <summary>
        /// Q7: keeps the floating loops off a stage rect (his eye). A floating piece's centre runs a Lissajous loop inside
        /// C ± A (<see cref="FloatPose"/>) and its drawn size is its FloatPx on screen whatever its depth (<see cref="World"/>
        /// keeps the screen place), so the loop's box grown by the piece's reach never meeting the rect means the piece never
        /// covers it. A loop that would is moved the shortest way clear, its centre on the stage when it can be (else up to a
        /// reach past its edge).
        /// </summary>
        public static class KeepOut
        {
            /// <summary>How far a piece reaches from its centre on screen (px): its longest side (Extent) is drawn FloatPx long and
            /// it turns about its pivot, so its farthest vertex (<paramref name="radius"/> Extents out, at least .5) can point
            /// anywhere; + 6 % for the perspective of its near side.</summary>
            public static float Reach(float floatPx, float radius) => floatPx * Mathf.Max(.5f, radius) * 1.06f;

            public static bool Meets(Vector3 c, Vector3 a, float reach, Rect k) =>
                c.x + a.x + reach > k.xMin && c.x - a.x - reach < k.xMax &&
                c.y + a.y + reach > k.yMin && c.y - a.y - reach < k.yMax;

            public static Vector3 Clear(Vector3 c, Vector3 a, float reach, Rect k, Rect stage)
            {
                if (!Meets(c, a, reach, k)) return c;
                // the four ways out at full sway: on the stage first, then up to a reach past its edge (a piece may hang off
                // the screen), then any
                var ways = new[]
                {
                    new Vector2(k.xMin - a.x - reach - 1f, c.y), new Vector2(k.xMax + a.x + reach + 1f, c.y),
                    new Vector2(c.x, k.yMin - a.y - reach - 1f), new Vector2(c.x, k.yMax + a.y + reach + 1f)
                };
                foreach (var slack in new[] { 0f, reach, float.MaxValue })
                {
                    var best = Vector2.zero;
                    var bestD = float.MaxValue;
                    foreach (var w in ways)
                    {
                        if (w.x < -slack || w.x > stage.width + slack || w.y < -slack || w.y > stage.height + slack) continue;
                        var d = Mathf.Abs(w.x - c.x) + Mathf.Abs(w.y - c.y);
                        if (d >= bestD) continue;
                        bestD = d;
                        best = w;
                    }

                    if (bestD < float.MaxValue) return new Vector3(best.x, best.y, c.z);
                }

                return c;
            }
        }

        /// <summary>Q7 (tests, captures): the floating pieces (in the menu: the ones that hold no button) whose loop reaches
        /// into <see cref="KeepClear"/> at menu time <paramref name="t"/>, by <see cref="KeepOut.Reach"/>. 0 when no rect is
        /// set or the pieces are not built (edit mode).</summary>
        public int FloatsInKeepClear(float t)
        {
            var k = KeepClear;
            if (k.width <= 0f || k.height <= 0f) return 0;
            var n = 0;
            foreach (var it in _items)
            {
                if (it.Slot >= 0 && it.Slot < Slots.Count) continue;
                var x = it.C.x + it.A.x * Mathf.Sin(t * it.W.x + it.Ph.x);
                var y = it.C.y + it.A.y * Mathf.Sin(t * it.W.y + it.Ph.y);
                var r = KeepOut.Reach(it.FloatPx, it.P.Radius);
                if (x + r > k.xMin && x - r < k.xMax && y + r > k.yMin && y - r < k.yMax) n++;
            }

            return n;
        }

        /// <summary>Q7 (captures): pose every piece at menu time <paramref name="t"/> now (as the next frame would).</summary>
        public void PoseAt(float t)
        {
            if (_cam == null) return;
            Apply(t);
        }

        /// <summary>Q7 (captures): the floating pieces as drawn this pose, measured: each one's mesh projected through the rig's
        /// camera onto the stage (px, y down). Returns how many have a vertex inside <paramref name="r"/> (and how deep, px);
        /// <paramref name="boxes"/> counts the pieces whose projected box merely touches it (a conservative bound: 0 boxes means
        /// certainly clear). Independent of <see cref="KeepOut"/>'s arithmetic.</summary>
        public int DrawnFloatsOver(Rect r, out float worstPx, out int boxes)
        {
            worstPx = 0f;
            boxes = 0;
            if (_cam == null) return 0;
            var n = 0;
            foreach (var it in _items)
            {
                if (it.Slot >= 0 && it.Slot < Slots.Count && Current == Mode.Main) continue;
                if (it.R == null || !it.R.enabled || it.P.Mesh == null) continue;
                var verts = it.P.Mesh.vertices;
                var m = it.T.localToWorldMatrix;
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var v in verts)
                {
                    var vp = _cam.WorldToViewportPoint(m.MultiplyPoint3x4(v));
                    var sx = vp.x * _stage.width;
                    var sy = (1f - vp.y) * _stage.height;
                    if (sx < x0) x0 = sx;
                    if (sx > x1) x1 = sx;
                    if (sy < y0) y0 = sy;
                    if (sy > y1) y1 = sy;
                }

                var ox = Mathf.Min(x1, r.xMax) - Mathf.Max(x0, r.xMin);
                var oy = Mathf.Min(y1, r.yMax) - Mathf.Max(y0, r.yMin);
                if (ox <= 0f || oy <= 0f) continue;
                boxes++;
                // the projected box overlaps: count it only if a vertex itself lands inside (the box of a turned piece is
                // larger than the piece)
                var inside = 0f;
                foreach (var v in verts)
                {
                    var vp = _cam.WorldToViewportPoint(m.MultiplyPoint3x4(v));
                    var sx = vp.x * _stage.width;
                    var sy = (1f - vp.y) * _stage.height;
                    if (sx <= r.xMin || sx >= r.xMax || sy <= r.yMin || sy >= r.yMax) continue;
                    inside = Mathf.Max(inside, Mathf.Min(Mathf.Min(sx - r.xMin, r.xMax - sx), Mathf.Min(sy - r.yMin, r.yMax - sy)));
                }

                if (inside <= 0f) continue;
                n++;
                worstPx = Mathf.Max(worstPx, inside);
            }

            return n;
        }

        /// <summary>Q3: a slot's float this frame (stage px, y down), shared by its piece and its label.</summary>
        public static float BobOf(Slot s, float t) => Mathf.Sin(t * 1.1f + s.BobSeed * 6f) * 5f - s.Hover * 6f;

        Pose MainPose(Item it, float t)
        {
            if (it.Slot < 0 || it.Slot >= Slots.Count) return FloatPose(it, t);
            var s = Slots[it.Slot];
            var hov = s.Hover;
            // Q3: the pieces turn slowly (Q3b: round in the screen's plane, with a gentle wobble, so a piece never stands
            // edge-on under its title; the eye piece only sways, so the eye stays with the player); a highlighted piece eases
            // round to face the player, swaying a little
            var turn = Turn.Of(s, it.Seed, t);
            var held = Quaternion.Euler(Mathf.Sin(t * .53f + it.Seed * 9f) * 4f, Mathf.Sin(t * .41f + it.Seed * 5f) * 7f, 0f);
            var bob = BobOf(s, t);
            return new Pose
            {
                P = World(s.Centre.x, s.Centre.y + bob, -.25f * hov),
                R = Quaternion.Slerp(turn, held, Mathf.SmoothStep(0f, 1f, hov)) * Present(it.P.Face),
                S = s.Box * PerPx(0f) / it.P.Extent * (1f + .12f * hov - .06f * s.Press),
                Dim = 0f,
                Hover = hov
            };
        }

        Pose FloatPose(Item it, float t)
        {
            var x = it.C.x + it.A.x * Mathf.Sin(t * it.W.x + it.Ph.x);
            var y = it.C.y + it.A.y * Mathf.Sin(t * it.W.y + it.Ph.y);
            var z = it.C.z + it.A.z * Mathf.Sin(t * it.W.z + it.Ph.z);
            return new Pose
            {
                P = World(x, y, z),
                R = Quaternion.AngleAxis(t * it.Spin + it.Seed * 360f, it.Axis) * it.Rot0,
                S = it.FloatPx * PerPx(z) / it.P.Extent,
                Dim = 1f
            };
        }

        Pose AsmPose(Item it, float u)
        {
            var s = AsmPx * PerPx(AsmZ);
            var rot = Quaternion.Euler(20f, Mathf.Sin(u * 2.2f) * 6f, 0f);
            return new Pose { P = World(_stage.width * .5f, _stage.height * AsmY, AsmZ) + rot * (it.P.Home * s), R = rot, S = s };
        }

        Pose LayoutPose(Mode m, Item it, float t) => m == Mode.Main ? MainPose(it, t) : FloatPose(it, t);

        static float Ease(float x)
        {
            x = Mathf.Clamp01(x);
            return x < .5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * .5f;
        }

        static Pose Blend(Pose a, Pose b, float e, float seed, float arc)
        {
            var d = b.P - a.P;
            var perp = new Vector3(-d.y, d.x, 0f);
            if (perp.sqrMagnitude > 1e-8f) perp = perp.normalized * (d.magnitude * arc * Mathf.Sin(Mathf.PI * e) * (seed > .5f ? 1f : -1f));
            return new Pose
            {
                P = Vector3.Lerp(a.P, b.P, e) + perp,
                R = Quaternion.Slerp(a.R, b.R, e),
                S = Mathf.Lerp(a.S, b.S, e),
                Dim = Mathf.Lerp(a.Dim, b.Dim, e),
                Hover = Mathf.Lerp(a.Hover, b.Hover, e)
            };
        }

        public static float GlowAt(float u)
        {
            if (u < AssembleEnd - .15f) return 0f;
            if (u < FlashAt) return Mathf.SmoothStep(0f, 1f, (u - (AssembleEnd - .15f)) / (FlashAt - AssembleEnd + .15f));
            return 1f - Mathf.SmoothStep(0f, 1f, (u - FlashAt) / .45f);
        }

        public static float FlashAlpha(float u)
        {
            if (u < FlashAt - FlashUp || u > FlashAt + FlashDown) return 0f;
            if (u <= FlashAt) return FlashPeak * Mathf.SmoothStep(0f, 1f, (u - (FlashAt - FlashUp)) / FlashUp);
            return FlashPeak * (1f - Mathf.SmoothStep(0f, 1f, (u - FlashAt) / FlashDown));
        }

        static float MainOf(Mode m) => m == Mode.Main ? 1f : 0f;

        /// <summary>Q3: the charge of the eye's star before the flash, and its fall after.</summary>
        public static float ChargeAt(float u)
        {
            if (u < AssembleEnd - .1f) return 0f;
            if (u < FlashAt) return Mathf.SmoothStep(0f, 1f, (u - (AssembleEnd - .1f)) / (FlashAt - AssembleEnd + .1f));
            return 1f - Mathf.SmoothStep(0f, 1f, (u - FlashAt) / .3f);
        }

        /// <summary>Q3: the burst's radius (screen diagonals): it leaves the eye just before the flash's peak.</summary>
        public static float BurstAt(float u) => 1.2f * Mathf.SmoothStep(0f, 1f, (u - (FlashAt - .16f)) / .19f);

        void Apply(float now)
        {
            if (_gold == null) return;
            if (!_goldReady) _goldReady = CosmosShaders.PassesReady(_gold, 2);
            if (!_viewReady) _viewReady = CosmosShaders.PassesReady(_viewMat, 1);
            if (!_burstReady && _burstMat != null) _burstReady = CosmosShaders.PassesReady(_burstMat, 1);
            if (_view != null) _view.enabled = _viewReady && _rt != null;

            var busy = Busy;
            var u = busy ? now - _tStart : 0f;
            var glow = busy ? GlowAt(u) : 0f;
            FlashAlphaNow = busy ? FlashAlpha(u) : 0f;
            var eyeFlash = EyeFlash;
            if (_flash != null)
            {
                var fa = eyeFlash ? 0f : FlashAlphaNow;
                var c = _flash.color;
                if (Mathf.Abs(c.a - fa) > .001f) _flash.color = new Color(c.r, c.g, c.b, fa);
            }

            if (_blocker != null && _blocker.raycastTarget != busy) _blocker.raycastTarget = busy;
            var soft = !busy && !float.IsNaN(_softStart);
            var se = soft ? Ease((now - _softStart) / SoftBlend) : 1f;
            if (soft && se >= 1f) _softStart = float.NaN;

            // Q3: how settled the menu is (no per-piece delay): the bag fades in as a transition into the menu ends
            float settled;
            if (busy)
                settled = u < RevealStart
                    ? MainOf(_from) * (1f - Ease(u / (AssembleEnd - .18f)))
                    : MainOf(_to) * Ease((u - RevealStart) / (End - RevealStart - .05f));
            else if (soft) settled = Mathf.Lerp(MainOf(_softFrom), MainOf(Current), se);
            else settled = MainOf(Current);
            BagShown = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, 1f, settled));   // Q3c: eased over ~0.45 s, not popped

            foreach (var it in _items)
            {
                Pose p;
                float mainW;
                if (busy)
                {
                    var asm = AsmPose(it, u);
                    if (u < RevealStart)
                    {
                        var e = Ease((u - it.Delay) / (AssembleEnd - .18f));
                        p = Blend(LayoutPose(_from, it, now), asm, e, it.Seed, .22f);
                        mainW = MainOf(_from) * (1f - e);
                    }
                    else
                    {
                        var e = Ease((u - RevealStart - it.Delay * .8f) / (End - RevealStart - .18f));
                        p = Blend(asm, LayoutPose(_to, it, now), e, it.Seed, .18f);
                        mainW = MainOf(_to) * e;
                    }
                }
                else if (soft)
                {
                    p = Blend(LayoutPose(_softFrom, it, now), LayoutPose(Current, it, now), se, it.Seed, .1f);
                    mainW = Mathf.Lerp(MainOf(_softFrom), MainOf(Current), se);
                }
                else
                {
                    p = LayoutPose(Current, it, now);
                    mainW = MainOf(Current);
                }

                if (it.Slot >= 0 && it.Slot < Slots.Count)
                {
                    // the label shows once its piece has (nearly) landed, and goes as soon as it leaves
                    var sl = Slots[it.Slot];
                    sl.Shown = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.72f, 1f, mainW));
                    sl.Bob = BobOf(sl, now);
                }

                it.T.localPosition = p.P;
                it.T.localRotation = p.R;
                it.T.localScale = Vector3.one * p.S;
                it.B.SetFloat(DimId, p.Dim);
                it.B.SetFloat(HoverId, p.Hover);
                it.B.SetFloat(GlowId, glow);
                it.B.SetFloat(ShineId, p.Hover);
                it.B.SetFloat(ExtentId, it.P.Extent);
                it.R.SetPropertyBlock(it.B);
                it.R.enabled = _goldReady;
            }

            if (_cam != null)
            {
                var z = -Dist;
                if (_pullBack && busy)
                {
                    var e = Ease(Mathf.InverseLerp(RevealStart, End, u));
                    z = Mathf.Lerp(-Dist * 0.40f, -Dist, e);
                }
                else _pullBack = false;

                _cam.transform.localPosition = new Vector3(0f, 0f, z);
            }

            if (_auras != null) _auras.Tick();
            ApplyBurst(busy, u, eyeFlash);
        }

        /// <summary>Q3: the burst's uniforms: centred on the eye's place on screen (the eye piece's pupil, wherever it is).</summary>
        void ApplyBurst(bool busy, float u, bool eyeFlash)
        {
            if (_burst == null) return;
            var charge = busy ? ChargeAt(u) : 0f;
            var on = eyeFlash && busy && (FlashAlphaNow > .001f || charge > .001f);
            if (_burst.enabled != on) _burst.enabled = on;
            if (!on) return;
            var cv = _flashGo.GetComponent<RectTransform>();
            Vector2 screen;
            if (_eye != null && _cam != null && _view != null)
            {
                var local = OwnerModel ? OwnerEyeLocal : _eye.P.Face * .03f;
                var vp = _cam.WorldToViewportPoint(_eye.T.TransformPoint(local));
                _view.rectTransform.GetWorldCorners(Corners);
                screen = new Vector2(Mathf.Lerp(Corners[0].x, Corners[2].x, vp.x), Mathf.Lerp(Corners[0].y, Corners[2].y, vp.y));
            }
            else screen = new Vector2(Screen.width * .5f, Screen.height * .5f);

            FlashCentre = screen;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(cv, screen, null, out var lp);
            var r = cv.rect;
            _burstMat.SetVector(CentreId, new Vector4(lp.x, lp.y, Mathf.Sqrt(r.width * r.width + r.height * r.height), 0f));
            _burstMat.SetFloat(FlashId, FlashAlphaNow);
            _burstMat.SetFloat(BurstId, BurstAt(u));
            _burstMat.SetFloat(ChargeId, charge);
        }

        void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
            foreach (var it in _items)
                if (it.P != null && it.P.Mesh != null)
                    Destroy(it.P.Mesh);
            _items.Clear();
            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
            }

            if (_gold != null) Destroy(_gold);
            if (_viewMat != null) Destroy(_viewMat);
            if (_burstMat != null) Destroy(_burstMat);
            if (_flashGo != null) Destroy(_flashGo);
            if (_auras != null) Destroy(_auras.gameObject);
        }
    }

    /// <summary>A menu control's pointer and selection, read by its puzzle slot (hover lifts and lights the piece, a
    /// press sinks it; Q3: a keyboard / gamepad selection lights it too). The control's own handlers are untouched.</summary>
    public sealed class PuzzleHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
        IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        PuzzleRig.Slot _slot;

        public void Bind(PuzzleRig.Slot slot) => _slot = slot;

        public void OnPointerEnter(PointerEventData e)
        {
            if (_slot != null) _slot.HoverTarget = 1f;
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (_slot == null) return;
            _slot.HoverTarget = 0f;
            _slot.Press = 0f;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_slot != null) _slot.Press = 1f;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (_slot != null) _slot.Press = 0f;
        }

        public void OnSelect(BaseEventData e)
        {
            // a click selects its button too: only a keyboard / gamepad selection lights the piece (the pointer has hover)
            if (_slot != null && !(e is PointerEventData)) _slot.Selected = true;
        }

        public void OnDeselect(BaseEventData e)
        {
            if (_slot != null) _slot.Selected = false;
        }
    }

    /// <summary>
    /// Q3: the gold aura behind each highlighted piece (WRLDZ/UI/PuzzleAura: a soft halo, slow rays, winking glints), one
    /// quad per lit slot at its piece's place (with its float). On its own nested canvas, rebuilt only while a piece is lit
    /// (and once as the last one goes out), so the stage's canvas never re-batches for it.
    /// </summary>
    public sealed class PuzzleAuras : CosmosGraphic
    {
        PuzzleRig _rig;
        bool _wasLit;

        public int LitCount { get; private set; }

        public static PuzzleAuras Create(RectTransform stage, Shader s, Rect stageRect, PuzzleRig rig)
        {
            var go = Node(stage, "PuzzleAura");
            var cv = go.AddComponent<Canvas>();   // nested: its rebuilds re-batch only the aura
            cv.overrideSorting = false;
            cv.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
            var g = go.AddComponent<PuzzleAuras>();
            g.Frame = stageRect;
            g._rig = rig;
            g.Own = CosmosShaders.Make(s, "PuzzleAura");
            g.raycastTarget = false;
            g.SetMaterialDirty();
            return g;
        }

        float Intensity(PuzzleRig.Slot s) => Mathf.Clamp01(s.Hover) * Mathf.Clamp01(s.Shown);

        /// <summary>Called by the rig after its poses: rebuild while anything is lit.</summary>
        public void Tick()
        {
            if (_rig == null) return;
            var lit = false;
            foreach (var s in _rig.Slots)
                if (Intensity(s) > .004f)
                {
                    lit = true;
                    break;
                }

            if (lit || _wasLit) SetVerticesDirty();
            _wasLit = lit;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            LitCount = 0;
            if (!Ready || _rig == null) return;
            var u = Unit;
            foreach (var s in _rig.Slots)
            {
                var k = Intensity(s);
                if (k <= .004f) continue;
                var size = s.Box * (s.Hero ? 1.3f : 1.5f) * .5f * u;   // Q3c: hugging the piece (subtle)
                var c = Local(s.Centre.x, s.Centre.y + s.Bob);
                var a = new Vector4(k * .85f, Mathf.Repeat(s.BobSeed * 7.31f, 1f), 0f, 0f);
                var i = vh.currentVertCount;
                vh.AddVert(V(c + new Vector3(-size, -size), Color.white, new Vector2(-1f, -1f), a, Vector4.zero));
                vh.AddVert(V(c + new Vector3(-size, size), Color.white, new Vector2(-1f, 1f), a, Vector4.zero));
                vh.AddVert(V(c + new Vector3(size, size), Color.white, new Vector2(1f, 1f), a, Vector4.zero));
                vh.AddVert(V(c + new Vector3(size, -size), Color.white, new Vector2(1f, -1f), a, Vector4.zero));
                vh.AddTriangle(i, i + 1, i + 2);
                vh.AddTriangle(i + 2, i + 3, i);
                LitCount++;
            }
        }
    }

    /// <summary>Q3: the flash's burst quad (the whole flash canvas); WRLDZ/UI/PuzzleFlash draws it from its uniforms.</summary>
    public sealed class PuzzleFlashGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            var c = (Color32)Color.white;
            vh.AddVert(new Vector3(r.xMin, r.yMin), c, Vector2.zero);
            vh.AddVert(new Vector3(r.xMin, r.yMax), c, Vector2.up);
            vh.AddVert(new Vector3(r.xMax, r.yMax), c, Vector2.one);
            vh.AddVert(new Vector3(r.xMax, r.yMin), c, Vector2.right);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }
}
