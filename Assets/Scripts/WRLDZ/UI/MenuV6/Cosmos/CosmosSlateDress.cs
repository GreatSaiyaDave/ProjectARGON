using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.UI.Eldritch;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// The universe menu's side panels. The Stone laid them out as one ledger. Here they read as cards on the
    /// cosmos: the hairline rules go, the news and the day's task stack as rows you can tap, the chapter is a
    /// story row, and the Pharaoh's line sits at the bottom as a quote instead of a third button.
    /// </summary>
    static class CosmosSlateDress
    {
        public static void Apply(MenuV6Stage stage, StageParts parts, List<GameObject> hidden)
        {
            if (stage == null || parts == null) return;
            // Q9a: the words first (the right slate's rows below stack from their drawn heights)
            Letter(stage, parts);
            HideRules(parts.SlateL, hidden);
            HideRules(parts.SlateR, hidden);
            Frame(parts.DeckPlaque);
            InsideCard(parts.DeckPlaque, "DeckName", 20f);
            if (stage.Kind == MenuLayoutKind.Landscape)
                ReflowRight(parts.SlateR, new Rect(1394f, 214f, 426f, 752f));
            // Q6a: portrait keeps that medal as a still on its top band, not under a slate
            if (!SwapPuzzle(parts.SlateL, "medal_puzzle", hidden) && parts.Static != null &&
                parts.Static.TryGetValue("medal_puzzle", out var pz) && pz != null)
                SwapAt(pz.rectTransform, "medal_puzzle", hidden);
            if (SwapPuzzle(parts.SlateR, "voice_puzzle", hidden))
                HideHost(parts, "voice", hidden);
            Quiet(parts.SlateR, "VoiceCap");
            Quiet(parts.SlateR, "Voice");
        }

        /// <summary>
        /// Q9a (owner 2026-11-10: "upgrade the remaining menus to be consistent with the new style"; the slates' layout is
        /// approved, so only the type changes): every Stone text slot on the slates and the deck plaque in the universe's
        /// lettering, at its own size and place. Names and row titles take the display face, captions, values and lines the
        /// sub-line face, in the cosmos sheets' colours (<see cref="CosmosLetters"/>). The runs (Lv · title, the companion,
        /// Chapter n, the deck line) are set again at their new widths with the page's gaps.
        /// </summary>
        static void Letter(MenuV6Stage stage, StageParts parts)
        {
            var seen = new HashSet<Text>();
            foreach (var root in new[] { parts.SlateL, parts.SlateR, parts.DeckPlaque != null ? parts.DeckPlaque.transform : null })
            {
                if (root == null) continue;
                foreach (var t in root.GetComponentsInChildren<Text>(true))
                    if (t != null && seen.Add(t))
                        LetterOne(stage, t);
            }

            var port = stage.Kind == MenuLayoutKind.Portrait;
            var L = stage.Layout;
            float Col(string sel, string key, float fallback)
            {
                var s = L != null ? L.Text(sel, key) : null;
                return s != null ? s.Rect.width : fallback;
            }

            Rerun(parts.SlateL, "Meta", Col("meta > div.meta", "·", port ? 300f : 228f), false);
            if (port)
            {
                // the companion line ends before the puzzle medal (MenuV6Stage's own column); the chapter line is centred
                var cv = L != null ? L.Text("v > div.v", "COMPANION ·") : null;
                var gem = L != null ? L.LayerById("medal_ring_pz_0") : null;
                Rerun(parts.SlateL, "Companion", cv != null ? (gem != null ? gem.Rect.x - 8f : cv.Rect.xMax) - cv.Rect.x : 0f, false);
                Rerun(parts.SlateL, "Chapter", 0f, true);
            }
            else
            {
                Rerun(parts.SlateL, "Companion", Col("v > div.v", "team Kuriboh ·", 125f), false);
                Rerun(parts.SlateL, "Chapter", Col("t > div.t", "Chapter", 214f), false);
            }

            if (parts.DeckPlaque != null)
                Rerun(parts.DeckPlaque.transform, "DeckLine", Col("s > div.s", "· LP", port ? 300f : 220f), false);
        }

        /// <summary>Q9a: one slate text by its role (its name in MenuV6Stage). Unknown names keep their type.</summary>
        static void LetterOne(MenuV6Stage stage, Text t)
        {
            switch (t.name)
            {
                case "Name":
                {
                    // the player's own name in full (the Stone's wider face may have cut it), kept in its column
                    var full = stage.Data != null ? stage.Data.Name : null;
                    if (!string.IsNullOrEmpty(full) && t.text != full && t.text.EndsWith("…")) t.text = full;
                    CosmosLetters.Title(t, true, 2f, false);
                    // Q9a2: the display face is wider than the Stone's: the name may run on into the free slate to its right (up
                    // to the slate's rim or the next piece on its line) before it steps down, so it is not cut
                    CosmosLetters.KeepIn(t, CosmosLetters.RoomRight(t), stage.Kind == MenuLayoutKind.Portrait ? 30 : 24);
                    return;
                }
                case "DeckName":
                    CosmosLetters.Title(t, true, 1.2f);
                    return;
                case "News1":
                case "News2":
                case "Event":
                    CosmosLetters.Title(t, false, .6f);
                    return;
                case "Chapter_0":
                case "Chapter_1":
                    CosmosLetters.Title(t, false, .6f, false);
                    return;
                case "Meta_0":
                case "DeckLine_0":
                case "DeckLine_2":
                    CosmosLetters.Sub(t, AnimeType.WarmGold, keepLine: false);
                    return;
                case "Meta_1":
                case "Companion_0":
                case "Companion_1":
                case "DeckLine_1":
                case "DeckLine_3":
                    CosmosLetters.Sub(t, AnimeType.SubCream, keepLine: false);
                    return;
                case "CompanionCap":
                case "ArtifactCap":
                case "NewsCap":
                case "EventsCap":
                case "VoiceCap":
                case "Kicker":
                case "BoxReading":
                    CosmosLetters.Sub(t, CosmosLetters.CapGold, true);
                    return;
                case "NewsGo":
                    CosmosLetters.Sub(t, CosmosPaint.Rim, true);
                    return;
                case "ChapterSub":
                case "News1Sub":
                case "News2Sub":
                case "EventSub":
                case "Voice":
                case "BoxInscription":
                    CosmosLetters.Sub(t, AnimeType.SubCream);
                    // the voice's typing rig writes its stored colour while it types: it takes the new one
                    if (t.name == "Voice" && stage != null && stage.Life != null && stage.Life.Find("voice") is VoiceRig vr) vr.Rebase();
                    // Q9a2: the chapter row's arrow (SlateLink's Go) sits over the last px of this line's box; its figures in
                    // the wider display face ran up to it ("Island Shore · 0 / 10"): a one-line line stays 14 px clear
                    if (t.name == "ChapterSub" && t.text.IndexOf('\n') < 0 && CosmosLetters.Width(t) <= t.rectTransform.rect.width + 1f)
                        CosmosLetters.KeepLine(t, t.rectTransform.rect.width - 14f);
                    return;
            }
        }

        /// <summary>Q9a: a run's pieces (name_0, name_1 ...: MenuV6Stage.Run) set again left to right at their new widths, from
        /// the first piece's x (or about the run's old centre), the page's gaps kept. A run wider than
        /// <paramref name="limit"/> (stage px; 0 = none) steps its sizes down together, to 80 %.</summary>
        static void Rerun(Transform root, string name, float limit, bool centre)
        {
            if (root == null) return;
            var all = root.GetComponentsInChildren<Text>(true);
            var pieces = new List<Text>();
            for (var i = 0; i < 8; i++)
                foreach (var t in all)
                    if (t != null && t.name == name + "_" + i)
                    {
                        pieces.Add(t);
                        break;
                    }

            if (pieces.Count == 0) return;
            var parent = pieces[0].rectTransform.parent as RectTransform;
            if (parent == null) return;
            var W = parent.rect.width;
            if (W <= 1f) return;
            var n = pieces.Count;
            var left = new float[n];
            var gap = new float[n];
            for (var i = 0; i < n; i++)
            {
                var rt = pieces[i].rectTransform;
                if (rt.parent != parent) return;   // a run never spans two bands
                left[i] = rt.anchorMin.x * W;
                if (i == 0) continue;
                var prev = pieces[i - 1].rectTransform;
                gap[i] = left[i] - (left[i - 1] + (prev.anchorMax.x - prev.anchorMin.x) * W - 2f);   // Run: rect = width + 2
            }

            var end = pieces[n - 1].rectTransform.anchorMax.x * W - 2f;
            var mid = (left[0] + end) * .5f;
            var w = new float[n];
            var floor = new int[n];
            for (var i = 0; i < n; i++) floor[i] = Mathf.Max(8, Mathf.RoundToInt(pieces[i].fontSize * .8f));
            var total = Measure(pieces, gap, w);
            for (var guard = 0; limit > 0f && total > limit && guard < 24; guard++)
            {
                var any = false;
                for (var i = 0; i < n; i++)
                {
                    var t = pieces[i];
                    if (t.fontSize <= floor[i]) continue;
                    var ls = t.GetComponent<LetterSpacingEffect>();
                    if (ls != null) ls.Spacing *= (t.fontSize - 1f) / t.fontSize;
                    t.fontSize -= 1;
                    any = true;
                }

                if (!any) break;
                total = Measure(pieces, gap, w);
            }

            var x = centre ? mid - total * .5f : left[0];
            for (var i = 0; i < n; i++)
            {
                if (i > 0) x += w[i - 1] + gap[i];
                var rt = pieces[i].rectTransform;
                rt.anchorMin = new Vector2(x / W, rt.anchorMin.y);
                rt.anchorMax = new Vector2((x + w[i] + 2f) / W, rt.anchorMax.y);
                rt.offsetMin = new Vector2(0f, rt.offsetMin.y);
                rt.offsetMax = new Vector2(0f, rt.offsetMax.y);
            }
        }

        static float Measure(List<Text> pieces, float[] gap, float[] w)
        {
            var total = 0f;
            for (var i = 0; i < pieces.Count; i++)
            {
                w[i] = CosmosLetters.Width(pieces[i]);
                total += w[i] + (i > 0 ? gap[i] : 0f);
            }

            return total;
        }

        static void HideHost(StageParts parts, string rig, List<GameObject> hidden)
        {
            if (parts?.Hosts == null || !parts.Hosts.TryGetValue(rig, out var host) || host == null) return;
            hidden.Add(host.gameObject);
        }

        static void HideRules(RectTransform slate, List<GameObject> hidden)
        {
            if (slate == null) return;
            for (var i = 0; i < slate.childCount; i++)
            {
                var c = slate.GetChild(i);
                if (c == null) continue;
                if (!c.name.StartsWith("reg_rule") && !c.name.StartsWith("cap_rule")) continue;
                hidden.Add(c.gameObject);
            }
        }

        /// <summary>The baked pyramid gives way to the 3D puzzle when that view can start.</summary>
        static bool SwapPuzzle(RectTransform slate, string name, List<GameObject> hidden)
        {
            var old = Find(slate, name);
            return old != null && SwapAt(old, name, hidden);
        }

        static bool SwapAt(RectTransform old, string name, List<GameObject> hidden)
        {
            if (old == null || old.parent == null) return false;
            var raw = AssembledPuzzle.Medallion(old.parent, name + "3d", 0.06f);
            if (raw == null) return false;
            var rt = raw.rectTransform;
            rt.anchorMin = old.anchorMin;
            rt.anchorMax = old.anchorMax;
            rt.pivot = old.pivot;
            rt.offsetMin = old.offsetMin;
            rt.offsetMax = old.offsetMax;
            rt.anchoredPosition = old.anchoredPosition;
            hidden.Add(old.gameObject);
            return true;
        }

        static void Quiet(RectTransform slate, string name)
        {
            var t = Find(slate, name);
            var text = t != null ? t.GetComponent<Text>() : null;
            if (text == null) return;
            // Q6a: through a CanvasGroup: the voice's typing rig rewrites the Text colour every frame (VoiceRig)
            if (!text.TryGetComponent(out CanvasGroup g)) g = text.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0.72f;
            g.interactable = false;
            g.blocksRaycasts = false;
        }

        /// <summary>A rim around the deck card so it reads as a destination, not a picture in the ledger.</summary>
        static void Frame(ArcaneButton plaque)
        {
            if (plaque == null || plaque.transform.Find("CosmosCard") != null) return;
            var go = new GameObject("CosmosCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
            go.transform.SetParent(plaque.transform, false);
            go.transform.SetAsFirstSibling();
            UiTheme.Stretch(go.GetComponent<RectTransform>());
            var plate = go.GetComponent<CosmosPlate>();
            plate.RimOnly = true;
            plate.Chamfer = 12f;
            plate.RimPx = 2f;
            plate.raycastTarget = false;
            if (plaque.GetComponent<CosmosPlateHover>() == null)
                plaque.gameObject.AddComponent<CosmosPlateHover>().Plate = plate;
        }

        /// <summary>Q9a2: a line on the deck card kept <paramref name="pad"/> stage px inside the card's inner line (its rim,
        /// the gap and the 1 px line: CosmosPlate) — the display face is wider than the Stone's, and "Burning Metal" ran
        /// into the rim. Its box ends there; one line steps down (to 80 %), then wraps in its slot rather than cross the rim.</summary>
        static void InsideCard(ArcaneButton plaque, string name, float pad)
        {
            if (plaque == null) return;
            var card = plaque.transform.Find("CosmosCard");
            var host = plaque.transform as RectTransform;
            var line = plaque.transform.Find(name) as RectTransform;
            var t = line != null ? line.GetComponent<Text>() : null;
            if (host == null || t == null || string.IsNullOrEmpty(t.text)) return;
            var rim = card != null && card.TryGetComponent(out CosmosPlate p) ? p.RimPx : 2f;
            var c = new Vector3[4];
            line.GetWorldCorners(c);
            var lo = host.InverseTransformPoint(c[0]);
            var hi = host.InverseTransformPoint(c[2]);
            var room = host.rect.xMax - (rim + 4f + 1f) - pad - lo.x;
            var was = hi.x - lo.x;
            if (room <= 1f) return;
            // one line in its old box (the slot may be a two-line one in Wrap mode): it stays one line while it can
            var one = t.text.IndexOf('\n') < 0 && CosmosLetters.Width(t) <= was + 1f;
            if (was > room) line.offsetMax = new Vector2(line.offsetMax.x - (was - room), line.offsetMax.y);
            if (!one) return;   // a name that wrapped in its slot wraps in the narrower box
            var wrap = t.horizontalOverflow;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (CosmosLetters.Width(t) > room + .5f) TextFx.FitWidth(t, room, Mathf.Max(8, Mathf.RoundToInt(t.fontSize * .8f)));
            t.horizontalOverflow = CosmosLetters.Width(t) > room + .5f ? HorizontalWrapMode.Wrap : wrap;
        }

        /// <summary>
        /// Right slate: NEWS, then the store, then the day's task, as three rows. The voice moves to the foot
        /// so it no longer sits between the things you can open.
        /// </summary>
        static void ReflowRight(RectTransform slate, Rect slateRect)
        {
            if (slate == null) return;
            var top = slateRect.y;
            // Q6a: widened (and wrapping) first, then stacked from each sub-line's drawn height: the store's two-line
            // "... one / 10-card pack" and its link wash ran into the EVENTS header
            Widen(slate, slateRect, "News1", 46f);
            Widen(slate, slateRect, "News1Sub", 46f);
            Widen(slate, slateRect, "News2", 46f);
            Widen(slate, slateRect, "News2Sub", 46f);
            Widen(slate, slateRect, "Event", 46f);
            Widen(slate, slateRect, "EventSub", 46f);
            Widen(slate, slateRect, "Voice", 22f);
            PlaceY(slate, slateRect, "NewsCap", top + 18f);
            // each row's link wash reaches 10 px below its sub-line (SlateLink.Pad): the next row starts clear of it
            // Q9a2: a row's sub-line sits under its title's drawn lines (Row), and the next row under that sub-line
            var y = top + 48f;
            var sub = Row(slate, slateRect, y, "icon_tear", "News1", "News1Sub");
            y = Mathf.Max(y + 84f, sub + Rows.Height(Find(slate, "News1Sub")) + 24f);
            sub = Row(slate, slateRect, y, "icon_tablet", "News2", "News2Sub");
            var ev = Mathf.Max(y + 88f, sub + Rows.Height(Find(slate, "News2Sub")) + 18f);
            PlaceY(slate, slateRect, "EventsCap", ev);
            Row(slate, slateRect, ev + 30f, "icon_tower", "Event", "EventSub");
            PlaceY(slate, slateRect, "VoiceCap", top + 560f);
            // Q6a: under the caption, beside the quote (at +548 its loop sat on the caption's "THE")
            PlaceY(slate, slateRect, "voice_puzzle", top + 574f);
            PlaceY(slate, slateRect, "Voice", top + 586f);
        }

        /// <summary>Q6a: the right slate's stacked rows.</summary>
        static class Rows
        {
            /// <summary>A sub-line's drawn height (slate units): its box, or its wrapped text when that runs taller.</summary>
            internal static float Height(RectTransform t)
            {
                if (t == null) return 30f;
                var text = t.GetComponent<Text>();
                var h = t.rect.height;
                return text != null && !string.IsNullOrEmpty(text.text) ? Mathf.Max(h, text.preferredHeight) : h;
            }

            /// <summary>Q9a2: how much taller a title's words draw than one line of them (0 when they do not wrap): the
            /// display face is wider than the Stone's, and NEWS row 2's title ran onto a second line under its sub-line.</summary>
            internal static float Extra(RectTransform t)
            {
                var text = t != null ? t.GetComponent<Text>() : null;
                if (text == null || string.IsNullOrEmpty(text.text) || text.horizontalOverflow != HorizontalWrapMode.Wrap) return 0f;
                var ppu = text.pixelsPerUnit;
                if (ppu <= 0f || t.rect.width <= 1f) return 0f;
                var gen = text.cachedTextGeneratorForLayout;
                var s = text.GetGenerationSettings(new Vector2(t.rect.width, 0f));
                var all = gen.GetPreferredHeight(text.text, s) / ppu;
                s.horizontalOverflow = HorizontalWrapMode.Overflow;
                var one = gen.GetPreferredHeight(text.text, s) / ppu;
                return Mathf.Max(0f, all - one);
            }
        }

        /// <summary>A row's icon, title and sub-line from <paramref name="y"/>; returns the sub-line's top (stage px).
        /// Q9a2: a title that wraps grows down by its extra lines (its first line stays where one line sat, whatever its
        /// alignment) and its sub-line steps down by as much, so the two never print over each other.</summary>
        static float Row(RectTransform slate, Rect slateRect, float y, string icon, string title, string sub)
        {
            PlaceY(slate, slateRect, icon, y + 6f);
            PlaceY(slate, slateRect, title, y + 2f);
            var tt = Find(slate, title);
            var extra = Rows.Extra(tt);
            if (extra > .5f && StageRectOf(tt, slate, slateRect, out var r))
            {
                r.height += extra;
                MenuV6Layout.Place(tt, r, slateRect);
            }
            else extra = 0f;

            PlaceY(slate, slateRect, sub, y + 30f + extra);
            return y + 30f + extra;
        }

        static void PlaceY(RectTransform slate, Rect slateRect, string name, float stageY)
        {
            var t = Find(slate, name);
            if (t == null || !StageRectOf(t, slate, slateRect, out var r)) return;
            r.y = stageY;
            MenuV6Layout.Place(t, r, slateRect);
        }

        static void Widen(RectTransform slate, Rect slateRect, string name, float rightPad)
        {
            var t = Find(slate, name);
            if (t == null || !StageRectOf(t, slate, slateRect, out var r)) return;
            var max = slateRect.xMax - rightPad;
            if (r.xMax >= max - 1f) return;
            r.width = max - r.x;
            MenuV6Layout.Place(t, r, slateRect);
            var text = t.GetComponent<Text>();
            if (text != null) text.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        static bool StageRectOf(RectTransform t, RectTransform slate, Rect slateRect, out Rect r)
        {
            r = default;
            if (t == null || slate == null) return false;
            var w = (t.anchorMax.x - t.anchorMin.x) * slateRect.width;
            var h = (t.anchorMax.y - t.anchorMin.y) * slateRect.height;
            if (w < 1f || h < 1f) return false;
            r = new Rect(
                slateRect.x + t.anchorMin.x * slateRect.width,
                slateRect.y + (1f - t.anchorMax.y) * slateRect.height,
                w, h);
            return true;
        }

        static RectTransform Find(RectTransform slate, string name)
        {
            if (slate == null) return null;
            for (var i = 0; i < slate.childCount; i++)
            {
                var c = slate.GetChild(i) as RectTransform;
                if (c != null && c.name == name) return c;
            }

            return null;
        }
    }

    /// <summary>
    /// Q9a: the universe's lettering (<see cref="AnimeType"/>) on a Stone text slot that keeps its own size and place (the
    /// main menu's slates, CHOOSE YOUR DUEL's lines). Lines, captions and values take the sub-line face, names and row titles
    /// the display face, in the cosmos sheets' colours. Each keeps its alpha (a rig or the sheet drives it), its line pitch
    /// on a wrapped block, and a line that fit its slot stays one line.
    /// </summary>
    internal static class CosmosLetters
    {
        /// <summary>The cosmos sheets' cap gold (CosmosPaint.Head / SectionCap).</summary>
        internal static readonly Color CapGold = new(.92f, .78f, .42f, 1f);

        /// <summary>The sub-line face at the Text's own size, in <paramref name="color"/> (its own when null); a cap keeps its
        /// tracking (<paramref name="keepTracking"/>). Small type gets a thinner keyline (the sheets' lines are 18 px and up).</summary>
        internal static void Sub(Text t, Color? color = null, bool keepTracking = false, bool keepLine = true)
        {
            if (t == null) return;
            var was = t.color;
            var one = keepLine && OneLine(t);
            var pitch = Pitch(t);
            var ls = t.GetComponent<LetterSpacingEffect>();
            var track = ls != null ? ls.Spacing : 0f;
            AnimeType.Sub(t, t.fontSize, figures: true);   // Q9a2: the slates' short value lines (Lv 100, 0 / 10, 40/40 ...)
            if (keepTracking && ls != null) ls.Spacing = track;
            if (t.TryGetComponent(out InkKeyline key))
                key.Set(AnimeType.Ink, Mathf.Max(.8f, AnimeType.KeySub * Mathf.Min(1f, t.fontSize / 18f)));
            var c = color ?? was;
            t.color = new Color(c.r, c.g, c.b, was.a);
            t.resizeTextForBestFit = false;
            Repitch(t, pitch);
            if (one) KeepLine(t);
        }

        /// <summary>The display face at the Text's own size, its case kept: <paramref name="bands"/> = the cream-to-gold
        /// bands of a name, else the flat cream of a list row. A title that wrapped in its slot still wraps.</summary>
        internal static void Title(Text t, bool bands, float tracking, bool keepLine = true)
        {
            if (t == null) return;
            var was = t.color;
            var wrap = t.horizontalOverflow;
            var one = keepLine && OneLine(t);
            var pitch = Pitch(t);
            var key = t.fontSize > 34 ? AnimeType.KeyTitle : 2f;
            AnimeType.Title(t, t.fontSize, key, tracking: tracking, upper: false, noBands: !bands);
            var c = t.color;
            t.color = new Color(c.r, c.g, c.b, was.a);
            t.horizontalOverflow = wrap;
            t.resizeTextForBestFit = false;
            Repitch(t, pitch);
            if (one) KeepLine(t);
        }

        /// <summary>A line's drawn width (its tracking included).</summary>
        internal static float Width(Text t)
        {
            if (t == null || string.IsNullOrEmpty(t.text)) return 0f;
            var ls = t.GetComponent<LetterSpacingEffect>();
            return t.preferredWidth + (ls != null ? ls.Spacing * t.text.Length : 0f);
        }

        /// <summary>One line that fits its rect (no break, not wider than the rect).</summary>
        static bool OneLine(Text t)
        {
            if (t == null || string.IsNullOrEmpty(t.text) || t.text.IndexOf('\n') >= 0) return false;
            var w = t.rectTransform.rect.width;
            return w > 1f && Width(t) <= w + 1f;
        }

        /// <summary>A line that fit its slot in the Stone's face fits it in the new one: stepped down (to 80 %), then left
        /// on one line rather than broken.</summary>
        internal static void KeepLine(Text t) => KeepLine(t, t.rectTransform.rect.width);

        /// <summary>Q9a2: <see cref="KeepLine(Text)"/> inside <paramref name="max"/> stage px (a line that must stay clear of
        /// something at its box's end).</summary>
        internal static void KeepLine(Text t, float max)
        {
            if (t == null || max <= 1f || Width(t) <= max + .5f) return;
            TextFx.FitWidth(t, max, Mathf.Max(8, Mathf.RoundToInt(t.fontSize * .8f)));
            if (Width(t) > max + .5f) t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        /// <summary>Q9a2: the width a left-aligned line may take from its rect's left edge: on to its parent's right edge (less
        /// the slate's rim, 26 px) or to the nearest other piece on its line, whichever comes first (12 px short of it). A line
        /// that is not left-aligned keeps its own rect's width.</summary>
        internal static float RoomRight(Text t)
        {
            if (t == null) return 0f;
            var rt = t.rectTransform;
            var own = rt.rect.width;
            var a = t.alignment;
            if (a != TextAnchor.UpperLeft && a != TextAnchor.MiddleLeft && a != TextAnchor.LowerLeft) return own;
            if (!(rt.parent is RectTransform parent)) return own;
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var lo = parent.InverseTransformPoint(c[0]);
            var hi = parent.InverseTransformPoint(c[2]);
            var right = parent.rect.xMax - 26f;
            for (var i = 0; i < parent.childCount; i++)
            {
                var s = parent.GetChild(i) as RectTransform;
                if (s == null || s == rt || !s.gameObject.activeInHierarchy || s.GetComponentInChildren<Graphic>(false) == null) continue;
                s.GetWorldCorners(c);
                var slo = parent.InverseTransformPoint(c[0]);
                var shi = parent.InverseTransformPoint(c[2]);
                // a piece on the name's line (overlapping its height) that starts to the right of the name's middle
                if (shi.y <= lo.y || slo.y >= hi.y || slo.x <= (lo.x + hi.x) * .5f) continue;
                right = Mathf.Min(right, slo.x - 12f);
            }

            return Mathf.Max(own, right - lo.x);
        }

        /// <summary>A name kept inside <paramref name="maxWidth"/>: stepped down to <paramref name="minSize"/>, then cut with
        /// an ellipsis (MenuV6Stage.KeepInColumn's rule).</summary>
        internal static void KeepIn(Text t, float maxWidth, int minSize)
        {
            if (t == null || maxWidth <= 1f) return;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            TextFx.FitWidth(t, maxWidth, minSize);
            if (Width(t) <= maxWidth) return;
            var s = t.text;
            for (var n = s.Length - 1; n > 1; n--)
            {
                t.text = s.Substring(0, n).TrimEnd() + "…";
                if (Width(t) <= maxWidth) return;
            }
        }

        /// <summary>The line pitch of a wrapped block (its set line spacing), or -1 when it has none.</summary>
        static float Pitch(Text t)
        {
            var f = t.font;
            if (f == null || f.fontSize <= 0 || f.lineHeight <= 0 || Mathf.Abs(t.lineSpacing - 1f) < 1e-3f) return -1f;
            return f.lineHeight * t.fontSize / (float)f.fontSize * t.lineSpacing;
        }

        static void Repitch(Text t, float pitch)
        {
            var f = t.font;
            if (pitch <= 0f || f == null || f.fontSize <= 0 || f.lineHeight <= 0) return;
            var natural = f.lineHeight * t.fontSize / (float)f.fontSize;
            if (natural > 0f) t.lineSpacing = Mathf.Clamp(pitch / natural, .5f, 2f);
        }
    }
}
