using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q7 (owner, 2026-11-08): "The transition from the main menu to the world map should be the puzzle assembling, flashing,
    /// then show a sky before zooming downward to the world map. Think the Skyrim skills menu transition."
    /// <para>
    /// The menu's own transition assembles the puzzle and flashes (<see cref="PuzzleRig.Transition"/>); at the flash this
    /// overlay takes the screen (white), the world map loads under it, and then:
    /// the white clears to the sky (the menu's universe, <see cref="CosmosSky"/>: its nebula, stars and constellations), the
    /// sky holds a moment, and the view tilts down out of it (the sky slides up, Skyrim's leaving the skills sky): the night
    /// air lightens to a horizon glow and the map comes up from under it, first at a grazing angle and far below (squashed
    /// and small), then straight down as the map zooms in to street level (<see cref="MapZoom"/>, <see cref="PitchY"/>, read
    /// and <see cref="MapScale"/>, read by OverworldUI.MapEnterCo). The overlay lives across the scene load (DontDestroyOnLoad) and removes itself.
    /// </para>
    /// Every value is a function of the time since the map's first settled frame (<see cref="ScrubT"/> holds it for
    /// captures). Without the map (a sign-in bounce to Boot) the sky simply fades.
    /// </summary>
    public sealed class SkyDescent : MonoBehaviour
    {
        public const int SortOrder = 900;

        // the beats (s from the map's first settled frame)
        public const float FadeEnd = .35f, PanStart = .60f, PanDur = 1.35f, ZoomStart = 1.22f, ZoomDur = 1.05f;
        public const float End = 2.35f;

        /// <summary>The strip: the sky (one stage tall) and the air under it (<see cref="AirK"/> stages, its top
        /// <see cref="AirTop"/> stages down, under the sky's lower edge).</summary>
        public const float AirTop = .85f, AirK = .9f;

        /// <summary>The map's zoom starts this far down (its scale at the cue) and its squash at the grazing angle.</summary>
        public const float MapFrom = .3f, PitchFrom = .5f;

        static SkyDescent _live;

        /// <summary>Captures: the timeline's time, held (NaN: real time).</summary>
        public static float ScrubT = float.NaN;

        /// <summary>True from <see cref="Begin"/> until the overlay has gone.</summary>
        public static bool Running => _live != null;

        /// <summary>True once the map has loaded and settled under the white (the timeline runs).</summary>
        public static bool Started => _live != null && _live._started;

        /// <summary>0 until the zoom's cue (the horizon past the middle), then 1 at its end. 1 when not running.</summary>
        public static float MapZoom => _live == null ? 1f : _live._zoom;

        /// <summary>The map's scale: <see cref="MapFrom"/> (far below) until the cue, eased in and out to 1. 1 when not
        /// running.</summary>
        public static float MapScale => _live == null ? 1f : ScaleAt(_live._zoom);

        public static float ScaleAt(float zoom) => Mathf.Lerp(MapFrom, 1f, Smoother(zoom));

        /// <summary>The map's vertical squash (the camera's pitch): <see cref="PitchFrom"/> at the grazing angle, 1 looking
        /// straight down. 1 when not running.</summary>
        public static float PitchY => _live == null ? 1f : _live._pitch;

        Action _load;
        RectTransform _canvas, _frame, _strip;
        Image _flash, _blocker;
        CanvasGroup _skyGroup;
        Vector2 _stage;
        float _t0, _zoom, _pitch = PitchFrom;
        bool _started, _map = true;

        /// <summary>At the menu's flash: the overlay (white), then <paramref name="load"/> (the map's scene load) a frame later.
        /// Edit mode: <paramref name="load"/> at once; one already running: nothing (it loads the map itself).</summary>
        public static void Begin(Action load)
        {
            if (!Application.isPlaying)
            {
                load?.Invoke();
                return;
            }

            // one already running loads the map itself (a second WORLD MAP press before the flash: Enter on the selected
            // button chains onto the rig's flash too)
            if (_live != null) return;

            SkyDescent d = null;
            try
            {
                var canvas = WrldzTheme.Canvas("SkyDescentCanvas", SortOrder, aspect: true);
                DontDestroyOnLoad(canvas.gameObject);
                d = canvas.gameObject.AddComponent<SkyDescent>();
                d._load = load;
                d.Build(canvas);
                _live = d;
                d.StartCoroutine(d.Run());
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] the sky descent did not build, the map loads plainly: " + ex.Message);
                if (d != null) Destroy(d.gameObject);
                _live = null;
                load?.Invoke();
            }
        }

        void Build(RectTransform canvas)
        {
            _canvas = canvas;
            var land = Screen.width >= Screen.height;
            _stage = land ? MenuAspect.LandStage : new Vector2(1080f, 2340f);
            var kind = land ? MenuLayoutKind.Landscape : MenuLayoutKind.Portrait;

            // the frame: one stage, scaled to cover the screen (LateUpdate)
            _frame = new GameObject("SkyFrame", typeof(RectTransform)).GetComponent<RectTransform>();
            _frame.SetParent(canvas, false);
            _frame.anchorMin = _frame.anchorMax = new Vector2(.5f, .5f);
            _frame.pivot = new Vector2(.5f, .5f);
            _frame.sizeDelta = _stage;
            _skyGroup = _frame.gameObject.AddComponent<CanvasGroup>();
            _skyGroup.blocksRaycasts = false;
            _skyGroup.interactable = false;

            _strip = BuildStrip(_frame, _stage, kind);

            // taps wait for the map; the flash over everything
            _blocker = Full("Blocker", new Color(0f, 0f, 0f, 0f), true);
            _flash = Full("Flash", new Color(1f, .98f, .92f, .8f), false);
        }

        /// <summary>The strip that slides (Q8: shared with <see cref="SkyAscent"/>): the sky on top (one stage tall, the menu's
        /// universe), the air under it (<see cref="AirK"/> stages, its top <see cref="AirTop"/> stages down), its top on
        /// <paramref name="frame"/>'s top. Its anchoredPosition.y is the pan: 0 the sky fills the frame, <paramref name="stage"/>.y x
        /// (AirTop + AirK) the strip has left past the top.</summary>
        internal static RectTransform BuildStrip(RectTransform frame, Vector2 stage, MenuLayoutKind kind)
        {
            var strip = new GameObject("SkyStrip", typeof(RectTransform)).GetComponent<RectTransform>();
            strip.SetParent(frame, false);
            strip.anchorMin = new Vector2(0f, 1f);
            strip.anchorMax = new Vector2(1f, 1f);
            strip.pivot = new Vector2(.5f, 1f);
            strip.sizeDelta = new Vector2(0f, stage.y * (AirTop + AirK));
            strip.anchoredPosition = Vector2.zero;

            // the sky clips to its own rect (RectMask2D): the star shader places the background stars itself, wrapped round a
            // stage-sized window on the canvas's centre (MenuV6CosmosStars kind 0), so a star the pan carries past the top
            // comes back at the bottom; clipped to the moving sky, every star moves with it and the wrapped ones stay hidden
            var sky = new GameObject("Sky", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            sky.SetParent(strip, false);
            sky.anchorMin = new Vector2(0f, 1f);
            sky.anchorMax = new Vector2(1f, 1f);
            sky.pivot = new Vector2(.5f, 1f);
            sky.sizeDelta = new Vector2(0f, stage.y);
            sky.anchoredPosition = Vector2.zero;
            try
            {
                CosmosSky.Build(sky, new Rect(0f, 0f, stage.x, stage.y), kind);
            }
            catch (Exception ex)
            {
                // the plain night (the air's own top colour) when the universe cannot build
                Debug.LogWarning("[WRLDZ MenuV6] the sky strip's sky is plain: " + ex.Message);
                var plain = new GameObject("PlainSky", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                plain.transform.SetParent(sky, false);
                plain.sprite = UiFoundation.WhiteSprite();
                plain.color = SkyAir.Night;
                plain.raycastTarget = false;
                UiTheme.Stretch(plain.rectTransform);
            }

            var air = new GameObject("Air", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkyAir)).GetComponent<SkyAir>();
            air.transform.SetParent(strip, false);
            air.raycastTarget = false;
            var ar = air.rectTransform;
            ar.anchorMin = new Vector2(0f, 1f);
            ar.anchorMax = new Vector2(1f, 1f);
            ar.pivot = new Vector2(.5f, 1f);
            ar.sizeDelta = new Vector2(0f, stage.y * AirK);
            ar.anchoredPosition = new Vector2(0f, -stage.y * AirTop);
            return strip;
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

        IEnumerator Run()
        {
            // one frame of white on screen, then the map's scene loads under it
            yield return null;
            SetFlash(1f);
            yield return null;
            var loaded = false;
            void OnLoaded(Scene s, LoadSceneMode m) => loaded = true;
            SceneManager.sceneLoaded += OnLoaded;
            try
            {
                _load?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] the map's load failed under the sky: " + ex);
                loaded = true;
                _map = false;
            }

            var w = Time.unscaledTime;
            while (!loaded && Time.unscaledTime - w < 6f) yield return null;
            SceneManager.sceneLoaded -= OnLoaded;

            // the map's first frames (its builds) stay under the white: wait for three calm frames (at most 1.2 s)
            var calm = 0;
            w = Time.unscaledTime;
            while (calm < 3 && Time.unscaledTime - w < 1.2f)
            {
                yield return null;
                calm = Time.unscaledDeltaTime < .05f ? calm + 1 : 0;
            }

            // the white clears to the sky now; the tilt waits for the map itself: on a phone the map's bootstrap first asks for
            // the location permission (up to ~16 s, OverworldBootstrap), so the sky holds at the end of its hold until the
            // map is built (at most MapWait s); a bounce to another scene (sign-in) fades the sky instead
            _t0 = Time.unscaledTime;
            _started = true;
            var ready = _map && MapUp();
            w = Time.unscaledTime;
            while (true)
            {
                if (_map && SceneManager.GetActiveScene().name != WRLDZ.Core.AppSession.SceneOverworld) _map = false;
                if (_map && !ready)
                {
                    ready = MapUp();
                    // the tilt starts now (the hold, if it ran out, starts over from its end)
                    if (ready && Time.unscaledTime - _t0 > PanStart) _t0 = Time.unscaledTime - PanStart;
                    else if (!ready && Time.unscaledTime - w > MapWait) _map = false;
                }

                var t = Now;
                if (_map && !ready && float.IsNaN(ScrubT)) t = Mathf.Min(t, PanStart);
                Apply(t);
                if (float.IsNaN(ScrubT) && t >= (_map ? End : FadeEnd + .45f)) break;
                yield return null;
            }

            _live = null;
            Destroy(gameObject);
        }

        float Now => !float.IsNaN(ScrubT) ? ScrubT : Time.unscaledTime - _t0;

        /// <summary>The longest the sky waits for the map (s): longer than the bootstrap's permission waits (10 + 6 s).</summary>
        public const float MapWait = 22f;

        static bool MapUp() => FindAnyObjectByType<OverworldUI>() != null;

        void SetFlash(float a)
        {
            if (_flash != null) _flash.color = new Color(1f, .98f, .92f, Mathf.Clamp01(a));
        }

        static float Smoother(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * u * (u * (u * 6f - 15f) + 10f);
        }

        /// <summary>The pan's eased progress at <paramref name="t"/> (0 at rest in the sky, 1 when the strip has left).</summary>
        public static float PanAt(float t) => Smoother((t - PanStart) / PanDur);

        /// <summary>The map's zoom progress at <paramref name="t"/> (0 before the cue).</summary>
        public static float ZoomAt(float t) => Mathf.Clamp01((t - ZoomStart) / ZoomDur);

        /// <summary>The map's squash at <paramref name="t"/>: it straightens through the pan's second half.</summary>
        public static float PitchAt(float t) =>
            Mathf.Lerp(PitchFrom, 1f, Mathf.SmoothStep(0f, 1f, (PanAt(t) - .45f) / .55f));

        void Apply(float t)
        {
            SetFlash(t < FadeEnd ? 1f - MenuMotion.OutCubic(t / FadeEnd) : 0f);
            if (!_map)
            {
                // no map under it: the sky fades out where it is
                if (_skyGroup != null) _skyGroup.alpha = 1f - Mathf.Clamp01((t - FadeEnd) / .45f);
                if (_blocker != null) _blocker.raycastTarget = false;
                _zoom = 1f;
                _pitch = 1f;
                return;
            }

            var e = PanAt(t);
            if (_strip != null) _strip.anchoredPosition = new Vector2(0f, e * _stage.y * (AirTop + AirK));
            _zoom = ZoomAt(t);
            _pitch = PitchAt(t);
            if (_blocker != null) _blocker.raycastTarget = t < PanStart + PanDur * .6f;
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
        }
    }

    /// <summary>
    /// Q7: the air under the descent's sky, top to bottom: clear at the top (the sky shows), the deep night, a violet haze,
    /// the horizon's warm glow (the city's light on the air), the night again in the map's own ground colour, then clear
    /// (the map shows). Hard-edged cloud bands lit from below cross the haze (the menus' cel look).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SkyAir : MaskableGraphic
    {
        /// <summary>The map's night underlay (OverworldUI's MapRoot), so the air ends on the map's own ground.</summary>
        public static readonly Color Night = new(.04f, .06f, .12f, 1f);

        /// <summary>(position 0 top .. 1 bottom, colour) down the air.</summary>
        public static readonly (float y, Color c)[] Stops =
        {
            // opaque before the sky's own lower edge (AirTop + AirK x .167 = one stage down), so nothing under it shows
            (0f, new Color(.024f, .032f, .078f, 0f)),
            (.12f, new Color(.028f, .04f, .105f, 1f)),
            (.34f, new Color(.06f, .08f, .21f, 1f)),
            (.50f, new Color(.16f, .15f, .34f, 1f)),
            (.565f, new Color(.34f, .25f, .40f, 1f)),
            (.60f, new Color(.80f, .58f, .46f, 1f)),
            (.615f, new Color(1f, .83f, .54f, 1f)),   // the horizon's glow
            (.635f, new Color(.72f, .47f, .40f, 1f)),
            (.675f, new Color(.27f, .19f, .30f, 1f)),
            (.72f, new Color(.12f, .11f, .22f, 1f)),
            (.82f, Night),
            (1f, new Color(Night.r, Night.g, Night.b, 0f)),
        };

        /// <summary>(centre 0..1 down the air, thickness, left, right as stage fractions, alpha) cloud bands.</summary>
        static readonly (float y, float h, float x0, float x1, float a)[] Clouds =
        {
            (.40f, .018f, -.05f, .46f, .55f),
            (.45f, .012f, .52f, 1.05f, .45f),
            (.53f, .022f, .18f, .78f, .5f),
            (.56f, .010f, -.05f, .30f, .4f),
        };

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (r.width <= 0f || r.height <= 0f) return;
            float Y(float f) => r.yMax - f * r.height;   // stops run top to bottom
            // the gradient: one band per pair of stops, full width
            for (var i = 0; i + 1 < Stops.Length; i++)
            {
                var a = Stops[i];
                var b = Stops[i + 1];
                Band(vh, r.xMin, r.xMax, Y(a.y), Y(b.y), a.c, b.c, 0f);
            }

            // the cloud bands: a dark body, its underside lit by the horizon, tapered ends
            foreach (var c in Clouds)
            {
                var x0 = r.xMin + c.x0 * r.width;
                var x1 = r.xMin + c.x1 * r.width;
                var yc = Y(c.y);
                var h = c.h * r.height;
                var body = new Color(.10f, .09f, .20f, c.a);
                var lit = new Color(.86f, .58f, .48f, c.a * .9f);
                Band(vh, x0, x1, yc + h * .5f, yc - h * .15f, body, body, (x1 - x0) * .18f);
                Band(vh, x0, x1, yc - h * .15f, yc - h * .5f, lit, new Color(lit.r, lit.g, lit.b, 0f), (x1 - x0) * .22f);
            }
        }

        /// <summary>A horizontal band from <paramref name="yTop"/> to <paramref name="yLow"/>, colour top to bottom, its ends
        /// tapered over <paramref name="taper"/> px (0: square ends).</summary>
        static void Band(VertexHelper vh, float x0, float x1, float yTop, float yLow, Color top, Color low, float taper)
        {
            var i = vh.currentVertCount;
            void V(float x, float y, Color c)
            {
                var v = UIVertex.simpleVert;
                v.position = new Vector3(x, y, 0f);
                v.color = c;
                vh.AddVert(v);
            }

            if (taper <= 0f)
            {
                V(x0, yTop, top);
                V(x1, yTop, top);
                V(x1, yLow, low);
                V(x0, yLow, low);
                vh.AddTriangle(i, i + 1, i + 2);
                vh.AddTriangle(i + 2, i + 3, i);
                return;
            }

            Color Clear(Color c) => new(c.r, c.g, c.b, 0f);
            // three columns: the faded left end, the body, the faded right end
            float[] xs = { x0, x0 + taper, x1 - taper, x1 };
            for (var k = 0; k < 4; k++)
            {
                var edge = k == 0 || k == 3;
                V(xs[k], yTop, edge ? Clear(top) : top);
                V(xs[k], yLow, edge ? Clear(low) : low);
            }

            for (var k = 0; k < 3; k++)
            {
                var a = i + k * 2;
                vh.AddTriangle(a, a + 2, a + 3);
                vh.AddTriangle(a + 3, a + 1, a);
            }
        }
    }
}
