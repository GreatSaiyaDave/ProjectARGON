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
                // a banlist tag ("  ·  Limited") needs a face with the middle dot
                PopCzGlyphSafe(h.InspName);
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
                        PopCzRename(root, port);
                        break;
                    case "IconPicker":
                        PopCzIcons(root, port);
                        break;
                    case "FilterTray":
                        PopCzTray(root, port);
                        break;
                    case "LeaveGuard":
                        PopCzGuard(root, port);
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
            if (bar.width > 0f)
                MenuV6Layout.Place(sheet, new Rect(bar.x, bar.y - lift - 16f - hgt, spec.Land ? 420f : 560f, hgt), st.Hall.Hall.StageRect);
            else rowH = Mathf.Max(24f, (sheet.rect.height - pad * 2f - (n - 1) * gap) / n);   // no band: the rows share the sheet

            if (sheet.TryGetComponent(out Image img)) PopCzPanel(img, 22f);
            var size = CosmosPaint.RowSize(port);
            for (var i = 0; i < rows.Count; i++)
            {
                PopCzPinTop((RectTransform)rows[i].transform, pad, pad + i * (rowH + gap), rowH);
                PopCzChip(rows[i], PopCzLookOf(rows[i]), size);
            }
        }

        /// <summary>RENAME DECK: SAVE the gold CTA, CANCEL glass, the name typed in a glass well.</summary>
        static void PopCzRename(Transform host, bool port)
        {
            PopCzDimOf(host.Find("Dim"));
            var sheet = host.Find("Sheet");
            if (sheet == null) return;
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

        /// <summary>CHOOSE DECK ICON: glass cells, the chosen one lit, the grid centred, DONE glass.</summary>
        static void PopCzIcons(Transform host, bool port)
        {
            PopCzDimOf(host.Find("Dim"));
            var sheet = host.Find("Sheet");
            if (sheet == null) return;
            if (sheet.TryGetComponent(out Image img)) PopCzPanel(img, 22f);
            foreach (var c in PopCzKids(sheet))
            {
                if (c.TryGetComponent(out Text t)) PopCzTitle(t, Mathf.RoundToInt(CosmosPaint.HeadSize(port) * .55f));
                else if (c.TryGetComponent(out Button b)) PopCzChip(b, CosmosPlate.Style.Glass, CosmosPaint.CapsuleSize(port));
            }

            var scroll = sheet.Find("Scroll");
            var vp = scroll != null ? scroll.Find("VP") : null;
            PopCzHit(scroll);
            PopCzHit(vp);
            var grid = vp != null ? vp.Find("C") : null;
            if (grid == null) return;
            // the six columns sat packed at the left of a sheet four times their width
            if (grid.TryGetComponent(out GridLayoutGroup g)) g.childAlignment = TextAnchor.UpperCenter;
            var cap = Mathf.RoundToInt(CosmosPaint.CaptionSize(port) * .7f);
            foreach (var cell in PopCzKids(grid))
            {
                if (!cell.TryGetComponent(out Button b) || !cell.TryGetComponent(out Image face)) continue;
                var on = face.color.a > .6f;   // OpenIconPicker's tiles: the chosen one at .70, the rest at .45
                PopCzCell(b, on, 8f);
                var name = PopCzText(cell, "Name");
                if (name == null) continue;
                PopCzSub(name, cap, on);
                DuelTextFit.Attach(name, cap, Mathf.Max(8, Mathf.RoundToInt(cap * .6f)));
            }
        }

        /// <summary>FILTERS: an opaque slate, the facet chips gold when on and glass when off (the BAG tabs' rule), the facet
        /// heads gold caption caps, the chip words in the display face (its figures: "1", "<1K", "2.5K+"), DONE the gold CTA.
        /// Generic over the facets, so a facet another session adds is dressed too.</summary>
        static void PopCzTray(Transform sheet, bool port)
        {
            var parent = sheet.parent;
            var at = sheet.GetSiblingIndex();
            if (parent != null && at > 0)
            {
                var d = parent.GetChild(at - 1);   // OpenFilterTray makes the dim right before the tray
                if (d.name == "FilterTrayDim") PopCzDimOf(d);
            }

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
        static void PopCzGuard(Transform root, bool port)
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
            var pad = port ? 30f : 24f;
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
                    // I and O, the display face has no dash)
                    PopCzSub(t, Mathf.RoundToInt(CosmosPaint.HeadSub(port) * .87f));
                    PopCzFigures(t, true);
                    t.horizontalOverflow = HorizontalWrapMode.Wrap;
                    t.verticalOverflow = VerticalWrapMode.Overflow;
                    t.alignment = TextAnchor.MiddleCenter;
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
        }

        /// <summary>The card action menu (the other session's ShowCardActionMenu, found by the BodyHost watcher): an opaque
        /// slate, the card's name in the display face, its stats and counts in figures, +1 / +3 gold, −1 carnelian, DETAILS
        /// glass (the kinds its builder gave them).</summary>
        static void PopCzActionMenu(Transform menu, bool port)
        {
            if (menu.TryGetComponent(out Image img)) PopCzPanel(img, 22f);
            var texts = 0;
            var cap = CosmosPaint.CaptionSize(port);
            foreach (var c in PopCzKids(menu))
            {
                if (c.TryGetComponent(out Text t))
                {
                    if (texts++ == 0)
                    {
                        PopCzTitle(t, Mathf.RoundToInt(CosmosPaint.HeadSize(port) * .5f));
                        continue;
                    }

                    // the stats line warm, the notes quiet; "ATK 1200 · DEF 800 · LV 4", "Owned: 2 · At Home: 1" in Barlow's
                    // figures (it has the dot), the words-only notes in the caption face
                    PopCzSub(t, cap, texts == 2);
                    if (texts != 2) t.color = PopCzQuiet;
                    PopCzFigures(t, false);
                }
                else if (c.TryGetComponent(out Button b)) PopCzChip(b, PopCzLookOf(b), CosmosPaint.CapsuleSize(port));
            }
        }

        /// <summary>MORE OPTIONS: the column on an opaque glass slate between the hall's header and its thumb band (BuildActions'
        /// stage-wide layout ran over both; the status line it reports in, the inscription and the Scale stay in view), its
        /// controls scaled into the slate, the rows glass cells without their coloured bar, the close a gold plate with a
        /// drawn X, the name field a glass well.</summary>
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
            PopCzCell(row, lit, 12f);
            var bar = row.transform.Find("Bar");
            if (bar != null) bar.gameObject.SetActive(false);
            var texts = new List<Text>();
            foreach (var c in PopCzKids(row.transform))
                if (c.TryGetComponent(out Text t))
                    texts.Add(t);
            if (texts.Count > 0)
            {
                PopCzWord(texts[0], CosmosPaint.CapsuleSize(port), CosmosPlate.Style.Glass);
                if (lit) texts[0].color = AnimeType.WarmGold;
            }

            if (texts.Count > 1)
            {
                PopCzSub(texts[1], CosmosPaint.CaptionSize(port), lit);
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
            PopCzSub(cntT, cntPx, selected, true);
            if (!selected) cntT.color = PopCzQuiet;
            cntT.alignment = TextAnchor.MiddleRight;
            var rowW = row.rect.width;
            if (rowW <= 1f) return;
            const float pad = 12f, gap = 10f, nameX0 = .20f;   // the emblem keeps .02-.18
            var cntW = PopCzWidth(cntT) + 4f;
            var cx0 = Mathf.Clamp01((rowW - pad - cntW) / rowW);
            FloatingPanel.Place(cntT.rectTransform, cx0, .12f, Mathf.Clamp01((rowW - pad) / rowW), .88f);
            var nameW = Mathf.Max(20f, (cx0 - nameX0) * rowW - gap);
            FloatingPanel.Place(nameT.rectTransform, nameX0, .08f, Mathf.Clamp(nameX0 + nameW / rowW, nameX0, 1f), .92f);
            TextFx.FitWidth(nameT, nameW, Mathf.Max(12, Mathf.FloorToInt(namePx * .8f)));
            while (PopCzWidth(nameT) > nameW && nameT.text.Length > 2)
                nameT.text = nameT.text.Substring(0, nameT.text.Length - 2).TrimEnd() + "…";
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
                // the card's text in the caption face, words only (the duel inspect's rule)
                PopCzSub(h.InspDesc, CosmosPaint.CaptionSize(port));
                h.InspDesc.lineSpacing = 1f;   // the slot's line height was the stone face's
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
                PopCzWord(PopCzText(h.InspPlus.transform, "One"), port ? 34 : 28, CosmosPlate.Style.Gold);
                if (h.InspPlusLabel != null)
                {
                    PopCzSub(h.InspPlusLabel, port ? 16 : 14);
                    h.InspPlusLabel.color = PopCzInk;
                }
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
            var again = c.Find("DrawAgain") as RectTransform;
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
            for (var i = 0; i < 5; i++)
            {
                var frame = PopCzImage(c, "Frame" + i);
                if (frame != null) frame.enabled = false;
                if (c.Find("Card" + i) is RectTransform card)
                    PopCzRimAt(c, "PopCzRim" + i, PopCzOut(PopCzRectOf(card, stage), 5f), stage, 6f, card.GetSiblingIndex() + 1);
                var name = PopCzText(c, "Name" + i);
                if (name == null) continue;
                PopCzSub(name, nm, false, true);
                name.color = PopCzQuiet;
                DuelTextFit.Attach(name, nm, Mathf.Max(8, Mathf.RoundToInt(nm * .6f)));
            }

            if (again != null)
            {
                PopCzFace(again, CosmosPlate.Style.Glass, 10f, "Plate");
                PopCzWord(PopCzText(again, "Label"), port ? 24 : 20, CosmosPlate.Style.Glass);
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
        static CosmosPlate PopCzCell(Component host, bool lit, float chamfer)
        {
            var p = CosmosPaint.Cell(host, lit, chamfer);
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

            f.customCaretColor = true;
            f.caretColor = AnimeType.WarmGold;
            var w = AnimeType.WarmGold;
            f.selectionColor = new Color(w.r, w.g, w.b, .35f);
        }

        /// <summary>The close as the cosmos sheets' close: a square gold plate, its X drawn as two ink bars (the glyph hidden).</summary>
        static void PopCzCloseX(Button b)
        {
            var p = DuelCosmos.Close(b);
            if (p == null) return;
            p.Chamfer = 10f;
            p.RimPx = 2f;
            p.SetVerticesDirty();
            foreach (var t in b.GetComponentsInChildren<Text>(true)) t.enabled = false;
            var rt = (RectTransform)b.transform;
            var d = Mathf.Min(rt.rect.width, rt.rect.height);
            if (d < 8f) d = 56f;
            for (var i = 0; i < 2; i++)
            {
                var bar = new GameObject("PopCzX" + i, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                bar.transform.SetParent(rt, false);
                bar.sprite = UiFoundation.WhiteSprite();
                bar.color = PopCzInk;
                bar.raycastTarget = false;
                var br = bar.rectTransform;
                br.anchorMin = br.anchorMax = br.pivot = new Vector2(.5f, .5f);
                br.sizeDelta = new Vector2(d * .44f, Mathf.Max(3f, d * .08f));
                br.anchoredPosition = Vector2.zero;
                br.localEulerAngles = new Vector3(0f, 0f, i == 0 ? 45f : -45f);
            }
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
            for (var i = 0; i < 2; i++)
            {
                var up = i == 0;
                var bar = new GameObject(up ? "Up" : "Down", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                bar.transform.SetParent(node, false);
                bar.sprite = UiFoundation.WhiteSprite();
                bar.color = AnimeType.WarmGold;
                bar.raycastTarget = false;
                var rt = bar.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
                rt.sizeDelta = new Vector2(len + th * .5f, th);
                rt.anchoredPosition = tip + new Vector2(-c, up ? c : -c);
                rt.localEulerAngles = new Vector3(0f, 0f, up ? -45f : 45f);
                var drop = bar.gameObject.AddComponent<Shadow>();
                drop.effectColor = new Color(AnimeType.Ink.r, AnimeType.Ink.g, AnimeType.Ink.b, .9f);
                drop.effectDistance = new Vector2(1.2f, -1.6f);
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

            void OnTransformChildrenChanged() => _dirty = true;

            void LateUpdate()
            {
                if (!_dirty) return;
                _dirty = false;
                if (!PopCzOn(St)) return;
                foreach (var c in PopCzKids(transform))
                {
                    if (c.name != "ActionDim" && c.name != "CardActionMenu" && c.name != "LeaveGuard") continue;
                    if (c.TryGetComponent(out PopCzDress _)) continue;   // dressed, or its hook's dresser is on it
                    var d = c.gameObject.AddComponent<PopCzDress>();
                    d.St = St;
                    d.Done = true;
                    d.enabled = false;
                    PopCzDressRoot(St, c);
                }
            }
        }

        /// <summary>The inspect sheet's +1: the glow HallTick drives, as the alpha of a lit gold plate over the +1's own. It reads
        /// back what HallTick wrote into the hidden pulse images (their colours still move), so its timing, gating and a frozen
        /// capture clock stay HallTick's own (at most a frame behind).</summary>
        sealed class PopCzPlusGlow : MonoBehaviour
        {
            internal State St;
            internal CosmosPlate Glow;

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
            }
        }

        /// <summary>Keeps a Graphic's state (enabled, colour, taps) while it draws nothing.</summary>
        sealed class PopCzNoDraw : BaseMeshEffect
        {
            public override void ModifyMesh(VertexHelper vh)
            {
                if (IsActive()) vh.Clear();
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

            static readonly Vector2[] Outer = new Vector2[8];
            static readonly Vector2[] Inner = new Vector2[8];

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                var r = rectTransform.rect;
                if (r.width < 2f * Width + 2f || r.height < 2f * Width + 2f) return;
                var rim = CosmosPaint.Rim;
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
            static void Octagon(Rect r, float c, Vector2[] o)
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
