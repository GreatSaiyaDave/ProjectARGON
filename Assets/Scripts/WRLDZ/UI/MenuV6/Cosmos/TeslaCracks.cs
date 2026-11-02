using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q3 (owner, 2026-11-01): "Change the cracks to be more like Tesla coil shaped and there should not be stars in the
    /// cracks, the cracks should have only swirling blacks and greys inside." The universe's cracks: from a few terminals
    /// on the stage's edges, each a fan of discharge arms that zigzag inward and fork, thinning to hairline sparks at their
    /// tips (a seeded walk, built once). Drawn by WRLDZ/UI/TeslaCrack in one mesh: every branch's dark halo, then every
    /// branch's grey lip, then every opening (opaque swirling greys), so a fork never shows a lip across another opening.
    /// The openings grow out of their terminals when the menu enters (0.25 s on, ~1.5 s), then breathe; the stars and the
    /// nebula stay outside them. They keep to the stage's margins, clear of the pieces in the middle.
    /// </summary>
    public sealed class TeslaCracks : CosmosGraphic
    {
        public const string ShaderName = "WRLDZ/UI/TeslaCrack";
        public const int Seed = 2611;
        public const float GrowStart = 0.25f, GrowSpeed = 720f;   // px / s along a branch
        public const int MaxBranches = 320, MaxPoints = 90;

        /// <summary>One discharge terminal: stage px (y down), heading in degrees (0 = right, 90 = down), the arms' reach and
        /// root width (px), how many arms fan out, and when it starts (s after <see cref="GrowStart"/>).</summary>
        public readonly struct Terminal
        {
            public readonly float X, Y, Heading, Length, Width, Delay;
            public readonly int Arms;

            public Terminal(float x, float y, float heading, float length, float width, int arms, float delay)
            {
                X = x;
                Y = y;
                Heading = heading;
                Length = length;
                Width = width;
                Arms = arms;
                Delay = delay;
            }
        }

        public sealed class Branch
        {
            public readonly List<Vector2> P = new();
            public readonly List<float> W = new(), A = new(), S = new();
            public int Depth;
            public float Seed;
        }

        public static Terminal[] TerminalsFor(MenuLayoutKind kind) => kind == MenuLayoutKind.Portrait
            ? new[]
            {
                new Terminal(0f, 330f, 8f, 400f, 29f, 3, 0f),
                new Terminal(1080f, 250f, 175f, 430f, 29f, 3, .12f),
                new Terminal(0f, 1640f, -12f, 220f, 22f, 2, .30f),
                new Terminal(1080f, 1560f, 190f, 230f, 22f, 2, .22f),
                new Terminal(330f, 2340f, -80f, 180f, 22f, 2, .38f),
                new Terminal(840f, 2340f, -100f, 200f, 22f, 2, .45f),
                new Terminal(20f, 2340f, -88f, 520f, 24f, 2, .18f),
                new Terminal(1060f, 0f, 94f, 360f, 22f, 2, .26f)
            }
            : new[]
            {
                new Terminal(0f, 150f, 12f, 560f, 36f, 3, 0f),
                new Terminal(1920f, 60f, 182f, 600f, 34f, 3, .10f),
                new Terminal(540f, 0f, 72f, 170f, 22f, 2, .32f),
                new Terminal(1080f, 0f, 96f, 130f, 19f, 2, .40f),
                new Terminal(0f, 1000f, -18f, 420f, 31f, 2, .20f),
                new Terminal(1920f, 1010f, 196f, 440f, 31f, 2, .28f),
                new Terminal(600f, 1080f, -76f, 150f, 22f, 2, .46f),
                new Terminal(1330f, 1080f, -104f, 150f, 22f, 2, .52f),
                new Terminal(0f, 640f, -5f, 90f, 17f, 2, .36f),
                new Terminal(1920f, 560f, 185f, 90f, 17f, 2, .42f)
            };

        public IReadOnlyList<Branch> Branches => _branches;
        public int VertexCount { get; private set; }

        /// <summary>False: the cracks open at once (no entrance, Battery Saver, a rebuilt menu).</summary>
        public bool Grow { get; private set; }

        List<Branch> _branches = new();

        public static TeslaCracks Create(Transform parent, Shader s, Rect stage, MenuLayoutKind kind, bool grow)
        {
            var node = Node(parent, "TeslaCracks");
            // its own canvas: the stage canvas's re-batches (the floating labels, the bag) never carry these ~4k vertices
            var cv = node.AddComponent<Canvas>();
            cv.overrideSorting = false;
            cv.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
            var g = node.AddComponent<TeslaCracks>();
            g.Frame = stage;
            g.Grow = grow;
            g._branches = Build(TerminalsFor(kind), Seed, grow);
            g.Own = CosmosShaders.Make(s, "TeslaCracks");
            if (g.Own != null) g.Own.SetVector("_Rect", new Vector4(stage.width, stage.height, 1f, 0f));
            g.raycastTarget = false;
            g.SetMaterialDirty();
            return g;
        }

        /// <summary>Q5: a crack with its own terminals in its own frame (a map slate's window of the universe: two small
        /// cracks from its corners). Same branches, shader and growth as the menu's.</summary>
        public static TeslaCracks CreateWith(Transform parent, Shader s, Rect stage, Terminal[] terms, int seed, bool grow)
        {
            var node = Node(parent, "TeslaCracks");
            var g = node.AddComponent<TeslaCracks>();
            g.Frame = stage;
            g.Grow = grow;
            // grown from now (the sky clock the shader reads), not from the menu's start: a sheet opened later still grows in
            if (grow && terms != null)
            {
                var now = CosmosSky.SkyTime;
                var shifted = new Terminal[terms.Length];
                for (var i = 0; i < terms.Length; i++)
                {
                    var t = terms[i];
                    shifted[i] = new Terminal(t.X, t.Y, t.Heading, t.Length, t.Width, t.Arms, t.Delay + now);
                }

                terms = shifted;
            }

            g._branches = Build(terms, seed, grow);
            g.Own = CosmosShaders.Make(s, "TeslaCracks");
            if (g.Own != null) g.Own.SetVector("_Rect", new Vector4(stage.width, stage.height, 1f, 0f));
            g.raycastTarget = false;
            g.SetMaterialDirty();
            return g;
        }

        float _k = -1f;

        /// <summary>The vertices reach the shader in root-canvas units: send the stage's scale in them (as CosmosSky does
        /// for the stars), so the widths stay in stage px at any screen aspect.</summary>
        void LateUpdate()
        {
            var cv = GetComponentInParent<Canvas>();
            if (cv == null) return;
            var m = cv.rootCanvas.transform.worldToLocalMatrix * transform.localToWorldMatrix;
            var k = m.MultiplyVector(Vector3.right).magnitude;
            if (k <= 0f || Mathf.Abs(k - _k) < 1e-4f) return;
            _k = k;
            SetStageScale(k);
        }

        /// <summary>The branches of every terminal (pure: the seed and the table decide every point).</summary>
        public static List<Branch> Build(Terminal[] terms, int seed, bool grow)
        {
            var list = new List<Branch>();
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            foreach (var tm in terms)
            {
                var t0 = grow ? GrowStart + tm.Delay : -100f;
                var arms = Mathf.Max(1, tm.Arms);
                var spread = arms > 1 ? 26f : 0f;
                for (var a = 0; a < arms; a++)
                {
                    var h = tm.Heading + (a - (arms - 1) * .5f) * spread + (R() - .5f) * 14f;
                    var len = tm.Length * (.72f + .28f * R());
                    var w = tm.Width * (a == arms / 2 ? 1f : .78f + .12f * R());
                    Arc(list, R, new Vector2(tm.X, tm.Y), h * Mathf.Deg2Rad, len, w, t0 + .05f * a, 0);
                }
            }

            return list;
        }

        static readonly float[] ForkP = { .18f, .14f, .09f, 0f };

        static void Arc(List<Branch> list, Func<float> R, Vector2 p0, float heading, float length, float w0, float t0, int depth)
        {
            if (list.Count >= MaxBranches) return;
            var b = new Branch { Depth = depth, Seed = R() };
            list.Add(b);
            b.P.Add(p0);
            b.W.Add(w0);
            b.A.Add(t0);
            b.S.Add(0f);
            var p = p0;
            var h = heading;
            var s = 0f;
            var sign = R() < .5f ? -1f : 1f;
            while (s < length && b.P.Count < MaxPoints)
            {
                var seg = Mathf.Lerp(7f, 20f, R()) * (depth == 0 ? 1.15f : 1f);
                if (R() < .72f) sign = -sign;   // the zigzag: most steps swing to the other side of the heading
                var dev = Mathf.Lerp(10f, 42f, R()) * sign * Mathf.Deg2Rad;
                p += new Vector2(Mathf.Cos(h + dev), Mathf.Sin(h + dev)) * seg;
                s += seg;
                h += (R() - .5f) * .24f;
                h = Mathf.Lerp(h, heading, .08f);
                var k = Mathf.Clamp01(1f - s / length);
                var w = w0 * Mathf.Pow(k, .65f);
                b.P.Add(p);
                b.W.Add(w);
                b.A.Add(t0 + s / GrowSpeed);
                b.S.Add(s);
                if (depth < 3 && s > 18f && k > .15f && R() < ForkP[depth])
                {
                    var side = R() < .5f ? -1f : 1f;
                    var ch = h + side * Mathf.Lerp(22f, 58f, R()) * Mathf.Deg2Rad;
                    var cl = (length - s) * Mathf.Lerp(.35f, .75f, R());
                    var cw = w * Mathf.Lerp(.38f, .6f, R());
                    if (cl > 16f && cw > 1.2f) Arc(list, R, p, ch, cl, cw, t0 + s / GrowSpeed, depth + 1);
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            VertexCount = 0;
            if (!Ready || _branches == null) return;
            var flip = new Vector2(1f, -1f);   // stage px (y down) to the graphic's local orientation (y up)
            for (var pass = 0; pass < 3; pass++)
            {
                foreach (var b in _branches)
                {
                    var n = b.P.Count;
                    if (n < 2) continue;
                    var i0 = vh.currentVertCount;
                    for (var i = 0; i < n; i++)
                    {
                        // the miter: the bisector of the two segments' normals, lengthened at the bends (capped)
                        Vector2 dPrev = i > 0 ? (b.P[i] - b.P[i - 1]).normalized : (b.P[1] - b.P[0]).normalized;
                        Vector2 dNext = i < n - 1 ? (b.P[i + 1] - b.P[i]).normalized : dPrev;
                        var n1 = new Vector2(-dPrev.y, dPrev.x);
                        var n2 = new Vector2(-dNext.y, dNext.x);
                        var m = n1 + n2;
                        m = m.sqrMagnitude > 1e-6f ? m.normalized : n2;
                        var miter = Mathf.Min(2.2f, 1f / Mathf.Max(.35f, Vector2.Dot(m, n2)));
                        var c = Local(b.P[i].x, b.P[i].y);
                        var nl = Vector2.Scale(m, flip);
                        var a1 = new Vector4(nl.x, nl.y, miter, 0f);
                        var a2 = new Vector4(b.W[i] * .5f, b.A[i], b.S[i], b.Seed);
                        vh.AddVert(V(c, new Color32(255, 255, 255, 255), new Vector2(-1f, pass), a1, a2));
                        vh.AddVert(V(c, new Color32(255, 255, 255, 255), new Vector2(1f, pass), a1, a2));
                    }

                    for (var i = 0; i < n - 1; i++)
                    {
                        var a = i0 + i * 2;
                        vh.AddTriangle(a, a + 1, a + 3);
                        vh.AddTriangle(a + 3, a + 2, a);
                    }
                }
            }

            VertexCount = vh.currentVertCount;
        }
    }
}
