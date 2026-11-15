using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.UI.MenuV6;

namespace WRLDZ.UI.Shell
{
    /// <summary>
    /// P5 (owner 2026-11-12, asked whether the DECK hall should wear the same space look: "yes"): the deck hall's own chrome in
    /// the universe look the menu, the sheets and the customizer wear. Q5b already put the hall in the universe's sky (DeckHall
    /// builds CosmosSky + TeslaCracks instead of the stone room); this dresses what still showed the v6.3 stone shots: the
    /// header (back chip, DECK, the cartouche, the status / inscription / credit lines, the Scale's figures, a gold glow under
    /// the RelicBox), the tabs and the shape strip, glass slates behind the altar and the House of Life grid, the search band,
    /// the quick and active chips, the count line, the card tiles' frames / badges / names / rings, the thumb band, SAVE and the
    /// placeholder strip. Chamfered CosmosPlate glass (gold for the CTA and the owned badges), the anime display face for words
    /// on buttons and tabs, the caption face for small type, Barlow Condensed figures for every line that holds a digit.
    /// <para>The look is decided once per open (<see cref="HallState.Cosmos"/>: the universe is up and the hall built its sky);
    /// with it off every hook returns at once and the stone hall is untouched. Nothing here changes a node name, a rect, a hit,
    /// a word or card content (art, names, counts): the stone shot Images are switched off and the plates added beside them.
    /// The hall is a stage-px tree already scaled to the canvas, so every size here is stage px (no CanvasK). The hall root is
    /// never marked for the cosmos painters (they would grow plates over the board and the grid); the popups and the inspect
    /// sheet are DeckCollectionScreen.CosmosPopups.cs.</para>
    /// </summary>
    public static partial class DeckCollectionScreen
    {
        // ------------------------------------------------------------------ the gate and the palette

        /// <summary>P5: this hall wears the universe look (decided once per open in <see cref="HallCzPersistent"/>).</summary>
        static bool HallCzOn(State st) => st?.Hall != null && st.Hall.Cosmos;

        /// <summary>Small captions that only describe (CzKit's quiet cream).</summary>
        static readonly Color HallCzQuiet = new(.80f, .76f, .69f, 1f);

        /// <summary>A word that is not the current one (CosmosPaint's dead capsule word).</summary>
        static readonly Color HallCzDead = new(.62f, .60f, .56f, 1f);

        /// <summary>The light carnelian of the danger lettering (CosmosPaint.CarnelianBands' top band).</summary>
        static readonly Color HallCzDangerInk = new(1f, .87f, .80f, 1f);

        /// <summary>The Stone's status / inscription colours (HallStatusApply re-applies them every tick).</summary>
        static readonly Color HallCzStoneSealed = new(237 / 255f, 228 / 255f, 158 / 255f, 1f);

        static readonly Color HallCzStoneIdle = new(143 / 255f, 134 / 255f, 114 / 255f, 1f);
        static readonly Color HallCzStoneInsSealed = new(232 / 255f, 200 / 255f, 114 / 255f, 1f);
        static readonly Color HallCzStoneInsOpen = new(201 / 255f, 168 / 255f, 106 / 255f, 1f);

        /// <summary>HubChrome.CornerTicks' arms (the L-brackets PaintPlate leaves on the board trays and the grid panel).</summary>
        static readonly string[] HallCzTickArms =
            { "TickTL_H", "TickTL_V", "TickTR_H", "TickTR_V", "TickBL_H", "TickBL_V", "TickBR_H", "TickBR_V" };

        /// <summary>The glyphs the owner's display face (DFG SouGei) has no drawing for and the caption face has (the kit's
        /// fc-query glyph table): a deck name holding one stays in the caption face.</summary>
        static readonly char[] HallCzNoDisplay =
        {
            '·', '•', '—', '–', '‹', '›', '«', '»', '−', 'Đ', '€', '£',
            '©', '®', '™'
        };

        /// <summary>The altar's and the House of Life's slate corner cut (stage px).</summary>
        const float HallCzSlabChamfer = 26f;

        /// <summary>q9o3: the clear gap between the two slates when they stand side by side (6 px read as one doubled rim).</summary>
        const float HallCzSlabGap = 16f;

        /// <summary>q9o3: where a card's printed name starts, as a share of the card's height down from its top edge (measured on
        /// the captures: 11 of 192 px landscape, 18 of 318 portrait). The own badge ends above it.</summary>
        const float HallCzNameTop = .057f;

        static readonly HashSet<string> HallCzWarned = new();

        /// <summary>A dress that failed leaves the stone part it was dressing (logged once per place; never breaks a hall hook).</summary>
        static void HallCzWarn(string where, Exception ex)
        {
            if (HallCzWarned.Add(where)) Debug.LogWarning("[WRLDZ MenuV6] deck hall universe dress (" + where + ") skipped: " + ex.Message);
        }

        // ------------------------------------------------------------------ the persistent parts (HallBuildPersistent)

        /// <summary>
        /// P5: decides the look for this open and dresses the parts built once: the header, the box's glow, the Scale's figures,
        /// the thumb band, SAVE and the placeholder strip. Runs before SafeArea wraps the portrait header / band, so every
        /// added piece is a child of the node it dresses (or a BodyWell sibling in the same band) and moves with it.
        /// </summary>
        static void HallCzPersistent(State st)
        {
            var h = st?.Hall;
            if (h?.Hall == null) return;
            var hall = h.Hall;
            // DeckHall.Universe, not a "Cosmos" node: a failed sky is destroyed only at the frame's end, under the stone room
            h.Cosmos = CosmosPaint.UniverseOn && hall.Universe;
            if (!h.Cosmos) return;
            try { HallCzHeader(st); }
            catch (Exception ex) { HallCzWarn("header", ex); }

            try { HallCzLines(st); }
            catch (Exception ex) { HallCzWarn("status lines", ex); }

            try { HallCzBoxGlow(st); }
            catch (Exception ex) { HallCzWarn("box glow", ex); }

            try { HallCzScale(st); }
            catch (Exception ex) { HallCzWarn("scale", ex); }

            try { HallCzThumbBand(st); }
            catch (Exception ex) { HallCzWarn("thumb band", ex); }

            try { HallCzPlaceholder(st); }
            catch (Exception ex) { HallCzWarn("placeholder", ex); }
        }

