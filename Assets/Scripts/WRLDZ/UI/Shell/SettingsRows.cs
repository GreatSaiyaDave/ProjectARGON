using System;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.UI.MenuV6;

namespace WRLDZ.UI.Shell
{
    /// <summary>
    /// Q7 (owner, 2026-11-08: "Keep the setting menu type the same. Improve the UI of the settings menu itself and add on and
    /// off triggers to the appropriate options"): SETTINGS keeps its sheet and its list of rows, and each row now shows what
    /// it holds. An on / off option has an ON / OFF switch at its right end (<see cref="SettingsSwitch"/>). A many-way option
    /// shows its current value in gold with a forward chevron (the label is the text before " · ", the value the text after).
    /// A tap anywhere on the row still changes it. A level whose own switch is off dims (AI Variance under "AI Variance
    /// Enabled", AI Intelligence under "AI Intelligence Upgrade"): the duel reads the level only while that switch is on
    /// (AiHeuristicPolicy.GetVariance / GetIntelligence).
    /// </summary>
    public static class SettingsRows
    {
        public const string SwitchName = "Switch";
        public const string ValueName = "Value";
        public const string ChevronName = "Chevron";
        public const string Separator = " · ";

        /// <summary>A level row under a switch that is off: its alpha (it stays readable).</summary>
        public const float DimAlpha = .42f;

        /// <summary>"Size · Compact" → ("Size", "Compact"); without the separator → (the text, "").</summary>
        public static (string label, string value) Split(string text)
        {
            if (string.IsNullOrEmpty(text)) return ("", "");
            var i = text.IndexOf(Separator, StringComparison.Ordinal);
            return i < 0 ? (text.Trim(), "") : (text.Substring(0, i).Trim(), text.Substring(i + Separator.Length).Trim());
        }

        /// <summary>An on / off row: its label, the switch at the right end. <paramref name="initial"/> is the stored value.</summary>
        public static Button Toggle(Transform list, string label, bool initial, Action<bool> onChange = null)
        {
            var on = initial;
            SettingsToggle state = null;
            var btn = HubChrome.ListRow(list, label, () =>
            {
                on = !on;
                if (state != null) state.Set(on);
                onChange?.Invoke(on);
            });
            if (btn == null) return null;
            var title = TitleOf(btn);
            var sw = SettingsSwitch.Attach(btn, title, on);
            state = btn.gameObject.AddComponent<SettingsToggle>();
            state.Label = label ?? "";
            state.Switch = sw;
            state.IsOn = on;
            return btn;
        }

        /// <summary>A many-way row: <paramref name="textFn"/> gives "Label · Value"; the value sits at the right end in gold and
        /// changes in place on a tap (a text with no " · " stays one title, as before).</summary>
        public static Button Cycle(Transform list, Func<string> textFn, Action onCycle)
        {
            var first = textFn != null ? textFn() : "";
            var (label, value) = Split(first);
            Text val = null, title = null;
            var btn = HubChrome.ListRow(list, value.Length > 0 ? label : first, () =>
            {
                onCycle?.Invoke();
                var next = textFn != null ? textFn() : "";
                var (l2, v2) = Split(next);
                if (val != null && v2.Length > 0)
                {
                    SettingsValue.Show(val, title, v2);
                    if (title != null && title.text != l2) title.text = l2;
                }
                else if (title != null) title.text = next;
            });
            if (btn == null) return null;
            title = TitleOf(btn);
            if (value.Length > 0) val = SettingsValue.Attach(btn, title, value);
            SettingsToggle.LinkLevel(btn, label);
            return btn;
        }

        static Text TitleOf(Button btn)
        {
            var t = btn != null ? btn.transform.Find("Title") : null;
            return t != null ? t.GetComponent<Text>() : null;
        }

