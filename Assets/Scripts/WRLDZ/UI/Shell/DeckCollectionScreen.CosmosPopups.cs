using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Duel;
using WRLDZ.UI.Eldritch;
using WRLDZ.UI.MenuV6;

namespace WRLDZ.UI.Shell
{
    /// <summary>
    /// P5 (owner 2026-11-12, asked whether the DECK hall should wear the same space look as the menu: "yes"): the deck hall's
    /// popups and sub-sheets in the universe look. The hall chrome decides the look once per open (HallState.Cosmos); while it
    /// is on, each popup root the builder makes (the deck menu, rename, the icon picker, FILTER, the incomplete-deck guard) is
    /// marked a cosmos host with its own sky the moment it exists, so the HubChrome painters that build its capsules, glass and
    /// plates paint the universe kit, and its raw parts (dims, labels, hit fills, tiles) are dressed once it is built, in the
    /// same frame (<see cref="PopCzDress"/>). The deck switcher, MORE OPTIONS, the inspect sheet and DRAW 5 are dressed by
    /// their hall hooks; the card action menu (another session's working-tree code) by a watcher on BodyHost, without a line
    /// of its own. Words, rects of the stone path, names, taps, the deck emblems, card art and the Puzzle clasp stay as they
    /// are; off the universe nothing here runs. Sizes are stage px: the hall's layers are already scaled to the stage, so the
    /// kit's canvas-scaled helpers get their sizes divided by <see cref="PopCzK"/> first.
    /// </summary>
    public static partial class DeckCollectionScreen
    {
        /// <summary>Small words that only describe (CzKit's quiet cream).</summary>
        static readonly Color PopCzQuiet = new(.80f, .76f, .69f, 1f);

        /// <summary>Words on a gold plate (CosmosPaint's blurb ink).</summary>
        static readonly Color PopCzInk = new(.16f, .07f, .02f, 1f);

        /// <summary>HallStatusApply's "ok" green (the Actions sub-line keeps its legal / not legal meaning).</summary>
        static readonly Color PopCzOk = new(159 / 255f, 224 / 255f, 168 / 255f, 1f);

        /// <summary>Glyphs the owner's display face (DFG SouGei) does not have (kit §11): a display word holding one takes
        /// the open display face (Barlow Condensed 700) instead.</summary>
        static readonly char[] PopCzGaps = "·•—–‹›«»−Đ€£©®™✕✦▶♥".ToCharArray();

        /// <summary>DeckSheet's header band: the clip opens 52 px tall before the body drops (DeckSheet.Place).</summary>
        const float PopCzBand = 52f;

        // ------------------------------------------------------------------ the gate and the units

        /// <summary>P5: the hall decided the universe for this open, and it is still up (the kit's helpers need it).</summary>
        static bool PopCzOn(State st) => st?.Hall != null && st.Hall.Cosmos && CosmosPaint.UniverseOn;

        /// <summary>The hall's plan is the portrait one (the type sizes follow the plan, not the canvas's shape).</summary>
        static bool PopCzPort(State st) => st?.Hall?.Spec != null && !st.Hall.Spec.Land;

        /// <summary>Canvas units per stage px. The kit's helpers multiply their sizes by it, and the hall's layers already
        /// scale to the stage, so every size handed to them is divided by it first (the K² trap).</summary>
        static float PopCzK(Transform t) => Mathf.Max(.05f, DuelCosmos.K(t));

        // ------------------------------------------------------------------ hooks

        /// <summary>
        /// P5 hook (OpenDeckContextMenu, OpenRenameSheet, OpenIconPicker, OpenFilterTray, OpenLeaveGuard, right after the popup's
        /// root exists): the root becomes a cosmos host with its own sky, so the capsules, glass and plates its builder paints
        /// next come out in the universe kit; its raw parts are dressed in this frame's LateUpdate, before the canvas renders.
        /// </summary>
        static void PopCzPopup(State st, GameObject root)
        {
            if (root == null || !PopCzOn(st)) return;
            DuelCosmos.Mark(root);
            // a facet tap opens a new tray over the old one (CloseTray takes only the dim), so the trays stacked up under the
            // newest until DONE: the universe drops the older ones
            if (root.name == "FilterTray" && root.transform.parent != null)
            {
                var p = root.transform.parent;
                for (var i = p.childCount - 1; i >= 0; i--)
                {
                    var c = p.GetChild(i);
                    if (c != root.transform && c.name == "FilterTray") FloatingPanel.DestroyDeferred(c.gameObject);
                }
            }

            if (!root.TryGetComponent(out PopCzDress d)) d = root.AddComponent<PopCzDress>();
            d.St = st;
            d.Done = false;
            d.enabled = true;
            PopCzQuietFor(st, root);
        }

        /// <summary>q9o3: a modal popup is up: the hall's thumb band and its gold SAVE go quiet until it closes (one gold call
        /// to action on screen: the popup's own DONE / SAVE / STAY). The watcher on BodyHost follows it.</summary>
        static void PopCzQuietFor(State st, GameObject root)
        {
            var body = st?.Hall?.Hall != null ? st.Hall.Hall.BodyHost : null;
            if (body == null || root == null) return;
            if (!body.TryGetComponent(out PopCzBodyWatch w)) return;
            w.Track(root);
        }

        /// <summary>The thumb band's controls (FILTER, SORT, DRAW 5, ⋯ and SAVE), wherever the portrait safe area put them.</summary>
        static void PopCzBandNodes(State st, List<Transform> into)
        {
            into.Clear();
            var well = st?.Hall?.Hall != null ? st.Hall.Hall.BodyWell : null;
            if (well == null) return;
            PopCzBandOf(well, into);
            if (well.Find("Safe_band") is Transform sb) PopCzBandOf(sb, into);
        }

        static void PopCzBandOf(Transform p, List<Transform> into)
        {
            for (var i = 0; i < p.childCount; i++)
            {
                var c = p.GetChild(i);
                if ((c.name == "Save" || c.name.StartsWith("Tb_", StringComparison.Ordinal)) && c.TryGetComponent(out Button _))
                    into.Add(c);
            }
        }

        /// <summary>Sets a node's quiet (a CanvasGroup's alpha only: its taps and its own fades stay as they are).</summary>
        static void PopCzHush(Transform t, bool quiet)
        {
            if (t == null) return;
            if (!t.TryGetComponent(out CanvasGroup g))
            {
                if (!quiet) return;
                g = t.gameObject.AddComponent<CanvasGroup>();
            }

            g.alpha = quiet ? PopCzHushAlpha : 1f;
        }

        /// <summary>A quiet control's alpha (the tab row under the deck switcher; a band control without a universe plate).</summary>
        const float PopCzHushAlpha = .35f;

        /// <summary>q9o4: the dim ink over a quiet band control (linear blending: .62 of ink leaves its words about as bright
        /// as the old .35 group fade did over the dark sky).</summary>
        const float PopCzHushInkAlpha = .62f;

        /// <summary>
        /// q9o4: a thumb-band control (FILTER, SORT, DRAW 5, ⋯, SAVE) at rest under a popup. The q9o3 group fade took the plate's
        /// fill down with its words, so the capsules and SAVE turned see-through (the sky's lanes and a Tesla crack inside them,
        /// SAVE's words pale grey on dull gold). Now the plate keeps its fill and a layer of the universe's dim ink cut to the
        /// plate's own outline (its rect and corner cut) lies over the control as its last child: words, icon, badge, rim and
        /// fill dim together, nothing behind shows through. Off again, the layer goes off: the control is exactly as it was.
        /// A control without the hall chrome's plate keeps the group fade.
        /// </summary>
        static void PopCzHushBand(Transform t, bool quiet)
        {
            if (t == null) return;
            var plateT = t.Find("HallCz_Plate") as RectTransform;
            var old = t.Find("PopCzHushInk");
            PopCzSolid ink = null;
            if (old != null) old.TryGetComponent(out ink);
            if (plateT == null || !plateT.TryGetComponent(out CosmosPlate plate))
            {
                if (ink != null) ink.gameObject.SetActive(false);
                PopCzHush(t, quiet);
                return;
            }

            if (!quiet)
            {
                if (ink != null && ink.gameObject.activeSelf) ink.gameObject.SetActive(false);
                return;
            }

            if (ink == null)
            {
                var go = new GameObject("PopCzHushInk", typeof(RectTransform), typeof(CanvasRenderer), typeof(PopCzSolid),
                    typeof(LayoutElement));
                go.transform.SetParent(t, false);
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                ink = go.GetComponent<PopCzSolid>();
                ink.raycastTarget = false;
                SanctuaryPainted.Tag(ink, "DeckPopupCosmos");
            }

            // the plate's own rect and cut (HallCzPlate stretches it; read it anyway, should that change)
            var rt = ink.rectTransform;
            rt.anchorMin = plateT.anchorMin;
            rt.anchorMax = plateT.anchorMax;
            rt.pivot = plateT.pivot;
            rt.offsetMin = plateT.offsetMin;
            rt.offsetMax = plateT.offsetMax;
            rt.localScale = Vector3.one;
            ink.Chamfer = plate.Chamfer;
            var d = CosmosPaint.DimInk;
            ink.color = new Color(d.r, d.g, d.b, PopCzHushInkAlpha);
            ink.transform.SetAsLastSibling();
            ink.gameObject.SetActive(true);
            ink.SetVerticesDirty();
        }

        /// <summary>P5 hook (HallBuildPersistent's end): the watcher that dresses what BodyHost gains without a hook of its own
        /// (the card action menu). Attached while the universe is up; it dresses only once the hall decided the universe.</summary>
        static void PopCzWatch(State st)
        {
            var body = st?.Hall?.Hall != null ? st.Hall.Hall.BodyHost : null;
            if (body == null || !CosmosPaint.UniverseOn) return;
            if (!body.TryGetComponent(out PopCzBodyWatch w)) w = body.gameObject.AddComponent<PopCzBodyWatch>();
            w.St = st;
        }

        /// <summary>P5 hook (the caret's handler, after HallStyleDropdown): the on-hand deck rows as opaque glass cells, lit on
        /// the deck in play, the name in the display face, the count in figures, laid out again in their new faces.</summary>
        static void PopCzDropdown(State st)
        {
            if (!PopCzOn(st) || st.DeckDropHost == null) return;
            try
            {
                var port = PopCzPort(st);
                var host = st.DeckDropHost.transform;
                // the host's faint navy wash (4 %, no taps) would read as a grey film in the linear colour space
                if (host.TryGetComponent(out Image wash)) wash.color = new Color(wash.color.r, wash.color.g, wash.color.b, 0f);
                PopCzDropBack(host);
                var namePx = CosmosPaint.RowSize(port);
                var cntPx = CosmosPaint.CaptionSize(port);
                foreach (var row in PopCzKids(host))
                {
                    var isRow = row.name.StartsWith("DeckBox_", StringComparison.Ordinal);
                    if (!isRow && row.name != "Empty") continue;
                    var selected = row.name == "DeckBox_" + st.DeckIndex;
                    PopCzDropRow(row, selected);
                    var texts = row.GetComponentsInChildren<Text>(true);
                    if (!isRow)
                    {
                        foreach (var t in texts)
                        {
                            PopCzSub(t, cntPx);
                            t.color = PopCzQuiet;
                        }

                        continue;
                    }

                    if (texts.Length >= 2) PopCzDropWords(st, (RectTransform)row, texts[0], texts[1], selected, namePx, cntPx);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] deck switcher universe dress skipped: " + ex.Message);
            }
        }

