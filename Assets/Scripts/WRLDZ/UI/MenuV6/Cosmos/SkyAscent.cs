using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q8 (owner, 2026-11-09): "implement an appropriate transition effect for the world map button on the main menu as the
    /// main menu button on the world map." The map's puzzle button plays the menu's WORLD MAP transition
    /// (<see cref="SkyDescent"/>) backwards, Skyrim's skills menu opening: the map falls away and tips to a grazing angle (the
    /// view rising off the street), the night air and the horizon's glow come down over it and the menu's sky fills the
    /// screen, while the button's puzzle rises with the view to the place where the menu's whole puzzle rests. In the sky the
    /// puzzle charges and flashes from its eye (the menu's own flash), the main menu loads under the white, and its puzzle,
    /// waiting whole in that same place (<see cref="PuzzleRig.PlayDisassemble"/> with a hold), flies apart into the menu's
    /// buttons as the white clears.
    /// <para>
    /// The map's zoom and squash are the descent's own curves read backwards (<see cref="MapScale"/>, <see cref="PitchY"/>, read
    /// by OverworldUI). Every value up to the flash is a function of the time since the tap (<see cref="ScrubT"/> holds it for
    /// captures). The overlay lives across the scene load (DontDestroyOnLoad) and removes itself; without the menu (a sign-in
    /// bounce) the white simply clears, and if nothing loads the map comes back as it was (<see cref="LoadFailed"/>).
    /// </para>
    /// <para>
    /// P5 (owner 2026-11-12, the universe boot title): <see cref="FromTitle"/> is the same hand-off from the title's TOUCH. The
    /// title's puzzle already rests where the menu's whole puzzle rests (<see cref="RestSquare"/>), so there is no rise and no
    /// descent strip (the title's own sky stays under the overlay): the clock starts <see cref="TitleLead"/> s before the flash's
    /// peak, the puzzle charges and flashes from its eye, and the menu loads under the white.
    /// </para>
    /// </summary>
    public sealed class SkyAscent : MonoBehaviour
    {
        public const int SortOrder = SkyDescent.SortOrder;

        // the beats (s from the tap); the descent's curves run backwards over its own length (descent time = Mirror - s)
        public const float Mirror = SkyDescent.End;

        /// <summary>The sky fills the frame (the descent's tilt starts there, backwards).</summary>
        public const float SkyIn = Mirror - SkyDescent.PanStart;

        /// <summary>The button's puzzle rises from the dock to the menu's place.</summary>
        public const float RiseStart = .05f, RiseEnd = 1.65f;

        /// <summary>The charge starts here (PuzzleRig's transition time AssembleEnd - .1), so the flash peaks at
        /// <see cref="Peak"/> on the rig's own curves.</summary>
        public const float ChargeStart = 1.85f;

        public const float Peak = ChargeStart + PuzzleRig.FlashAt - (PuzzleRig.AssembleEnd - .1f);

        /// <summary>P5: from the title's TOUCH to the flash's peak (s): the clock of <see cref="FromTitle"/> starts at
        /// <see cref="TitleStart"/>, just before the glow rises (PuzzleRig.GlowAt from s ≈ 1.80).</summary>
        public const float TitleLead = .45f, TitleStart = Peak - TitleLead;

        /// <summary>The white's fade once the menu's puzzle shows (its own flash tail takes over), and without the menu.</summary>
        public const float ClearMenu = .2f, ClearOther = .45f;

        /// <summary>The texture side the rising puzzle draws at (the medallions' is 512).</summary>
        public const int RiseResolution = 1024;

        /// <summary>Where the menu's whole puzzle rests when it starts to fly apart: PuzzleRig's assembled pose at u =
        /// RevealStart (rotation (20, 4.85, 0)), the owner's pieces projected through the rig's camera (q8/puzzle_sil.py): the
        /// drawn puzzle's centre (stage px, y down) and height, landscape and portrait.</summary>
        static readonly Vector3 RigLand = new(949.1f, 463.0f, 347.8f), RigPort = new(533.4f, 993.0f, 453.5f);

        /// <summary>The medallion's puzzle facing the camera at <see cref="FaceYaw"/>, projected through AssembledPuzzle's camera
        /// (the same script): its height, and its centre from the texture's left and top, as fractions of the texture.</summary>
        const float MedalH = .4231f, MedalCx = .4842f, MedalCy = .4625f;

        /// <summary>The rig's resting yaw at RevealStart (sin(1.0 x 2.2) x 6 deg): the rising puzzle turns to it.</summary>
        public const float FaceYaw = 4.85f;

        /// <summary>P5: the square (stage px, y down) a medallion fills so that its puzzle, facing at <see cref="FaceYaw"/>, draws
        /// exactly over the menu's whole puzzle at rest (the rest's centre and height through the medallion's own fractions):
        /// landscape ≈ 822 px centred (962, 494), portrait ≈ 1072 px centred (550, 1033). The universe title places its puzzle
        /// here, and the rising puzzle ends here.</summary>
        public static Rect RestSquare(MenuLayoutKind kind)
        {
            var rig = kind == MenuLayoutKind.Landscape ? RigLand : RigPort;
            var side = rig.z / MedalH;
            var cx = rig.x + (.5f - MedalCx) * side;
            var cy = rig.y + (.5f - MedalCy) * side;
            return new Rect(cx - side * .5f, cy - side * .5f, side, side);
        }

        static SkyAscent _live;

        /// <summary>Captures: the time since the tap, held (NaN: real time). Only the part before the flash scrubs. P5: from the
        /// title it is the same beat (the title's tap sits at <see cref="TitleStart"/>).</summary>
        public static float ScrubT = float.NaN;

        /// <summary>True from <see cref="Begin"/> until the overlay has gone.</summary>
        public static bool Running => _live != null;

        /// <summary>True until the white starts to clear over the loaded menu: its puzzle waits whole (PuzzleMenu).</summary>
        public static bool Holding => _live != null && _live._holding;

        /// <summary>True once the overlay's own puzzle has taken the button's place (the map hides its button).</summary>
        public static bool Lifted => _live != null && _live._lifted;

        /// <summary>The menu did not load (the map is still there): the map restores itself under the clearing white.</summary>
        public static bool LoadFailed => _live != null && _live._failed;

        /// <summary>The map's scale: 1 at the tap, the descent's far scale (<see cref="SkyDescent.MapFrom"/>) once the view has
        /// risen. 1 when not running.</summary>
        public static float MapScale => _live == null ? 1f : _live._scale;

        /// <summary>The map's vertical squash (the view's pitch): 1 at the tap, <see cref="SkyDescent.PitchFrom"/> at the grazing
        /// angle. 1 when not running.</summary>
        public static float PitchY => _live == null ? 1f : _live._pitch;

        /// <summary>The map's full-size 3D bodies (the street duelists, the player) fade out over this long from the tap (the
        /// descent fades them in over .25 s once it lands).</summary>
        public const float BodiesFade = .25f;

        /// <summary>The map's bodies' alpha now (1 when not running).</summary>
        public static float BodiesAlpha => _live == null ? 1f : 1f - Mathf.Clamp01(_live._s / BodiesFade);

        Action _load;
        RectTransform _canvas, _frame, _strip, _layer, _from;
        RawImage _puzzle;
        PuzzleFlashGraphic _burst;
        Material _burstMat;
        bool _burstReady;
        Image _white, _blocker;
        CanvasGroup _skyGroup;
        Vector2 _stage, _p0, _p1;
        float _s0, _s1, _t0, _s, _scale = 1f, _pitch = 1f;
        bool _land, _holding = true, _lifted, _failed;

        /// <summary>P5: started by the title's TOUCH (<see cref="FromTitle"/>): no strip, the clock from <see cref="TitleStart"/>.</summary>
        bool _fromTitle;

        float _sStart;

        static readonly int CentreId = Shader.PropertyToID("_Centre"), FlashId = Shader.PropertyToID("_Flash"),
            BurstId = Shader.PropertyToID("_Burst"), ChargeId = Shader.PropertyToID("_Charge");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _live = null;
            ScrubT = float.NaN;
        }

        /// <summary>At the map's puzzle button: the overlay, the rise, the flash, then <paramref name="load"/> (the main menu's
        /// scene load) under the white. <paramref name="from"/>: the button's puzzle (its rect is where the rising puzzle
        /// starts; null: no rising puzzle). Null when it cannot run (edit mode, or it failed to build: the caller keeps its own
        /// way to the menu); the running one when one is already running.</summary>
        public static SkyAscent Begin(RectTransform from, Action load) => Launch(from, load, false);

        /// <summary>P5: at the universe title's TOUCH: <paramref name="from"/> is the title's puzzle, already at
        /// <see cref="RestSquare"/>; no strip, the charge and the flash ≈ <see cref="TitleLead"/> s after the tap, then
        /// <paramref name="load"/> under the white. Null when it cannot run (the title then takes its D8 hand-off); the running
        /// one when one is already running.</summary>
        public static SkyAscent FromTitle(RectTransform from, Action load) => Launch(from, load, true);

        static SkyAscent Launch(RectTransform from, Action load, bool fromTitle)
        {
            if (!Application.isPlaying) return null;
            if (_live != null) return _live;
            SkyAscent a = null;
            try
            {
                var canvas = WrldzTheme.Canvas("SkyAscentCanvas", SortOrder, aspect: true);
                DontDestroyOnLoad(canvas.gameObject);
                a = canvas.gameObject.AddComponent<SkyAscent>();
                a._load = load;
                a._from = from;
                a._fromTitle = fromTitle;
                a._sStart = fromTitle ? TitleStart : 0f;
                a.Build(canvas);
                _live = a;
                a.StartCoroutine(a.Run());
                return a;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] the sky ascent did not build, the menu loads the old way: " + ex.Message);
                if (a != null) Destroy(a.gameObject);
                _live = null;
                AssembledPuzzle.FaceYaw = float.NaN;
                AssembledPuzzle.ExtraGlow = 0f;
                return null;
            }
        }

        void Build(RectTransform canvas)
        {
            _canvas = canvas;
            // the menu's own plan (MenuAspect: landscape past 1.15:1), which its canvas scaler and its puzzle's rest follow
            _land = MenuAspect.IsLandscape;
            _stage = _land ? MenuAspect.LandStage : new Vector2(1080f, 2340f);
            var kind = _land ? MenuLayoutKind.Landscape : MenuLayoutKind.Portrait;

            // the sky: one stage covering the screen (LateUpdate), its strip parked past the top (the descent's end). P5: not
            // from the title, which already shows the universe under the overlay
            if (!_fromTitle)
            {
                _frame = new GameObject("SkyFrame", typeof(RectTransform)).GetComponent<RectTransform>();
                _frame.SetParent(canvas, false);
                _frame.anchorMin = _frame.anchorMax = new Vector2(.5f, .5f);
                _frame.pivot = new Vector2(.5f, .5f);
                _frame.sizeDelta = _stage;
                _skyGroup = _frame.gameObject.AddComponent<CanvasGroup>();
                _skyGroup.blocksRaycasts = false;
                _skyGroup.interactable = false;
                _strip = SkyDescent.BuildStrip(_frame, _stage, kind);
                _strip.anchoredPosition = new Vector2(0f, StripTravel);
            }

            // over the sky: the rising puzzle, then the flash's burst from its eye
            _layer = new GameObject("AscentLayer", typeof(RectTransform)).GetComponent<RectTransform>();
            _layer.SetParent(canvas, false);
            UiTheme.Stretch(_layer);
            _layer.pivot = new Vector2(.5f, .5f);
            if (_from != null)
            {
                _puzzle = AssembledPuzzle.Medallion(_layer, "AscentPuzzle", 0f);
                if (_puzzle != null)
                {
                    var r = _puzzle.rectTransform;
                    r.anchorMin = r.anchorMax = new Vector2(.5f, .5f);
                    r.pivot = new Vector2(.5f, .5f);
                    _puzzle.gameObject.SetActive(false);   // until its first place is known (the next frame)
                    var view = AssembledPuzzle.Current;
                    if (view != null) view.SetResolution(RiseResolution);
                    AssembledPuzzle.FaceYaw = FaceYaw;
                }
            }

            var fs = CosmosShaders.Get(PuzzleRig.FlashShader);
            if (fs != null)
            {
                _burstMat = CosmosShaders.Make(fs, "AscentFlash");
                var go = new GameObject("AscentBurst", typeof(RectTransform), typeof(CanvasRenderer), typeof(PuzzleFlashGraphic));
                go.transform.SetParent(_layer, false);
                UiTheme.Stretch(go.GetComponent<RectTransform>());
                _burst = go.GetComponent<PuzzleFlashGraphic>();
                _burst.raycastTarget = false;
                _burst.material = _burstMat;
                _burst.enabled = false;
            }

            // taps wait for the menu; the white over everything
            _blocker = Full("Blocker", new Color(0f, 0f, 0f, 0f), true);
            _white = Full("Flash", new Color(1f, .98f, .92f, 0f), false);
        }

        Image Full(string name, Color c, bool ray)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(_canvas, false);
            img.sprite = UiFoundation.WhiteSprite();
            img.color = c;
            img.raycastTarget = ray;
            UiTheme.Stretch(img.rectTransform);
            return img;
        }

        float StripTravel => _stage.y * (SkyDescent.AirTop + SkyDescent.AirK);

        float Now => !float.IsNaN(ScrubT) ? ScrubT : _sStart + (Time.unscaledTime - _t0);

        /// <summary>The rising puzzle's two places (in the layer's units): the button's medallion as the map draws it, and the
        /// texture that puts the medallion's puzzle over the menu's resting puzzle (the menu's stage fits its canvas whole,
        /// MenuAspect.StageScale, on the same aspect-plan scaler).</summary>
        void ResolveRects()
        {
            if (_puzzle == null || _from == null || _layer == null) return;
            var c = new Vector3[4];
            _from.GetWorldCorners(c);   // the map's HUD is a Screen Space Overlay canvas: world = screen px
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, (c[0] + c[2]) * .5f, null, out _p0)) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, c[0], null, out var lo);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, c[2], null, out var hi);
            _s0 = Mathf.Max(8f, Mathf.Min(Mathf.Abs(hi.x - lo.x), Mathf.Abs(hi.y - lo.y)));

            var rest = RestSquare(_land ? MenuLayoutKind.Landscape : MenuLayoutKind.Portrait);
            var side = rest.width;   // stage px
            var cx = rest.center.x;
            var cy = rest.center.y;
            var k = MenuAspect.StageScale(_canvas, _stage);
            _p1 = new Vector2((cx - _stage.x * .5f) * k, (_stage.y * .5f - cy) * k);
            _s1 = side * k;
            _puzzle.gameObject.SetActive(true);
            _lifted = true;
        }

        static float Smoother(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * u * (u * (u * 6f - 15f) + 10f);
        }

        /// <summary>PuzzleRig's transition time at <paramref name="s"/> (its charge-and-flash curves).</summary>
        public static float RigU(float s) => PuzzleRig.AssembleEnd - .1f + (s - ChargeStart);

        /// <summary>The rising puzzle's progress at <paramref name="s"/> (0 at the button, 1 at the menu's place).</summary>
        public static float RiseAt(float s) => Smoother((s - RiseStart) / (RiseEnd - RiseStart));

        /// <summary>The strip's pan at <paramref name="s"/>: 1 parked past the top, 0 the sky fills the frame.</summary>
        public static float PanAt(float s) => s >= SkyIn ? 0f : SkyDescent.PanAt(Mirror - s);

        void Apply(float s)
        {
            _s = s;
            var t = Mirror - s;
            if (_strip != null) _strip.anchoredPosition = new Vector2(0f, PanAt(s) * StripTravel);
            _scale = SkyDescent.ScaleAt(SkyDescent.ZoomAt(t));
            _pitch = SkyDescent.PitchAt(t);

            var u = RigU(s);
            Vector2 centre;
            float size;
            if (_puzzle != null && _lifted)
            {
                var e = RiseAt(s);
                centre = Vector2.Lerp(_p0, _p1, e);
                size = Mathf.Lerp(_s0, _s1, e);
                var r = _puzzle.rectTransform;
                r.anchoredPosition = centre;
                r.sizeDelta = new Vector2(size, size);
            }
            else
            {
                // no rising puzzle: the flash still bursts from where the menu's puzzle rests
                var rig = _land ? RigLand : RigPort;
                var k = _canvas != null ? MenuAspect.StageScale(_canvas, _stage) : 1f;
                centre = new Vector2((rig.x - _stage.x * .5f) * k, (_stage.y * .5f - rig.y) * k);
                size = 0f;
            }

            AssembledPuzzle.ExtraGlow = s < ChargeStart - .2f ? 0f : PuzzleRig.GlowAt(u) * .85f;
            var flash = s < ChargeStart - .2f ? 0f : PuzzleRig.FlashAlpha(u);
            var charge = s < ChargeStart - .2f ? 0f : PuzzleRig.ChargeAt(u);
            if (_burst != null && !_burstReady) _burstReady = CosmosShaders.PassesReady(_burstMat, 1);
            var burstOn = _burst != null && _burstReady && (flash > .001f || charge > .001f);
            if (_burst != null && _burst.enabled != burstOn) _burst.enabled = burstOn;
            if (burstOn)
            {
                var eye = EyeAt(centre, size);
                var lr = _layer.rect;
                _burstMat.SetVector(CentreId, new Vector4(eye.x, eye.y, Mathf.Sqrt(lr.width * lr.width + lr.height * lr.height), 0f));
                _burstMat.SetFloat(FlashId, flash);
                _burstMat.SetFloat(BurstId, PuzzleRig.BurstAt(u));
                _burstMat.SetFloat(ChargeId, charge);
            }

            // the plain white stands in for the burst while its shader compiles (or without it)
            SetWhite(burstOn ? 0f : flash);
        }

        /// <summary>The puzzle's eye in the layer's units: the eye piece's pupil through the medallion's camera, else the
        /// medallion's puzzle centre.</summary>
        Vector2 EyeAt(Vector2 centre, float size)
        {
            if (size <= 0f) return centre;
            var view = AssembledPuzzle.Current;
            if (view != null && view.EyeViewport(out var vp))
                return centre + new Vector2((vp.x - .5f) * size, (vp.y - .5f) * size);
            return centre + new Vector2((MedalCx - .5f) * size, (.5f - MedalCy) * size);
        }

        void SetWhite(float a)
        {
            if (_white != null) _white.color = new Color(1f, .98f, .92f, Mathf.Clamp01(a));
        }

        IEnumerator Run()
        {
            _t0 = Time.unscaledTime;
            Apply(_sStart);
            // one frame: the canvases lay out, then the button's rect can be read
            yield return null;
            ResolveRects();
            while (true)
            {
                var s = Now;
                Apply(s);
                if (float.IsNaN(ScrubT) && s >= Peak) break;
                yield return null;
            }

            // the flash's peak: all white, the sky and the puzzle off, then the main menu loads under it
            SetWhite(1f);
            if (_burst != null) _burst.enabled = false;
            if (_frame != null) _frame.gameObject.SetActive(false);
            if (_puzzle != null) _puzzle.gameObject.SetActive(false);
            AssembledPuzzle.ExtraGlow = 0f;
            yield return null;

            var loaded = false;
            var threw = false;
            void OnLoaded(Scene sc, LoadSceneMode m) => loaded = true;
            SceneManager.sceneLoaded += OnLoaded;
            // P5: a loader may rebuild the menu where it is (the title's capture: no scene loads); a menu rig that was not
            // there before the load counts as the menu. Neither the boot scene nor the map has one, so the real loads wait
            // for their scene as before
            var rigBefore = _fromTitle ? FindAnyObjectByType<PuzzleRig>() : null;
            try
            {
                _load?.Invoke();
            }
            catch (Exception ex)
            {
                // nothing will load: the white clears over the map at once (the descent's own failure path)
                Debug.LogWarning("[WRLDZ MenuV6] the main menu's load failed under the sky: " + ex);
                threw = true;
            }

            var w = Time.unscaledTime;
            var inPlace = NewMenuRig(rigBefore);
            while (!loaded && !threw && !inPlace && Time.unscaledTime - w < 6f)
            {
                yield return null;
                inPlace = NewMenuRig(rigBefore);
            }

            SceneManager.sceneLoaded -= OnLoaded;
            _failed = threw || (!loaded && !inPlace);
            var menu = inPlace || (loaded && SceneManager.GetActiveScene().name == WRLDZ.Core.AppSession.SceneMainMenu);

            // the menu's first frames (its builds) stay under the white: three calm frames (at most 1.2 s), then its puzzle drawing
            // (at most 2 s more: its shaders may still compile)
            var calm = 0;
            w = Time.unscaledTime;
            while (calm < 3 && Time.unscaledTime - w < 1.2f)
            {
                yield return null;
                calm = Time.unscaledDeltaTime < .05f ? calm + 1 : 0;
            }

            if (menu)
            {
                w = Time.unscaledTime;
                while (Time.unscaledTime - w < 2f)
                {
                    var rig = FindAnyObjectByType<PuzzleRig>();
                    if (rig == null || rig.Drawn) break;   // no rig: the Stone menu (nothing waits whole)
                    yield return null;
                }
            }

            // the white clears: over the menu its puzzle's own flash tail takes over and the pieces fly out (the hold ends);
            // elsewhere (a sign-in bounce, or the map still there) it simply fades
            _holding = false;
            if (_blocker != null) _blocker.raycastTarget = false;
            var dur = menu ? ClearMenu : ClearOther;
            w = Time.unscaledTime;
            while (Time.unscaledTime - w < dur)
            {
                SetWhite(1f - MenuMotion.OutCubic((Time.unscaledTime - w) / dur));
                yield return null;
            }

            Destroy(gameObject);
        }

        /// <summary>P5: from the title only, a menu rig the load built in place (one that is not <paramref name="before"/>).</summary>
        bool NewMenuRig(PuzzleRig before)
        {
            if (!_fromTitle) return false;
            var rig = FindAnyObjectByType<PuzzleRig>();
            return rig != null && rig != before;
        }

        void LateUpdate()
        {
            if (_canvas == null || _frame == null) return;
            var r = _canvas.rect;
            if (r.width < 2f || r.height < 2f) return;
            var k = Mathf.Max(r.width / _stage.x, r.height / _stage.y);
            if (Mathf.Abs(_frame.localScale.x - k) > 1e-4f) _frame.localScale = new Vector3(k, k, 1f);
        }

        void OnDestroy()
        {
            if (_live == this) _live = null;
            AssembledPuzzle.FaceYaw = float.NaN;
            AssembledPuzzle.ExtraGlow = 0f;
            var view = AssembledPuzzle.Current;
            if (view != null) view.SetResolution(AssembledPuzzle.BaseResolution);
            if (_burstMat != null) Destroy(_burstMat);
        }
    }
}
