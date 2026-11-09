using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>One piece of the Millennium Puzzle: its mesh (pivot = its centroid), where it sits in the whole puzzle
    /// (puzzle units: the square top is 1 wide; origin halfway between the tip and the top square; the eye face looks
    /// down -Z), and its outward face (the face a button turns to the camera).</summary>
    public sealed class PuzzlePiece
    {
        public string Name;
        public Mesh Mesh;
        public Vector3 Home;
        public Vector3 Face;
        public float Extent;

        /// <summary>Q7: the farthest vertex from the piece's pivot (its mesh origin, which it turns about), in Extents (the
        /// owner's pieces: .61 to .84).</summary>
        public float Radius;
    }

    /// <summary>
    /// Q1: the owner's 3D-print Millennium Puzzle (imported 10-16/17 as Assets/Models/MillenniumPuzzle/*.STL, 20 pieces in
    /// their assembled places), baked by unity_build/q1/bake_puzzle.py into the local-only art folder (Puzzle/puzzle_pieces.bytes): local
    /// only, like every other model or picture whose licence is not ours (the repo is public). A clone without that file
    /// gets <see cref="Fallback"/>: a plain inverted pyramid cut into 20 slabs, so the menu still works. The format:
    /// "PZL1", int count, then per piece: byte name length + UTF-8 name, float3 home, float3 face, int vertex count,
    /// float3[] positions, float3[] creased normals, float3[] smooth normals (the ink hull), int index count, int[] indices.
    /// </summary>
    public static class PuzzlePieces
    {
        public const string LocalPath = MenuV6Art.LocalRoot + "Puzzle/puzzle_pieces";

        /// <summary>Tests: ignore the owner's model (the fallback pieces).</summary>
        public static bool ForceFallback;

        /// <summary>The pieces, newly built (the caller owns the meshes and destroys them); <paramref name="owner"/> = true
        /// when they are the owner's model.</summary>
        public static List<PuzzlePiece> Load(out bool owner)
        {
            owner = false;
            if (!ForceFallback)
            {
                var ta = MenuV6Art.LocalAsset<TextAsset>(LocalPath);
                if (ta != null)
                {
                    try
                    {
                        var list = Parse(ta.bytes);
                        if (list.Count > 0)
                        {
                            owner = true;
                            return list;
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[WRLDZ MenuV6] puzzle_pieces.bytes unreadable, plain pieces instead: " + ex.Message);
                    }
                }
            }

            return Fallback();
        }

        public static List<PuzzlePiece> Parse(byte[] bytes)
        {
            var list = new List<PuzzlePiece>();
            using var br = new BinaryReader(new MemoryStream(bytes));
            var magic = new string(br.ReadChars(4));
            if (magic != "PZL1") throw new FormatException("not PZL1");
            var n = br.ReadInt32();
            for (var p = 0; p < n; p++)
            {
                var nameLen = br.ReadByte();
                var name = System.Text.Encoding.UTF8.GetString(br.ReadBytes(nameLen));
                var home = V3(br);
                var face = V3(br);
                var vc = br.ReadInt32();
                var pos = new Vector3[vc];
                var nrm = new Vector3[vc];
                var smo = new List<Vector3>(vc);
                for (var i = 0; i < vc; i++) pos[i] = V3(br);
                for (var i = 0; i < vc; i++) nrm[i] = V3(br);
                for (var i = 0; i < vc; i++) smo.Add(V3(br));
                var ic = br.ReadInt32();
                var idx = new int[ic];
                for (var i = 0; i < ic; i++) idx[i] = br.ReadInt32();
                list.Add(Make(name, home, face, pos, nrm, smo, idx));
            }

            return list;
        }

        static Vector3 V3(BinaryReader br) => new(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());

        static PuzzlePiece Make(string name, Vector3 home, Vector3 face, Vector3[] pos, Vector3[] nrm, List<Vector3> smooth, int[] idx)
        {
            var m = new Mesh { name = "Puzzle_" + name, hideFlags = HideFlags.HideAndDontSave };
            if (pos.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = pos;
            m.normals = nrm;
            m.SetUVs(1, smooth);
            m.triangles = idx;
            m.RecalculateBounds();
            var b = m.bounds;
            var ext = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            var far = 0f;
            foreach (var v in pos) far = Mathf.Max(far, v.sqrMagnitude);
            return new PuzzlePiece
            {
                Name = name, Mesh = m, Home = home, Face = face.sqrMagnitude > 1e-6f ? face.normalized : Vector3.back,
                Extent = Mathf.Max(1e-3f, ext), Radius = Mathf.Sqrt(far) / Mathf.Max(1e-3f, ext)
            };
        }

        /// <summary>
        /// The plain puzzle for a clone without the owner's model: an inverted square pyramid (top 1 wide at y +0.29, tip at
        /// y -0.32), each of its four faces cut into four slabs and its top into four quadrants (20 pieces, flat shaded).
        /// Named after the model's pieces so the buttons find the same roles.
        /// </summary>
        public static List<PuzzlePiece> Fallback()
        {
            const float top = 0.289f, tip = -0.316f, h = 0.5f, th = 0.045f;
            var apex = new Vector3(0f, tip, 0f);
            var corners = new[]
            {
                new Vector3(-h, top, -h), new Vector3(h, top, -h), new Vector3(h, top, h), new Vector3(-h, top, h)
            };
            var names = new[]
            {
                "key-front-1", "front-2-1", "front-1-1", "tip-2", "corner-1", "top-ring-1-1", "triangle-3-1",
                "back-1-1", "back-2-1", "back-3-1", "corner-2", "corner-3", "corner-4", "front-3-1", "front-4-1",
                "top-ring-2-1", "top-ring-3-1", "triangle-1-2", "triangle-2-2", "triangle-4-1"
            };
            var tris = new List<(Vector3 a, Vector3 b, Vector3 c)>();
            for (var f = 0; f < 4; f++)
            {
                var a = corners[f];
                var b = corners[(f + 1) % 4];
                var ab = (a + b) * .5f;
                var ap = (a + apex) * .5f;
                var bp = (b + apex) * .5f;
                tris.Add((ap, ab, bp));       // the middle slab (the front face's middle: the eye's place)
                tris.Add((a, ab, ap));
                tris.Add((ab, b, bp));
                tris.Add((ap, bp, apex));
            }

            var c0 = new Vector3(0f, top, 0f);
            for (var q = 0; q < 4; q++)
            {
                var a = corners[q];
                var b = corners[(q + 1) % 4];
                tris.Add((c0, b, a));
            }

            var list = new List<PuzzlePiece>();
            for (var i = 0; i < tris.Count && i < names.Length; i++)
            {
                var (a, b, c) = tris[i];
                var n = Vector3.Cross(b - a, c - a).normalized;
                var cen = (a + b + c) / 3f;
                if (Vector3.Dot(n, cen) < 0f)
                {
                    (b, c) = (c, b);
                    n = -n;
                }

                var inA = a - n * th;
                var inB = b - n * th;
                var inC = c - n * th;
                var home = cen - n * th * .5f;
                var pos = new List<Vector3>();
                var nrm = new List<Vector3>();
                var idx = new List<int>();

                // every face wound to look away from the slab's middle (Unity: Cross(b - a, c - a) is the front side)
                void Face(Vector3 p0, Vector3 p1, Vector3 p2)
                {
                    var fn = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                    if (Vector3.Dot(fn, (p0 + p1 + p2) / 3f - home) < 0f)
                    {
                        (p1, p2) = (p2, p1);
                        fn = -fn;
                    }

                    var k = pos.Count;
                    pos.Add(p0 - home);
                    pos.Add(p1 - home);
                    pos.Add(p2 - home);
                    nrm.Add(fn);
                    nrm.Add(fn);
                    nrm.Add(fn);
                    idx.Add(k);
                    idx.Add(k + 1);
                    idx.Add(k + 2);
                }

                void Side(Vector3 p0, Vector3 p1, Vector3 q1, Vector3 q0)
                {
                    Face(p0, q0, q1);
                    Face(q1, p1, p0);
                }

                Face(a, b, c);
                Face(inA, inB, inC);
                Side(a, b, inB, inA);
                Side(b, c, inC, inB);
                Side(c, a, inA, inC);
                var smooth = new List<Vector3>(nrm.Count);
                foreach (var p in pos) smooth.Add((p + home - new Vector3(0f, -0.02f, 0f)).normalized);
                list.Add(Make(names[i], home, n, pos.ToArray(), nrm.ToArray(), smooth, idx.ToArray()));
            }

            return list;
        }
    }
}