        /// <summary>The back chip (a gold-rimmed glass disc with a drawn ‹, the customizer's round chevrons), DECK in the display
        /// face's gold bands, the sub-line in the caption face.</summary>
        static void HallCzHeader(State st)
        {
            var hall = st.Hall.Hall;
            var port = !st.Hall.Spec.Land;
            var close = hall.Close;
            if (close != null)
            {
                var t = close.transform;
                // the hit is the page's chip Ø + 16 px: the disc sits on the chip itself
                var round = t.Find("HallCz_Round") as RectTransform;
                if (round == null)
                {
                    round = new GameObject("HallCz_Round", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                    round.SetParent(t, false);
                    round.SetAsFirstSibling();
                    round.anchorMin = Vector2.zero;
                    round.anchorMax = Vector2.one;
                    round.offsetMin = new Vector2(8f, 8f);
                    round.offsetMax = new Vector2(-8f, -8f);
                    var disc = round.GetComponent<Image>();
                    var gf = CosmosPaint.GlassFill;
                    disc.sprite = CzKit.Circle();
                    disc.color = new Color(gf.r, gf.g, gf.b, 1f);
                    disc.raycastTarget = false;
                    var ring = HallCzImage(round, "Ring", CzKit.Ring(), CosmosPaint.Rim);
                    HallCzStretch(ring.rectTransform, -1f);
                    var d = Mathf.Max(24f, ((RectTransform)t).rect.width - 16f);
                    HallCzChevron(round, "Chevron", Vector2.zero, d * .30f, Mathf.Max(3f, d * .075f), 0f, AnimeType.WarmGold);
                }

                HallCzOff(t.Find("Chip"));
                HallCzOff(t.Find("Glyph"));
            }

            var title = hall.Title;
            if (title != null)
            {
                var px = Mathf.RoundToInt(Mathf.Min(CosmosPaint.HeadSize(port), title.rectTransform.rect.height + 2f));
                TextFx.Spacing(title, 2f);
                AnimeType.Title(title, px, AnimeType.KeyTitle, tracking: 2f);
                title.resizeTextForBestFit = false;
                AnimeFit.Attach(title, px, Mathf.RoundToInt(px * .6f));
            }

            var sub = hall.Subtitle;
            if (sub != null)
            {
                var size = Mathf.Max(12, sub.fontSize);
                HallCzCaption(sub, size, CosmosLetters.CapGold, port ? 2f : 1.6f);
                AnimeFit.Attach(sub, size, Mathf.RoundToInt(size * .7f));
            }
        }

        /// <summary>The box's status line, Sugoroku's inscription and its credit in the caption face (the credit in figures: it
        /// holds a "·" and a "1"). The two header lines keep the colours HallStatusApply gives them every tick; a mesh effect
        /// shows them in the universe palette, so the Stone's per-tick write stays a no-op.</summary>
        static void HallCzLines(State st)
        {
            var h = st.Hall;
            var spec = h.Spec;
            var body = h.Hall.BodyWell;
            var s = st.Status;
            if (s != null)
            {
                var was = s.color;
                var size = Mathf.Max(12, s.fontSize);
                // the recolour runs before the keyline Sub adds (mesh effects run in component order)
                UiFoundation.GetOrAdd<HallCzRecolor>(s.gameObject).Map = HallCzStatusInk;
                HallCzCaption(s, size, was, 1f);
                s.horizontalOverflow = HorizontalWrapMode.Overflow;
                var face = UiFoundation.GetOrAdd<HallCzStatusFace>(s.gameObject);
                face.Words = AnimeType.Caption(out _);
                face.Figures = CzKit.Caps;
                face.Follow(s, false);
                DuelTextFit.Attach(s, size, Mathf.RoundToInt(size * .7f), tracking: 1f);
            }

            var ins = h.Inscription;
            if (ins != null)
            {
                var was = ins.color;
                var slot = DeckHallSpec.Slot(spec.TextSpec("rest", null, "span.ins"));
                var size = Mathf.Max(11, ins.fontSize);
                UiFoundation.GetOrAdd<HallCzRecolor>(ins.gameObject).Map = HallCzInscriptionInk;
                HallCzCaption(ins, size, was, 0f);   // a wrapped block: no tracking (TextFx.Apply's own rule)
                // two lines at the page's line pitch, the longer one inside the column (TextFx.Apply's own rule, new face)
                if (slot != null && slot.LineHeight > 0f && ins.font != null && ins.font.lineHeight > 0 && ins.font.fontSize > 0)
                {
                    var natural = ins.font.lineHeight * ins.fontSize / (float)ins.font.fontSize;
                    if (natural > 0f) ins.lineSpacing = Mathf.Clamp(slot.LineHeight / natural, .5f, 2f);
                }

                TextFx.FitWidth(ins, ins.rectTransform.rect.width, Mathf.RoundToInt(size * .75f));
            }

            var byNode = body != null ? body.Find("InscriptionBy") : null;
            if (byNode != null && byNode.TryGetComponent(out Text credit))
            {
                HallCzCaption(credit, Mathf.Max(11, credit.fontSize), new Color(HallCzQuiet.r, HallCzQuiet.g, HallCzQuiet.b, .85f), .6f);
                CzKit.FigureFace(credit);
                TextFx.FitWidth(credit, credit.rectTransform.rect.width, 10);
            }
        }

        /// <summary>The status line's colour in the universe: a refusal carnelian, the sealed box warm gold, the open box's
        /// resting line quiet cream; a done message keeps its green.</summary>
        static Color HallCzStatusInk(Color c)
        {
            if (HallCzNear(c, HallRubric)) return CosmosPaint.Carnelian;
            if (HallCzNear(c, HallCzStoneSealed)) return AnimeType.WarmGold;
            if (HallCzNear(c, HallCzStoneIdle)) return HallCzQuiet;
            return c;
        }

        /// <summary>Sugoroku's lines: cap gold while the box is open, warm gold once it is sealed.</summary>
        static Color HallCzInscriptionInk(Color c)
        {
            if (HallCzNear(c, HallCzStoneInsSealed)) return AnimeType.WarmGold;
            if (HallCzNear(c, HallCzStoneInsOpen)) return CosmosLetters.CapGold;
            return c;
        }

        /// <summary>P5: after HallStatusApply (every tick): the status line takes the figures face while its words hold a digit
        /// ("Main 39/40 …"), the caption face otherwise; its fitter fits again in the new face.</summary>
        static void HallCzStatus(State st)
        {
            if (!HallCzOn(st) || st.Status == null || !st.Status.TryGetComponent(out HallCzStatusFace face)) return;
            try { face.Follow(st.Status, true); }
            catch (Exception ex) { HallCzWarn("status face", ex); }
        }

        /// <summary>The RelicBox kept as it is, a soft gold glow pooled under it (the Puzzle box sits in the sky now, not on
        /// the stone header).</summary>
        static void HallCzBoxGlow(State st)
        {
            var h = st.Hall;
            var body = h.Hall.BodyWell;
            var br = RJ.R(h.Spec.D("box"), "rect");
            if (body == null || br.width <= 0f || body.Find("HallCz_BoxGlow") != null) return;
            // a pool under the box's base (it fades out above the tab row)
            var r = new Rect(br.center.x - br.width * .8f, br.yMax - br.height * .4f, br.width * 1.6f, br.height * .5f);
            var glow = SheetDraw.Img(body, "HallCz_BoxGlow", CzKit.Soft(), r, h.Hall.StageRect);
            if (glow == null) return;
            var g = AnimeType.WarmGold;
            glow.color = new Color(g.r, g.g, g.b, .30f);
            // under the box (the rig or its stills), never over it
            for (var i = 0; i < body.childCount; i++)
            {
                var c = body.GetChild(i);
                if (c.name != "RelicBox" && c.name != "RelicBoxStills") continue;
                glow.transform.SetSiblingIndex(c.GetSiblingIndex());
                break;
            }
        }

        /// <summary>The Scale of Ma'at's rig and colours as they are (red short of 40 / over 60, green when legal); its count,
        /// "/ 40" and the legality line in Barlow Condensed figures with the ink keyline.</summary>
        static void HallCzScale(State st)
        {
            var body = st.Hall.Hall.BodyWell;
            if (body == null) return;
            // the odometer's numbers keep the drop MaatScale fades by legality: the keyline is only added to them. Added after
            // the drop it rings the drop's copy too: the outlined silhouette offset 3 px down, the shape AnimeType.Title's
            // keyline + drop draws, and it fades out with the drop once the deck is legal
            foreach (var path in new[] { "Count/Roll/Old", "Count/Roll/New" })
            {
                var t = body.Find(path);
                if (t != null && t.TryGetComponent(out Text n)) HallCzKeyline(n, 2.6f);
            }

            var of = body.Find("Of");
            if (of != null && of.TryGetComponent(out Text ofT)) HallCzFigures(ofT, ofT.color, -1f, 2f, true);
            foreach (var name in new[] { "StatusBad", "StatusOk" })
            {
                var t = body.Find(name);
                if (t != null && t.TryGetComponent(out Text line)) HallCzFigures(line, line.color, -1f, 1.4f, true);
            }
        }

        /// <summary>The thumb band: glass capsules on the existing hits (icons kept, words in the display face, FILTER's count
        /// on a small gold badge), ⋯ drawn as three dots (no face here draws U+22EF), SAVE the gold CTA with ink lettering
        /// (its press lights the plate; HallTick's scale anim and SaveFace / SavePress stay as they are).</summary>
        static void HallCzThumbBand(State st)
        {
            var h = st.Hall;
            var body = h.Hall.BodyWell;
            if (body == null) return;
            var port = !h.Spec.Land;
            var tbSlot = h.Spec.Text("rest", "SORT", "div.tbar", "span.tb");
            var size = Mathf.RoundToInt((tbSlot != null ? tbSlot.Size : port ? 20f : 16f) * 1.2f);
            var chamfer = port ? 16f : 14f;
            var words = new List<Text>();
            var widths = new List<float>();
            for (var i = 0; i < body.childCount; i++)
            {
                var k = body.GetChild(i);
                if (!k.name.StartsWith("Tb_", StringComparison.Ordinal) || !k.TryGetComponent(out Button _)) continue;
                HallCzCapsule(k, chamfer, false);
                var lab = k.Find("Label");
                var t = lab != null ? lab.GetComponent<Text>() : null;
                if (k.name == "Tb_⋯")
                {
                    HallCzDots(k, port ? 8f : 6f, port ? 14f : 11f);
                    if (t != null) t.enabled = false;   // the words stay (hidden): the dots are the glyph
                }
                else if (t != null)
                {
                    // q9o2: the page's label box is the capsule's full height with the word at its top, which the display face
                    // set on the capsule's top rim: the word sits beside the icon on the capsule's centre line instead, its
                    // box ending clear of the right rim and the inner line (the slant and the keyline reach past the glyphs)
                    t.alignment = (TextAnchor)(3 + (int)t.alignment % 3);   // Upper* / Lower* -> Middle*, same side
                    HallCzPad(t, 0f, chamfer - 2f);
                    HallCzWord(t, size, AnimeType.Cream, 1.2f, 2f);
                    words.Add(t);
                    var el = RJ.R(h.Spec.TextSpec("rest", k.name.Substring(3), "div.tbar", "span.tb"), "rect");
                    widths.Add(HallCzStageOf(t.rectTransform, el).width);
                }

                var badge = k.Find("Badge");
                if (badge != null)
                {
                    // FILTER's count sat on the top rim (4 px under the edge): just inside the inner line, once
                    if (badge.Find("HallCz_Plate") == null) HallCzBelowRim(h.Spec, k, badge, 2f + 4f + 2f);
                    HallCzGoldBadge(badge, port ? 15 : 13);
                }
            }

            HallCzShare(words, widths, size, 1.2f);

            var save = body.Find("Save");
            if (save != null && save.TryGetComponent(out Button _))
            {
                var plate = HallCzPlate(save, "HallCz_Plate", CosmosPlate.Style.Gold, port ? 18f : 14f, 2f);
                var press = UiFoundation.GetOrAdd<HallCzPress>(save.gameObject);
                press.Plate = plate;
                press.Press = h.SavePress;
                // the stone plate and its press shot go dark; HallTick still drives them (SetA) and scales the button
                HallCzOff(h.SaveFace);
                HallCzOff(h.SavePress);
                var lab = save.Find("Label");
                if (lab != null && lab.TryGetComponent(out Text t))
                    HallCzInk(t, CosmosPaint.CapsuleSize(port), 1.6f);
            }
        }

        /// <summary>The placeholder strip: a glass strip, the same words in the caption face, its ◇ drawn (no face here has
        /// U+25C7: the menu's strip does the same, MenuV6Stage.BuildPlaceholder).</summary>
        static void HallCzPlaceholder(State st)
        {
            var hall = st.Hall.Hall;
            var body = hall.BodyWell;
            var strip = body != null ? body.Find("Placeholder") : null;
            if (strip == null) return;
            // q9o4: the strip's glass and gold rim without the slates' inner hairline (its 11 px caps sat 2 px off two
            // hairlines in a 21 px strip and read cramped)
            var plate = HallCzStripPlateOn(strip);
            HallCzOff(strip);
            // q9o3: landscape's strip starts 2 px under the thumb band's capsules, its top rim one doubled line with their
            // bottom rims: its plate's top comes down to leave a clear gap, the words and the mark centred in it again;
            // q9o4: that cost the strip 6 px of height: its plate's bottom goes down toward the stage's edge to win it back
            // (24 px, 6 px kept clear of the edge), the 8 px gap above unchanged
            var drop = HallCzClearBelow(st, strip, 8f, 20f);
            var grow = HallCzGrowBelow(st, strip, drop, 24f, 6f);
            if (plate != null)
            {
                plate.rectTransform.offsetMax = new Vector2(plate.rectTransform.offsetMax.x, -drop);
                plate.rectTransform.offsetMin = new Vector2(plate.rectTransform.offsetMin.x, -grow);
            }

            var tt = body.Find("PlaceholderText");
            if (tt == null || !tt.TryGetComponent(out Text t)) return;
            var ph = st.Hall.Spec.D("ph5");
            var r = RJ.R(ph, "rect");
            var lines = RJ.L(ph, "lines");
            var lr = lines != null && lines.Count > 0 ? DeckHallSpec.RectOf(lines[0]) : r;
            var size = Mathf.Max(10, t.fontSize);
            t.text = (t.text ?? "").TrimStart('◇', ' ');
            // landscape: the 60 caps sit in a ~420 px column, and Marcellus SC is wider than the stone's Cairo: light tracking
            // keeps the line at the stone's 11 px (measured: 376 px at .4, 424 px at 1.2); portrait has the room for 1.2
            var track = st.Hall.Spec.Land ? .4f : 1.2f;
            HallCzCaption(t, size, new Color(HallCzQuiet.r, HallCzQuiet.g, HallCzQuiet.b, .8f), track);
            var dsz = Mathf.Round(size * .8f);
            lr.y += (drop + grow) * .5f;
            var dia = new Rect(lr.x, lr.center.y - dsz * .5f, dsz, dsz);
            var tr = new Rect(dia.xMax + 6f, lr.y, Mathf.Max(20f, r.xMax - dia.xMax - 12f), lr.height);
            MenuV6Layout.Place(t.rectTransform, tr, hall.StageRect);
            AnimeFit.Attach(t, size, Mathf.Max(10, Mathf.RoundToInt(size * .7f)));
            if (strip.Find("HallCz_Mark") != null || !(strip is RectTransform sr)) return;
            var mark = new GameObject("HallCz_Mark", typeof(RectTransform), typeof(HollowDiamond)).GetComponent<HollowDiamond>();
            mark.transform.SetParent(sr, false);
            mark.color = t.color;
            mark.raycastTarget = false;
            mark.Stroke = Mathf.Max(1f, size / 11f);
            MenuV6Layout.Place(mark.rectTransform, dia, r);
        }

        /// <summary>How far <paramref name="strip"/>'s top must come down (stage px) to stand <paramref name="gap"/> px clear of the
        /// lowest thumb-band button above it that it runs under (0 when it already does), keeping it at least
        /// <paramref name="minHeight"/> tall. Read from the stage rects the band was placed at (BodyWell children, before the
        /// portrait SafeArea wraps them).</summary>
        static float HallCzClearBelow(State st, Transform strip, float gap, float minHeight)
        {
            var hall = st.Hall.Hall;
            var body = hall.BodyWell;
            if (body == null || !(strip is RectTransform srt)) return 0f;
            var s = HallCzStageOf(srt, hall.StageRect);
            var above = float.NegativeInfinity;
            for (var i = 0; i < body.childCount; i++)
            {
                var k = body.GetChild(i);
                if (k == strip || !(k is RectTransform kr) || !k.gameObject.activeSelf) continue;
                if (!k.name.StartsWith("Tb_", StringComparison.Ordinal) && k.name != "Save") continue;
                var b = HallCzStageOf(kr, hall.StageRect);
                if (b.xMax <= s.xMin || b.xMin >= s.xMax || b.yMax > s.y + 1f) continue;
                above = Mathf.Max(above, b.yMax);
            }

            if (float.IsNegativeInfinity(above)) return 0f;
            var need = gap - (s.y - above);
            return need <= 0f ? 0f : Mathf.Min(need, Mathf.Max(0f, s.height - minHeight));
        }

        /// <summary>q9o4: how far <paramref name="strip"/>'s plate may reach below the strip (stage px) to stand
        /// <paramref name="height"/> tall again after its top came down by <paramref name="drop"/>, keeping
        /// <paramref name="margin"/> px clear of the stage's bottom edge (0 when it is tall enough already).</summary>
        static float HallCzGrowBelow(State st, Transform strip, float drop, float height, float margin)
        {
            var hall = st.Hall.Hall;
            if (!(strip is RectTransform srt)) return 0f;
            var s = HallCzStageOf(srt, hall.StageRect);
            var want = height - (s.height - drop);
            if (want <= 0f) return 0f;
            return Mathf.Clamp(want, 0f, Mathf.Max(0f, hall.StageRect.yMax - margin - s.yMax));
        }

        /// <summary>q9o4: the placeholder strip's plate (<see cref="HallCzStripPlate"/>), a first child stretched over the strip
        /// (no raycast, out of layout); a re-call returns the same plate.</summary>
        static HallCzStripPlate HallCzStripPlateOn(Transform strip)
        {
            var t = strip.Find("HallCz_Strip");
            if (t != null && t.TryGetComponent(out HallCzStripPlate had)) return had;
            var go = new GameObject("HallCz_Strip", typeof(RectTransform), typeof(CanvasRenderer), typeof(HallCzStripPlate),
                typeof(LayoutElement));
            go.transform.SetParent(strip, false);
            go.transform.SetAsFirstSibling();
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var p = go.GetComponent<HallCzStripPlate>();
            p.raycastTarget = false;
            HallCzStretch(p.rectTransform, 0f);
            return p;
        }

        // ------------------------------------------------------------------ the editor (BuildHallEditor, every rebuild)

        /// <summary>
        /// P5: the rebuilt editor's chrome: the glass slates behind the altar and the grid (the stone L-brackets the legacy
        /// painters leave on the trays and the grid panel hidden), the cartouche, the tabs, the shape strip, the shared row's
        /// titles, the search band, the chips, COLLECTION and the count line. Runs after FillCardGrids, so the counts and
        /// lines already hold their words.
        /// </summary>
        static void HallCzEditor(RectTransform phase, State st)
        {
            if (!HallCzOn(st) || phase == null) return;
            try { HallCzSlabs(phase, st); }
            catch (Exception ex) { HallCzWarn("slabs", ex); }

            try { HallCzCartouche(phase, st); }
            catch (Exception ex) { HallCzWarn("cartouche", ex); }

            try { HallCzTabs(st); }
            catch (Exception ex) { HallCzWarn("tabs", ex); }

            try { HallCzShape(phase, st); }
            catch (Exception ex) { HallCzWarn("shape strip", ex); }

            try { HallCzSearch(phase, st); }
            catch (Exception ex) { HallCzWarn("search band", ex); }

            try { HallCzCollection(phase, st); }
            catch (Exception ex) { HallCzWarn("collection", ex); }

            HallCzChips(st);
            HallCzTabState(st);
        }

        /// <summary>The altar (MAIN 10 × 4 with the shape strip in its head, and the EXTRA / SIDE row) and the House of Life
        /// (the grid, with COLLECTION) on chamfered glass slates at their own rects: the stone room that carried the slab, the
        /// wells and the niches is not drawn in the universe.</summary>
        static void HallCzSlabs(RectTransform phase, State st)
        {
            var h = st.Hall;
            var spec = h.Spec;
            var stage = h.Hall.StageRect;
            var srch = spec.El("srch");
            // the House of Life's rect first (the altar keeps a gap from it), the slates made altar first as before
            var panel = st.PoolScroll != null ? st.PoolScroll.transform as RectTransform : null;
            var house = Rect.zero;
            var g = Rect.zero;
            if (panel != null)
            {
                g = HallCzStageOf(panel, stage);
                var hol = spec.El("hol");
                var act = spec.El("act");
                var top = g.yMin;
                if (hol.height > 0f) top = Mathf.Min(top, hol.y - 10f);
                if (act.height > 0f && act.yMax < g.yMin) top = Mathf.Max(top, act.yMax + 4f);
                house = Rect.MinMaxRect(g.xMin, top, g.xMax, g.yMax);
            }

            var board = phase.Find("ConstructionBoard") as RectTransform;
            if (board != null)
            {
                var b = HallCzStageOf(board, stage);
                var r = Rect.MinMaxRect(b.xMin - 12f, b.yMin - 14f, b.xMax + 12f, b.yMax + 14f);
                // portrait: the search band starts right under the shared row
                if (srch.width > 0f && srch.y > b.yMin && srch.xMin < r.xMax && srch.xMax > r.xMin)
                    r.yMax = Mathf.Min(r.yMax, srch.y - 4f);
                // q9o3: side by side (landscape) the altar's right rim ran 6 px from the House's left rim, one doubled gold line
                // 460 px long: the altar's outset on that side gives way to a clear gap (its slots still end 13 px inside it)
                if (house.width > 0f && house.yMin < r.yMax && house.yMax > r.yMin && house.center.x > r.center.x)
                    r.xMax = Mathf.Min(r.xMax, house.xMin - HallCzSlabGap);
                HallCzSlab(phase, "HallCz_Altar", r, stage);
            }

            if (panel != null)
            {
                HallCzSlab(phase, "HallCz_House", house, stage);
                HallCzPoolInset(st.PoolScroll.viewport, spec, g);
            }

            // the trays' and the grid panel's leftover L-brackets (their faces are already clear), and the 1 % white hit fills of
            // the scroll wells, which read as grey films over the glass in the linear colour space (CosmosHitArea draws them
            // clear; they keep their quads and their raycasts)
            foreach (var t in new Transform[] { st.MainTray, st.ExtraTray, st.SideTray, panel })
                HallCzHideTicks(t);
            foreach (var slots in new Transform[] { st.MainSlots, st.ExtraSlots, st.SideSlots })
                if (slots != null && slots.parent != null && slots.parent.TryGetComponent(out Image _))
                    UiFoundation.GetOrAdd<CosmosHitArea>(slots.parent.gameObject);
            var vp = st.PoolScroll != null ? st.PoolScroll.viewport : null;
            if (vp != null && vp.TryGetComponent(out Image _)) UiFoundation.GetOrAdd<CosmosHitArea>(vp.gameObject);
            var watch = UiFoundation.GetOrAdd<HallCzWatch>(phase.gameObject);
            watch.St = st;
        }

        /// <summary>
        /// q9o3: the pool's square mask ended on the House slab's bottom edge, so the tiles of the row below the cut showed in
        /// its corner cuts (portrait: the bottom row's art past both chamfers) and, in landscape, the next row's badges and frame
        /// tops sat on the bottom rim, their figures cut in half. The viewport's bottom now ends far enough above the slab's edge
        /// that the tiles' leftmost part (the own badge, 10 px in from the mask's side) clears the corner cut: 18 px, which in
        /// landscape also falls between the second row's names and the third row's badges at rest. The viewport's bottom only
        /// (the content hangs from its top: the scroll and the rows stay where they were; the scroll range grows by the inset).
        /// </summary>
        static void HallCzPoolInset(RectTransform vp, DeckHallSpec spec, Rect panel)
        {
            if (vp == null || panel.width <= 0f) return;
            var v = HallCzStageOf(vp, panel);
            var g0 = spec.Grid.Count > 0 ? spec.Grid[0] : new Rect(944, 476, 132, 192);
            var own = spec.ChromeEl("cc_own");
            var left = g0.x - v.xMin + (own.width > 0f ? Mathf.Min(0f, own.x - g0.x) : 0f);
            var inset = Mathf.Max(0f, HallCzSlabChamfer - Mathf.Max(0f, left)) + 2f;
            if (inset >= v.height * .25f) return;
            vp.offsetMin = new Vector2(vp.offsetMin.x, inset);
        }

        /// <summary>The deck name's cartouche: a glass plate with the cartouche's gold tie kept at its end, the name in the display
        /// face (cream, fitted), the ▾ caret drawn in gold. Rename / switch / hold stay on NameHit and Caret.</summary>
        static void HallCzCartouche(RectTransform phase, State st)
        {
            var h = st.Hall;
            var spec = h.Spec;
            var host = phase.Find("DeckSwitcher") as RectTransform;
            if (host == null) return;
            var cart = spec.El("cart");
            HallCzPlate(host, "HallCz_Plate", CosmosPlate.Style.Glass, 14f, 2f);
            HallCzOff(host.Find("Plate"));
            if (host.Find("HallCz_Tie") == null)
            {
                // the cartouche's tie (the shot's gold bar after the oval) as a gold rule just past the plate
                var rim = CosmosPaint.Rim;
                var tie = HallCzImage(host, "HallCz_Tie", UiFoundation.WhiteSprite(), new Color(rim.r, rim.g, rim.b, .85f));
                MenuV6Layout.Place(tie.rectTransform, new Rect(cart.xMax + 5f, cart.y + cart.height * .16f, 3f, cart.height * .68f), cart);
            }

            var nameT = host.Find("NameHit/Name");
            if (nameT != null && nameT.TryGetComponent(out Text name))
            {
                var slot = spec.Text("rest", null, "span.cart");
                var size = Mathf.RoundToInt(slot != null ? slot.Size : name.fontSize);
                // a deck name is the player's own: a glyph the display face lacks ("·", "—") keeps the name in the caption face
                // (decided from the kit's glyph table: Font.HasCharacter on a dynamic font also answers for the OS fallback)
                // and the clone's display face (slanted Barlow Condensed 700) draws all of them
                var disp = AnimeType.Display(out var local);
                if (disp != null && (!local || (name.text ?? "").IndexOfAny(HallCzNoDisplay) < 0))
                    HallCzWord(name, size, AnimeType.Cream, .8f, 2f, upper: false);
                else
                {
                    HallCzCaption(name, size, AnimeType.Cream, .6f);
                    CzKit.FigureFace(name);
                    AnimeFit.Attach(name, size, Mathf.RoundToInt(size * .6f));
                }
            }

            var caret = host.Find("Caret");
            if (caret != null && caret.Find("HallCz_Caret") == null)
            {
                var glyph = caret.Find("Glyph") as RectTransform;
                var at = Vector2.zero;
                if (glyph != null)
                {
                    var cr = ((RectTransform)caret).rect;
                    // the glyph's centre in the caret hit's own space (both are anchor-placed, pivot centre)
                    at = new Vector2((glyph.anchorMin.x + glyph.anchorMax.x) * .5f * cr.width - cr.width * .5f,
                        (glyph.anchorMin.y + glyph.anchorMax.y) * .5f * cr.height - cr.height * .5f);
                }

                var len = spec.Land ? 9f : 10.5f;
                HallCzChevron(caret, "HallCz_Caret", at, len, len * .28f, 90f, AnimeType.WarmGold);
                HallCzOff(glyph);
            }
        }

        /// <summary>The tabs: words in the display face (cream on, muted off), counts in Barlow figures, the active underline a
        /// gold rule. The tab rects stay (the P6 gap test); each count follows its word's new width.</summary>
        static void HallCzTabs(State st)
        {
            var h = st.Hall;
            var port = !h.Spec.Land;
            var onSlot = h.Spec.Text("rest", null, "div.tabs", "span.on");
            var size = Mathf.RoundToInt((onSlot != null ? onSlot.Size : port ? 24f : 19f) * 1.12f);
            var track = port ? 1.6f : 1.2f;
            var words = new List<Text>();
            var widths = new List<float>();
            for (var i = 0; i < h.Tabs.Count; i++)
            {
                var (t, _) = h.Tabs[i];
                if (t == null) continue;
                HallCzWord(t, size, HallCzDead, track, 2f);
                var num = i < h.TabCounts.Count ? h.TabCounts[i] : null;
                var r = i < h.TabRects.Count ? h.TabRects[i] : Rect.zero;
                var wr = HallCzStageOf(t.rectTransform, r);
                var room = wr.width;
                if (num != null && r.width > 0f)
                {
                    HallCzFigures(num, num.color, -1f, 1.4f, false);
                    // q9o2: the word, the gap and the count inside the tab's own rect, as the page has them (the display face
                    // is wider: "EXTRA 0" ran into SIDE). Room for two digits (a count changes without a rebuild), which may
                    // reach a third of the way into the gap before the next tab
                    var next = i + 1 < h.TabRects.Count ? h.TabRects[i + 1].x - r.xMax : 0f;
                    var countW = Mathf.Max(num.preferredWidth, num.fontSize * .9f);
                    room = Mathf.Min(room, r.xMax + Mathf.Max(0f, next * .35f) - wr.x - 6f - countW - size * .12f);
                }

                if (r.width <= 0f) continue;   // no page rect: the word keeps its own fit
                words.Add(t);
                widths.Add(room);
            }

            // one size along the row (TOME and TRADE fit their own rects), then each count right after its word
            HallCzShare(words, widths, size, track);
            for (var i = 0; i < h.Tabs.Count; i++)
            {
                var (t, _) = h.Tabs[i];
                var num = i < h.TabCounts.Count ? h.TabCounts[i] : null;
                if (t == null || num == null || i >= h.TabRects.Count) continue;
                var r = h.TabRects[i];
                var wr = HallCzStageOf(t.rectTransform, r);
                var nr = HallCzStageOf(num.rectTransform, r);
                var w = HallCzLineWidth(t) + t.fontSize * .12f;
                MenuV6Layout.Place(num.rectTransform, new Rect(wr.x + w + 6f, nr.y, nr.width, nr.height), r);
            }

            if (h.TabOn != null && h.TabOn.transform.Find("HallCz_Rule") == null)
            {
                var rule = HallCzImage(h.TabOn.transform, "HallCz_Rule", UiFoundation.WhiteSprite(), CosmosPaint.RimLit);
                var rt = rule.rectTransform;
                rt.anchorMin = new Vector2(0f, .5f);
                rt.anchorMax = new Vector2(1f, .5f);
                rt.sizeDelta = new Vector2(-3f, 3f);
                rt.anchoredPosition = Vector2.zero;
                h.TabOn.enabled = false;   // HallTabState keeps placing it under the active tab: the rule rides along
            }
        }

        /// <summary>P5: after HallTabState (a section, a count or a rebuild changed): the tab words cream on / muted off, the
        /// counts warm gold on / quiet off, the shared row's titles quiet cream (carnelian over their caps). Not per frame.</summary>
        static void HallCzTabState(State st)
        {
            if (!HallCzOn(st)) return;
            try
            {
                var h = st.Hall;
                for (var i = 0; i < h.Tabs.Count; i++)
                {
                    var (t, section) = h.Tabs[i];
                    var active = section >= 0 && (int)st.Section == section;
                    if (t != null) t.color = active ? AnimeType.Cream : HallCzDead;
                    var num = i < h.TabCounts.Count ? h.TabCounts[i] : null;
                    if (num != null) num.color = active ? AnimeType.WarmGold : HallCzQuiet;
                }

                HallCzRuleReach(st);

                foreach (var lab in new[] { st.ExtraCountLab, st.SideCountLab })
                {
                    if (lab == null) continue;
                    if (HallCzNear(lab.color, HallDangerInk)) lab.color = CosmosPaint.Carnelian;
                    else if (HallCzNear(lab.color, HallLabelInk)) lab.color = HallCzQuiet;
                }
            }
            catch (Exception ex) { HallCzWarn("tab state", ex); }
        }

        /// <summary>q9o2: the active tab's gold rule (HallCz_Rule, inset 1.5 px in TabOn, which HallTabState has just placed) runs
        /// on to its count's end when the count reaches past the tab: HallCzTabs lets a count into the gap before the next tab,
        /// so a two-digit count (EXTRA 15) would hang past the rule. Back to its 1.5 px inset otherwise. Every HallTabState
        /// call re-measures, so a count that grows or shrinks stays covered.</summary>
        static void HallCzRuleReach(State st)
        {
            var h = st.Hall;
            var rule = h?.TabOn != null ? h.TabOn.transform.Find("HallCz_Rule") as RectTransform : null;
            if (rule == null) return;
            var reach = -1.5f;
            for (var i = 0; i < h.Tabs.Count && i < h.TabRects.Count; i++)
            {
                var (_, section) = h.Tabs[i];
                if (section < 0 || (int)st.Section != section) continue;
                var num = i < h.TabCounts.Count ? h.TabCounts[i] : null;
                if (num == null || string.IsNullOrEmpty(num.text)) break;
                var on = HallCzStageOf(h.TabOn.rectTransform, h.Hall.StageRect);
                // the count is left-aligned in its box (HallCzTabs placed the box after its word); + its 1.4 px ink keyline
                var end = HallCzStageOf(num.rectTransform, h.TabRects[i]).x + HallCzLineWidth(num) + 1.4f;
                if (on.width > 0f) reach = Mathf.Max(-1.5f, end - on.xMax);
                break;
            }

            if (!Mathf.Approximately(rule.offsetMax.x, reach)) rule.offsetMax = new Vector2(reach, rule.offsetMax.y);
        }

        /// <summary>The shape strip: MONSTER n · SPELL n · TRAP n in the caption face with display figures, the three colour keys
        /// as small chamfered marks in their own card-frame hues, the level curve's bars as gold plates; the shared row's
        /// "EXTRA n/15" titles in Barlow figures.</summary>
        static void HallCzShape(RectTransform phase, State st)
        {
            var h = st.Hall;
            var spec = h.Spec;
            var port = !spec.Land;
            foreach (var t in h.ShapeTexts)
            {
                if (t == null) continue;
                var size = Mathf.Max(11, t.fontSize);
                HallCzCaption(t, size, HallCzQuiet, port ? 2f : 1.5f, figures: true);
            }

            // q9o2: the keys are the page's own squares, drawn by their Image as the Stone draws them (a separate graphic
            // sampling the shot drew nothing in the capture), with the corners cut by a mesh effect
            var squares = new RectTransform[3];
            for (var i = 0; i < squares.Length; i++)
            {
                var sq = phase.Find("Shape" + i) as RectTransform;
                if (sq == null || !sq.TryGetComponent(out Image img)) continue;
                squares[i] = sq;
                UiFoundation.GetOrAdd<HallCzChamfer>(img.gameObject).Chamfer = 3f;
                img.SetVerticesDirty();
            }

            // the display face's figures are wider than the page's: each key follows the words before it at the page's gap
            var items = spec.ElList("shapeItems");
            var gap = 26f;
            if (items != null && items.Count >= 2)
            {
                var r0 = DeckHallSpec.RectOf(RJ.L(items[0], "r"));
                var r1 = DeckHallSpec.RectOf(RJ.L(items[1], "r"));
                if (r1.x > r0.xMax) gap = r1.x - r0.xMax;
            }

            if (h.ShapeTexts.Count >= 3)
                UiFoundation.GetOrAdd<HallCzShapeFlow>(phase.gameObject)
                    .Init(squares, new[] { h.ShapeTexts[0], h.ShapeTexts[1], h.ShapeTexts[2] }, h.Hall.StageRect, gap);

            foreach (var bar in h.CurveBars)
            {
                if (bar == null || bar.transform.Find("HallCz_Plate") != null) continue;
                var p = HallCzPlate(bar.transform, "HallCz_Plate", CosmosPlate.Style.Gold, 2f, .8f);
                p.Lit = true;   // a lit gold bar: the dark gold rim would swallow a 9 px bar
                HallCzOnElement(p.rectTransform, spec, "curve_bar");
                bar.enabled = false;
            }

            foreach (var lab in new[] { st.ExtraCountLab, st.SideCountLab })
            {
                if (lab == null) continue;
                // q9o2: Barlow figures ("EXTRA 0/15" always holds digits; FigureFace gave this wrapped Text Cairo), the size
                // the caption had, so "0/15" ends well short of the first slot
                var was = lab.color;
                lab.fontSize = Mathf.Max(11, lab.fontSize);
                HallCzFigures(lab, was, port ? 2.4f : 2f, 1.2f, false);
            }
        }

        /// <summary>The search band: a glass plate lit while the field has focus (the srch_focus shot's job), the Thoth ibis
        /// kept, the placeholder in the caption face, the typed query in its mixed-case Marcellus (no mesh effects, figures in
        /// Barlow so the caret keeps its glyphs), the NAME / TEXT scope a glass pill with a gold segment under the active word, FILTER /
        /// SORT (landscape) glass capsules with FILTER's count on a gold badge.</summary>
        static void HallCzSearch(RectTransform phase, State st)
        {
            var h = st.Hall;
            var spec = h.Spec;
            var stage = h.Hall.StageRect;
            var port = !spec.Land;
            var srch = spec.El("srch");
            if (srch.width > 0f && phase.Find("HallCz_Search") == null)
            {
                // where the stone plate sat (else under the ibis and the field: never over the words)
                var under = h.SearchPlate != null ? h.SearchPlate.transform : phase.Find("Ibis");
                if (under == null) under = phase.Find("Search");
                var at = under != null ? under.GetSiblingIndex() : -1;
                var plate = HallCzPlateAt(phase, "HallCz_Search", srch, stage, CosmosPlate.Style.Glass, port ? 16f : 14f, 2f, at);
                HallCzOff(h.SearchPlate);
                HallCzOff(h.SearchFocus);
                var focus = plate.gameObject.AddComponent<HallCzFocus>();
                focus.Field = h.Field;
                focus.Plate = plate;
                focus.Typed = h.Field != null ? h.Field.textComponent : null;
                focus.Shown = h.Mirror;
                focus.Words = HallCzTypedFace();
                focus.Figures = TextFx.FontFor("Barlow Condensed", 600, out _);
            }

            if (h.Field != null)
            {
                // the field's own (invisible) glyphs and the mirror over them share one face and no mesh effect, so the caret
                // lands on the shown letters
                foreach (var t in new[] { h.Field.textComponent, h.Mirror })
                {
                    if (t == null) continue;
                    HallCzBare(t);
                    t.font = HallCzTypedFace();
                    t.fontStyle = FontStyle.Normal;
                }

                if (h.Mirror != null) h.Mirror.color = AnimeType.SubCream;
                if (h.Field.placeholder is Text ph)
                    HallCzCaption(ph, Mathf.Max(12, ph.fontSize), new Color(HallCzQuiet.r, HallCzQuiet.g, HallCzQuiet.b, .7f), .6f);
                h.Field.caretColor = AnimeType.WarmGold;
                h.Field.ForceLabelUpdate();
            }

            // NAME | TEXT
            var scope = spec.El("scope");
            var scopePlate = phase.Find("ScopePlate");
            if (scope.width > 0f && scopePlate != null && phase.Find("HallCz_Scope") == null)
            {
                var nameSpec = spec.TextSpec("rest", "NAME", "span.scope");
                var textSpec = spec.TextSpec("rest", "TEXT", "span.scope");
                var on = RJ.R(h.Scope == 2 ? textSpec : nameSpec, "rect");
                HallCzPlateAt(phase, "HallCz_Scope", scope, stage, CosmosPlate.Style.Glass, port ? 12f : 10f, 2f,
                    scopePlate.GetSiblingIndex());
                var onImg = phase.Find("ScopeOn");
                if (on.width > 0f)
                {
                    var seg = new Rect(on.x + 4f, on.y + 5f, on.width - 8f, on.height - 10f);
                    HallCzPlateAt(phase, "HallCz_ScopeOn", seg, stage, CosmosPlate.Style.Gold, 8f, 1.4f,
                        onImg != null ? onImg.GetSiblingIndex() : -1);
                }

                HallCzOff(scopePlate);
                HallCzOff(onImg);
                var slot = DeckHallSpec.Slot(nameSpec);
                var size = Mathf.RoundToInt((slot != null ? slot.Size : port ? 17f : 14f) * 1.15f);
                var words = new List<Text>();
                var widths = new List<float>();
                foreach (var (node, which) in new[] { ("ScopeName", 1), ("ScopeText", 2) })
                {
                    var tt = phase.Find(node);
                    if (tt == null || !tt.TryGetComponent(out Text t)) continue;
                    // q9o2: each word's box inside the gold segment (4 px in, chamfer 8) and the pill's rim and inner line
                    HallCzPad(t, port ? 10f : 8f, port ? 10f : 8f);
                    if (which == h.Scope) HallCzInk(t, size, 1f);
                    else HallCzWord(t, size, HallCzQuiet, 1f, 1.6f);
                    words.Add(t);
                    widths.Add(HallCzStageOf(t.rectTransform, stage).width);
                }

                HallCzShare(words, widths, size, 1f);
            }

            // FILTER / SORT on the band (landscape only: the portrait page keeps them in the thumb band)
            foreach (var own in new[] { "Band_FILTER", "Band_SORT" })
            {
                var b = phase.Find(own);
                if (b == null) continue;
                HallCzCapsule(b, 12f, false);
                var lab = b.Find("Label");
                var bs = spec.Text("rest", "SORT", "div.srch", "span.fbtn");
                if (lab != null && lab.TryGetComponent(out Text t))
                    HallCzWord(t, Mathf.RoundToInt((bs != null ? bs.Size : 15f) * 1.2f), AnimeType.Cream, 1.2f, 2f);
                var badge = b.Find("Badge");
                if (badge != null) HallCzGoldBadge(badge, 13);
            }
        }

        /// <summary>COLLECTION as a gold caption cap with a short gold rule, its "· n cards" and the match line in Barlow
        /// figures (both hold a "·" and digits: the display face has no dot, the caption face draws 1 / 0 as I / O).</summary>
        static void HallCzCollection(RectTransform phase, State st)
        {
            var h = st.Hall;
            var stage = h.Hall.StageRect;
            var port = !h.Spec.Land;
            var head = phase.Find("CollectionHead");
            if (head != null && head.TryGetComponent(out Text ht))
            {
                var track = port ? 3.6f : 3f;
                HallCzCaption(ht, port ? 23 : 18, CosmosLetters.CapGold, track);
                var hr = HallCzStageOf(ht.rectTransform, stage);
                var w = ht.preferredWidth + track * (ht.text ?? "").Length;
                if (phase.Find("HallCz_HeadRule") == null)
                {
                    var rim = CosmosPaint.Rim;
                    var rule = HallCzImage(phase, "HallCz_HeadRule", UiFoundation.WhiteSprite(), new Color(rim.r, rim.g, rim.b, .75f));
                    MenuV6Layout.Place(rule.rectTransform, new Rect(hr.x, hr.yMax - 1f, Mathf.Max(60f, w - track), 2f), stage);
                    rule.transform.SetSiblingIndex(head.GetSiblingIndex() + 1);
                }

                if (h.CollectionCount != null)
                {
                    HallCzFigures(h.CollectionCount, HallCzQuiet, 1f, 1f, false);
                    var cr = HallCzStageOf(h.CollectionCount.rectTransform, stage);
                    MenuV6Layout.Place(h.CollectionCount.rectTransform, new Rect(hr.x + w + 10f, cr.y, cr.width, cr.height), stage);
                }
            }
            else if (h.CollectionCount != null) HallCzFigures(h.CollectionCount, HallCzQuiet, 1f, 1f, false);

            if (h.MatchCount != null) HallCzFigures(h.MatchCount, AnimeType.Cream, -1f, 1.4f, false);
            if (h.MatchRest != null) HallCzFigures(h.MatchRest, HallCzQuiet, -1f, 1f, false);
        }

        // ------------------------------------------------------------------ the chips (rebuilt on every query)

        /// <summary>P5: the quick chips (glass; gold with ink words when on, instead of the teal shot), the active chips (glass; EXCLUDE in the
        /// danger look; their ✕ drawn) and CLEAR ALL as real words (its shot has the words baked in). Called after the editor
        /// builds them and after every HallRefreshChips.</summary>
        static void HallCzChips(State st)
        {
            if (!HallCzOn(st)) return;
            try
            {
                var h = st.Hall;
                var spec = h.Spec;
                var port = !spec.Land;
                if (h.ChipsRow != null)
                {
                    var slot = spec.Text("rest", "MONSTER", "div.chips");
                    var size = Mathf.RoundToInt((slot != null ? slot.Size : port ? 19f : 15f) * 1.2f);
                    var chamfer = port ? 12f : 10f;
                    var stage = h.Hall.StageRect;
                    var words = new List<Text>();
                    var widths = new List<float>();
                    for (var i = 0; i < h.ChipsRow.childCount; i++)
                    {
                        var b = h.ChipsRow.GetChild(i);
                        if (!b.name.StartsWith("Chip_", StringComparison.Ordinal)) continue;
                        var idx = Array.FindIndex(HallChipMap, m => "Chip_" + m.lab == b.name);
                        var on = idx >= 0 && ChipOn(st, idx);
                        // q9o2: a chip that is on is a gold plate with ink words (the scope's segment, the kit's chips): a lit
                        // glass chip read the same as its neighbours and as a hovered one
                        HallCzCapsule(b, chamfer, on, goldOn: true);
                        var lab = b.Find("Label");
                        if (lab == null || !lab.TryGetComponent(out Text t)) continue;
                        // the word's box inside the rims and the inner line (the page's box is the whole chip): the keyline
                        // and the slant reach ~4 px past it, the inner line sits 6 px in
                        HallCzPad(t, chamfer + 1f, chamfer + 1f);
                        if (on) HallCzInk(t, size, 1f);
                        else HallCzWord(t, size, HallCzQuiet, 1f, 1.8f);
                        words.Add(t);
                        widths.Add(HallCzStageOf(t.rectTransform, HallCzStageOf(b as RectTransform, stage)).width);
                    }

                    HallCzShare(words, widths, size, 1f);   // one size along the row
                }

                if (h.ActiveRow == null) return;
                var exSprite = spec.ChromeSprite("ac_ex");
                var acSlot = spec.Text("rest", "ERA", "div.act", "span.ac");
                var acSize = Mathf.RoundToInt(acSlot != null ? acSlot.Size : port ? 19f : 15f);
                for (var i = 0; i < h.ActiveRow.childCount; i++)
                {
                    var b = h.ActiveRow.GetChild(i);
                    if (b.name == "ClearAll")
                    {
                        HallCzClearAll(b, st);
                        continue;
                    }

                    if (!b.name.StartsWith("Active_", StringComparison.Ordinal)) continue;
                    var plateT = b.Find("Plate");
                    var lab = b.Find("Label");
                    var t = lab != null ? lab.GetComponent<Text>() : null;
                    var exclude = plateT != null && plateT.TryGetComponent(out Image pi) && exSprite != null && pi.sprite == exSprite ||
                                  t != null && (t.text ?? "").StartsWith("EXCLUDE ", StringComparison.Ordinal);
                    var plate = HallCzPlate(b, "HallCz_Plate", exclude ? CosmosPlate.Style.Danger : CosmosPlate.Style.Glass, port ? 12f : 10f, 1.6f);
                    var hover = UiFoundation.GetOrAdd<CosmosPlateHover>(b.gameObject);
                    hover.Plate = plate;
                    hover.Rest(false);
                    HallCzOff(plateT);
                    var ink = exclude ? HallCzDangerInk : AnimeType.WarmGold;
                    if (t != null)
                    {
                        HallCzCaption(t, acSize, ink, 1.2f);
                        CzKit.FigureFace(t);
                        // q9o3: a chip holding the player's own lower case (EXCLUDE's typed term, an archetype's name) in
                        // the caption face's mixed-case Marcellus, as the field shows it: Marcellus SC set "a-assault" as
                        // A-ASSAULT. Its capitals are the caption face's own; digits keep the figures face FigureFace gave.
                        if (HallCzHasLower(t.text) && !HallCzHasDigit(t.text)) t.font = HallCzTypedFace();
                        AnimeFit.Attach(t, acSize, Mathf.RoundToInt(acSize * .7f));
                    }

                    var x = b.Find("X");
                    if (x != null && x.Find("HallCz_X") == null)
                    {
                        var xr = ((RectTransform)x).rect;
                        var len = Mathf.Max(8f, Mathf.Min(xr.width, xr.height) * 1.25f);
                        HallCzCross(x, "HallCz_X", len, port ? 2.2f : 1.8f, 45f, exclude ? HallCzDangerInk : AnimeType.Cream);
                        HallCzOff(x);
                    }
                }
            }
            catch (Exception ex) { HallCzWarn("chips", ex); }
        }

        /// <summary>CLEAR ALL: the same words as a Text (caption face, warm gold, the shot's underline as a thin gold rule).</summary>
        static void HallCzClearAll(Transform b, State st)
        {
            if (b.Find("Label") != null) return;
            var slot = st.Hall.Spec.Text("rest", "CLEAR ALL", "span.clr");
            var size = Mathf.RoundToInt(slot != null ? slot.Size : st.Hall.Spec.Land ? 14f : 18f);
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(b, false);
            var t = go.GetComponent<Text>();
            HallCzStretch(t.rectTransform, 0f);
            t.font = AnimeType.Caption(out _);
            t.fontSize = size;
            t.text = "CLEAR ALL";
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            HallCzCaption(t, size, AnimeType.WarmGold, 1.2f);
            AnimeFit.Attach(t, size, Mathf.RoundToInt(size * .7f));
            var rim = CosmosPaint.Rim;
            var rule = HallCzImage(b, "HallCz_Underline", UiFoundation.WhiteSprite(), new Color(rim.r, rim.g, rim.b, .6f));
            var rt = rule.rectTransform;
            rt.anchorMin = new Vector2(.1f, 0f);
            rt.anchorMax = new Vector2(.9f, 0f);
            rt.pivot = new Vector2(.5f, 0f);
            rt.sizeDelta = new Vector2(0f, 1.5f);
            rt.anchoredPosition = new Vector2(0f, 2f);
            HallCzOff(b.Find("Glyph"));   // the shot's baked words
        }

        // ------------------------------------------------------------------ the card tiles (HallDecorator)

        /// <summary>P5: a collection card's chrome after HallDecorator.Pool: no stone niche (the grid's slate is the House of
        /// Life), a thin gold rim for cc_frame, the own badge gold (glass for ×0), MAX lit glass, LIMIT gold, forbidden in the
        /// danger look under its hatch, the name in the caption face (Barlow when it holds a digit). The art "A", the pips,
        /// the veil, the taps and drags are the chip's own.</summary>
        static void HallCzPool(State st, Transform c)
        {
            if (!HallCzOn(st) || c == null) return;
            try
            {
                var spec = st.Hall.Spec;
                var niche = c.Find("Niche");
                if (niche != null) niche.gameObject.SetActive(false);
                for (var i = 0; i < c.childCount; i++)
                {
                    var k = c.GetChild(i);
                    switch (k.name)
                    {
                        case "cc_frame":
                            HallCzOnShot(k, "HallCz_Frame", CosmosPlate.Style.Glass, 6f, 1.2f, true, 1f, 2f);
                            break;
                        case "Own":
                        {
                            var n = k.Find("N");
                            var t = n != null ? n.GetComponent<Text>() : null;
                            var unowned = t != null && t.text == "×0";
                            // q9o3: the badge's bottom lifted clear of the printed name (it straddled the frame's top edge
                            // down into the name's first glyphs), before its plate reads its corner from the new height
                            var high = HallCzOwnLift(k, spec.GridCw, spec.GridCh);
                            HallCzBadge(k, unowned ? CosmosPlate.Style.Glass : CosmosPlate.Style.Gold, false);
                            // q9o2: the count in Barlow ink inside its badge (glass: quiet cream), the badge grown to the right
                            // for a long count; q9o3: grown to a third of the card at most (×10002 had reached 47 % of it),
                            // past that its figures shrink, and never taller than the lifted badge holds
                            if (t != null)
                            {
                                if (high > 0f) t.fontSize = Mathf.Min(t.fontSize, Mathf.Max(9, Mathf.FloorToInt((high - 5.5f) / .70f)));
                                HallCzBadgeNumber(k, t, unowned ? HallCzQuiet : AnimeType.Ink, unowned ? 1f : 0f, spec.Land ? 4f : 5f,
                                    spec.GridCw * .34f, spec.GridCw);
                                // Unity centres Barlow's 1.2 em line box (its baseline 1 em under the box's top, the figures
                                // .7 em tall): the figures sit .05 em low, which the shorter badge shows; lifted back
                                var lift = Mathf.Round(t.fontSize * .05f * 10f) / 10f;
                                t.rectTransform.offsetMin = new Vector2(0f, lift);
                                t.rectTransform.offsetMax = new Vector2(0f, lift);
                            }

                            break;
                        }
                        case "Badge":
                        {
                            var n = k.Find("T");
                            var t = n != null ? n.GetComponent<Text>() : null;
                            var limit = t != null && (t.text ?? "").StartsWith("LIMIT", StringComparison.Ordinal);
                            HallCzBadge(k, limit ? CosmosPlate.Style.Gold : CosmosPlate.Style.Glass, !limit);
                            if (t != null)
                            {
                                t.fontSize = Mathf.Max(t.fontSize, spec.Land ? 13 : 16);
                                // q9o2: MAX / LIMIT n inside its badge (it hangs off the card's top-right corner: never grown)
                                HallCzBadgeNumber(k, t, limit ? AnimeType.Ink : AnimeType.WarmGold, 0f, spec.Land ? 4f : 5f, 0f,
                                    spec.GridCw);
                            }

                            break;
                        }
                        case "Name":
                            if (k.TryGetComponent(out Text name)) HallCzCardName(st, c, name);
                            break;
                    }
                }

                var forb = c.Find("cc_forb");
                if (forb != null && c.Find("HallCz_Forb") == null)
                {
                    var p = HallCzPlate(c, "HallCz_Forb", CosmosPlate.Style.Danger, 6f, 1.6f, alpha: .55f, first: false);
                    p.transform.SetSiblingIndex(forb.GetSiblingIndex());   // the danger veil under the hatch: still struck
                }
            }
            catch (Exception ex) { HallCzWarn("collection card", ex); }
        }

        /// <summary>A card's name under its tile, fitted again in the caption face (the stone fitted and cut it in Cairo) by the
        /// stone's own rule (HallDecorator.Pool) but inside the tile (q9o4): the same name, shrunk toward the card's width less
        /// 4 px but never under 12 px, then ellipsized; a name over 23 characters keeps the page's .lg tracking. Unlike the
        /// stone, a long name may shrink below the .lg size in portrait (20 px there: Marcellus SC is wider than Cairo, and an
        /// ellipsis at 20 would cut names the stone showed whole). Size and tracking are set from the slot before every fit,
        /// so the fit never compounds.</summary>
        static void HallCzCardName(State st, Transform c, Text t)
        {
            var spec = st.Hall.Spec;
            var full = st.Db?.Get(HallCzIdOf(c))?.name;
            if (!string.IsNullOrEmpty(full)) t.text = full;
            var slot = spec.Text("rest", null, "div.cc", "span.nm");
            var lg = spec.Text("rest", null, "div.cc", "span.nm.lg");
            var size = Mathf.RoundToInt(slot != null ? slot.Size : t.fontSize);
            var track = (t.text ?? "").Length > 23 && lg != null ? lg.LetterSpacing : 0f;
            HallCzCaption(t, size, HallCzQuiet, track);
            CzKit.FigureFace(t);
            var w = spec.Grid.Count > 0 ? spec.Grid[0].width : spec.GridCw;
            // q9o4: the name stays inside its tile (the stone let it run 4-5 px past each side: in the last column it touched
            // the House of Life's chamfer hairline): fitted to the tile's width less the keyline's overhang and a pixel of air
            // each side, then cut (no dangling comma or dash before the ellipsis)
            var box = Mathf.Max(8f, w - 4f);
            TextFx.FitWidth(t, box, 12);
            while (HallCzLineWidth(t) > box && t.text.Length > 4)
                t.text = t.text.Substring(0, t.text.Length - 2).TrimEnd(' ', ',', '-') + "…";
        }

        /// <summary>The size a word fits <paramref name="width"/> at, fitted down from <paramref name="size"/> with
        /// <paramref name="tracking"/> (TextFx.FitWidth's measure); the word is put back as it was.</summary>
        static int HallCzFitSize(Text t, int size, float tracking, float width)
        {
            if (t == null) return size;
            var was = t.fontSize;
            var ls = t.GetComponent<LetterSpacingEffect>();
            var wasTrack = ls != null ? ls.Spacing : 0f;
            t.fontSize = size;
            if (ls != null) ls.Spacing = tracking;
            TextFx.FitWidth(t, Mathf.Max(1f, width), Mathf.Max(9, Mathf.RoundToInt(size * .6f)));
            var fit = t.fontSize;
            t.fontSize = was;
            if (ls != null) ls.Spacing = wasTrack;
            return fit;
        }

        /// <summary>A one-line Text's drawn width with its letter spacing (TextFx.FitWidth's own measure).</summary>
        static float HallCzLineWidth(Text t)
        {
            var ls = t.GetComponent<LetterSpacingEffect>();
            return t.preferredWidth + (ls != null ? ls.Spacing * (t.text ?? "").Length : 0f);
        }

        /// <summary>P5: the selection ring (cc_sel) as a lit gold-rimmed outline round the card (HallSelectRing still shows /
        /// hides the cc_sel node it rides on).</summary>
        static void HallCzRing(State st, Transform c)
        {
            if (!HallCzOn(st) || c == null) return;
            try
            {
                var p = HallCzOnShot(c.Find("cc_sel"), "HallCz_Ring", CosmosPlate.Style.Glass, 10f, 2.4f, true, 1f, 6f);
                if (p != null) p.Lit = true;
            }
            catch (Exception ex) { HallCzWarn("selection ring", ex); }
        }

        /// <summary>P5: an altar card (MAIN, or the shared row's) in a thin gold-rimmed outline instead of the stone ring.</summary>
        static void HallCzSlot(State st, Transform c, bool xrow)
        {
            if (!HallCzOn(st) || c == null) return;
            try { HallCzOnShot(c.Find(xrow ? "xrow_img" : "slot"), "HallCz_Frame", CosmosPlate.Style.Glass, 4f, 1.2f, true, 1f, 1.5f); }
            catch (Exception ex) { HallCzWarn("altar card", ex); }
        }

        /// <summary>P5: an empty altar slot as a faint glass outline (the dashed shots' job); the first empty MAIN slot's "+"
        /// drawn in gold. q9o3: the first empty slot of EXTRA and of SIDE too (DESIGN §3: an empty is a ring and a "+"; the
        /// shared row had rings only), its "+" at the row's .7 scale and quieter than MAIN's.</summary>
        static void HallCzGhost(State st, Transform c, bool plus, bool xrow)
        {
            if (!HallCzOn(st) || c == null) return;
            try
            {
                HallCzOnShot(c.Find(xrow ? "xrow_side" : "slot_empty"), "HallCz_Frame", CosmosPlate.Style.Glass, 5f, 1.2f, true, .5f, 0f);
                var quiet = !plus && xrow && HallCzFirstGhost(c);
                if ((!plus && !quiet) || c.Find("HallCz_Plus") != null) return;
                var land = st.Hall.Spec.Land;
                var k = quiet ? DeckBoardLayout.XRowScale : 1f;
                var rim = CosmosPaint.Rim;
                HallCzCross(c, "HallCz_Plus", (land ? 18f : 22f) * k, Mathf.Max(1.6f, (land ? 2.4f : 2.8f) * k),
                    0f, quiet ? new Color(rim.r, rim.g, rim.b, rim.a * .7f) : rim);
                HallCzOff(c.Find("Plus"));
            }
            catch (Exception ex) { HallCzWarn("empty slot", ex); }
        }

        /// <summary>No empty slot before this one in its pile (the first is where the next card goes).</summary>
        static bool HallCzFirstGhost(Transform c)
        {
            var p = c.parent;
            if (p == null) return true;
            var at = c.GetSiblingIndex();
            for (var i = 0; i < at; i++)
                if (p.GetChild(i).name == "Ghost")
                    return false;
            return true;
        }

        // ------------------------------------------------------------------ plates and drawn glyphs

        /// <summary>A CosmosPlate child stretched over <paramref name="host"/> (no raycast, out of layout); a re-call restyles
        /// the same plate. Chamfer and rim in stage px.</summary>
        static CosmosPlate HallCzPlate(Transform host, string name, CosmosPlate.Style look, float chamfer, float rim,
            bool rimOnly = false, float alpha = 1f, bool first = true)
        {
            if (host == null) return null;
            var t = host.Find(name);
            CosmosPlate p = null;
            if (t != null) t.TryGetComponent(out p);
            if (p == null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate), typeof(LayoutElement));
                go.transform.SetParent(host, false);
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                p = go.GetComponent<CosmosPlate>();
                p.raycastTarget = false;
                HallCzStretch(p.rectTransform, 0f);
                if (first) go.transform.SetAsFirstSibling();
            }

