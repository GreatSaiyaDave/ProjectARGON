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
    /// <item><see cref="CosmosStarField"/>: three drifting star layers (they wrap round the stage), glints, shooting stars.</item>
    /// <item><see cref="ConstellationField"/>: one figure at a time (16 s each, looping): its stars ignite round the figure,
    /// its lines draw between lit stars, a faint ghost of the original art rises behind them, then all of it fades.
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
                    sky.Figures = ConstellationField.Create(rt, star, stageRect, kind, set);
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
        public static CosmosNebula Create(Transform parent, Shader s, Rect stage)
        {
            var g = Node(parent, "CosmosNebula").AddComponent<CosmosNebula>();
            g.Frame = stage;
            g.Own = CosmosShaders.Make(s, "CosmosNebula");
            if (g.Own != null) g.Own.SetFloat("_Aspect", stage.width / Mathf.Max(1f, stage.height));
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

    /// <summary>The drifting star layers and the shooting stars (WRLDZ/UI/CosmosStars kinds 0 and 1), seeded, built once.</summary>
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
                (n: (int)(900 * area), s0: 1.6f, s1: 2.8f, a0: .30f, a1: .70f, v: 4f, spike: 0f),
                (n: (int)(300 * area), s0: 2.8f, s1: 4.4f, a0: .55f, a1: .90f, v: 9f, spike: 0f),
                (n: (int)(60 * area), s0: 7f, s1: 13f, a0: .75f, a1: 1f, v: 17f, spike: .6f)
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

            // three shooting stars, each on its own period (one streak per period, its start hashed per cycle)
            var periods = new[] { 9.5f, 14f, 21f };
            for (var i = 0; i < periods.Length; i++)
            {
                var c = new Color(0.92f, 0.94f, 1f, 0.95f);
                Quad(vh, Vector3.zero, c, new Vector4(1f, (240f + 60f * i) * u, i * 3.7f, periods[i]),
                    new Vector4(5f * u, 17f + i * 5f, 0f, 0f));
                Count++;
            }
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
    /// One constellation at a time (kinds 2 and 3 of WRLDZ/UI/CosmosStars), looping through <see cref="ConstellationSet.Loop"/>
    /// every <see cref="Period"/> s at one of three sky anchors, with the faint ghost of its original artwork (local only).
    /// The cycle is a pure function of the menu clock: cycle n shows Loop[n % 6] at Anchors[n % 3].
    /// </summary>
    public sealed class ConstellationField : CosmosGraphic
    {
        public const float Period = 16f;
        public const float IgniteAt = 0.4f, IgniteSpan = 2.6f, EndAt = 15.2f;
        public const float GhostMax = 0.12f;

        ConstellationSet _set;
        MenuLayoutKind _kind;
        int _cycle = -1;
        RawImage _ghost;
        Rect _box;

        public ConstellationSet.Monster Current { get; private set; }
        public int Cycle => _cycle;
        public RawImage Ghost => _ghost;

        public static ConstellationField Create(Transform parent, Shader s, Rect stage, MenuLayoutKind kind, ConstellationSet set)
        {
            // the ghost first (under the stars)
            var gh = new GameObject("ConstellationGhost", typeof(RectTransform), typeof(RawImage));
            gh.transform.SetParent(parent, false);
            var ghost = gh.GetComponent<RawImage>();
            ghost.raycastTarget = false;
            ghost.color = new Color(1f, 1f, 1f, 0f);
            ghost.enabled = false;

            var g = Node(parent, "Constellations").AddComponent<ConstellationField>();
            g.Frame = stage;
            g._set = set;
            g._kind = kind;
            g._ghost = ghost;
            g.Own = CosmosShaders.Make(s, "Constellations");
            if (g.Own != null) g.Own.SetVector("_Rect", new Vector4(stage.width, stage.height, 1f, 0f));
            g.raycastTarget = false;
            g.SetMaterialDirty();
            g.Tick();
            return g;
        }

        /// <summary>The figure's box (stage px) for a cycle: the anchor's centre and height, the monster's aspect.</summary>
        public Rect BoxFor(int cycle, ConstellationSet.Monster m)
        {
            Vector3[] anchors = _kind == MenuLayoutKind.Portrait
                ? new[] { new Vector3(.50f, .30f, .33f), new Vector3(.50f, .62f, .33f), new Vector3(.50f, .45f, .36f) }
                : new[] { new Vector3(.37f, .44f, .62f), new Vector3(.63f, .44f, .62f), new Vector3(.50f, .38f, .58f) };
            var a = anchors[((cycle % anchors.Length) + anchors.Length) % anchors.Length];
            var h = a.z * Frame.height;
            var w = h * Mathf.Max(.2f, m.Aspect);
            var maxW = Frame.width * .92f;
            if (w > maxW)
            {
                h *= maxW / w;
                w = maxW;
            }

            return new Rect(a.x * Frame.width - w * .5f, a.y * Frame.height - h * .5f, w, h);
        }

        public static float GhostAlpha(float local)
        {
            if (local < 2.2f || local > 14.8f) return 0f;
            if (local < 5f) return GhostMax * Mathf.SmoothStep(0f, 1f, (local - 2.2f) / 2.8f);
            if (local < 12f) return GhostMax;
            return GhostMax * (1f - Mathf.SmoothStep(0f, 1f, (local - 12f) / 2.8f));
        }

        protected override void Update()
        {
            base.Update();
            Tick();
        }

        void Tick()
        {
            var t = CosmosSky.SkyTime;
            var cycle = Mathf.FloorToInt(t / Period);
            if (cycle != _cycle)
            {
                _cycle = cycle;
                var key = ConstellationSet.Loop[((cycle % ConstellationSet.Loop.Length) + ConstellationSet.Loop.Length) %
                                                ConstellationSet.Loop.Length];
                Current = _set.ByKey(key) ?? _set.Monsters[((cycle % _set.Monsters.Count) + _set.Monsters.Count) % _set.Monsters.Count];
                _box = BoxFor(cycle, Current);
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
                    gr.anchoredPosition = new Vector2(c.x - r.center.x, c.y - r.center.y);
                }

                SetVerticesDirty();
            }

            if (_ghost != null && _ghost.enabled)
            {
                var a = GhostAlpha(t - cycle * Period);
                var col = _ghost.color;
                if (Mathf.Abs(col.a - a) > 0.002f) _ghost.color = new Color(1f, 1f, 1f, a);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!Ready || Current == null) return;
            var t0 = _cycle * Period;
            var end = t0 + EndAt;
            var u = Unit;
            var scale = _box.height / 600f;
            var pts = new Vector3[Current.Stars.Count];
            var ign = new float[Current.Stars.Count];
            for (var i = 0; i < Current.Stars.Count; i++)
            {
                var s = Current.Stars[i];
                pts[i] = Local(_box.x + s.X * _box.width, _box.y + s.Y * _box.height);
                ign[i] = t0 + IgniteAt + s.Order * IgniteSpan;
            }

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
                var nrm = new Vector2(-dir.y, dir.x) * (3.2f * scale * u);
                var ca = Current.Stars[l.x].Col;
                var cb = Current.Stars[l.y].Col;
                var col = (Color32)new Color((ca.r + cb.r) * .5f, (ca.g + cb.g) * .5f, (ca.b + cb.b) * .5f, 1f);
                var A = new Vector4(3f, 1.4f * scale, ign[l.x], end);
                var B = new Vector4(ign[l.y], len / u, 0f, 0f);
                var i0 = vh.currentVertCount;
                vh.AddVert(V(from - (Vector3)nrm, col, new Vector2(0f, -1f), A, B));
                vh.AddVert(V(from + (Vector3)nrm, col, new Vector2(0f, 1f), A, B));
                vh.AddVert(V(to + (Vector3)nrm, col, new Vector2(1f, 1f), A, B));
                vh.AddVert(V(to - (Vector3)nrm, col, new Vector2(1f, -1f), A, B));
                vh.AddTriangle(i0, i0 + 1, i0 + 2);
                vh.AddTriangle(i0 + 2, i0 + 3, i0);
            }

            for (var i = 0; i < Current.Stars.Count; i++)
            {
                var s = Current.Stars[i];
                var size = Mathf.Clamp(s.Size * 7.5f * scale, 3f, 16f) * u;
                Quad(vh, pts[i], s.Col, new Vector4(2f, size, ign[i], end), new Vector4(1f, 0f, 0f, 0f));
            }
        }
    }
}
