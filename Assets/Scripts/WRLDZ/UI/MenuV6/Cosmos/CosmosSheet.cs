using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WRLDZ.UI.Eldritch;
using WRLDZ.UI.Shell;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q4b (owner, 2026-11-01: "add consistent looking menus to the missing areas"): every screen the universe menu opens wears
    /// ONE look, the universe's own: a light dim (the stars and pieces stay visible), a chamfered Solid Vision glass slate with
    /// a gold filament rim, the header in the anime display lettering (<see cref="AnimeType"/>), glass capsules and rows with
    /// the same lettering, larger than the stone sheets' type, and a gold CTA plate with ink lettering. The shared HubChrome
    /// painters route here through <see cref="SanctuaryPaint"/> when their marker's host is <see cref="SanctuaryHost.Cosmos"/>
    /// (DuelDiskMenuUI marks its hub shell so while the universe is up); the frame is
    /// <c>DualMenuPresenter.BuildCosmosFrame</c>. Sizes are stage px, scaled by the canvas's stage scale.
    /// </summary>
    public static class CosmosPaint
    {
        public static readonly Color GlassFill = new(.024f, .032f, .078f, .86f);
        public static readonly Color GlassFillLow = new(.012f, .016f, .045f, .9f);
        public static readonly Color Rim = new(.86f, .68f, .33f, .92f);
        public static readonly Color RimLit = new(1f, .86f, .5f, 1f);
        public static readonly Color Inner = new(.55f, .65f, .95f, .18f);
        public static readonly Color GoldTop = new(1f, .914f, .627f, 1f);
        public static readonly Color GoldLow = new(.851f, .635f, .227f, 1f);
        public static readonly Color Carnelian = new(.906f, .604f, .49f, 1f);
        public static readonly Color DimInk = new(.012f, .008f, .024f, 1f);
        public const float DimAlpha = .58f;

        /// <summary>Header title / sub, capsule and CTA words, list rows, captions, section caps (stage px, land / port).</summary>
        public static int HeadSize(bool port) => port ? 74 : 58;

        public static int HeadSub(bool port) => port ? 30 : 22;
        public static int CapsuleSize(bool port) => port ? 40 : 30;
        public static int RowSize(bool port) => port ? 34 : 26;
        public static int CaptionSize(bool port) => port ? 24 : 18;
        public static int CapSize(bool port) => port ? 28 : 22;
        public static float RowMin(bool port) => port ? 84f : 64f;
        public static float CapsuleMin(bool port) => port ? 96f : 72f;

        /// <summary>True when <paramref name="t"/> sits under a marker whose host is the universe and the universe is up.</summary>
        public static bool On(Transform t) => SanctuaryChrome.OverCosmos(t);

        static bool Port(Transform t) => SanctuaryPaint.Lay(t) == MenuLayoutKind.Portrait;

        static float K(Transform t) => SheetDraw.CanvasK(t);

        /// <summary>Q5: the universe main menu is the one the game shows (neither the v6 nor the cosmos kill switch is set):
        /// the map's sheets and prompts then wear its cosmos slate.</summary>
        public static bool UniverseOn => !MenuV6Stage.KillSwitchOn && !MenuV6Stage.ForceLegacy && PuzzleMenu.Enabled;

        /// <summary>
        /// Q5 (owner 2026-11-02: "change any remnants of the old menus to match the new style. Millennium items, stars,
        /// constellations, cracked portals"; "integrated into the overworld menus"): a map slate's own window of the universe,
        /// inside its rim — the near-black ground, the nebula, the stars and the two constellation lanes (CosmosSky), two small
        /// Tesla cracks from opposite corners, and the Millennium Eye crest on the top rim (the map's own Eye button art).
        /// Built right above the slate plate, under the header and the body. Returns the window (null when it could not build:
        /// the plain glass slate stays).
        /// </summary>
        public static RectTransform SlateSky(RectTransform root, Transform plate, float k, bool port, float inset, bool crest = true)
        {
            if (root == null) return null;
            var go = new GameObject("SlateSky", typeof(RectTransform), typeof(RectMask2D));
            var clip = (RectTransform)go.transform;
            clip.SetParent(root, false);
            UiTheme.Stretch(clip);
            clip.offsetMin = new Vector2(inset, inset);
            clip.offsetMax = new Vector2(-inset, -inset);
            clip.SetSiblingIndex(plate != null ? plate.GetSiblingIndex() + 1 : 0);
            try
            {
                var size = clip.rect.size;
                if (size.x < 32f || size.y < 32f) size = new Vector2(port ? 1000f : 900f, port ? 1700f : 860f);
                var stage = new Rect(0f, 0f, size.x, size.y);
                var lay = port ? MenuLayoutKind.Portrait : MenuLayoutKind.Landscape;
                CosmosSky.Build(clip, stage, lay);
                var sh = CosmosShaders.Get(TeslaCracks.ShaderName);
                if (sh != null)
                {
                    float w = size.x, h = size.y;
                    var terms = new[]
                    {
                        new TeslaCracks.Terminal(0f, h * .16f, 14f, w * .26f, 13f, 2, 0f),
                        new TeslaCracks.Terminal(w, h * .84f, 194f, w * .24f, 12f, 2, .12f),
                    };
                    TeslaCracks.CreateWith(clip, sh, stage, terms, TeslaCracks.Seed + 17, !WrldzTheme.BatterySaver);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] map slate sky skipped: " + ex.Message);
                Object.Destroy(go);
                return null;
            }

            // The crest on the rim: the assembled puzzle. Edit mode keeps a quiet gold disc (no camera).
            // The dock passes crest: false. Its own puzzle button is the crest, and a second one overlaps it.
            if (!crest) return clip;
            var cgo = new GameObject("EyeCrest", typeof(RectTransform), typeof(Image));
            var c = cgo.GetComponent<Image>();
            c.transform.SetParent(root, false);
            c.sprite = SheetDraw.Disc();
            c.preserveAspect = true;
            c.raycastTarget = false;
            c.color = new Color(0.83f, 0.68f, 0.34f, 0.92f);
            var cr = c.rectTransform;
            cr.anchorMin = cr.anchorMax = new Vector2(.5f, 1f);
            cr.pivot = new Vector2(.5f, .5f);
            cr.sizeDelta = Vector2.one * (port ? 70f : 56f) * k;
            cr.anchoredPosition = new Vector2(0f, 6f * k);
            if (AssembledPuzzle.Medallion(c.transform, "PuzzleMedallion", 0.08f) != null)
                c.color = new Color(0.83f, 0.68f, 0.34f, 0.4f);

            return clip;
        }

        public static void Dim(Image img)
        {
            if (img == null) return;
            img.sprite = UiFoundation.WhiteSprite();
            img.color = new Color(DimInk.r, DimInk.g, DimInk.b, DimAlpha);
            SanctuaryPainted.Tag(img, "OverlayDim");
        }

        /// <summary>QuietFill: the glass itself (no plate sprite).</summary>
        public static void Fill(Image img, Color fill)
        {
            if (img == null) return;
            var slate = img.GetComponent<SolidVisionSlate>();
            if (slate != null) slate.enabled = false;
            img.material = null;
            img.sprite = UiFoundation.WhiteSprite();
            img.type = Image.Type.Simple;
            img.color = new Color(GlassFillLow.r, GlassFillLow.g, GlassFillLow.b, Mathf.Clamp01(fill.a) * .55f);
            SanctuaryPainted.Tag(img, "QuietFill");
        }

        /// <summary>A capsule / list row on glass: the chamfered plate under it, its words in the anime lettering.</summary>
        public static void Capsule(Button btn, MenuCommandButton.Kind kind, bool row = false, bool gold = false)
        {
            if (btn == null) return;
            var cta = kind == MenuCommandButton.Kind.Gold && !row;
            var danger = kind == MenuCommandButton.Kind.Danger;
            var style = cta ? CosmosPlate.Style.Gold : danger ? CosmosPlate.Style.Danger : CosmosPlate.Style.Glass;
            Dress(btn, CosmosPlate.Under(btn, style, (row ? 10f : 14f) * K(btn.transform)), kind, row, gold);
        }

        /// <summary>Q9a: Capsule's dress (plate state, words, hover, tag) on the plate the button wears; FacePaint re-calls it
        /// on the same plate as a toggle flips.</summary>
        static void Dress(Button btn, CosmosPlate plate, MenuCommandButton.Kind kind, bool row, bool gold)
        {
            var t = btn.transform;
            var port = Port(t);
            var k = K(t);
            var cta = kind == MenuCommandButton.Kind.Gold && !row;
            var danger = kind == MenuCommandButton.Kind.Danger;
            var live = btn.interactable;
            if (plate != null)
            {
                plate.Lit = row && gold;
                plate.color = new Color(1f, 1f, 1f, live ? 1f : .55f);
            }

            var le = btn.GetComponent<LayoutElement>();
            if (le != null && le.preferredHeight > 0f)   // only the preference grows: a fixed-height row keeps its height
                le.preferredHeight = Mathf.Max(le.preferredHeight, (row ? RowMin(port) : CapsuleMin(port)) * k);

            var title = t.Find("Title");
            var tt = title != null ? title.GetComponent<Text>() : null;
            if (tt != null)
            {
                var size = Mathf.RoundToInt((row ? RowSize(port) : CapsuleSize(port)) * k);
                if (cta)
                    AnimeType.Title(tt, size, 1.4f * k, InkBands, tracking: 1.2f * k, keyline: AnimeType.Cream);
                else if (danger)
                    AnimeType.Title(tt, size, 2f * k, CarnelianBands, tracking: 1.2f * k);
                else
                {
                    // rows and plain capsules: the lettering without colour bands, so a caller's colour (a toggle's on / off,
                    // a dead row) still shows
                    AnimeType.Title(tt, size, 2f * k, tracking: (row ? .6f : 1.2f) * k, upper: !row, noBands: true);
                    tt.color = gold ? new Color(1f, .86f, .45f, 1f) : live ? AnimeType.Cream : new Color(.62f, .6f, .56f, 1f);
                }

                tt.verticalOverflow = VerticalWrapMode.Overflow;
                tt.horizontalOverflow = row ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
                // fitted once its button has its real width (at paint time it still has the default 100 x 100 rect)
                if (!row) AnimeFit.Attach(tt, size, Mathf.RoundToInt(size * .6f));
                // Q4f: a row grows to its wrapped words (a story stage's blurb ran two lines into a one-line row and was cut)
                else CosmosRowFit.Attach(btn, tt, RowMin(port) * k, 10f * k);
            }

            var blurb = t.Find("Blurb");
            var bt = blurb != null ? blurb.GetComponent<Text>() : null;
            if (bt != null)
            {
                AnimeType.Sub(bt, Mathf.RoundToInt(CaptionSize(port) * k));
                if (cta) bt.color = new Color(.16f, .07f, .02f, 1f);
            }

            if (!btn.TryGetComponent(out CosmosPlateHover hover)) hover = btn.gameObject.AddComponent<CosmosPlateHover>();
            hover.Plate = plate;   // Q9a: a re-dress keeps the hover on the plate it restyled
            if (plate != null) hover.Rest(plate.Lit);
            SanctuaryPainted.Tag(btn, row ? "ListRow" : "Capsule");
        }

        /// <summary>Q9a: True when <paramref name="t"/>'s canvas is portrait (the <c>port</c> the size helpers take).</summary>
        public static bool PortOf(Transform t) => Port(t);

        /// <summary>The cosmos plate a capsule or cell already wears (its direct child "Plate"), or null.</summary>
        static CosmosPlate PlateOf(Transform t)
        {
            if (t == null) return null;
            for (var i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.name == "Plate" && c.TryGetComponent(out CosmosPlate p)) return p;
            }

            return null;
        }

        /// <summary>A face a cosmos plate stands in for: clear (it stays the hit area), no slate shader, no outline or shadow
        /// (an Outline that ignores the graphic's alpha would still draw its box).</summary>
        static void ClearFace(Image face)
        {
            if (face == null) return;
            if (face.TryGetComponent(out SolidVisionSlate slate))
            {
                slate.enabled = false;
                face.material = null;
            }

            foreach (var fx in face.GetComponents<Shadow>())
                if (fx != null) fx.enabled = false;
            var c = face.color;
            face.color = new Color(c.r, c.g, c.b, 0f);
        }

        /// <summary>Q9a: HubChrome.PaintPlate on a capsule's own face (an ArcaneButton: the BAG tabs and ARTIFACTS chips re-paint
        /// it on every toggle): its plate goes Gold (or Glass) in place and its words follow, as Capsule dresses them; a gold
        /// list row stays glass and lights instead. A button with no cosmos plate yet gets Capsule; a plain Image PlatePaint.</summary>
        public static void FacePaint(Image face, bool gold)
        {
            if (face == null) return;
            if (!face.TryGetComponent(out Button btn))
            {
                PlatePaint(face, gold);
                return;
            }

            var row = btn.TryGetComponent(out CosmosRowFit _);
            var kind = gold && !row ? MenuCommandButton.Kind.Gold : MenuCommandButton.Kind.Primary;
            var plate = PlateOf(btn.transform);
            if (plate == null)
            {
                Capsule(btn, kind, row, gold);
                return;
            }

            plate.Look = gold && !row ? CosmosPlate.Style.Gold : CosmosPlate.Style.Glass;
            plate.SetVerticesDirty();
            ClearFace(face);   // a caller may have shown it again (the BAG tabs set it white first)
            Dress(btn, plate, kind, row, gold);
        }

        /// <summary>Q9a: body copy on a cosmos sheet (a purpose line, an inspect blurb, a credits paragraph) in place of
        /// FloatingPanel.Body / WrldzType / DuelystUi text: the caption face at CaptionSize, cream (warm gold when
        /// <paramref name="warm"/>), wrapping, never truncated. Keeps the words, rect and alignment; safe to re-call.</summary>
        public static Text BodyText(Text t, bool port, bool warm = false)
        {
            if (t == null) return null;
            Letter(t, Mathf.RoundToInt(CaptionSize(port) * K(t.transform)), warm);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>Q9a: a one-line caption (a cell's name or count, a readout label, a wallet value) in place of
        /// FloatingPanel.Caption: the caption face at CaptionSize × <paramref name="scale"/>, cream or warm gold; with
        /// <paramref name="fit"/> it steps down to its rect's width (to 60 %). Re-call after its words change.</summary>
        public static Text Caption(Text t, bool port, bool warm = false, float scale = 1f, bool fit = true, bool figures = false)
        {
            if (t == null) return null;
            var size = Mathf.Max(8, Mathf.RoundToInt(CaptionSize(port) * K(t.transform) * Mathf.Max(.1f, scale)));
            Letter(t, size, warm, figures);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (fit) AnimeFit.Attach(t, size, Mathf.Max(8, Mathf.RoundToInt(size * .6f)));
            return t;
        }

        /// <summary>The sub-line lettering on any Text (an earlier display face's bands and slant go).</summary>
        static void Letter(Text t, int size, bool warm, bool figures = false)
        {
            foreach (var e in t.GetComponents<BaseMeshEffect>())
                if (e is BandFaceEffect || e is AnimeSlant)
                    Object.DestroyImmediate(e);
            AnimeType.Sub(t, size, figures);
            if (warm) t.color = AnimeType.WarmGold;
            t.resizeTextForBestFit = false;
        }

        /// <summary>Q9a: a glass cell / chip plate (grid cells, filter chips, small toggles, holsters, a small sheet): a
        /// CosmosPlate under <paramref name="host"/> (an Image or a Button; its own face goes clear and stays the hit area),
        /// <paramref name="chamfer"/> in stage px, Lit while selected, lit under the pointer when the host is a button.
        /// Re-calls restyle the same plate. Returns the plate.</summary>
        public static CosmosPlate Cell(Component host, bool lit, float chamfer = 8f,
            CosmosPlate.Style look = CosmosPlate.Style.Glass)
        {
            if (host == null) return null;
            var go = host.gameObject;
            var p = PlateOf(go.transform);
            if (p == null)
            {
                var pg = new GameObject("Plate", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate),
                    typeof(LayoutElement));
                pg.transform.SetParent(go.transform, false);
                pg.transform.SetAsFirstSibling();
                pg.GetComponent<LayoutElement>().ignoreLayout = true;
                UiTheme.Stretch(pg.GetComponent<RectTransform>());
                p = pg.GetComponent<CosmosPlate>();
                p.raycastTarget = false;
            }

            p.Look = look;
            p.Chamfer = chamfer * K(go.transform);
            var hasSel = go.TryGetComponent(out Selectable sel);
            p.color = new Color(1f, 1f, 1f, !hasSel || sel.interactable ? 1f : .55f);
            p.SetVerticesDirty();
            if (go.TryGetComponent(out Image face)) ClearFace(face);
            if (hasSel)
            {
                if (!go.TryGetComponent(out CosmosPlateHover hover)) hover = go.AddComponent<CosmosPlateHover>();
                hover.Plate = p;
                hover.Rest(lit);
            }
            else p.Lit = lit;

            SanctuaryPainted.Tag(p, "CosmosCell");
            return p;
        }

        /// <summary>Q9a: a fill bar in the universe look: <paramref name="track"/> a glass strip, <paramref name="fill"/> (the
        /// caller still drives its anchors) a gold plate, GoldLow to GoldTop, brighter when <paramref name="lit"/> (full,
        /// ready). Both Images go clear; a caller that recolours its fill on refresh calls this again instead. Returns the
        /// fill's plate.</summary>
        public static CosmosPlate GoldBar(Image track, Image fill, bool lit = false, float chamfer = 6f)
        {
            if (track != null) Cell(track, false, chamfer);
            return fill != null ? Cell(fill, lit, chamfer, CosmosPlate.Style.Gold) : null;
        }

        internal static readonly List<(Color, float, float)> InkBands = new()
            { (new Color(.30f, .14f, .04f, 1f), 0f, .52f), (new Color(.16f, .07f, .02f, 1f), .52f, 1f) };

        internal static readonly List<(Color, float, float)> CarnelianBands = new()
            { (new Color(1f, .87f, .80f, 1f), 0f, .52f), (Carnelian, .52f, 1f) };

        static readonly List<(Color, float, float)> GoldBands = new()
            { (new Color(1f, .95f, .66f, 1f), 0f, .52f), (new Color(.96f, .74f, .27f, 1f), .52f, 1f) };

        /// <summary>The size a quiet button's title is built at under the universe (its caller's budget is the stone sheets').</summary>
        public static int QuietTitleSize(Transform parent, int callerSize) =>
            Mathf.Max(callerSize, Mathf.RoundToInt(CapsuleSize(Port(parent)) * K(parent)));

        /// <summary>ListHead: a section cap in the caption face, gold, with a short gold rule.</summary>
        public static RectTransform Head(Transform host, string text)
        {
            if (host == null) return null;
            var port = Port(host);
            var k = K(host);
            var size = CapSize(port) * k;
            var go = new GameObject("Head", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = size * 2.3f;
            le.preferredHeight = le.minHeight;
            le.flexibleWidth = 1f;
            var t = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(go.transform, false);
            t.text = (text ?? "").ToUpperInvariant();
            AnimeType.Sub(t, Mathf.RoundToInt(size));
            t.color = new Color(.92f, .78f, .42f, 1f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.alignment = TextAnchor.LowerLeft;
            t.raycastTarget = false;
            var ls = t.gameObject.AddComponent<LetterSpacingEffect>();
            ls.Spacing = 3f * k;
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(.02f, .30f);
            rt.anchorMax = new Vector2(.98f, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var rule = new GameObject("Tick", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            rule.transform.SetParent(go.transform, false);
            rule.sprite = UiFoundation.WhiteSprite();
            rule.color = new Color(Rim.r, Rim.g, Rim.b, .75f);
            rule.raycastTarget = false;
            var r = rule.rectTransform;
            r.anchorMin = new Vector2(.02f, .12f);
            r.anchorMax = new Vector2(.30f, .12f);
            r.sizeDelta = new Vector2(0f, Mathf.Max(1f, 2f * k));
            SanctuaryPainted.Tag(t, "ListHead");
            return go.GetComponent<RectTransform>();
        }

        /// <summary>Q5: HubChrome.PaintPlate under the cosmos look (tabs, chips, dest plates): the face goes clear and a glass
        /// plate (gold when <paramref name="gold"/>) sits under it; re-calls (a toggle flipping gold) restyle the same plate.</summary>
        public static void PlatePaint(Image img, bool gold)
        {
            if (img == null) return;
            var k = K(img.transform);
            var old = img.transform.Find("CosmosFace");
            CosmosPlate p;
            if (old != null) p = old.GetComponent<CosmosPlate>();
            else
            {
                var go = new GameObject("CosmosFace", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate),
                    typeof(LayoutElement));
                go.transform.SetParent(img.transform, false);
                go.transform.SetAsFirstSibling();
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                UiTheme.Stretch(go.GetComponent<RectTransform>());
                p = go.GetComponent<CosmosPlate>();
                p.raycastTarget = false;
            }

            if (p == null) return;
            p.Look = gold ? CosmosPlate.Style.Gold : CosmosPlate.Style.Glass;
            p.Chamfer = 10f * k;
            p.SetVerticesDirty();
            var c = img.color;
            img.color = new Color(c.r, c.g, c.b, 0f);   // the face stays only as the hit area
            SanctuaryPainted.Tag(img, "CosmosPlatePaint");
        }

        /// <summary>Q5: HubChrome.SectionCap under the cosmos look: the cap in the caption face, gold, with a short gold rule (no
        /// hieroglyph strip, no sandstone tick).</summary>
        public static Text SectionCap(Transform parent, string name, string text, float x0, float y0, float x1, float y1)
        {
            if (parent == null) return null;
            var k = K(parent);
            var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            t.text = (text ?? "").ToUpperInvariant();
            AnimeType.Sub(t, Mathf.RoundToInt(CapSize(Port(parent)) * k));
            t.color = new Color(.92f, .78f, .42f, 1f);
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            var ls = t.gameObject.AddComponent<LetterSpacingEffect>();
            ls.Spacing = 3f * k;
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var rule = new GameObject(name + "Tick", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            rule.transform.SetParent(parent, false);
            rule.sprite = UiFoundation.WhiteSprite();
            rule.color = new Color(Rim.r, Rim.g, Rim.b, .75f);
            rule.raycastTarget = false;
            var r = rule.rectTransform;
            r.anchorMin = new Vector2(x0, y0);
            r.anchorMax = new Vector2(Mathf.Lerp(x0, x1, .3f), y0);
            r.sizeDelta = new Vector2(0f, Mathf.Max(1f, 2f * k));
            SanctuaryPainted.Tag(t, "SectionCap");
            return t;
        }

        /// <summary>A sheet's status line on a glass strip, in the caption face.</summary>
        public static void StatusStrip(Text status)
        {
            if (status == null) return;
            var port = Port(status.transform);
            var k = K(status.transform);
            if (status.transform.parent != null)
            {
                var go = new GameObject("StatusStrip", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
                go.transform.SetParent(status.transform.parent, false);
                go.transform.SetSiblingIndex(status.transform.GetSiblingIndex());
                var p = go.GetComponent<CosmosPlate>();
                p.Look = CosmosPlate.Style.Glass;
                p.Chamfer = 8f * k;
                p.raycastTarget = false;
                var a = status.rectTransform;
                var pr = p.rectTransform;
                pr.anchorMin = new Vector2(Mathf.Max(0f, a.anchorMin.x - .01f), a.anchorMin.y);
                pr.anchorMax = new Vector2(Mathf.Min(1f, a.anchorMax.x + .01f), a.anchorMax.y);
                pr.offsetMin = pr.offsetMax = Vector2.zero;
                SanctuaryPainted.Tag(p, "StatusStrip");
            }

            AnimeType.Sub(status, Mathf.RoundToInt(CaptionSize(port) * k));
            status.alignment = TextAnchor.MiddleLeft;
            status.horizontalOverflow = HorizontalWrapMode.Wrap;
            status.verticalOverflow = VerticalWrapMode.Overflow;
            status.resizeTextForBestFit = false;
            var pad = 18f * k;
            var srt = status.rectTransform;
            srt.offsetMin = new Vector2(srt.offsetMin.x + pad, srt.offsetMin.y);
            srt.offsetMax = new Vector2(srt.offsetMax.x - pad, srt.offsetMax.y);
            SanctuaryPainted.Tag(status, "StatusLine");
        }

        /// <summary>The header's title and sub-line.</summary>
        public static void HeaderType(Text title, Text sub)
        {
            var t = title != null ? title.transform : sub != null ? sub.transform : null;
            if (t == null) return;
            var port = Port(t);
            var k = K(t);
            if (title != null)
            {
                AnimeType.Title(title, Mathf.RoundToInt(HeadSize(port) * k), 2.6f * k, tracking: 2f * k);
                title.alignment = TextAnchor.MiddleCenter;
                TextFx.FitWidth(title, Mathf.Max(10f, title.rectTransform.rect.width), 18);
            }

            if (sub != null)
            {
                AnimeType.Sub(sub, Mathf.RoundToInt(HeadSub(port) * k));
                sub.alignment = TextAnchor.MiddleCenter;
                sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
        }
    }

    /// <summary>A chamfered Solid Vision plate: a fill (glass, gold or the danger glass), a filament rim and a faint inner line,
    /// all vertex colours (UI/Default, no texture). <see cref="Lit"/> brightens the rim (hover, the current row).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CosmosPlate : MaskableGraphic
    {
        public enum Style
        {
            Glass,
            Gold,
            Danger
        }

        public Style Look = Style.Glass;
        public float Chamfer = 12f;
        public float RimPx = 2f;

        /// <summary>Q5: only the rim and the inner line (a frame around a picture, e.g. the WORLD MAP window).</summary>
        public bool RimOnly;
        bool _lit;

        public bool Lit
        {
            get => _lit;
            set
            {
                if (_lit == value) return;
                _lit = value;
                SetVerticesDirty();
            }
        }

        /// <summary>A plate under <paramref name="btn"/> (first child, ignored by layout, no raycast: the button stays the target).</summary>
        public static CosmosPlate Under(Button btn, Style look, float chamfer)
        {
            if (btn == null) return null;
            var old = btn.transform.Find("Plate");
            if (old != null) Object.Destroy(old.gameObject);
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = new Color(1f, 1f, 1f, 0f);   // the button's own face stays only as the hit area
            var go = new GameObject("Plate", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate), typeof(LayoutElement));
            go.transform.SetParent(btn.transform, false);
            go.transform.SetAsFirstSibling();
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            UiTheme.Stretch(go.GetComponent<RectTransform>());
            var p = go.GetComponent<CosmosPlate>();
            p.Look = look;
            p.Chamfer = chamfer;
            p.raycastTarget = false;
            return p;
        }

        static readonly List<Vector2> Pts = new(8);

        void Outline(Rect r, float c, List<Vector2> o)
        {
            o.Clear();
            c = Mathf.Min(c, Mathf.Min(r.width, r.height) * .3f);
            o.Add(new Vector2(r.xMin + c, r.yMin));
            o.Add(new Vector2(r.xMax - c, r.yMin));
            o.Add(new Vector2(r.xMax, r.yMin + c));
            o.Add(new Vector2(r.xMax, r.yMax - c));
            o.Add(new Vector2(r.xMax - c, r.yMax));
            o.Add(new Vector2(r.xMin + c, r.yMax));
            o.Add(new Vector2(r.xMin, r.yMax - c));
            o.Add(new Vector2(r.xMin, r.yMin + c));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (r.width < 2f || r.height < 2f) return;
            var a = color.a;
            Color top, low, rim;
            switch (Look)
            {
                case Style.Gold:
                    top = CosmosPaint.GoldTop;
                    low = CosmosPaint.GoldLow;
                    rim = _lit ? CosmosPaint.RimLit : new Color(.30f, .16f, .04f, 1f);
                    if (_lit)
                    {
                        top = Color.Lerp(top, Color.white, .25f);
                        low = Color.Lerp(low, CosmosPaint.GoldTop, .2f);
                    }

                    break;
                case Style.Danger:
                    top = new Color(.12f, .03f, .03f, .86f);
                    low = new Color(.07f, .02f, .03f, .9f);
                    rim = _lit ? new Color(1f, .78f, .68f, 1f) : CosmosPaint.Carnelian;
                    break;
                default:
                    top = CosmosPaint.GlassFill;
                    low = CosmosPaint.GlassFillLow;
                    rim = _lit ? CosmosPaint.RimLit : CosmosPaint.Rim;
                    if (_lit)
                    {
                        top = Color.Lerp(top, new Color(.2f, .16f, .06f, .9f), .5f);
                        low = Color.Lerp(low, new Color(.12f, .09f, .03f, .92f), .5f);
                    }

                    break;
            }

            // the fill: a fan from the centre, top-to-bottom gradient (none on a rim-only frame)
            if (RimOnly)
            {
                top.a = 0f;
                low.a = 0f;
            }

            Outline(r, Chamfer, Pts);
            var c0 = vh.currentVertCount;
            vh.AddVert(r.center, Mul(Color.Lerp(low, top, .5f), a), Vector2.zero);
            foreach (var p in Pts)
                vh.AddVert(p, Mul(Color.Lerp(low, top, Mathf.InverseLerp(r.yMin, r.yMax, p.y)), a), Vector2.zero);
            for (var i = 0; i < Pts.Count; i++) vh.AddTriangle(c0, c0 + 1 + i, c0 + 1 + (i + 1) % Pts.Count);
            // the rim and the inner line: strips between two chamfered outlines
            Ring(vh, r, Chamfer, RimPx, Mul(rim, a));
            var inner = new Rect(r.xMin + RimPx + 4f, r.yMin + RimPx + 4f, r.width - 2f * (RimPx + 4f), r.height - 2f * (RimPx + 4f));
            if (inner.width > 8f && inner.height > 8f && Look != Style.Gold)
                Ring(vh, inner, Mathf.Max(0f, Chamfer - 4f), 1f, Mul(CosmosPaint.Inner, a));
        }

        void Ring(VertexHelper vh, Rect r, float chamfer, float w, Color c)
        {
            var o = new List<Vector2>(8);
            var i = new List<Vector2>(8);
            Outline(r, chamfer, o);
            Outline(new Rect(r.xMin + w, r.yMin + w, r.width - 2f * w, r.height - 2f * w), Mathf.Max(0f, chamfer - w * .4f), i);
            var b = vh.currentVertCount;
            for (var n = 0; n < o.Count; n++)
            {
                vh.AddVert(o[n], c, Vector2.zero);
                vh.AddVert(i[n], c, Vector2.zero);
            }

            for (var n = 0; n < o.Count; n++)
            {
                var a0 = b + n * 2;
                var a1 = b + ((n + 1) % o.Count) * 2;
                vh.AddTriangle(a0, a1, a1 + 1);
                vh.AddTriangle(a1 + 1, a0 + 1, a0);
            }
        }

        static Color32 Mul(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
    }

    /// <summary>Lights a capsule's <see cref="CosmosPlate"/> under the pointer or a keyboard / gamepad selection.</summary>
    public sealed class CosmosPlateHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public CosmosPlate Plate;
        bool _keep, _hot;

        void Start()
        {
            if (Plate != null) _keep = Plate.Lit;
        }

        bool Live => !TryGetComponent(out Selectable s) || s.interactable;

        /// <summary>Q9a: the plate's light at rest (a selected cell stays lit after the pointer leaves; a re-dressed toggle
        /// keeps its hover light while the pointer is still on it).</summary>
        public void Rest(bool lit)
        {
            _keep = lit;
            if (Plate != null) Plate.Lit = lit || (_hot && Live);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            _hot = true;
            if (Plate != null && Live) Plate.Lit = true;
        }

        public void OnPointerExit(PointerEventData e)
        {
            _hot = false;
            if (Plate != null) Plate.Lit = _keep;
        }

        public void OnSelect(BaseEventData e)
        {
            if (e is PointerEventData) return;
            _hot = true;
            if (Plate != null && Live) Plate.Lit = true;
        }

        public void OnDeselect(BaseEventData e)
        {
            _hot = false;
            if (Plate != null) Plate.Lit = _keep;
        }
    }

    /// <summary>
    /// Q4f: a cosmos list row as tall as its words. The row's title wraps at the row's width and is cut to its rect
    /// (HubChrome.ListRow truncates it after the painter ran), so a long line — a story stage's name and blurb — lost its
    /// second line in a fixed 64 / 76 px row. This layout element (above the row's own LayoutElement) asks for the title's
    /// wrapped height over the title's share of the row, plus a margin, and never less than the row's own height — and only
    /// for words that run to two lines or more: a one-line row keeps its own height (q4g: the display face's tall line box
    /// made every one-line row ~10 % taller, and SETTINGS' last DUEL row slid under ABOUT).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CosmosRowFit : UIBehaviour, ILayoutElement
    {
        Text _title;
        float _min, _pad, _need = -1f, _lastW = -1f;

        public static CosmosRowFit Attach(Component row, Text title, float min, float pad)
        {
            if (row == null || title == null) return null;
            if (!row.TryGetComponent(out CosmosRowFit f)) f = row.gameObject.AddComponent<CosmosRowFit>();
            f._title = title;
            f._min = min;
            f._pad = pad;
            f._need = -1f;
            return f;
        }

        public float minWidth => -1f;
        public float preferredWidth => -1f;
        public float flexibleWidth => -1f;
        public float minHeight => Need();
        public float preferredHeight => Need();
        public float flexibleHeight => -1f;
        public int layoutPriority => 2;   // over the row's LayoutElement (1)

        public void CalculateLayoutInputHorizontal() { }

        public void CalculateLayoutInputVertical() => _need = -1f;

        float Need()
        {
            if (_need >= 0f) return _need;
            var floor = _min;
            if (TryGetComponent(out LayoutElement le)) floor = Mathf.Max(floor, Mathf.Max(le.minHeight, le.preferredHeight));
            if (_title == null) return _need = floor;
            var tr = _title.rectTransform;
            if (tr.rect.width <= 1f) return _need = floor;   // not laid out yet: the row's own height
            if (WrapLines.Count(_title, tr.rect.width) <= 1) return _need = floor;   // one line: the row's own height
            var share = Mathf.Max(.2f, tr.anchorMax.y - tr.anchorMin.y);
            return _need = Mathf.Max(floor, Mathf.Ceil(_title.preferredHeight / share + _pad));
        }

        /// <summary>How many lines a Text's words take at a width (explicit breaks and wrapping). Counted with vertical
        /// overflow on: the row title truncates (HubChrome.ListRow), and a truncating generator over a zero height lays
        /// out no lines at all (q4g's counter returned 0, so no row ever grew; measured in the Editor 2026-11-01: 0 vs 4).</summary>
        static class WrapLines
        {
            public static int Count(Text t, float width)
            {
                if (t == null || string.IsNullOrEmpty(t.text)) return 0;
                var gen = t.cachedTextGeneratorForLayout;
                var settings = t.GetGenerationSettings(new Vector2(width, 0f));
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                gen.Populate(t.text, settings);
                return gen.lineCount;
            }
        }

        protected override void OnRectTransformDimensionsChange()
        {
            if (!IsActive()) return;
            var w = ((RectTransform)transform).rect.width;
            if (Mathf.Abs(w - _lastW) < .5f) return;   // only a new width re-wraps the words
            _lastW = w;
            _need = -1f;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }
    }

    /// <summary>Fits a Text's size to its rect's width each time the rect is laid out (from <see cref="BaseSize"/> down to
    /// <see cref="MinSize"/>): a capsule's width is only known after its layout group has run.</summary>
    [RequireComponent(typeof(Text))]
    public sealed class AnimeFit : UIBehaviour
    {
        public int BaseSize = 30, MinSize = 18;
        Text _t;
        float _lastW = -1f;

        public static AnimeFit Attach(Text t, int baseSize, int minSize)
        {
            if (t == null) return null;
            if (!t.TryGetComponent(out AnimeFit f)) f = t.gameObject.AddComponent<AnimeFit>();
            f.BaseSize = baseSize;
            f.MinSize = minSize;
            f._t = t;
            f._lastW = -1f;   // Q9a: a re-attach (a re-dressed toggle, a re-lettered caption) fits again at the same width
            f.Fit();
            return f;
        }

        protected override void OnRectTransformDimensionsChange() => Fit();

        void Fit()
        {
            if (_t == null) _t = GetComponent<Text>();
            if (_t == null) return;
            var w = _t.rectTransform.rect.width;
            if (w <= 1f || Mathf.Abs(w - _lastW) < .5f) return;
            _lastW = w;
            _t.fontSize = BaseSize;
            TextFx.FitWidth(_t, w, MinSize);
        }
    }

    /// <summary>A sheet's entrance on the universe: a 200 ms fade and a small rise (the puzzle's flash covers its first frames).</summary>
    public sealed class CosmosSheetIn : MonoBehaviour
    {
        CanvasGroup _g;
        RectTransform _rt;
        Vector2 _base;
        float _t0 = -1f;
        const float Dur = .2f, Rise = 10f;

        void OnEnable()
        {
            _g = GetComponent<CanvasGroup>();
            if (_g == null) _g = gameObject.AddComponent<CanvasGroup>();
            _rt = transform as RectTransform;
            if (_rt != null) _base = _rt.anchoredPosition;
            _t0 = Time.unscaledTime;
            Tick();
        }

        void Update() => Tick();

        void Tick()
        {
            if (_g == null || _t0 < 0f) return;
            var u = Mathf.Clamp01((Time.unscaledTime - _t0) / Dur);
            var e = 1f - (1f - u) * (1f - u);
            _g.alpha = e;
            if (_rt != null) _rt.anchoredPosition = _base + new Vector2(0f, -(1f - e) * Rise);
            if (u >= 1f)
            {
                _g.alpha = 1f;
                if (_rt != null) _rt.anchoredPosition = _base;
                enabled = false;
            }
        }
    }
}