        /// <summary>The control's height for a row (its title's size and the row's own height decide it).</summary>
        internal static float ControlHeight(Button row, Text title)
        {
            var fs = title != null ? title.fontSize : 16;
            var rowH = 64f;
            if (row != null && row.TryGetComponent(out LayoutElement le)) rowH = Mathf.Max(le.minHeight, le.preferredHeight);
            return Mathf.Clamp(Mathf.Round(Mathf.Max(fs * 1.35f, rowH * .55f)), 22f, 72f);
        }

        /// <summary>The title gives up the row's right end to <paramref name="controlW"/> (its left anchor stays).</summary>
        internal static void MakeRoom(Text title, float controlW, float padR)
        {
            if (title == null) return;
            var rt = title.rectTransform;
            rt.anchorMax = new Vector2(1f, rt.anchorMax.y);
            rt.offsetMax = new Vector2(-(controlW + padR + Mathf.Round(padR * .8f)), rt.offsetMax.y);
        }
    }

    /// <summary>Q7: an on / off row's state, and the level rows that follow it (dimmed while it is off).</summary>
    public sealed class SettingsToggle : MonoBehaviour
    {
        public string Label = "";
        public bool IsOn;
        public SettingsSwitch Switch;
        public event Action<bool> Changed;

        public void Set(bool on)
        {
            IsOn = on;
            if (Switch != null) Switch.Set(on, true);
            Changed?.Invoke(on);
        }

        /// <summary>A level row right after a switch whose label begins with its own ("AI Variance" under "AI Variance
        /// Enabled") follows that switch: dimmed and not tappable while it is off.</summary>
        public static void LinkLevel(Button row, string label)
        {
            if (row == null || string.IsNullOrEmpty(label)) return;
            var t = row.transform;
            var parent = t.parent;
            if (parent == null) return;
            SettingsToggle sw = null;
            for (var i = t.GetSiblingIndex() - 1; i >= 0 && sw == null; i--)
            {
                var c = parent.GetChild(i);
                if (c.TryGetComponent(out SettingsToggle s)) sw = s;
                else if (!c.TryGetComponent(out SettingsLevel _)) break;   // only the rows right under the switch
            }

            if (sw == null || !sw.Label.StartsWith(label + " ", StringComparison.OrdinalIgnoreCase)) return;
            var lvl = row.gameObject.AddComponent<SettingsLevel>();
            lvl.Bind(sw, row);
        }
    }

    /// <summary>Q7: a level row that follows its switch (see <see cref="SettingsToggle.LinkLevel"/>).</summary>
    public sealed class SettingsLevel : MonoBehaviour
    {
        SettingsToggle _sw;
        Button _row;
        CanvasGroup _g;

        public bool Dimmed => _g != null && _g.alpha < .99f;

        public void Bind(SettingsToggle sw, Button row)
        {
            _sw = sw;
            _row = row;
            if (!TryGetComponent(out _g)) _g = gameObject.AddComponent<CanvasGroup>();
            sw.Changed += Apply;
            Apply(sw.IsOn);
        }

        void Apply(bool on)
        {
            if (_g == null) return;
            _g.alpha = on ? 1f : SettingsRows.DimAlpha;
            _g.interactable = on;
            // the row's own pointer effects too (an ArcaneButton bursts and squashes on its own flag; the Stone plate lights
            // on hover), so a dimmed row neither changes nor looks tappable (HubChrome.ListRow does the same for dead rows)
            if (_row != null && _row.TryGetComponent(out WRLDZ.UI.Eldritch.ArcaneButton ab)) ab.SetInteractable(on);
            else if (_row != null) _row.interactable = on;
            if (_row != null && _row.TryGetComponent(out PlateHover ph)) ph.enabled = on;
        }

        void OnDestroy()
        {
            if (_sw != null) _sw.Changed -= Apply;
        }
    }

    /// <summary>Q7: a many-way row's value at the right end: the title's own lettering in gold, a forward chevron after it.
    /// A new value pops in (a short scale ease).</summary>
    public sealed class SettingsValue : MonoBehaviour
    {
        public static readonly Color Gold = new(1f, .851f, .471f, 1f);
        Text _text;
        float _popAt = -10f;

