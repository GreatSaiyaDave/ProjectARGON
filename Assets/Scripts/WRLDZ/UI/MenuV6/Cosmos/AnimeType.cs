using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q4a (owner, 2026-11-01): "The text on the buttons should be larger and more reminiscent of the anime or manga." The
    /// universe menu's button lettering:
    /// <list type="bullet">
    /// <item><b>Display</b> (button words): the heavy italic display face of the Duel Links client, local-only (the gitignored
    /// local art folder, Fonts/: a commercial font never goes into the public repo). A clone without it gets the OFL Barlow
    /// Condensed 700 from MenuV6/Fonts, slanted by <see cref="AnimeSlant"/>.</item>
    /// <item><b>Caption</b> (sub-lines): the OFL Marcellus SC, the nearest open face to the card small caps (Q4a2: the Duel Links
    /// card serif has old-style figures, "1" reads as "ı", and no middle dot, so the sub-lines do not use it).</item>
    /// <item><b>Face</b>: cream to warm gold in two cel bands (DUEL keeps its approved three gold bands), a round ink keyline
    /// (<see cref="InkKeyline"/>, eight directions) and a hard drop.</item>
    /// </list>
    /// Sizes are stage px (the stage is 1920×1080 or 1080×2340, fitted uniformly).
    /// </summary>
    public static class AnimeType
    {
        public const string DisplayLocal = MenuV6Art.LocalRoot + "Fonts/DFG-SouGei-Italic-W7";
        public const string DisplayFallback = "BarlowCondensed-700";
        public const string CaptionFallback = "MarcellusSC-400";

        /// <summary>Piece titles / sub-lines / DUEL, landscape and portrait (stage px).</summary>
        public const int TitleLand = 42, TitlePort = 54, SubLand = 22, SubPort = 30, DuelLand = 88, DuelPort = 116;
        /// <summary>The center door when it reads WORLD MAP: still the hero, small enough to stay on the piece.</summary>
        public const int MapLand = 52, MapPort = 64;

        /// <summary>The ink keyline (stage px) of a title, of DUEL, of a sub-line.</summary>
        public const float KeyTitle = 2.6f, KeyDuel = 3f, KeySub = 1.6f;

        public static readonly Color Ink = new(0.075f, 0.035f, 0.012f, 1f);
        public static readonly Color Cream = new(1f, 0.973f, 0.906f, 1f);    // #FFF8E7
        public static readonly Color WarmGold = new(1f, 0.851f, 0.471f, 1f); // #FFD978
        public static readonly Color SubCream = new(1f, 0.957f, 0.86f, 1f);

        /// <summary>The display face; <paramref name="local"/> = it is the local-only one (no slant needed).</summary>
        public static Font Display(out bool local)
        {
            var f = MenuV6Art.LocalAsset<Font>(DisplayLocal);
            local = f != null;
            return f != null ? f : MenuV6Art.Font(DisplayFallback);
        }

        public static Font Caption(out bool local)
        {
            local = false;
            return MenuV6Art.Font(CaptionFallback);
        }

        /// <summary>Q4a2: the slates' buttons (WORLD MAP, QUIT) in the lettering, each fitted to its own column (the display
        /// face is wider than the slot the Stone's type was laid out for: WORLD MAP ran past the slate and, in portrait, off the
        /// screen).</summary>
        public static class Slate
        {
            public const int MapLand = 25, MapPort = 28, QuitLand = 28, QuitPort = 32;

            internal static void Buttons(StageParts parts, bool port)
            {
                if (parts == null) return;
                if (parts.MapBack != null && parts.MapBack.Title != null)
                {
                    var t = parts.MapBack.Title;
                    Title(t, port ? MapPort : MapLand, KeySub + .4f, tracking: 2f);
                    TextFx.FitWidth(t, t.rectTransform.rect.width + (port ? 16f : 24f), 18);
                }

                if (parts.Quit != null && parts.Quit.Title != null)
                {
                    var t = parts.Quit.Title;
                    Title(t, port ? QuitPort : QuitLand, KeySub + .4f, tracking: 2f,
                        bands: new List<(Color, float, float)>
                            { (new Color(1f, .87f, .80f, 1f), 0f, .52f), (new Color(.906f, .604f, .49f, 1f), .52f, 1f) });
                    TextFx.FitWidth(t, t.rectTransform.rect.width + 24f, 18);
                }
            }
        }

        /// <summary>A button word: the display face at <paramref name="size"/>, cream-to-gold bands (or the given bands),
        /// the ink keyline and a hard drop. The Text's earlier shadows and outlines are replaced.</summary>
        public static void Title(Text t, int size, float key, IList<(Color c, float from, float to)> bands = null,
            float tracking = 1.5f, bool keepBands = false, Color? keyline = null, bool upper = true, bool noBands = false)
        {
            if (t == null) return;
            var font = Display(out var local);
            if (font == null) return;
            TextFx.StripLegacyEffects(t);
            foreach (var e in t.GetComponents<BaseMeshEffect>())
                if (e is AnimeSlant || e is InkKeyline)
                    Object.DestroyImmediate(e);
            t.font = font;
            t.fontStyle = FontStyle.Normal;
            t.fontSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;   // a button word never wraps
            if (upper) t.text = (t.text ?? "").ToUpperInvariant();
            var ls = t.GetComponent<LetterSpacingEffect>();
            if (ls != null) ls.Spacing = tracking;
            // mesh effects run in component order: colour, slant, keyline, then the drop copies all of it
            var band = t.GetComponent<BandFaceEffect>();
            var had = band != null;
            if (noBands)
            {
                // a flat face in the Text's own colour (callers that show state by colour)
                if (band != null) Object.DestroyImmediate(band);
                t.color = Cream;
            }
            else
            {
                if (band == null) band = t.gameObject.AddComponent<BandFaceEffect>();
                if (!(keepBands && had))   // DUEL keeps the approved gold bands it already wears
                    band.SetBands(bands ?? new List<(Color, float, float)> { (Cream, 0f, .52f), (WarmGold, .52f, 1f) });
                t.color = Color.white;
            }
            if (!local) t.gameObject.AddComponent<AnimeSlant>().Shear = .2f;
            t.gameObject.AddComponent<InkKeyline>().Set(keyline ?? Ink, key);
            var drop = t.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, .85f);
            drop.effectDistance = new Vector2(key * .6f, -key * 1.3f);
            drop.useGraphicAlpha = true;
        }

        /// <summary>A sub-line: the caption face at <paramref name="size"/>, cream, a thin ink keyline.</summary>
        public static void Sub(Text t, int size)
        {
            if (t == null) return;
            var font = Caption(out _);
            if (font == null) return;
            TextFx.StripLegacyEffects(t);
            foreach (var e in t.GetComponents<BaseMeshEffect>())
                if (e is InkKeyline)
                    Object.DestroyImmediate(e);
            t.font = font;
            t.fontStyle = FontStyle.Normal;
            t.fontSize = size;
            var ls = t.GetComponent<LetterSpacingEffect>();
            if (ls != null) ls.Spacing = .6f;
            t.color = SubCream;
            t.gameObject.AddComponent<InkKeyline>().Set(Ink, KeySub);
        }
    }

    /// <summary>A round ink keyline under a Text's glyphs: eight offset copies in <see cref="Color"/>, drawn first.</summary>
    public sealed class InkKeyline : BaseMeshEffect
    {
        [SerializeField] Color _color = Color.black;
        [SerializeField] float _px = 2f;
        static readonly List<UIVertex> In = new();
        static readonly List<UIVertex> Out = new();

        static readonly Vector2[] Dirs =
        {
            new(1f, 0f), new(.7071f, .7071f), new(0f, 1f), new(-.7071f, .7071f),
            new(-1f, 0f), new(-.7071f, -.7071f), new(0f, -1f), new(.7071f, -.7071f)
        };

        public void Set(Color c, float px)
        {
            _color = c;
            _px = px;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || _px <= 0f) return;
            In.Clear();
            Out.Clear();
            vh.GetUIVertexStream(In);
            if (In.Count == 0) return;
            foreach (var d in Dirs)
                for (var i = 0; i < In.Count; i++)
                {
                    var v = In[i];
                    v.position += (Vector3)(d * _px);
                    var a = v.color.a / 255f * _color.a;
                    v.color = new Color(_color.r, _color.g, _color.b, a);
                    Out.Add(v);
                }

            Out.AddRange(In);
            vh.Clear();
            vh.AddUIVertexTriangleStream(Out);
        }
    }

    /// <summary>A forward slant (x += y × <see cref="Shear"/> about the line's middle) for a face that has no italic.</summary>
    public sealed class AnimeSlant : BaseMeshEffect
    {
        public float Shear = .2f;
        static readonly List<UIVertex> Buf = new();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || Mathf.Abs(Shear) < 1e-4f) return;
            Buf.Clear();
            vh.GetUIVertexStream(Buf);
            if (Buf.Count == 0) return;
            var mid = graphic.rectTransform.rect.center.y;
            for (var i = 0; i < Buf.Count; i++)
            {
                var v = Buf[i];
                v.position.x += (v.position.y - mid) * Shear;
                Buf[i] = v;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(Buf);
        }
    }
}
