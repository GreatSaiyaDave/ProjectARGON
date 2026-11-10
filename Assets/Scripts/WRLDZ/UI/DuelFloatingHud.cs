using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Presentation;
using WRLDZ.UI.MenuV6;
using WRLDZ.UI.Shell;

namespace WRLDZ.UI
{
    /// <summary>
    /// Live-duel HUD as KaibaCorp LCD islands. TCG-client grammar:
    /// YOU LP (cyan, left) · gold phase + pips (center) · OPP LP (magenta, right).
    /// Deck / GY / Extra stay on the YOU island. Glanceable, mostly non-blocking.
    /// </summary>
    public class DuelFloatingHud : MonoBehaviour
    {
        public RectTransform Root;
        public Text YouLp;
        public Text YouName;
        public Text OppLp;
        public Text OppName;
        public Text PhaseLabel;
        public Text TurnChip;
        public Text StatusLine;
        public Text DeckCount;
        public Text GyCount;
        public System.Action OnGyClicked;
        public Text ExtraCount;
        public Image PillMp1;
        public Image PillBattle;
        public Image PillMp2;
        public Image PillEnd;
        public RectTransform ActionWindow;
        public RectTransform ActionRow;
        public RectTransform ContextWindow;
        public RectTransform ContextRow;
        public CanvasGroup StatusGroup;
        GameObject _youScoreGo;
        GameObject _phaseGo;
        GameObject _oppScoreGo;

        Color _youLpBase = DuelystUi.Cyan;
        Color _oppLpBase = DuelystUi.Magenta;
        int _lastYouLp = int.MinValue;
        int _lastOppLp = int.MinValue;
        float _youPulse;
        float _oppPulse;
        string _lastStatus;
        float _statusFreshUntil;
        bool _cosmos;

        // Q9e: the status island as built (fractions of the HUD); under the universe LayoutToast sizes it to its words
        const float StatusX0 = 0.34f, StatusY0 = 0.848f, StatusX1 = 0.66f, StatusY1 = 0.898f;

        /// <summary>Q9f: the phase CTA / context band (Actions, Context: fractions of the HUD's height), its chip row's bottom
        /// inset (a fraction of the band) and the row's padding (canvas units).</summary>
        const float ThumbY0 = 0.128f, ThumbY1 = 0.186f, ThumbRowY0 = 0.08f, ThumbRowPad = 4f;

        /// <summary>Q9f: portrait, the bottom corner pieces' top: DuelUI's BottomDock (two 96 stage px capsules, 10 px pads),
        /// stage px from the bottom; its top is y 2128 of 2340 in the q9e portrait captures.</summary>
        const float PortDockTop = 212f;

        /// <summary>Q9f: portrait, the 3D hand fan's highest card (a world fan at a fixed offset from the eye, so a share of
        /// the height from the bottom): y 2134 of 2340 in q9e/q9d_port_inspect (2147 in q9d_port_hud).</summary>
        const float PortFanTop = (2340f - 2134f) / 2340f;

        RectTransform _statusRt;
        bool _scoreShown = true;
        string _toastWords, _toastShown;
        Vector2 _toastRoot;
        bool _toastBusy;
        static readonly TextGenerator ToastGen = new();
        static readonly Regex ToastSep = new(@"\s+·\s+");

