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
    /// <item><see cref="CosmosNebula"/>: the near-black ground, a slow nebula and a galaxy band in hard cel steps.</item>
    /// <item><see cref="CosmosStarField"/>: three drifting star layers (they wrap round the stage), glints, six shooting
    /// stars and two slowly turning spiral galaxies (Q3: the sky moves more).</item>
    /// <item><see cref="ConstellationField"/>: Q3 (owner: "more dynamic with constellations rotating through different
    /// monsters ... increase transparency of the duel monster constellations as they should not be so obtrusive but part of
    /// the background"): two lanes, a new figure every 7 s, each living 14 s (so two are up at once, far apart), looping
    /// through all six; its stars ignite, its lines draw between lit stars, a very faint ghost of the original art rises
    /// behind them, the whole figure turns slowly and drifts with the sky, then fades.
    /// The stars and lines come from Data/constellations.json, baked from each card's original artwork (the subject's
    /// outline and the boundaries of its large colour regions; every star takes the art's colour under it). The ghost is
    /// the artwork's cut-out, local only (the gitignored local art folder, Cosmos/: ripped pixels stay out of the public repo).</item>
    /// </list>
    /// Everything moves on the global <c>_WrldzCosmosT</c> = <see cref="MenuV6Clock.Now"/> (frozen in captures, so a still
    /// is a pure function of the menu clock); the meshes are built once (a figure's mesh once per 16 s cycle).
    /// Battery Saver: the sky holds still at <see cref="SaverTime"/>.
    /// </summary>
    public sealed class CosmosSky : MonoBehaviour
    {
        public const string NebulaShaderName = "WRLDZ/UI/CosmosSky";
        public const string StarShaderName = "WRLDZ/UI/CosmosStars";
        public const string DataFile = "constellations";
        public const string GhostRoot = MenuV6Art.LocalRoot + "Cosmos/ghost_";
        public const float SaverTime = 8f;

        public static readonly int TimeId = Shader.PropertyToID("_WrldzCosmosT");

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

            var neb = ForceNoShaders ? null : CosmosShaders.Get(NebulaShaderName);
            if (neb != null)
            {
                sky.Nebula = CosmosNebula.Create(rt, neb, stageRect);
            }

            var star = ForceNoShaders ? null : CosmosShaders.Get(StarShaderName);
            if (star != null)
            {
                sky.Stars = CosmosStarField.Create(rt, star, stageRect);
                var set = ConstellationSet.Load();
                if (set != null && set.Monsters.Count > 0)
                {
                    sky.Figures = ConstellationField.Create(rt, star, stageRect, kind, set, 0);
                    sky.Figures2 = ConstellationField.Create(rt, star, stageRect, kind, set, 1);
                }
            }

            return sky;
        }

        float _k = -1f;

        void LateUpdate()
        {
            Shader.SetGlobalFloat(TimeId, SkyTime);
            // the stars' vertices reach the shader in canvas units: send the stage's scale in them (MenuV6Stage.Fit's k)
            var cv = GetComponentInParent<Canvas>();
            if (cv == null) return;
            var m = cv.rootCanvas.transform.worldToLocalMatrix * transform.localToWorldMatrix;
            var k = m.MultiplyVector(Vector3.right).magnitude;
            if (k <= 0f || Mathf.Abs(k - _k) < 1e-4f) return;
            _k = k;
            if (Stars != null) Stars.SetStageScale(k);
            if (Figures != null) Figures.SetStageScale(k);
            if (Figures2 != null) Figures2.SetStageScale(k);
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

        /// <summary>The stage's scale in canvas units (the shader's _Rect.z).</summary>
        public void SetStageScale(float k)
        {
            if (Own != null) Own.SetVector("_Rect", new Vector4(Frame.width, Frame.height, k, 0f));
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
            var i = vh.currentVertCount;
            vh.AddVert(V(c, col, new Vector2(-1f, -1f), a, b));
            vh.AddVert(V(c, col, new Vector2(-1f, 1f), a, b));
            vh.AddVert(V(c, col, new Vector2(1f, 1f), a, b));
            vh.AddVert(V(c, col, new Vector2(1f, -1f), a, b));
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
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

    /// <summary>The drifting star layers, the shooting stars and the spiral galaxies (WRLDZ/UI/CosmosStars kinds 0, 1 and 4),
    /// seeded, built once.</summary>
    public sealed class CosmosStarField : CosmosGraphic
    {
        public const int Seed = 1101;

        // the star colours (sRGB): blue-white, white, warm white, violet, ember
        static readonly Color[] Temps =
        {
            new(0.78f, 0.85f, 1f), new(1f, 1f, 1f), new(1f, 0.94f, 0.82f), new(0.86f, 0.78f, 1f), new(1f, 0.82f, 0.62f)
        };

        public int Count { get; private set; }

        public static CosmosStarField Create(Transform parent, Shader s, Rect stage)
        {
            var g = Node(parent, "CosmosStars").AddComponent<CosmosStarField>();
            g.Frame = stage;
            g.Own = CosmosShaders.Make(s, "CosmosStars");
            if (g.Own != null) g.Own.SetVector("_Rect", new Vector4(stage.width, stage.height, 1f, 0f));
            g.raycastTarget = false;
            g.SetMaterialDirty();
            return g;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Count = 0;
            if (!Ready) return;
            var rng = new System.Random(Seed);
            float R() => (float)rng.NextDouble();
            var area = Frame.width * Frame.height / (1920f * 1080f);
            var u = Unit;
            // (count, size px, alpha, drift px/s, glint) per layer: far dust, the field, the bright near stars
            var layers = new[]
            {
                (n: (int)(900 * area), s0: 1.6f, s1: 2.8f, a0: .30f, a1: .70f, v: 6.5f, spike: 0f),
                (n: (int)(300 * area), s0: 2.8f, s1: 4.4f, a0: .55f, a1: .90f, v: 14f, spike: 0f),
                (n: (int)(60 * area), s0: 7f, s1: 13f, a0: .75f, a1: 1f, v: 27f, spike: .6f)
            };
            var dir = new Vector2(-1f, .2f).normalized;
            foreach (var L in layers)
            {
                for (var i = 0; i < L.n; i++)
                {
                    var p = Local(R() * Frame.width, R() * Frame.height);
                    var t = Temps[Mathf.Min(Temps.Length - 1, (int)(R() * Temps.Length))];
                    t.a = Mathf.Lerp(L.a0, L.a1, R());
                    var size = Mathf.Lerp(L.s0, L.s1, R() * R()) * u;
                    var drift = dir * L.v * (0.8f + 0.4f * R()) * u;
                    var spike = L.spike > 0f ? L.spike * (0.6f + 0.4f * R()) : 0f;
                    Quad(vh, p, t, new Vector4(0f, size, R() * 6.2832f, 0.6f + 1.8f * R()),
                        new Vector4(drift.x, -drift.y, spike, 0f));
                    Count++;
                }
            }

            // six shooting stars, each on its own period (one streak per period, its start hashed per cycle)
            var periods = new[] { 5.5f, 7.5f, 9.5f, 12f, 15f, 19f };
            for (var i = 0; i < periods.Length; i++)
            {
                var c = new Color(0.92f, 0.94f, 1f, 0.95f);
                Quad(vh, Vector3.zero, c, new Vector4(1f, (220f + 40f * (i % 3)) * u, i * 3.7f, periods[i]),
                    new Vector4(5f * u, 17f + i * 5f, 0f, 0f));
                Count++;
            }

            // Q3: two spiral galaxies, turning slowly (kind 4): stage-fraction centre, size px, tilt deg, inclination
            foreach (var gx in GalaxiesFor(Frame))
            {
                var c = new Color(gx.col.r, gx.col.g, gx.col.b, 1f);
                Quad(vh, Local(gx.x * Frame.width, gx.y * Frame.height), c,
                    new Vector4(4f, gx.size * u, gx.tilt * Mathf.Deg2Rad, gx.spin),
                    new Vector4(gx.incl, gx.seed, 0f, 0f));
                Count++;
            }
        }

        /// <summary>The galaxies: clear of the slates, the pieces and the cracks' terminals.</summary>
        public static (float x, float y, float size, float tilt, float incl, float spin, float seed, Color col)[] GalaxiesFor(Rect stage)
        {
            var portrait = stage.height > stage.width;
            return portrait
                ? new[]
                {
                    (.50f, .235f, 120f, -24f, .52f, .055f, .3f, new Color(.80f, .78f, 1f)),
                    (.13f, .585f, 130f, 32f, .46f, -.045f, .7f, new Color(1f, .86f, .80f))
                }
                : new[]
                {
                    (.40f, .13f, 150f, -28f, .50f, .055f, .3f, new Color(.80f, .78f, 1f)),
                    (.40f, .90f, 170f, 22f, .44f, -.045f, .7f, new Color(1f, .86f, .80f))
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
    /// Q3: one lane of the constellation loop (kinds 2 and 3 of WRLDZ/UI/CosmosStars). A new figure appears every
    /// <see cref="Step"/> s and lives <see cref="Life"/> s, the even appearances in lane 0 and the odd ones in lane 1, so two
    /// are up at once; appearance k shows Loop[k % 6] at an anchor that moves on each time round the loop. Its stars ignite,
    /// its lines draw between lit stars, the faint ghost of its original artwork (local only) rises behind it, the whole
    /// figure turns slowly about its centre and drifts with the stars (the shader: uv0.zw = spin deg / s, the figure's
    /// mid-life; uv2.zw = the vertex's offset from the figure's centre), then fades. Everything is a pure function of the
    /// menu clock. The figures are kept faint (<see cref="Gain"/>, <see cref="GhostMax"/>): part of the background.
    /// </summary>
    public sealed class ConstellationField : CosmosGraphic
    {
        public const float Step = 7f, Life = 14f;
        public const float IgniteAt = 0.4f, IgniteSpan = 2.6f, EndAt = 13.2f;
        public const float GhostMax = 0.022f, Gain = 0.45f, DriftPx = 5f;

        /// <summary>Q1's name for one figure's whole cycle (kept for the captures' notes).</summary>
        public const float Period = Life;

        ConstellationSet _set;
        MenuLayoutKind _kind;
        int _lane;
        int _cycle = int.MinValue;
        RawImage _ghost;
        Rect _box;
        float _spin;
        Vector2 _ghostBase;

        public ConstellationSet.Monster Current { get; private set; }
        public int Cycle => _cycle;
        public int Lane => _lane;
        public RawImage Ghost => _ghost;
        public Rect Box => _box;

        public static ConstellationField Create(Transform parent, Shader s, Rect stage, MenuLayoutKind kind, ConstellationSet set,
            int lane)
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

        /// <summary>The sky anchors (stage fractions: centre x, y and the figure's height), in the order appearances use them
        /// (appearance k at Anchors[k % 6]): only consecutive appearances are up together, and each consecutive pair (the
        /// last and the first too) is a box height or more apart, so the two figures never cross.</summary>
        Vector3[] Anchors => _kind == MenuLayoutKind.Portrait
            ? new[]
            {
                new Vector3(.32f, .20f, .18f), new Vector3(.68f, .66f, .18f), new Vector3(.36f, .38f, .18f),
                new Vector3(.62f, .84f, .17f), new Vector3(.66f, .30f, .18f), new Vector3(.34f, .52f, .18f)
            }
            : new[]
            {
                new Vector3(.36f, .27f, .40f), new Vector3(.62f, .74f, .40f), new Vector3(.50f, .18f, .36f),
                new Vector3(.50f, .84f, .36f), new Vector3(.64f, .28f, .40f), new Vector3(.38f, .72f, .40f)
            };

        static int Mod(int a, int n) => ((a % n) + n) % n;

        /// <summary>The monster of appearance <paramref name="k"/>: Loop in order, shifted by one each time round, so a
        /// monster visits a different anchor every loop (never the same monster twice in a row).</summary>
        public static int MonsterIndex(int k)
        {
            var n = ConstellationSet.Loop.Length;
            return Mod(k + Mathf.FloorToInt(k / (float)n), n);
        }

        /// <summary>The figure's box (stage px) for appearance <paramref name="k"/>: its anchor's centre and height, the
        /// monster's aspect.</summary>
        public Rect BoxFor(int k, ConstellationSet.Monster m)
        {
            var anchors = Anchors;
            var a = anchors[Mod(k, anchors.Length)];
            var h = a.z * Frame.height;
            var w = h * Mathf.Max(.2f, m.Aspect);
            var maxW = Frame.width * (_kind == MenuLayoutKind.Portrait ? .62f : .46f);
            if (w > maxW)
            {
                h *= maxW / w;
                w = maxW;
            }

            return new Rect(a.x * Frame.width - w * .5f, a.y * Frame.height - h * .5f, w, h);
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

        /// <summary>The spin (deg / s) of appearance <paramref name="k"/>: 1.2-2.0, alternating in sense.</summary>
        public static float SpinOf(int k) => (Mod(k, 2) == 0 ? 1f : -1f) * (1.2f + .8f * Mathf.Repeat(k * .618f, 1f));

        protected override void Update()
        {
            base.Update();
            Tick();
        }

        void Tick()
        {
            var t = CosmosSky.SkyTime;
            var k = AppearanceAt(t, _lane);
            if (k != _cycle)
            {
                _cycle = k;
                if (k == int.MinValue)
                {
                    Current = null;
                    _ghost.enabled = false;
                }
                else
                {
                    var key = ConstellationSet.Loop[MonsterIndex(k)];
                    Current = _set.ByKey(key) ?? _set.Monsters[Mod(k, _set.Monsters.Count)];
                    _box = BoxFor(k, Current);
                    _spin = SpinOf(k);
                    var tex = MenuV6Art.LocalAsset<Texture2D>(CosmosSky.GhostRoot + Current.Key);
                    _ghost.texture = tex;
                    _ghost.enabled = tex != null;
                    if (tex != null)
                    {
                        var gr = _ghost.rectTransform;
                        var r = rectTransform.rect;
                        gr.anchorMin = gr.anchorMax = new Vector2(.5f, .5f);
                        gr.pivot = new Vector2(.5f, .5f);
                        var u = Unit;
                        gr.sizeDelta = new Vector2(_box.width * u, _box.height * u);
                        var c = Local(_box.center.x, _box.center.y);
                        _ghostBase = new Vector2(c.x - r.center.x, c.y - r.center.y);
                        gr.anchoredPosition = _ghostBase;
                    }
                }

                SetVerticesDirty();
            }

            if (_ghost != null && _ghost.enabled && Current != null)
            {
                var local = t - _cycle * Step;
                var a = GhostAlpha(local);
                var col = _ghost.color;
                if (Mathf.Abs(col.a - a) > 0.002f) _ghost.color = new Color(1f, 1f, 1f, a);
                // the ghost turns and drifts with its stars (the shader's figure motion, about the life's middle)
                var dt = local - Life * .5f;
                var gr = _ghost.rectTransform;
                gr.localRotation = Quaternion.Euler(0f, 0f, _spin * dt);
                gr.anchoredPosition = _ghostBase + DriftDir * (DriftPx * dt * Unit);
            }
        }

        /// <summary>The figures' drift (local, y up): the star field's own drift direction.</summary>
        static readonly Vector2 DriftDir = new Vector2(-1f, -.2f).normalized;

        static UIVertex Vf(Vector3 p, Color32 c, Vector2 corner, float spin, float mid, Vector4 a, Vector4 b)
        {
            var v = V(p, c, corner, a, b);
            v.uv0 = new Vector4(corner.x, corner.y, spin, mid);
            return v;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!Ready || Current == null || _cycle == int.MinValue) return;
            var t0 = _cycle * Step;
            var end = t0 + EndAt;
            var mid = t0 + Life * .5f;
            var u = Unit;
            var scale = _box.height / 600f;
            var centre = Local(_box.center.x, _box.center.y);
            var pts = new Vector3[Current.Stars.Count];
            var ign = new float[Current.Stars.Count];
            for (var i = 0; i < Current.Stars.Count; i++)
            {
                var s = Current.Stars[i];
                pts[i] = Local(_box.x + s.X * _box.width, _box.y + s.Y * _box.height);
                ign[i] = t0 + IgniteAt + s.Order * IgniteSpan;
            }

            // a vertex's offset from the figure's centre, in stage px (the shader turns it about the centre)
            Vector2 Off(Vector3 p) => (Vector2)(p - centre) / Mathf.Max(1e-4f, u);

            // lines first (under the stars)
            foreach (var l in Current.Lines)
            {
                var a = pts[l.x];
                var b = pts[l.y];
                var d = (Vector2)(b - a);
                var len = d.magnitude;
                if (len < 0.5f) continue;
                // drawn from the later-lit star toward the earlier one
                var from = ign[l.x] >= ign[l.y] ? a : b;
                var to = ign[l.x] >= ign[l.y] ? b : a;
                var dir = ((Vector2)(to - from)).normalized;
                var nrm = new Vector2(-dir.y, dir.x) * (2.6f * scale * u);
                var ca = Current.Stars[l.x].Col;
                var cb = Current.Stars[l.y].Col;
                var col = (Color32)new Color((ca.r + cb.r) * .5f, (ca.g + cb.g) * .5f, (ca.b + cb.b) * .5f, 1f);
                var A = new Vector4(3f, 1.4f * scale, ign[l.x], end);
                var i0 = vh.currentVertCount;
                void Add(Vector3 p, Vector2 corner)
                {
                    var o = Off(p);
                    vh.AddVert(Vf(p, col, corner, _spin, mid, A, new Vector4(ign[l.y], len / u, o.x, o.y)));
                }

                Add(from - (Vector3)nrm, new Vector2(0f, -1f));
                Add(from + (Vector3)nrm, new Vector2(0f, 1f));
                Add(to + (Vector3)nrm, new Vector2(1f, 1f));
                Add(to - (Vector3)nrm, new Vector2(1f, -1f));
                vh.AddTriangle(i0, i0 + 1, i0 + 2);
                vh.AddTriangle(i0 + 2, i0 + 3, i0);
            }

            for (var i = 0; i < Current.Stars.Count; i++)
            {
                var s = Current.Stars[i];
                var size = Mathf.Clamp(s.Size * 6f * scale, 2.5f, 12f) * u;
                var o = Off(pts[i]);
                var A = new Vector4(2f, size, ign[i], end);
                var B = new Vector4(1f, 0f, o.x, o.y);
                var i0 = vh.currentVertCount;
                vh.AddVert(Vf(pts[i], s.Col, new Vector2(-1f, -1f), _spin, mid, A, B));
                vh.AddVert(Vf(pts[i], s.Col, new Vector2(-1f, 1f), _spin, mid, A, B));
                vh.AddVert(Vf(pts[i], s.Col, new Vector2(1f, 1f), _spin, mid, A, B));
                vh.AddVert(Vf(pts[i], s.Col, new Vector2(1f, -1f), _spin, mid, A, B));
                vh.AddTriangle(i0, i0 + 1, i0 + 2);
                vh.AddTriangle(i0 + 2, i0 + 3, i0);
            }
        }
    }
}
