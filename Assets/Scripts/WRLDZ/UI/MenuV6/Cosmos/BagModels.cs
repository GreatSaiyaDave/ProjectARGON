using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q2 (owner, 2026-11-01): "Create 3D assets for basic cardboard card sleeve boxes and the different deck boxes. They
    /// should appear in the players inventory as appropriate." The props of the 3D bag, built in code (no imported model):
    /// <list type="bullet">
    /// <item><see cref="SleeveBox"/>: a two-piece kraft cardboard sleeve box (body + a deeper-toned lid, a white label),
    /// sized to the box's backpack footprint (100 = 2×2, 500 = 3×3, 1000 = 4×3 cells).</item>
    /// <item><see cref="DeckBox"/>: an upright flip-top deck box in its emblem's colour (the attributes' own colours; the
    /// strategies and types a fixed palette), a hinge seam, a gold band and a light emblem plate.</item>
    /// <item><see cref="ArtifactBox"/>: the endless Artifact Deck Box, gold (drawn by the puzzle's gold).</item>
    /// <item><see cref="Binder"/>, <see cref="SoulCard"/>: the other things the case can hold.</item>
    /// </list>
    /// Every mesh carries vertex colours (sRGB; alpha 1), UV0 per face, and smooth outline normals in UV1. Units: one
    /// backpack cell = 1.
    /// </summary>
    public static class BagModels
    {
        public sealed class Builder
        {
            public readonly List<Vector3> P = new(), N = new(), S = new();
            public readonly List<Vector2> UV = new();
            public readonly List<Color32> C = new();
            public readonly List<int> T = new();

            /// <summary>An axis-aligned box: 6 faces, outward winding, per-face UV 0..1 (U along the face's width).</summary>
            public void Box(Vector3 centre, Vector3 size, Color col, float uvScale = 1f)
            {
                var h = size * .5f;
                var c32 = (Color32)col;
                void Face(Vector3 n, Vector3 u, Vector3 v, float su, float sv)
                {
                    var k = P.Count;
                    var o = centre + Vector3.Scale(n, h);
                    var a = o - u * su - v * sv;
                    var b = o - u * su + v * sv;
                    var c = o + u * su + v * sv;
                    var d = o + u * su - v * sv;
                    foreach (var p in new[] { a, b, c, d })
                    {
                        P.Add(p);
                        N.Add(n);
                        var rel = p - centre;
                        S.Add(new Vector3(Mathf.Sign(rel.x) / Mathf.Max(h.x, 1e-3f), Mathf.Sign(rel.y) / Mathf.Max(h.y, 1e-3f),
                            Mathf.Sign(rel.z) / Mathf.Max(h.z, 1e-3f)).normalized);
                        C.Add(c32);
                    }

                    UV.Add(new Vector2(0f, 0f));
                    UV.Add(new Vector2(0f, sv * 2f * uvScale));
                    UV.Add(new Vector2(su * 2f * uvScale, sv * 2f * uvScale));
                    UV.Add(new Vector2(su * 2f * uvScale, 0f));
                    // Unity: Cross(b - a, c - a) points to the front side
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) >= 0f)
                    {
                        T.Add(k); T.Add(k + 1); T.Add(k + 2);
                        T.Add(k + 2); T.Add(k + 3); T.Add(k);
                    }
                    else
                    {
                        T.Add(k); T.Add(k + 2); T.Add(k + 1);
                        T.Add(k + 2); T.Add(k); T.Add(k + 3);
                    }
                }

                Face(Vector3.right, Vector3.forward, Vector3.up, h.z, h.y);
                Face(Vector3.left, Vector3.forward, Vector3.up, h.z, h.y);
                Face(Vector3.up, Vector3.right, Vector3.forward, h.x, h.z);
                Face(Vector3.down, Vector3.right, Vector3.forward, h.x, h.z);
                Face(Vector3.forward, Vector3.right, Vector3.up, h.x, h.y);
                Face(Vector3.back, Vector3.right, Vector3.up, h.x, h.y);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                m.SetVertices(P);
                m.SetNormals(N);
                m.SetUVs(0, UV);
                m.SetUVs(1, S);
                m.SetColors(C);
                m.SetTriangles(T, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        // sRGB
        public static readonly Color Kraft = new(0.74f, 0.58f, 0.39f);
        public static readonly Color KraftLid = new(0.62f, 0.46f, 0.29f);
        public static readonly Color Label = new(0.93f, 0.91f, 0.84f);
        public static readonly Color Gold = new(0.86f, 0.67f, 0.28f);
        public static readonly Color Leather = new(0.25f, 0.15f, 0.09f);
        public static readonly Color LeatherDark = new(0.13f, 0.08f, 0.05f);
        public static readonly Color Stitch = new(0.78f, 0.64f, 0.42f);

        /// <summary>A sleeve box on a footprint of <paramref name="cells"/> (its centre at the origin, its base on y 0).</summary>
        public static Mesh SleeveBox(Vector2Int cells, out Vector3 size)
        {
            var b = new Builder();
            var w = cells.x * .9f;
            var d = cells.y * .9f;
            var hgt = .62f + .06f * Mathf.Max(cells.x, cells.y);
            size = new Vector3(w, hgt, d);
            b.Box(new Vector3(0f, hgt * .5f, 0f), new Vector3(w, hgt, d), Kraft, .5f);
            var lidH = hgt * .32f;
            b.Box(new Vector3(0f, hgt - lidH * .5f + .005f, 0f), new Vector3(w + .04f, lidH, d + .04f), KraftLid, .5f);
            b.Box(new Vector3(0f, hgt + .012f, 0f), new Vector3(w * .62f, .01f, d * .36f), Label);
            return b.Build("SleeveBox_" + cells.x + "x" + cells.y);
        }

        /// <summary>An upright deck box (base on y 0, front to -Z).</summary>
        public static Mesh DeckBox(Color body, out Vector3 size)
        {
            var b = new Builder();
            const float w = .66f, d = .44f, h = .96f;
            size = new Vector3(w, h, d);
            var lid = Color.Lerp(body, Color.black, .28f);
            b.Box(new Vector3(0f, h * .36f, 0f), new Vector3(w, h * .72f, d), body);
            b.Box(new Vector3(0f, h * .86f, 0f), new Vector3(w + .02f, h * .28f, d + .02f), lid);
            b.Box(new Vector3(0f, h * .70f, -d * .5f - .006f), new Vector3(w * .98f, .035f, .01f), Gold);
            b.Box(new Vector3(0f, h * .40f, -d * .5f - .008f), new Vector3(w * .62f, h * .34f, .01f),
                Color.Lerp(body, Color.white, .55f));
            return b.Build("DeckBox");
        }

        /// <summary>The Artifact Deck Box: a gold box with a lid and a raised eye plate (drawn with the puzzle's gold).</summary>
        public static Mesh ArtifactBox(out Vector3 size)
        {
            var b = new Builder();
            const float w = .9f, d = .62f, h = .74f;
            size = new Vector3(w, h, d);
            b.Box(new Vector3(0f, h * .38f, 0f), new Vector3(w, h * .76f, d), Gold);
            b.Box(new Vector3(0f, h * .88f, 0f), new Vector3(w + .06f, h * .24f, d + .06f), Gold);
            b.Box(new Vector3(0f, h * .42f, -d * .5f - .02f), new Vector3(w * .5f, h * .36f, .04f), Gold);
            return b.Build("ArtifactBox");
        }

        public static Mesh Binder(Vector2Int cells, out Vector3 size)
        {
            var b = new Builder();
            var w = cells.x * .88f;
            var d = cells.y * .88f;
            const float h = .3f;
            size = new Vector3(w, h, d);
            var cover = new Color(0.12f, 0.16f, 0.32f);
            b.Box(new Vector3(0f, h * .5f, 0f), new Vector3(w, h, d), cover);
            b.Box(new Vector3(-w * .5f + .06f, h * .5f, 0f), new Vector3(.12f, h + .02f, d + .02f), Color.Lerp(cover, Color.black, .35f));
            for (var i = -1; i <= 1; i++)
                b.Box(new Vector3(-w * .5f + .2f, h + .02f, i * d * .3f), new Vector3(.08f, .04f, .14f), new Color(.8f, .82f, .86f));
            return b.Build("Binder");
        }

        public static Mesh SoulCard(out Vector3 size)
        {
            var b = new Builder();
            size = new Vector3(.62f, .03f, .88f);
            b.Box(new Vector3(0f, .03f, 0f), new Vector3(.62f, .02f, .88f), new Color(.55f, .85f, 1f));
            return b.Build("SoulCard");
        }

        /// <summary>A deck box's colour by its emblem id: the attributes their own colour; the rest a fixed palette.</summary>
        public static Color DeckColor(string iconId, int index)
        {
            switch (iconId ?? "")
            {
                case "attr_dark": return new Color(.36f, .16f, .52f);
                case "attr_light": return new Color(.90f, .78f, .30f);
                case "attr_earth": return new Color(.52f, .36f, .20f);
                case "attr_water": return new Color(.16f, .40f, .78f);
                case "attr_fire": return new Color(.80f, .20f, .14f);
                case "attr_wind": return new Color(.22f, .62f, .32f);
                case "attr_divine": return new Color(.94f, .86f, .58f);
            }

            var pal = new[]
            {
                new Color(.14f, .22f, .48f), new Color(.55f, .10f, .16f), new Color(.10f, .38f, .36f), new Color(.30f, .30f, .34f),
                new Color(.42f, .22f, .50f), new Color(.60f, .38f, .12f)
            };
            var h = 0;
            foreach (var ch in iconId ?? "") h = h * 31 + ch;
            if (string.IsNullOrEmpty(iconId)) h = index;
            return pal[Mathf.Abs(h) % pal.Length];
        }

        /// <summary>A kraft cardboard texture (fibres and specks on the paper's brown), sRGB, made once.</summary>
        public static Texture2D KraftTexture()
        {
            const int s = 256;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, true, false) { name = "Kraft", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[s * s];
            var rng = new System.Random(77);
            for (var y = 0; y < s; y++)
            for (var x = 0; x < s; x++)
            {
                var n = Mathf.PerlinNoise(x * .045f, y * .045f) * .5f + Mathf.PerlinNoise(x * .21f, y * .012f) * .5f;
                var v = .9f + .12f * n + (float)(rng.NextDouble() - .5) * .05f;
                if (rng.NextDouble() < .004) v *= .7f;
                px[y * s + x] = new Color(Mathf.Clamp01(v), Mathf.Clamp01(v * .99f), Mathf.Clamp01(v * .96f), 1f);
            }

            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }

    /// <summary>The owner's Meshy backpack, baked by unity_build/q2/bake_pack.py into pack.bytes ("PAK1": the flap's hinge,
    /// then the body and the flap: positions, normals, UVs, a lining flag per vertex, indices; Unity frame, the front
    /// to -Z) + its base colour as it is.</summary>
    public sealed class PackMesh
    {
        public Mesh Body, Lid;
        public Vector3 Hinge;
        public Texture2D Albedo;

        /// <summary>Q5 ("PAK2", Tools/menu/bake_pack2.py: the pack split along its own seams): the parts that open, each on its
        /// hinge. Parent -1 = the pack's root; Pivot is in the pack's frame; the part opens by OpenDeg about Axis.</summary>
        public sealed class Part
        {
            public string Name;
            public int Parent;
            public Vector3 Pivot, Axis;
            public float OpenDeg;
            public Mesh Mesh;
        }

        public readonly List<Part> Parts = new();

        public Part Find(string name)
        {
            foreach (var p in Parts)
                if (p.Name == name) return p;
            return null;
        }

        public static PackMesh Load(byte[] bytes, Texture2D albedo)
        {
            if (bytes == null || bytes.Length < 20) return null;
            if (bytes[0] == (byte)'P' && bytes[1] == (byte)'A' && bytes[2] == (byte)'K' && bytes[3] == (byte)'2')
                return Load2(bytes, albedo);
            using var br = new BinaryReader(new MemoryStream(bytes));
            if (new string(br.ReadChars(4)) != "PAK1") return null;
            var pm = new PackMesh { Hinge = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()), Albedo = albedo };
            var parts = br.ReadInt32();
            for (var p = 0; p < parts; p++)
            {
                var name = System.Text.Encoding.UTF8.GetString(br.ReadBytes(br.ReadByte()));
                var vc = br.ReadInt32();
                var pos = Floats(br, vc * 3);
                var nrm = Floats(br, vc * 3);
                var uv = Floats(br, vc * 2);
                var flag = br.ReadBytes(vc);
                var ic = br.ReadInt32();
                var idx = new int[ic];
                Buffer.BlockCopy(br.ReadBytes(ic * 4), 0, idx, 0, ic * 4);
                var P = new Vector3[vc];
                var N = new Vector3[vc];
                var U = new Vector2[vc];
                var C = new Color32[vc];
                for (var i = 0; i < vc; i++)
                {
                    P[i] = new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
                    N[i] = new Vector3(nrm[i * 3], nrm[i * 3 + 1], nrm[i * 3 + 2]);
                    U[i] = new Vector2(uv[i * 2], uv[i * 2 + 1]);
                    C[i] = new Color32(255, 255, 255, flag[i] != 0 ? (byte)0 : (byte)255);
                }

                var m = new Mesh { name = "Pack_" + name, hideFlags = HideFlags.HideAndDontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.vertices = P;
                m.normals = N;
                m.uv = U;
                m.SetUVs(1, N);
                m.colors32 = C;
                m.triangles = idx;
                m.RecalculateBounds();
                if (name == "lid") pm.Lid = m;
                else pm.Body = m;
            }

            return pm.Body != null ? pm : null;
        }

        /// <summary>PAK2: "PAK2" + gzip(count, then per part: name, parent, pivot, axis, open degrees, the mesh as in PAK1).</summary>
        static PackMesh Load2(byte[] bytes, Texture2D albedo)
        {
            using var raw = new MemoryStream(bytes, 4, bytes.Length - 4);
            using var gz = new System.IO.Compression.GZipStream(raw, System.IO.Compression.CompressionMode.Decompress);
            using var ms = new MemoryStream();
            gz.CopyTo(ms);
            ms.Position = 0;
            using var br = new BinaryReader(ms);
            var pm = new PackMesh { Albedo = albedo };
            var parts = br.ReadInt32();
            for (var p = 0; p < parts; p++)
            {
                var name = System.Text.Encoding.UTF8.GetString(br.ReadBytes(br.ReadByte()));
                var part = new Part
                {
                    Name = name,
                    Parent = br.ReadInt32(),
                    Pivot = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    Axis = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    OpenDeg = br.ReadSingle()
                };
                part.Mesh = ReadMesh(br, name);
                pm.Parts.Add(part);
                if (name == "body") pm.Body = part.Mesh;
                else if (name == "lid")
                {
                    pm.Lid = part.Mesh;
                    pm.Hinge = part.Pivot;
                }
            }

            if (pm.Body != null) return pm;
            foreach (var part in pm.Parts)   // no body: nothing to show, and nothing left behind
                if (part.Mesh != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(part.Mesh);
                    else UnityEngine.Object.DestroyImmediate(part.Mesh);
                }

            return null;
        }

        static Mesh ReadMesh(BinaryReader br, string name)
        {
            var vc = br.ReadInt32();
            var pos = Floats(br, vc * 3);
            var nrm = Floats(br, vc * 3);
            var uv = Floats(br, vc * 2);
            var flag = br.ReadBytes(vc);
            var ic = br.ReadInt32();
            var idx = new int[ic];
            Buffer.BlockCopy(br.ReadBytes(ic * 4), 0, idx, 0, ic * 4);
            var P = new Vector3[vc];
            var N = new Vector3[vc];
            var U = new Vector2[vc];
            var C = new Color32[vc];
            for (var i = 0; i < vc; i++)
            {
                P[i] = new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
                N[i] = new Vector3(nrm[i * 3], nrm[i * 3 + 1], nrm[i * 3 + 2]);
                U[i] = new Vector2(uv[i * 2], uv[i * 2 + 1]);
                C[i] = FlagColor(flag[i]);
            }

            var m = new Mesh { name = "Pack_" + name, hideFlags = HideFlags.HideAndDontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.vertices = P;
            m.normals = N;
            m.uv = U;
            m.SetUVs(1, N);
            m.colors32 = C;
            m.triangles = idx;
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A pack vertex's flag as the colour MenuPropLit reads (its header): 0 the surface (white, alpha 1); 1 the
        /// flat cavity lining (alpha 0); 2 Q9l: the cloth's inside face, the albedo drawn soft and darker (alpha .45); 100 + k
        /// Q9l: a patch whose albedo is multiplied by k / 100 (k up to 155: rgb = k / 200 linear, alpha .8).</summary>
        static Color32 FlagColor(byte f)
        {
            if (f == 0) return new Color32(255, 255, 255, 255);
            if (f == 2) return new Color32(255, 255, 255, 115);
            if (f >= 100)
            {
                var g = (byte)Mathf.Clamp(Mathf.RoundToInt((f - 100) / 200f * 255f), 0, 255);
                return new Color32(g, g, g, 204);
            }

            return new Color32(255, 255, 255, 0);
        }

        static float[] Floats(BinaryReader br, int n)
        {
            var f = new float[n];
            Buffer.BlockCopy(br.ReadBytes(n * 4), 0, f, 0, n * 4);
            return f;
        }
    }
}