        internal static Text Attach(Button row, Text title, string value)
        {
            if (row == null || title == null) return null;
            var h = SettingsRows.ControlHeight(row, title);
            var padR = Mathf.Round(h * .55f);
            var chevW = Mathf.Round(h * .32f);
            // the value: a copy of the title (the same face, keyline and tracking), right-aligned
            var go = Instantiate(title.gameObject, row.transform, false);
            go.name = SettingsRows.ValueName;
            foreach (var extra in go.GetComponentsInChildren<Transform>(true))
                if (extra != null && extra != go.transform)
                {
                    if (Application.isPlaying) Destroy(extra.gameObject);
                    else DestroyImmediate(extra.gameObject);
                }
            var t = go.GetComponent<Text>();
            t.text = value;
            t.alignment = TextAnchor.MiddleRight;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.color = Gold;
            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(1f, title.rectTransform.anchorMin.y);
            rt.anchorMax = new Vector2(1f, title.rectTransform.anchorMax.y);
            rt.pivot = new Vector2(1f, .5f);
            rt.anchoredPosition = new Vector2(-(padR + chevW + Mathf.Round(h * .2f)), 0f);
            var v = go.AddComponent<SettingsValue>();
            v._text = t;

            var chev = new GameObject(SettingsRows.ChevronName, typeof(RectTransform), typeof(CanvasRenderer), typeof(SettingsChevron));
            chev.transform.SetParent(row.transform, false);
            var c = chev.GetComponent<SettingsChevron>();
            c.color = Gold;
            c.raycastTarget = false;
            var cr = c.rectTransform;
            cr.anchorMin = cr.anchorMax = new Vector2(1f, .5f);
            cr.pivot = new Vector2(1f, .5f);
            cr.sizeDelta = new Vector2(chevW, Mathf.Round(h * .5f));
            cr.anchoredPosition = new Vector2(-padR, 0f);

            Fit(t, title, h);
            return t;
        }

        /// <summary>A new value: the text, the room it takes from the title, and the pop.</summary>
        internal static void Show(Text val, Text title, string value)
        {
            if (val == null) return;
            val.text = value;
            var row = val.transform.parent != null ? val.transform.parent.GetComponent<Button>() : null;
            Fit(val, title, SettingsRows.ControlHeight(row, title));
            if (val.TryGetComponent(out SettingsValue v)) v._popAt = Time.unscaledTime;
        }

        static void Fit(Text val, Text title, float h)
        {
            var padR = Mathf.Round(h * .55f);
            var chevW = Mathf.Round(h * .32f);
            var w = Mathf.Ceil(val.preferredWidth) + 6f;
            var rt = val.rectTransform;
            rt.sizeDelta = new Vector2(w, 0f);
            SettingsRows.MakeRoom(title, w + chevW + Mathf.Round(h * .2f), padR);
        }

        void Update()
        {
            var u = (Time.unscaledTime - _popAt) / .22f;
            var s = u >= 1f || u < 0f ? 1f : 1f + .14f * (1f - u) * (1f - u);
            if (Mathf.Abs(transform.localScale.x - s) > 1e-4f) transform.localScale = new Vector3(s, s, 1f);
        }
    }

    /// <summary>Q7: a small forward chevron (›), drawn, so it never depends on a font's glyphs.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SettingsChevron : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            var t = Mathf.Max(2f, r.width * .34f);   // stroke
            var c = (Color32)color;
            void V(float x, float y)
            {
                var v = UIVertex.simpleVert;
                v.position = new Vector3(x, y, 0f);
                v.color = c;
                vh.AddVert(v);
            }

