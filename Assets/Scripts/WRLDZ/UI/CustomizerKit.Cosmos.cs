using System;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.UI.MenuV6;

namespace WRLDZ.UI
{
    /// <summary>
    /// Q9m (owner 2026-11-12: "The character customization menus needs an upgrade and polish as well."): the customizer's
    /// widgets in the universe look the other menus wear since Q9a: CosmosPlate glass and gold plates, the anime display face
    /// for words on buttons / tabs / rows, the caption face for small type, figures for one-line numbers, state shown by a
    /// lit plate instead of gold washes (they read as grey films in Linear colour space). <see cref="Cosmos"/> is set once
    /// per build by AvatarCustomizerUI (the universe is up and its sky could be built); every factory in CustomizerKit.cs
    /// branches here first, so the stone sanctuary path below each branch is unchanged.
    /// Sizes are stage px (the sheets' CzStageFit already scales the stage): the K-scaled CosmosPaint helpers are only used
    /// for their plates, with the chamfer set back in stage px.
    /// </summary>
    public static partial class CzKit
    {
        /// <summary>Q9m: the customizer is in the universe look (set per build; never mixed within one).</summary>
        public static bool Cosmos;

        /// <summary>Q9m: the plan is the portrait one (type sizes).</summary>
        public static bool CosmosPort;

        /// <summary>Q9m: a scroll list's content sits this far in from each side under the universe (a lit edge, a ring, the
        /// hover never meets the mask); callers lay their flow out 2 x this narrower.</summary>
        public static float ScrollPad => Cosmos ? 8f : 0f;

        /// <summary>Small one-line captions that only describe (the stone kit's muted grey) read as a quiet cream on glass.</summary>
        static readonly Color QuietCream = new(.80f, .76f, .69f, 1f);

        /// <summary>The stone palette's roles in the universe palette.</summary>
        static Color MapColor(Color c)
        {
            if (Same(c, GoldHi) || Same(c, Gold)) return AnimeType.WarmGold;
            if (Same(c, Label)) return CosmosLetters.CapGold;
            if (Same(c, Text)) return AnimeType.SubCream;
            if (Same(c, Muted)) return QuietCream;
            if (Same(c, Rubric)) return CosmosPaint.Carnelian;
            return c;
        }

        /// <summary>Cairo, the stone kit's body face: the universe's faces never use it (its caption face is Marcellus SC and its
        /// display face falls back to Barlow Condensed, so only Cairo tells a word an editor set back by hand).</summary>
        static bool StoneFont(Font f) => f != null && f.name.StartsWith("Cairo", StringComparison.Ordinal);

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) < .01f && Mathf.Abs(a.g - b.g) < .01f && Mathf.Abs(a.b - b.b) < .01f;

        /// <summary>Q9m: a Text the stone kit just made, lettered for the universe: the stone display face (Marcellus SC) on
        /// one line becomes the anime display face (gold bands for a gold word, else flat cream) fitted to its box; everything
        /// else (Barlow caps, Cairo body, wrapped copy) becomes the caption face, caps keeping their tracking, one-line values
        /// drawing their figures in the display face (1 and 0 no longer read I and O).</summary>
        static void CosmosLetter(Text t, Font font, int size, Color c, float track, bool wrap)
        {
            if (t == null) return;
            var alpha = c.a;
            if (font == Display && !wrap)
            {
                var bands = Same(c, GoldHi);
                AnimeType.Title(t, size, size > 34 ? AnimeType.KeyTitle : 2f, tracking: Mathf.Clamp(track * .5f, .4f, 3f), upper: false,
                    noBands: !bands);
                var m = bands ? Color.white : (Same(c, Color.white) ? AnimeType.Cream : MapColor(c));
                t.color = new Color(m.r, m.g, m.b, alpha);
                t.resizeTextForBestFit = false;
                KeepSpacing(t);
                AnimeFit.Attach(t, size, Mathf.Max(10, Mathf.RoundToInt(size * .6f)));
                return;
            }

            var caps = font == Caps;
            var oneLine = !wrap;
            var dot = (t.text ?? "").IndexOf('·') >= 0;
            // a word lettered as a title before (a button label an editor set back to its body face) loses the title's slant
            // and bands: the caption face draws upright and flat
            foreach (var e in t.GetComponents<BaseMeshEffect>())
                if (e is AnimeSlant || e is BandFaceEffect)
                    UnityEngine.Object.DestroyImmediate(e);
            AnimeType.Sub(t, size, figures: oneLine && !caps && !dot);
            if (caps && t.TryGetComponent(out LetterSpacingEffect ls)) ls.Spacing = Mathf.Max(.6f, track);
            if (oneLine && (caps || dot)) FigureFace(t);
            if (t.TryGetComponent(out InkKeyline key))
                key.Set(AnimeType.Ink, Mathf.Max(.8f, AnimeType.KeySub * Mathf.Min(1f, size / 18f)));
            var mc = caps && Same(c, Muted) ? CosmosLetters.CapGold : wrap && Same(c, Muted) ? AnimeType.SubCream : MapColor(c);
            t.color = new Color(mc.r, mc.g, mc.b, alpha);
            t.resizeTextForBestFit = false;
        }