        public static DuelFloatingHud Create(Transform parent)
        {
            FreeUiKit.EnsureLoaded();
            var go = new GameObject("DuelFloatingHud", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            FloatingPanel.Stretch(rt);
            var hud = go.AddComponent<DuelFloatingHud>();
            hud.Root = rt;
            hud.Build();
            return hud;
        }

        public const float IslandFillAlpha = 0.34f;
        public const float PipFillAlpha = 0.28f;

        void Build()
        {
            // YOU LP orb — cyan, left. Master Duel / Duel Links always show LP.
            var youIsland = Island(Root, "YouScore", 0.012f, 0.900f, 0.278f, 0.988f,
                new Color(DuelystUi.Cyan.r, DuelystUi.Cyan.g, DuelystUi.Cyan.b, 0.50f), blockRaycasts: false);
            _youScoreGo = youIsland;
            YouName = Label(youIsland.transform, "Who", "YOU", 11, TextAnchor.MiddleLeft, DuelystUi.TextMuted);
            Place(YouName.rectTransform, 0.07f, 0.58f, 0.42f, 0.94f);
            YouLp = Label(youIsland.transform, "LP", "8000", 22, TextAnchor.MiddleRight, DuelystUi.Cyan,
                display: true);
            Place(YouLp.rectTransform, 0.38f, 0.42f, 0.95f, 0.96f);
            DeckCount = Label(youIsland.transform, "Deck", "D—", 12, TextAnchor.MiddleLeft, DuelystUi.TextCream);
            Place(DeckCount.rectTransform, 0.07f, 0.06f, 0.36f, 0.44f);
            GyCount = Label(youIsland.transform, "GY", "GY 0", 12, TextAnchor.MiddleCenter,
                new Color(0.85f, 0.72f, 0.95f, 1f));
            Place(GyCount.rectTransform, 0.36f, 0.06f, 0.66f, 0.44f);
            var gyHit = new GameObject("GyHit", typeof(RectTransform), typeof(Image), typeof(Button));
            gyHit.transform.SetParent(youIsland.transform, false);
            Place(gyHit.GetComponent<RectTransform>(), 0.36f, 0.06f, 0.66f, 0.44f);
            var gyImg = gyHit.GetComponent<Image>();
            gyImg.sprite = UiFoundation.WhiteSprite();
            gyImg.color = new Color(1f, 1f, 1f, 0.01f);
            gyImg.raycastTarget = true;
            gyHit.GetComponent<Button>().onClick.AddListener(() => OnGyClicked?.Invoke());
            ExtraCount = Label(youIsland.transform, "EX", "EX 0", 12, TextAnchor.MiddleRight, DuelystUi.Gold);
            Place(ExtraCount.rectTransform, 0.66f, 0.06f, 0.95f, 0.44f);

            // Phase island — gold banner + rulebook pips (M1 / BP / M2 / EP).
            var phase = Island(Root, "Phase", 0.330f, 0.900f, 0.670f, 0.988f,
                new Color(DuelystUi.Gold.r, DuelystUi.Gold.g, DuelystUi.Gold.b, 0.48f), blockRaycasts: false);
            _phaseGo = phase;
            PhaseLabel = Label(phase.transform, "PhaseTxt", "MAIN PHASE 1", 17, TextAnchor.MiddleCenter,
                DuelystUi.GoldHot, display: true);
            Place(PhaseLabel.rectTransform, 0.04f, 0.46f, 0.96f, 0.94f);
            TurnChip = Label(phase.transform, "Turn", "T1", 12, TextAnchor.MiddleLeft, DuelystUi.TextMuted);
            Place(TurnChip.rectTransform, 0.06f, 0.08f, 0.22f, 0.44f);
            var pips = new GameObject("Pips", typeof(RectTransform));
            pips.transform.SetParent(phase.transform, false);
            Place(pips.GetComponent<RectTransform>(), 0.24f, 0.06f, 0.94f, 0.40f);
            PillMp1 = Pip(pips.transform, "MP1", "M1", 0.00f, 0.24f);
            PillBattle = Pip(pips.transform, "BP", "BP", 0.26f, 0.50f);
            PillMp2 = Pip(pips.transform, "MP2", "M2", 0.52f, 0.76f);
            PillEnd = Pip(pips.transform, "EP", "EP", 0.78f, 1.00f);

            // OPP LP orb — magenta, right. Always on; cinematic AR does not hide LP.
            var oppIsland = Island(Root, "OppScore", 0.722f, 0.900f, 0.988f, 0.988f,
                new Color(DuelystUi.Magenta.r, DuelystUi.Magenta.g, DuelystUi.Magenta.b, 0.50f),
                blockRaycasts: false);
            _oppScoreGo = oppIsland;
            OppName = Label(oppIsland.transform, "Who", "OPP", 11, TextAnchor.MiddleRight, DuelystUi.TextMuted);
            Place(OppName.rectTransform, 0.52f, 0.58f, 0.93f, 0.94f);
            OppLp = Label(oppIsland.transform, "LP", "8000", 22, TextAnchor.MiddleLeft, DuelystUi.Magenta,
                display: true);
            Place(OppLp.rectTransform, 0.06f, 0.12f, 0.70f, 0.78f);

            // One-sentence status — toast, not a permanent bar. Hidden until a line lands.
            var status = Island(Root, "Status", StatusX0, StatusY0, StatusX1, StatusY1,
                new Color(0.04f, 0.06f, 0.10f, 0.22f), blockRaycasts: false);
            StatusGroup = status.AddComponent<CanvasGroup>();
            StatusGroup.blocksRaycasts = false;
            StatusGroup.interactable = false;
            StatusGroup.alpha = 0f;
            StatusLine = Label(status.transform, "Line", "", 12, TextAnchor.MiddleCenter, DuelystUi.TextCream);
            Place(StatusLine.rectTransform, 0.03f, 0.08f, 0.97f, 0.92f);
            StatusLine.horizontalOverflow = HorizontalWrapMode.Wrap;
            StatusLine.verticalOverflow = VerticalWrapMode.Truncate;
            status.SetActive(false);

            // Phase CTAs — floating chips, no black well behind them.
            ActionWindow = Island(Root, "Actions", 0.28f, ThumbY0, 0.72f, ThumbY1,
                new Color(0f, 0f, 0f, 0f), blockRaycasts: false).GetComponent<RectTransform>();
            ClearIslandPlate(ActionWindow);
            ActionRow = Row(ActionWindow, "Row", 0.02f, ThumbRowY0, 0.98f, 0.92f);

            // Pass / Cancel / Tributes — same band, only while a window is open.
            ContextWindow = Island(Root, "Context", 0.28f, ThumbY0, 0.72f, ThumbY1,
                new Color(0f, 0f, 0f, 0f), blockRaycasts: false).GetComponent<RectTransform>();
            ClearIslandPlate(ContextWindow);
            ContextRow = Row(ContextWindow, "Row", 0.02f, ThumbRowY0, 0.98f, 0.92f);
            ContextWindow.gameObject.SetActive(false);

            if (DuelCosmos.On) CosmosDress(gyImg, status);
        }

        /// <summary>
        /// Q9d (owner 2026-11-10: "Be sure to include preduel and duel UI"): the islands in the universe look, built as above
        /// and then restyled (the Island(...) calls, names and rects stay): YOU / PHASE / OPP as glass slates with the gold
        /// rim, the LP numerals in the anime display face (flat, so their state colour and the hit pulse still show), the phase
        /// in the header lettering, the small counts and pip words in the caption face, and the status toast as the sheets'
        /// glass status strip. The pips themselves stay DuelUI's (it repaints them each phase).
        /// </summary>
        void CosmosDress(Image gyHit, GameObject status)
        {
            _cosmos = true;
            foreach (var go in new[] { _youScoreGo, _phaseGo, _oppScoreGo })
                if (go != null && go.TryGetComponent(out Image img))
                    DuelCosmos.Panel(img, 12f);

            Numerals(YouLp);
            Numerals(OppLp);
            _youLpBase = CosmosLp(int.MaxValue, true);
            _oppLpBase = CosmosLp(int.MaxValue, false);
            ApplyLpPulse(YouLp, 0f, _youLpBase);
            ApplyLpPulse(OppLp, 0f, _oppLpBase);
            DuelCosmos.Title(PhaseLabel, .6f);
            // Q9e: names in the caption face; turn, counts and pips in figures ("T1", "D35", "GY 0", "M1")
            Small(YouName, .8f, false, false);
            Small(OppName, .8f, false, false);
            Small(TurnChip, .8f, false, true);
            Small(DeckCount, .8f, false, true);
            Small(GyCount, .8f, false, true);
            Small(ExtraCount, .8f, true, true);
            foreach (var pip in new[] { PillMp1, PillBattle, PillMp2, PillEnd })
            {
                var l = pip != null ? pip.GetComponentInChildren<Text>(true) : null;
                if (l == null) continue;
                // Q9f: one face for the four pips (M1 BP M2 EP), the display face flat (DuelUI's SetPhasePill colours it):
                // switching by digits put M1 / M2 in the display face and BP / EP in the caption face
                var pk = DuelCosmos.K(l.transform);
                var align = l.alignment;
                AnimeType.Title(l, Mathf.Max(8, Mathf.RoundToInt(CosmosPaint.CaptionSize(DuelCosmos.Port(l.transform)) * pk * .7f)),
                    Mathf.Max(1f, AnimeType.KeySub * pk * .75f), tracking: 0f, upper: false, noBands: true);
                l.alignment = align;
                l.color = AnimeType.SubCream;
            }

            if (gyHit != null)
            {
                // a 0.01 white hit drew a light box in linear colour (the map pins, Q8s): clear, still the tap target
                gyHit.color = new Color(1f, 1f, 1f, 0f);
                gyHit.canvasRenderer.cullTransparentMesh = false;
            }

            if (status != null && StatusLine != null && DuelCosmos.Toast(status.GetComponent<Image>(), StatusLine) != null)
            {
                // Q9e: never truncated: LayoutToast fits the words and the strip to at most two lines, and in portrait moves
                // the strip off the board. Q9f: its words in one face whatever they say (ToastFace)
                ToastFace();
                StatusLine.verticalOverflow = VerticalWrapMode.Overflow;
                _statusRt = status.GetComponent<RectTransform>();
                StatusLine.RegisterDirtyLayoutCallback(OnToastWords);
            }
        }

        void OnDestroy()
        {
            if (StatusLine != null) StatusLine.UnregisterDirtyLayoutCallback(OnToastWords);
        }

        /// <summary>Q9e: new words (SetStatus, or DuelUI writing the Text itself) are laid out at once.</summary>
        void OnToastWords()
        {
            if (StatusLine == null) return;
            // Q9f: words emptied (DuelUI writing "" into the Text) hide the strip at once, not after its fade
            if (_cosmos && StatusGroup != null && ToastEmpty) StatusGroup.alpha = 0f;
            if (_toastBusy || StatusLine.text == _toastShown) return;
            LayoutToast();
        }

        /// <summary>Q9f: the toast has no words to show (its strip stays hidden until words arrive).</summary>
        bool ToastEmpty => StatusLine == null || string.IsNullOrWhiteSpace(StatusLine.text);

        /// <summary>
        /// Q9f: the toast's words in one face whatever they say: the display face, flat, in the line's own tone (DuelUI's
        /// StatusTone: cream, warm gold, carnelian). Switching by digits drew "Drawing 5 cards…" and "LIFE POINTS 8000" in the
        /// display face but "Drawing a card..." and "DUEL DISK — ACTIVATE" in the caption face, beat to beat; the caption face's
        /// own 1 and 0 read as I and O, so the one face is the display face (as the HUD's pips). Dresses again only when
        /// another style put another face on it (DuelUI's DuelCosmos.Toast after Create letters it as a caption).
        /// </summary>
        void ToastFace()
        {
            var t = StatusLine;
            if (t == null) return;
            var face = AnimeType.Display(out _);
            if (face == null) return;
            if (t.font == face && !t.TryGetComponent(out SubFigures _) && !t.TryGetComponent(out BandFaceEffect _)) return;
            var c = t.color;
            var align = t.alignment;
            AnimeType.Title(t, t.fontSize, Mathf.Max(1f, AnimeType.KeySub * DuelCosmos.K(t.transform)), tracking: 0f,
                upper: false, noBands: true);
            t.color = c;
            t.alignment = align;
        }

        /// <summary>
        /// Q9e: the status toast under the universe. Its words fit on at most two lines: one line at the caption size when it
        /// fits, else two lines broken at a " · " separator (the separator goes with the break, so none dangles at a line's
        /// start or end), the size stepping down to 60 % until both lines fit; plain words wrap at spaces. Landscape keeps the
        /// built strip (top centre, under the phase island) and grows it down for a second line. Portrait (the AR board at the
        /// top) centres the strip as wide as its words (from the built width to the screen less 48 stage px a side); with the
        /// score islands shown it hangs under them. Q9f: without them it sits low, over the dock and the hand fan and under the
        /// phase CTA / context chips (under the board it ran into the referee's caption over the robot's head).
        /// </summary>
        void LayoutToast()
        {
            if (_toastBusy || !_cosmos || StatusLine == null || _statusRt == null || Root == null) return;
            var now = StatusLine.text ?? "";
            var root = Root.rect.size;
            if (now == _toastShown && root == _toastRoot) return;
            if (!StatusLine.gameObject.activeInHierarchy || root.x < 2f || root.y < 2f || StatusLine.font == null)
                return;   // laid out when it shows (Text.OnEnable re-dirties it)
            if (now != _toastShown) _toastWords = now;
            var words = _toastWords ?? "";
            _toastBusy = true;
            try
            {
                // the face its words take, before measuring (DuelUI re-dresses the toast after Create in the caption face;
                // Q9f: this puts the one display face back)
                ToastFace();
                var port = root.y > root.x;
                var k = DuelCosmos.K(Root);
                var baseSize = Mathf.Max(8, Mathf.RoundToInt(CosmosPaint.CaptionSize(port) * k));
                var minSize = Mathf.Max(8, Mathf.RoundToInt(baseSize * .6f));
                var padH = 18f * k;
                var padV = 9f * k;
                float maxW, minW, minH;
                // Q9f: portrait without the score islands (the AR board at the top) the strip sits low (under the board it
                // ran into the referee's three-line caption over the robot's head)
                var low = port && !_scoreShown;
                if (port)
                {
                    maxW = root.x - 2f * 48f * k;
                    minW = Mathf.Min(maxW, (StatusX1 - StatusX0) * root.x);
                    minH = 3f * CosmosPaint.CaptionSize(true) * k;
                }
                else
                {
                    maxW = minW = (StatusX1 - StatusX0) * root.x;
                    minH = (StatusY1 - StatusY0) * root.y;
                }

                var size = baseSize;
                float textW = 0f, textH = 0f;
                var shown = words;
                if (words.Length > 0)
                    shown = FitToast(words, baseSize, minSize, maxW - 2f * padH, out size, out textW, out textH);
                var w = Mathf.Clamp(textW + 2f * padH, minW, maxW);
                var h = Mathf.Max(minH, textH + 2f * padV);
                if (low)
                {
                    // Q9f: centred in the free band between the dock / hand fan (below) and the phase CTA / context chips
                    // (above): at 1080 x 2340 that band is y 2026-2128, the strip ~15 px clear of each (at least 8)
                    var foot = Mathf.Max(PortDockTop * k, PortFanTop * root.y);
                    var chips = (ThumbY0 + ThumbRowY0 * (ThumbY1 - ThumbY0)) * root.y + ThumbRowPad;
                    _statusRt.anchorMin = _statusRt.anchorMax = new Vector2(.5f, 0f);
                    _statusRt.pivot = new Vector2(.5f, 0f);
                    _statusRt.sizeDelta = new Vector2(w, h);
                    _statusRt.anchoredPosition = new Vector2(0f, foot + Mathf.Max(8f * k, (chips - foot - h) * .5f));
                }
                else
                {
                    _statusRt.anchorMin = _statusRt.anchorMax = new Vector2(.5f, StatusY1);
                    _statusRt.pivot = new Vector2(.5f, 1f);
                    _statusRt.sizeDelta = new Vector2(w, h);
                    _statusRt.anchoredPosition = Vector2.zero;
                }
                var lr = StatusLine.rectTransform;
                lr.anchorMin = Vector2.zero;
                lr.anchorMax = Vector2.one;
                lr.offsetMin = new Vector2(padH, padV);
                lr.offsetMax = new Vector2(-padH, -padV);
                StatusLine.fontSize = size;
                StatusLine.horizontalOverflow = HorizontalWrapMode.Wrap;
                StatusLine.verticalOverflow = VerticalWrapMode.Overflow;
                _toastShown = shown;
                StatusLine.text = shown;
                _toastShown = StatusLine.text;
                _toastRoot = root;
            }
            finally
            {
                _toastBusy = false;
            }
        }

        /// <summary>Q9e: the toast's words as shown and their size; <paramref name="textW"/> / <paramref name="textH"/> the
        /// block they take (canvas units).</summary>
        string FitToast(string words, int baseSize, int minSize, float maxW, out int size, out float textW, out float textH)
        {
            var parts = new List<string>();
            var seps = new List<string>();
            var at = 0;
            foreach (Match m in ToastSep.Matches(words))
            {
                parts.Add(words.Substring(at, m.Index - at));
                seps.Add(m.Value);
                at = m.Index + m.Length;
            }

            parts.Add(words.Substring(at));
            string shown = null;
            var wrapped = false;
            for (size = baseSize; size >= minSize; size--)
            {
                var slack = ToastSlack(size);
                if (ToastWidth(words, size) + slack <= maxW)
                {
                    shown = words;
                    break;
                }

                if (parts.Count > 1)
                {
                    var two = TwoLines(parts, seps, size, out var w2);
                    if (two != null && w2 + slack <= maxW)
                    {
                        shown = two;
                        break;
                    }
                }
                else if (ToastLines(words, size, maxW) <= 2)
                {
                    shown = words;
                    wrapped = true;
                    break;
                }
            }

            if (shown == null)
            {
                // still too long at 60 %: separators break greedily (never dangling), plain words wrap
                size = minSize;
                wrapped = parts.Count <= 1;
                shown = wrapped ? words : Greedy(parts, seps, size, maxW - ToastSlack(size));
            }

            textW = wrapped ? maxW : Mathf.Min(maxW, ToastWidth(shown, size) + ToastSlack(size));
            textH = ToastHeight(shown, size, wrapped ? maxW : textW);
            return shown;
        }

        /// <summary>Q9e: the ink keyline on both sides and the display face's slant (figures) past the generator's width.</summary>
        static float ToastSlack(int size) => 2f * AnimeType.KeySub + .2f * size;

        string TwoLines(List<string> parts, List<string> seps, int size, out float width)
        {
            string best = null;
            width = float.MaxValue;
            for (var i = 1; i < parts.Count; i++)
            {
                var a = JoinParts(parts, seps, 0, i);
                var b = JoinParts(parts, seps, i, parts.Count);
                var w = Mathf.Max(ToastWidth(a, size), ToastWidth(b, size));
                if (w >= width) continue;
                width = w;
                best = a + "\n" + b;
            }

            return best;
        }

        string Greedy(List<string> parts, List<string> seps, int size, float maxW)
        {
            var sb = new StringBuilder(parts[0]);
            var line = parts[0];
            for (var i = 1; i < parts.Count; i++)
            {
                var next = line + seps[i - 1] + parts[i];
                if (ToastWidth(next, size) <= maxW)
                {
                    sb.Append(seps[i - 1]).Append(parts[i]);
                    line = next;
                }
                else
                {
                    sb.Append('\n').Append(parts[i]);
                    line = parts[i];
                }
            }

            return sb.ToString();
        }

        static string JoinParts(List<string> parts, List<string> seps, int from, int to)
        {
            var sb = new StringBuilder(parts[from]);
            for (var i = from + 1; i < to; i++) sb.Append(seps[i - 1]).Append(parts[i]);
            return sb.ToString();
        }

        /// <summary>Q9e: the generator settings of the toast's Text at <paramref name="size"/> (its face, style and scale).</summary>
        TextGenerationSettings ToastSettings(int size, float width, bool wrap)
        {
            var st = StatusLine.GetGenerationSettings(new Vector2(width, 0f));
            st.fontSize = size;
            st.resizeTextForBestFit = false;
            st.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            st.verticalOverflow = VerticalWrapMode.Overflow;
            return st;
        }

        float ToastPpu => Mathf.Max(1e-4f, StatusLine.pixelsPerUnit);

        /// <summary>The widest line of <paramref name="s"/> (explicit breaks only), with the letter spacing.</summary>
        float ToastWidth(string s, int size)
        {
            var w = ToastGen.GetPreferredWidth(s, ToastSettings(size, 0f, false)) / ToastPpu;
            if (StatusLine.TryGetComponent(out LetterSpacingEffect ls) && ls.Spacing > 0f)
            {
                var longest = 0;
                foreach (var l in s.Split('\n')) longest = Mathf.Max(longest, l.Length);
                w += ls.Spacing * longest;
            }

            return w;
        }

        int ToastLines(string s, int size, float width)
        {
            ToastGen.Populate(s, ToastSettings(size, width, true));
            return ToastGen.lineCount;
        }

        float ToastHeight(string s, int size, float width) =>
            ToastGen.GetPreferredHeight(s, ToastSettings(size, width, true)) / ToastPpu;

        /// <summary>Q9d: LP numerals in the display face without colour bands (Update tints them by state and pulse).</summary>
        static void Numerals(Text t)
        {
            if (t == null) return;
            var align = t.alignment;
            var k = DuelCosmos.K(t.transform);
            var size = Mathf.Max(10, Mathf.RoundToInt(CosmosPaint.HeadSize(DuelCosmos.Port(t.transform)) * k * .75f));
            DuelTextFit.Pause(t);
            AnimeType.Title(t, size, Mathf.Max(1f, 2.2f * k * .75f), tracking: 0f, upper: false, noBands: true);
            t.alignment = align;
            t.resizeTextForBestFit = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            DuelTextFit.Attach(t, size, Mathf.Max(8, Mathf.RoundToInt(size * .5f)));
        }

        /// <summary>Q9d: a small count / name in the caption face, refitted to its rect when its words change. Q9e: a count in
        /// figures (<paramref name="figures"/>: the caption face's 1 and 0 read as I and O); a name keeps the caption face.</summary>
        static void Small(Text t, float scale, bool warm, bool figures)
        {
            if (DuelCosmos.Sub(t, scale, warm) == null) return;
            var c = t.color;
            AnimeType.Sub(t, t.fontSize, figures);
            t.color = c;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            DuelTextFit.Attach(t, t.fontSize, Mathf.Max(8, Mathf.RoundToInt(t.fontSize * .6f)));
        }

        /// <summary>Q9d: the LP colours on glass: yours warm gold, the opponent's cream, both carnelian under 2000 and a deep
        /// carnelian at 0 (the universe's danger hue).</summary>
        static Color CosmosLp(int lp, bool you) =>
            lp <= 0 ? new Color(.86f, .36f, .28f, 1f)
            : lp < 2000 ? CosmosPaint.Carnelian
            : you ? CosmosPaint.GoldTop : AnimeType.Cream;

        void Update()
        {
            _youPulse = Mathf.MoveTowards(_youPulse, 0f, Time.unscaledDeltaTime * 5.5f);
            _oppPulse = Mathf.MoveTowards(_oppPulse, 0f, Time.unscaledDeltaTime * 5.5f);
            ApplyLpPulse(YouLp, _youPulse, _youLpBase);
            ApplyLpPulse(OppLp, _oppPulse, _oppLpBase);

            if (StatusGroup == null) return;
            if (_cosmos && ToastEmpty)
            {
                // Q9f: no words, no strip (an empty slate poked out above the deploy cut-in): hidden until words arrive
                StatusGroup.alpha = 0f;
                return;
            }

            var target = Time.unscaledTime < _statusFreshUntil ? 1f : 0f;
            StatusGroup.alpha = Mathf.MoveTowards(StatusGroup.alpha, target, Time.unscaledDeltaTime * 2.4f);
        }

        // Q9e: the toast lays out again when the screen turns or resizes, or its words changed unseen
        void LateUpdate()
        {
            if (_cosmos) LayoutToast();
        }

        public void SetLifePoints(int you, int opp)
        {
            if (YouLp != null) YouLp.text = you.ToString();
            if (_lastYouLp != int.MinValue && you != _lastYouLp)
            {
                _youPulse = 1f;
                if (YouLp != null)
                    MenuMotion.PlayOn(YouLp.gameObject, MenuMotion.PunchScale(YouLp.rectTransform, 1.22f, 0.22f));
            }
            _lastYouLp = you;
            _youLpBase = you <= 0 ? DuelystUi.Danger : you < 2000 ? DuelystUi.Magenta : DuelystUi.Cyan;
            if (_cosmos) _youLpBase = CosmosLp(you, true);   // Q9d

            if (OppLp != null) OppLp.text = opp.ToString();
            if (_lastOppLp != int.MinValue && opp != _lastOppLp)
            {
                _oppPulse = 1f;
                if (OppLp != null)
                    MenuMotion.PlayOn(OppLp.gameObject, MenuMotion.PunchScale(OppLp.rectTransform, 1.22f, 0.22f));
            }
            _lastOppLp = opp;
            _oppLpBase = opp <= 0 ? DuelystUi.Danger : opp < 2000 ? new Color(1f, 0.55f, 0.35f, 1f) : DuelystUi.Magenta;
            if (_cosmos) _oppLpBase = CosmosLp(opp, false);   // Q9d
        }

        public void SetNames(string you, string opp)
        {
            if (YouName != null) YouName.text = string.IsNullOrEmpty(you) ? "YOU" : you;
            if (OppName != null) OppName.text = string.IsNullOrEmpty(opp) ? "OPP" : opp;
        }

        public void SetCounts(int deck, int gy, int extra)
        {
            if (DeckCount != null) DeckCount.text = "D" + deck;
            if (GyCount != null) GyCount.text = "GY " + gy;
            if (ExtraCount != null) ExtraCount.text = "EX " + extra;
        }

        public void SetTurn(int turn)
        {
            if (TurnChip != null)
                TurnChip.text = turn > 0 ? "T" + turn : "";
        }

        public void SetStatus(string line)
        {
            if (StatusLine == null) return;
            line ??= "";
            // Q9e: the same words again keep their laid-out lines (LayoutToast breaks them at a separator)
            if (!(_cosmos && line == _toastWords && StatusLine.text == _toastShown))
                StatusLine.text = line;
            if (line != _lastStatus)
            {
                _lastStatus = line;
                _statusFreshUntil = Time.unscaledTime + 3.2f;
                if (StatusGroup != null) StatusGroup.alpha = 1f;
            }

            var host = StatusLine.transform.parent;
            if (host != null)
                host.gameObject.SetActive(!string.IsNullOrWhiteSpace(line));
            if (_cosmos) LayoutToast();   // Q9e
        }

        /// <summary>AR cluster owns You / Opp / Phase. Overlay keeps action chips only.</summary>
        public void SetScreenScoreVisible(bool on)
        {
            if (_youScoreGo != null) _youScoreGo.SetActive(on);
            if (_phaseGo != null) _phaseGo.SetActive(on);
            if (_oppScoreGo != null) _oppScoreGo.SetActive(on);
            if (_scoreShown == on) return;
            _scoreShown = on;   // Q9e: in portrait the toast hangs under the islands, or (Q9f) sits low without them
            _toastRoot = Vector2.zero;
        }

        public void SetActionsVisible(bool on)
        {
            if (ActionWindow != null)
                ActionWindow.gameObject.SetActive(on);
        }

        public void SetContextVisible(bool on)
        {
            if (ContextWindow != null)
                ContextWindow.gameObject.SetActive(on);
            // Context and phase CTAs share the thumb band — never stack.
            if (on) SetActionsVisible(false);
        }

        static void ApplyLpPulse(Text t, float pulse, Color baseCol)
        {
            if (t == null) return;
            t.color = Color.Lerp(baseCol, Color.white, pulse * 0.55f);
        }

        static void ClearIslandPlate(RectTransform rt)
        {
            if (rt == null) return;
            var img = rt.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = UiFoundation.WhiteSprite();
                img.type = Image.Type.Simple;
                img.color = new Color(1f, 1f, 1f, 0f);
                img.raycastTarget = false;
            }
            var ol = rt.GetComponent<Outline>();
            if (ol != null) ol.enabled = false;
        }