            // two strokes meeting at the right middle
            V(r.xMin, r.yMax);
            V(r.xMin + t, r.yMax);
            V(r.xMax, r.center.y);
            V(r.xMax - t, r.center.y);
            V(r.xMin, r.yMin);
            V(r.xMin + t, r.yMin);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
            vh.AddTriangle(3, 2, 5);
            vh.AddTriangle(5, 4, 3);
        }
    }

    /// <summary>
    /// Q7: the ON / OFF switch at an on / off row's right end: a pill track (gold when on, dark glass with a gold hairline when
    /// off), a round knob that slides to the lit side, and the state's word inside the track. Drawn (no sprite), so it is the
    /// same on every sheet look; sized from its row (<see cref="SettingsRows.ControlHeight"/>).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SettingsSwitch : MaskableGraphic
    {
        public static readonly Color OnTop = new(1f, .914f, .627f, 1f);
        public static readonly Color OnLow = new(.851f, .635f, .227f, 1f);
        public static readonly Color OffFill = new(.03f, .036f, .085f, .94f);
        public static readonly Color OffRim = new(.86f, .68f, .33f, .62f);
        public static readonly Color OnRim = new(1f, .93f, .66f, 1f);
        public static readonly Color KnobOn = new(.13f, .07f, .02f, 1f);
        public static readonly Color KnobOff = new(.62f, .6f, .56f, 1f);
        public static readonly Color WordOn = new(.16f, .07f, .02f, 1f);
        public static readonly Color WordOff = new(.78f, .76f, .70f, 1f);
        const int Seg = 16;

        float _pos, _target;
        Text _on, _off;

        public bool IsOn => _target > .5f;

        /// <summary>0 = off, 1 = on (mid-slide in between).</summary>
        public float Position => _pos;

        internal static SettingsSwitch Attach(Button row, Text title, bool on)
        {
            if (row == null) return null;
            var h = SettingsRows.ControlHeight(row, title);
            var w = Mathf.Round(h * 2.3f);
            var padR = Mathf.Round(h * .55f);
            var go = new GameObject(SettingsRows.SwitchName, typeof(RectTransform), typeof(CanvasRenderer), typeof(SettingsSwitch));
            go.transform.SetParent(row.transform, false);
            var s = go.GetComponent<SettingsSwitch>();
            s.raycastTarget = false;
            var rt = s.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, .5f);
            rt.pivot = new Vector2(1f, .5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(-padR, 0f);
            s._on = Word(s, "On", "ON", h, true);
            s._off = Word(s, "Off", "OFF", h, false);
            s._pos = s._target = on ? 1f : 0f;
            s.Words();
            SettingsRows.MakeRoom(title, w, padR);
            return s;
        }

        static Text Word(SettingsSwitch s, string name, string text, float h, bool left)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(s.transform, false);
            t.text = text;
            AnimeType.Sub(t, Mathf.Max(10, Mathf.RoundToInt(h * .4f)));
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var rt = t.rectTransform;
            // the free half of the track (the knob covers the other)
            rt.anchorMin = new Vector2(left ? 0f : .5f, 0f);
            rt.anchorMax = new Vector2(left ? .5f : 1f, 1f);
            rt.offsetMin = new Vector2(left ? h * .22f : 0f, 0f);
            rt.offsetMax = new Vector2(left ? 0f : -h * .22f, 0f);
            return t;
        }

        public void Set(bool on, bool animate)
        {
            _target = on ? 1f : 0f;
            if (!animate || !Application.isPlaying) _pos = _target;
            Words();
            SetVerticesDirty();
        }

        void Words()
        {
            if (_on != null) _on.color = new Color(WordOn.r, WordOn.g, WordOn.b, Mathf.SmoothStep(0f, 1f, (_pos - .5f) * 2f));
            if (_off != null) _off.color = new Color(WordOff.r, WordOff.g, WordOff.b, Mathf.SmoothStep(0f, 1f, (.5f - _pos) * 2f));
        }

        void Update()
        {
            if (Mathf.Approximately(_pos, _target)) return;
            var dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            _pos = Mathf.MoveTowards(_pos, _target, dt / .16f);
            Words();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (r.width < 4f || r.height < 4f) return;
            var e = Mathf.SmoothStep(0f, 1f, _pos);
            var rim = Mathf.Max(1.5f, r.height * .05f);
            // the rim, then the track inside it
            Pill(vh, r, Color.Lerp(OffRim, OnRim, e), Color.Lerp(OffRim, OnRim, e));
            var inner = Inset(r, rim);
            Pill(vh, inner, Color.Lerp(OffFill, OnTop, e), Color.Lerp(OffFill, OnLow, e));
            // the knob: a soft shadow, then the knob itself
            var pad = Mathf.Max(2f, r.height * .1f);
            var d = r.height - 2f * pad;
            var x = Mathf.Lerp(r.xMin + pad, r.xMax - pad - d, e);
            var knob = new Rect(x, r.yMin + pad, d, d);
            var sh = new Rect(knob.x - 1f, knob.y - 2f, knob.width + 2f, knob.height + 2f);
            Pill(vh, sh, new Color(0f, 0f, 0f, .35f * (1f - e) + .2f), new Color(0f, 0f, 0f, .35f * (1f - e) + .2f));
            // the knob: muted cream when off; dark ink on the gold when on, with a hairline of light round it
            if (e > .01f) Pill(vh, Inset(knob, -1f), new Color(1f, .95f, .78f, .9f * e), new Color(1f, .95f, .78f, .9f * e));
            var kc = Color.Lerp(KnobOff, KnobOn, e);
            Pill(vh, knob, Color.Lerp(kc, Color.white, .12f * (1f - e) + .06f * e), kc);
        }

        static Rect Inset(Rect r, float k) => new(r.x + k, r.y + k, Mathf.Max(0f, r.width - 2f * k), Mathf.Max(0f, r.height - 2f * k));

        /// <summary>A pill (half-round ends; a circle when square), top / bottom colours, a 1 px feathered edge.</summary>
        static void Pill(VertexHelper vh, Rect r, Color top, Color low)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            var rad = Mathf.Min(r.width, r.height) * .5f;
            var cy = r.center.y;
            var lx = r.xMin + rad;
            var rx = r.xMax - rad;
            Color32 At(float y, float a)
            {
                var c = Color.Lerp(low, top, Mathf.InverseLerp(r.yMin, r.yMax, y));
                c.a *= a;
                return c;
            }

            var start = vh.currentVertCount;
            void V(Vector2 p, float a)
            {
                var v = UIVertex.simpleVert;
                v.position = new Vector3(p.x, p.y, 0f);
                v.color = At(p.y, a);
                vh.AddVert(v);
            }

            V(r.center, 1f);
            // outline: the right half-circle (bottom to top), then the left (top to bottom)
            var n = 0;
            var pts = new Vector2[(Seg + 1) * 2];
            for (var i = 0; i <= Seg; i++)
            {
                var a = -Mathf.PI * .5f + Mathf.PI * i / Seg;
                pts[n++] = new Vector2(rx + Mathf.Cos(a) * rad, cy + Mathf.Sin(a) * rad);
            }

            for (var i = 0; i <= Seg; i++)
            {
                var a = Mathf.PI * .5f + Mathf.PI * i / Seg;
                pts[n++] = new Vector2(lx + Mathf.Cos(a) * rad, cy + Mathf.Sin(a) * rad);
            }

            foreach (var p in pts) V(p, 1f);
            for (var i = 0; i < n; i++)
                vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % n);
            // the feather: 1 px outside, alpha 0
            var f0 = vh.currentVertCount;
            foreach (var p in pts)
            {
                var dir = p - new Vector2(Mathf.Clamp(p.x, lx, rx), cy);
                var o = dir.sqrMagnitude > 1e-6f ? p + dir.normalized : p;
                V(o, 0f);
            }

            for (var i = 0; i < n; i++)
            {
                var a0 = start + 1 + i;
                var a1 = start + 1 + (i + 1) % n;
                var b0 = f0 + i;
                var b1 = f0 + (i + 1) % n;
                vh.AddTriangle(a0, b0, b1);
                vh.AddTriangle(b1, a1, a0);
            }
        }
    }
}