        static readonly char[] Digits = "0123456789".ToCharArray();

        /// <summary>A caption-face line of caps or with a middle dot: the caption face (Marcellus SC) draws 1 and 0 as I and O,
        /// and the display face has no middle dot, so a line holding a digit takes Barlow Condensed (real figures and the dot,
        /// the face the stone kit gave these lines); without a digit it stays in the caption face. Call again when the words
        /// change.</summary>
        internal static void FigureFace(Text t)
        {
            if (t == null) return;
            if ((t.text ?? "").IndexOfAny(Digits) >= 0) t.font = Caps;
            else
            {
                var f = AnimeType.Caption(out _);
                if (f != null) t.font = f;
            }
        }

        /// <summary>Remember a word's letter spacing before its first fit (see <see cref="CzFitBase"/>).</summary>
        internal static void KeepSpacing(Text t)
        {
            if (t == null || !t.TryGetComponent(out LetterSpacingEffect ls)) return;
            if (!t.TryGetComponent(out CzFitBase b)) b = t.gameObject.AddComponent<CzFitBase>();
            b.Spacing = ls.Spacing;
        }

        /// <summary>Fit a word again after its text changed: from its lettered size and spacing, not from the last fit's.</summary>
        internal static void Refit(Text t)
        {
            if (t == null || !t.TryGetComponent(out AnimeFit f)) return;
            if (t.TryGetComponent(out CzFitBase b) && t.TryGetComponent(out LetterSpacingEffect ls)) ls.Spacing = b.Spacing;
            AnimeFit.Attach(t, f.BaseSize, f.MinSize);
        }

        /// <summary>Q9m: a glass (or gold) plate under <paramref name="host"/>, its chamfer in stage px (CosmosPaint.Cell scales
        /// by the canvas, and the customizer's stage is already scaled).</summary>
        internal static CosmosPlate CosmosCell(Component host, bool lit, float chamfer, CosmosPlate.Style look = CosmosPlate.Style.Glass)
        {
            var p = CosmosPaint.Cell(host, lit, chamfer, look);
            if (p != null)
            {
                p.Chamfer = chamfer;
                p.SetVerticesDirty();
            }

            return p;
        }

        static Image CosmosSlate(Transform parent, string name, Color tint, bool raycast)
        {
            var im = Img(parent, name, UiFoundation.WhiteSprite(), new Color(0f, 0f, 0f, 0f), raycast);
            GlassUnder(im, 22f, tint.a >= .95f);
            return im;
        }