            p.Look = look;
            p.Chamfer = chamfer;
            p.RimPx = rim;
            p.RimOnly = rimOnly;
            p.color = new Color(1f, 1f, 1f, alpha);
            p.SetVerticesDirty();
            return p;
        }

        /// <summary>A CosmosPlate node at stage rect <paramref name="r"/> under <paramref name="parent"/> (covering
        /// <paramref name="parentRect"/>), at sibling <paramref name="sibling"/> (−1: last).</summary>
        static CosmosPlate HallCzPlateAt(Transform parent, string name, Rect r, Rect parentRect, CosmosPlate.Style look, float chamfer,
            float rim, int sibling)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
            go.transform.SetParent(parent, false);
            var p = go.GetComponent<CosmosPlate>();
            p.raycastTarget = false;
            p.Look = look;
            p.Chamfer = chamfer;
            p.RimPx = rim;
            MenuV6Layout.Place(p.rectTransform, r, parentRect);
            if (sibling >= 0 && sibling < parent.childCount) go.transform.SetSiblingIndex(sibling);
            return p;
        }

        /// <summary>A chamfered glass slate at a stage rect, behind everything the editor built.</summary>
        static void HallCzSlab(RectTransform phase, string name, Rect r, Rect stage)
        {
            if (r.width <= 0f || r.height <= 0f || phase.Find(name) != null) return;
            var p = HallCzPlateAt(phase, name, r, stage, CosmosPlate.Style.Glass, HallCzSlabChamfer, 2.2f, 0);
            p.transform.SetAsFirstSibling();
        }

        /// <summary>A capsule on a hall button: its stone "Plate" shot off, a glass (lit when on) plate under the words, lit
        /// under the pointer too; with <paramref name="goldOn"/> an "on" capsule is a gold plate instead (lit under the pointer).</summary>
        static void HallCzCapsule(Transform b, float chamfer, bool on, bool goldOn = false)
        {
            var gold = on && goldOn;
            var plate = HallCzPlate(b, "HallCz_Plate", gold ? CosmosPlate.Style.Gold : CosmosPlate.Style.Glass, chamfer, 2f);
            var hover = UiFoundation.GetOrAdd<CosmosPlateHover>(b.gameObject);
            hover.Plate = plate;
            hover.Rest(on && !gold);
            HallCzOff(b.Find("Plate"));
        }

        /// <summary>A badge pinned near a capsule's top edge moved down until it is <paramref name="want"/> stage px under that
        /// edge (clear of the rim and the inner line). Measured from the page's own rects, not the live layout: the band is
        /// dressed before its first layout pass. Call once per badge.</summary>
        static void HallCzBelowRim(DeckHallSpec spec, Transform button, Transform badge, float want)
        {
            if (!(badge is RectTransform b) || button.name.Length < 4) return;
            var el = RJ.R(spec.TextSpec("rest", button.name.Substring(3), "div.tbar", "span.tb"), "rect");
            if (el.height <= 0f) return;
            var gap = (1f - b.anchorMax.y) * el.height - b.offsetMax.y;   // the badge's top under the button's top
            var dy = want - gap;
            if (dy <= 0f) return;
            b.offsetMin -= new Vector2(0f, dy);
            b.offsetMax -= new Vector2(0f, dy);
        }

        /// <summary>A small count badge on gold (FILTER's active count): its shot off, the number in Barlow ink.</summary>
        static void HallCzGoldBadge(Transform badge, int minSize)
        {
            HallCzBadge(badge, CosmosPlate.Style.Gold, false);
            var n = badge.Find("N");
            if (n == null || !n.TryGetComponent(out Text t)) return;
            HallCzFigures(t, AnimeType.Ink, -1f, 0f, false);
            t.fontSize = Mathf.Max(t.fontSize, minSize);
        }

        /// <summary>
        /// A card badge's number filling its own badge. The Stone places it from the card cell's rect but parents it to the badge
        /// (HallDecorator.Pool: DeckLabel(node, …, cell)), which shrinks it to a 4 × 3 px box at the badge's corner and prints the
        /// number off the badge; here it fills the badge, centred, in Barlow figures. A number wider than the badge grows the
        /// badge to the right up to <paramref name="maxWidth"/> (0: never grown), then shrinks. Sizes in the chip's units
        /// (stage px), read from the anchors and the page's grid cell, not the live layout (the chip may not be laid out yet).
        /// </summary>
        static void HallCzBadgeNumber(Transform node, Text t, Color color, float key, float pad, float maxWidth, float cellW)
        {
            if (!(node is RectTransform brt) || t == null) return;
            var nrt = t.rectTransform;
            nrt.anchorMin = Vector2.zero;
            nrt.anchorMax = Vector2.one;
            nrt.pivot = new Vector2(.5f, .5f);
            nrt.offsetMin = Vector2.zero;
            nrt.offsetMax = Vector2.zero;
            HallCzFigures(t, color, -1f, key, false);
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.transform.SetAsLastSibling();   // over the plate
            // the badge's width in the chip's units: its anchors are fractions of the page's grid cell (the chip's own size)
            var w = (brt.anchorMax.x - brt.anchorMin.x) * cellW + brt.offsetMax.x - brt.offsetMin.x;
            if (cellW <= 0f || w <= 0f) return;
            var need = Mathf.Ceil(HallCzLineWidth(t)) + 2f * pad;
            var cap = Mathf.Max(w, maxWidth);
            if (need > cap)
            {
                TextFx.FitWidth(t, cap - 2f * pad, Mathf.Max(8, Mathf.RoundToInt(t.fontSize * .6f)));
                need = Mathf.Ceil(HallCzLineWidth(t)) + 2f * pad;
            }

            if (need > w + .5f) brt.offsetMax = new Vector2(brt.offsetMax.x + Mathf.Min(need, cap) - w, brt.offsetMax.y);
        }

        /// <summary>
        /// q9o3: the own badge (pinned 8 px over the card's top-left corner, 24 / 30 px tall) reached down into the card's printed
        /// name, and once it grew for a long count it hid the name's first glyphs. Its top stays (clear of COLLECTION's rule and of
        /// the row above's names); its bottom rises to 1.5 px above where the name's glyphs start (<see cref="HallCzNameTop"/>),
        /// so it sits on the frame's corner and the name bar's upper edge only. In the chip's units (the page's grid cell, the
        /// card's art filling it), from the anchors: the chip may not be laid out yet. Returns the badge's height (0: a plan with
        /// no room for the lift, the page's badge kept).
        /// </summary>
        static float HallCzOwnLift(Transform node, float cellW, float cellH)
        {
            if (!(node is RectTransform brt) || cellW <= 0f || cellH <= 0f) return 0f;
            var r = HallCzStageOf(brt, new Rect(0f, 0f, cellW, cellH));
            var d = r.yMax - (cellH * HallCzNameTop - 1.5f);
            if (r.height <= 0f || r.height - d < 12f) return 0f;   // a plan with no room for it keeps the page's badge
            if (d > 0f) brt.offsetMin = new Vector2(brt.offsetMin.x, brt.offsetMin.y + d);
            return Mathf.Min(r.height, r.height - d);
        }

        /// <summary>A badge node's stone "Plate" shot off and a small chamfered plate in its place (its text untouched).</summary>
        static void HallCzBadge(Transform node, CosmosPlate.Style look, bool lit)
        {
            var r = ((RectTransform)node).rect;
            var p = HallCzPlate(node, "HallCz_Plate", look, Mathf.Clamp(Mathf.Min(r.width, r.height) * .25f, 2f, 6f), 1.2f);
            p.Lit = lit;
            HallCzOff(node.Find("Plate"));
        }

        /// <summary>A plate on a chip's chrome shot (the shot's Image switched off), at the card's own rect grown by
        /// <paramref name="outset"/>: the shot's margins are read back from its offsets (AddChrome keeps them in the chip's
        /// units, the shared row's .7 included).</summary>
        static CosmosPlate HallCzOnShot(Transform shot, string name, CosmosPlate.Style look, float chamfer, float rim, bool rimOnly,
            float alpha, float outset)
        {
            if (shot == null) return null;
            var srt = (RectTransform)shot;
            var p = HallCzPlate(shot, name, look, chamfer, rim, rimOnly, alpha);
            var rt = p.rectTransform;
            rt.offsetMin = new Vector2(-srt.offsetMin.x - outset, -srt.offsetMin.y - outset);
            rt.offsetMax = new Vector2(-srt.offsetMax.x + outset, -srt.offsetMax.y + outset);
            HallCzOff(shot);
            return p;
        }

        /// <summary>A child of a node placed at a chrome shot's rect, inset back to the shot's element (the shot's own glow
        /// margins: deck_&lt;layout&gt;.json chrome elRect vs shotRect).</summary>
        static void HallCzOnElement(RectTransform child, DeckHallSpec spec, string key)
        {
            var c = spec.Chrome(key);
            var el = RJ.R(c, "elRect");
            var shot = RJ.R(c, "shotRect");
            child.anchorMin = Vector2.zero;
            child.anchorMax = Vector2.one;
            if (el.width <= 0f || shot.width <= 0f)
            {
                child.offsetMin = child.offsetMax = Vector2.zero;
                return;
            }

            child.offsetMin = new Vector2(el.x - shot.x, shot.yMax - el.yMax);
            child.offsetMax = new Vector2(-(shot.xMax - el.xMax), -(el.y - shot.y));
        }

        /// <summary>The L-corner arms HubChrome.CornerTicks left on a face the hall made clear.</summary>
        static void HallCzHideTicks(Transform t)
        {
            if (t == null) return;
            foreach (var n in HallCzTickArms)
            {
                var a = t.Find(n);
                if (a != null) a.gameObject.SetActive(false);
            }
        }

        /// <summary>A stone shot / glyph switched off (its node, rect and the fields that drive it stay).</summary>
        static void HallCzOff(Component c)
        {
            if (c == null) return;
            if (c is Graphic g) g.enabled = false;
            else if (c.TryGetComponent(out Graphic gg)) gg.enabled = false;
        }

        static Image HallCzImage(Transform parent, string name, Sprite sprite, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static void HallCzStretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>A bar (a stroke of a drawn glyph): white sprite, centred at <paramref name="pos"/>, turned by
        /// <paramref name="deg"/>, with the ink drop the customizer's chevrons wear.</summary>
        static Image HallCzBar(Transform parent, string name, Color c, Vector2 size, Vector2 pos, float deg)
        {
            var bar = HallCzImage(parent, name, UiFoundation.WhiteSprite(), c);
            var rt = bar.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            rt.localEulerAngles = new Vector3(0f, 0f, deg);
            var drop = bar.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(AnimeType.Ink.r, AnimeType.Ink.g, AnimeType.Ink.b, .9f);
            drop.effectDistance = new Vector2(1f, -1.2f);
            return bar;
        }

        static RectTransform HallCzGlyphNode(Transform parent, string name, Vector2 centre, float size, float deg)
        {
            var node = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent, false);
            node.anchorMin = node.anchorMax = node.pivot = new Vector2(.5f, .5f);
            node.sizeDelta = new Vector2(size, size);
            node.anchoredPosition = centre;
            node.localEulerAngles = new Vector3(0f, 0f, deg);
            return node;
        }

        /// <summary>A chevron drawn from two bars (CzKit's: no face draws ‹ › ▾ boldly enough, the display face has none):
        /// pointing left at 0°, down at 90°.</summary>
        static void HallCzChevron(Transform parent, string name, Vector2 centre, float len, float th, float deg, Color c)
        {
            var node = HallCzGlyphNode(parent, name, centre, len, deg);
            var k = Mathf.Cos(45f * Mathf.Deg2Rad) * len * .5f;
            var tip = new Vector2(-len * .32f, 0f);
            HallCzBar(node, "Up", c, new Vector2(len + th * .5f, th), tip + new Vector2(k, k), 45f);
            HallCzBar(node, "Down", c, new Vector2(len + th * .5f, th), tip + new Vector2(k, -k), -45f);
        }

        /// <summary>Two crossing bars: "+" at 0°, "✕" at 45° (no face here draws U+2715).</summary>
        static void HallCzCross(Transform parent, string name, float len, float th, float deg, Color c)
        {
            var node = HallCzGlyphNode(parent, name, Vector2.zero, len, deg);
            HallCzBar(node, "A", c, new Vector2(len, th), Vector2.zero, 0f);
            HallCzBar(node, "B", c, new Vector2(len, th), Vector2.zero, 90f);
        }

        /// <summary>⋯ as three cream dots centred on the button.</summary>
        static void HallCzDots(Transform b, float d, float step)
        {
            if (b.Find("HallCz_Dots") != null) return;
            var node = HallCzGlyphNode(b, "HallCz_Dots", Vector2.zero, step * 3f, 0f);
            for (var i = 0; i < 3; i++)
            {
                var dot = HallCzImage(node, "Dot" + i, CzKit.Circle(), AnimeType.Cream);
                var rt = dot.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
                rt.sizeDelta = new Vector2(d, d);
                rt.anchoredPosition = new Vector2((i - 1) * step, 0f);
            }
        }

        // ------------------------------------------------------------------ lettering

        /// <summary>A word on a button / tab in the display face: flat (no bands) in <paramref name="color"/>, the ink keyline,
        /// fitted to its rect from <paramref name="size"/>.</summary>
        static void HallCzWord(Text t, int size, Color color, float tracking, float key, bool upper = true)
        {
            if (t == null) return;
            TextFx.Spacing(t, tracking);   // Title only sets the tracking of a spacing effect the Text already has
            AnimeType.Title(t, size, key, tracking: tracking, upper: upper, noBands: true);
            t.color = color;
            t.resizeTextForBestFit = false;
            AnimeFit.Attach(t, size, Mathf.Max(9, Mathf.RoundToInt(size * .6f)));
        }

        /// <summary>A label's box inset from its button's sides (stage px). The Stone places every hall label by anchors with zero
        /// offsets (MenuV6Layout.Place), so the inset is absolute: a re-dress gives the same box.</summary>
        static void HallCzPad(Text t, float left, float right)
        {
            if (t == null) return;
            var rt = t.rectTransform;
            rt.offsetMin = new Vector2(left, rt.offsetMin.y);
            rt.offsetMax = new Vector2(-right, rt.offsetMax.y);
        }

        /// <summary>One size for side-by-side words (HubChrome.CosmosShareFit's rule): the size each word fits its box at, fitted
        /// down from <paramref name="baseSize"/> with <paramref name="tracking"/>, and then all words at the smallest of them,
        /// their tracking scaled with it, so no word in a row stands bigger than its neighbours. The boxes' widths come from the
        /// page's stage rects (<paramref name="widths"/>), not the live layout: the hall is dressed before its first layout pass.</summary>
        static void HallCzShare(List<Text> words, List<float> widths, int baseSize, float tracking)
        {
            if (words == null || widths == null || words.Count != widths.Count || baseSize <= 0) return;
            var s = baseSize;
            for (var i = 0; i < words.Count; i++)
                if (words[i] != null && widths[i] > 1f)
                    s = Mathf.Min(s, HallCzFitSize(words[i], baseSize, tracking, widths[i]));
            if (s >= baseSize) return;
            foreach (var t in words) HallCzResize(t, s, baseSize, tracking);
        }

        /// <summary>A display word set at <paramref name="size"/> (its tracking scaled from <paramref name="baseSize"/>'s), its
        /// AnimeFit starting from that size from now on.</summary>
        static void HallCzResize(Text t, int size, int baseSize, float tracking)
        {
            if (t == null) return;
            var min = t.TryGetComponent(out AnimeFit f) ? Mathf.Min(f.MinSize, size) : Mathf.Max(9, Mathf.RoundToInt(size * .6f));
            if (t.TryGetComponent(out LetterSpacingEffect ls)) ls.Spacing = tracking * size / baseSize;
            AnimeFit.Attach(t, size, min);
            if (t.fontSize > size) t.fontSize = size;   // AnimeFit waits for a laid-out rect; the size already fits the page's box
        }

        /// <summary>Ink words on a gold plate (the universe's CTA lettering: SAVE, the active scope word).</summary>
        static void HallCzInk(Text t, int size, float tracking)
        {
            if (t == null) return;
            TextFx.Spacing(t, tracking);
            AnimeType.Title(t, size, 1.4f, CosmosPaint.InkBands, tracking: tracking, keyline: AnimeType.Cream);
            t.resizeTextForBestFit = false;
            AnimeFit.Attach(t, size, Mathf.Max(9, Mathf.RoundToInt(size * .6f)));
        }

        /// <summary>Small type in the caption face (Marcellus SC) at <paramref name="size"/>, in <paramref name="color"/>, a
        /// keyline thinned for small sizes; with <paramref name="figures"/> its digits draw in the display face whenever its
        /// words change (SubFigures). An earlier title's bands / slant go.</summary>
        static void HallCzCaption(Text t, int size, Color color, float tracking, bool figures = false)
        {
            if (t == null) return;
            foreach (var e in t.GetComponents<BaseMeshEffect>())
                if (e is AnimeSlant || e is BandFaceEffect)
                    UnityEngine.Object.DestroyImmediate(e);
            if (tracking != 0f) TextFx.Spacing(t, tracking);   // before the keyline Sub adds (component order)
            AnimeType.Sub(t, size, figures);
            if (t.TryGetComponent(out LetterSpacingEffect ls)) ls.Spacing = tracking;
            if (t.TryGetComponent(out InkKeyline key))
                key.Set(AnimeType.Ink, Mathf.Max(.8f, AnimeType.KeySub * Mathf.Min(1f, size / 18f)));
            t.color = color;
            t.resizeTextForBestFit = false;
        }

        /// <summary>A line that always holds digits (counts, the match line, badges, the Scale) in Barlow Condensed 700: real
        /// figures and the middle dot. <paramref name="tracking"/> &lt; 0 keeps the Text's own; a <paramref name="key"/> of 0
        /// draws no keyline (ink words on gold); <paramref name="drop"/> adds the display lettering's hard drop.</summary>
        static void HallCzFigures(Text t, Color color, float tracking, float key, bool drop)
        {
            if (t == null) return;
            SubFigures.Drop(t);
            TextFx.StripLegacyEffects(t);
            foreach (var e in t.GetComponents<BaseMeshEffect>())
                if (e is AnimeSlant || e is BandFaceEffect || e is InkKeyline)
                    UnityEngine.Object.DestroyImmediate(e);
            if (tracking >= 0f) TextFx.Spacing(t, tracking);
            t.font = CzKit.Caps;
            t.fontStyle = FontStyle.Normal;
            if (key > 0f) t.gameObject.AddComponent<InkKeyline>().Set(AnimeType.Ink, key);
            if (drop)
            {
                var sh = t.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, .85f);
                sh.effectDistance = new Vector2(key * .6f, -key * 1.3f);
                sh.useGraphicAlpha = true;
            }

            t.color = color;
            t.resizeTextForBestFit = false;
        }

        /// <summary>The ink keyline on a Text whose other effects a rig drives (the Scale's odometer and its legality drop).</summary>
        static void HallCzKeyline(Text t, float px)
        {
            if (t == null) return;
            if (!t.TryGetComponent(out InkKeyline key)) key = t.gameObject.AddComponent<InkKeyline>();
            key.Set(AnimeType.Ink, px);
        }

        /// <summary>A Text left with no mesh effect at all (an input's glyphs: spacing or slant would move them off its caret).</summary>
        static void HallCzBare(Text t)
        {
            SubFigures.Drop(t);
            TextFx.StripLegacyEffects(t);
            foreach (var e in t.GetComponents<BaseMeshEffect>())
                if (e != null)
                    UnityEngine.Object.DestroyImmediate(e);
        }

        /// <summary>q9o2: the typed query's face: Marcellus, the caption face's own family in upper and lower case (Marcellus SC
        /// turned "-a-assault" into small caps, hiding the case the player typed); same glyph set as the caption face.</summary>
        static Font HallCzTypedFace()
        {
            var f = TextFx.FontFor("Marcellus", 400, out _);
            return f != null ? f : AnimeType.Caption(out _);
        }

        static bool HallCzHasDigit(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (var ch in s)
                if (ch >= '0' && ch <= '9')
                    return true;
            return false;
        }

        static bool HallCzHasLower(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (var ch in s)
                if (char.IsLower(ch))
                    return true;
            return false;
        }

        static bool HallCzNear(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < .01f && Mathf.Abs(a.g - b.g) < .01f && Mathf.Abs(a.b - b.b) < .01f;

        /// <summary>A RectTransform's stage rect from its anchors and offsets in a parent covering <paramref name="parent"/>
        /// (the hall places by anchors: MenuV6Layout.Place).</summary>
        static Rect HallCzStageOf(RectTransform rt, Rect parent)
        {
            if (rt == null) return Rect.zero;
            var x0 = parent.x + rt.anchorMin.x * parent.width + rt.offsetMin.x;
            var x1 = parent.x + rt.anchorMax.x * parent.width + rt.offsetMax.x;
            var y0 = parent.y + (1f - rt.anchorMax.y) * parent.height - rt.offsetMax.y;
            var y1 = parent.y + (1f - rt.anchorMin.y) * parent.height - rt.offsetMin.y;
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        /// <summary>The card id of a chip ("C" + id).</summary>
        static int HallCzIdOf(Transform c)
        {
            var n = c != null ? c.name : "";
            return n.Length > 1 && n[0] == 'C' && int.TryParse(n.Substring(1), System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var id)
                ? id
                : 0;
        }

        // ------------------------------------------------------------------ small live parts

        /// <summary>The search plate lit while the field has focus; the typed query's face (the field's own glyphs and the
        /// mirror together) Barlow while it holds a digit, mixed-case Marcellus otherwise.</summary>
        sealed class HallCzFocus : MonoBehaviour
        {
            public InputField Field;
            public CosmosPlate Plate;
            public Text Typed, Shown;
            public Font Words, Figures;
            string _seen;

            void LateUpdate()
            {
                if (Field == null) return;
                if (Plate != null) Plate.Lit = Field.isFocused;
                var q = Field.text ?? "";
                if (q == _seen) return;
                _seen = q;
                var f = HallCzHasDigit(q) ? Figures : Words;
                if (f == null) return;
                if (Typed != null && Typed.font != f) Typed.font = f;
                if (Shown != null && Shown.font != f) Shown.font = f;
            }
        }

        /// <summary>The status line's face follows its words: Barlow figures while they hold a digit, the caption face otherwise
        /// (CzKit's FigureFace rule for one-liners with a dot). The two faces are resolved once, when the line is dressed:
        /// <see cref="Follow"/> runs on every hall tick (HallStatusApply) and MenuV6Art.Font builds its cache key per call.</summary>
        sealed class HallCzStatusFace : MonoBehaviour
        {
            public Font Words, Figures;

            /// <summary>The face for the current words; <paramref name="refit"/> fits the line again after a change of face.</summary>
            public void Follow(Text t, bool refit)
            {
                if (t == null) return;
                var want = HallCzHasDigit(t.text) ? Figures : Words;
                if (want == null || t.font == want) return;
                t.font = want;
                if (refit && t.TryGetComponent(out DuelTextFit fit)) fit.Refit();
            }
        }

        /// <summary>
        /// q9o3: two live jobs of the editor's phase, every frame while the universe dress is on (nothing at all otherwise).
        /// (1) The +1 flight hides its landing slot until the card lands (DeckFlight.Plus1: the slot's CanvasGroup at 0, its
        /// outline with it), which left bare sky in the altar: the empty slot's own look (a faint glass ring and the gold "+")
        /// marks the spot while the card flies, drawn in the slot's well over its rect (under the pile: the landed card covers
        /// it), gone once the slot shows again. Its "+" is the pile's only one meanwhile: the next empty's "+" (the refresh
        /// before the flight already moved it there) waits until the card lands.
        /// (2) A sheet over the House of Life (the inspect sheet, DRAW 5) whose top leaves only a sliver of the pool above it
        /// (portrait: 20 px under COLLECTION, the first row's badges and frame tops cut in half by the sheet's rim) hides that
        /// sliver: the pool's mask top comes down to the sheet's slate while the sheet is open across the pool, and back after;
        /// once the sheet's clip spans the pool, down past the slate's top corner cuts too (the opaque slate covers the rest).
        /// A sheet lower down (landscape: whole rows show above it) leaves the pool alone.
        /// </summary>
        sealed class HallCzWatch : MonoBehaviour
        {
            [NonSerialized] public State St;
            RectTransform _ring;
            RectMask2D _mask;
            Canvas _canvas;
            RectTransform _for;          // the landing slot the next empty was looked up for
            Transform _next, _quiet;     // that pile's first empty after it, and the "+" held back on it
            readonly Vector3[] _a = new Vector3[4];
            readonly Vector3[] _v = new Vector3[4];

            void LateUpdate()
            {
                var h = St?.Hall;
                if (h == null || !h.Cosmos) return;
                try { Pending(h); }
                catch (Exception ex) { HallCzWarn("pending slot", ex); }

                try { Sliver(h); }
                catch (Exception ex) { HallCzWarn("pool under a sheet", ex); }
            }

            void Pending(HallState h)
            {
                RectTransform target = null;
                if (h.FlightPending)
                {
                    target = Landing(St.MainSlots);
                    if (target == null) target = Landing(St.ExtraSlots);
                    if (target == null) target = Landing(St.SideSlots);
                }

                var well = target != null && target.parent != null ? target.parent.parent as RectTransform : null;
                if (well == null)
                {
                    Hide();
                    return;
                }

                target.GetWorldCorners(_a);
                var lo = (Vector2)well.InverseTransformPoint(_a[0]);
                var hi = (Vector2)well.InverseTransformPoint(_a[2]);
                var size = new Vector2(Mathf.Abs(hi.x - lo.x), Mathf.Abs(hi.y - lo.y));
                if (size.x < 4f || size.y < 4f)
                {
                    Hide();
                    return;
                }

                if (_ring == null || _ring.parent != well) Build(well, size.x);
                if (!_ring.gameObject.activeSelf) _ring.gameObject.SetActive(true);
                _ring.sizeDelta = size;
                _ring.anchoredPosition = (lo + hi) * .5f - well.rect.center;
                QuietNext(target);
            }

            /// <summary>The slot the flight is landing in: a filled slot of <paramref name="pile"/> hidden by its group (the last such,
            /// the flight's target is the pile's last card). The cheap tests first: a name is read only for a hidden slot.</summary>
            static RectTransform Landing(Transform pile)
            {
                if (pile == null) return null;
                for (var i = pile.childCount - 1; i >= 0; i--)
                {
                    var c = pile.GetChild(i) as RectTransform;
                    if (c == null || !c.gameObject.activeInHierarchy || !c.TryGetComponent(out CanvasGroup g) || g.alpha >= .01f)
                        continue;
                    if (c.name == "Ghost") continue;
                    return c;
                }

                return null;
            }

            /// <summary>Holds back the "+" of the first empty after <paramref name="target"/> in its pile while the landing slot
            /// shows its own (looked up once per landing slot; the "+" is looked for again until the decorator has drawn it).</summary>
            void QuietNext(RectTransform target)
            {
                if (target != _for)
                {
                    Wake();
                    _for = target;
                    var pile = target.parent;
                    for (var i = target.GetSiblingIndex() + 1; i < pile.childCount; i++)
                    {
                        var c = pile.GetChild(i);
                        if (c.name != "Ghost") continue;
                        _next = c;
                        break;
                    }
                }

                if (_quiet == null && _next != null) _quiet = _next.Find("HallCz_Plus");
                if (_quiet != null && _quiet.gameObject.activeSelf) _quiet.gameObject.SetActive(false);
            }

            /// <summary>The held-back "+" shows again (if its empty slot is still there).</summary>
            void Wake()
            {
                if (_quiet != null && !_quiet.gameObject.activeSelf) _quiet.gameObject.SetActive(true);
                _quiet = _next = null;
                _for = null;
            }

            /// <summary>The ring and its "+" (HallCzGhost's look: glass rim only at half, the slot's chamfer, MAIN's gold "+")
            /// sized from the slot's width (MAIN 78 px: chamfer 5, "+" 18 px; the shared row's at its .7).</summary>
            void Build(RectTransform well, float w)
            {
                if (_ring != null) Destroy(_ring.gameObject);
                var go = new GameObject("HallCz_Pending", typeof(RectTransform), typeof(LayoutElement));
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                _ring = (RectTransform)go.transform;
                _ring.SetParent(well, false);
                _ring.SetAsFirstSibling();   // under the pile: shows through the hidden slot, the landed card covers it
                _ring.anchorMin = _ring.anchorMax = _ring.pivot = new Vector2(.5f, .5f);
                HallCzPlate(_ring, "Ring", CosmosPlate.Style.Glass, Mathf.Clamp(w * .064f, 3f, 6f), 1.2f, true, .5f);
                var len = Mathf.Clamp(w * .23f, 10f, 26f);
                HallCzCross(_ring, "Plus", len, Mathf.Max(1.6f, len * .133f), 0f, CosmosPaint.Rim);
            }

            void Hide()
            {
                if (_ring != null && _ring.gameObject.activeSelf) _ring.gameObject.SetActive(false);
                Wake();
            }

            void Sliver(HallState h)
            {
                var vp = St.PoolScroll != null ? St.PoolScroll.viewport : null;
                if (vp == null) return;
                if ((_mask == null || _mask.transform != vp) && !vp.TryGetComponent(out _mask)) return;
                if (_canvas == null)
                {
                    var cs = vp.GetComponentsInParent<Canvas>(true);
                    _canvas = cs.Length > 0 ? cs[cs.Length - 1] : null;
                }

                var want = 0f;
                var sy = Mathf.Abs(vp.lossyScale.y);
                if (sy > 1e-6f)
                {
                    vp.GetWorldCorners(_v);
                    var tol = Mathf.Abs(vp.lossyScale.x);   // 1 stage px
                    var top = SheetTop(h.InspectSheet != null ? h.InspectSheet.Root : null, tol, out var whole);
                    var top5 = SheetTop(h.DrawFive != null && h.DrawFive.Root != null ? h.DrawFive.Root.transform : null, tol,
                        out var whole5);
                    if (float.IsNaN(top) || (!float.IsNaN(top5) && top5 > top))   // the higher of two open sheets
                    {
                        top = top5;
                        whole = whole5;
                    }

                    if (!float.IsNaN(top))
                    {
                        // the pool above the sheet in stage px (the viewport's own units); the sheet's clip opens 2 px above its
                        // slate, whose rim is 2.2 px: the mask ends under that rim. Once the clip spans the pool the slate's
                        // top corner cuts (26, HallCzSlab's; 22 on a slate not snapped to the slab) are open over it, the
                        // first column's badge and the last one's MAX / LIMIT in them: the mask ends past the cuts and their
                        // rim (2 + 26 + 2), where the opaque slate already covers the pool's whole width.
                        var band = (_v[1].y - top) / sy;
                        if (band < h.Spec.GridCh * .25f) want = band + (whole ? 2f + HallCzSlabChamfer + 2f : 5f);
                    }
                }

                // RectMask2D pads in its outermost canvas's units
                var k = 1f;
                if (_canvas != null && Mathf.Abs(_canvas.transform.lossyScale.y) > 1e-6f)
                    k = Mathf.Abs(vp.lossyScale.y / _canvas.transform.lossyScale.y);
                var p = _mask.padding;
                var w = want * k;
                if (Mathf.Abs(p.w - w) > .01f) _mask.padding = new Vector4(p.x, p.y, p.z, w);
            }

            /// <summary>The world y of a sheet's top while it is open across the pool's width with its top inside the pool's
            /// height; NaN otherwise (shut, opening or closing narrower than the pool, or over another part of the hall).
            /// <paramref name="whole"/>: the clip, as its mask opens it (PopCzSnapSheet pads it out to the slate's sides, in the
            /// outermost canvas's units), spans the pool's whole width (<paramref name="tol"/> = 1 stage px in world units): the
            /// unfurl / fold has reached the sides and nothing of the pool beside the sheet is left showing.</summary>
            float SheetTop(Transform root, float tol, out bool whole)
            {
                whole = false;
                if (root == null || !root.gameObject.activeInHierarchy) return float.NaN;
                var clip = root.Find("Clip") as RectTransform;
                if (clip == null || !clip.gameObject.activeInHierarchy) return float.NaN;
                clip.GetWorldCorners(_a);
                var vw = _v[2].x - _v[0].x;
                if (vw <= 0f || _a[2].x - _a[0].x < vw * .9f) return float.NaN;
                if (_a[2].x < _v[0].x || _a[0].x > _v[2].x) return float.NaN;
                if (_a[1].y >= _v[1].y || _a[1].y <= _v[0].y) return float.NaN;
                float lo = _a[0].x, hi = _a[2].x;
                if (_canvas != null && clip.TryGetComponent(out RectMask2D cm))
                {
                    var cs = Mathf.Abs(_canvas.transform.lossyScale.x);
                    lo += cm.padding.x * cs;
                    hi -= cm.padding.z * cs;
                }

                whole = lo <= _v[0].x + tol && hi >= _v[2].x - tol;
                return _a[1].y;
            }
        }

        /// <summary>SAVE's gold plate lit while its press shows (HallTick drives the stone "Pressed" shot's alpha, now hidden).</summary>
        sealed class HallCzPress : MonoBehaviour
        {
            public Image Press;
            public CosmosPlate Plate;

            void LateUpdate()
            {
                if (Plate != null) Plate.Lit = Press != null && Press.color.a > .08f;
            }
        }

        /// <summary>q9o4: the placeholder strip's plate: CosmosPlate's glass (its fill gradient, the gold filament rim, the same
        /// chamfer rule) without the inner hairline a slate draws 4 px inside its rim, which a strip of one small caption line
        /// has no room for. Only <c>color.a</c> is read, as on CosmosPlate.</summary>
        sealed class HallCzStripPlate : MaskableGraphic
        {
            public float Chamfer = 6f;
            public float RimPx = 1.4f;
            static readonly List<Vector2> Outer = new(8);
            static readonly List<Vector2> Inner = new(8);

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                var r = rectTransform.rect;
                if (r.width < 2f || r.height < 2f) return;
                var a = color.a;
                var top = CosmosPaint.GlassFill;
                var low = CosmosPaint.GlassFillLow;
                Outline(r, Chamfer, Outer);
                vh.AddVert(r.center, Mul(Color.Lerp(low, top, .5f), a), Vector2.zero);
                foreach (var p in Outer)
                    vh.AddVert(p, Mul(Color.Lerp(low, top, Mathf.InverseLerp(r.yMin, r.yMax, p.y)), a), Vector2.zero);
                for (var i = 0; i < Outer.Count; i++) vh.AddTriangle(0, 1 + i, 1 + (i + 1) % Outer.Count);
                var w = RimPx;
                Outline(new Rect(r.xMin + w, r.yMin + w, r.width - 2f * w, r.height - 2f * w), Mathf.Max(0f, Chamfer - w * .4f), Inner);
                var rim = Mul(CosmosPaint.Rim, a);
                var b = vh.currentVertCount;
                for (var n = 0; n < Outer.Count; n++)
                {
                    vh.AddVert(Outer[n], rim, Vector2.zero);
                    vh.AddVert(Inner[n], rim, Vector2.zero);
                }

                for (var n = 0; n < Outer.Count; n++)
                {
                    var a0 = b + n * 2;
                    var a1 = b + ((n + 1) % Outer.Count) * 2;
                    vh.AddTriangle(a0, a1, a1 + 1);
                    vh.AddTriangle(a1 + 1, a0 + 1, a0);
                }
            }

            /// <summary>CosmosPlate's chamfered outline: eight corners, the cut capped at 30 % of the short side.</summary>
            static void Outline(Rect r, float c, List<Vector2> o)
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

            static Color32 Mul(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
        }

        /// <summary>The header lines' universe colours, mapped from the colour the Stone sets (a no-op write while it stands)
        /// as the mesh is built; runs before the keyline, which keeps its own ink.</summary>
        [DisallowMultipleComponent]
        sealed class HallCzRecolor : BaseMeshEffect
        {
            public Func<Color, Color> Map;

            public override void ModifyMesh(VertexHelper vh)
            {
                if (!IsActive() || Map == null || graphic == null) return;
                var to = Map(graphic.color);
                var v = new UIVertex();
                for (var i = 0; i < vh.currentVertCount; i++)
                {
                    vh.PopulateUIVertex(ref v, i);
                    v.color = new Color(to.r, to.g, to.b, v.color.a / 255f);
                    vh.SetUIVertex(v, i);
                }
            }
        }

        /// <summary>A shape strip colour key as a small chamfered mark in its own hue: the page's square as its Image draws it
        /// (sprite, colour and material untouched, so no colour is retyped here) with the quad turned into an octagon, the
        /// sprite's UVs carried across it. Anything but a plain four-vertex quad is left as the Image built it (the square).</summary>
        [DisallowMultipleComponent]
        sealed class HallCzChamfer : BaseMeshEffect
        {
            public float Chamfer = 3f;
            readonly UIVertex[] _quad = new UIVertex[4];

            public override void ModifyMesh(VertexHelper vh)
            {
                if (!IsActive() || vh.currentVertCount != 4) return;
                int lo = 0, hi = 0;
                for (var i = 0; i < 4; i++)
                {
                    vh.PopulateUIVertex(ref _quad[i], i);
                    var s = _quad[i].position.x + _quad[i].position.y;
                    if (s < _quad[lo].position.x + _quad[lo].position.y) lo = i;
                    if (s > _quad[hi].position.x + _quad[hi].position.y) hi = i;
                }

                var a = _quad[lo];
                var b = _quad[hi];
                var r = Rect.MinMaxRect(a.position.x, a.position.y, b.position.x, b.position.y);
                if (r.width < 2f || r.height < 2f) return;
                var c = Mathf.Min(Chamfer, Mathf.Min(r.width, r.height) * .3f);
                vh.Clear();
                Add(vh, a, b, r, r.center);
                Add(vh, a, b, r, new Vector2(r.xMin + c, r.yMin));
                Add(vh, a, b, r, new Vector2(r.xMax - c, r.yMin));
                Add(vh, a, b, r, new Vector2(r.xMax, r.yMin + c));
                Add(vh, a, b, r, new Vector2(r.xMax, r.yMax - c));
                Add(vh, a, b, r, new Vector2(r.xMax - c, r.yMax));
                Add(vh, a, b, r, new Vector2(r.xMin + c, r.yMax));
                Add(vh, a, b, r, new Vector2(r.xMin, r.yMax - c));
                Add(vh, a, b, r, new Vector2(r.xMin, r.yMin + c));
                for (var i = 0; i < 8; i++) vh.AddTriangle(0, 1 + i, 1 + (i + 1) % 8);
            }

            /// <summary>A vertex of the octagon: the quad's corner vertex moved to <paramref name="p"/>, its UV lerped the same way.</summary>
            static void Add(VertexHelper vh, UIVertex a, UIVertex b, Rect r, Vector2 p)
            {
                var v = a;
                var tx = (p.x - r.xMin) / r.width;
                var ty = (p.y - r.yMin) / r.height;
                v.position = new Vector3(p.x, p.y, a.position.z);
                v.uv0 = new Vector4(Mathf.Lerp(a.uv0.x, b.uv0.x, tx), Mathf.Lerp(a.uv0.y, b.uv0.y, ty), a.uv0.z, a.uv0.w);
                vh.AddVert(v);
            }
        }

        /// <summary>The shape strip laid out again whenever its words change (HallShapeCounts writes them; SubFigures swaps their
        /// face): the first key stays where the page put it, each word follows its key at the page's distance, and each next
        /// key follows the word before it at the page's gap. Only x moves; the nodes keep their rects' sizes.</summary>
        sealed class HallCzShapeFlow : MonoBehaviour
        {
            RectTransform[] _keys;
            Text[] _texts;
            Vector2[] _keyAt, _textAt;
            float[] _keyX, _textX;
            float _gap;
            readonly string[] _seenText = new string[3];
            readonly Font[] _seenFont = new Font[3];
            readonly int[] _seenSize = new int[3];
            bool _ready;

            public void Init(RectTransform[] keys, Text[] texts, Rect stage, float gap)
            {
                if (_ready || keys == null || texts == null || keys.Length < 3 || texts.Length < 3) return;
                for (var i = 0; i < 3; i++)
                    if (keys[i] == null || texts[i] == null)
                        return;
                _keys = keys;
                _texts = texts;
                _gap = gap;
                _keyAt = new Vector2[3];
                _textAt = new Vector2[3];
                _keyX = new float[3];
                _textX = new float[3];
                for (var i = 0; i < 3; i++)
                {
                    _keyAt[i] = keys[i].anchoredPosition;
                    _textAt[i] = texts[i].rectTransform.anchoredPosition;
                    _keyX[i] = HallCzStageOf(keys[i], stage).x;
                    _textX[i] = HallCzStageOf(texts[i].rectTransform, stage).x;
                }

                _ready = true;
                Flow();
            }

            void LateUpdate()
            {
                if (!_ready) return;
                for (var i = 0; i < 3; i++)
                {
                    var t = _texts[i];
                    if (t == null) return;
                    if (t.text != _seenText[i] || t.font != _seenFont[i] || t.fontSize != _seenSize[i])
                    {
                        Flow();
                        return;
                    }
                }
            }

            void Flow()
            {
                var end = 0f;
                for (var i = 0; i < 3; i++)
                {
                    var t = _texts[i];
                    if (t == null || _keys[i] == null) return;
                    _seenText[i] = t.text;
                    _seenFont[i] = t.font;
                    _seenSize[i] = t.fontSize;
                    var dx = i == 0 ? 0f : end + _gap - _keyX[i];
                    _keys[i].anchoredPosition = _keyAt[i] + new Vector2(dx, 0f);
                    t.rectTransform.anchoredPosition = _textAt[i] + new Vector2(dx, 0f);
                    end = _textX[i] + dx + HallCzLineWidth(t) + t.fontSize * .12f;
                }
            }
        }
    }
}
