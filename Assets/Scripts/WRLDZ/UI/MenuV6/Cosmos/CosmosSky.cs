using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.UI.Shell;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q1 (owner, 2026-11-01): the main menu's background becomes "black styled space with stars ... a sprawling active
    /// universe in the background, the stars moving, with constellations looping, forming different famous duel monsters
    /// with the stars lights": Kuriboh, Winged Kuriboh, Darkuriboh, Dark Magician, Dark Magician of Chaos and Blue-Eyes
    /// White Dragon, the stars lit "according to the original artworks of the cards".
    /// <list type="bullet">
    /// <item><see cref="CosmosNebula"/>: the near-black ground, a slow nebula and a galaxy band.</item>
    /// <item><see cref="CosmosStarField"/>: three drifting star layers (they wrap round the stage), shooting stars and
    /// galaxies (Q3: the sky moves more). Q9k (owner 2026-11-11: "a more realistic depth and quality to the space
    /// background"): a power-law brightness spread, star temperatures, round halos, diffraction spikes on the brightest
    /// few, more faint stars and small clusters along the galaxy band, far and mid stars dimmed behind the nebula's dust,
    /// and a slight pointer parallax between the layers.</item>
    /// <item><see cref="ConstellationField"/>: Q3 (owner: "more dynamic with constellations rotating through different
    /// monsters ... increase transparency of the duel monster constellations as they should not be so obtrusive but part of
    /// the background"): two lanes, a new figure every 7 s, each living 14 s (so two are up at once, far apart), looping
    /// through all six; its stars ignite, its lines draw between lit stars, a very faint ghost of the original art rises
    /// behind them, the whole figure turns slowly and drifts with the sky, then fades.
    /// The stars and lines come from Data/constellations.json, baked from each card's original artwork (the subject's
    /// outline and the boundaries of its large colour regions; every star takes the art's colour under it). The ghost is
    /// the artwork's cut-out, local only (the gitignored local art folder, Cosmos/: ripped pixels stay out of the public repo).
    /// Q9k (owner: "Improve the quality of the constellations"): each figure is simplified at load into a star chart
    /// (<see cref="ConstellationChart"/>: its outline and main features in ~44 stars), drawn as thin cream-gold threads
    /// with gaps round brighter key stars, a bright tip running along each line as it draws, placed in open sky.</item>
    /// </list>
    /// Everything moves on the global <c>_WrldzCosmosT</c> = <see cref="MenuV6Clock.Now"/> (frozen in captures, so a still
    /// is a pure function of the menu clock); the meshes are built once (a figure's mesh once per appearance).
    /// Battery Saver: the sky holds still at <see cref="SaverTime"/> (the figures at <see cref="ConstellationField.SaverFigureTime"/>,
    /// both fully drawn).
    /// </summary>
    public sealed class CosmosSky : MonoBehaviour
    {
        public const string NebulaShaderName = "WRLDZ/UI/CosmosSky";
        public const string StarShaderName = "WRLDZ/UI/CosmosStars";
        public const string DataFile = "constellations";
        public const string GhostRoot = MenuV6Art.LocalRoot + "Cosmos/ghost_";
        public const float SaverTime = 8f;

        /// <summary>Q9k: the near layer's largest pointer parallax (stage px); mid half, far a quarter.</summary>
        public const float ParallaxPx = 10f;

        public static readonly int TimeId = Shader.PropertyToID("_WrldzCosmosT");

        /// <summary>Q9k: the eased pointer parallax (stage px, y up) the star shader reads.</summary>
        public static readonly int ParallaxId = Shader.PropertyToID("_WrldzCosmosPx");

        /// <summary>Tests: behave as if the cosmos shaders were missing (the plain dark ground).</summary>
        public static bool ForceNoShaders;

        public Rect StageRect { get; private set; }
        public MenuLayoutKind Kind { get; private set; }
        public CosmosNebula Nebula { get; private set; }
        public Image Ground { get; private set; }
        public CosmosStarField Stars { get; private set; }
        public ConstellationField Figures { get; private set; }

        /// <summary>Q3: the second constellation lane (the odd appearances).</summary>
        public ConstellationField Figures2 { get; private set; }

        /// <summary>The menu time the sky shows (Battery Saver: held).</summary>
        public static float SkyTime => WrldzTheme.BatterySaver ? SaverTime : MenuV6Clock.Now;

        /// <summary>Build the sky as the first children of <paramref name="host"/> (a stage-sized group: the Room).</summary>
        public static CosmosSky Build(RectTransform host, Rect stageRect, MenuLayoutKind kind)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            var canvas = host.GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                canvas = canvas.rootCanvas;
                canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 |
                                                   AdditionalCanvasShaderChannels.TexCoord2;
            }

            var go = new GameObject("Cosmos", typeof(RectTransform));
            go.transform.SetParent(host, false);
            go.transform.SetSiblingIndex(0);
            var rt = go.GetComponent<RectTransform>();
            UiTheme.Stretch(rt);
            var sky = go.AddComponent<CosmosSky>();
            sky.StageRect = stageRect;
            sky.Kind = kind;
            Shader.SetGlobalFloat(TimeId, SkyTime);

            // the opaque ground first: a flat near-black under everything (also the whole sky when the shaders are missing)
            var ground = new GameObject("CosmosGround", typeof(RectTransform), typeof(Image));
            ground.transform.SetParent(rt, false);
            UiTheme.Stretch(ground.GetComponent<RectTransform>());
            sky.Ground = ground.GetComponent<Image>();
            sky.Ground.sprite = UiFoundation.WhiteSprite();
            sky.Ground.color = new Color(0.010f, 0.012f, 0.035f, 1f);
            sky.Ground.raycastTarget = false;

            // Q9k2: how many stage px one unit of this sky's stage rect is (1 on the menu's own stage; a slate's window is
            // laid out in its canvas's units)
            var px = StagePxPerUnit(host, stageRect);
            sky.StagePx = px;

            var neb = ForceNoShaders ? null : CosmosShaders.Get(NebulaShaderName);
            if (neb != null)
            {
                sky.Nebula = CosmosNebula.Create(rt, neb, stageRect);
                // Q9k2: a thin window (the map dock's band) keeps its quiet near-black: the nebula scales to the window's
                // short side, so on a band its dust lanes shrink into a busy mottle (Q5e kept the band quiet)
                var thin = ThinNebulaAlpha(Mathf.Min(stageRect.width, stageRect.height) * px);
                if (thin < 1f) sky.Nebula.color = new Color(1f, 1f, 1f, thin);
            }

            var star = ForceNoShaders ? null : CosmosShaders.Get(StarShaderName);
            if (star != null)
            {
                sky.Stars = CosmosStarField.Create(rt, star, stageRect);
                var set = ConstellationSet.Load();
                if (set != null && set.Monsters.Count > 0)
                {
                    // Q9k2: a lane whose figures would be knots (under ConstellationField.MinFigurePx tall) is not built
                    if (ConstellationField.LaneDraws(stageRect, kind, set, 0, px))
                        sky.Figures = ConstellationField.Create(rt, star, stageRect, kind, set, 0, px);
                    if (ConstellationField.LaneDraws(stageRect, kind, set, 1, px))
                        sky.Figures2 = ConstellationField.Create(rt, star, stageRect, kind, set, 1, px);
                }
            }

            return sky;
        }

        /// <summary>Q9k2: stage px per unit of this sky's stage rect.</summary>
        public float StagePx { get; private set; } = 1f;

        /// <summary>Q9k2: a window whose short side is under this (stage px) is a thin band: its nebula fades. Q9k3: 164.</summary>
        public const float ThinSkyPx = 164f;

        /// <summary>Q9k2: the short side (stage px) at which a band's nebula is gone (the ramp's foot). Q9k3: 99.</summary>
        public const float ThinSkyFloorPx = 99f;

        /// <summary>
        /// Q9k2: the nebula's alpha in a window whose short side is <paramref name="shortPx"/> stage px: 1 from
        /// <see cref="ThinSkyPx"/> up (every sheet, slate and the menu unchanged: their short sides are 244 px or more),
        /// fading linearly to 0 at <see cref="ThinSkyFloorPx"/> (the shader draws premultiplied, so the alpha fades the nebula
        /// over the opaque near-black ground). Q9k3: matched to the approved Q9j band. The map dock's median luminance
        /// between its icons (8-bit, Rec. 709) follows about 1.4 + 7.5 x alpha (landscape .094 → 1.9, 1 → 8.3; portrait
        /// .539 → 6.2, 1 → 10.1); Q9j's 3.4 / 9.7 want about .27 / 1. This ramp gives the landscape dock (116.6 stage px)
        /// .27 and the portrait dock (157.6) .90 (Q9k2: .094 and .539, a flat navy darker than Q9j).
        /// </summary>
        public static float ThinNebulaAlpha(float shortPx)
        {
            if (shortPx >= ThinSkyPx) return 1f;
            return Mathf.Clamp01((shortPx - ThinSkyFloorPx) / (ThinSkyPx - ThinSkyFloorPx));
        }

        /// <summary>Q9k2: the menu's own stage sizes (landscape, portrait): a sky built on one is a full-stage sky.</summary>
        public static bool IsStageSized(Rect r) =>
            (Mathf.Abs(r.width - MenuAspect.LandStage.x) < 1f && Mathf.Abs(r.height - MenuAspect.LandStage.y) < 1f) ||
            (Mathf.Abs(r.width - 1080f) < 1f && Mathf.Abs(r.height - 2340f) < 1f);

        /// <summary>Q9k2: stage px per unit of <paramref name="stage"/> as <paramref name="host"/> lays it out: 1 for a full-stage
        /// sky (its units are the stage's px); a window's units are its canvas's, so: host units per stage-rect unit x canvas
        /// units per host unit / canvas units per stage px (SheetDraw.CanvasK).</summary>
        public static float StagePxPerUnit(RectTransform host, Rect stage)
        {
            if (host == null || IsStageSized(stage)) return 1f;
            var cv = host.GetComponentInParent<Canvas>();
            var root = cv != null ? cv.rootCanvas.transform as RectTransform : null;
            if (root == null) return 1f;
            var ck = SheetDraw.CanvasK(host);
            var m = root.worldToLocalMatrix * host.localToWorldMatrix;
            var kl = m.MultiplyVector(Vector3.right).magnitude;
            var r = host.rect;
            var u = stage.width > 1f && r.width > 1f ? r.width / stage.width : 1f;
            var px = u * kl / Mathf.Max(1e-4f, ck);
            return float.IsNaN(px) || float.IsInfinity(px) || px < 1e-3f ? 1f : px;
        }

        /// <summary>Q9k2: the eased pointer parallax this frame (stage px, y up; the star shader's _WrldzCosmosPx).</summary>
        internal static Vector2 Parallax => _parallax;

        float _k = -1f;
        Vector2 _size;
        Vector2 _origin = new(float.NaN, float.NaN);

        void LateUpdate()
        {
            Shader.SetGlobalFloat(TimeId, SkyTime);
            UpdateParallax();
            // the stars' vertices reach the shader in canvas units: send the stage's scale in them (MenuV6Stage.Fit's k)
            var cv = GetComponentInParent<Canvas>();
            if (cv == null) return;
            var m = cv.rootCanvas.transform.worldToLocalMatrix * transform.localToWorldMatrix;
            var k = m.MultiplyVector(Vector3.right).magnitude;
            // Q9k2: and again when the window itself resizes (the VS slate's sky is built before its canvas scaler applies)
            var size = ((RectTransform)transform).rect.size;
            if (k > 0f && (Mathf.Abs(k - _k) >= 1e-4f || (size - _size).sqrMagnitude > 0.01f))
            {
                _k = k;
                _size = size;
                if (Stars != null) Stars.SetStageScale(k);
                if (Figures != null) Figures.SetStageScale(k);
                if (Figures2 != null) Figures2.SetStageScale(k);
                // the nebula's dust lanes and band follow the same live window as the stars that share them
                if (Nebula != null && size.x > 1f && size.y > 1f) Nebula.SetAspect(size.x / size.y);
            }

            // Q9k: and the stage's centre in them, so the background stars wrap round this sky's own window (a sheet's
            // off-centre window, the map dock's band, a panning descent strip keep their stars)
            Vector2 o = m.MultiplyPoint3x4(((RectTransform)transform).rect.center);
            if (Mathf.Abs(o.x - _origin.x) < 0.01f && Mathf.Abs(o.y - _origin.y) < 0.01f) return;
            _origin = o;
            if (Stars != null) Stars.SetStageOrigin(o);
        }

        static int _parallaxFrame = -1;
        static Vector2 _parallax;

        /// <summary>Q9k: a slight parallax between the star layers that follows the pointer (eased; once per frame for
        /// every sky). None in edit mode, in captures (a frozen clock or a forced surface), under Battery Saver, on touch
        /// devices, or when there is no pointer.</summary>
        static void UpdateParallax()
        {
            if (_parallaxFrame == Time.frameCount) return;
            _parallaxFrame = Time.frameCount;
            var still = !Application.isPlaying || MenuV6Clock.Frozen || MenuAspect.IsForced || WrldzTheme.BatterySaver ||
                        Application.isMobilePlatform;
            var target = Vector2.zero;
            if (!still)
            {
                var p = WRLDZ.Core.WrldzInput.MousePosition;
                if (p != Vector2.zero && Screen.width > 0 && Screen.height > 0)
                {
                    var n = new Vector2(Mathf.Clamp(p.x / Screen.width * 2f - 1f, -1f, 1f),
                        Mathf.Clamp(p.y / Screen.height * 2f - 1f, -1f, 1f));
                    target = -n * ParallaxPx;
                }
            }

            if (still) _parallax = Vector2.zero;
            else _parallax = Vector2.Lerp(_parallax, target, 1f - Mathf.Exp(-Mathf.Min(Time.unscaledDeltaTime, 0.1f) / 0.45f));
            Shader.SetGlobalVector(ParallaxId, new Vector4(_parallax.x, _parallax.y, 0f, 0f));
        }
    }

    /// <summary>Finds a cosmos / puzzle shader once (null when it is missing or has errors) and gates its first draw
    /// on the Editor's async compile (the P7 cyan-placeholder rule: <see cref="CelSmokeVariants.Ready"/>).</summary>
    public static class CosmosShaders
    {
        static readonly Dictionary<string, Shader> Found = new();

        public static Shader Get(string name)
        {
            if (Found.TryGetValue(name, out var s) && s != null) return s;
            Shader sh = null;
            try
            {
                sh = Shader.Find(name);
                if (sh != null && (!sh.isSupported || HasError(sh))) sh = null;
            }
            catch
            {
                sh = null;
            }

            if (sh != null) Found[name] = sh;
            return sh;
        }

        public static Material Make(Shader s, string name)
        {
            if (s == null) return null;
            return new Material(s) { name = name, hideFlags = HideFlags.HideAndDontSave };
        }

        /// <summary>The Editor: the material's first <paramref name="passes"/> passes are compiled for what it draws now
        /// (else each is asked for once, async); a player: always.</summary>
        public static bool PassesReady(Material m, int passes)
        {
            if (m == null) return false;
#if UNITY_EDITOR
            if (CelSmokeVariants.ForceNotReady) return false;
            try
            {
                var ok = true;
                for (var p = 0; p < passes && p < m.passCount; p++)
                {
                    if (UnityEditor.ShaderUtil.IsPassCompiled(m, p)) continue;
                    UnityEditor.ShaderUtil.CompilePass(m, p, false);
                    ok &= UnityEditor.ShaderUtil.IsPassCompiled(m, p);
                }

                return ok;
            }
            catch (Exception)
            {
                return true;
            }
#else
            return true;
#endif
        }

        static bool HasError(Shader s)
        {
#if UNITY_EDITOR
            try
            {
                return UnityEditor.ShaderUtil.ShaderHasError(s);
            }
            catch
            {
                return false;
            }
#else
            return false;
#endif
        }

        public static void Reset() => Found.Clear();
    }

    /// <summary>A graphic drawn by its own cosmos material: no quad until that material's pass is compiled (Editor).</summary>
    public abstract class CosmosGraphic : MaskableGraphic
    {
        [NonSerialized] protected Material Own;
        [NonSerialized] protected Rect Frame;
        [NonSerialized] bool _ready;

        public override Material material
        {
            get => Own != null ? Own : base.material;
            set => base.material = value;
        }

        protected bool Ready
        {
            get
            {
                if (_ready) return true;
                _ready = Own == null || CelSmokeVariants.Ready(Own);
                return _ready;
            }
        }

        protected virtual void Update()
        {
            if (!_ready && Ready) SetVerticesDirty();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Own == null) return;
            if (Application.isPlaying) Destroy(Own);
            else DestroyImmediate(Own);
            Own = null;
        }

        /// <summary>The stage's scale in canvas units (the shader's _Rect.z). Q9k2: and its size in this graphic's local units
        /// (the shader's _Rect.xy: the stars wrap, the meteors start and the galaxies fade inside it), read live: equal to
        /// <see cref="Frame"/> as built, larger when the window grows after its sky was built (the VS slate).</summary>
        public void SetStageScale(float k)
        {
            if (Own == null) return;
            var r = rectTransform.rect;
            var w = r.width > 1f ? r.width : Frame.width;
            var h = r.height > 1f ? r.height : Frame.height;
            Own.SetVector("_Rect", new Vector4(w, h, k, 0f));
        }

        /// <summary>Q9k: the stage's centre in root-canvas units (the star shader's _Origin: its stars wrap round it).</summary>
        public void SetStageOrigin(Vector2 o)
        {
            if (Own != null) Own.SetVector("_Origin", new Vector4(o.x, o.y, 0f, 0f));
        }

        /// <summary>Stage px (x right, y down) to this graphic's local space (it covers the stage, pivot centre).</summary>
        protected Vector3 Local(float sx, float sy)
        {
            var r = rectTransform.rect;
            return new Vector3(r.xMin + sx / Frame.width * r.width, r.yMax - sy / Frame.height * r.height, 0f);
        }

        /// <summary>Stage px per local unit (1 when the graphic's rect is the stage size).</summary>
        protected float Unit => Frame.width > 0f ? rectTransform.rect.width / Frame.width : 1f;

        protected static UIVertex V(Vector3 p, Color32 c, Vector2 corner, Vector4 a, Vector4 b)
        {
            var v = UIVertex.simpleVert;
            v.position = p;
            v.color = c;
            v.uv0 = new Vector4(corner.x, corner.y, 0f, 0f);
            v.uv1 = a;
            v.uv2 = b;
            return v;
        }

        protected static void Quad(VertexHelper vh, Vector3 c, Color32 col, Vector4 a, Vector4 b)
        {
            Quad(vh, c, col, a, b, 0f, 0f);
        }

        /// <summary>Q9k: a quad whose four corners share <paramref name="c"/> (the shader spreads them), with uv0.zw.</summary>
        protected static void Quad(VertexHelper vh, Vector3 c, Color32 col, Vector4 a, Vector4 b, float z, float w)
        {
            var i = vh.currentVertCount;
            vh.AddVert(Vz(V(c, col, new Vector2(-1f, -1f), a, b), z, w));
            vh.AddVert(Vz(V(c, col, new Vector2(-1f, 1f), a, b), z, w));
            vh.AddVert(Vz(V(c, col, new Vector2(1f, 1f), a, b), z, w));
            vh.AddVert(Vz(V(c, col, new Vector2(1f, -1f), a, b), z, w));
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }

        static UIVertex Vz(UIVertex v, float z, float w)
        {
            v.uv0 = new Vector4(v.uv0.x, v.uv0.y, z, w);
            return v;
        }

        protected static GameObject Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(parent, false);
            UiTheme.Stretch(go.GetComponent<RectTransform>());
            return go;
        }
    }

    /// <summary>The nebula ground: one full-stage quad drawn by WRLDZ/UI/CosmosSky.</summary>
    public sealed class CosmosNebula : CosmosGraphic
    {
        /// <summary>Q3: the nebula flows 2.4x as fast as Q1's (the owner: "more dynamic").</summary>
        public const float NebulaSpeed = 2.4f;

        public static CosmosNebula Create(Transform parent, Shader s, Rect stage)
        {
            var g = Node(parent, "CosmosNebula").AddComponent<CosmosNebula>();
            g.Frame = stage;
            g.Own = CosmosShaders.Make(s, "CosmosNebula");
            if (g.Own != null)
            {
                g.Own.SetFloat("_Aspect", stage.width / Mathf.Max(1f, stage.height));
                g.Own.SetFloat("_Speed", NebulaSpeed);
            }
            g.raycastTarget = false;
            g.SetMaterialDirty();
            return g;
        }

        /// <summary>Q9k2: the window's live aspect (W / H; its quad spans the rect with uv 0..1), kept equal to the stars'
        /// (CosmosGraphic.SetStageScale), so the dust lanes the stars dim under are the ones the nebula draws.</summary>
        public void SetAspect(float aspect)
        {
            if (Own != null && aspect > 1e-3f) Own.SetFloat("_Aspect", aspect);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!Ready) return;
            var r = rectTransform.rect;
            var c = (Color32)color;
            vh.AddVert(new Vector3(r.xMin, r.yMin), c, new Vector2(0f, 0f));
            vh.AddVert(new Vector3(r.xMin, r.yMax), c, new Vector2(0f, 1f));
            vh.AddVert(new Vector3(r.xMax, r.yMax), c, new Vector2(1f, 1f));
            vh.AddVert(new Vector3(r.xMax, r.yMin), c, new Vector2(1f, 0f));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }

    /// <summary>The drifting star layers, the shooting stars and the galaxies (WRLDZ/UI/CosmosStars kinds 0, 1 and 4),
    /// seeded, built once.</summary>
    public sealed class CosmosStarField : CosmosGraphic
    {
        public const int Seed = 1101;

        /// <summary>Q9k: star colours by temperature (sRGB) and their share, weighted like a real sky: mostly white and
        /// yellow-white, some blue-white, few orange and red.</summary>
        static readonly (Color c, float w)[] Temps =
        {
            (new Color(0.70f, 0.80f, 1.00f), .17f), (new Color(0.88f, 0.92f, 1.00f), .31f),
            (new Color(1.00f, 0.95f, 0.86f), .30f), (new Color(1.00f, 0.83f, 0.64f), .15f),
            (new Color(1.00f, 0.68f, 0.46f), .07f)
        };

        /// <summary>Q9k: the shooting stars: period s, time offset s (none in flight at the Battery Saver still).</summary>
        static readonly Vector2[] Meteors = { new(6.5f, 0.7f), new(9f, 2.6f), new(12.5f, 2.2f), new(16f, 0.4f) };

        /// <summary>The share of a meteor's cycles that show one (about one every 3 s in all).</summary>
        public const float MeteorChance = 0.72f;

        public int Count { get; private set; }

        public static CosmosStarField Create(Transform parent, Shader s, Rect stage)
        {
            var node = Node(parent, "CosmosStars");
            // its own canvas (as TeslaCracks): the stage canvas's per-frame re-batches never carry these ~10k vertices
            var cv = node.AddComponent<Canvas>();
            cv.overrideSorting = false;
            cv.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
            var g = node.AddComponent<CosmosStarField>();
            g.Frame = stage;
            g.Own = CosmosShaders.Make(s, "CosmosStars");
            if (g.Own != null) g.Own.SetVector("_Rect", new Vector4(stage.width, stage.height, 1f, 0f));
            g.raycastTarget = false;
            g.SetMaterialDirty();
            return g;
        }

        static Color Temp(float r)
        {
            var acc = 0f;
            foreach (var t in Temps)
            {
                acc += t.w;
                if (r < acc) return t.c;
            }

            return Temps[Temps.Length - 1].c;
        }

        /// <summary>A power-law draw on [f0, f1] (pdf ~ F^(-1-a)): many faint, few bright.</summary>
        static float Power(float r, float f0, float f1, float a)
        {
            var k = 1f - Mathf.Pow(f0 / f1, a);
            return f0 * Mathf.Pow(Mathf.Max(1e-6f, 1f - r * k), -1f / a);
        }

        /// <summary>Q9k: a star's optics from its peak brightness: core sigma (px), halo share, spike strength and the
        /// quad's half-size (px), large enough that everything falls to zero inside it.</summary>
        static void Shape(float f, bool near, out float sig, out float halo, out float spike, out float rq)
        {
            sig = 0.62f + 0.17f * Mathf.Log(1f + f / 0.05f, 2f);
            halo = f > 0.12f ? Mathf.Min(0.09f, 0.03f + 0.03f * f) : 0f;
            spike = 0f;
            rq = 3.3f * sig;
            if (halo > 0f) rq = Mathf.Max(rq, 2.6f * sig * 3.2f);
            if (near && f > 1.25f)
            {
                spike = 0.10f + 0.04f * Mathf.Min(f, 3f);
                rq = Mathf.Max(rq, 16f + 13f * Mathf.Sqrt(f));
            }

            rq += 0.5f;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Count = 0;
            if (!Ready) return;
            var rng = new System.Random(Seed);
            float R() => (float)rng.NextDouble();
            float Gauss() => Mathf.Sqrt(-2f * Mathf.Log(Mathf.Max(1e-6f, 1f - R()))) * Mathf.Cos(6.2832f * R());
            var W = Frame.width;
            var H = Frame.height;
            var area = W * H / (1920f * 1080f);
            var u = Unit;
            var dir = new Vector2(-1f, -.2f).normalized;   // y up: left and slightly down (Q1's drift)

            // one background star (kind 0); code: 0 far, 1 mid, 2 near, 3 far in the galaxy band
            void Star(float sx, float sy, float f, int code, Vector2 drift)
            {
                Shape(f, code == 2, out var sig, out _, out var spike, out var rq);
                var tc = Temp(R());
                var sat = .55f + .45f * Mathf.Min(1f, f / .4f);   // faint stars read paler
                // alpha 1: the canvas multiplies a CanvasGroup's fade into it (the shader works the halo out from f)
                var col = new Color(1f + (tc.r - 1f) * sat, 1f + (tc.g - 1f) * sat, 1f + (tc.b - 1f) * sat, 1f);
                Quad(vh, Local(Mathf.Repeat(sx, W), Mathf.Repeat(sy, H)), col,
                    new Vector4(0f, rq * u, R() * 6.2832f, 1.6f + 2.4f * R()),
                    new Vector4(drift.x * u, drift.y * u, code, spike), f, sig * u);
                Count++;
            }

            Vector2 Drift(float v) => dir * (v * (0.85f + 0.3f * R()));

            // the far field, then the band's own far stars (spread everywhere, shown only inside the band)
            for (int i = 0, n = (int)(1000 * area); i < n; i++)
                Star(R() * W, R() * H, Power(R(), 0.008f, 0.10f, 0.9f), 0, Drift(6.5f));
            for (int i = 0, n = (int)(1100 * area); i < n; i++)
                Star(R() * W, R() * H, Power(R(), 0.008f, 0.07f, 0.9f), 3, Drift(6.5f));
            // small clusters (the last one a compact globular), each drifting as one, shown inside the band
            var clusters = Mathf.Clamp(Mathf.RoundToInt(5 * area), 1, 8);
            for (var ci = 0; ci < clusters; ci++)
            {
                var cx = R() * W;
                var cy = R() * H;
                var glob = ci == clusters - 1;
                var n = glob ? 34 : 14 + (int)(R() * 9);
                var rad = glob ? 5f : 9f + 9f * R();
                var d = dir * (6.5f * (0.9f + 0.2f * R()));
                for (var j = 0; j < n; j++)
                {
                    var gx = Gauss() * rad;
                    var gy = Gauss() * rad;
                    var f = glob ? Power(R(), 0.010f, 0.05f, 0.9f) : Power(R(), 0.02f, 0.22f, 0.8f);
                    Star(cx + gx, cy + gy, f, 3, d);
                }
            }

            for (int i = 0, n = (int)(240 * area); i < n; i++)
                Star(R() * W, R() * H, Power(R(), 0.035f, 0.6f, 0.85f), 1, Drift(14f));
            for (int i = 0, n = (int)(42 * area); i < n; i++)
                Star(R() * W, R() * H, Power(R(), 0.25f, 3.2f, 0.8f), 2, Drift(27f));

            // the shooting stars (kind 1): sized from the stage, a share of each one's cycles shown
            var ss = Mathf.Clamp(Mathf.Min(W, H) / 1080f, 0.35f, 1f);
            for (var i = 0; i < Meteors.Length; i++)
            {
                var c = new Color(0.80f, 0.90f, 1f, 0.95f);
                Quad(vh, Vector3.zero, c, new Vector4(1f, (220f + 30f * (i % 3)) * ss * u, Meteors[i].y, Meteors[i].x),
                    new Vector4(4f * u, 17 + i * 101, 900f * ss * u, MeteorChance));
                Count++;
            }

            // the galaxies (kind 4): two spirals, then a few small distant ones; farther than every star (no drift)
            foreach (var gx in GalaxiesFor(Frame))
            {
                var c = new Color(gx.col.r, gx.col.g, gx.col.b, 1f);
                var orbit = 18f * Mathf.Min(1f, gx.size / 120f);
                Quad(vh, Local(gx.x * W, gx.y * H), c,
                    new Vector4(4f, gx.size * 0.5f * u, gx.tilt * Mathf.Deg2Rad, gx.spin),
                    new Vector4(gx.incl, gx.seed, 1f, 1f), orbit * u, 0f);
                Count++;
            }

            var main = GalaxiesFor(Frame);
            var grng = new System.Random(Seed + 1);
            float G() => (float)grng.NextDouble();
            var small = Mathf.Clamp(Mathf.RoundToInt(9 * area), 2, 14);
            var placed = 0;
            for (var tries = 0; tries < 200 && placed < small; tries++)
            {
                var x = G() * W;
                var y = G() * H;
                var clear = true;
                foreach (var gm in main)
                    if (new Vector2(x - gm.x * W, y - gm.y * H).magnitude < Mathf.Max(60f, gm.size * 1.1f))
                        clear = false;
                if (!clear) continue;
                var spiral = placed % 3 == 0;
                var size = Mathf.Max(4f, (5f + 7f * G()) * Mathf.Min(W, H) / 1080f);
                var c = placed % 2 == 1 ? new Color(1f, 0.92f, 0.84f, 1f) : new Color(0.86f, 0.88f, 1f, 1f);
                Quad(vh, Local(x, y), c, new Vector4(4f, size * 0.5f * u, G() * 3.1416f, 0f),
                    new Vector4(0.35f + 0.55f * G(), G(), spiral ? 0.7f : 0f, 0.30f + 0.25f * G()), 0f, 0f);
                placed++;
                Count++;
            }
        }

        /// <summary>The two spiral galaxies (stage fractions, size px from the stage rect, tilt deg, inclination, spin
        /// rad / s, seed, tint): clear of the tiles, the eye, the slates and the constellations' open sky.</summary>
        public static (float x, float y, float size, float tilt, float incl, float spin, float seed, Color col)[] GalaxiesFor(Rect stage)
        {
            var portrait = stage.height > stage.width;
            var m = Mathf.Min(stage.width, stage.height);
            float S(float f) => Mathf.Clamp(f * m, 36f, 170f);
            return portrait
                ? new[]
                {
                    (.60f, .150f, S(.115f), -24f, .50f, .055f, .3f, new Color(.80f, .78f, 1f)),
                    (.50f, .905f, S(.105f), 32f, .46f, -.045f, .7f, new Color(1f, .86f, .80f))
                }
                : new[]
                {
                    (.47f, .090f, S(.125f), -28f, .50f, .055f, .3f, new Color(.80f, .78f, 1f)),
                    (.40f, .905f, S(.115f), 22f, .44f, -.045f, .7f, new Color(1f, .86f, .80f))
                };
        }
    }

    /// <summary>constellations.json: per monster its stars (x, y in 0..1 of its box, y down; sRGB; size; ignition order
    /// 0..1) and lines (star index pairs).</summary>
    public sealed class ConstellationSet
    {
        public sealed class Star
        {
            public float X, Y, Size, Order;
            public Color Col;
        }

        public sealed class Monster
        {
            public string Key, Name;
            public int Passcode;
            public float Aspect = 1f;
            public readonly List<Star> Stars = new();
            public readonly List<Vector2Int> Lines = new();
        }

        /// <summary>Q9k: a monster as drawn: its simplified star chart (<see cref="ConstellationChart"/>).</summary>
        public sealed class Chart
        {
            /// <summary>Star positions, 0..1 of the box (y down).</summary>
            public Vector2[] P;

            /// <summary>The art's colour under each star (sRGB).</summary>
            public Color[] Col;

            /// <summary>The art's ignition order (0..1): the drawing starts at the earliest star.</summary>
            public float[] Order;

            /// <summary>The brighter stars: the ends, the junctions, the sharpest turns and the figure's extremes.</summary>
            public bool[] Key;

            public Vector2Int[] Lines;
        }

        public readonly List<Monster> Monsters = new();

        /// <summary>The loop order: the Kuriboh spirits between the Pharaoh's magicians and the White Dragon.</summary>
        public static readonly string[] Loop =
        {
            "kuriboh", "dark_magician", "winged_kuriboh", "blue_eyes_white_dragon", "darkuriboh", "dark_magician_of_chaos"
        };

        public Monster ByKey(string key)
        {
            foreach (var m in Monsters)
                if (m.Key == key)
                    return m;
            return null;
        }

        public static ConstellationSet Load()
        {
            var ta = MenuV6Art.Data(CosmosSky.DataFile);
            if (ta == null) return null;
            try
            {
                return Parse(ta.text);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] constellations.json unreadable: " + ex.Message);
                return null;
            }
        }

        static double Num(object o) => o is double d ? d : o is long l ? l : o is int i ? i : 0d;

        public static ConstellationSet Parse(string json)
        {
            var root = MenuV6Json.Parse(json) as Dictionary<string, object>;
            var set = new ConstellationSet();
            if (root == null || !(root.TryGetValue("monsters", out var mo) && mo is List<object> list)) return set;
            foreach (var o in list)
            {
                if (!(o is Dictionary<string, object> d)) continue;
                var m = new Monster
                {
                    Key = d.TryGetValue("key", out var k) ? k as string : null,
                    Name = d.TryGetValue("name", out var n) ? n as string : null,
                    Passcode = d.TryGetValue("passcode", out var pc) ? (int)Num(pc) : 0,
                    Aspect = d.TryGetValue("aspect", out var a) ? (float)Num(a) : 1f
                };
                if (d.TryGetValue("stars", out var so) && so is List<object> stars)
                    foreach (var s in stars)
                    {
                        if (!(s is List<object> v) || v.Count < 7) continue;
                        m.Stars.Add(new Star
                        {
                            X = (float)Num(v[0]),
                            Y = (float)Num(v[1]),
                            Col = new Color((float)Num(v[2]), (float)Num(v[3]),
                                (float)Num(v[4]), 1f),
                            Size = (float)Num(v[5]),
                            Order = (float)Num(v[6])
                        });
                    }

                if (d.TryGetValue("lines", out var lo) && lo is List<object> lines)
                    foreach (var l in lines)
                    {
                        if (!(l is List<object> v) || v.Count < 2) continue;
                        var i = (int)Num(v[0]);
                        var j = (int)Num(v[1]);
                        if (i >= 0 && j >= 0 && i < m.Stars.Count && j < m.Stars.Count) m.Lines.Add(new Vector2Int(i, j));
                    }

                if (!string.IsNullOrEmpty(m.Key) && m.Stars.Count > 0) set.Monsters.Add(m);
            }

            return set;
        }
    }

    /// <summary>
    /// Q9k (owner 2026-11-11: "Improve the quality of the constellations"): the baked figures are contour polylines
    /// (~110 stars, 115-145 lines: the outline plus every colour-region boundary), which read as wire. At load each becomes
    /// a star chart of about <see cref="Target"/> stars that keeps the silhouette and the key features:
    /// 1. stars closer than <see cref="Merge"/> box heights merge (the art colour of the best-connected one);
    /// 2. dangling spurs shorter than <see cref="Spur"/> are trimmed;
    /// 3. the lines split into chains between junctions; a raster flood from the box's border finds the outline (chains
    ///    that mostly touch the outside);
    /// 4. the outline, Douglas-Peucker'd to at most <see cref="OutlineMax"/> stars, always stays; the inner chains join it
    ///    feature by feature (chains meeting off the outline): features floating free of the outline first (the eyes),
    ///    the longest first, while the chart stays within <see cref="Target"/> stars; closed loops keep their shape;
    /// 5. tiny leftover parts go; about 30 % of the stars become key stars (ends, junctions, sharp turns, extremes).
    /// No data-file change: the same constellations.json, simplified in memory (cached per monster).
    /// </summary>
    public static class ConstellationChart
    {
        public const float Merge = 0.032f, Spur = 0.05f, Rel = 0.11f, MinFeature = 0.12f, MinChain = 0.06f, MinComp = 0.12f;
        public const int Target = 44, OutlineMax = 26;
        const float Cell = 1f / 150f;

        static readonly Dictionary<string, ConstellationSet.Chart> Cache = new();

        /// <summary>The chart of <paramref name="m"/> (built once per monster key and star count).</summary>
        public static ConstellationSet.Chart For(ConstellationSet.Monster m)
        {
            if (m == null) return null;
            var id = (m.Key ?? "") + "#" + m.Stars.Count + "/" + m.Lines.Count;
            if (Cache.TryGetValue(id, out var c) && c != null) return c;
            try
            {
                c = Simplify(m);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] constellation " + m.Key + " not simplified: " + ex.Message);
                c = Raw(m);
            }

            Cache[id] = c;
            return c;
        }

        /// <summary>The figure as baked (the fallback).</summary>
        public static ConstellationSet.Chart Raw(ConstellationSet.Monster m)
        {
            var n = m.Stars.Count;
            var c = new ConstellationSet.Chart
            {
                P = new Vector2[n], Col = new Color[n], Order = new float[n], Key = new bool[n], Lines = m.Lines.ToArray()
            };
            for (var i = 0; i < n; i++)
            {
                var s = m.Stars[i];
                c.P[i] = new Vector2(s.X, s.Y);
                c.Col[i] = s.Col;
                c.Order[i] = s.Order;
                c.Key[i] = i % 3 == 0;
            }

            return c;
        }

        static int Ek(int a, int b) => a < b ? a * 65536 + b : b * 65536 + a;

        static float Dist(Vector2 a, Vector2 b) => (a - b).magnitude;

        static float Clen(List<int> ch, Vector2[] pts)
        {
            var s = 0f;
            for (var i = 0; i + 1 < ch.Count; i++) s += Dist(pts[ch[i]], pts[ch[i + 1]]);
            return s;
        }

        /// <summary>Walks between breakpoints (degree != 2); leftover cycles start at their top-most star.</summary>
        static List<List<int>> ChainsOf(int n, List<int>[] adj, Vector2[] pts)
        {
            var used = new HashSet<int>();
            var chains = new List<List<int>>();

            List<int> Walk(int s, int nx)
            {
                var ch = new List<int> { s };
                var prev = s;
                var cur = nx;
                used.Add(Ek(s, nx));
                while (true)
                {
                    ch.Add(cur);
                    if (adj[cur].Count != 2 || cur == s) break;
                    var nxt = adj[cur][0] != prev ? adj[cur][0] : adj[cur][1];
                    if (used.Contains(Ek(cur, nxt))) break;
                    used.Add(Ek(cur, nxt));
                    prev = cur;
                    cur = nxt;
                }

                return ch;
            }

            for (var s = 0; s < n; s++)
            {
                if (adj[s].Count == 2 || adj[s].Count == 0) continue;
                var nbs = adj[s].ToArray();
                foreach (var nx in nbs)
                    if (!used.Contains(Ek(s, nx)))
                        chains.Add(Walk(s, nx));
            }

            while (true)
            {
                var start = -1;
                for (var s = 0; s < n; s++)
                {
                    var free = false;
                    foreach (var nx in adj[s])
                        if (!used.Contains(Ek(s, nx)))
                        {
                            free = true;
                            break;
                        }

                    if (free && (start < 0 || pts[s].y < pts[start].y)) start = s;
                }

                if (start < 0) break;
                var first = -1;
                foreach (var nx in adj[start])
                    if (!used.Contains(Ek(start, nx)))
                    {
                        first = nx;
                        break;
                    }

                chains.Add(Walk(start, first));
            }

            return chains;
        }

        static void Dp(List<int> ch, int a, int b, bool[] keep, float tol, Vector2[] pts)
        {
            if (b <= a + 1) return;
            var pa = pts[ch[a]];
            var d = pts[ch[b]] - pa;
            var len = d.magnitude;
            var best = -1f;
            var bi = -1;
            for (var i = a + 1; i < b; i++)
            {
                var q = pts[ch[i]] - pa;
                var dd = len < 1e-6f ? q.magnitude : Mathf.Abs(q.x * d.y - q.y * d.x) / len;
                if (dd > best)
                {
                    best = dd;
                    bi = i;
                }
            }

            if (best <= tol || bi < 0) return;
            keep[bi] = true;
            Dp(ch, a, bi, keep, tol, pts);
            Dp(ch, bi, b, keep, tol, pts);
        }

        /// <summary>The chains <paramref name="sel"/> as one graph, each chain between its junctions Douglas-Peucker'd
        /// (closed loops at most <see cref="Rel"/> of their size, so small loops keep their shape).</summary>
        static int Run(int n, Vector2[] pts, List<List<int>> sel, float delta, bool[] keep, HashSet<int> edges)
        {
            Array.Clear(keep, 0, n);
            edges.Clear();
            var sadj = new List<int>[n];
            for (var i = 0; i < n; i++) sadj[i] = new List<int>();
            foreach (var ch in sel)
                for (var i = 0; i + 1 < ch.Count; i++)
                {
                    int u = ch[i], v = ch[i + 1];
                    if (u == v || sadj[u].Contains(v)) continue;
                    sadj[u].Add(v);
                    sadj[v].Add(u);
                }

            foreach (var ch in ChainsOf(n, sadj, pts))
            {
                var k = ch.Count;
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var c in ch)
                {
                    x0 = Mathf.Min(x0, pts[c].x);
                    y0 = Mathf.Min(y0, pts[c].y);
                    x1 = Mathf.Max(x1, pts[c].x);
                    y1 = Mathf.Max(y1, pts[c].y);
                }

                var closed = ch[0] == ch[k - 1];
                var tol = closed ? Mathf.Min(delta, Rel * new Vector2(x1 - x0, y1 - y0).magnitude) : delta;
                var o = new bool[k];
                o[0] = o[k - 1] = true;
                if (closed && k > 3)
                {
                    var fx = -1f;
                    var fi = 1;
                    for (var i = 1; i < k - 1; i++)
                    {
                        var dd = Dist(pts[ch[i]], pts[ch[0]]);
                        if (dd > fx)
                        {
                            fx = dd;
                            fi = i;
                        }
                    }

                    o[fi] = true;
                    Dp(ch, 0, fi, o, tol, pts);
                    Dp(ch, fi, k - 1, o, tol, pts);
                }
                else Dp(ch, 0, k - 1, o, tol, pts);

                var last = -1;
                for (var i = 0; i < k; i++)
                {
                    if (!o[i]) continue;
                    keep[ch[i]] = true;
                    if (last >= 0 && ch[last] != ch[i]) edges.Add(Ek(ch[last], ch[i]));
                    last = i;
                }
            }

            var count = 0;
            for (var i = 0; i < n; i++)
                if (keep[i])
                    count++;
            return count;
        }

        public static ConstellationSet.Chart Simplify(ConstellationSet.Monster m)
        {
            var asp = Mathf.Max(0.2f, m.Aspect);
            var src = m.Stars;
            var n0 = src.Count;
            if (n0 == 0) return Raw(m);
            var P0 = new Vector2[n0];
            for (var i = 0; i < n0; i++) P0[i] = new Vector2(src[i].X * asp, src[i].Y);

            // 1. merge near-duplicates (union-find, in index order)
            var par = new int[n0];
            for (var i = 0; i < n0; i++) par[i] = i;

            int Find(int a)
            {
                while (par[a] != a)
                {
                    par[a] = par[par[a]];
                    a = par[a];
                }

                return a;
            }

            for (var i = 0; i < n0; i++)
            for (var j = i + 1; j < n0; j++)
            {
                if (Dist(P0[i], P0[j]) >= Merge) continue;
                int ra = Find(i), rb = Find(j);
                if (ra != rb) par[Mathf.Max(ra, rb)] = Mathf.Min(ra, rb);
            }

            var deg0 = new int[n0];
            foreach (var l in m.Lines)
            {
                deg0[l.x]++;
                deg0[l.y]++;
            }

            var rid = new Dictionary<int, int>();
            for (var i = 0; i < n0; i++)
            {
                var r = Find(i);
                if (!rid.ContainsKey(r)) rid[r] = rid.Count;
            }

            var n = rid.Count;
            var sum = new Vector2[n];
            var cnt = new int[n];
            var rep = new int[n];
            var order = new float[n];
            for (var k = 0; k < n; k++)
            {
                rep[k] = -1;
                order[k] = float.MaxValue;
            }

            for (var i = 0; i < n0; i++)
            {
                var k = rid[Find(i)];
                sum[k] += P0[i];
                cnt[k]++;
                if (rep[k] < 0 || deg0[i] > deg0[rep[k]]) rep[k] = i;
                order[k] = Mathf.Min(order[k], src[i].Order);
            }

            var pts = new Vector2[n];
            for (var k = 0; k < n; k++) pts[k] = sum[k] / Mathf.Max(1, cnt[k]);

            // 2. lines between merged stars (no loops, no duplicates)
            var adj = new List<int>[n];
            for (var k = 0; k < n; k++) adj[k] = new List<int>();
            foreach (var l in m.Lines)
            {
                int u = rid[Find(l.x)], v = rid[Find(l.y)];
                if (u == v || adj[u].Contains(v)) continue;
                adj[u].Add(v);
                adj[v].Add(u);
            }

            // 3. trim short spurs (a dangling chain from a leaf to a junction), twice
            for (var pass = 0; pass < 2; pass++)
                foreach (var ch in ChainsOf(n, adj, pts))
                {
                    var leafA = adj[ch[0]].Count == 1;
                    var leafB = adj[ch[ch.Count - 1]].Count == 1;
                    if (leafA == leafB || Clen(ch, pts) >= Spur) continue;
                    for (var i = 0; i + 1 < ch.Count; i++)
                    {
                        int u = ch[i], v = ch[i + 1];
                        if (!adj[u].Contains(v)) continue;
                        adj[u].Remove(v);
                        adj[v].Remove(u);
                    }
                }

            // 4. the silhouette: rasterise every line (3 cells thick), flood the outside from the border
            var gw = Mathf.CeilToInt(asp / Cell) + 6;
            var gh = Mathf.CeilToInt(1f / Cell) + 6;
            var wall = new bool[gw * gh];
            var outside = new bool[gw * gh];
            for (var u = 0; u < n; u++)
                foreach (var v in adj[u])
                {
                    if (v < u) continue;
                    var a = pts[u];
                    var b = pts[v];
                    var steps = Mathf.Max(1, (int)(Dist(a, b) / (Cell * 0.5f)));
                    for (var i = 0; i <= steps; i++)
                    {
                        var p = Vector2.Lerp(a, b, i / (float)steps);
                        int cx = (int)(p.x / Cell) + 3, cy = (int)(p.y / Cell) + 3;
                        for (var oy = -1; oy <= 1; oy++)
                        for (var ox = -1; ox <= 1; ox++)
                        {
                            int X = cx + ox, Y = cy + oy;
                            if (X >= 0 && X < gw && Y >= 0 && Y < gh) wall[Y * gw + X] = true;
                        }
                    }
                }

            var stack = new Stack<int>();
            outside[0] = true;
            stack.Push(0);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                int X = c % gw, Y = c / gw;
                for (var dir = 0; dir < 4; dir++)
                {
                    var nx = X + (dir == 0 ? 1 : dir == 1 ? -1 : 0);
                    var ny = Y + (dir == 2 ? 1 : dir == 3 ? -1 : 0);
                    if (nx < 0 || nx >= gw || ny < 0 || ny >= gh) continue;
                    var kk = ny * gw + nx;
                    if (outside[kk] || wall[kk]) continue;
                    outside[kk] = true;
                    stack.Push(kk);
                }
            }

            float OuterShare(List<int> ch)
            {
                int tot = 0, hit = 0;
                for (var i = 0; i + 1 < ch.Count; i++)
                {
                    var a = pts[ch[i]];
                    var b = pts[ch[i + 1]];
                    var steps = Mathf.Max(1, (int)(Dist(a, b) / Cell));
                    for (var j = 0; j <= steps; j++)
                    {
                        var p = Vector2.Lerp(a, b, j / (float)steps);
                        int cx = (int)(p.x / Cell) + 3, cy = (int)(p.y / Cell) + 3;
                        tot++;
                        var found = false;
                        for (var oy = -3; oy <= 3 && !found; oy++)
                        for (var ox = -3; ox <= 3 && !found; ox++)
                        {
                            int X = cx + ox, Y = cy + oy;
                            if (X >= 0 && X < gw && Y >= 0 && Y < gh && outside[Y * gw + X]) found = true;
                        }

                        if (found) hit++;
                    }
                }

                return hit / (float)Mathf.Max(1, tot);
            }

            // 5. the budget: the outline always; inner chains feature by feature (chains meeting at a star off the outline)
            var chains = ChainsOf(n, adj, pts);
            var nch = chains.Count;
            var isOut = new bool[nch];
            var onOutline = new bool[n];
            for (var i = 0; i < nch; i++)
            {
                isOut[i] = OuterShare(chains[i]) > 0.5f;
                if (isOut[i])
                    foreach (var c in chains[i])
                        onOutline[c] = true;
            }

            var gpar = new int[nch];
            for (var i = 0; i < nch; i++) gpar[i] = i;

            int GFind(int a)
            {
                while (gpar[a] != a)
                {
                    gpar[a] = gpar[gpar[a]];
                    a = gpar[a];
                }

                return a;
            }

            for (var i = 0; i < nch; i++)
            {
                if (isOut[i]) continue;
                for (var j = i + 1; j < nch; j++)
                {
                    if (isOut[j]) continue;
                    int a0 = chains[i][0], a1 = chains[i][chains[i].Count - 1];
                    int b0 = chains[j][0], b1 = chains[j][chains[j].Count - 1];
                    var meet = (!onOutline[a0] && (a0 == b0 || a0 == b1)) || (!onOutline[a1] && (a1 == b0 || a1 == b1));
                    if (!meet) continue;
                    int ra = GFind(i), rb = GFind(j);
                    if (ra != rb) gpar[Mathf.Max(ra, rb)] = Mathf.Min(ra, rb);
                }
            }

            var clen = new float[nch];
            var glen = new float[nch];
            var gatt = new bool[nch];
            for (var i = 0; i < nch; i++)
            {
                clen[i] = Clen(chains[i], pts);
                if (isOut[i]) continue;
                var r = GFind(i);
                glen[r] += clen[i];
                if (onOutline[chains[i][0]] || onOutline[chains[i][chains[i].Count - 1]]) gatt[r] = true;
            }

            var keep = new bool[n];
            var edges = new HashSet<int>();
            var sel = new List<List<int>>();
            for (var i = 0; i < nch; i++)
                if (isOut[i])
                    sel.Add(chains[i]);
            var delta = 0.02f;
            while (Run(n, pts, sel, delta, keep, edges) > OutlineMax && delta < 0.12f) delta += 0.004f;

            // features free of the outline first (the eyes), the longest feature first, its longest chain first
            var cand = new List<int>();
            for (var i = 0; i < nch; i++)
                if (!isOut[i])
                    cand.Add(i);
            cand.Sort((a, b) =>
            {
                int ga = GFind(a), gb = GFind(b);
                if (ga != gb)
                {
                    if (gatt[ga] != gatt[gb]) return gatt[ga] ? 1 : -1;
                    if (glen[ga] != glen[gb]) return glen[gb].CompareTo(glen[ga]);
                    return ga.CompareTo(gb);
                }

                if (clen[a] != clen[b]) return clen[b].CompareTo(clen[a]);
                return a.CompareTo(b);
            });
            var trialKeep = new bool[n];
            var trialEdges = new HashSet<int>();
            foreach (var i in cand)
            {
                if (glen[GFind(i)] < MinFeature || clen[i] < MinChain) continue;
                sel.Add(chains[i]);
                if (Run(n, pts, sel, delta, trialKeep, trialEdges) <= Target)
                {
                    Array.Copy(trialKeep, keep, n);
                    edges = new HashSet<int>(trialEdges);
                }
                else sel.RemoveAt(sel.Count - 1);
            }

            // 6. drop tiny parts (their lines sum to under MinComp box heights)
            var eadj = new List<int>[n];
            for (var k = 0; k < n; k++) eadj[k] = new List<int>();
            foreach (var e in edges)
            {
                int a = e / 65536, b = e % 65536;
                eadj[a].Add(b);
                eadj[b].Add(a);
            }

            var comp = new int[n];
            for (var k = 0; k < n; k++) comp[k] = -1;
            var ncomp = 0;
            for (var s0 = 0; s0 < n; s0++)
            {
                if (!keep[s0] || comp[s0] >= 0) continue;
                comp[s0] = ncomp;
                stack.Clear();
                stack.Push(s0);
                while (stack.Count > 0)
                {
                    var x = stack.Pop();
                    foreach (var y in eadj[x])
                    {
                        if (comp[y] >= 0) continue;
                        comp[y] = ncomp;
                        stack.Push(y);
                    }
                }

                ncomp++;
            }

            var compLen = new float[Mathf.Max(1, ncomp)];
            foreach (var e in edges)
            {
                int a = e / 65536, b = e % 65536;
                compLen[comp[a]] += Dist(pts[a], pts[b]);
            }

            var remap = new int[n];
            var idx = new List<int>();
            for (var k = 0; k < n; k++)
            {
                remap[k] = -1;
                if (!keep[k] || comp[k] < 0 || compLen[comp[k]] < MinComp) continue;
                remap[k] = idx.Count;
                idx.Add(k);
            }

            var ekeys = new List<int>(edges);
            ekeys.Sort();
            var lines = new List<Vector2Int>();
            foreach (var e in ekeys)
            {
                int a = remap[e / 65536], b = remap[e % 65536];
                if (a >= 0 && b >= 0) lines.Add(new Vector2Int(a, b));
            }

            var ns = idx.Count;
            if (ns < 3 || lines.Count < 2) return Raw(m);
            var chart = new ConstellationSet.Chart
            {
                P = new Vector2[ns], Col = new Color[ns], Order = new float[ns], Key = new bool[ns], Lines = lines.ToArray()
            };
            for (var k = 0; k < ns; k++)
            {
                var s = idx[k];
                chart.P[k] = new Vector2(pts[s].x / asp, pts[s].y);
                chart.Col[k] = src[rep[s]].Col;
                chart.Order[k] = order[s];
            }

            // 7. key stars: the four extremes, then by score (an end or a junction 2, plus how sharply the line turns
            //    there 0..1) until about 30 % of the stars are key
            var deg = new int[ns];
            var nb = new List<int>[ns];
            for (var k = 0; k < ns; k++) nb[k] = new List<int>();
            foreach (var l in lines)
            {
                deg[l.x]++;
                deg[l.y]++;
                nb[l.x].Add(l.y);
                nb[l.y].Add(l.x);
            }

            var score = new float[ns];
            int xMin = 0, xMax = 0, yMin = 0, yMax = 0;
            for (var k = 0; k < ns; k++)
            {
                var p = pts[idx[k]];
                if (p.x < pts[idx[xMin]].x) xMin = k;
                if (p.x > pts[idx[xMax]].x) xMax = k;
                if (p.y < pts[idx[yMin]].y) yMin = k;
                if (p.y > pts[idx[yMax]].y) yMax = k;
                var sc = deg[k] != 2 ? 2f : 0f;
                if (deg[k] == 2)
                {
                    var v1 = pts[idx[nb[k][0]]] - p;
                    var v2 = pts[idx[nb[k][1]]] - p;
                    float l1 = v1.magnitude, l2 = v2.magnitude;
                    if (l1 > 1e-6f && l2 > 1e-6f) sc += (Vector2.Dot(v1, v2) / (l1 * l2) + 1f) * 0.5f;
                }

                score[k] = sc;
            }

            score[xMin] = score[xMax] = score[yMin] = score[yMax] = 10f;
            var want = Mathf.CeilToInt(ns * 0.30f);
            var rank = new List<int>();
            for (var k = 0; k < ns; k++) rank.Add(k);
            rank.Sort((a, b) => score[a] != score[b] ? score[b].CompareTo(score[a]) : a.CompareTo(b));
            for (var r = 0; r < want && r < ns; r++) chart.Key[rank[r]] = true;
            return chart;
        }
    }

    /// <summary>
    /// Q3: one lane of the constellation loop (kinds 2 and 3 of WRLDZ/UI/CosmosStars). A new figure appears every
    /// <see cref="Step"/> s and lives <see cref="Life"/> s, the even appearances in lane 0 and the odd ones in lane 1, so two
    /// are up at once; appearance k shows Loop[k % 6] at an anchor that moves on each time round the loop. The faint ghost
    /// of its original artwork (local only) rises behind it, the whole figure turns slowly about its centre and drifts
    /// with the stars (the lane material's _FigSpin / _FigMid; uv2.zw = the vertex's offset from the figure's centre),
    /// then fades. Everything is a pure function of the menu clock. The figures are kept part of the background.
    /// Q9k: the figure is its star chart (<see cref="ConstellationChart"/>), drawn like a star atlas: thin luminous threads
    /// in one soft cream-gold per figure with a faint halo and gaps round the stars, key stars brighter with tiny spikes.
    /// The drawing spreads from the art's first star along the lines at one speed (a jump to a separate part waits for
    /// its gap), so the figure is traced, not scattered: a bright tip runs ahead along each line and every star flares
    /// as the tip reaches it. Figures sit in open sky. Q9k2: clear of the floating puzzle pieces too (<see cref="StageSpots"/>:
    /// the landscape's lower right and, picked per appearance, its middle right or left; the portrait's upper left and the
    /// band under the tiles); in a window each figure stays inside it, and none is drawn under <see cref="MinFigurePx"/>.
    /// </summary>
    public sealed class ConstellationField : CosmosGraphic
    {
        public const float Step = 7f, Life = 14f;

        /// <summary>Q9k: the drawing starts <see cref="IgniteAt"/> s into a life and reaches its last star after
        /// <see cref="IgniteSpan"/> s more.</summary>
        public const float IgniteAt = 0.4f, IgniteSpan = 3.4f, EndAt = 13.2f;

        public const float GhostMax = 0.022f, Gain = 1f, DriftPx = 5f;

        /// <summary>Q9k: under Battery Saver the figures show this figure time (the sky's still is at
        /// <see cref="CosmosSky.SaverTime"/>): lane 0 is fully drawn (11.4 s into its life, before its fade) and lane 1
        /// is drawn too (4.4 s into its life), so the still is complete.</summary>
        public const float SaverFigureTime = 11.4f;

        /// <summary>Q1's name for one figure's whole cycle (kept for the captures' notes).</summary>
        public const float Period = Life;

        static readonly int SpinId = Shader.PropertyToID("_FigSpin");
        static readonly int MidId = Shader.PropertyToID("_FigMid");

        /// <summary>Q9k2: a figure drawn under this many stage px tall reads as a knot: it is not drawn, and a lane none of
        /// whose figures reach it is not built (as the map dock's band never had its lanes, OverworldUI.EnsureDockSky).</summary>
        public const float MinFigurePx = 150f;

        /// <summary>Q9k2: the stage px a figure keeps from its window's edges for its whole life (its turn, drift and glow
        /// included), so its stars, lines and ghost stay inside the window.</summary>
        public const float EdgeMarginPx = 16f;

        /// <summary>Q9k2: the time step (s) and the cells per side of the probe that picks a spot (<see cref="Pick"/>).</summary>
        public const float ProbeStep = .8f;

        public const int ProbeCells = 5;

        ConstellationSet _set;
        MenuLayoutKind _kind;
        int _lane;
        int _cycle = int.MinValue;
        float _shift;
        RawImage _ghost;
        Rect _box;
        float _spin;
        float _stagePx = 1f;
        PuzzleRig _rig;
        bool _pickedBlind;

        public ConstellationSet.Monster Current { get; private set; }
        public int Cycle => _cycle;
        public int Lane => _lane;
        public RawImage Ghost => _ghost;
        public Rect Box => _box;

        public static ConstellationField Create(Transform parent, Shader s, Rect stage, MenuLayoutKind kind, ConstellationSet set,
            int lane) =>
            Create(parent, s, stage, kind, set, lane, CosmosSky.StagePxPerUnit(parent as RectTransform, stage));

        /// <summary>Q9k2: <paramref name="stagePx"/> = stage px per unit of <paramref name="stage"/>
        /// (<see cref="CosmosSky.StagePxPerUnit"/>).</summary>
        public static ConstellationField Create(Transform parent, Shader s, Rect stage, MenuLayoutKind kind, ConstellationSet set,
            int lane, float stagePx)
        {
            // the ghost first (under the stars)
            var gh = new GameObject("ConstellationGhost" + lane, typeof(RectTransform), typeof(RawImage));
            gh.transform.SetParent(parent, false);
            var ghost = gh.GetComponent<RawImage>();
            ghost.raycastTarget = false;
            ghost.color = new Color(1f, 1f, 1f, 0f);
            ghost.enabled = false;

            var g = Node(parent, "Constellations" + lane).AddComponent<ConstellationField>();
            g.Frame = stage;
            g._set = set;
            g._kind = kind;
            g._lane = lane;
            g._ghost = ghost;
            g._stagePx = stagePx > 1e-3f ? stagePx : 1f;
            g.Own = CosmosShaders.Make(s, "Constellations" + lane);
            if (g.Own != null)
            {
                g.Own.SetVector("_Rect", new Vector4(stage.width, stage.height, 1f, 0f));
                g.Own.SetFloat("_Gain", Gain);
            }

            g.raycastTarget = false;
            g.SetMaterialDirty();
            g.Tick();
            return g;
        }

        /// <summary>The window anchors (fractions of the window: centre x, y, the figure's height, its widest width), in the
        /// order appearances use them (appearance k at Anchors[k % 6]): a sheet's or a slate's own window of the universe
        /// (Q9k's places; Q9k2 fits each figure inside its window, <see cref="FitInside"/>). The menu's own stage uses
        /// <see cref="StageSpots"/>.</summary>
        static Vector4[] AnchorsFor(MenuLayoutKind kind) => kind == MenuLayoutKind.Portrait
            ? new[]
            {
                new Vector4(.36f, .258f, .175f, .42f), new Vector4(.30f, .792f, .105f, .40f), new Vector4(.345f, .255f, .17f, .42f),
                new Vector4(.70f, .8065f, .084f, .40f), new Vector4(.365f, .26f, .175f, .42f), new Vector4(.30f, .792f, .105f, .40f)
            }
            : new[]
            {
                new Vector4(.855f, .47f, .40f, .22f), new Vector4(.158f, .625f, .36f, .23f), new Vector4(.85f, .50f, .38f, .22f),
                new Vector4(.162f, .63f, .34f, .23f), new Vector4(.86f, .46f, .40f, .22f), new Vector4(.155f, .62f, .36f, .23f)
            };

        static Vector4 Spot(float cx, float cy, float h, float w, float stageW, float stageH) =>
            new(cx / stageW, cy / stageH, h / stageH, w / stageW);

        /// <summary>
        /// Q9k2: the menu's own stage (the main menu, its descent, the deck hall): a lane's spots (stage fractions: centre
        /// x, y, the figure's height, its widest width; written here in stage px). The q9k places sat on floating puzzle
        /// pieces for a figure's whole life (landscape (.855, .47): corner-2 and front-3-1 loop there; portrait: corner-2).
        /// The pieces' loops (PuzzleRig.Begin, seed 2026, the owner's 20 pieces; their projected silhouettes match the q9k
        /// captures) fill most of the open sky, so these places come from those silhouettes over a 35-min menu, with each
        /// figure's whole life (both turns, its drift, + 8 px) clear of the tiles and their words, the profile card, his eye's
        /// keep-clear zone, the Tesla cracks, the two spiral galaxies and the stage's edges (16 px).
        /// Landscape lane 0 and both portrait lanes: one spot each the pieces barely reach (over 150 appearances a piece
        /// covers on average 0.12 %, 0.02 % and 0 % of the figure, the worst appearance 2.3 %, 0.7 % and 0 %; q9k's places
        /// 11.4 %, 5.3 % and 5.4 %). Landscape lane 1: the landscape has no second such spot (the best, even at 180 px, is
        /// covered 2 % on average), so it picks per appearance among five 210 px spots by where the pieces will be
        /// (<see cref="Pick"/>): 1.8 % on average, 45 % of appearances untouched, the worst 17 % (q9k's 13.8 %).
        /// </summary>
        public static Vector4[] StageSpots(MenuLayoutKind kind, int lane)
        {
            if (kind == MenuLayoutKind.Portrait)
                return lane == 0
                    ? new[] { Spot(192f, 716f, 270f, 283.5f, 1080f, 2340f) }      // the upper left, beside his eye
                    : new[] { Spot(186f, 1852f, 240f, 252f, 1080f, 2340f) };      // the band under the tiles
            return lane == 0
                ? new[] { Spot(1460f, 820f, 250f, 262.5f, 1920f, 1080f) }         // the lower right, past the bag
                : new[]
                {
                    Spot(1588f, 425f, 210f, 220.5f, 1920f, 1080f), Spot(1700f, 457f, 210f, 220.5f, 1920f, 1080f),
                    Spot(1556f, 505f, 210f, 220.5f, 1920f, 1080f), Spot(292f, 569f, 210f, 220.5f, 1920f, 1080f),
                    Spot(388f, 681f, 210f, 220.5f, 1920f, 1080f)
                };
        }

        static int Mod(int a, int n) => ((a % n) + n) % n;

        /// <summary>The monster of appearance <paramref name="k"/>: Loop in order, shifted by one each time round, so a
        /// monster visits a different anchor every loop (never the same monster twice in a row).</summary>
        public static int MonsterIndex(int k)
        {
            var n = ConstellationSet.Loop.Length;
            return Mod(k + Mathf.FloorToInt(k / (float)n), n);
        }

        /// <summary>The figure's box (stage px) for appearance <paramref name="k"/>: its spot's centre and height, the
        /// monster's aspect, no wider than the spot allows; Q9k2: on the menu's own stage the lane's spot
        /// (<see cref="StageSpots"/>, picked by <see cref="Pick"/> where a lane has several), in a window its anchor; then
        /// fitted inside the window for the figure's whole life (<see cref="FitInside"/>).</summary>
        public Rect BoxFor(int k, ConstellationSet.Monster m) => BoxFor(k, m, out _);

        /// <summary><see cref="BoxFor(int, ConstellationSet.Monster)"/>, with <paramref name="slotPx"/>: the knot test's
        /// measure (<see cref="Fit"/>).</summary>
        public Rect BoxFor(int k, ConstellationSet.Monster m, out float slotPx)
        {
            if (!CosmosSky.IsStageSized(Frame))
            {
                var anchors = AnchorsFor(_kind);
                return Fit(anchors[Mod(k, anchors.Length)], m, k, Frame, _stagePx, out slotPx);
            }

            var spots = StageSpots(_kind, _lane);
            // Battery Saver's still keeps the first spot: a pick there would read piece times unrelated to the held frame
            var rig = spots.Length > 1 && !WrldzTheme.BatterySaver ? ReadyRig() : null;
            var i = rig != null ? Pick(k, m, spots, rig) : 0;
            return Fit(spots[i], m, k, Frame, _stagePx, out slotPx);
        }

        /// <summary>Q9k2: <see cref="BoxAt"/> then <see cref="FitInside"/>; <paramref name="slotPx"/> is the knot test's measure
        /// (stage px): the spot's own height at FitInside's scale, so a wide monster held to its spot's width (Winged Kuriboh
        /// in the result box, ~190 x 137) still counts as its spot's height; but never more than the figure's drawn longer
        /// side, so a narrow window's slivers stay knots.</summary>
        static Rect Fit(Vector4 a, ConstellationSet.Monster m, int k, Rect frame, float stagePx, out float slotPx)
        {
            var raw = BoxAt(a, m, frame);
            var b = FitInside(raw, k, frame, stagePx);
            slotPx = Mathf.Min(a.z * frame.height * (b.height / Mathf.Max(1e-3f, raw.height)),
                Mathf.Max(b.width, b.height)) * stagePx;
            return b;
        }

        static Rect BoxAt(Vector4 a, ConstellationSet.Monster m, Rect frame)
        {
            var h = a.z * frame.height;
            var w = h * Mathf.Max(.2f, m != null ? m.Aspect : 1f);
            var maxW = frame.width * a.w;
            if (w > maxW)
            {
                h *= maxW / w;
                w = maxW;
            }

            return new Rect(a.x * frame.width - w * .5f, a.y * frame.height - h * .5f, w, h);
        }

        /// <summary>Q9k2: how far a figure's life reaches past its box (stage-rect units; left, top, right, bottom): its turn
        /// (the box's corners swing up to <see cref="SpinOf"/> x 6.6 s) and its drift (<see cref="DriftPx"/> px / s along
        /// <see cref="DriftDir"/>, IgniteAt - Life / 2 .. EndAt - Life / 2 s from its mid-life).</summary>
        static Vector4 LifeReach(Rect b, int k)
        {
            var dt0 = IgniteAt - Life * .5f;
            var dt1 = EndAt - Life * .5f;
            var ang = Mathf.Abs(SpinOf(k)) * Mathf.Max(-dt0, dt1) * Mathf.Deg2Rad;
            float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
            var ex = Mathf.Max(0f, (c * b.width + s * b.height - b.width) * .5f);
            var ey = Mathf.Max(0f, (s * b.width + c * b.height - b.height) * .5f);
            // the drift in stage px, y down: (DriftDir.x, -DriftDir.y) x DriftPx x dt
            float x0 = DriftDir.x * DriftPx * dt0, x1 = DriftDir.x * DriftPx * dt1;
            float y0 = -DriftDir.y * DriftPx * dt0, y1 = -DriftDir.y * DriftPx * dt1;
            return new Vector4(ex + Mathf.Max(0f, -Mathf.Min(x0, x1)), ey + Mathf.Max(0f, -Mathf.Min(y0, y1)),
                ex + Mathf.Max(0f, Mathf.Max(x0, x1)), ey + Mathf.Max(0f, Mathf.Max(y0, y1)));
        }

        /// <summary>Q9k2: <paramref name="b"/> moved (and, only when the window is too small, shrunk about its centre) so the
        /// figure's whole life (<see cref="LifeReach"/>) and its stars' glow stay <see cref="EdgeMarginPx"/> stage px inside
        /// <paramref name="frame"/> (<paramref name="stagePx"/> stage px per unit).</summary>
        static Rect FitInside(Rect b, int k, Rect frame, float stagePx)
        {
            float W = frame.width, H = frame.height;
            // + a key star's quad (OnPopulateMesh: 12 x its scale)
            var m = EdgeMarginPx / Mathf.Max(1e-3f, stagePx) + 12f * Mathf.Max(.75f, b.height / 420f);
            var r = LifeReach(b, k);
            var needW = b.width + r.x + r.z;
            var needH = b.height + r.y + r.w;
            var s = Mathf.Min(1f, Mathf.Min((W - 2f * m) / Mathf.Max(1f, needW), (H - 2f * m) / Mathf.Max(1f, needH)));
            if (s < 1f)
            {
                s = Mathf.Max(.01f, s);
                var c = b.center;
                b = new Rect(c.x - b.width * s * .5f, c.y - b.height * s * .5f, b.width * s, b.height * s);
                r = LifeReach(b, k);
            }

            var dx = 0f;
            if (b.xMin - r.x < m) dx = m - (b.xMin - r.x);
            else if (b.xMax + r.z > W - m) dx = W - m - (b.xMax + r.z);
            var dy = 0f;
            if (b.yMin - r.y < m) dy = m - (b.yMin - r.y);
            else if (b.yMax + r.w > H - m) dy = H - m - (b.yMax + r.w);
            return new Rect(b.x + dx, b.y + dy, b.width, b.height);
        }

        /// <summary>Q9k2: whether lane <paramref name="lane"/> of a sky on <paramref name="stage"/> (<paramref name="stagePx"/>
        /// stage px per unit) draws any figure at least <see cref="MinFigurePx"/> tall, fitted inside its window.</summary>
        public static bool LaneDraws(Rect stage, MenuLayoutKind kind, ConstellationSet set, int lane, float stagePx)
        {
            if (set == null || set.Monsters.Count == 0) return false;
            var px = stagePx > 1e-3f ? stagePx : 1f;
            var full = CosmosSky.IsStageSized(stage);
            var spots = full ? StageSpots(kind, lane) : AnchorsFor(kind);
            for (var i = 0; i < spots.Length; i++)
            {
                // a window's anchor serves the appearances k = i (mod 6), so only its own lane's parity
                if (!full && Mod(i, 2) != lane) continue;
                var k = full ? lane + 2 * i : i;
                foreach (var m in set.Monsters)
                {
                    Fit(spots[i], m, k, stage, px, out var slot);
                    if (slot >= MinFigurePx) return true;
                }
            }

            return false;
        }

        /// <summary>Q9k2: the menu's puzzle (PuzzleRig on the stage this sky's host sits on: the Room's parent), once its pieces
        /// are built (play mode); null elsewhere (a window, the descent, the deck hall, edit mode).</summary>
        PuzzleRig ReadyRig()
        {
            if (_rig == null)
            {
                if (!Application.isPlaying) return null;
                var cosmos = transform.parent;
                var host = cosmos != null ? cosmos.parent : null;
                var stage = host != null ? host.parent : null;
                if (stage == null) return null;
                for (var i = 0; i < stage.childCount && _rig == null; i++)
                    if (stage.GetChild(i).TryGetComponent(out PuzzleRig r))
                        _rig = r;
                if (_rig == null) return null;
            }

            return _rig.PieceCount > 0 && _rig.Cam != null ? _rig : null;
        }

        /// <summary>
        /// Q9k2: the spot of appearance <paramref name="k"/> among <paramref name="spots"/>, by where the floating puzzle pieces
        /// will be in its life: their loops are a pure function of the menu clock (PuzzleRig.FloatPose: a Lissajous loop
        /// about a seeded centre), and <see cref="PuzzleRig.FloatsInKeepClear"/> answers, for one stage rect and one menu
        /// time, how many reach into it (each piece by its whole turning reach). For each spot, every
        /// <see cref="ProbeStep"/> s of the figure's life, the figure's turned and drifted box is split into
        /// <see cref="ProbeCells"/> x <see cref="ProbeCells"/> cells; the score counts the (time, cell) pairs a piece reaches.
        /// The lowest score wins, ties to the earlier spot. The rig's KeepClear (his eye's zone, read only at its build and by
        /// this count) is borrowed for the count and always put back. At most 5 x 17 x 25 counts of 14 pieces per pick.
        /// </summary>
        int Pick(int k, ConstellationSet.Monster m, Vector4[] spots, PuzzleRig rig)
        {
            var keep = rig.KeepClear;
            var best = 0;
            var bestScore = int.MaxValue;
            var t0 = k * Step + _shift;
            try
            {
                for (var i = 0; i < spots.Length; i++)
                {
                    var b = FitInside(BoxAt(spots[i], m, Frame), k, Frame, _stagePx);
                    var score = 0;
                    for (var tau = IgniteAt; tau <= EndAt + 1e-3f && score < bestScore; tau += ProbeStep)
                    {
                        var dt = tau - Life * .5f;
                        var a = SpinOf(k) * dt * Mathf.Deg2Rad;
                        float c = Mathf.Abs(Mathf.Cos(a)), s = Mathf.Abs(Mathf.Sin(a));
                        var hx = (c * b.width + s * b.height) * .5f + 6f;
                        var hy = (s * b.width + c * b.height) * .5f + 6f;
                        // the drift in stage px, y down (the shader's, about the mid-life)
                        var cx = b.center.x + DriftDir.x * DriftPx * dt;
                        var cy = b.center.y - DriftDir.y * DriftPx * dt;
                        float x0 = cx - hx, y0 = cy - hy, cw = 2f * hx / ProbeCells, ch = 2f * hy / ProbeCells;
                        for (var ix = 0; ix < ProbeCells; ix++)
                        for (var iy = 0; iy < ProbeCells; iy++)
                        {
                            rig.KeepClear = new Rect(x0 + ix * cw, y0 + iy * ch, cw, ch);
                            if (rig.FloatsInKeepClear(t0 + tau) > 0) score++;
                        }
                    }

                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = i;
                    }
                }
            }
            finally
            {
                rig.KeepClear = keep;
            }

            return best;
        }

        /// <summary>The ghost's alpha at <paramref name="local"/> s into a figure's life.</summary>
        public static float GhostAlpha(float local)
        {
            if (local < 2.2f || local > 12.8f) return 0f;
            if (local < 4.6f) return GhostMax * Mathf.SmoothStep(0f, 1f, (local - 2.2f) / 2.4f);
            if (local < 10.4f) return GhostMax;
            return GhostMax * (1f - Mathf.SmoothStep(0f, 1f, (local - 10.4f) / 2.4f));
        }

        /// <summary>This lane's latest appearance at sky time <paramref name="t"/> (int.MinValue before its first).</summary>
        public static int AppearanceAt(float t, int lane)
        {
            var k = Mathf.FloorToInt(t / Step);
            if (Mod(k, 2) != lane) k--;
            return k < 0 ? int.MinValue : k;
        }

        /// <summary>The spin (deg / s) of appearance <paramref name="k"/>: Q9k 0.6-1.0 (was 1.2-2.0), alternating in sense,
        /// so a figure turns at most ~7 deg either way over its life and stays in its open sky.</summary>
        public static float SpinOf(int k) => (Mod(k, 2) == 0 ? 1f : -1f) * (.6f + .4f * Mathf.Repeat(k * .618f, 1f));

        /// <summary>Q9k: the figure time at sky time <paramref name="skyTime"/>: the same, or under Battery Saver
        /// <see cref="SaverFigureTime"/> (both lanes fully drawn in the still).</summary>
        public static float FigureTime(float skyTime) => WrldzTheme.BatterySaver ? SaverFigureTime : skyTime;

        protected override void Update()
        {
            base.Update();
            Tick();
            UpdateShown();
        }

        /// <summary>Q9k3: how long the menu's figures take to fade out under a sheet, or back in (s).</summary>
        public const float CoverFade = .35f;

        float _shown = 1f;

        /// <summary>
        /// Q9k3: on the menu's own stage, the figures (stars, lines and ghost) fade out while a sheet, a popover, the bag or a
        /// hub modal is over the menu: the window brings its own sky and figures, and the menu's figure would sit cut under
        /// its rim (Q9k2's review: the settings sheet's rim through Kuriboh's eye, the DUEL choice door's rim on its claw).
        /// Both must hold: the rig is <see cref="PuzzleRig.Mode.Away"/> (so a gated open hides them at its flash) and
        /// <see cref="PuzzleRig.Covered"/> (so the intro, which starts Away with nothing over the menu, keeps its first
        /// figure, and a closed window gives them back at once instead of at the reassembly's flash). Snapped in captures and
        /// under Battery Saver. The canvas renderers' alpha reaches the shader in the vertex alpha.
        /// </summary>
        void UpdateShown()
        {
            var target = 1f;
            if (Application.isPlaying && CosmosSky.IsStageSized(Frame))
            {
                var rig = ReadyRig();
                if (rig != null && rig.Current == PuzzleRig.Mode.Away)
                {
                    var cov = false;
                    try
                    {
                        cov = rig.Covered != null && rig.Covered();
                    }
                    catch
                    {
                        cov = false;
                    }

                    if (cov) target = 0f;
                }
            }

            var v = MenuV6Clock.Frozen || WrldzTheme.BatterySaver
                ? target
                : Mathf.MoveTowards(_shown, target, Time.unscaledDeltaTime / CoverFade);
            if (Mathf.Abs(v - _shown) < 1e-4f) return;
            _shown = v;
            canvasRenderer.SetAlpha(v);
            if (_ghost != null) _ghost.canvasRenderer.SetAlpha(v);
        }

        void Tick()
        {
            var sky = CosmosSky.SkyTime;
            var t = FigureTime(sky);
            var shift = sky - t;
            var k = AppearanceAt(t, _lane);
            // Q9k2: an appearance whose spot was picked before the menu's puzzle was built (the first one, built with the sky)
            // is picked again once it is, while its figure has not started drawing
            var repick = _pickedBlind && k == _cycle && k != int.MinValue && t - k * Step < IgniteAt && ReadyRig() != null;
            if (k != _cycle || Mathf.Abs(shift - _shift) > 1e-3f || repick)
            {
                _cycle = k;
                _shift = shift;
                _pickedBlind = false;
                Current = null;
                _box = Rect.zero;
                _ghost.enabled = false;
                if (k != int.MinValue)
                {
                    var key = ConstellationSet.Loop[MonsterIndex(k)];
                    var m = _set.ByKey(key) ?? _set.Monsters[Mod(k, _set.Monsters.Count)];
                    var box = BoxFor(k, m, out var slot);
                    _pickedBlind = CosmosSky.IsStageSized(Frame) && StageSpots(_kind, _lane).Length > 1 &&
                                   !WrldzTheme.BatterySaver && ReadyRig() == null;
                    // Q9k2: a figure that would be a knot (its spot under MinFigurePx tall) is not drawn
                    if (slot >= MinFigurePx) Show(k, m, box);
                }

                SetVerticesDirty();
            }

            if (_ghost != null && _ghost.enabled && Current != null)
            {
                var local = t - _cycle * Step;
                var a = GhostAlpha(local);
                var col = _ghost.color;
                if (Mathf.Abs(col.a - a) > 0.002f) _ghost.color = new Color(1f, 1f, 1f, a);
                // the ghost turns and drifts with its stars, as the shader moves them (about the life's middle, in this
                // graphic's local units, with the pointer parallax)
                var dt = local - Life * .5f;
                var gr = _ghost.rectTransform;
                gr.localRotation = Quaternion.Euler(0f, 0f, _spin * dt);
                gr.anchoredPosition = DriftDir * (DriftPx * dt) + CosmosSky.Parallax * .3f;
            }
        }

        /// <summary>Appearance <paramref name="k"/> of <paramref name="m"/> in <paramref name="box"/>: its spin, its mid-life and
        /// its ghost.</summary>
        void Show(int k, ConstellationSet.Monster m, Rect box)
        {
            Current = m;
            _box = box;
            _spin = SpinOf(k);
            if (Own != null)
            {
                Own.SetFloat(SpinId, _spin);
                Own.SetFloat(MidId, k * Step + Life * .5f + _shift);
            }

            var tex = MenuV6Art.LocalAsset<Texture2D>(CosmosSky.GhostRoot + m.Key);
            _ghost.texture = tex;
            _ghost.enabled = tex != null;
            if (tex == null) return;
            // Q9k2: the ghost is anchored to the figure's box as fractions of the stage rect, the same mapping the stars take
            // (Local: stage px to this graphic's rect, x and y each by their own scale), so it stays on its stars when the
            // window's rect changes after the build (a duel canvas's scaler applies after the VS slate is built: its rect grew
            // 1 / .74 and the stars followed while the ghost, placed once in local units, stayed at .74 of the way out)
            var gr = _ghost.rectTransform;
            gr.anchorMin = new Vector2(box.xMin / Frame.width, 1f - box.yMax / Frame.height);
            gr.anchorMax = new Vector2(box.xMax / Frame.width, 1f - box.yMin / Frame.height);
            gr.pivot = new Vector2(.5f, .5f);
            gr.sizeDelta = Vector2.zero;
            gr.anchoredPosition = Vector2.zero;
            gr.localRotation = Quaternion.identity;
        }

        /// <summary>The figures' drift (local, y up): the star field's own drift direction.</summary>
        static readonly Vector2 DriftDir = new Vector2(-1f, -.2f).normalized;

        /// <summary>Q9k: one soft cream-gold per figure for its lines, nudged 18 % toward the art's mean hue.</summary>
        public static Color Tone(ConstellationSet.Monster m)
        {
            float r = 0f, g = 0f, b = 0f;
            foreach (var s in m.Stars)
            {
                r += s.Col.r;
                g += s.Col.g;
                b += s.Col.b;
            }

            var mx = Mathf.Max(1e-3f, Mathf.Max(r, Mathf.Max(g, b)));
            return new Color(0.82f + 0.18f * r / mx, 0.86f * 0.82f + 0.18f * g / mx, 0.62f * 0.82f + 0.18f * b / mx, 1f);
        }

        /// <summary>Q9k: how far the drawing has to travel to reach each star (box heights): Dijkstra from the art's first
        /// star along the lines; a jump to a separate part of the figure costs 1.5x its gap (the tip waits, unseen).</summary>
        static float[] DrawDistances(ConstellationSet.Chart ch, float aspect)
        {
            var n = ch.P.Length;
            var adj = new bool[n * n];
            foreach (var l in ch.Lines)
            {
                adj[l.x * n + l.y] = true;
                adj[l.y * n + l.x] = true;
            }

            // the parts (connected by lines)
            var comp = new int[n];
            for (var i = 0; i < n; i++) comp[i] = -1;
            var nc = 0;
            var stack = new Stack<int>();
            for (var s0 = 0; s0 < n; s0++)
            {
                if (comp[s0] >= 0) continue;
                comp[s0] = nc;
                stack.Push(s0);
                while (stack.Count > 0)
                {
                    var x = stack.Pop();
                    for (var y = 0; y < n; y++)
                    {
                        if (!adj[x * n + y] || comp[y] >= 0) continue;
                        comp[y] = nc;
                        stack.Push(y);
                    }
                }

                nc++;
            }

            var seed = 0;
            for (var i = 1; i < n; i++)
                if (ch.Order[i] < ch.Order[seed])
                    seed = i;
            var D = new float[n];
            var done = new bool[n];
            for (var i = 0; i < n; i++) D[i] = float.MaxValue;
            D[seed] = 0f;
            for (var it = 0; it < n; it++)
            {
                var u = -1;
                for (var i = 0; i < n; i++)
                    if (!done[i] && (u < 0 || D[i] < D[u]))
                        u = i;
                if (u < 0 || D[u] == float.MaxValue) break;
                done[u] = true;
                for (var v = 0; v < n; v++)
                {
                    if (done[v]) continue;
                    float c;
                    var dv = ch.P[v] - ch.P[u];
                    var dist = new Vector2(dv.x * aspect, dv.y).magnitude;
                    if (adj[u * n + v]) c = dist;
                    else if (comp[v] != comp[u]) c = dist * 1.5f;
                    else continue;
                    if (D[u] + c < D[v]) D[v] = D[u] + c;
                }
            }

            for (var i = 0; i < n; i++)
                if (D[i] == float.MaxValue)
                    D[i] = 0f;
            return D;
        }

        static float Hash01(int i)
        {
            var h = (uint)i * 2654435761u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            return (h >> 8) * (1f / 16777216f);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!Ready || Current == null || _cycle == int.MinValue) return;
            var ch = ConstellationChart.For(Current);
            if (ch == null || ch.P.Length == 0) return;
            var n = ch.P.Length;
            var t0 = _cycle * Step + _shift;
            var end = t0 + EndAt;
            var u = Unit;
            var bh = Mathf.Max(1f, _box.height);
            var centre = Local(_box.center.x, _box.center.y);
            var pts = new Vector3[n];
            for (var i = 0; i < n; i++) pts[i] = Local(_box.x + ch.P[i].x * _box.width, _box.y + ch.P[i].y * bh);

            // the drawing's timeline: each star lights when the spreading tip reaches it
            var D = DrawDistances(ch, _box.width / bh);
            var maxD = 0f;
            foreach (var d in D) maxD = Mathf.Max(maxD, d);
            var speed = maxD > 1e-4f ? maxD / IgniteSpan : 1f;   // box heights / s
            var ign = new float[n];
            for (var i = 0; i < n; i++) ign[i] = t0 + IgniteAt + D[i] / speed;
            var speedPx = speed * bh * u;
            var sc = Mathf.Max(.75f, bh / 420f);
            var tone = (Color32)Tone(Current);

            // a vertex's offset from the figure's centre (the shader turns it about the centre). Q9k2: in this graphic's local
            // units, as the shader applies it (x _Rect.z = canvas units per local unit) and as the ghost turns (stage px on
            // the menu's own stage)
            Vector2 Off(Vector3 p) => (Vector2)(p - centre);

            // lines first (under the stars): quads trimmed by a gap at each star, uv0.x = px from star a
            foreach (var l in ch.Lines)
            {
                var a = pts[l.x];
                var b = pts[l.y];
                var d = (Vector2)(b - a);
                var len = d.magnitude;
                var gu = (ch.Key[l.x] ? 7f : 4.5f) * sc * u;
                var gv = (ch.Key[l.y] ? 7f : 4.5f) * sc * u;
                if (len < gu + gv + 2f * u) continue;
                var dir = d / len;
                var nrm = new Vector2(-dir.y, dir.x) * (6f * sc * u);
                var p0 = a + (Vector3)(dir * gu);
                var p1 = b - (Vector3)(dir * gv);
                var A = new Vector4(3f, speedPx, ign[l.x], end);
                var i0 = vh.currentVertCount;

                void AddV(Vector3 p, float s, float across)
                {
                    var o = Off(p);
                    var v = V(p, tone, Vector2.zero, A, new Vector4(ign[l.y], len, o.x, o.y));
                    v.uv0 = new Vector4(s, across, gu, gv);
                    vh.AddVert(v);
                }

                AddV(p0 - (Vector3)nrm, gu, -1f);
                AddV(p0 + (Vector3)nrm, gu, 1f);
                AddV(p1 + (Vector3)nrm, len - gv, 1f);
                AddV(p1 - (Vector3)nrm, len - gv, -1f);
                vh.AddTriangle(i0, i0 + 1, i0 + 2);
                vh.AddTriangle(i0 + 2, i0 + 3, i0);
            }

            // the stars: key stars brighter with tiny spikes, the rest dimmer, a little spread; colour = the art's
            var warm = new Color(1f, .95f, .85f, 1f);
            for (var i = 0; i < n; i++)
            {
                var key = ch.Key[i];
                var jit = Hash01(i * 7919 + 17);
                var mag = key ? 1.15f + .30f * jit : .50f + .24f * jit;
                var sig = (key ? 1.05f : .85f) * sc * u;
                var rq = (key ? 12f : 4.4f) * sc * u;
                var col = Color.Lerp(ch.Col[i], warm, .25f);
                col.a = 1f;
                var o = Off(pts[i]);
                Quad(vh, pts[i], col, new Vector4(2f, rq, ign[i], end), new Vector4(key ? 1f : .7f, sig, o.x, o.y),
                    mag, key ? 1f : 0f);
            }
        }
    }
}