        /// <summary>A glass slate plate as the first child of <paramref name="host"/> (its own Image goes clear and stays the
        /// hit area); <paramref name="opaque"/> = a modal panel (no stars through it).</summary>
        internal static CosmosPlate GlassUnder(Image host, float chamfer, bool opaque)
        {
            if (host == null) return null;
            var old = host.transform.Find("CosmosSlate");
            CosmosPlate p;
            if (old != null && old.TryGetComponent(out p)) { }
            else
            {
                var go = new GameObject("CosmosSlate", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
                go.transform.SetParent(host.transform, false);
                go.transform.SetAsFirstSibling();
                Fill((RectTransform)go.transform);
                p = go.GetComponent<CosmosPlate>();
                p.raycastTarget = false;
            }

            p.Look = CosmosPlate.Style.Glass;
            p.Chamfer = chamfer;
            p.RimPx = 2.2f;
            p.color = new Color(1f, 1f, 1f, opaque ? 1f / CosmosPaint.GlassFill.a : 1f);
            p.SetVerticesDirty();
            host.color = new Color(0f, 0f, 0f, 0f);
            host.sprite = UiFoundation.WhiteSprite();
            host.type = Image.Type.Simple;
            return p;
        }

        /// <summary>Q9m: GoldFrame keeps its contract (an Image named "GoldFrame" over the parent; CzHover may hold it as its
        /// glow) but draws nothing: a frame on a button lights the button's plate (the chosen card / row / slot), a frame on
        /// a plain panel turns the panel into a glass slate; a hidden hover frame (alpha 0) is only the placeholder.</summary>
        static Image CosmosFrame(Transform parent, float outset, float alpha)
        {
            var im = Img(parent, "GoldFrame", UiFoundation.WhiteSprite(), new Color(1f, 1f, 1f, 0f));
            Fill(im.rectTransform, -outset);
            im.enabled = false;
            if (alpha <= .01f || parent == null) return im;
            if (parent.TryGetComponent(out Selectable sel)) CosmosCell(sel, true, 10f);
            else if (parent.TryGetComponent(out Image panel) && panel.transform.Find("CosmosSlate") == null)
                GlassUnder(panel, 22f, panel.color.a >= .95f);
            return im;
        }

        static Image CosmosRule(Transform parent, float x, float y, float w, float alpha)
        {
            var r = CosmosPaint.Rim;
            var im = Img(parent, "Rule", UiFoundation.WhiteSprite(), new Color(r.r, r.g, r.b, .7f * alpha));
            Place(im, x, y + 1.5f, w, 2f);
            return im;
        }

        /// <summary>The button words' arrows the display face does not draw ("‹  BACK" reads BACK, as the cosmos footers do).</summary>
        static string Bare(string s) => (s ?? "").Replace("‹", "").Replace("›", "").Replace("«", "").Replace("»", "").Trim();

        static Button CosmosBtn(Transform parent, string name, float x, float y, float w, float h, string label, Kind kind, Action click, int size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var bg = go.GetComponent<Image>();
            Place(bg, x, y, w, h);
            bg.sprite = UiFoundation.WhiteSprite();
            bg.color = new Color(1f, 1f, 1f, 0f);
            bg.raycastTarget = true;
            var b = go.GetComponent<Button>();
            b.targetGraphic = bg;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => click?.Invoke());
            var look = kind == Kind.Gold ? CosmosPlate.Style.Gold : kind == Kind.Danger ? CosmosPlate.Style.Danger : CosmosPlate.Style.Glass;
            var plate = CosmosPlate.Under(b, look, 14f);
            plate.RimOnly = kind == Kind.Ghost;
            var hover = go.AddComponent<CosmosPlateHover>();
            hover.Plate = plate;
            hover.Rest(false);
            var px = Mathf.Min(Mathf.Max(size, CosmosPaint.CapsuleSize(CosmosPort)), Mathf.RoundToInt(h * .5f));
            var t = TxtStone(go.transform, "Label", Bare(label), Display, px, Color.white, TextAnchor.MiddleCenter);
            Fill(t.rectTransform, 14f);
            if (kind == Kind.Gold)
                AnimeType.Title(t, px, 1.4f, CosmosPaint.InkBands, tracking: 1.2f, keyline: AnimeType.Cream, upper: false);
            else if (kind == Kind.Danger)
                AnimeType.Title(t, px, 2f, CosmosPaint.CarnelianBands, tracking: 1.2f, upper: false);
            else
            {
                AnimeType.Title(t, px, 2f, tracking: 1.2f, upper: false, noBands: true);
                t.color = AnimeType.Cream;
            }

            t.resizeTextForBestFit = false;
            if (!string.IsNullOrEmpty(t.text)) AnimeFit.Attach(t, px, Mathf.Max(12, Mathf.RoundToInt(px * .6f)));
            var hv = go.AddComponent<CzHover>();   // scale only under the universe (the plate shows the light)
            hv.HoverScale = 1.02f;
            return b;
        }