        static GameObject Island(Transform parent, string name, float x0, float y0, float x1, float y1,
            Color edge, bool blockRaycasts)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), x0, y0, x1, y1);
            var img = go.GetComponent<Image>();
            img.raycastTarget = blockRaycasts;
            if (edge.a <= 0.01f)
            {
                img.sprite = UiFoundation.WhiteSprite();
                img.type = Image.Type.Simple;
                img.color = new Color(1f, 1f, 1f, 0f);
            }
            else
            {
                // Same quiet slate as the menus. No second glass plate on top.
                HubChrome.QuietFill(img, new Color(0.055f, 0.063f, 0.110f, IslandFillAlpha), edge,
                    millennia: true);
            }
            return go;
        }

        static RectTransform Row(Transform parent, string name, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            Place(rt, x0, y0, x1, y1);
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8;
            h.padding = new RectOffset(6, 6, 4, 4);   // Q9f: ThumbRowPad is its bottom
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            return rt;
        }

        static Image Pip(Transform parent, string name, string label, float x0, float x1)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), x0, 0.08f, x1, 0.92f);
            var img = go.GetComponent<Image>();
            var pip = ImagineAssets.HudPipIdle();
            img.sprite = pip != null ? pip : UiFoundation.WhiteSprite();
            img.color = pip != null
                ? new Color(1f, 1f, 1f, PipFillAlpha)
                : new Color(0.14f, 0.16f, 0.20f, PipFillAlpha);
            img.raycastTarget = false;
            var t = Label(go.transform, "L", label, 10, TextAnchor.MiddleCenter, DuelystUi.TextCream);
            FloatingPanel.Stretch(t.rectTransform);
            return img;
        }

        static Text Label(Transform parent, string name, string text, int size, TextAnchor align,
            Color color, bool display = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            WrldzType.Style(t, size, display: display, heavyOutline: true);
            t.text = text ?? "";
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        static void Place(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