        /// <summary>P5 hook (HallAfterRebuild): MORE OPTIONS (the Actions phase) on an opaque glass slate.</summary>
        static void PopCzPhase(State st)
        {
            if (!PopCzOn(st) || st.Phase != Phase.Actions) return;
            var ph = PhaseOf(st);
            if (ph == null) return;
            try { PopCzActions(st, ph, PopCzPort(st)); }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] deck MORE OPTIONS universe dress skipped: " + ex.Message);
            }
        }

        /// <summary>P5 hook (BuildHallInspect's end): the inspect sheet and DRAW 5 (both DeckSheets, built by now).</summary>
        static void PopCzInspect(State st)
        {
            if (!PopCzOn(st)) return;
            var port = PopCzPort(st);
            try { PopCzInspectSheet(st, port); }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] deck inspect universe dress skipped: " + ex.Message);
            }

            try { PopCzDrawFive(st, port); }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] DRAW 5 universe dress skipped: " + ex.Message);
            }
        }

        /// <summary>P5 hook (ShowHallInspect's end): the card's words were set; the faces and the "owned" place follow them.</summary>
        static void PopCzInspectShown(State st)
        {
            if (!PopCzOn(st)) return;
            var h = st.Hall;
            try
            {
                // the slate on the House of Life's slab (its sheet was built before the editor's phase made the slab)
                if (h.InspectSheet != null) PopCzSnapSheet(st, h.InspectSheet.Root, h.Spec.Inspect);
                // a banlist tag ("  ·  Limited") needs a face with the middle dot
                PopCzGlyphSafe(h.InspName);
                // the +1's route word follows the card (MAIN / EXTRA / SIDE): the pair is centred again (q9o4: and lettered
                // again first if it is not in the universe's faces)
                PopCzPlusWords(h, PopCzPort(st));
                // "· owned n" right after the type line as it measures now (ShowHallInspect spaced it by the stone's tracking)
                if (h.InspType != null && h.InspOwned != null)
                {
                    var r = RJ.R(h.Spec.TextSpec("rest", null, "div.info", "div.ty"), "rect");
                    if (r.width > 0f)
                        MenuV6Layout.Place(h.InspOwned.rectTransform, new Rect(r.x + PopCzWidth(h.InspType) + 10f, r.y, 300f, r.height),
                            h.Hall.StageRect);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] deck inspect universe refit skipped: " + ex.Message);
            }
        }

        // ------------------------------------------------------------------ the popups (by root name)

        static void PopCzDressRoot(State st, Transform root)
        {
            if (root == null) return;
            try
            {
                var port = PopCzPort(st);
                switch (root.name)
                {
                    case "DeckContext":
                        PopCzContext(st, root, port);
                        break;
                    case "RenameSheet":
                        PopCzRename(st, root, port);
                        break;
                    case "IconPicker":
                        PopCzIcons(st, root, port);
                        break;
                    case "FilterTray":
                        PopCzTray(st, root, port);
                        break;
                    case "LeaveGuard":
                        PopCzGuard(st, root, port);
                        break;
                    case "ActionDim":
                        PopCzDimOf(root);
                        break;
                    case "CardActionMenu":
                        PopCzActionMenu(root, port);
                        break;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] deck popup universe dress skipped (" + root.name + "): " + ex.Message);
            }
        }

        /// <summary>The deck menu (⋯, a long press): its five rows at the universe's row height (they were 33 px, too short
        /// for its type), the sheet grown upward from the same corner over the thumb band, CLEAR DECK carnelian.</summary>
        static void PopCzContext(State st, Transform host, bool port)
        {
            PopCzDimOf(host.Find("Dim"));
            var sheet = host.Find("Sheet") as RectTransform;
            if (sheet == null) return;
            var rows = new List<Button>();
            foreach (var c in PopCzKids(sheet))
                if (c.TryGetComponent(out Button b))
                    rows.Add(b);
            var n = Mathf.Max(1, rows.Count);
            var rowH = CosmosPaint.RowMin(port);
            var gap = port ? 12f : 10f;
            var pad = port ? 24f : 18f;
            var hgt = pad * 2f + n * rowH + (n - 1) * gap;
            var spec = st.Hall.Spec;
            var bar = spec.El("tbar");
            // HallPlaceSheet's rect (its width, 16 px above the thumb band), taller; above the band's portrait safe-area lift
            var lift = 0f;
            var well = st.Hall.Hall.BodyWell;
            if (well != null && well.Find("Safe_band") is RectTransform bb) lift = Mathf.Max(0f, bb.anchoredPosition.y);
            var chamfer = 22f;
            if (bar.width > 0f)
            {
                var r = new Rect(bar.x, bar.y - lift - 16f - hgt, spec.Land ? 420f : 560f, hgt);
                r = PopCzContextRect(st, host.parent, r, bar.y - lift, ref chamfer);
                MenuV6Layout.Place(sheet, r, st.Hall.Hall.StageRect);
                PopCzContextLabels(st, host, sheet);
            }
            else rowH = Mathf.Max(24f, (sheet.rect.height - pad * 2f - (n - 1) * gap) / n);   // no band: the rows share the sheet

            if (sheet.TryGetComponent(out Image img)) PopCzPanel(img, chamfer);
            var size = CosmosPaint.RowSize(port);
            for (var i = 0; i < rows.Count; i++)
            {
                PopCzPinTop((RectTransform)rows[i].transform, pad, pad + i * (rowH + gap), rowH);
                PopCzChip(rows[i], PopCzLookOf(rows[i]), size);
            }
        }

        /// <summary>
        /// q9o4: the deck menu's rect against the slab it sits over (stage px, <paramref name="r"/> its rect above the thumb
        /// band, <paramref name="bandTop"/> the band's top): a slab of the hall it overlaps (the altar, the House of Life)
        /// whose left edge lies within 24 px of the menu's takes the menu's left edge onto its own, and its bottom too when
        /// that lies within 24 px and stays 12 px over the band, with the slab's corner cut (26) so the corner is one
        /// (portrait: the menu's rim ran 16 px inside the House's for its whole height, the two bottom-left cuts merged into a
        /// thick wedge, its bottom 8 px under the House's; landscape: 14 px inside the altar's).
        /// </summary>
        static Rect PopCzContextRect(State st, Transform phase, Rect r, float bandTop, ref float chamfer)
        {
            var h = st.Hall;
            var stage = h.Hall.StageRect;
            foreach (var n in new[] { "HallCz_House", "HallCz_Altar" })
            {
                if (phase == null || phase.Find(n) is not RectTransform rt) continue;
                var s = PopCzStageOf(rt, stage);
                if (s.width <= 0f || s.yMax <= r.yMin + 40f || s.yMin >= r.yMax || s.xMax <= r.xMin || s.xMin >= r.xMax) continue;
                if (Mathf.Abs(s.xMin - r.xMin) > 24f) continue;
                r = Rect.MinMaxRect(s.xMin, r.yMin, r.xMax, r.yMax);
                if (Mathf.Abs(s.yMax - r.yMax) <= 24f && s.yMax <= bandTop - 12f)
                {
                    r = new Rect(r.x, s.yMax - r.height, r.width, r.height);
                    chamfer = 26f;   // HallCzSlab's
                }

                break;
            }

            return r;
        }

        /// <summary>
        /// q9o4: the EXTRA / SIDE count lines the deck menu ends inside (landscape: the opaque menu cut "SIDE 0/15" after
        /// "SIDE 0", a stray "/15" beside its rim) go clear while it is open and come back as they were when it closes
        /// (<see cref="PopCzHideHold"/> on its root). A line it covers whole or not at all stays. (Ending the menu before the
        /// line would have opened half of the altar's fifth card column beside it instead.)
        /// </summary>
        static void PopCzContextLabels(State st, Transform root, RectTransform sheet)
        {
            var hall = st?.Hall?.Hall;
            if (hall == null || root == null || sheet == null) return;
            var m = DeckFlight.StageRectOf(hall, sheet);
            if (m.width <= 0f || m.height <= 0f) return;
            foreach (var lab in new[] { st.SideCountLab, st.ExtraCountLab })
            {
                if (lab == null || !lab.isActiveAndEnabled || string.IsNullOrEmpty(lab.text)) continue;
                var lr = DeckFlight.StageRectOf(hall, lab.rectTransform);
                if (lr.width <= 0f || lr.yMax <= m.yMin || lr.yMin >= m.yMax) continue;
                // the words' own span in the line's box (its alignment), measured as drawn
                var w = Mathf.Min(lr.width, PopCzWidth(lab) * (lr.width / Mathf.Max(1f, lab.rectTransform.rect.width)));
                var x0 = lr.xMin + (lr.width - w) * ((int)lab.alignment % 3) * .5f;
                var x1 = x0 + w;
                if (x1 <= m.xMin || x0 >= m.xMax) continue;   // clear of it
                if (x0 >= m.xMin && x1 <= m.xMax && lr.yMin >= m.yMin && lr.yMax <= m.yMax) continue;   // under it whole
                UiFoundation.GetOrAdd<PopCzHideHold>(root.gameObject).Hide(lab.gameObject);
            }
        }

        /// <summary>RENAME DECK: SAVE the gold CTA, CANCEL glass, the name typed in a glass well.</summary>
        static void PopCzRename(State st, Transform host, bool port)
        {
            PopCzDimOf(host.Find("Dim"));
            var sheet = host.Find("Sheet");
            if (sheet == null) return;
            PopCzClearOfSearch(st, host.parent, sheet as RectTransform);
            PopCzClearOfCount(st, host.parent, sheet as RectTransform);
            if (sheet.TryGetComponent(out Image img)) PopCzPanel(img, 22f);
            var titled = false;
            foreach (var c in PopCzKids(sheet))
            {
                if (!titled && c.TryGetComponent(out Text t))
                {
                    PopCzTitle(t, Mathf.RoundToInt(CosmosPaint.HeadSize(port) * .6f));
                    titled = true;
                }
                else if (c.TryGetComponent(out InputField f)) PopCzField(f, CosmosPaint.CapsuleSize(port) + 4);
                else if (c.name == "IconHit" && c.TryGetComponent(out Button ib)) PopCzCell(ib, false, 10f);
                else if (c.TryGetComponent(out Button b))
                    PopCzChip(b, c.name == "SAVE" ? CosmosPlate.Style.Gold : CosmosPlate.Style.Glass, CosmosPaint.CapsuleSize(port));
            }
        }

        /// <summary>CHOOSE DECK ICON: glass cells, the chosen one lit and ringed, the grid centred and grown to the sheet, DONE
        /// glass; the sheet between the header and the thumb band (the stone rect sliced the DECK title in half).</summary>
        static void PopCzIcons(State st, Transform host, bool port)
        {
            PopCzDimOf(host.Find("Dim"));
            var sheet = host.Find("Sheet") as RectTransform;
            if (sheet == null) return;
            var stage = st.Hall.Hall.StageRect;
            var full = PopCzFullRect(st, host.parent);
            if (full.width > 0f) MenuV6Layout.Place(sheet, full, stage);
            var sr = full.width > 0f ? full : PopCzStageOf(sheet, stage);
            if (sheet.TryGetComponent(out Image img)) PopCzPanel(img, 22f);
            foreach (var c in PopCzKids(sheet))
            {
                if (c.TryGetComponent(out Text t)) PopCzTitle(t, Mathf.RoundToInt(CosmosPaint.HeadSize(port) * .55f));
                else if (c.TryGetComponent(out Button b)) PopCzChip(b, CosmosPlate.Style.Glass, CosmosPaint.CapsuleSize(port));
            }

            var scroll = sheet.Find("Scroll") as RectTransform;
            var vp = scroll != null ? scroll.Find("VP") : null;
            PopCzHit(scroll);
            PopCzHit(vp);
            var grid = vp != null ? vp.Find("C") : null;
            if (grid == null) return;
            var s = 1f;
            if (grid.TryGetComponent(out GridLayoutGroup g))
            {
                // the six columns sat packed at the top left of a sheet four times their width (portrait: a 470 x 510 block
                // in a 994 x 1825 sheet): the cells grow to fill the scroll's box, the grid centred both ways. At most 2.2 x
                // (the 128 px emblems at about 1:1): portrait fills the width at about 2.13 x, landscape the height at about 1.18 x
                g.childAlignment = TextAnchor.UpperCenter;
                var cols = Mathf.Max(1, g.constraintCount);
                var rows = Mathf.Max(1, Mathf.CeilToInt(grid.childCount / (float)cols));
                var cell = g.cellSize;
                var gap = g.spacing;
                var vw = (scroll.anchorMax.x - scroll.anchorMin.x) * sr.width - 4f;   // VP sits 2 px in
                var vh = (scroll.anchorMax.y - scroll.anchorMin.y) * sr.height - 4f;
                var padX = g.padding.left + g.padding.right;
                var padY = g.padding.top + g.padding.bottom;
                if (cell.x > 1f && cell.y > 1f && vw > 0f && vh > 0f)
                {
                    var sw = (vw - padX - (cols - 1) * gap.x) / (cols * cell.x);
                    var sh = (vh - padY - (rows - 1) * gap.y) / (rows * cell.y);
                    s = Mathf.Clamp(Mathf.Min(sw, sh), .9f, 2.2f);
                    g.cellSize = cell * s;
                    var gh = rows * cell.y * s + (rows - 1) * gap.y + padY;
                    // q9o3: a width-bound grid (portrait) centred in the full sheet floated ~185 px under the title and over
                    // as much empty slate: it hangs under the title and the sheet ends under it instead
                    if (vh - gh <= 24f || full.width <= 0f || !PopCzIconsFit(sheet, scroll, sr, gh, stage))
                    {
                        var top = g.padding.top + Mathf.Max(0, Mathf.FloorToInt((vh - gh) * .5f));
                        g.padding = new RectOffset(g.padding.left, g.padding.right, top, g.padding.bottom);
                    }
                }
            }

            var cap = Mathf.RoundToInt(CosmosPaint.CaptionSize(port) * .7f * Mathf.Min(s, 1.4f));
            var cut = 8f * Mathf.Min(s, 1.5f);
            var names = new List<Text>();
            foreach (var cell in PopCzKids(grid))
            {
                if (!cell.TryGetComponent(out Button b) || !cell.TryGetComponent(out Image face)) continue;
                var on = face.color.a > .6f;   // OpenIconPicker's tiles: the chosen one at .70, the rest at .45
                var p = PopCzCell(b, on, cut);
                if (p != null)
                {
                    // the chosen cell stood out by a warmer fill only: a heavier lit rim and a lit gold ring round it
                    p.RimPx = on ? 3.5f : 2f;
                    p.SetVerticesDirty();
                }

                PopCzPickRing(cell, on, cut);
                var name = PopCzText(cell, "Name");
                if (name == null) continue;
                // the label inside the rim and its inner line, lifted off the bottom one (it ran over both)
                FloatingPanel.Place(name.rectTransform, .09f, .05f, .91f, .30f);
                PopCzSub(name, cap, on);
                names.Add(name);
            }

            // q9o4: the labels in one caption style at one size. The tiles' words came in three cases (the strategies as
            // written, "Deck"; the attributes in capitals, "DARK"; the types as their ids, "dragon"), which the caption face's
            // small caps set as three looks, and each fitted its own size ("wingedbeast" 12 among 15s). Every label takes the
            // strategies' case (an initial capital, the rest small caps; a short acronym, "OTK", as it is) and the size the
            // widest one fits at, in the label box the grid's cells now have
            var box = (g != null ? g.cellSize.x : 0f) * (.91f - .09f);
            PopCzCellLabels(names, cap, box);
            // q9o4: CHOOSE DECK ICON over the grid's centre (it sat centred in the stone's left box, 240 px off it)
            PopCzIconsTitle(sheet, sr.width);
        }

        /// <summary>q9o4: the icon cells' labels (see <see cref="PopCzIcons"/>): one case rule, one size (the largest at which
        /// every label fits <paramref name="box"/> px, from <paramref name="cap"/> down to 60 % of it), no per-label fitter.</summary>
        static void PopCzCellLabels(List<Text> names, int cap, float box)
        {
            if (names.Count == 0) return;
            var floor = Mathf.Max(8, Mathf.RoundToInt(cap * .6f));
            var size = cap;
            foreach (var t in names)
            {
                t.text = PopCzCaptionCase(t.text);
                var w = box > 1f ? box : t.rectTransform.rect.width;
                if (w <= 1f) continue;
                var sp = t.TryGetComponent(out LetterSpacingEffect ls) ? ls.Spacing : 0f;
                var n = (t.text ?? "").Length;
                while (size > floor && PopCzMeasure(t, t.text, size) + sp * n > w - 4f) size--;
            }

            foreach (var t in names)
            {
                if (t.TryGetComponent(out DuelTextFit fit)) UnityEngine.Object.DestroyImmediate(fit);
                t.resizeTextForBestFit = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.fontSize = size;
                if (t.TryGetComponent(out InkKeyline key))
                    key.Set(AnimeType.Ink, Mathf.Max(.8f, AnimeType.KeySub * Mathf.Min(1f, size / 18f)));
            }
        }

        /// <summary>A label in the strategies' case: an initial capital and the rest small (the caption face's small caps); a word of
        /// three letters or fewer written in capitals is an acronym and stays. The letters are the label's own.</summary>
        static string PopCzCaptionCase(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (s.Length <= 3 && s == s.ToUpperInvariant()) return s;
            return s.Substring(0, 1).ToUpperInvariant() + s.Substring(1).ToLowerInvariant();
        }

        /// <summary>q9o4: the picker's title centred on the sheet's middle line (the grid is centred in the scroll, the scroll in
        /// the sheet), its box the lettered words' width; pushed left only as far as it must stay 16 px clear of DONE.</summary>
        static void PopCzIconsTitle(RectTransform sheet, float sheetW)
        {
            if (sheet == null || sheetW <= 1f) return;
            Text title = null;
            RectTransform done = null;
            foreach (var c in PopCzKids(sheet))
            {
                if (title == null && c.TryGetComponent(out Text t)) title = t;
                else if (c.name == "DONE" && c is RectTransform d) done = d;
            }

            if (title == null) return;
            var rt = title.rectTransform;
            var half = (PopCzWidth(title) + PopCzOver(title) + 24f) * .5f / sheetW;
            var lo = rt.anchorMin.x;
            var hi = done != null ? done.anchorMin.x - 16f / sheetW : rt.anchorMax.x;
            float x0 = .5f - half, x1 = .5f + half;
            if (x1 > hi)
            {
                x0 -= x1 - hi;
                x1 = hi;
            }

            x0 = Mathf.Max(x0, lo);
            if (x1 - x0 <= 0f) return;
            rt.anchorMin = new Vector2(x0, rt.anchorMin.y);
            rt.anchorMax = new Vector2(x1, rt.anchorMax.y);
            rt.offsetMin = new Vector2(0f, rt.offsetMin.y);
            rt.offsetMax = new Vector2(0f, rt.offsetMax.y);
            title.alignment = TextAnchor.MiddleCenter;
        }

        /// <summary>
        /// q9o3: CHOOSE DECK ICON with room to spare under its grid (portrait: a 994 px sheet down to the thumb band, the grid
        /// 1048 px of its 1408 px scroll): the sheet ends a side margin under the grid, its top where it was. The title row,
        /// DONE and the scroll's top keep their px (re-anchored to the shorter sheet), the scroll ends at the grid's foot (the
        /// grid at its own top padding), the slate follows the sheet. False when there is nothing to take in.
        /// </summary>
        static bool PopCzIconsFit(RectTransform sheet, RectTransform scroll, Rect sr, float gh, Rect stage)
        {
            if (sheet == null || scroll == null || sr.height <= 1f) return false;
            var h0 = sr.height;
            var scrollTop = (1f - scroll.anchorMax.y) * h0;
            var bottomPad = Mathf.Max(16f, scroll.anchorMin.x * sr.width);   // the scroll's own side margin
            var h1 = scrollTop + gh + 4f + 2f + bottomPad;   // the viewport's 2 px insets, 2 px of slack
            if (h1 >= h0 - 8f) return false;
            var kids = PopCzKids(sheet);
            MenuV6Layout.Place(sheet, new Rect(sr.x, sr.y, sr.width, h1), stage);
            foreach (var c in kids)
            {
                if (c is not RectTransform rt) continue;
                if (rt.anchorMin.y <= 0f && rt.anchorMax.y >= 1f) continue;   // stretched (the slate): it follows the sheet
                var topPx = (1f - rt.anchorMax.y) * h0;
                var botPx = rt == scroll ? h1 - bottomPad : (1f - rt.anchorMin.y) * h0;
                rt.anchorMin = new Vector2(rt.anchorMin.x, Mathf.Clamp01(1f - botPx / h1));
                rt.anchorMax = new Vector2(rt.anchorMax.x, Mathf.Clamp01(1f - topPx / h1));
            }

            return true;
        }

        /// <summary>The chosen icon cell's mark: a lit gold filament 3 px outside the cell (in the 8 px gap between cells), off
        /// on the others.</summary>
        static void PopCzPickRing(Transform cell, bool on, float chamfer)
        {
            var old = cell.Find("PopCzPick");
            if (!on)
            {
                if (old != null) old.gameObject.SetActive(false);
                return;
            }

            PopCzFrame f = null;
            if (old != null)
            {
                old.gameObject.SetActive(true);
                old.TryGetComponent(out f);
            }

            if (f == null)
            {
                var go = new GameObject("PopCzPick", typeof(RectTransform), typeof(CanvasRenderer), typeof(PopCzFrame),
                    typeof(LayoutElement));
                go.transform.SetParent(cell, false);
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(-3f, -3f);
                rt.offsetMax = new Vector2(3f, 3f);
                f = go.GetComponent<PopCzFrame>();
                f.raycastTarget = false;
                SanctuaryPainted.Tag(f, "DeckPopupCosmos");
            }

            f.Chamfer = chamfer + 2f;
            f.Width = 2f;
            f.Lit = true;
            f.SetVerticesDirty();
        }

        /// <summary>q9o3: a popup sheet whose top edge sat on the House of Life's search band (landscape RENAME DECK: the
        /// slate's top rim 302 on the band's bottom rim 312, the two gold lines merged, then split where the slate's corner cut
        /// dropped) clears the band. q9o4: q9o3 moved the whole sheet 26 px down, so its top rim lay on the quick chips' top
        /// rims, a strip of the MAIN row's name bars showed above it and its bottom rim cut the next pool row's badges in
        /// half: only its top edge comes down now, to 4 px under the band's bottom rim (two rims, a dark line between), the
        /// bottom stays where it was; a trim over a tenth of the sheet is not made (the sheet stays as built). Its parts are
        /// placed by fractions and shrink with it (a few per cent).</summary>
        static void PopCzClearOfSearch(State st, Transform phase, RectTransform sheet)
        {
            if (phase == null || sheet == null || phase.Find("HallCz_Search") is not RectTransform band) return;
            var stage = st.Hall.Hall.StageRect;
            var b = PopCzStageOf(band, stage);
            var sr = PopCzStageOf(sheet, stage);
            if (b.width <= 0f || sr.width <= 0f || b.xMax <= sr.xMin || b.xMin >= sr.xMax) return;
            if (sr.yMin < b.yMin - 4f || sr.yMin > b.yMax + 12f) return;   // its top is not on the band
            var top = b.yMax + 4f;
            var trim = top - sr.yMin;
            if (trim <= 0f || trim > sr.height * .1f) return;
            MenuV6Layout.Place(sheet, Rect.MinMaxRect(sr.xMin, top, sr.xMax, sr.yMax), stage);
        }

        /// <summary>A popup sheet whose bottom edge ran through the hall's match line ("6,210 of 6,210 · A–Z" cut in half under
        /// the rename slate's rim in portrait) ends above it.</summary>
        static void PopCzClearOfCount(State st, Transform phase, RectTransform sheet)
        {
            if (phase == null || sheet == null) return;
            var stage = st.Hall.Hall.StageRect;
            var line = Rect.zero;
            foreach (var n in new[] { "MatchCount", "MatchRest" })
            {
                if (phase.Find(n) is not RectTransform rt) continue;
                var r = PopCzStageOf(rt, stage);
                if (r.width <= 0f) continue;
                line = line.width <= 0f ? r : Rect.MinMaxRect(Mathf.Min(line.xMin, r.xMin), Mathf.Min(line.yMin, r.yMin),
                    Mathf.Max(line.xMax, r.xMax), Mathf.Max(line.yMax, r.yMax));
            }

            if (line.width <= 0f) return;
            var sr = PopCzStageOf(sheet, stage);
            if (line.xMax <= sr.xMin || line.xMin >= sr.xMax) return;
            if (line.yMin >= sr.yMax || line.yMax <= sr.yMax) return;   // its bottom edge does not run through the line
            var bottom = line.yMin - 12f;
            if (bottom - sr.yMin < sr.height * .8f) return;   // a small lift only: a sheet whose words would not fit stays
            MenuV6Layout.Place(sheet, Rect.MinMaxRect(sr.xMin, sr.yMin, sr.xMax, bottom), stage);
        }

        /// <summary>FILTERS: an opaque slate, the facet chips gold when on and glass when off (the BAG tabs' rule), the facet
        /// heads gold caption caps, the chip words in the display face (its figures: "1", "<1K", "2.5K+"), DONE the gold CTA.
        /// Generic over the facets, so a facet another session adds is dressed too. The tray sits between the header and the
        /// thumb band, over the hall's slates (<see cref="PopCzFullRect"/>): opaque, the stone rect hid half the band (SAVE read
        /// "SHVE") and cut through the subtitle and the cartouche; its scroll keeps .02-.90 of it and scrolls.</summary>
        static void PopCzTray(State st, Transform sheet, bool port)
        {
            var parent = sheet.parent;
            var at = sheet.GetSiblingIndex();
            if (parent != null && at > 0)
            {
                var d = parent.GetChild(at - 1);   // OpenFilterTray makes the dim right before the tray
                if (d.name == "FilterTrayDim") PopCzDimOf(d);
            }

            var full = PopCzFullRect(st, parent);
            if (full.width > 0f && sheet is RectTransform srt) MenuV6Layout.Place(srt, full, st.Hall.Hall.StageRect);

            // PaintPlate's glass under the marker: the slate stands in for it
            var face = sheet.Find("CosmosFace");
            if (face != null) face.gameObject.SetActive(false);
            if (sheet.TryGetComponent(out Image img)) PopCzPanel(img, 22f);
            foreach (var c in PopCzKids(sheet))
            {
                if (c.TryGetComponent(out Text t)) PopCzTitle(t, Mathf.RoundToInt(CosmosPaint.HeadSize(port) * .55f));
                else if (c.TryGetComponent(out Button b)) PopCzChip(b, CosmosPlate.Style.Gold, CosmosPaint.CapsuleSize(port));
            }

            var scroll = sheet.Find("FilterScroll");
            var vp = scroll != null ? scroll.Find("VP") : null;
            PopCzHit(scroll);
            PopCzHit(vp);
            var content = vp != null ? vp.Find("C") : null;
            if (content == null) return;
            var capPx = Mathf.RoundToInt(CosmosPaint.CapSize(port) * .85f);
            const int chipPx = 17;   // the facet cells keep their stage px (96 / 168 x 34) in both plans, so do their words
            var icoPx = Mathf.RoundToInt(CosmosPaint.CaptionSize(port) * .7f);
            foreach (var row in PopCzKids(content))
            {
                if (row.name.StartsWith("H_", StringComparison.Ordinal) && row.TryGetComponent(out Text head))
                {
                    PopCzCap(head, capPx);
                    if (row.TryGetComponent(out LayoutElement le))
                        le.minHeight = le.preferredHeight = Mathf.Max(le.minHeight, Mathf.Round(capPx * 1.7f));
                }
                else if (row.name == "Chips")
                {
                    foreach (var chip in PopCzKids(row)) PopCzFacetChip(chip, chipPx);
                }
                else if (row.name == "IconChips")
                {
                    foreach (var cell in PopCzKids(row)) PopCzIconChip(cell, chipPx, icoPx);
                }
            }

            if (scroll is RectTransform srt2 && vp is RectTransform vrt && content is RectTransform crt)
                PopCzTrayRest(srt2, vrt, crt, capPx, port);
        }

        // q9o3: where FILTERS' scroll cuts its facets at rest (PopCzTrayCut's verdicts)
        const int PopCzCutFits = 0, PopCzCutPeek = 1, PopCzCutRow = 2, PopCzCutClean = 3, PopCzCutOrphan = 4, PopCzCutSliver = 5;

        static bool PopCzIsHead(Transform k) => k.name.StartsWith("H_", StringComparison.Ordinal);

        /// <summary>
        /// q9o3: FILTERS at rest. The tray stops above the thumb band, so its scroll ends inside the facets: in landscape at
        /// MONSTER TYPE's head (a 9 px sliver of it under the slate's rim), in portrait right under ARCH (a head without one
        /// chip), with no cue that more follows. The facet heads (and, if need be, the gaps between the facets) close up a
        /// little, never below 1.3 x the heads' type or 2 px, until the scroll's edge cuts through a row of chips a third to
        /// two thirds down (a peek of the next facet); without such a fit the edge rises over a head it would leave alone. A
        /// fade over the cut row and a slim gold thumb at the scroll's right edge (<see cref="PopCzScrollCue"/>) say it
        /// scrolls. Words, chips, rows and taps are the tray's own; only the heads' heights, the spacing and the scroll
        /// window's bottom move.
        /// </summary>
        static void PopCzTrayRest(RectTransform scroll, RectTransform vp, RectTransform content, int capPx, bool port)
        {
            if (!content.TryGetComponent(out VerticalLayoutGroup vlg)) return;
            var vh = vp.rect.height;   // stage px (the hall's layers are)
            if (vh < 80f) return;
            var kids = new List<RectTransform>();
            var heads = 0;
            var h0 = 0f;
            for (var i = 0; i < content.childCount; i++)
            {
                if (content.GetChild(i) is not RectTransform k || !k.gameObject.activeSelf) continue;
                kids.Add(k);
                if (!PopCzIsHead(k)) continue;
                heads++;
                h0 = Mathf.Max(h0, LayoutUtility.GetPreferredHeight(k));
            }

            if (kids.Count < 2 || heads == 0) return;
            var s0 = vlg.spacing;
            float pad = vlg.padding.top;
            var total = pad + vlg.padding.bottom;
            foreach (var k in kids) total += (PopCzIsHead(k) ? h0 : LayoutUtility.GetPreferredHeight(k)) + s0;
            if (total - s0 <= vh + .5f) return;   // it all shows: no cue

            var hMin = Mathf.Min(h0, Mathf.Round(capPx * 1.3f));
            var sMin = Mathf.Min(s0, 2f);
            var best = float.MaxValue;
            var bh = h0;
            var bs = s0;
            var peek = -1f;
            for (var h = h0; h >= hMin - .01f; h -= 1f)
                for (var s = s0; s >= sMin - .01f; s -= 1f)
                {
                    if (PopCzTrayCut(kids, pad, h, s, vh, out var v, out var cell, out _) != PopCzCutPeek) continue;
                    var cost = (h0 - h) * heads + (s0 - s) * (kids.Count - 1) + Mathf.Abs(v / cell - .48f) * 10f;
                    if (cost >= best) continue;
                    best = cost;
                    bh = h;
                    bs = s;
                    peek = v;
                }

            var lift = 0f;
            if (peek < 0f)
            {
                var c = PopCzTrayCut(kids, pad, h0, s0, vh, out var v, out var cell, out var clean);
                if (c == PopCzCutOrphan || c == PopCzCutSliver) lift = Mathf.Clamp(vh - clean, 0f, vh * .25f);
                else if (c == PopCzCutRow) peek = Mathf.Min(v, cell * .5f);
            }

            foreach (var k in kids)
                if (PopCzIsHead(k) && k.TryGetComponent(out LayoutElement le))
                    le.minHeight = le.preferredHeight = bh;
            vlg.spacing = bs;
            if (lift > 0f) vp.offsetMin = new Vector2(vp.offsetMin.x, vp.offsetMin.y + lift);
            LayoutRebuilder.MarkLayoutForRebuild(content);
            var fade = peek > 0f ? peek + bs : port ? 18f : 14f;
            PopCzScrollCueOn(scroll, vp, content, Mathf.Clamp(fade, 12f, 64f), port);
        }

        /// <summary>
        /// Where a scroll window <paramref name="vh"/> tall cuts FILTERS' facets at rest, the heads <paramref name="h"/> tall and
        /// <paramref name="s"/> apart (the content's VerticalLayoutGroup laid out by hand: heights, spacing, each grid's rows).
        /// Peek: through a row of chips, <paramref name="v"/> of its <paramref name="cell"/> showing, a third to two thirds;
        /// Row: through one further down it; Clean: between rows or before a head; Orphan: a head shows without a chip (the
        /// edge should rise to <paramref name="clean"/>); Sliver: a few px of a further row (rise to its top).
        /// </summary>
        static int PopCzTrayCut(List<RectTransform> kids, float pad, float h, float s, float vh, out float v, out float cell,
            out float clean)
        {
            v = -1f;
            cell = 1f;
            clean = vh;
            var y = pad;
            var prevTop = 0f;
            for (var i = 0; i < kids.Count; i++)
            {
                var k = kids[i];
                var head = PopCzIsHead(k);
                var prevHead = i > 0 && PopCzIsHead(kids[i - 1]);
                var top = y;
                var bot = top + (head ? h : LayoutUtility.GetPreferredHeight(k));
                if (vh < top)
                {
                    // in the gap before this one: before a head it is clean, before a grid its head shows alone
                    if (head || !prevHead) return PopCzCutClean;
                    clean = prevTop - s * .5f;
                    return PopCzCutOrphan;
                }

                if (vh < bot)
                {
                    if (head)
                    {
                        clean = top - s * .5f;
                        return PopCzCutOrphan;
                    }

                    if (!k.TryGetComponent(out GridLayoutGroup g))
                    {
                        v = vh - top;
                        cell = Mathf.Max(1f, bot - top);
                        if (v >= cell * .3f || !prevHead) return PopCzCutRow;
                        clean = prevTop - s * .5f;
                        return PopCzCutOrphan;
                    }

                    cell = Mathf.Max(1f, g.cellSize.y);
                    var step = cell + g.spacing.y;
                    var n = 0;
                    for (var c = 0; c < k.childCount; c++)
                        if (k.GetChild(c).gameObject.activeSelf)
                            n++;
                    var cols = g.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? Mathf.Max(1, g.constraintCount) : 1;
                    var rows = Mathf.Max(1, Mathf.CeilToInt(n / (float)cols));
                    var rel = vh - top - g.padding.top;
                    if (rel < 0f)
                    {
                        if (!prevHead) return PopCzCutClean;
                        clean = prevTop - s * .5f;
                        return PopCzCutOrphan;
                    }

                    var r = Mathf.Min(rows - 1, Mathf.FloorToInt(rel / step));
                    var rowTop = top + g.padding.top + r * step;
                    v = vh - rowTop;
                    if (v >= cell) return PopCzCutClean;   // in the spacing after a row, or the grid's own bottom padding
                    if (v < cell * .3f)
                    {
                        if (r == 0 && prevHead)
                        {
                            clean = prevTop - s * .5f;
                            return PopCzCutOrphan;
                        }

                        clean = rowTop - g.spacing.y * .5f;
                        return PopCzCutSliver;
                    }

                    return v <= cell * .65f ? PopCzCutPeek : PopCzCutRow;
                }

                prevTop = top;
                y = bot + s;
            }

            return PopCzCutFits;
        }

        /// <summary>The scroll cue on FILTERS' scroll: a fade into the slate's dark glass over the window's bottom
        /// <paramref name="fadeH"/> px while more lies below, and a slim gold thumb in a faint track at its right edge.</summary>
        static void PopCzScrollCueOn(RectTransform scroll, RectTransform vp, RectTransform content, float fadeH, bool port)
        {
            var cue = UiFoundation.GetOrAdd<PopCzScrollCue>(scroll.gameObject);
            var fade = PopCzChildGraphic<PopCzFade>(scroll, "PopCzFade");
            var fr = fade.rectTransform;
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = new Vector2(1f, 0f);
            fr.pivot = new Vector2(.5f, 0f);
            fr.offsetMin = vp.offsetMin;
            fr.offsetMax = new Vector2(vp.offsetMax.x, vp.offsetMin.y + fadeH);
            fade.color = new Color(1f, 1f, 1f, 0f);
            fade.transform.SetAsLastSibling();

            var w = port ? 6f : 4f;
            var rim = CosmosPaint.Rim;
            var track = PopCzChildGraphic<Image>(scroll, "PopCzTrack");
            track.sprite = UiFoundation.WhiteSprite();
            track.color = new Color(rim.r, rim.g, rim.b, .16f);
            var tr = track.rectTransform;
            tr.anchorMin = new Vector2(1f, 0f);
            tr.anchorMax = Vector2.one;
            tr.pivot = new Vector2(1f, .5f);
            tr.offsetMin = new Vector2(-(8f + w), vp.offsetMin.y + 6f);
            tr.offsetMax = new Vector2(-8f, vp.offsetMax.y - 6f);
            track.transform.SetAsLastSibling();
            var thumb = PopCzChildGraphic<Image>(tr, "PopCzThumb");
            thumb.sprite = UiFoundation.WhiteSprite();
            thumb.color = new Color(rim.r, rim.g, rim.b, .92f);
            var th = thumb.rectTransform;
            th.anchorMin = new Vector2(0f, 1f);
            th.anchorMax = Vector2.one;
            th.pivot = new Vector2(.5f, 1f);
            th.sizeDelta = new Vector2(0f, 28f);
            th.anchoredPosition = Vector2.zero;

            cue.Vp = vp;
            cue.Content = content;
            cue.Fade = fade;
            cue.FadeH = fadeH;
            cue.Track = tr;
            cue.Thumb = th;
        }

        /// <summary>A named Graphic child of <paramref name="parent"/> (no taps), the existing one reused.</summary>
        static T PopCzChildGraphic<T>(Transform parent, string name) where T : Graphic
        {
            var old = parent.Find(name);
            if (old != null && old.TryGetComponent(out T had)) return had;
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
            go.transform.SetParent(parent, false);
            var g = go.GetComponent<T>();
            g.raycastTarget = false;
            SanctuaryPainted.Tag(g, "DeckPopupCosmos");
            return g;
        }

        static void PopCzFacetChip(Transform chip, int px)
        {
            var p = PopCzFaceOf(chip);
            var gold = p != null && p.Look == CosmosPlate.Style.Gold;
            if (p != null)
            {
                p.Chamfer = 8f;
                p.RimPx = 2f;
                p.SetVerticesDirty();
                PopCzHover(chip, p);
            }

            var t = chip.GetComponentInChildren<Text>(true);
            if (t != null) PopCzWord(t, px, gold ? CosmosPlate.Style.Gold : CosmosPlate.Style.Glass, minShare: .5f);
        }

        static void PopCzIconChip(Transform cell, int px, int capPx)
        {
            var p = PopCzFaceOf(cell);
            var gold = p != null && p.Look == CosmosPlate.Style.Gold;
            if (p != null)
            {
                p.Chamfer = 10f;
                p.RimPx = 2f;
                p.SetVerticesDirty();
                PopCzHover(cell, p);
            }

            var t = PopCzText(cell, "Label");
            if (t == null) return;
            if (cell.Find("G") != null)
            {
                // a small name under the attribute / type icon: the caption face, ink on gold
                PopCzSub(t, capPx);
                if (gold) t.color = PopCzInk;
                DuelTextFit.Attach(t, capPx, Mathf.Max(8, Mathf.RoundToInt(capPx * .6f)));
            }
            else PopCzWord(t, px, gold ? CosmosPlate.Style.Gold : CosmosPlate.Style.Glass, minShare: .5f);   // "ANY"
        }

        /// <summary>DECK INCOMPLETE as the duel's leave confirm (DuelUI.CosmosLeaveConfirm): the slate with its window of the
        /// universe, opaque, over the universe's dim; STAY the gold CTA, REVERT & LEAVE / & SWITCH the carnelian plate, in a
        /// band a universe capsule tall.</summary>
        static void PopCzGuard(State st, Transform root, bool port)
        {
            root.TryGetComponent(out Image dim);
            var sheet = root.Find("Sheet");
            if (sheet == null) return;
            // PaintPlate(gold) made a gold plate under the marker: the words would sit on gold
            var face = sheet.Find("CosmosFace");
            if (face != null) face.gameObject.SetActive(false);
            if (sheet.TryGetComponent(out Image img)) PopCzPanel(img, 26f, dim, dim != null ? dim.color.a : -1f, sky: true);
            var texts = 0;
            var bandH = CosmosPaint.CapsuleMin(port);
            var pad = port ? 40f : 30f;   // the buttons sat on the bottom rim's inner line
            foreach (var c in PopCzKids(sheet))
            {
                if (c.TryGetComponent(out Text t))
                {
                    if (texts++ == 0)
                    {
                        PopCzTitle(t, Mathf.RoundToInt(CosmosPaint.HeadSize(port) * .62f));
                        continue;
                    }

                    // the deck's counts and the 40–60 rule: wrapped copy with figures (Cairo: the caption face draws 1 and 0 as
                    // I and O, the display face has no dash), at the universe's sub-line size (26 px in an 864 x 889 sheet
                    // read small), centred between the title and the buttons (it sat high over 200 px of empty sky)
                    PopCzSub(t, Mathf.RoundToInt(CosmosPaint.HeadSub(port) * 1.1f));
                    PopCzFigures(t, true);
                    t.lineSpacing = PopCzLineSpacing(t, 1.5f);
                    t.horizontalOverflow = HorizontalWrapMode.Wrap;
                    t.verticalOverflow = VerticalWrapMode.Overflow;
                    t.alignment = TextAnchor.MiddleCenter;
                    var br = t.rectTransform;
                    br.anchorMin = new Vector2(br.anchorMin.x, 0f);
                    br.offsetMin = new Vector2(br.offsetMin.x, pad + bandH + 12f);
                }
                else if (c.TryGetComponent(out Button b))
                {
                    PopCzChip(b, PopCzLookOf(b), CosmosPaint.CapsuleSize(port));
                    var rt = (RectTransform)c;
                    rt.anchorMin = new Vector2(rt.anchorMin.x, 0f);
                    rt.anchorMax = new Vector2(rt.anchorMax.x, 0f);
                    rt.offsetMin = new Vector2(rt.offsetMin.x, pad);
                    rt.offsetMax = new Vector2(rt.offsetMax.x, pad + bandH);
                }
            }

            if (sheet is RectTransform srt)
            {
                try { PopCzGuardCracks(srt); }
                catch (Exception ex)
                {
                    Debug.LogWarning("[WRLDZ MenuV6] deck guard cracks refit skipped: " + ex.Message);
                }

                PopCzGuardBadges(st, root, srt);
            }
        }

        /// <summary>
        /// q9o4: the guard slate's window of the universe (CosmosPaint.SlateSky) grows two small Tesla cracks from its sides at
        /// fixed places (.16 and .84 of its height). On DECK INCOMPLETE they ran into the "D" of the title (portrait) and ended
        /// at REVERT &amp; LEAVE's top-right corner (both plans). For this slate only they are grown again from the same sides,
        /// same seed, width, arms and timing, at the first place (nearest the old one, the longest reach first) whose every
        /// branch keeps clear of the title's words, the body's lines and the two buttons; a side with no such place has none.
        /// </summary>
        static void PopCzGuardCracks(RectTransform sheet)
        {
            var clip = sheet.Find("SlateSky") as RectTransform;
            var old = clip != null ? clip.Find("TeslaCracks") : null;
            if (old == null) return;
            var cr = clip.rect;
            float w = cr.width, h = cr.height;
            if (w < 32f || h < 32f) return;   // a window not laid out: SlateSky's own fallback stays
            var sh = CosmosShaders.Get(TeslaCracks.ShaderName);
            if (sh == null) return;

            // the keep-outs in the window's stage px (x right, y down), each with its margin: a crack ends 40 px before the
            // words it points at (one ending just short of the "D" still read as running into it), 24 px round the buttons
            var keep = new List<Rect>();
            var texts = 0;
            foreach (var c in PopCzKids(sheet))
            {
                if (c.TryGetComponent(out Text t) && t.enabled)
                {
                    var r = PopCzWordsIn(t, clip, texts++ > 0);
                    if (r.width > 0f) keep.Add(Rect.MinMaxRect(r.xMin - 40f, r.yMin - 14f, r.xMax + 40f, r.yMax + 14f));
                }
                else if (c.TryGetComponent(out Button _) && c is RectTransform brt)
                    keep.Add(PopCzOut(PopCzWindowRect(brt, clip), 24f));
            }

            const int seed = TeslaCracks.Seed + 17;   // SlateSky's
            var lens = new[] { .26f, .20f, .15f };   // SlateSky's reach first (left .26, right .24 of the width)
            var rLens = new[] { .24f, .20f, .15f };
            var lYs = new[] { .16f, .22f, .28f, .34f, .40f, .46f, .52f, .58f, .10f };
            var rYs = new[] { .84f, .78f, .72f, .66f, .60f, .54f, .48f, .90f };
            var lHs = new[] { 14f, 4f, -8f };
            var rHs = new[] { 194f, 184f, 172f };
            var terms = new List<TeslaCracks.Terminal>();
            var t1 = default(TeslaCracks.Terminal);
            var have1 = false;
            foreach (var len in lens)
            {
                foreach (var fy in lYs)
                {
                    foreach (var hd in lHs)
                    {
                        var t = new TeslaCracks.Terminal(0f, h * fy, hd, w * len, 13f, 2, 0f);
                        if (!PopCzCracksClear(TeslaCracks.Build(new[] { t }, seed, false), 0, keep)) continue;
                        t1 = t;
                        have1 = true;
                        break;
                    }

                    if (have1) break;
                }

                if (have1) break;
            }

            if (have1) terms.Add(t1);
            // the right side's branches follow the left's in the one random stream (as SlateSky built them): tried with it
            var first = have1 ? TeslaCracks.Build(new[] { t1 }, seed, false).Count : 0;
            var done2 = false;
            foreach (var len in rLens)
            {
                foreach (var fy in rYs)
                {
                    foreach (var hd in rHs)
                    {
                        var t = new TeslaCracks.Terminal(w, h * fy, hd, w * len, 12f, 2, .12f);
                        var pair = have1 ? new[] { t1, t } : new[] { t };
                        if (!PopCzCracksClear(TeslaCracks.Build(pair, seed, false), first, keep)) continue;
                        terms.Add(t);
                        done2 = true;
                        break;
                    }

                    if (done2) break;
                }

                if (done2) break;
            }

            old.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(old.gameObject);
            if (terms.Count > 0)
                TeslaCracks.CreateWith(clip, sh, new Rect(0f, 0f, w, h), terms.ToArray(), seed, !WrldzTheme.BatterySaver);
        }

        /// <summary>Every branch from index <paramref name="from"/> on keeps out of the keep-outs (its points and the middles of
        /// its segments, each widened by the branch's half width).</summary>
        static bool PopCzCracksClear(List<TeslaCracks.Branch> branches, int from, List<Rect> keep)
        {
            for (var i = from; i < branches.Count; i++)
            {
                var b = branches[i];
                for (var k = 0; k < b.P.Count; k++)
                {
                    var r = b.W[k] * .5f + 2f;
                    if (PopCzHits(b.P[k], r, keep)) return false;
                    if (k > 0 && PopCzHits((b.P[k] + b.P[k - 1]) * .5f, r, keep)) return false;
                }
            }

            return true;
        }

        static bool PopCzHits(Vector2 p, float r, List<Rect> keep)
        {
            foreach (var k in keep)
                if (p.x > k.xMin - r && p.x < k.xMax + r && p.y > k.yMin - r && p.y < k.yMax + r)
                    return true;
            return false;
        }

        /// <summary>A node's rect in a window's stage px (x right, y down from its top-left).</summary>
        static Rect PopCzWindowRect(RectTransform rt, RectTransform window)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var a = window.InverseTransformPoint(c[0]);
            var b = window.InverseTransformPoint(c[2]);
            var wr = window.rect;
            float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x), y0 = Mathf.Min(a.y, b.y), y1 = Mathf.Max(a.y, b.y);
            return Rect.MinMaxRect(x0 - wr.xMin, wr.yMax - y1, x1 - wr.xMin, wr.yMax - y0);
        }

        /// <summary>Where a Text's words are drawn in a window's stage px: its box narrowed to its widest line (by its alignment)
        /// and, for <paramref name="wrapped"/> copy, lowered to its lines' height (by its alignment).</summary>
        static Rect PopCzWordsIn(Text t, RectTransform window, bool wrapped)
        {
            var box = PopCzWindowRect(t.rectTransform, window);
            var own = t.rectTransform.rect;
            if (box.width <= 0f || own.width <= 0f) return box;
            var s = box.width / own.width;   // window px per the Text's units
            var sp = t.TryGetComponent(out LetterSpacingEffect ls) ? ls.Spacing : 0f;
            var lineW = 0f;
            foreach (var line in (t.text ?? "").Split('\n'))
                lineW = Mathf.Max(lineW, PopCzMeasure(t, line, t.fontSize) + sp * line.Length + PopCzOver(t));
            var wDraw = Mathf.Min(box.width, lineW * s);
            var hAlign = (int)t.alignment % 3;
            var x0 = box.xMin + (box.width - wDraw) * hAlign * .5f;
            var hDraw = box.height;
            var y0 = box.yMin;
            if (wrapped)
            {
                hDraw = Mathf.Min(box.height, t.preferredHeight * s);
                var vAlign = (int)t.alignment / 3;   // 0 upper, 1 middle, 2 lower (y down: from the top)
                y0 = box.yMin + (box.height - hDraw) * vAlign * .5f;
            }

            return new Rect(x0, y0, wDraw, hDraw);
        }

        /// <summary>
        /// q9o4: the pool's badges (a tile's "×n" own badge, its MAX / LIMIT badge) that the guard slate's bottom or top edge
        /// runs through: portrait's bottom rim sliced the first row's "×3" / "×10002" in half (their lower 11 px showing as
        /// half-glyphs). Those go clear while the guard is up (the pool cannot scroll under its dim) and come back exactly as
        /// they were when it goes (<see cref="PopCzHideHold"/>).
        /// </summary>
        static void PopCzGuardBadges(State st, Transform root, RectTransform sheet)
        {
            var hall = st?.Hall?.Hall;
            var grid = st?.PoolGrid;
            if (hall == null || grid == null || root == null) return;
            var g = DeckFlight.StageRectOf(hall, sheet);
            if (g.width <= 0f || g.height <= 0f) return;
            var hold = UiFoundation.GetOrAdd<PopCzHideHold>(root.gameObject);
            for (var i = 0; i < grid.childCount; i++)
            {
                var tile = grid.GetChild(i);
                if (!tile.gameObject.activeInHierarchy) continue;
                foreach (var n in new[] { "Own", "Badge" })
                {
                    if (tile.Find(n) is not RectTransform b || !b.gameObject.activeInHierarchy) continue;
                    var r = DeckFlight.StageRectOf(hall, b);
                    if (r.width <= 0f || r.xMax <= g.xMin || r.xMin >= g.xMax) continue;
                    var acrossBottom = r.yMin < g.yMax + 1f && r.yMax > g.yMax - 3f;
                    var acrossTop = r.yMin < g.yMin + 3f && r.yMax > g.yMin - 1f;
                    if (acrossBottom || acrossTop) hold.Hide(b.gameObject);
                }
            }
        }

        /// <summary>The card action menu (the other session's ShowCardActionMenu, found by the BodyHost watcher): an opaque
        /// slate, the card's name in the display face, its stats and counts in figures, +1 / +3 gold, −1 carnelian, DETAILS
        /// glass (the kinds its builder gave them).</summary>
        static void PopCzActionMenu(Transform menu, bool port)
        {
            if (menu.TryGetComponent(out Image img)) PopCzPanel(img, 22f);
            var texts = 0;
            // the info lines at the universe's sub-line size: at the caption size (18 / 24 px) they left a 1236 px slate
            // mostly empty, and the grey of the notes read poorly
            var stat = Mathf.RoundToInt(CosmosPaint.HeadSub(port) * 1.1f);
            var note = Mathf.RoundToInt(CosmosPaint.HeadSub(port) * .95f);
            foreach (var c in PopCzKids(menu))
            {
                if (c.TryGetComponent(out Text t))
                {
                    if (texts++ == 0)
                    {
                        PopCzTitle(t, Mathf.RoundToInt(CosmosPaint.HeadSize(port) * .5f));
                        continue;
                    }

                    // the stats line warm, the notes cream; "ATK 1200 · DEF 800 · LV 4", "Owned: 2 · At Home: 1" in Barlow's
                    // figures (it has the dot), the words-only notes in the caption face
                    PopCzSub(t, texts == 2 ? stat : note, texts == 2);
                    PopCzFigures(t, false);
                }
                else if (c.TryGetComponent(out Button b))
                {
                    PopCzMinusSafe(PopCzLabelOf(b));
                    PopCzChip(b, PopCzLookOf(b), CosmosPaint.CapsuleSize(port));
                }
            }
        }

        /// <summary>"−1 REM": the owner's display face has no minus sign (U+2212), so the word fell to Barlow beside its siblings
        /// in the display face. q9o3: its hyphen-minus drew as a short stub with a wide gap ("- 1 REM", weaker than the "+" of
        /// "+1 ADD"). The face's own full-width minus U+FF0D is the "+"'s cross bar exactly (measured on the face: x .008-.768
        /// em, .095 em thick, centred .36 em over the baseline; 99.7 % of its ink lies on the "+"), on a full-width advance
        /// (1.078 em against the "+"'s .838): <see cref="PopCzMinusKern"/> closes the words after it up by the difference, so
        /// "−1 REM" sets as "+1 ADD" and "+3 MAX" do. Only where that face is the display face (the open face, Barlow, has
        /// the minus itself). The words read the same.</summary>
        static void PopCzMinusSafe(Text t)
        {
            if (t == null || string.IsNullOrEmpty(t.text) || t.text.IndexOf('−') < 0) return;
            AnimeType.Display(out var local);
            if (!local) return;
            t.text = t.text.Replace('−', PopCzMinusKern.Minus);
            UiFoundation.GetOrAdd<PopCzMinusKern>(t.gameObject);
        }

        /// <summary>MORE OPTIONS: the column on an opaque glass slate between the hall's header and its thumb band (BuildActions'
        /// stage-wide layout ran over both; the status line it reports in, the inscription and the Scale stay in view), its
        /// controls scaled into the slate, the rows glass cells without their coloured bar (CLEAR DECK carnelian), the close a
        /// glass plate with a drawn X, the name field a glass well.</summary>
        static void PopCzActions(State st, RectTransform phase, bool port)
        {
            if (phase.Find("PopCzSlate") != null) return;
            var kids = PopCzKids(phase);
            var stage = st.Hall.Hall.StageRect;
            float x0 = 1f, y0 = 1f, x1 = 0f, y1 = 0f;
            foreach (var c in kids)
            {
                if (c is not RectTransform rt) continue;
                x0 = Mathf.Min(x0, rt.anchorMin.x);
                y0 = Mathf.Min(y0, rt.anchorMin.y);
                x1 = Mathf.Max(x1, rt.anchorMax.x);
                y1 = Mathf.Max(y1, rt.anchorMax.y);
            }

            if (x1 > x0 && y1 > y0)
            {
                var pad = port ? 24f : 18f;
                var col = PopCzActionsColumn(st, pad);
                if (col.width < pad * 8f || col.height < pad * 8f)
                {
                    // no room between the bands (a plan without them): the slate goes round the controls where they are
                    var l = Mathf.Max(0f, x0 * stage.width - pad);
                    var r = Mathf.Min(stage.width, x1 * stage.width + pad);
                    var top = Mathf.Max(0f, (1f - y1) * stage.height - pad);
                    var bot = Mathf.Min(stage.height, (1f - y0) * stage.height + pad);
                    col = new Rect(l, top, r - l, bot - top);
                }

                var slate = PopCzSlateAt(phase, "PopCzSlate", col, stage, 26f, true, 0);
                slate.raycastTarget = true;   // a sheet: a tap on its glass stays on it
                // the controls keep their own layout, scaled from the span they had into the slate, pad in from its rim
                // (anchors only: BuildActions places every one by anchors, offsets zero)
                var ix0 = (col.x + pad) / stage.width;
                var ix1 = (col.xMax - pad) / stage.width;
                var iy0 = 1f - (col.yMax - pad) / stage.height;
                var iy1 = 1f - (col.y + pad) / stage.height;
                foreach (var c in kids)
                {
                    if (c is not RectTransform rt) continue;
                    rt.anchorMin = new Vector2(PopCzMap(rt.anchorMin.x, x0, x1, ix0, ix1), PopCzMap(rt.anchorMin.y, y0, y1, iy0, iy1));
                    rt.anchorMax = new Vector2(PopCzMap(rt.anchorMax.x, x0, x1, ix0, ix1), PopCzMap(rt.anchorMax.y, y0, y1, iy0, iy1));
                }
            }

            var labels = new List<Text>();
            foreach (var c in kids)
            {
                if (c.TryGetComponent(out Text t)) labels.Add(t);
                else if (c.TryGetComponent(out InputField f)) PopCzField(f, CosmosPaint.CapsuleSize(port));
                else if (c.name == "DeckRow" && c.TryGetComponent(out Button row)) PopCzRow(row, port);
                else if (c.TryGetComponent(out Button x)) PopCzCloseX(x);
            }

            if (labels.Count == 1)
            {
                PopCzSub(labels[0], Mathf.RoundToInt(CosmosPaint.CaptionSize(port) * 1.2f));   // "No deck selected."
                return;
            }

            if (labels.Count > 0) PopCzTitle(labels[0], Mathf.RoundToInt(CosmosPaint.HeadSize(port) * .7f));
            if (labels.Count < 2) return;
            // "Main n/60 · Ex · Side · duel-ready": a one-liner with figures and the dot (Barlow), green when legal as before
            var sub = labels[1];
            var boxes = st.Inv?.deckBoxes;
            var m = boxes != null && boxes.Length > 0 ? boxes[ClampDeck(st)]?.main?.Length ?? 0 : 0;
            var legal = m >= TcgRules.MainDeckMin && m <= TcgRules.MainDeckMax;   // BuildActions' own test
            PopCzSub(sub, Mathf.RoundToInt(CosmosPaint.CaptionSize(port) * 1.1f));
            PopCzFigures(sub, false);
            sub.color = legal ? PopCzOk : HallRubric;
        }

        /// <summary>MORE OPTIONS' column (stage px): from under the header's lowest piece (the cartouche, the status line and
        /// the inscription, the Scale and its legality line) down to the thumb band, at the band's width, <paramref name="pad"/>
        /// clear of both. Portrait's safe-area bands are read off their containers (the header's shift is taken whole: it
        /// only ever moves the column's top down).</summary>
        static Rect PopCzActionsColumn(State st, float pad)
        {
            var h = st.Hall;
            var spec = h.Spec;
            var stage = h.Hall.StageRect;
            var top = 0f;
            foreach (var k in new[] { "dhead", "dname", "auto", "ma", "maSt" })
            {
                var r = spec.El(k);
                if (r.height > 0f) top = Mathf.Max(top, r.yMax);
            }

            var bar = spec.El("tbar");
            var bot = bar.height > 0f ? bar.y : stage.height;
            var x0 = bar.width > 0f ? bar.x : pad;
            var x1 = bar.width > 0f ? bar.xMax : stage.width - pad;
            var well = h.Hall.BodyWell;
            if (well != null)
            {
                if (well.Find("Safe_header") is RectTransform hb) top += Mathf.Max(0f, -hb.anchoredPosition.y);
                if (well.Find("Safe_band") is RectTransform bb) bot -= Mathf.Max(0f, bb.anchoredPosition.y);
            }

            top += pad;
            bot -= pad;
            return new Rect(x0, top, x1 - x0, Mathf.Max(0f, bot - top));
        }

        static float PopCzMap(float v, float a0, float a1, float b0, float b1) => b0 + (v - a0) / (a1 - a0) * (b1 - b0);

        static void PopCzRow(Button row, bool port)
        {
            // PlaceDeckRow's highlight: teal (.05, .32, .42), the others (.10, .12, .18)
            var lit = row.TryGetComponent(out Image img) && img.color.g > .25f;
            var texts = new List<Text>();
            foreach (var c in PopCzKids(row.transform))
                if (c.TryGetComponent(out Text t))
                    texts.Add(t);
            // CLEAR DECK empties the deck: the carnelian plate it wears in the deck menu (OpenDeckContextMenu's Danger tier)
            var danger = !lit && texts.Count > 0 &&
                         string.Equals((texts[0].text ?? "").Trim(), "CLEAR DECK", StringComparison.OrdinalIgnoreCase);
            var look = danger ? CosmosPlate.Style.Danger : CosmosPlate.Style.Glass;
            PopCzCell(row, lit, 12f, look);
            var bar = row.transform.Find("Bar");
            if (bar != null) bar.gameObject.SetActive(false);
            if (texts.Count > 0)
            {
                PopCzWord(texts[0], CosmosPaint.CapsuleSize(port), look);
                if (lit) texts[0].color = AnimeType.WarmGold;
            }

            if (texts.Count > 1)
            {
                // the hint ("open builder", "remove all cards") in the caption face's small caps read about 15 px tall
                PopCzSub(texts[1], Mathf.RoundToInt(CosmosPaint.CaptionSize(port) * 1.15f), lit);
                if (!lit) texts[1].color = PopCzQuiet;
            }

            if (texts.Count > 2)
            {
                // ">" drawn: the faces draw no bold chevron
                texts[2].enabled = false;
                PopCzChevron(row.transform, texts[2].rectTransform);
            }
        }

        // ------------------------------------------------------------------ the deck switcher rows

        /// <summary>
        /// The deck rows on one glass slate (q9o3: the tab row showed through the gap between two rows). q9o4: the q9o3 backing
        /// was a rimless dark slab 7 px round the rows that cut the altar's rim, the tab row and the curve bars as if by
        /// accident. Now it is a hall slate (opaque glass, the gold filament, the rows' own 8 px corner cut) lying exactly on
        /// the rows' union: its rim is the rows' outer rims (the two draw as one line), between the rows its glass and its
        /// straight sides join them into one list. It reaches no further than the rows, so the tab or bar it would half
        /// cover is hidden while it is open (<see cref="PopCzTabsUnder"/>). It takes no taps.
        /// </summary>
        static void PopCzDropBack(Transform host)
        {
            var old = host.Find("PopCzDropBack");
            CosmosPlate p = null;
            if (old != null && !old.TryGetComponent(out p)) UnityEngine.Object.DestroyImmediate(old.gameObject);   // q9o3's flat slab
            if (p == null)
            {
                var go = new GameObject("PopCzDropBack", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate),
                    typeof(LayoutElement));
                go.transform.SetParent(host, false);
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                p = go.GetComponent<CosmosPlate>();
                p.raycastTarget = false;
                SanctuaryPainted.Tag(p, "DeckPopupCosmos");
            }

            p.transform.SetAsFirstSibling();
            var rt = p.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            p.Look = CosmosPlate.Style.Glass;
            p.Chamfer = 8f;   // PopCzDropRow's cut: the outer corners coincide with the first and last rows'
            p.RimPx = 2f;
            p.RimOnly = false;
            p.Lit = false;
            p.color = new Color(1f, 1f, 1f, 1f / CosmosPaint.GlassFill.a);   // opaque glass (the vertex alpha clamps)
            p.SetVerticesDirty();
            // q9o3 fix-up: it rises in with the rows (the rows ease up from 46 px low at alpha 0): placed now, before it draws
            var follow = UiFoundation.GetOrAdd<PopCzDropFollow>(p.gameObject);
            follow.enabled = true;
            follow.Sync();
        }

        static void PopCzDropRow(Transform row, bool lit)
        {
            Component host = row.TryGetComponent(out Button b) ? b : row.GetComponent<Image>();
            var p = PopCzCell(host, lit, 8f);
            if (p != null)
            {
                p.color = new Color(1f, 1f, 1f, 1f / CosmosPaint.GlassFill.a);   // opaque glass (the vertex alpha clamps)
                p.SetVerticesDirty();
            }

            // P7 (nothing shows through a row): the row's own Image stays enabled and opaque, as the smoke check reads it, but
            // draws nothing: its square would fill the plate's chamfered corners (the opaque plate already hides what is
            // behind). It keeps its taps (a raycast reads the rect, not the mesh).
            if (row.TryGetComponent(out Image img))
            {
                img.sprite = UiFoundation.WhiteSprite();
                img.type = Image.Type.Simple;
                var g = CosmosPaint.GlassFillLow;
                img.color = new Color(g.r, g.g, g.b, 1f);
                if (!img.TryGetComponent(out PopCzNoDraw _)) img.gameObject.AddComponent<PopCzNoDraw>();
            }
        }

        /// <summary>A deck row's name and count in the universe's faces, then HallStyleDropdown's layout again in those faces
        /// (the count right-aligned 12 px in, the name from the emblem to 10 px before it, shrunk a little, then cut with an
        /// ellipsis: the P6 rule), so neither runs into the other.</summary>
        static void PopCzDropWords(State st, RectTransform row, Text nameT, Text cntT, bool selected, int namePx, int cntPx)
        {
            // the whole name again: the stone fit may have cut it for its own face
            if (int.TryParse(row.name.Substring("DeckBox_".Length), out var idx) && st.Inv != null)
            {
                var full = st.Inv.DeckBoxDisplayName(idx);
                if (!string.IsNullOrEmpty(full)) nameT.text = full;
            }

            PopCzWord(nameT, namePx, CosmosPlate.Style.Glass, fit: false);
            nameT.color = selected ? AnimeType.Cream : PopCzQuiet;
            nameT.alignment = TextAnchor.MiddleLeft;
            // the count in Barlow Condensed's figures: the display face's figures (SubFigures) ran wide, "40 MAIN" took 98 of
            // a 343 px row and the name was cut to "Burning M…"
            PopCzLine(cntT, cntPx, selected ? AnimeType.WarmGold : PopCzQuiet);
            cntT.alignment = TextAnchor.MiddleRight;
            var rowW = row.rect.width;
            if (rowW <= 1f) return;
            const float pad = 12f, gap = 10f, nameX0 = .20f;   // the emblem keeps .02-.18
            var cntW = PopCzWidth(cntT) + 4f;
            var cx0 = Mathf.Clamp01((rowW - pad - cntW) / rowW);
            FloatingPanel.Place(cntT.rectTransform, cx0, .12f, Mathf.Clamp01((rowW - pad) / rowW), .88f);
            var nameW = Mathf.Max(20f, (cx0 - nameX0) * rowW - gap);
            FloatingPanel.Place(nameT.rectTransform, nameX0, .08f, Mathf.Clamp(nameX0 + nameW / rowW, nameX0, 1f), .92f);
            // shrunk further before a cut (portrait's "Burning Metal" fits whole at 24 of 34 px); a name still too wide is cut
            // with three periods: the display face draws "…" at mid-height, where it read as "···"
            TextFx.FitWidth(nameT, nameW, Mathf.Max(12, Mathf.FloorToInt(namePx * .68f)));
            var whole = nameT.text ?? "";
            for (var n = whole.Length - 1; n > 1 && PopCzWidth(nameT) > nameW; n--)
                nameT.text = whole.Substring(0, n).TrimEnd() + "...";
        }

        // ------------------------------------------------------------------ the inspect sheet and DRAW 5 (DeckSheets)

        static void PopCzInspectSheet(State st, bool port)
        {
            var h = st.Hall;
            var sheet = h.InspectSheet;
            if (sheet?.Root == null || sheet.Content == null) return;
            var spec = h.Spec;
            var stage = h.Hall.StageRect;
            var c = sheet.Content;
            PopCzSheetChrome(sheet.Root.Find("Clip/Sheet"), spec.Inspect, stage);
            PopCzSnapOnOpen(st, sheet.Root, spec.Inspect);
            // the card's frame: a gold filament round the art (the art itself is the card's), 6 px out so its corner cut
            // clears the art's corners (PopCzFrame)
            var bf = PopCzImage(c, "BigFrame");
            if (bf != null) bf.enabled = false;
            var big = spec.El("big");
            var art = c.Find("Art");
            if (big.width > 0f)
                PopCzRimAt(c, "PopCzArtRim", PopCzOut(big, 6f), stage, 8f, art != null ? art.GetSiblingIndex() + 1 : -1);
            PopCzTab(PopCzText(c, "TabText"), PopCzImage(c, "TabOn"), stage, port);
            PopCzTitle(h.InspName, Mathf.RoundToInt(CosmosPaint.HeadSize(port) * .62f));
            // the type line and "owned" in Barlow's figures (LV, ATK / DEF and the dot)
            PopCzLine(h.InspType, CosmosPaint.CaptionSize(port), AnimeType.WarmGold);
            PopCzLine(h.InspOwned, CosmosPaint.CaptionSize(port), PopCzQuiet);
            if (h.InspDesc != null)
            {
                // the card's text is wrapped copy that nearly always holds figures (ATK, levels, counts, "30,000 years"): Cairo
                // 500 (rule 10), as the stone set it. The caption face drew 30,000 as "3O,OOO" and whole effects in small caps.
                // Set once here: ShowHallInspect changes the words only, and its layout rebuild measures them in this face.
                var px = CosmosPaint.CaptionSize(port);
                PopCzSub(h.InspDesc, px);
                var body = MenuV6Art.Font("Cairo-500");
                if (body != null) h.InspDesc.font = body;
                h.InspDesc.lineSpacing = PopCzLineSpacing(h.InspDesc, 1.4f);   // Cairo's own line is 1.9 em tall
            }

            var act = port ? 22 : 18;
            if (h.InspMinus != null)
            {
                PopCzFace(h.InspMinus, CosmosPlate.Style.Glass, 10f, "Plate");
                PopCzWord(PopCzText(h.InspMinus.transform, "Label"), port ? 34 : 30, CosmosPlate.Style.Glass);
            }

            if (h.InspPlus != null)
            {
                // the gold +1; HallTick's pulse and press (insp_pl / _p50 / _p100 / _press) light a second, lit gold plate
                PopCzFace(h.InspPlus, CosmosPlate.Style.Gold, 12f, "Plate", "Pulse50", "Pulse100", "Pressed");
                if (!h.InspPlus.TryGetComponent(out PopCzPlusGlow glow)) glow = h.InspPlus.gameObject.AddComponent<PopCzPlusGlow>();
                glow.St = st;
                glow.Glow = PopCzGlowPlate(h.InspPlus.transform);
                glow.Ring = PopCzPulseRing(h.InspPlus.transform);
                PopCzPlusWords(h, port, letter: true);
            }

            if (h.InspObtain != null)
            {
                // the bazaar tablet stays; "OBTAIN · PREMIUM STORE" fitted to its plate
                PopCzFace(h.InspObtain, CosmosPlate.Style.Glass, 10f, "Plate");
                PopCzWord(PopCzText(h.InspObtain.transform, "Label"), act, CosmosPlate.Style.Glass, minShare: .5f);
            }

            var inDeck = c.Find("InThisDeck") as RectTransform;
            if (inDeck != null) PopCzInDeck(h, inDeck, act, port, stage);
        }

        /// <summary>IN THIS DECK n: a glass plate, the words in the display face, the count in Barlow's figures in its own
        /// column at the plate's right end (the words keep clear of it).</summary>
        static void PopCzInDeck(HallState h, RectTransform node, int px, bool port, Rect stage)
        {
            PopCzFace(node, CosmosPlate.Style.Glass, 10f, "Plate");
            var inr = PopCzRectOf(node, stage);
            const float room = 26f;
            var nx = inr.xMax - 10f - room;
            var lab = PopCzText(node, "Label");
            if (lab != null)
            {
                var lr = PopCzRectOf(lab.rectTransform, inr);
                MenuV6Layout.Place(lab.rectTransform, new Rect(lr.x, lr.y, Mathf.Max(20f, nx - 6f - lr.x), lr.height), inr);
                PopCzWord(lab, px, CosmosPlate.Style.Glass, minShare: .5f);
                lab.alignment = TextAnchor.MiddleLeft;
            }

            var n = h.InspInDeck;
            if (n == null) return;
            var nr = PopCzRectOf(n.rectTransform, inr);
            PopCzLine(n, port ? 26 : 22, AnimeType.WarmGold);
            MenuV6Layout.Place(n.rectTransform, new Rect(nx, nr.y, room, nr.height), inr);
            n.alignment = TextAnchor.MiddleCenter;
            n.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        static void PopCzDrawFive(State st, bool port)
        {
            var h = st.Hall;
            var root = h.DrawFive != null ? h.DrawFive.Root : null;
            if (root == null) return;
            var spec = h.Spec;
            var stage = h.Hall.StageRect;
            var rect = RJ.R(RJ.D(spec.D("draw5"), "geo"), "rect");
            if (rect.width <= 0f) rect = spec.Inspect;   // DrawFiveSheet.Build's own fallback
            var inner = root.transform.Find("Clip/Sheet");
            var c = inner != null ? inner.Find("Content") : null;
            if (c == null) return;
            PopCzSheetChrome(inner, rect, stage);
            PopCzSnapOnOpen(st, root.transform, rect);
            var again = c.Find("DrawAgain") as RectTransform;
            if (again != null)
            {
                // its words were refit to 13 px in the 106 px line box of a 134 px capsule: the capsule 36 px wider toward the
                // sub-line, its words across it (below)
                var gr = PopCzStageOf(again, stage);
                MenuV6Layout.Place(again, new Rect(gr.x - 36f, gr.y, gr.width + 36f, gr.height), stage);
            }

            var againX = again != null ? PopCzRectOf(again, stage).x : rect.xMax - 24f;
            // the header: DRAW 5 in the display face (its box widened: it was the stone face's line), its underline a gold
            // rule, the sub-line right after it in the caption face
            var title = PopCzText(c, "Title");
            var tr = title != null ? PopCzRectOf(title.rectTransform, stage) : Rect.zero;
            var tw = 0f;
            if (title != null)
            {
                MenuV6Layout.Place(title.rectTransform, new Rect(tr.x, tr.y, Mathf.Max(tr.width, againX - 16f - tr.x), tr.height), stage);
                PopCzTitle(title, Mathf.RoundToInt(CosmosPaint.HeadSize(port) * .5f));
                tw = PopCzWidth(title) + 6f;   // the keyline and the slant reach past the glyphs
                PopCzUnderline(PopCzImage(c, "TabOn"), tr.x, tw - 6f, stage);
            }

            var sub = PopCzText(c, "Sub");
            if (sub != null)
            {
                var sr = PopCzRectOf(sub.rectTransform, stage);
                var sx = title != null ? tr.x + tw + 22f : sr.x;
                MenuV6Layout.Place(sub.rectTransform, new Rect(sx, sr.y, Mathf.Max(40f, againX - 16f - sx), sr.height), stage);
                var px = Mathf.RoundToInt(CosmosPaint.CaptionSize(port) * .9f);
                PopCzSub(sub, px);
                sub.color = PopCzQuiet;
                sub.horizontalOverflow = HorizontalWrapMode.Overflow;
                DuelTextFit.Attach(sub, px, Mathf.Max(8, Mathf.RoundToInt(px * .6f)));
            }

            // the five cards: a thin gold rim each instead of the House of Life frame shot, 5 px out (clear of the cards'
            // corners, and of DRAW AGAIN over the last card in portrait); their names in the caption face, a name with a
            // digit in figures (it follows each deal)
            var nm = Mathf.RoundToInt(CosmosPaint.CaptionSize(port) * .85f);
            // a long name ("Gear Golem the Moving Fortress") overflowed its card-wide box at 9 px: the boxes reach into the
            // gaps between the cards (6 px apart)
            var c0 = c.Find("Card0") as RectTransform;
            var c1 = c.Find("Card1") as RectTransform;
            var reach = c0 != null && c1 != null
                ? Mathf.Clamp((PopCzRectOf(c1, stage).x - PopCzRectOf(c0, stage).xMax - 6f) * .5f, 0f, 24f)
                : 0f;
            for (var i = 0; i < 5; i++)
            {
                var frame = PopCzImage(c, "Frame" + i);
                if (frame != null) frame.enabled = false;
                if (c.Find("Card" + i) is RectTransform card)
                    PopCzRimAt(c, "PopCzRim" + i, PopCzOut(PopCzRectOf(card, stage), 5f), stage, 6f, card.GetSiblingIndex() + 1);
                var name = PopCzText(c, "Name" + i);
                if (name == null) continue;
                if (reach > 0f)
                {
                    var nr = PopCzStageOf(name.rectTransform, stage);
                    MenuV6Layout.Place(name.rectTransform, new Rect(nr.x - reach, nr.y, nr.width + 2f * reach, nr.height), stage);
                }

                PopCzSub(name, nm, false, true);
                name.color = PopCzQuiet;
                // one line still fell to 9 px for it (a 150 px box): one line while it reads (3/4 of the size), else two lines
                // in the room under the card (PopCzNameRoom), else one line at the old floor; it follows each deal
                var nfit = UiFoundation.GetOrAdd<PopCzNameFit>(name.gameObject);
                var nbox = PopCzStageOf(name.rectTransform, stage);
                nfit.Base = nm;
                nfit.Min1 = Mathf.RoundToInt(nm * .75f);
                nfit.Floor = Mathf.Max(9, Mathf.RoundToInt(nm * .6f));
                nfit.Tracking = name.TryGetComponent(out LetterSpacingEffect nls) ? nls.Spacing : 0f;
                nfit.Mid0 = nbox.center.y;
                nfit.H0 = nbox.height;
            }

            PopCzNameRoom(c, rect.yMax, stage);

            if (again != null)
            {
                PopCzFace(again, CosmosPlate.Style.Glass, 10f, "Plate");
                var label = PopCzText(again, "Label");
                if (label != null)
                {
                    var lr = label.rectTransform;
                    lr.anchorMin = Vector2.zero;
                    lr.anchorMax = Vector2.one;
                    lr.offsetMin = new Vector2(12f, 2f);
                    lr.offsetMax = new Vector2(-12f, -2f);
                    label.alignment = TextAnchor.MiddleCenter;
                }

                PopCzWord(label, port ? 24 : 20, CosmosPlate.Style.Glass);
            }
        }

        /// <summary>A DeckSheet's chrome: the baked plate (navy body, lapis band) goes clear and stays the sheet's tap catcher
        /// (the sheet is non-modal: nothing else is), an opaque glass slate sits at the sheet's rect, a gold rule where the band
        /// ended. Both are under the clip, so they unfurl and fold with it; the Puzzle clasp is untouched.</summary>
        static void PopCzSheetChrome(Transform inner, Rect rect, Rect stage)
        {
            if (inner == null) return;
            var at = 0;
            var plate = inner.Find("Plate");
            if (plate != null)
            {
                at = plate.GetSiblingIndex() + 1;
                if (plate.TryGetComponent(out Image pi)) pi.color = new Color(pi.color.r, pi.color.g, pi.color.b, 0f);
            }

            PopCzSlateAt(inner, "PopCzSlate", rect, stage, 22f, true, at);
            PopCzRule(inner, "PopCzHeadRule", new Rect(rect.x + 26f, rect.y + PopCzBand, rect.width - 52f, 2f), stage, .75f, at + 1);
        }

        /// <summary>Snaps a DeckSheet's slate onto the House of Life's slab each time the sheet opens (<see cref="PopCzSheetSnap"/>):
        /// the sheets are built before the editor's phase makes the slab, and DRAW 5 has no hook of its own when it opens.</summary>
        static void PopCzSnapOnOpen(State st, Transform root, Rect rect)
        {
            if (root == null) return;
            var snap = UiFoundation.GetOrAdd<PopCzSheetSnap>(root.gameObject);
            snap.St = st;
            snap.Rect = rect;
        }

        /// <summary>
        /// A DeckSheet over the House of Life (the inspect sheet, DRAW 5) on the House's own slab: its slate takes the slab's
        /// sides, bottom edge and corner cut (26), its top stays the sheet's, so the two gold rims draw as one (the sheet's
        /// rect sat 2-8 px inside the slab, or out past it in portrait: two parallel rims and nested chamfers). The sheet's clip
        /// (DeckSheet's RectMask2D, placed from the sheet's own rect every tick) opens by its padding as far as the slate
        /// reaches. A sheet not over the slab (another plan, the Actions phase) keeps its own rect.
        /// </summary>
        static void PopCzSnapSheet(State st, Transform root, Rect rect)
        {
            if (!PopCzOn(st) || root == null || rect.width <= 0f) return;
            var clip = root.Find("Clip") as RectTransform;
            var inner = clip != null ? clip.Find("Sheet") : null;
            var slate = inner != null ? inner.Find("PopCzSlate") as RectTransform : null;
            if (slate == null) return;
            var stage = st.Hall.Hall.StageRect;
            var r = rect;
            var chamfer = 22f;
            var house = PopCzHouseRect(st, stage);
            if (house.width > 0f && Mathf.Abs(house.xMin - rect.xMin) <= 24f && Mathf.Abs(house.xMax - rect.xMax) <= 24f &&
                house.yMin < rect.yMin && Mathf.Abs(house.yMax - rect.yMax) <= 40f)
            {
                r = Rect.MinMaxRect(house.xMin, rect.yMin, house.xMax, house.yMax);
                chamfer = 26f;   // HallCzSlab's
            }

            MenuV6Layout.Place(slate, r, stage);
            if (slate.TryGetComponent(out CosmosPlate p))
            {
                p.Chamfer = chamfer;
                p.SetVerticesDirty();
            }

            PopCzNameRoom(inner.Find("Content"), r.yMax, stage);   // DRAW 5's names: their room ends at the slate's new bottom
            if (inner.Find("PopCzHeadRule") is RectTransform rule)
                MenuV6Layout.Place(rule, new Rect(r.x + 26f, r.y + PopCzBand, r.width - 52f, 2f), stage);
            if (!clip.TryGetComponent(out RectMask2D mask)) return;
            // DeckSheet.Place's open clip: the sheet's rect, 2 px wider each side and 2 px taller at the top
            var left = Mathf.Max(0f, rect.x - 2f - r.xMin);
            var right = Mathf.Max(0f, r.xMax - (rect.xMax + 2f));
            var bottom = Mathf.Max(0f, r.yMax - rect.yMax);
            // RectMask2D pads in its canvas's units; the hall's layers are stage px under a scaled stage
            // (RectMask2D's own canvas is the outermost one; the clip may be switched off while the sheet is shut)
            var canvases = clip.GetComponentsInParent<Canvas>(true);
            var canvas = canvases.Length > 0 ? canvases[canvases.Length - 1] : null;
            var k = 1f;
            if (canvas != null && Mathf.Abs(canvas.transform.lossyScale.x) > 1e-5f)
                k = Mathf.Abs(clip.lossyScale.x / canvas.transform.lossyScale.x);
            mask.padding = new Vector4(-left * k, -bottom * k, -right * k, 0f);
        }

        /// <summary>
        /// DRAW 5's name boxes (those a <see cref="PopCzNameFit"/> fits): each runs from 4 px under its card's rim to 6 px
        /// above the slate's bottom edge (<paramref name="bottom"/>, stage px), centred on the line the names sat on or, when
        /// the bottom edge is the nearer, on the band's middle (the five share it: their cards share a row). A one-line name
        /// stays centred where it was; a two-line one has the band (landscape 31 px: two lines of 13 px). Run at build and
        /// again when the slate snaps onto the House of Life (its bottom moves).
        /// </summary>
        static void PopCzNameRoom(Transform content, float bottom, Rect stage)
        {
            if (content == null) return;
            for (var i = 0; i < 5; i++)
            {
                if (content.Find("Name" + i) is not RectTransform nt || !nt.TryGetComponent(out PopCzNameFit fit)) continue;
                if (content.Find("Card" + i) is not RectTransform card) continue;
                var nr = PopCzStageOf(nt, stage);
                var top = PopCzStageOf(card, stage).yMax + 9f;   // the card's rim sits 5 px out
                var bot = bottom - 6f;
                var mid = Mathf.Min(fit.Mid0, (top + bot) * .5f);
                var hgt = Mathf.Max(fit.H0, 2f * Mathf.Min(mid - top, bot - mid));
                MenuV6Layout.Place(nt, new Rect(nr.x, mid - hgt * .5f, nr.width, hgt), stage);
                fit.Fit();
            }
        }

        /// <summary>The House of Life's slab (HallCz_House, the hall chrome's) in stage px, or an empty rect.</summary>
        static Rect PopCzHouseRect(State st, Rect stage)
        {
            var body = st?.Hall?.Hall != null ? st.Hall.Hall.BodyHost : null;
            var phase = body != null ? body.Find("PhaseBody") : null;
            return phase != null && phase.Find("HallCz_House") is RectTransform house ? PopCzStageOf(house, stage) : Rect.zero;
        }

        /// <summary>
        /// A full sheet's rect (FILTERS, CHOOSE DECK ICON): MORE OPTIONS' column between the header's lowest piece and the
        /// thumb band, widened to the hall's slates beside it (the altar, the House of Life) so their rims do not show as
        /// slivers along its sides. The stone rects ran over the band (its words cut) and the header (DECK sliced in half).
        /// Its top stays under the header's lowest piece: in landscape (244) that falls between the tab words (202..238) and
        /// the active tab's underline (246..252), which it covers whole; a top below the tab row would cut the House's search
        /// band (250..312, the same width) through its words and chips. Empty when the plan has no room for it (the caller
        /// keeps its own rect).
        /// </summary>
        static Rect PopCzFullRect(State st, Transform phase)
        {
            var port = PopCzPort(st);
            var col = PopCzActionsColumn(st, port ? 24f : 18f);
            if (col.width < 240f || col.height < 240f) return Rect.zero;
            var stage = st.Hall.Hall.StageRect;
            foreach (var n in new[] { "HallCz_Altar", "HallCz_House" })
            {
                if (phase == null || phase.Find(n) is not RectTransform rt) continue;
                var r = PopCzStageOf(rt, stage);
                if (r.width <= 0f || r.yMax <= col.y || r.y >= col.yMax) continue;
                if (r.xMin < col.xMin && col.xMin - r.xMin <= 40f) col.xMin = r.xMin;
                if (r.xMax > col.xMax && r.xMax - col.xMax <= 40f) col.xMax = r.xMax;
            }

            return col;
        }

        /// <summary>The line spacing that sets <paramref name="t"/>'s lines <paramref name="em"/> of its size apart (Unity's
        /// lineSpacing scales the face's own line height).</summary>
        static float PopCzLineSpacing(Text t, float em)
        {
            var f = t != null ? t.font : null;
            if (f == null || f.fontSize <= 0 || f.lineHeight <= 0 || t.fontSize <= 0) return .74f;
            var natural = f.lineHeight * t.fontSize / (float)f.fontSize;
            return Mathf.Clamp(em * t.fontSize / natural, .5f, 1f);
        }

        /// <summary>The sheet's TEXT tab: a gold caption cap (its box widened for the caption face) and its underline a gold rule
        /// as long as the word.</summary>
        static void PopCzTab(Text tab, Image underline, Rect stage, bool port)
        {
            if (tab == null) return;
            var r = PopCzRectOf(tab.rectTransform, stage);
            MenuV6Layout.Place(tab.rectTransform, new Rect(r.x, r.y, Mathf.Max(r.width, 240f), r.height), stage);
            PopCzCap(tab, Mathf.RoundToInt(CosmosPaint.CapSize(port) * .82f));
            tab.alignment = TextAnchor.MiddleLeft;
            PopCzUnderline(underline, r.x, PopCzWidth(tab), stage);
        }

        static void PopCzUnderline(Image u, float x, float w, Rect stage)
        {
            if (u == null) return;
            var ur = PopCzRectOf(u.rectTransform, stage);
            u.sprite = UiFoundation.WhiteSprite();
            u.type = Image.Type.Simple;
            u.preserveAspect = false;
            var rim = CosmosPaint.Rim;
            u.color = new Color(rim.r, rim.g, rim.b, .9f);
            MenuV6Layout.Place(u.rectTransform, new Rect(x, ur.y + ur.height * .5f - 1f, Mathf.Max(8f, w), 2f), stage);
        }

        /// <summary>The lit gold plate over the +1's own (its alpha is the pulse, <see cref="PopCzPlusGlow"/>).</summary>
        static CosmosPlate PopCzGlowPlate(Transform host)
        {
            CosmosPlate p = null;
            var old = host.Find("PopCzGlow");
            if (old != null) old.TryGetComponent(out p);
            if (p == null)
            {
                var go = new GameObject("PopCzGlow", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate),
                    typeof(LayoutElement));
                go.transform.SetParent(host, false);
                go.transform.SetSiblingIndex(1);   // right over the base plate, under the words
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                UiTheme.Stretch((RectTransform)go.transform);
                p = go.GetComponent<CosmosPlate>();
                p.raycastTarget = false;
            }

            p.Look = CosmosPlate.Style.Gold;
            p.Chamfer = 12f;
            p.RimPx = 2f;
            p.Lit = true;
            p.color = new Color(1f, 1f, 1f, 0f);
            return p;
        }

        /// <summary>q9o3: a lit gold filament 4 px outside the +1 capsule; q9o4: shown only while the +1 is pressed (its alpha is
        /// the press, <see cref="PopCzPlusGlow"/>), clear at rest and through the breath.</summary>
        static PopCzFrame PopCzPulseRing(Transform host)
        {
            PopCzFrame f = null;
            var old = host.Find("PopCzPulse");
            if (old != null) old.TryGetComponent(out f);
            if (f == null)
            {
                var go = new GameObject("PopCzPulse", typeof(RectTransform), typeof(CanvasRenderer), typeof(PopCzFrame),
                    typeof(LayoutElement));
                go.transform.SetParent(host, false);
                go.transform.SetAsFirstSibling();
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(-4f, -4f);
                rt.offsetMax = new Vector2(4f, 4f);
                f = go.GetComponent<PopCzFrame>();
                f.raycastTarget = false;
                SanctuaryPainted.Tag(f, "DeckPopupCosmos");
            }

            f.Chamfer = 12f + 4f * (2f - Mathf.Sqrt(2f));   // the capsule's 12 px cut, 4 px out (parallel edges)
            f.Width = 2f;
            f.Lit = true;
            f.color = new Color(1f, 1f, 1f, 0f);
            return f;
        }

        /// <summary>
        /// q9o3: the gold "+1 MAIN": the stone gave "+1" and its route word two boxes from the page (24 x 36 and 41 x 24 in
        /// landscape) that neither fitted ("+1" fell to a thin 17 px, "MAIN" overflowed in portrait, its ink keyline smudged
        /// it). The pair now shares the capsule: "+1" the dominant mark in the display face (ink bands, cream keyline, as the
        /// gold CTAs letter), the route word in the caption face in ink without a keyline, one size each for every card (the
        /// widest of MAIN / EXTRA / SIDE decides it) and the pair centred across the capsule as the word changes.
        /// </summary>
        static void PopCzPlusWords(HallState h, bool port, bool letter = false)
        {
            if (h?.InspPlus == null) return;
            var cap = (RectTransform)h.InspPlus.transform;
            var one = PopCzText(cap, "One");
            var route = h.InspPlusLabel;
            if (one == null) return;
            // q9o4: a pair not in the universe's faces (never lettered, or its route word set back in the stone's face or
            // colour) is lettered again; one that is only re-centres for its new word
            if (!letter && (!one.TryGetComponent(out PopCzPlusMark _) ||
                            (route != null && (route.font != AnimeType.Caption(out _) || route.color != PopCzInk))))
                letter = true;
            const float pad = 10f, gap = 5f;   // clear of the rim and its inner start; the words sit on the centre line
            int base1 = port ? 30 : 26, want1 = Mathf.RoundToInt(base1 * .85f), floor1 = Mathf.RoundToInt(base1 * .6f);
            int base2 = port ? 16 : 14, min2 = port ? 13 : 12;
            if (letter)
            {
                // q9o4: the faces and the ink first, whatever the capsule measures now. Built inside the sheet's shut clip (0 px
                // wide) the capsule measured 0 and the lettering never ran: the stone's Barlow "+1" and Cairo "MAIN" stayed,
                // pale cyan-cream on the light gold (about 1.2:1, MAIN nearly gone)
                PopCzWord(one, base1, CosmosPlate.Style.Gold, fit: false);
                if (route != null)
                {
                    PopCzSub(route, base2);
                    if (route.TryGetComponent(out InkKeyline key)) key.Set(AnimeType.Ink, 0f);   // ink on gold: no keyline
                    route.color = PopCzInk;
                    route.alignment = TextAnchor.MiddleCenter;
                    route.horizontalOverflow = HorizontalWrapMode.Overflow;
                }

                UiFoundation.GetOrAdd<PopCzPlusMark>(one.gameObject);
            }

            one.alignment = TextAnchor.MiddleCenter;
            one.horizontalOverflow = HorizontalWrapMode.Overflow;
            // the capsule's width from its anchors on the stage (DeckHall.Hit places it there under the sheet's stage-wide
            // Content): its rect is 0 wide while the sheet's clip is shut
            var w = cap.rect.width;
            if (w <= 1f && h.Hall != null) w = PopCzRectOf(cap, h.Hall.StageRect).width;
            if (w <= 1f) return;
            var inner = w - 2f * pad;
            if (letter)
            {
                // the largest pair that fits: "+1" kept at 85 % or more while the route word can shrink to its floor
                var s1 = base1;
                var s2 = base2;
                var found = false;
                for (var b = base2; b >= min2 && !found; b--)
                    for (var a = base1; a >= want1 && !found; a--)
                        if (PopCzOneW(one, a) + gap + PopCzRouteW(route, b) <= inner)
                        {
                            s1 = a;
                            s2 = b;
                            found = true;
                        }

                if (!found)
                {
                    s2 = min2;
                    for (s1 = want1; s1 > floor1; s1--)
                        if (PopCzOneW(one, s1) + gap + PopCzRouteW(route, s2) <= inner)
                            break;
                }

                if (s1 != base1)
                {
                    PopCzWord(one, s1, CosmosPlate.Style.Gold, fit: false);
                    one.alignment = TextAnchor.MiddleCenter;
                    one.horizontalOverflow = HorizontalWrapMode.Overflow;
                }

                if (route != null && s2 != base2)
                {
                    route.fontSize = s2;
                    if (route.TryGetComponent(out InkKeyline key2)) key2.Set(AnimeType.Ink, 0f);
                }
            }

            var w1 = PopCzWidth(one) + PopCzOver(one);
            var w2 = route != null && route.gameObject.activeSelf ? PopCzWidth(route) : 0f;
            var total = w1 + (w2 > 0f ? gap + w2 : 0f);
            var x = (w - total) * .5f;
            PopCzSpan(one.rectTransform, x, w1, w);
            if (route != null && w2 > 0f) PopCzSpan(route.rectTransform, x + w1 + gap, w2, w);
        }

        /// <summary>"+1"'s drawn width at <paramref name="px"/>: its line, the letter spacing PopCzWord gives that size, and
        /// the keyline and the slant past the glyphs.</summary>
        static float PopCzOneW(Text t, int px) => PopCzMeasure(t, t.text, px) + px * .04f * (t.text ?? "").Length + PopCzOverAt(px);

        /// <summary>The widest route word (MAIN / EXTRA / SIDE, HallInspectButtons' words) at <paramref name="px"/>.</summary>
        static float PopCzRouteW(Text t, int px)
        {
            if (t == null) return 0f;
            var sp = t.TryGetComponent(out LetterSpacingEffect ls) ? ls.Spacing : 0f;
            var w = 0f;
            foreach (var s in new[] { t.text, "MAIN", "EXTRA", "SIDE" })
                if (!string.IsNullOrEmpty(s))
                    w = Mathf.Max(w, PopCzMeasure(t, s, px) + sp * s.Length);
            return w;
        }

        static float PopCzOver(Text t) => PopCzOverAt(t != null ? t.fontSize : 0);

        /// <summary>The display lettering past its advance: the keyline both sides and the italic's lean.</summary>
        static float PopCzOverAt(int px) => 1.5f + px * .05f;

        /// <summary>The one-line width of <paramref name="s"/> in <paramref name="t"/>'s face at <paramref name="px"/> (the
        /// Text's own generator, as preferredWidth measures).</summary>
        static float PopCzMeasure(Text t, string s, int px)
        {
            if (t == null || t.font == null || string.IsNullOrEmpty(s)) return 0f;
            var set = t.GetGenerationSettings(Vector2.zero);
            set.fontSize = px;
            set.resizeTextForBestFit = false;
            set.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ppu = Mathf.Max(.01f, t.pixelsPerUnit);
            return t.cachedTextGeneratorForLayout.GetPreferredWidth(s, set) / ppu;
        }

        /// <summary>A word's box across the capsule's height: <paramref name="w"/> wide from <paramref name="x"/> (local units
        /// of a <paramref name="parentW"/> wide parent), 4 px of room each side for the keyline.</summary>
        static void PopCzSpan(RectTransform rt, float x, float w, float parentW)
        {
            if (parentW <= 1f) return;
            FloatingPanel.Place(rt, Mathf.Clamp01((x - 4f) / parentW), 0f, Mathf.Clamp01((x + w + 4f) / parentW), 1f);
        }

        // ------------------------------------------------------------------ pieces

        /// <summary>A popup's dim in the universe's dim ink at its own alpha.</summary>
        static void PopCzDimOf(Transform t)
        {
            if (t != null && t.TryGetComponent(out Image img)) DuelCosmos.Dim(img, img.color.a);
        }

        /// <summary>An opaque glass slate under a popup sheet (chamfer in stage px): nothing behind reads through its words.</summary>
        static CosmosPlate PopCzPanel(Image img, float chamfer, Image dim = null, float dimAlpha = -1f, bool sky = false)
        {
            if (img == null) return null;
            var p = DuelCosmos.Panel(img, chamfer / PopCzK(img.transform), dim, sky, false, dimAlpha, opaque: true);
            if (p == null) return null;
            p.RimPx = 2.2f;
            p.SetVerticesDirty();
            return p;
        }

        /// <summary>A capsule as a cosmos chip at <paramref name="px"/> stage px (the marker's quiet capsules are restyled at
        /// the hall's scale; an energy capsule no marker reached loses its Eldritch flow and its cyan / violet hover embers).</summary>
        static CosmosPlate PopCzChip(Button b, CosmosPlate.Style look, int px, bool upper = true)
        {
            if (b == null) return null;
            if (b.TryGetComponent(out ArcaneButton ab) && !ab.Quiet) ab.enabled = false;
            if (b.TryGetComponent(out Image face)) face.material = null;   // DuelUI.CosmosChip: no flow shader under the clear face
            var p = DuelCosmos.Chip(b, look, Mathf.Max(1, Mathf.RoundToInt(px / PopCzK(b.transform))), upper: upper);
            if (p == null) return null;
            p.Chamfer = 12f;
            p.RimPx = 2f;
            p.SetVerticesDirty();
            PopCzGlyphSafe(PopCzLabelOf(b));
            return p;
        }

        /// <summary>The plate a capsule's builder chose (the marker's cosmos plate), else its Eldritch tier's kind.</summary>
        static CosmosPlate.Style PopCzLookOf(Button b)
        {
            var t = b.transform;
            for (var i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.name == DuelCosmos.ChipPlate && c.TryGetComponent(out CosmosPlate p)) return p.Look;
            }

            if (!b.TryGetComponent(out ArcaneButton ab)) return CosmosPlate.Style.Glass;
            return ab.Tier == EldritchTier.Primary ? CosmosPlate.Style.Gold   // MenuCommandButton.TierFor(Gold)
                : ab.Tier == EldritchTier.Danger ? CosmosPlate.Style.Danger : CosmosPlate.Style.Glass;
        }

        static Text PopCzLabelOf(Button b)
        {
            if (b == null) return null;
            var title = PopCzText(b.transform, "Title");
            return title != null ? title : b.GetComponentInChildren<Text>(true);
        }

        /// <summary>A glass cell with its chamfer in stage px (CosmosPaint.Cell scales by the canvas; the hall already does).</summary>
        static CosmosPlate PopCzCell(Component host, bool lit, float chamfer,
            CosmosPlate.Style look = CosmosPlate.Style.Glass)
        {
            var p = CosmosPaint.Cell(host, lit, chamfer, look);
            if (p == null) return null;
            p.Chamfer = chamfer;
            p.SetVerticesDirty();
            return p;
        }

        /// <summary>A hall button's own cosmos plate (stage px): its baked sprite children go off (HallTick may still drive
        /// their alpha), a plate named apart from them sits first and lights under the pointer.</summary>
        static CosmosPlate PopCzFace(Component host, CosmosPlate.Style look, float chamfer, params string[] hide)
        {
            if (host == null) return null;
            var t = host.transform;
            foreach (var n in hide)
            {
                var c = t.Find(n);
                if (c != null && c.TryGetComponent(out Image im)) im.enabled = false;
            }

            CosmosPlate p = null;
            var old = t.Find("PopCzPlate");
            if (old != null) old.TryGetComponent(out p);
            if (p == null)
            {
                var go = new GameObject("PopCzPlate", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate),
                    typeof(LayoutElement));
                go.transform.SetParent(t, false);
                go.transform.SetAsFirstSibling();
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                UiTheme.Stretch((RectTransform)go.transform);
                p = go.GetComponent<CosmosPlate>();
                p.raycastTarget = false;
            }

            p.Look = look;
            p.Chamfer = chamfer;
            p.RimPx = 2f;
            p.SetVerticesDirty();
            PopCzHover(t, p);
            SanctuaryPainted.Tag(p, "DeckPopupCosmos");
            return p;
        }

        static CosmosPlate PopCzFaceOf(Transform t)
        {
            var f = t != null ? t.Find("CosmosFace") : null;
            return f != null && f.TryGetComponent(out CosmosPlate p) ? p : null;
        }

        static void PopCzHover(Transform t, CosmosPlate p)
        {
            if (t == null || p == null || !t.TryGetComponent(out Selectable _)) return;
            if (!t.TryGetComponent(out CosmosPlateHover hv)) hv = t.gameObject.AddComponent<CosmosPlateHover>();
            hv.Plate = p;
            hv.Rest(false);
        }

        /// <summary>A glass slate at a stage rect under a stage-px parent.</summary>
        static CosmosPlate PopCzSlateAt(Transform parent, string name, Rect r, Rect parentRect, float chamfer, bool opaque,
            int sibling)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            MenuV6Layout.Place(rt, r, parentRect);
            if (sibling >= 0) rt.SetSiblingIndex(Mathf.Min(sibling, parent.childCount - 1));
            var p = go.GetComponent<CosmosPlate>();
            p.Look = CosmosPlate.Style.Glass;
            p.Chamfer = chamfer;
            p.RimPx = 2.2f;
            p.raycastTarget = false;
            p.color = new Color(1f, 1f, 1f, opaque ? 1f / CosmosPaint.GlassFill.a : 1f);
            SanctuaryPainted.Tag(p, "DeckPopupCosmos");
            return p;
        }

        /// <summary>A gold filament frame at a stage rect: round a card picture (<see cref="PopCzFrame"/>).</summary>
        static PopCzFrame PopCzRimAt(Transform parent, string name, Rect r, Rect parentRect, float chamfer, int sibling)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(PopCzFrame));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            MenuV6Layout.Place(rt, r, parentRect);
            if (sibling >= 0) rt.SetSiblingIndex(Mathf.Min(sibling, parent.childCount - 1));
            var f = go.GetComponent<PopCzFrame>();
            f.Chamfer = chamfer;
            f.Width = 2f;
            f.raycastTarget = false;
            f.SetVerticesDirty();
            SanctuaryPainted.Tag(f, "DeckPopupCosmos");
            return f;
        }

        static Image PopCzRule(Transform parent, string name, Rect r, Rect parentRect, float alpha, int sibling)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = UiFoundation.WhiteSprite();
            img.raycastTarget = false;
            var rim = CosmosPaint.Rim;
            img.color = new Color(rim.r, rim.g, rim.b, alpha);
            MenuV6Layout.Place(img.rectTransform, r, parentRect);
            if (sibling >= 0) img.transform.SetSiblingIndex(Mathf.Min(sibling, parent.childCount - 1));
            return img;
        }

        /// <summary>A text field as a glass well. The well is the field's sibling, right under it: the field makes its caret its
        /// own first child on its first rebuild, so a plate inside it would cover the caret. The typed words carry no mesh effect
        /// (spacing, slant, figures or a keyline put the caret off the glyphs): Barlow Condensed, which keeps the case and has
        /// real figures. The caret is warm gold.</summary>
        static void PopCzField(InputField f, int px)
        {
            var rt = (RectTransform)f.transform;
            var parent = rt.parent;
            CosmosPlate well = null;
            var at = rt.GetSiblingIndex();
            if (at > 0 && parent.GetChild(at - 1).name == "PopCzWell") parent.GetChild(at - 1).TryGetComponent(out well);
            if (well == null)
            {
                var go = new GameObject("PopCzWell", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
                var wr = (RectTransform)go.transform;
                wr.SetParent(parent, false);
                wr.SetSiblingIndex(at);
                wr.anchorMin = rt.anchorMin;
                wr.anchorMax = rt.anchorMax;
                wr.pivot = rt.pivot;
                wr.offsetMin = rt.offsetMin;
                wr.offsetMax = rt.offsetMax;
                well = go.GetComponent<CosmosPlate>();
                well.raycastTarget = false;
            }

            well.Look = CosmosPlate.Style.Glass;
            well.Chamfer = 10f;
            well.RimPx = 2f;
            well.SetVerticesDirty();
            if (f.TryGetComponent(out Image face))
            {
                if (face.TryGetComponent(out SolidVisionSlate slate)) slate.enabled = false;
                face.material = null;
                face.color = new Color(face.color.r, face.color.g, face.color.b, 0f);   // still the field's hit area
            }

            PopCzHover(f.transform, well);
            var t = f.textComponent;
            if (t != null)
            {
                foreach (var e in t.GetComponents<BaseMeshEffect>())
                    UnityEngine.Object.DestroyImmediate(e);
                var font = MenuV6Art.Font("BarlowCondensed-600");
                if (font != null) t.font = font;
                t.fontStyle = FontStyle.Normal;
                t.fontSize = px;
                t.color = AnimeType.Cream;
                t.resizeTextForBestFit = false;
            }

            if (f.placeholder is Text ph)
            {
                PopCzSub(ph, Mathf.RoundToInt(px * .75f));
                ph.color = new Color(PopCzQuiet.r, PopCzQuiet.g, PopCzQuiet.b, .7f);
            }

            // words stretched over the field (MORE OPTIONS' name: 8 px in) keep clear of the well's rim and inner line
            if (t != null) PopCzInset(t.rectTransform, 22f);
            if (f.placeholder != null) PopCzInset(f.placeholder.rectTransform, 22f);
            f.customCaretColor = true;
            f.caretColor = AnimeType.WarmGold;
            // a lapis selection: warm gold at 35 % made a khaki block under the cream words (about 3:1); this is about 9:1
            f.selectionColor = new Color(.22f, .34f, .72f, .55f);
        }

        /// <summary>A Text stretched across its parent's width moves its sides in to at least <paramref name="px"/> (a Text
        /// placed by fractions keeps its place).</summary>
        static void PopCzInset(RectTransform rt, float px)
        {
            if (rt == null || rt.anchorMin.x > 0f || rt.anchorMax.x < 1f) return;
            rt.offsetMin = new Vector2(Mathf.Max(rt.offsetMin.x, px), rt.offsetMin.y);
            rt.offsetMax = new Vector2(Mathf.Min(rt.offsetMax.x, -px), rt.offsetMax.y);
        }

        /// <summary>The design's drawn close: a square glass plate, its X two cream bars with an ink drop (the glyph hidden). A gold
        /// plate read as a second gold call to action beside the thumb band's SAVE.</summary>
        static void PopCzCloseX(Button b)
        {
            var p = DuelCosmos.Chip(b, CosmosPlate.Style.Glass);
            if (p == null) return;
            p.Chamfer = 10f;
            p.RimPx = 2f;
            p.SetVerticesDirty();
            var square = UiFoundation.GetOrAdd<AspectRatioFitter>(p.gameObject);   // DuelCosmos.Close's square
            square.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            square.aspectRatio = 1f;
            foreach (var t in b.GetComponentsInChildren<Text>(true)) t.enabled = false;
            var rt = (RectTransform)b.transform;
            var d = Mathf.Min(rt.rect.width, rt.rect.height);
            if (d < 8f) d = 56f;
            // q9o3: both ink drops first, then both cream bars: a drop on each bar (a Shadow) painted the second bar's drop over
            // the first bar where they cross (a dark notch in the X)
            var size = new Vector2(d * .44f, Mathf.Max(3f, d * .08f));
            var ink = new Color(AnimeType.Ink.r, AnimeType.Ink.g, AnimeType.Ink.b, .9f);
            for (var i = 0; i < 2; i++)
                PopCzBar(rt, "PopCzXDrop" + i, ink, size, new Vector2(1.2f, -1.6f), i == 0 ? 45f : -45f);
            for (var i = 0; i < 2; i++)
                PopCzBar(rt, "PopCzX" + i, AnimeType.Cream, size, Vector2.zero, i == 0 ? 45f : -45f);
        }

        /// <summary>One straight bar of a drawn glyph (an X, a chevron): a white-sprite Image centred at <paramref name="at"/>,
        /// turned by <paramref name="deg"/>; an existing one of the same name is reused.</summary>
        static Image PopCzBar(Transform parent, string name, Color color, Vector2 size, Vector2 at, float deg)
        {
            var old = parent.Find(name);
            var bar = old != null && old.TryGetComponent(out Image im)
                ? im
                : new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            bar.transform.SetParent(parent, false);
            bar.transform.SetAsLastSibling();
            bar.sprite = UiFoundation.WhiteSprite();
            bar.color = color;
            bar.raycastTarget = false;
            var br = bar.rectTransform;
            br.anchorMin = br.anchorMax = br.pivot = new Vector2(.5f, .5f);
            br.sizeDelta = size;
            br.anchoredPosition = at;
            br.localEulerAngles = new Vector3(0f, 0f, deg);
            return bar;
        }

        /// <summary>A bold warm-gold ">" from two bars with an ink drop, in <paramref name="like"/>'s box (CzKit's chevron).</summary>
        static void PopCzChevron(Transform parent, RectTransform like)
        {
            var node = new GameObject("PopCzChevron", typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent, false);
            node.anchorMin = like.anchorMin;
            node.anchorMax = like.anchorMax;
            node.offsetMin = like.offsetMin;
            node.offsetMax = like.offsetMax;
            var s = like.rect.size;
            var d = Mathf.Max(16f, Mathf.Min(s.x, s.y));
            var len = d * .30f;
            var th = Mathf.Max(3f, d * .075f);
            var c = Mathf.Cos(45f * Mathf.Deg2Rad) * len * .5f;
            var tip = new Vector2(len * .32f, 0f);
            // q9o3: both ink drops first, then both gold arms (the second arm's drop no longer marks the first at the tip)
            var size = new Vector2(len + th * .5f, th);
            var ink = new Color(AnimeType.Ink.r, AnimeType.Ink.g, AnimeType.Ink.b, .9f);
            var drop = new Vector2(1.2f, -1.6f);
            for (var pass = 0; pass < 2; pass++)
                for (var i = 0; i < 2; i++)
                {
                    var up = i == 0;
                    var at = tip + new Vector2(-c, up ? c : -c);
                    if (pass == 0) PopCzBar(node, up ? "PopCzUpDrop" : "PopCzDownDrop", ink, size, at + drop, up ? -45f : 45f);
                    else PopCzBar(node, up ? "Up" : "Down", AnimeType.WarmGold, size, at, up ? -45f : 45f);
                }
        }

        /// <summary>A scroll's near-clear hit fill (white at 1-2 %) draws fully clear: in the linear colour space it read as a
        /// flat grey box on the glass.</summary>
        static void PopCzHit(Transform t)
        {
            if (t != null && t.TryGetComponent(out Image _) && !t.TryGetComponent(out CosmosHitArea _))
                t.gameObject.AddComponent<CosmosHitArea>();
        }

        // ------------------------------------------------------------------ lettering (stage px)

        /// <summary>A heading in the universe header's lettering at <paramref name="px"/> stage px (DuelCosmos.Title: bands in
        /// the plate's tone, the keyline, refitted to its box as its words change).</summary>
        static Text PopCzTitle(Text t, int px, CosmosPlate.Style tone = CosmosPlate.Style.Glass, bool upper = false)
        {
            if (t == null) return null;
            DuelCosmos.Title(t, px / (CosmosPaint.HeadSize(DuelCosmos.Port(t.transform)) * PopCzK(t.transform)), tone, upper);
            PopCzGlyphSafe(t);
            return t;
        }

        /// <summary>A button's word in the display face at <paramref name="px"/> stage px, in its plate's tone (Gold: ink bands on a
        /// cream keyline; Danger: carnelian; Glass: flat cream, so a caller's state colour shows), fitted to its box unless
        /// <paramref name="fit"/> is off (a caller that fits it itself).</summary>
        static Text PopCzWord(Text t, int px, CosmosPlate.Style tone, bool upper = false, float minShare = .6f, bool fit = true)
        {
            if (t == null) return null;
            DuelTextFit.Pause(t);
            if (t.TryGetComponent(out AnimeFit af))
            {
                af.enabled = false;   // one fitter per Text
                UnityEngine.Object.Destroy(af);
            }

            PopCzSpacingFirst(t);
            t.resizeTextForBestFit = false;
            var align = t.alignment;
            var key = Mathf.Max(1f, px * (tone == CosmosPlate.Style.Gold ? .047f : .067f));
            var track = px * .04f;
            switch (tone)
            {
                case CosmosPlate.Style.Gold:
                    AnimeType.Title(t, px, key, CosmosPaint.InkBands, tracking: track, keyline: AnimeType.Cream, upper: upper);
                    break;
                case CosmosPlate.Style.Danger:
                    AnimeType.Title(t, px, key, CosmosPaint.CarnelianBands, tracking: track, upper: upper);
                    break;
                default:
                    AnimeType.Title(t, px, key, tracking: track, upper: upper, noBands: true);
                    break;
            }

            t.alignment = align;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            PopCzGlyphSafe(t);
            if (fit) DuelTextFit.Attach(t, px, Mathf.Max(8, Mathf.RoundToInt(px * minShare)), tracking: track);
            else if (t.TryGetComponent(out DuelTextFit old)) UnityEngine.Object.DestroyImmediate(old);
            return t;
        }

        /// <summary>The caption face at <paramref name="px"/> stage px (DuelCosmos.Sub), its keyline thinned for small type.</summary>
        static Text PopCzSub(Text t, int px, bool warm = false, bool figures = false)
        {
            if (t == null) return null;
            DuelCosmos.Sub(t, px / (CosmosPaint.HeadSub(DuelCosmos.Port(t.transform)) * PopCzK(t.transform)), warm, figures);
            if (t.TryGetComponent(out InkKeyline key))
                key.Set(AnimeType.Ink, Mathf.Max(.8f, AnimeType.KeySub * Mathf.Min(1f, px / 18f)));
            t.resizeTextForBestFit = false;
            return t;
        }

        /// <summary>A section cap: the caption face, cap gold, tracked out (CosmosPaint.Head's look).</summary>
        static void PopCzCap(Text t, int px)
        {
            if (t == null) return;
            PopCzSpacingFirst(t);
            PopCzSub(t, px);
            t.color = CosmosLetters.CapGold;
            TextFx.Spacing(t, 3f);
        }

        /// <summary>A one-line value (a type line, a count) in Barlow Condensed: real figures and the middle dot.</summary>
        static void PopCzLine(Text t, int px, Color c)
        {
            if (t == null) return;
            PopCzSub(t, px);
            var f = MenuV6Art.Font(AnimeType.DisplayFallback);
            if (f != null) t.font = f;
            t.color = c;
        }

        /// <summary>The figures rule for caption-face words (kit §4): a line holding a digit takes Barlow Condensed (one line)
        /// or Cairo (wrapped copy); without one it keeps the caption face, which has the dot and the dashes.</summary>
        static void PopCzFigures(Text t, bool wrapped)
        {
            if (t == null) return;
            var digit = false;
            foreach (var ch in t.text ?? "")
                if (ch >= '0' && ch <= '9')
                {
                    digit = true;
                    break;
                }

            if (!digit) return;
            var f = MenuV6Art.Font(wrapped ? "Cairo-500" : AnimeType.DisplayFallback);
            if (f != null) t.font = f;
        }

        /// <summary>A display word holding a glyph the owner's display face lacks (the middle dot, a dash, the minus) takes the
        /// open display face, Barlow Condensed 700, slanted as the clones' display face is; one without goes back. Call again
        /// when the words change.</summary>
        static void PopCzGlyphSafe(Text t)
        {
            if (t == null) return;
            var display = AnimeType.Display(out var local);
            if (!local || display == null) return;   // the open face is the display face: it has every one
            var open = MenuV6Art.Font(AnimeType.DisplayFallback);
            if (open == null || (t.font != display && t.font != open)) return;   // not a display-lettered word
            var gaps = (t.text ?? "").IndexOfAny(PopCzGaps) >= 0;
            var want = gaps ? open : display;
            if (t.font == want) return;
            t.font = want;
            if (gaps)
            {
                if (!t.TryGetComponent(out AnimeSlant slant)) slant = t.gameObject.AddComponent<AnimeSlant>();
                slant.Shear = .2f;
            }
            else if (t.TryGetComponent(out AnimeSlant mine)) UnityEngine.Object.DestroyImmediate(mine);   // the local face is italic

            if (t.TryGetComponent(out DuelTextFit fit)) fit.Refit();
        }

        /// <summary>Letter spacing must run before the bands, slant and keyline (they copy the glyph quads): a Text without one
        /// loses those first and gets the spacing; the letterer puts them back after it (DuelCosmos.PrepareSpacing).</summary>
        static void PopCzSpacingFirst(Text t)
        {
            if (t.TryGetComponent(out LetterSpacingEffect _)) return;
            foreach (var e in t.GetComponents<BaseMeshEffect>())
                if (e is BandFaceEffect || e is AnimeSlant || e is InkKeyline)
                    UnityEngine.Object.DestroyImmediate(e);
            TextFx.Spacing(t, 0f);
        }

        // ------------------------------------------------------------------ small helpers

        /// <summary>A Text's width as drawn: its line plus its letter spacing (the hall's own measure).</summary>
        static float PopCzWidth(Text t)
        {
            if (t == null) return 0f;
            var ls = t.GetComponent<LetterSpacingEffect>();
            return t.preferredWidth + (ls != null ? ls.Spacing * (t.text ?? "").Length : 0f);
        }

        /// <summary>The stage rect of a node placed by anchors alone (MenuV6Layout.Place) under a parent covering
        /// <paramref name="parent"/>.</summary>
        static Rect PopCzRectOf(RectTransform rt, Rect parent) =>
            new(parent.x + rt.anchorMin.x * parent.width, parent.y + (1f - rt.anchorMax.y) * parent.height,
                (rt.anchorMax.x - rt.anchorMin.x) * parent.width, (rt.anchorMax.y - rt.anchorMin.y) * parent.height);

        /// <summary>The stage rect of a node from its anchors and offsets under a parent covering <paramref name="parent"/>.</summary>
        static Rect PopCzStageOf(RectTransform rt, Rect parent)
        {
            if (rt == null) return Rect.zero;
            var x0 = parent.x + rt.anchorMin.x * parent.width + rt.offsetMin.x;
            var x1 = parent.x + rt.anchorMax.x * parent.width + rt.offsetMax.x;
            var y0 = parent.y + (1f - rt.anchorMax.y) * parent.height - rt.offsetMax.y;
            var y1 = parent.y + (1f - rt.anchorMin.y) * parent.height - rt.offsetMin.y;
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        static Rect PopCzOut(Rect r, float d) => new(r.x - d, r.y - d, r.width + 2f * d, r.height + 2f * d);

        /// <summary>A row pinned to the top of its parent, <paramref name="pad"/> in from each side.</summary>
        static void PopCzPinTop(RectTransform rt, float pad, float top, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(.5f, 1f);
            rt.offsetMin = new Vector2(pad, -(top + h));
            rt.offsetMax = new Vector2(-pad, -top);
        }

        /// <summary>The children now (a dresser adds siblings while it walks them).</summary>
        static List<Transform> PopCzKids(Transform t)
        {
            var list = new List<Transform>();
            if (t == null) return list;
            for (var i = 0; i < t.childCount; i++) list.Add(t.GetChild(i));
            return list;
        }

        static Text PopCzText(Transform parent, string name)
        {
            var c = parent != null ? parent.Find(name) : null;
            return c != null && c.TryGetComponent(out Text t) ? t : null;
        }

        static Image PopCzImage(Transform parent, string name)
        {
            var c = parent != null ? parent.Find(name) : null;
            return c != null && c.TryGetComponent(out Image img) ? img : null;
        }

        // ------------------------------------------------------------------ components

        /// <summary>Dresses its popup once, in the LateUpdate of the frame it was opened in: after the click handler built it,
        /// before the canvas renders (the hall clock is not involved: captures freeze it).</summary>
        sealed class PopCzDress : MonoBehaviour
        {
            internal State St;
            internal bool Done;

            void LateUpdate()
            {
                enabled = false;
                if (Done) return;
                Done = true;
                if (PopCzOn(St)) PopCzDressRoot(St, transform);
            }
        }

        /// <summary>On BodyHost: the card action menu (and, should its hook ever miss, the leave guard) are dressed in the frame
        /// they appear. The inspect sheet, PhaseBody and the drag layer have hooks of their own.</summary>
        sealed class PopCzBodyWatch : MonoBehaviour
        {
            internal State St;
            bool _dirty = true;

            // q9o3: the modal popups up now (their roots), the band's controls, the tab row the deck switcher covers
            readonly List<GameObject> _popups = new();
            readonly List<Transform> _band = new();
            readonly List<Transform> _tabs = new();
            readonly List<bool> _tabHide = new();   // q9o4: half under the deck rows' backing: hidden while it is open
            readonly List<CanvasGroup> _tabRayOff = new();   // q9o4 fix-up: the hidden ones' taps, off while hidden
            bool _bandQuiet, _tabsQuiet, _bandLooked;
            bool _on, _onRead;   // PopCzOn, read once per quiet spell
            Transform _tabsOf;

            void OnTransformChildrenChanged() => _dirty = true;

            internal void Track(GameObject root)
            {
                if (root != null && !_popups.Contains(root)) _popups.Add(root);
                Quiet();
            }

            void LateUpdate()
            {
                if (_dirty)
                {
                    _dirty = false;
                    if (PopCzOn(St))
                        foreach (var c in PopCzKids(transform))
                        {
                            if (c.name != "ActionDim" && c.name != "CardActionMenu" && c.name != "LeaveGuard") continue;
                            Track(c.gameObject);
                            if (c.TryGetComponent(out PopCzDress _)) continue;   // dressed, or its hook's dresser is on it
                            var d = c.gameObject.AddComponent<PopCzDress>();
                            d.St = St;
                            d.Done = true;
                            d.enabled = false;
                            PopCzDressRoot(St, c);
                        }
                }

                Quiet();
            }

            void OnDisable()
            {
                // the hall goes: nothing stays quiet behind it
                SetBand(false);
                SetTabs(false);
            }

            /// <summary>The band is quiet while a modal popup is up or MORE OPTIONS is shown; the tab row while the deck
            /// switcher is open over it (its rows cover half of it). The universe check (two PlayerPrefs reads) runs once
            /// when a quiet spell starts, not each frame: an idle hall frame costs the popup list and two State fields.</summary>
            void Quiet()
            {
                var modal = false;
                for (var i = _popups.Count - 1; i >= 0; i--)
                {
                    var p = _popups[i];
                    if (p == null)
                    {
                        _popups.RemoveAt(i);
                        continue;
                    }

                    if (p.activeInHierarchy) modal = true;
                }

                var band = St != null && (modal || St.Phase == Phase.Actions);
                var tabs = St != null && St.DeckDropOpen && St.DeckDropHost != null;
                if (!band && !tabs)
                {
                    _onRead = false;   // the next quiet spell reads the universe again
                    if (!_bandQuiet && !_tabsQuiet) return;   // nothing quiet, nothing to quiet
                }
                else if (!_onRead)
                {
                    _on = PopCzOn(St);
                    _onRead = true;
                }

                SetBand(_on && band);
                SetTabs(_on && tabs);
            }

            void SetBand(bool quiet)
            {
                // the band is built once per hall: found once, again only if a control went
                if (!_bandLooked || PopCzAnyGone(_band))
                {
                    PopCzBandNodes(St, _band);
                    _bandLooked = true;
                    _bandQuiet = !quiet;   // apply below
                }

                if (quiet == _bandQuiet) return;
                _bandQuiet = quiet;
                foreach (var t in _band) PopCzHushBand(t, quiet);   // q9o4: the plates stay opaque (dim ink over them)
            }

            void SetTabs(bool quiet)
            {
                if (quiet)
                {
                    // the tabs are PhaseBody's: a rebuilt phase has new ones. q9o4: each quiet spell reads them again with the
                    // deck rows where they are now (a tab or a curve bar the rows' backing half covers is hidden, not quiet)
                    var phase = PhaseOf(St);
                    if (!_tabsQuiet || phase != _tabsOf || PopCzAnyGone(_tabs))
                    {
                        if (_tabsQuiet) PopCzTabsAlpha(_tabs, _tabHide, _tabRayOff, false);   // a rebuilt phase: the old ones back first
                        PopCzTabsUnder(St, phase, _tabs, _tabHide);
                        _tabsOf = phase;
                        _tabsQuiet = false;
                    }
                }

                if (quiet == _tabsQuiet) return;
                _tabsQuiet = quiet;
                PopCzTabsAlpha(_tabs, _tabHide, _tabRayOff, quiet);
            }
        }

        static bool PopCzAnyGone(List<Transform> list)
        {
            foreach (var t in list)
                if (t == null)
                    return true;
            return false;
        }

        /// <summary>
        /// q9o4: what goes quiet while the deck switcher is open: the tab row (its words and the active tab's rule) and, should
        /// the rows' backing reach them, the shape strip's curve bars. A tab or a bar the backing covers only in part is hidden
        /// for the while (its rest showed as a cut word, "ME" of TOME, or a 1-2 px gold sliver of a bar beside the slate),
        /// one it covers whole or not at all stays as before (the tabs quiet, the bars untouched).
        /// </summary>
        static void PopCzTabsUnder(State st, Transform phase, List<Transform> into, List<bool> hide)
        {
            into.Clear();
            hide.Clear();
            if (phase == null || st?.Hall?.Hall == null) return;
            var stage = st.Hall.Hall.StageRect;
            var back = PopCzDropRest(st, stage);
            for (var i = 0; i < phase.childCount; i++)
            {
                var c = phase.GetChild(i);
                var tab = c.name.StartsWith("Tab_", StringComparison.Ordinal) || c.name == "TabOn";   // + its rule
                var bar = c.name == "CurveBar";
                if (!tab && !bar) continue;
                var half = back.width > 0f && c.gameObject.activeInHierarchy && c is RectTransform crt &&
                           PopCzHalfUnder(PopCzInkRect(crt, stage), back);
                if (bar && !half) continue;
                into.Add(c);
                hide.Add(half);
            }
        }

        /// <summary>q9o4 fix-up: a hidden tab takes no taps while it is hidden: the deck switcher has no outside catcher, so
        /// TOME's bare strip beside the rows would still route to TOME unseen. Only taps this turned off come back on.</summary>
        static void PopCzTabsAlpha(List<Transform> list, List<bool> hide, List<CanvasGroup> rayOff, bool quiet)
        {
            if (!quiet)
            {
                foreach (var g in rayOff)
                    if (g != null)
                        g.blocksRaycasts = true;
                rayOff.Clear();
            }

            for (var i = 0; i < list.Count; i++)
            {
                var t = list[i];
                if (t == null) continue;
                if (!quiet)
                {
                    PopCzHush(t, false);
                    continue;
                }

                if (!t.TryGetComponent(out CanvasGroup g)) g = t.gameObject.AddComponent<CanvasGroup>();
                var gone = i < hide.Count && hide[i];
                g.alpha = gone ? 0f : PopCzHushAlpha;
                if (!gone || !g.blocksRaycasts) continue;
                g.blocksRaycasts = false;
                rayOff.Add(g);
            }
        }

        /// <summary>The deck switcher's rows at rest (stage px): their anchors' union inside the dropdown's placed rect (the
        /// rise-in only moves them for a moment), or an empty rect.</summary>
        static Rect PopCzDropRest(State st, Rect stage)
        {
            if (st?.DeckDropHost == null || st.DeckDropHost.transform is not RectTransform host) return Rect.zero;
            var hr = PopCzStageOf(host, stage);
            if (hr.width <= 0f || hr.height <= 0f) return Rect.zero;
            float x0 = 1f, y0 = 1f, x1 = 0f, y1 = 0f;
            for (var i = 0; i < host.childCount; i++)
            {
                if (host.GetChild(i) is not RectTransform r || !r.gameObject.activeSelf) continue;
                if (!r.name.StartsWith("DeckBox_", StringComparison.Ordinal) && r.name != "Empty") continue;
                x0 = Mathf.Min(x0, r.anchorMin.x);
                y0 = Mathf.Min(y0, r.anchorMin.y);
                x1 = Mathf.Max(x1, r.anchorMax.x);
                y1 = Mathf.Max(y1, r.anchorMax.y);
            }

            if (x1 <= x0 || y1 <= y0) return Rect.zero;
            return new Rect(hr.x + x0 * hr.width, hr.y + (1f - y1) * hr.height, (x1 - x0) * hr.width, (y1 - y0) * hr.height);
        }

        /// <summary>Where a phase element draws (stage px): its own rect if it draws, and those of its drawing children (a tab's
        /// word and count, a curve bar's universe plate: the bar's own Image is off).</summary>
        static Rect PopCzInkRect(RectTransform rt, Rect stage)
        {
            var own = PopCzStageOf(rt, stage);
            var r = Rect.zero;
            var any = false;
            if (rt.TryGetComponent(out Graphic g0) && g0.enabled)
            {
                r = own;
                any = true;
            }

            for (var i = 0; i < rt.childCount; i++)
            {
                if (rt.GetChild(i) is not RectTransform k || !k.gameObject.activeSelf) continue;
                if (!k.TryGetComponent(out Graphic g) || !g.enabled) continue;
                var kr = PopCzStageOf(k, own);
                if (kr.width <= 0f || kr.height <= 0f) continue;
                r = any ? Rect.MinMaxRect(Mathf.Min(r.xMin, kr.xMin), Mathf.Min(r.yMin, kr.yMin), Mathf.Max(r.xMax, kr.xMax),
                    Mathf.Max(r.yMax, kr.yMax)) : kr;
                any = true;
            }

            return any ? r : own;
        }

        /// <summary>A rect the slate <paramref name="b"/> covers only in part (or comes within 3 px of): it overlaps it but does
        /// not lie inside it.</summary>
        static bool PopCzHalfUnder(Rect e, Rect b)
        {
            if (e.width <= 0f || e.height <= 0f) return false;
            var near = PopCzOut(b, 3f);
            if (e.xMax <= near.xMin || e.xMin >= near.xMax || e.yMax <= near.yMin || e.yMin >= near.yMax) return false;
            return !(e.xMin >= b.xMin && e.xMax <= b.xMax && e.yMin >= b.yMin && e.yMax <= b.yMax);
        }

        /// <summary>On a DeckSheet's root (the inspect sheet, DRAW 5): its slate snaps onto the House of Life's slab each time
        /// the sheet opens (the root is shown then; <see cref="PopCzSnapSheet"/>).</summary>
        sealed class PopCzSheetSnap : MonoBehaviour
        {
            internal State St;
            internal Rect Rect;

            void OnEnable()
            {
                if (!PopCzOn(St)) return;
                try { PopCzSnapSheet(St, transform, Rect); }
                catch (Exception ex)
                {
                    Debug.LogWarning("[WRLDZ MenuV6] deck sheet universe snap skipped: " + ex.Message);
                }
            }
        }

        /// <summary>
        /// A DRAW 5 card name (its box from <see cref="PopCzNameRoom"/>): one line at the largest size that fits, while that is
        /// at least <see cref="Min1"/>; else two lines (broken at a space) at the largest size whose two lines fit the box; else
        /// one line down to <see cref="Floor"/>. It follows each deal: the words change (the Text's layout-dirty callback), then
        /// DrawFiveSheet.Deal refits them to one line, and LateUpdate puts this fit back before the canvas renders (as it does
        /// when SubFigures swaps the face or the box moves). The words are never changed.
        /// </summary>
        sealed class PopCzNameFit : MonoBehaviour
        {
            internal int Base = 15, Min1 = 11, Floor = 9;
            internal float Tracking, Mid0, H0;
            const float TwoLineSpacing = .85f;   // the caption face's own line is 1.25 em: about 1.07 em apart
            Text _t;
            Font _font;
            string _text;
            int _size;
            bool _wrap, _busy, _hooked;
            float _w = -1f, _h = -1f;

            void OnEnable()
            {
                Hook();
                Fit();
            }

            void OnDisable() => Unhook();
            void OnDestroy() => Unhook();

            void Hook()
            {
                if (_hooked) return;
                if (_t == null && !TryGetComponent(out _t)) return;
                _t.RegisterDirtyLayoutCallback(OnDirty);
                _hooked = true;
            }

            void Unhook()
            {
                if (!_hooked) return;
                if (_t != null) _t.UnregisterDirtyLayoutCallback(OnDirty);
                _hooked = false;
            }

            void OnDirty()
            {
                if (!_busy && _t != null && _t.text != _text) Fit();
            }

            void LateUpdate()
            {
                if (_t == null) return;
                var r = _t.rectTransform.rect;
                if (_t.text != _text || _t.fontSize != _size || _t.font != _font ||
                    (_t.horizontalOverflow == HorizontalWrapMode.Wrap) != _wrap ||
                    Mathf.Abs(r.width - _w) > .5f || Mathf.Abs(r.height - _h) > .5f)
                    Fit();
            }

            internal void Fit()
            {
                if (_busy || !CosmosPaint.UniverseOn) return;
                if (_t == null && !TryGetComponent(out _t)) return;
                _busy = true;
                try
                {
                    var r = _t.rectTransform.rect;
                    var text = _t.text ?? "";
                    _t.TryGetComponent(out LetterSpacingEffect ls);
                    _t.resizeTextForBestFit = false;
                    _t.verticalOverflow = VerticalWrapMode.Overflow;
                    _t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    _t.lineSpacing = 1f;
                    var one = Mathf.Max(1, Base);
                    for (; one > Floor; one--)
                        if (OneLine(ls, one, text.Length) <= r.width)
                            break;

                    if (one < Min1 && r.width > 1f && r.height > 1f && text.Trim().IndexOf(' ') > 0)
                    {
                        _t.horizontalOverflow = HorizontalWrapMode.Wrap;
                        _t.lineSpacing = TwoLineSpacing;
                        var two = 0;
                        for (var s = Mathf.Max(1, Base); s > one && two == 0; s--)
                            if (TwoLines(ls, s, text, r))
                                two = s;
                        if (two > 0) Size(ls, two);
                        else
                        {
                            _t.horizontalOverflow = HorizontalWrapMode.Overflow;
                            _t.lineSpacing = 1f;
                            Size(ls, one);
                        }
                    }
                    else Size(ls, one);

                    _text = _t.text;
                    _size = _t.fontSize;
                    _font = _t.font;
                    _wrap = _t.horizontalOverflow == HorizontalWrapMode.Wrap;
                    _w = r.width;
                    _h = r.height;
                }
                finally
                {
                    _busy = false;
                }
            }

            void Size(LetterSpacingEffect ls, int s)
            {
                _t.fontSize = s;
                if (ls != null) ls.Spacing = Tracking * s / Mathf.Max(1f, Base);
            }

            /// <summary>The one-line width at <paramref name="s"/> px, its letter spacing included (TextFx.FitWidth's sum).</summary>
            float OneLine(LetterSpacingEffect ls, int s, int n)
            {
                Size(ls, s);
                return _t.preferredWidth + (ls != null ? ls.Spacing : 0f) * n;
            }

            /// <summary>The words wrap to exactly two lines at <paramref name="s"/> px, broken at a space, each line (with its
            /// letter spacing) within the box's width and both within its height (the generator's own measure).</summary>
            bool TwoLines(LetterSpacingEffect ls, int s, string text, Rect box)
            {
                Size(ls, s);
                var gen = _t.cachedTextGeneratorForLayout;
                var ppu = Mathf.Max(.01f, _t.pixelsPerUnit);
                var height = gen.GetPreferredHeight(text, _t.GetGenerationSettings(new Vector2(box.width, 0f))) / ppu;
                if (gen.lineCount != 2 || height > box.height + .5f) return false;
                var lines = gen.lines;
                var chars = gen.characters;
                var sp = ls != null ? ls.Spacing : 0f;
                for (var i = 0; i < lines.Count; i++)
                {
                    var a = lines[i].startCharIdx;
                    var b = i + 1 < lines.Count ? lines[i + 1].startCharIdx : text.Length;
                    if (i > 0 && (a <= 0 || a > text.Length || !char.IsWhiteSpace(text[a - 1]))) return false;   // mid-word
                    float x0 = float.MaxValue, x1 = float.MinValue;
                    var n = 0;
                    for (var k = a; k < b && k < chars.Count; k++)
                    {
                        var ci = chars[k];
                        if (ci.charWidth <= 0f) continue;
                        x0 = Mathf.Min(x0, ci.cursorPos.x);
                        x1 = Mathf.Max(x1, ci.cursorPos.x + ci.charWidth);
                        n++;
                    }

                    if (n > 0 && (x1 - x0) / ppu + sp * n > box.width + .5f) return false;
                }

                return true;
            }
        }

        /// <summary>The inspect sheet's +1: the glow HallTick drives, as the alpha of a lit gold plate over the +1's own. It reads
        /// back what HallTick wrote into the hidden pulse images (their colours still move), so its timing, gating and a frozen
        /// capture clock stay HallTick's own (at most a frame behind).</summary>
        sealed class PopCzPlusGlow : MonoBehaviour
        {
            internal State St;
            internal CosmosPlate Glow;
            internal PopCzFrame Ring;   // q9o3: the pulse outside the capsule too

            void LateUpdate()
            {
                var h = St?.Hall;
                if (h == null || Glow == null) return;
                var p50 = h.InspPlusP50 != null ? h.InspPlusP50.color.a : 0f;
                var p100 = h.InspPlusP100 != null ? h.InspPlusP100.color.a : 0f;
                var press = h.InspPlusPress != null ? h.InspPlusPress.color.a : 0f;
                // HallTick's crossfade inverted: the pulse is .5·_p50 on its way up to .5, then .5 + .5·_p100; the press wins
                var a = Mathf.Max(press, p100 > 0f ? .5f + .5f * p100 : .5f * p50);
                if (Mathf.Abs(Glow.color.a - a) > .01f) Glow.color = new Color(1f, 1f, 1f, a);
                // q9o4: the ring 4 px out is the press's flash only. On the breath (always running) it drew a second gold
                // rim round the capsule with a dark gap (full gold at the breath's top, a dull brown ring part way)
                if (Ring != null && Mathf.Abs(Ring.color.a - press) > .01f) Ring.color = new Color(1f, 1f, 1f, press);
            }
        }

        /// <summary>q9o3: FILTERS' scroll cue, each frame: the fade's alpha follows how much lies below (none at the end), the
        /// thumb's length the share of the facets in view and its place the scroll's.</summary>
        sealed class PopCzScrollCue : MonoBehaviour
        {
            internal RectTransform Vp, Content, Track, Thumb;
            internal PopCzFade Fade;
            internal float FadeH = 24f;

            void LateUpdate()
            {
                if (Vp == null || Content == null) return;
                var ch = Content.rect.height;
                var vh = Vp.rect.height;
                var over = ch - vh;
                var show = over > 1f;
                if (Track != null && Track.gameObject.activeSelf != show) Track.gameObject.SetActive(show);
                var y = show ? Mathf.Clamp(Content.anchoredPosition.y, 0f, over) : 0f;
                if (Fade != null)
                {
                    var a = show ? Mathf.Clamp01((over - y) / Mathf.Max(1f, FadeH)) : 0f;
                    if (Mathf.Abs(Fade.color.a - a) > .01f) Fade.color = new Color(1f, 1f, 1f, a);
                }

                if (!show || Track == null || Thumb == null) return;
                var tr = Track.rect.height;
                if (tr <= 1f) return;
                var th = Mathf.Clamp(tr * vh / Mathf.Max(1f, ch), Mathf.Min(tr, 28f), tr);
                Thumb.sizeDelta = new Vector2(0f, th);
                Thumb.anchoredPosition = new Vector2(0f, -(tr - th) * (y / over));
            }
        }

        /// <summary>q9o3: a fade into the opaque slate's dark glass (its low fill), clear at the top, eased to
        /// <see cref="Max"/> × the Graphic's alpha at the bottom.</summary>
        sealed class PopCzFade : MaskableGraphic
        {
            internal float Max = .95f;

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                var r = rectTransform.rect;
                if (r.width < 1f || r.height < 1f) return;
                var ink = CosmosPaint.GlassFillLow;
                var a = Max * color.a;
                // three bands: clear at the top, a third of the way at the middle, full at the bottom (an eased ramp); no
                // arrays (it rebuilds each frame the scroll moves through its last rows)
                for (var i = 0; i < 3; i++)
                {
                    var y = i == 0 ? r.yMax : i == 1 ? r.center.y : r.yMin;
                    Color32 c = new Color(ink.r, ink.g, ink.b, i == 0 ? 0f : i == 1 ? a * .35f : a);
                    vh.AddVert(new Vector3(r.xMin, y), c, Vector2.zero);
                    vh.AddVert(new Vector3(r.xMax, y), c, Vector2.zero);
                }

                for (var i = 0; i < 2; i++)
                {
                    var b = i * 2;
                    vh.AddTriangle(b, b + 1, b + 3);
                    vh.AddTriangle(b + 3, b + 2, b);
                }
            }
        }

        /// <summary>q9o3: a flat fill in its colour, the corners cut as CosmosPlate cuts them (the deck switcher's backing).</summary>
        sealed class PopCzSolid : MaskableGraphic
        {
            internal float Chamfer = 10f;
            static readonly Vector2[] Pts = new Vector2[8];

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                var r = rectTransform.rect;
                if (r.width < 2f || r.height < 2f) return;
                PopCzFrame.Octagon(r, Chamfer, Pts);
                Color32 c = color;
                vh.AddVert(r.center, c, Vector2.zero);
                foreach (var p in Pts) vh.AddVert(p, c, Vector2.zero);
                for (var i = 0; i < 8; i++) vh.AddTriangle(0, 1 + i, 1 + (i + 1) % 8);
            }
        }

        /// <summary>q9o4: on a popup's root (the leave guard, the deck menu): what its edges ran through (the pool badges,
        /// <see cref="PopCzGuardBadges"/>; a count line, <see cref="PopCzContextLabels"/>), clear while it is up; when it goes
        /// (closed, or the hall with it) each is given back the alpha it had, and taken again should the root show again (a
        /// disabled and re-enabled root). The count lives on the hidden node (<see cref="PopCzHideCount"/>): a popup rebuilt in
        /// the same frame (Escape on the guard: the old one goes, a new one is built; the deck menu's deferred Destroy) holds the
        /// same node as the old one for a moment, and the node comes back only when the last hold lets go, to the alpha it had
        /// before the first.</summary>
        sealed class PopCzHideHold : MonoBehaviour
        {
            readonly List<GameObject> _hid = new();
            bool _held;   // its nodes are taken (enabled; a hold added to an inactive root takes them when it shows)

            internal void Hide(GameObject node)
            {
                if (node == null || _hid.Contains(node)) return;
                _hid.Add(node);
                if (_held) PopCzHideCount.Take(node);
            }

            void OnEnable()
            {
                if (_held) return;
                _held = true;
                foreach (var n in _hid) PopCzHideCount.Take(n);
            }

            void OnDisable() => Give();

            void OnDestroy()
            {
                Give();
                _hid.Clear();
            }

            void Give()
            {
                if (!_held) return;   // OnDisable then OnDestroy: given once
                _held = false;
                foreach (var n in _hid) PopCzHideCount.Give(n);
            }
        }

        /// <summary>q9o4 fix-up: on a node a <see cref="PopCzHideHold"/> clears: how many holds have it, and its CanvasGroup's
        /// alpha before the first. The CanvasGroup it needed stays on at that alpha when the last lets go (a neutral group draws
        /// the same): a deferred Destroy of it was found again, still alive, by a hold built in the same frame, which hid it
        /// through a group about to go.</summary>
        sealed class PopCzHideCount : MonoBehaviour
        {
            int _n;
            float _alpha = 1f;

            internal static void Take(GameObject node)
            {
                if (node == null) return;
                var c = UiFoundation.GetOrAdd<PopCzHideCount>(node);
                var g = UiFoundation.GetOrAdd<CanvasGroup>(node);
                if (c._n++ == 0) c._alpha = g.alpha;
                g.alpha = 0f;
            }

            internal static void Give(GameObject node)
            {
                if (node == null || !node.TryGetComponent(out PopCzHideCount c) || c._n <= 0) return;
                if (--c._n > 0) return;   // another hold still has it
                if (node.TryGetComponent(out CanvasGroup g)) g.alpha = c._alpha;
            }
        }

        /// <summary>q9o4: on the inspect sheet's "+1": its pair was lettered in the universe's faces (<see cref="PopCzPlusWords"/>).</summary>
        sealed class PopCzPlusMark : MonoBehaviour
        {
        }

        /// <summary>Keeps a Graphic's state (enabled, colour, taps) while it draws nothing.</summary>
        sealed class PopCzNoDraw : BaseMeshEffect
        {
            public override void ModifyMesh(VertexHelper vh)
            {
                if (IsActive()) vh.Clear();
            }
        }

        /// <summary>
        /// q9o3 fix-up: a word that starts with the display face's full-width minus (<see cref="PopCzMinusSafe"/>) set on the
        /// "+"'s advance: the glyphs after the minus on its line close up by the advance the "+" does not have (0.24 em), the
        /// line kept on its alignment (centred: the minus half that way right, the rest half left). Each quad goes by its
        /// centre against the minus / next-glyph boundary (placed as LetterSpacingEffect moves the glyphs; the minus' centre
        /// lies .7 em left of it and the next glyph's about .4 em right, so it holds whether this runs before the spacing or
        /// after it), and any keyline / band / drop copies of a glyph go with it. Later lines, a word without the minus or a
        /// minus alone on its line are left as they are.
        /// </summary>
        sealed class PopCzMinusKern : BaseMeshEffect
        {
            internal const char Minus = '－';

            /// <summary>The display face's "+" advance over its U+FF0D advance (0.838 / 1.078 em, measured on the face).</summary>
            const float PlusShare = .7772f;

            static readonly List<UIVertex> Stream = new();

            public override void ModifyMesh(VertexHelper vh)
            {
                if (!IsActive()) return;
                var text = graphic as Text;
                if (text == null || string.IsNullOrEmpty(text.text) || text.text[0] != Minus) return;
                var gen = text.cachedTextGenerator;
                if (gen == null || gen.characterCount < 2 || gen.lineCount == 0) return;
                var chars = gen.characters;
                var lines = gen.lines;
                var len = Mathf.Min(text.text.Length, chars.Count);
                var end = lines.Count > 1 ? Mathf.Min(lines[1].startCharIdx, len) : len;
                if (end < 2) return;   // the minus alone on its line
                var upp = 1f / Mathf.Max(.0001f, text.pixelsPerUnit);
                var adv = (chars[1].cursorPos.x - chars[0].cursorPos.x) * upp;
                if (adv <= 0f) return;
                var cut = adv * (1f - PlusShare);
                var count = 0;
                for (var c = 0; c < end; c++)
                    if (text.text[c] != '\n')
                        count++;
                var sp = text.TryGetComponent(out LetterSpacingEffect ls) && ls.isActiveAndEnabled ? ls.Spacing : 0f;
                var halign = (int)text.alignment % 3;   // 0 left, 1 centre, 2 right
                var lead = halign == 1 ? -sp * count * .5f : halign == 2 ? -sp * count : 0f;
                var bound = chars[1].cursorPos.x * upp + lead + sp * .5f;   // between the minus and the glyph after it
                var below = lines.Count > 1 ? (lines[1].topY + .5f) * upp : float.NegativeInfinity;
                var dMinus = halign == 1 ? cut * .5f : halign == 2 ? cut : 0f;
                var dRest = dMinus - cut;
                Stream.Clear();
                vh.GetUIVertexStream(Stream);
                for (var q = 0; q + 5 < Stream.Count; q += 6)
                {
                    float cx = 0f, cy = 0f;
                    for (var k = 0; k < 6; k++)
                    {
                        cx += Stream[q + k].position.x;
                        cy += Stream[q + k].position.y;
                    }

                    cx /= 6f;
                    cy /= 6f;
                    if (cy <= below) continue;   // a later line
                    var d = cx < bound ? dMinus : dRest;
                    if (Mathf.Abs(d) < 1e-4f) continue;
                    for (var k = 0; k < 6; k++)
                    {
                        var v = Stream[q + k];
                        v.position.x += d;
                        Stream[q + k] = v;
                    }
                }

                vh.Clear();
                vh.AddUIVertexTriangleStream(Stream);
            }
        }

        /// <summary>
        /// q9o3 fix-up: the deck switcher's backing follows its rows' rise-in (RiseBox: each row starts 46 px low at alpha 0
        /// and eases up over .22 s, .045 s after the one above): its alpha is the most-shown row's and its box the rows' own
        /// union as they rise (q9o4: exactly their outer edges, so its rim is theirs), so no empty slab shows first and no
        /// rising row hangs under it. It stops once every row has landed.
        /// </summary>
        sealed class PopCzDropFollow : MonoBehaviour
        {
            CanvasGroup _g;

            void LateUpdate() => Sync();

            internal void Sync()
            {
                var host = transform.parent as RectTransform;
                if (host == null || transform is not RectTransform rt) return;
                if (_g == null && !TryGetComponent(out _g)) _g = gameObject.AddComponent<CanvasGroup>();
                _g.blocksRaycasts = false;
                _g.interactable = false;
                float lo = float.PositiveInfinity, hi = float.NegativeInfinity, a = 0f;
                float left = float.PositiveInfinity, right = float.NegativeInfinity;
                var landed = true;
                for (var i = 0; i < host.childCount; i++)
                {
                    var c = host.GetChild(i);
                    if (!c.gameObject.activeSelf || c is not RectTransform r) continue;
                    if (!c.name.StartsWith("DeckBox_", StringComparison.Ordinal) && c.name != "Empty") continue;
                    var at = r.localPosition;
                    var box = r.rect;
                    lo = Mathf.Min(lo, at.y + box.yMin);
                    hi = Mathf.Max(hi, at.y + box.yMax);
                    left = Mathf.Min(left, at.x + box.xMin);
                    right = Mathf.Max(right, at.x + box.xMax);
                    var ca = c.TryGetComponent(out CanvasGroup g) ? g.alpha : 1f;
                    a = Mathf.Max(a, ca);
                    if (ca < .999f) landed = false;
                }

                if (lo > hi || left > right)
                {
                    // no rows (none built): the backing as dressed
                    _g.alpha = 1f;
                    enabled = false;
                    return;
                }

                var hr = host.rect;
                rt.offsetMin = new Vector2(left - hr.xMin, lo - hr.yMin);
                rt.offsetMax = new Vector2(right - hr.xMax, hi - hr.yMax);
                _g.alpha = a;
                if (landed) enabled = false;
            }
        }

        /// <summary>A gold filament round a card picture: the cosmos rim alone (CosmosPaint.Rim), chamfered as CosmosPlate cuts
        /// it. A rim-only CosmosPlate also draws its blue inner line RimPx + 4 px inside its edge, which at a frame's few px of
        /// outset lies on the card's border and cuts across its corners (the picture stays the card's own). Its corner cut
        /// clears the picture when the outset is at least (Chamfer + 1.6 · Width) / 2.</summary>
        sealed class PopCzFrame : MaskableGraphic
        {
            internal float Chamfer = 8f;
            internal float Width = 2f;
            internal bool Lit;   // the lit rim (a chosen cell's ring)

            static readonly Vector2[] Outer = new Vector2[8];
            static readonly Vector2[] Inner = new Vector2[8];

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                var r = rectTransform.rect;
                if (r.width < 2f * Width + 2f || r.height < 2f * Width + 2f) return;
                var rim = Lit ? CosmosPaint.RimLit : CosmosPaint.Rim;
                Color32 c = new Color(rim.r, rim.g, rim.b, rim.a * color.a);
                Octagon(r, Chamfer, Outer);
                // CosmosPlate.Ring's inner edge: the width in, the cut a little shorter
                Octagon(new Rect(r.xMin + Width, r.yMin + Width, r.width - 2f * Width, r.height - 2f * Width),
                    Mathf.Max(0f, Chamfer - Width * .4f), Inner);
                for (var i = 0; i < 8; i++)
                {
                    vh.AddVert(Outer[i], c, Vector2.zero);
                    vh.AddVert(Inner[i], c, Vector2.zero);
                }

                for (var i = 0; i < 8; i++)
                {
                    var a0 = i * 2;
                    var a1 = (i + 1) % 8 * 2;
                    vh.AddTriangle(a0, a1, a1 + 1);
                    vh.AddTriangle(a1 + 1, a0 + 1, a0);
                }
            }

            /// <summary>CosmosPlate.Outline: the rect with its corners cut by <paramref name="c"/> (at most 30 % of its short side).</summary>
            internal static void Octagon(Rect r, float c, Vector2[] o)
            {
                c = Mathf.Min(c, Mathf.Min(r.width, r.height) * .3f);
                o[0] = new Vector2(r.xMin + c, r.yMin);
                o[1] = new Vector2(r.xMax - c, r.yMin);
                o[2] = new Vector2(r.xMax, r.yMin + c);
                o[3] = new Vector2(r.xMax, r.yMax - c);
                o[4] = new Vector2(r.xMax - c, r.yMax);
                o[5] = new Vector2(r.xMin + c, r.yMax);
                o[6] = new Vector2(r.xMin, r.yMax - c);
                o[7] = new Vector2(r.xMin, r.yMin + c);
            }
        }
    }
}