        static Button CosmosRound(Transform parent, string name, float cx, float cy, float d, string glyph, Action click)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var bg = go.GetComponent<Image>();
            Place(bg, cx - d * .5f, cy - d * .5f, d, d);
            var gf = CosmosPaint.GlassFill;
            bg.sprite = Circle();
            bg.color = new Color(gf.r, gf.g, gf.b, 1f);
            bg.raycastTarget = true;
            var ring = Img(go.transform, "Ring", Ring(), CosmosPaint.Rim);
            Fill(ring.rectTransform, -1f);
            var t = TxtStone(go.transform, "Glyph", glyph, Display, Mathf.RoundToInt(d * .5f), Color.white, TextAnchor.MiddleCenter);
            Fill(t.rectTransform);
            AnimeType.Sub(t, Mathf.RoundToInt(d * .5f));   // the caption face draws ‹ › (the display face does not)
            t.color = AnimeType.WarmGold;
            var b = go.GetComponent<Button>();
            b.targetGraphic = ring;
            b.transition = Selectable.Transition.ColorTint;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.1f, 1.05f, 1f);
            cb.pressedColor = new Color(.85f, .75f, .55f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = .08f;
            b.colors = cb;
            b.onClick.AddListener(() => click?.Invoke());
            var hv = go.AddComponent<CzHover>();
            hv.HoverScale = 1.08f;
            return b;
        }

        static Button CosmosChip(Transform parent, float x, float y, float h, string label, bool selected, Action click, int size, out float width)
        {
            var go = new GameObject("Chip_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var bg = go.GetComponent<Image>();
            bg.sprite = UiFoundation.WhiteSprite();
            bg.color = new Color(1f, 1f, 1f, 0f);
            bg.raycastTarget = true;
            var px = Mathf.Min(Mathf.Max(size, CosmosPort ? 30 : 21), Mathf.RoundToInt(h * .56f));
            var t = TxtStone(go.transform, "Label", Bare(label).ToUpperInvariant(), Display, px, Color.white, TextAnchor.MiddleCenter);
            if (selected) AnimeType.Title(t, px, 1.4f, CosmosPaint.InkBands, tracking: 1f, keyline: AnimeType.Cream, upper: false);
            else
            {
                AnimeType.Title(t, px, 2f, tracking: 1f, upper: false, noBands: true);
                t.color = AnimeType.Cream;
            }

            t.resizeTextForBestFit = false;
            width = Mathf.Ceil(t.preferredWidth + px * .25f * Bare(label).Length * .1f + 2f * 14f + 6f);   // measured in its own face
            Place(bg, x, y, width, h);
            Fill(t.rectTransform, 8f);
            var b = go.GetComponent<Button>();
            b.targetGraphic = bg;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => click?.Invoke());
            CosmosCell(b, false, Mathf.Min(10f, h * .25f), selected ? CosmosPlate.Style.Gold : CosmosPlate.Style.Glass);
            var hv = go.AddComponent<CzHover>();
            hv.HoverScale = 1f;
            hv.PressScale = .97f;
            return b;
        }

        /// <summary>Q9m: re-dress a chip as chosen / not chosen (the view chips flip in place).</summary>
        public static void ChipOn(Button b, bool on)
        {
            if (b == null) return;
            var p = b.transform.Find("Plate");
            if (p != null && p.TryGetComponent(out CosmosPlate plate))
            {
                plate.Look = on ? CosmosPlate.Style.Gold : CosmosPlate.Style.Glass;
                plate.SetVerticesDirty();
            }

            var lab = b.transform.Find("Label");
            if (lab == null || !lab.TryGetComponent(out Text t)) return;
            var px = t.fontSize;
            if (on) AnimeType.Title(t, px, 1.4f, CosmosPaint.InkBands, tracking: 1f, keyline: AnimeType.Cream, upper: false);
            else
            {
                AnimeType.Title(t, px, 2f, tracking: 1f, upper: false, noBands: true);
                t.color = AnimeType.Cream;
            }
        }

        static Button CosmosCard(Transform parent, string name, float x, float y, float w, float h, Sprite pic, string label,
            bool selected, Action click, Color? picTint, string tag, int labelSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var bg = go.GetComponent<Image>();
            Place(bg, x, y, w, h);
            bg.sprite = UiFoundation.WhiteSprite();
            bg.color = new Color(1f, 1f, 1f, 0f);
            bg.raycastTarget = true;
            var b = go.GetComponent<Button>();
            b.targetGraphic = bg;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => click?.Invoke());
            CosmosCell(b, selected, 10f);
            var px = Mathf.Max(labelSize, CosmosPort ? 22 : 16);
            var pad = Mathf.Round(w * .05f);
            var wellH = h - pad - Mathf.Round(px * 2.6f);
            var lo = CosmosPaint.GlassFillLow;
            var well = Img(go.transform, "Well", UiFoundation.WhiteSprite(), new Color(lo.r, lo.g, lo.b, 1f));
            Place(well, pad, pad, w - pad * 2f, wellH);
            var below = new Rect(pad * .5f, pad + wellH, w - pad, h - pad - wellH);
            Text lab;
            if (pic == null)
            {
                // no picture: a name plate (Accessories) until something is drawn into the well (the face features)
                well.enabled = false;
                lab = TxtStone(go.transform, "Name", label, Body(), px + 2, Color.white, TextAnchor.MiddleCenter, true);
                Place(lab, pad, pad, w - pad * 2f, h - pad * 2f);
                var watch = well.gameObject.AddComponent<CzCardWell>();
                watch.Label = lab;
                watch.Below = below;
                watch.Px = px;
            }
            else
            {
                var p = Img(well.transform, "Picture", pic, picTint ?? Color.white);
                p.preserveAspect = true;
                Fill(p.rectTransform, 2f);
                lab = TxtStone(go.transform, "Name", label, Body(), px, Color.white, TextAnchor.MiddleCenter, true);
                Place(lab, below.x, below.y, below.width, below.height);
            }

            AnimeType.Sub(lab, px);
            lab.horizontalOverflow = HorizontalWrapMode.Wrap;
            lab.color = selected ? AnimeType.WarmGold : AnimeType.SubCream;
            lab.resizeTextForBestFit = false;
            FitCardName(lab, pic == null ? px + 2 : px);
            if (!string.IsNullOrEmpty(tag))
            {
                var ts = Mathf.RoundToInt(px * .78f);
                var pill = Img(go.transform, "TagPill", UiFoundation.WhiteSprite(), new Color(0f, 0f, 0f, 0f));
                var tg = TxtStone(pill.transform, "Tag", tag.ToUpperInvariant(), Caps, ts, Color.white, TextAnchor.MiddleCenter, false, 1.5f);
                AnimeType.Sub(tg, ts);
                FigureFace(tg);
                if (tg.TryGetComponent(out LetterSpacingEffect ls)) ls.Spacing = 1.5f;
                tg.color = CosmosLetters.CapGold;
                var tw = Mathf.Min(w - pad * 2f, tg.preferredWidth + 1.5f * tag.Length + ts * 1.2f);
                Place(pill, pad + 3f, pad + 3f, tw, ts * 1.55f);
                Fill(tg.rectTransform);
                CosmosCell(pill, false, 4f);
            }

            var hv = go.AddComponent<CzHover>();
            hv.HoverScale = 1f;
            hv.PressScale = .97f;
            return b;
        }

        /// <summary>A card's name: at most its box's lines, shrunk from <paramref name="px"/> until the words fit.</summary>
        internal static void FitCardName(Text lab, int px)
        {
            if (lab == null) return;
            lab.verticalOverflow = VerticalWrapMode.Overflow;
            var box = lab.rectTransform.rect;
            for (var s = px; s > 10 && box.height > 1f; s--)
            {
                lab.fontSize = s;
                if (lab.preferredHeight <= box.height + 1f) break;
            }

            lab.verticalOverflow = VerticalWrapMode.Truncate;
        }

        static void CosmosSwatchDress(Button b, bool selected)
        {
            if (b == null) return;
            var chosen = b.transform.Find("Chosen");
            if (chosen != null && chosen.TryGetComponent(out Image r)) r.color = CosmosPaint.RimLit;
            var mark = b.transform.Find("Mark");
            if (mark != null && mark.TryGetComponent(out Text m))
            {
                AnimeType.Sub(m, m.fontSize);
                m.color = AnimeType.SubCream;
            }
        }

        static void CosmosSliderDress(Slider s, Text val, int size)
        {
            if (s == null) return;
            if (val != null)
            {
                var dot = (val.text ?? "").IndexOf('·') >= 0;   // "5 ft 7 · 170 cm": the display face has no dot
                AnimeType.Sub(val, size, figures: !dot);
                if (dot) val.font = Caps;
                val.color = AnimeType.WarmGold;
            }

            var track = s.transform.Find("Track")?.GetComponent<Image>();
            var fill = s.fillRect != null ? s.fillRect.GetComponent<Image>() : null;
            if (track != null) CosmosCell(track, false, 4f);
            if (fill != null)
            {
                var fp = CosmosCell(fill, false, 4f, CosmosPlate.Style.Gold);
                if (fp != null) fp.RimPx = 1.4f;
            }

            if (s.handleRect != null && s.handleRect.TryGetComponent(out Image handle))
            {
                handle.sprite = UiFoundation.WhiteSprite();
                handle.color = new Color(1f, 1f, 1f, 0f);
                if (handle.TryGetComponent(out Outline o)) o.enabled = false;
                var hg = new GameObject("Gem", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
                hg.transform.SetParent(handle.transform, false);
                Fill((RectTransform)hg.transform);
                var gp = hg.GetComponent<CosmosPlate>();
                gp.Look = CosmosPlate.Style.Gold;
                gp.Chamfer = 1000f;   // an octagon
                gp.RimPx = 1.6f;
                gp.raycastTarget = false;
            }
        }

        /// <summary>Q9m: what a hand-built part of an editor (rows, slots, palette names the other files draw themselves) still
        /// wears from the stone kit, re-dressed for the universe: a stone-plated button gets a glass cell (lit when it carries
        /// a GoldFrame: the chosen one), the white / gold washes that marked state go, a Text the kit never lettered (its font
        /// set back by hand) is lettered, the flat preview placeholder turns to low glass. Runs after every rebuild.</summary>
        public static void Sweep(Transform root)
        {
            if (!Cosmos || root == null) return;
            var plate = Plate;
            var red = RedPlate;
            foreach (var btn in root.GetComponentsInChildren<Button>(true))
            {
                if (btn == null || !btn.TryGetComponent(out Image face)) continue;
                if (face.sprite == null || (face.sprite != plate && face.sprite != red)) continue;
                if (btn.transform.Find("Plate") != null) continue;
                var chosen = btn.transform.Find("GoldFrame") != null;
                CosmosCell(btn, chosen, 10f, face.sprite == red ? CosmosPlate.Style.Danger : CosmosPlate.Style.Glass);
                face.sprite = UiFoundation.WhiteSprite();
                face.type = Image.Type.Simple;
                face.color = new Color(1f, 1f, 1f, 0f);
            }

            foreach (var im in root.GetComponentsInChildren<Image>(true))
            {
                if (im == null) continue;
                if ((im.name == "Chosen" || im.name == "Wash") && im.sprite != Ring() && im.color.a < .2f) im.enabled = false;
                else if (im.name == "FlatPreview")
                {
                    if (im.sprite == UiFoundation.WhiteSprite())
                    {
                        var lo = CosmosPaint.GlassFillLow;
                        im.color = new Color(lo.r, lo.g, lo.b, 1f);
                    }
                }
                else if (im.sprite != null && (im.sprite == plate || im.sprite == Frame) && im.GetComponent<Button>() == null)
                {
                    // a stone slate or frame drawn by hand: a frame goes, a slate turns to glass
                    if (im.sprite == Frame) im.enabled = false;
                    else GlassUnder(im, 14f, false);
                }
            }

            foreach (var t in root.GetComponentsInChildren<Text>(true))
            {
                if (t == null) continue;
                if (t.GetComponent<InkKeyline>() != null && !StoneFont(t.font)) continue;
                var wrap = t.horizontalOverflow == HorizontalWrapMode.Wrap;
                var font = t.font == Display ? Display : t.font == Caps ? Caps : Body();
                CosmosLetter(t, font, t.fontSize, t.color, t.TryGetComponent(out LetterSpacingEffect ls) ? ls.Spacing : 0f, wrap);
            }
        }
    }

    /// <summary>Q9m: a picture-less card's well (<see cref="CzKit.Card"/> with no sprite): while it is empty the card is a name
    /// plate; once a picture is drawn into it (the face features, drawn live by the face shader) it shows and the name moves
    /// under it.</summary>
    public sealed class CzCardWell : MonoBehaviour
    {
        internal Text Label;
        internal Rect Below;
        internal int Px;

        void OnTransformChildrenChanged()
        {
            if (transform.childCount == 0 || Label == null) return;
            if (TryGetComponent(out Image im)) im.enabled = true;
            CzKit.Place(Label, Below.x, Below.y, Below.width, Below.height);
            CzKit.FitCardName(Label, Px);
        }
    }

    /// <summary>Q9m: a fitted word's letter spacing as it was lettered (TextFx.FitWidth shrinks the spacing with the size, so
    /// each re-fit would start tighter than the last).</summary>
    public sealed class CzFitBase : MonoBehaviour
    {
        public float Spacing;
    }
}
