using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.UI.Shell;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// BUILD_PLAN D9 / §6 P3: the boot's Splash and Credits left the automatic path, so SETTINGS carries the credit text as a
    /// CREDITS row that opens a small sheet (the same false door) with the boot's own words (BootFlowUI.CreditsText). The row is
    /// appended from outside SettingsScreen (its file carries a peer's uncommitted edits; decision in PROGRESS_p3code).
    /// </summary>
    public static class SheetCredits
    {
        public const string RowLabel = "Credits";

        /// <summary>Q4d: sign-out lives here (Pokemon GO style), not on the home screen: "Sign out · fold the disk", a second
        /// tap within 3 s confirms. The menu sets <see cref="SignOut"/> to its own fold (its STAY / FOLD sheet); anywhere else
        /// it logs out and returns to Boot.</summary>
        public const string SignOutLabel = "Sign out  ·  fold the disk";

        public const string SignOutConfirm = "Tap again to sign out";

        public static System.Action SignOut;

        static System.Collections.IEnumerator Disarm(Text txt)
        {
            yield return new WaitForSecondsRealtime(3f);
            if (txt != null) txt.text = SignOutLabel;
        }

        static void AddSignOut(Transform host)
        {
            Button row = null;
            var armed = -10f;
            row = HubChrome.ListRow(host, SignOutLabel, () =>
            {
                var t = row != null ? row.transform.Find("Title") : null;
                var txt = t != null ? t.GetComponent<Text>() : null;
                // the menu confirms on its own STAY / FOLD sheet; elsewhere a second tap within 3 s confirms
                if (SignOut == null && Time.unscaledTime - armed > 3f)
                {
                    armed = Time.unscaledTime;
                    FreeUiKit.PlayClick();
                    if (txt != null)
                    {
                        txt.text = SignOutConfirm;
                        row.StartCoroutine(Disarm(txt));
                    }

                    return;
                }

                FreeUiKit.PlaySelect();
                if (SignOut != null) SignOut();
                else
                {
                    var s = WRLDZ.Core.AppSession.Ensure();
                    s.Logout();
                    s.GoBoot();
                }
            });
            if (row != null) row.name = "SignOut";
        }
        public const string Title = "CREDITS";
        public const string Subtitle = "Project ARGON · Great SaiyaDave";

        /// <summary>
        /// Add ABOUT / Credits to a built SETTINGS sheet (its "List" under the body); false when it has none.
        /// <para>P5 (the P4 landing: the AI rows another session added pushed CREDITS below the fold): ABOUT · Credits is a
        /// footer pinned under the list, so it is on the sheet without scrolling however many rows the list grows; the list
        /// above it closes up (rows to the 56 px tap floor) and, only if it is still taller than its share, scrolls with a
        /// visible hint (decision, PROGRESS_p5code).</para>
        /// </summary>
        public static bool AddRow(RectTransform settingsRoot, Transform modalHost)
        {
            var list = Find(settingsRoot, "List") as RectTransform;
            if (list == null) return false;
            var body = list.parent as RectTransform;
            if (body == null)
            {
                HubChrome.ListHead(list, "ABOUT");
                HubChrome.ListRow(list, RowLabel, () => Open(modalHost));
                AddSignOut(list);
                return true;
            }

            // the footer: the same list type (a VerticalLayoutGroup with the list's own spacing / padding), bottom-anchored
            var foot = new GameObject("CreditsFoot", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            foot.transform.SetParent(body, false);
            var frt = foot.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(list.anchorMin.x, list.anchorMin.y);
            frt.anchorMax = new Vector2(list.anchorMax.x, list.anchorMin.y);
            frt.pivot = new Vector2(.5f, 0f);
            frt.anchoredPosition = Vector2.zero;
            frt.sizeDelta = new Vector2(0f, 0f);
            var src = list.GetComponent<VerticalLayoutGroup>();
            var v = foot.GetComponent<VerticalLayoutGroup>();
            v.spacing = 4f;
            v.childForceExpandHeight = false;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childControlWidth = true;
            v.padding = src != null ? new RectOffset(src.padding.left, src.padding.right, 2, src.padding.bottom) : new RectOffset(4, 4, 2, 4);
            foot.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            HubChrome.ListHead(foot.transform, "ABOUT");
            // Q7: on a wide sheet CREDITS and the sign-out share one line (the list above keeps the room)
            var pair = AboutPair.Make(foot.transform, body, list);
            var credits = HubChrome.ListRow(pair != null ? pair : foot.transform, RowLabel, () =>
            {
                FreeUiKit.PlaySelect();
                Open(modalHost);
            });
            AddSignOut(pair != null ? pair : foot.transform);
            if (pair != null)
            {
                AboutPair.Share(pair, credits);
                AboutPair.AlignLeft(pair, body.rect.width - v.padding.left - v.padding.right);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(frt);
            var footH = LayoutUtility.GetPreferredHeight(frt);

            // the list's own viewport: the body above the footer (clipped: a scrolled list never runs under it)
            var view = new GameObject("ListView", typeof(RectTransform), typeof(RectMask2D));
            view.transform.SetParent(body, false);
            view.transform.SetSiblingIndex(list.GetSiblingIndex());
            var vrt = view.GetComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = new Vector2(0f, footH + FootGap);
            vrt.offsetMax = Vector2.zero;
            list.SetParent(vrt, false);
            FitList(list);
            return true;
        }

        /// <summary>Q7: the room between the list's viewport and the pinned footer.</summary>
        const float FootGap = 12f;

        /// <summary>Q7: a scrolling list's rows fade into the viewport's edges (px) instead of being cut.</summary>
        const int ScrollSoftness = 22;

        /// <summary>Q7: the ABOUT line's pair (CREDITS + the sign-out on one line on a wide sheet).</summary>
        static class AboutPair
        {
            /// <summary>Q7: a one-line pair under ABOUT when the body is wide enough for both words on one line (about 26 times
            /// the list rows' title size); null on a narrow sheet (the two rows stack, as before).</summary>
            public static Transform Make(Transform foot, RectTransform body, RectTransform list)
            {
                if (foot == null || body == null) return null;
                var fs = 0f;
                if (list != null)
                    foreach (var b in list.GetComponentsInChildren<Button>(true))
                    {
                        var t = b.transform.Find("Title");
                        var tt = t != null ? t.GetComponent<Text>() : null;
                        if (tt == null) continue;
                        fs = tt.fontSize;
                        break;
                    }

                var w = body.rect.width;
                if (fs <= 0f || w < fs * 26f) return null;
                var go = new GameObject("AboutPair", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                go.transform.SetParent(foot, false);
                var h = go.GetComponent<HorizontalLayoutGroup>();
                h.spacing = Mathf.Round(fs * .5f);
                h.childControlWidth = true;
                h.childControlHeight = true;
                h.childForceExpandWidth = false;
                h.childForceExpandHeight = true;
                go.GetComponent<LayoutElement>().flexibleWidth = 1f;
                return go.transform;
            }

            /// <summary>Q7: CREDITS takes the short share of the pair, the sign-out (the longer words) the rest; the pair is as tall
            /// as its taller row.</summary>
            public static void Share(Transform pair, Button credits)
            {
                var hmax = 0f;
                for (var i = 0; i < pair.childCount; i++)
                {
                    var c = pair.GetChild(i);
                    if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>();
                    le.flexibleWidth = credits != null && c == credits.transform ? 1f : 1.9f;
                    le.minWidth = 0f;
                    le.preferredWidth = 0f;
                    hmax = Mathf.Max(hmax, Mathf.Max(le.minHeight, le.preferredHeight));
                }

                if (hmax > 0f && pair.TryGetComponent(out LayoutElement pl)) pl.minHeight = pl.preferredHeight = hmax;
            }

            /// <summary>Q7c: the pair's left word (CREDITS) starts where every full-width row's does. ListRow insets a title by 6 % of
            /// its own row, so in the narrow CREDITS half the word sat against its border, ~33 px left of the column above. Q7d: only
            /// the left half: the sign-out starts mid-line anyway, and the wider inset wrapped its words on a portrait sheet.</summary>
            public static void AlignLeft(Transform pair, float fullRowW)
            {
                if (pair == null || fullRowW <= 0f || pair.childCount == 0) return;
                if (!(pair.GetChild(0).Find("Title") is RectTransform t)) return;
                t.anchorMin = new Vector2(0f, t.anchorMin.y);
                t.offsetMin = new Vector2(Mathf.Round(fullRowW * .06f), t.offsetMin.y);
            }
        }

        /// <summary>
        /// SettingsScreen's list has no ScrollRect and grows about its centre (a ContentSizeFitter on stretched anchors). When
        /// its rows (with ABOUT / Credits, and the AI rows another session is adding) are taller than the body, the list is
        /// top-anchored and scrolls inside its BodyHost (the BodyWell's RectMask2D clips it), so the first rows and the Credits
        /// row stay reachable; a list that fits is left exactly as it was built (decision, PROGRESS_p3review).
        /// </summary>
        static void FitList(RectTransform rt)
        {
            var vp = rt != null ? rt.parent as RectTransform : null;
            if (vp == null || rt.GetComponentInParent<ScrollRect>(true) != null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            var need = LayoutUtility.GetPreferredHeight(rt);
            var have = vp.rect.height * (rt.anchorMax.y - rt.anchorMin.y);
            if (have <= 1f || need <= have + .5f) return;
            // P4 (the P3 landing: the CREDITS row sat below the fold): first the rows close up — the list's gaps to 4, its
            // rows (the 64 / 76 px ListRows) down to a 48 px touch floor — so every row, Credits included, is on the sheet;
            // only a list still taller than the body scrolls
            Compact(rt, need, have);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            need = LayoutUtility.GetPreferredHeight(rt);
            if (need <= have + .5f) return;
            rt.anchorMin = new Vector2(rt.anchorMin.x, rt.anchorMax.y);
            rt.pivot = new Vector2(rt.pivot.x, 1f);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 0f);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, need);
            // Q7: the rows fade into the viewport's edges (a row half under the edge no longer reads as cut)
            if (vp.TryGetComponent(out RectMask2D vm)) vm.softness = new Vector2Int(0, ScrollSoftness);
            var sr = vp.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.viewport = vp;
            sr.content = rt;
            sr.scrollSensitivity = 24f;
            ScrollHint.Attach(vp, sr);
        }

        /// <summary>P5: SPEC §9.4's tap floor (56 design px; P4 closed the rows up to 48).</summary>
        const float RowFloor = 56f;

        static void Compact(RectTransform list, float need, float have)
        {
            var vlg = list.GetComponent<VerticalLayoutGroup>();
            if (vlg != null && vlg.spacing > 4f)
            {
                need -= (vlg.spacing - 4f) * Mathf.Max(0, list.childCount - 1);
                vlg.spacing = 4f;
            }

            float rows = 0f, fixedH = 0f;
            for (var i = 0; i < list.childCount; i++)
            {
                var le = list.GetChild(i).GetComponent<LayoutElement>();
                if (le == null) continue;
                if (le.minHeight >= 60f) rows += le.minHeight;
                else fixedH += Mathf.Max(le.minHeight, le.preferredHeight);
            }

            if (rows <= 0f) return;
            var room = rows - (need - have);
            var s = Mathf.Clamp(room / rows, RowFloor / 64f, 1f);   // the 64 px rows close to the floor, no further
            for (var i = 0; i < list.childCount; i++)
            {
                var le = list.GetChild(i).GetComponent<LayoutElement>();
                if (le == null || le.minHeight < 60f) continue;
                le.minHeight = Mathf.Max(RowFloor, Mathf.Round(le.minHeight * s));
                le.preferredHeight = le.minHeight;
            }

            _ = fixedH;
        }

        /// <summary>The credits sheet over the current sheet; its close returns to it.</summary>
        public static RectTransform Open(Transform modalHost)
        {
            DualMenuPresenter.Frame frame = default;
            // Q9a2: on the universe the sheets are see-through glass, so the sheet under CREDITS (SETTINGS) hides while CREDITS is
            // up (both sheets' words showed through each other) and comes back when it closes
            var under = new List<GameObject>();
            if (modalHost != null && CosmosPaint.On(modalHost))
                for (var i = 0; i < modalHost.childCount; i++)
                {
                    var c = modalHost.GetChild(i).gameObject;
                    if (c.activeSelf) under.Add(c);
                }

            void Close()
            {
                DualMenuPresenter.Dismiss(frame);
                foreach (var g in under)
                    if (g != null)
                        g.SetActive(true);
            }

            frame = DualMenuPresenter.BuildFrame(modalHost, Title, Subtitle, Close);
            foreach (var g in under)
                if (g != null && (frame.Root == null || g != frame.Root.gameObject))
                    g.SetActive(false);
            if (frame.BodyHost == null) return frame.Root;
            var body = FloatingPanel.Body(frame.BodyHost, BootFlowUI.CreditsText, 18);
            body.name = "CreditsText";
            body.alignment = TextAnchor.MiddleCenter;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            FloatingPanel.Stretch(body.rectTransform, 12f);
            if (CosmosPaint.On(frame.BodyHost))
            {
                // Q9a (owner 2026-11-10: the remaining menus in the new style): on cosmos glass the universe's sub-line
                // lettering (the caption face, cream), not the Stone's quit slot
                CosmosPaint.BodyText(body, CosmosPaint.PortOf(frame.BodyHost));
                body.alignment = TextAnchor.MiddleCenter;
            }
            else if (SanctuaryChrome.Under(frame.BodyHost))
            {
                // the sheets' own body type (texts.quit .txt: El Messiri 500, #C9D6E2)
                var slot = SanctuaryPaint.Type(frame.BodyHost, "quit", "txt");
                if (slot != null)
                {
                    slot.NoWrap = false;
                    SanctuaryPaint.Style(body, slot, keepSize: false, align: TextAnchor.MiddleCenter);
                    body.horizontalOverflow = HorizontalWrapMode.Wrap;
                    body.verticalOverflow = VerticalWrapMode.Overflow;
                }
            }

            return frame.Root;
        }

        static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var hit = Find(root.GetChild(i), name);
                if (hit != null) return hit;
            }

            return null;
        }
    }

    /// <summary>P5: a list that still scrolls says so — a soft gold chevron at the viewport's bottom edge (above the fade of
    /// the last row) while more rows sit below, gone at the end of the list. Not a tap target.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ScrollHint : MaskableGraphic
    {
        ScrollRect _sr;
        float _shown = -1f;

        public static ScrollHint Attach(RectTransform viewport, ScrollRect sr)
        {
            if (viewport == null || sr == null || viewport.parent == null) return null;
            var go = new GameObject("ScrollHint", typeof(RectTransform), typeof(CanvasRenderer), typeof(ScrollHint));
            go.transform.SetParent(viewport.parent, false);
            go.transform.SetSiblingIndex(viewport.GetSiblingIndex() + 1);
            var h = go.GetComponent<ScrollHint>();
            h._sr = sr;
            h.raycastTarget = false;
            h.color = SanctuaryPaint.Gold;
            var rt = h.rectTransform;
            rt.anchorMin = new Vector2(viewport.anchorMin.x, viewport.anchorMin.y);
            rt.anchorMax = new Vector2(viewport.anchorMax.x, viewport.anchorMin.y);
            rt.pivot = new Vector2(.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, viewport.offsetMin.y);
            rt.sizeDelta = new Vector2(0f, 28f);
            return h;
        }

        void LateUpdate()
        {
            if (_sr == null) return;
            // more below while the content is not scrolled to its end (verticalNormalizedPosition 0 = the bottom)
            var more = _sr.content != null && _sr.viewport != null && _sr.content.rect.height > _sr.viewport.rect.height + 1f &&
                       _sr.verticalNormalizedPosition > .02f;
            var a = more ? 1f : 0f;
            if (Mathf.Approximately(a, _shown)) return;
            _shown = a;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_shown <= 0f) return;
            var r = rectTransform.rect;
            var c = color;
            var cx = r.center.x;
            var y0 = r.yMin + 6f;
            var w = 14f;
            var h = 8f;
            var t = 2.2f;
            void V(float x, float y, float a)
            {
                var v = UIVertex.simpleVert;
                v.position = new Vector3(x, y, 0f);
                var k = c;
                k.a *= a;
                v.color = k;
                vh.AddVert(v);
            }

            // a fade band (the list continues) and the chevron
            V(r.xMin, r.yMin, .0f);
            V(r.xMax, r.yMin, .0f);
            V(r.xMax, r.yMin + 2f, .35f);
            V(r.xMin, r.yMin + 2f, .35f);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
            var b = vh.currentVertCount;
            V(cx - w, y0 + h, .9f);
            V(cx - w + t, y0 + h + t * .6f, .9f);
            V(cx, y0 + t * .6f, .9f);
            V(cx, y0, .9f);
            V(cx + w - t, y0 + h + t * .6f, .9f);
            V(cx + w, y0 + h, .9f);
            vh.AddTriangle(b, b + 1, b + 2);
            vh.AddTriangle(b + 2, b + 3, b);
            vh.AddTriangle(b + 3, b + 2, b + 4);
            vh.AddTriangle(b + 4, b + 5, b + 3);
        }
    }
}
