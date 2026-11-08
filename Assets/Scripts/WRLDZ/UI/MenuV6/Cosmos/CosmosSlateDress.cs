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
            HideRules(parts.SlateL, hidden);
            HideRules(parts.SlateR, hidden);
            Frame(parts.DeckPlaque);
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
            var y = top + 48f;
            Row(slate, slateRect, y, "icon_tear", "News1", "News1Sub");
            y = Mathf.Max(y + 84f, y + 30f + Rows.Height(Find(slate, "News1Sub")) + 24f);
            Row(slate, slateRect, y, "icon_tablet", "News2", "News2Sub");
            var ev = Mathf.Max(y + 88f, y + 30f + Rows.Height(Find(slate, "News2Sub")) + 18f);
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
        }

        static void Row(RectTransform slate, Rect slateRect, float y, string icon, string title, string sub)
        {
            PlaceY(slate, slateRect, icon, y + 6f);
            PlaceY(slate, slateRect, title, y + 2f);
            PlaceY(slate, slateRect, sub, y + 30f);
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
}
