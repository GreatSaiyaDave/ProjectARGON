using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// P5 (owner 2026-11-12, asked whether the title, the onboarding and the DECK hall should wear the menu's space look:
    /// "yes"): the boot title in the universe the main menu wears since Q1. It is applied to the built Stone as
    /// <see cref="PuzzleMenu.Apply"/> is applied to the menu: everything new is built first and the Stone's layers are hidden
    /// last, so a failure leaves the Stone whole.
    /// <list type="bullet">
    /// <item>The menu's sky (<see cref="CosmosSky"/>) and its Tesla cracks on the menu's own terminals, grown in as the title
    /// goes live: the universe's cracks are the title's cracks now (the Tears were the Stone's).</item>
    /// <item>The owner's 3D Millennium Puzzle (<see cref="AssembledPuzzle"/>) where the menu's whole puzzle rests
    /// (<see cref="SkyAscent.RestSquare"/>), facing as the rest faces, swaying gently. TOUCH charges it and flashes from its eye
    /// (<see cref="CosmosHandoff"/>), and the menu's pieces fly apart from the same place.</item>
    /// <item>The wordmark lettered live under it: DUEL MONSTERS in the caption face over a gold rule and diamond, WRLDZ in the
    /// menu's DUEL lettering (display face, its three gold bands, ink keyline).</item>
    /// <item>TOUCH TO BEGIN (between its two gold rules), the credit and the time-jump caption as live lines, driven by the
    /// title's own schedule (they take the Stone's <c>_cap</c> / <c>_touch</c> / <c>_copy</c> places); every word comes from
    /// title_&lt;layout&gt;.json.</item>
    /// </list>
    /// Nut, the Stone, the old sky and ground, the Items, the blue Ring (Q7), the 2D slot puzzle, the fog, the Tears and the
    /// placeholder strip go, as on the universe menu. The Genesis clip is unchanged: its last frame (the Stone) dissolves into
    /// the universe over <see cref="CosmosHandover"/> s, and the universe's clock (<see cref="MenuV6Clock"/>) starts with the
    /// live title. Decided once per build, play mode only: edit mode, the kill switches and missing shaders build the Stone.
    /// </summary>
    public sealed partial class TitleStage
    {
        /// <summary>P5: this build is the universe title (play mode, <see cref="CosmosPaint.UniverseOn"/>, the sky, crack and
        /// puzzle shaders found, nothing threw).</summary>
        public bool Cosmos { get; private set; }

        /// <summary>P5: the square where the title's puzzle draws (<see cref="SkyAscent.RestSquare"/>): TOUCH's flash starts
        /// there. Null on the Stone.</summary>
        public RectTransform PuzzleRest { get; private set; }

        /// <summary>P5: the held last frame of the Genesis (the Stone) fades over this long into the universe (s, eased).</summary>
        public const float CosmosHandover = 1.2f;

        /// <summary>The wordmark gives way over this long from TOUCH (s), as the flash rises.</summary>
        const float TitleCzNameFade = .45f;

        /// <summary>The puzzle's gentle sway about the rest's yaw (deg, rad/s of the universe's clock): the rig's own assembled
        /// sway is 6 deg (PuzzleRig: sin(2.2 u) x 6).</summary>
        const float TitleCzSway = 6f, TitleCzSwayRate = .5f;

        /// <summary>The credit line's colour (title_&lt;layout&gt;.json texts[] #copy, rgba(184, 150, 106, .7)); its opacity is the
        /// schedule's (SetA), the colour's own .7 rides on a CanvasGroup (<see cref="TitleCzCreditA"/>).</summary>
        static readonly Color TitleCzCredit = new(.722f, .588f, .416f, 1f);

        /// <summary>The #copy colour's own alpha: the schedule's opacity multiplies it, both in Linear-space terms (the
        /// sprite's _lin twin carried it per pixel, MenuV6Linear.Fade).</summary>
        const double TitleCzCreditA = .7;

        /// <summary>The words of the Stone's carved wordmark (the legacy cascade's own, BootFlowUI.BuildTitle).</summary>
        const string TitleCzSeries = "DUEL MONSTERS", TitleCzName = "WRLDZ";

        /// <summary>The node name captures and probes find TOUCH TO BEGIN by (capture.md §5.4): the live line's in the universe;
        /// the hidden Stone sprite gives it up.</summary>
        const string TitleCzTouchName = "Dom_touch", TitleCzStoneTouch = "Dom_touch_stone";

        /// <summary>DUEL's approved gold bands (MenuV6Stage's fallback set, WrldzAnimePalette) on WRLDZ's 1 em box.</summary>
        static readonly List<(Color c, float from, float to)> TitleCzBands = new()
        {
            (WrldzAnimePalette.DuelBandTop, 0f, .34f),
            (WrldzAnimePalette.DuelBandMid, .34f, .72f),
            (WrldzAnimePalette.DuelBandLow, .72f, 1f)
        };

        /// <summary>
        /// The lettering plan (stage px, y down), worked out against what it must keep clear of:
        /// <list type="bullet">
        /// <item>the menu's whole puzzle at rest (q8/puzzle_sil.py through AssembledPuzzle's camera at the rest's yaw): landscape
        /// x 721-1177, y 289-637; portrait x 235-832, y 766-1220. The wordmark starts under its tip (landscape caps 685-714 /
        /// 783-896, portrait 1261-1298 / 1352-1486, measured from the faces' metrics);</item>
        /// <item>the TOUCH line's own DOM rect (landscape y 1004-1041, portrait 1840-1888) and the credit's;</item>
        /// <item>the menu's Tesla cracks (TeslaCracks.TerminalsFor, seed 2611): in landscape their bottom stems rise at x ≤ 647
        /// and x ≥ 1278 below y 940, so the caption is two lines of ≤ 600 px; in portrait the right arm's tips reach x 899-961
        /// from y 1496, so WRLDZ (190 px, x 135-941) ends above it;</item>
        /// <item>the menu's title column: landscape x 542-1378 (its slates' inner edges + 16), portrait 16 px from each side.</item>
        /// <item>the credit: landscape at its DOM rect (x 1481-1850, y 1042-1066; the nearest stem ends at x 1346 with its
        /// halo). In portrait the DOM rect (x 499-1010, y 2247-2280) crosses the right bottom stem (from (840, 2340): x 779-875
        /// over y 2212-2340 with its 7 px halo), so it rises to y 2180 (2163-2197): over x 175-1080 nothing reaches above
        /// y 2205 (the left stem's tip stays at x 337-347, the corner arm at x ≤ 167; TeslaCracks.Build, seed 2611).</item>
        /// </list>
        /// The caption shows (raw 21.75-23.35) before TOUCH and the credit (from raw 23.4), so they share the bottom band.
        /// </summary>
        sealed class TitleCzPlan
        {
            public float Lo, Hi, Cx;
            public int SeriesSize;
            public float SeriesTrack, SeriesY;
            public float RuleY, RuleIn, RuleOut, RuleH, Diamond;
            public int NameSize;
            public float NameTrack, NameKey, NameY;
            public int TouchSize;
            public float TouchTrack, TouchGap, TouchRule, TouchRuleH;
            public int CapSize;
            public float CapY, CapW;
            public int SubSize;
            public float SubTrack, SubY, BackingY;
            public int CreditSize;
            public float CreditTrack;
            public float CreditCy = float.NaN;   // NaN: the DOM rect's own centre
        }

        static readonly TitleCzPlan TitleCzLand = new()
        {
            Lo = 542f, Hi = 1378f, Cx = 960f,   // MenuV6Stage.SlateLRect.xMax + 16, SlateRRect.xMin - 16 (PuzzleLabel's column)
            SeriesSize = 38, SeriesTrack = 11f, SeriesY = 700f,   // stone.js: Marcellus SC 38, tracking 11
            RuleY = 746f, RuleIn = 22f, RuleOut = 140f, RuleH = 2f, Diamond = 12f,
            NameSize = 160, NameTrack = 4f, NameKey = 5f, NameY = 838f,
            TouchSize = 30, TouchTrack = 12.6f, TouchGap = 26f, TouchRule = 90f, TouchRuleH = 2f,   // the DOM's 30 px, 12.6 px
            CapSize = 30, CapY = 1005.5f, CapW = 600f,
            SubSize = 18, SubTrack = 4f, SubY = 1056f, BackingY = 1020f,
            CreditSize = 13, CreditTrack = 3.9f   // the DOM's 13 px, 3.9 px
        };

        static readonly TitleCzPlan TitleCzPort = new()
        {
            Lo = 16f, Hi = 1064f, Cx = 540f,
            SeriesSize = 50, SeriesTrack = 14f, SeriesY = 1280f,
            RuleY = 1324f, RuleIn = 28f, RuleOut = 180f, RuleH = 3f, Diamond = 16f,
            NameSize = 190, NameTrack = 5f, NameKey = 5f, NameY = 1418f,
            TouchSize = 38, TouchTrack = 15.96f, TouchGap = 26f, TouchRule = 90f, TouchRuleH = 2f,   // the DOM's 38 px, 15.96 px
            CapSize = 40, CapY = 2054f, CapW = 1048f,
            SubSize = 24, SubTrack = 6f, SubY = 2128f, BackingY = 2076f,
            CreditSize = 18, CreditTrack = 5.4f,   // the DOM's 18 px, 5.4 px
            CreditCy = 2180f   // over the bottom stems' tips (the plan's notes)
        };

        RawImage _czPuzzle;
        CanvasGroup _czMark;
        bool _czHandoff;

        /// <summary>This title's <see cref="Freeze"/> holds the universe's clock, at <see cref="_czClockAt"/>. A freeze anyone
        /// else set (a capture's own MenuV6Clock.Freeze) stays theirs: never overwritten, never released here.</summary>
        bool _czClockHeld;

        float _czClockAt;

        bool TitleCzHoldsClock => _czClockHeld && MenuV6Clock.Frozen && MenuV6Clock.Now == _czClockAt;

        /// <summary>The sky and the cracks, off while the Genesis clip covers the stage (a full-screen nebula drawn at alpha 0
        /// under a decoding video costs a phone for nothing); on a second before the clip ends (the Editor compiles their passes
        /// meanwhile), or at go-live.</summary>
        GameObject[] _czLate;

        /// <summary>The sky comes on this long before the clip's end (raw s).</summary>
        const double TitleCzSkyLead = 1.0;

        /// <summary>Lines that follow a scheduled line's opacity (TOUCH's rules, the caption's sub-line and backing): x k.</summary>
        readonly List<(Graphic g, Graphic lead, float k)> _czFollow = new();

        /// <summary>The Genesis's held last frame fades over 1.2 s in the universe, 0.4 s on the Stone.</summary>
        float CosmosVideoFade => Cosmos ? CosmosHandover : VideoHandover;

        /// <summary>TAP TO SKIP goes live at the dip's peak in the universe (its title differs from the clip's last frame, so
        /// the cut hides under the dip); the Stone keeps its cut at the dip's end.</summary>
        double CosmosSkipK => Cosmos ? .5 : 1;

        /// <summary>The sky's, the cracks' and the 3D puzzle's shaders (AssembledPuzzle draws nothing without the last two).</summary>
        static bool TitleCzShadersReady() =>
            !CosmosSky.ForceNoShaders && CosmosShaders.Get(CosmosSky.NebulaShaderName) != null &&
            CosmosShaders.Get(CosmosSky.StarShaderName) != null && CosmosShaders.Get(TeslaCracks.ShaderName) != null &&
            CosmosShaders.Get(PuzzleRig.GoldShader) != null && CosmosShaders.Get(PuzzleRig.ViewShader) != null;

        /// <summary>The universe's clock at raw <paramref name="raw"/>: the live title starts at <see cref="GenEndRaw"/>.</summary>
        static float TitleCzClockAt(double raw) => (float)Math.Max(0, raw - GenEndRaw);

        // ------------------------------------------------------------------ build

        /// <summary>BuildInto, after the Stone and the chrome over the video: the universe, or nothing (the Stone stays).</summary>
        void CosmosApply()
        {
            Cosmos = false;
            if (!Application.isPlaying || !CosmosPaint.UniverseOn || !TitleCzShadersReady()) return;
            var made = new List<GameObject>();
            var hidden = new List<GameObject>();
            var was = (_cap, _touch, _copy);
            try
            {
                // every Stone layer on the stage (the sky, Nut, the Stone, the Items, the Ring, the slot puzzle, the fog, the Tears,
                // the DOM sprites), taken before anything new is added, and the placeholder strip over the video
                var stone = new List<GameObject>();
                for (var i = 0; i < Stage.childCount; i++) stone.Add(Stage.GetChild(i).gameObject);
                if (_ph5Art != null) stone.Add(_ph5Art.gameObject);

                var p = Kind == MenuLayoutKind.Portrait ? TitleCzPort : TitleCzLand;
                var sky = CosmosSky.Build(Stage, _stageRect, Kind);   // the stage's first child
                made.Add(sky.gameObject);
                var cracks = TeslaCracks.Create(Stage, CosmosShaders.Get(TeslaCracks.ShaderName), _stageRect, Kind,
                    !WrldzTheme.BatterySaver);
                made.Add(cracks.gameObject);

                // the puzzle where the menu's whole puzzle rests; without it the universe title is not whole (the Stone stays)
                var rest = TitleCzNode(Stage, "TitlePuzzleRest");
                MenuV6Layout.Place(rest, SkyAscent.RestSquare(Kind), _stageRect);
                made.Add(rest.gameObject);
                var puzzle = AssembledPuzzle.Medallion(rest, "TitlePuzzle", 0f);
                if (puzzle == null) throw new InvalidOperationException("the assembled puzzle did not build");

                var group = TitleCzNode(Stage, "TitleCosmos");
                UiTheme.Stretch(group);
                made.Add(group.gameObject);
                var cap = TitleCzCaption(group, p);   // first: its soft backing lies under every other line
                TitleCzWordmark(group, p);
                var touch = TitleCzTouch(group, p);
                var copy = TitleCzCreditLine(group, p);

                // the schedule drives the live lines from here (Render: TitleMath.Chrome)
                _cap = cap;
                _touch = touch;
                _copy = copy;
                PuzzleRest = rest;
                _czPuzzle = puzzle;

                // the Stone last, kept off (its rigs' ticks go with it; the Tears stop rendering: Render)
                foreach (var go in stone)
                    if (go != null && go.activeSelf)
                    {
                        go.SetActive(false);
                        hidden.Add(go);
                    }

                group.gameObject.AddComponent<CosmosKeepHidden>().Targets = stone;
                // the live TOUCH line takes the hidden sprite's name (captures and probes find TOUCH TO BEGIN by it, depth first)
                if (was._touch != null) was._touch.gameObject.name = TitleCzStoneTouch;
                _tick.Clear();
                _tickRaw.Clear();
                if (Video != null)
                {
                    _czLate = new[] { sky.gameObject, cracks.gameObject };
                    foreach (var go in _czLate) go.SetActive(false);
                }

                // P3's Linear-space fade (opacity a^2.2, as the sprites' _lin twins took it): SetDom applies it
                _linearDom.Add(touch);
                _linearDom.Add(copy);
                Cosmos = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] the universe title did not build (the Stone stays): " + ex);
                if (was._touch != null) was._touch.gameObject.name = TitleCzTouchName;
                foreach (var go in hidden)
                    if (go != null)
                        go.SetActive(true);
                foreach (var go in made)
                    if (go != null)
                        Destroy(go);
                (_cap, _touch, _copy) = was;
                PuzzleRest = null;
                _czPuzzle = null;
                _czMark = null;
                _czLate = null;
                _czFollow.Clear();
                Cosmos = false;
            }
        }

        /// <summary>DUEL MONSTERS (the caption face, cream, wide tracking), a gold rule either side of a drawn gold diamond, and
        /// WRLDZ (the menu's DUEL lettering), in one group that gives way on TOUCH.</summary>
        void TitleCzWordmark(RectTransform group, TitleCzPlan p)
        {
            var mark = TitleCzNode(group, "Wordmark");
            UiTheme.Stretch(mark);
            _czMark = mark.gameObject.AddComponent<CanvasGroup>();
            _czMark.blocksRaycasts = false;
            _czMark.interactable = false;
            var w = p.Hi - p.Lo - 24f;   // the keyline, the slant and the drop stay inside the column

            var series = TitleCzLine(mark, "Series", TitleCzSeries, p.Cx, p.SeriesY, w, p.SeriesSize * 1.4f, p.SeriesTrack);
            TitleCzLetter(series, p.SeriesSize, p.SeriesTrack, AnimeType.Cream);
            AnimeFit.Attach(series, p.SeriesSize, Mathf.RoundToInt(p.SeriesSize * .6f));

            var gold = CosmosPaint.Rim;
            TitleCzBar(mark, "RuleL", new Rect(p.Cx - p.RuleOut, p.RuleY - p.RuleH * .5f, p.RuleOut - p.RuleIn, p.RuleH),
                new Color(gold.r, gold.g, gold.b, .75f));
            TitleCzBar(mark, "RuleR", new Rect(p.Cx + p.RuleIn, p.RuleY - p.RuleH * .5f, p.RuleOut - p.RuleIn, p.RuleH),
                new Color(gold.r, gold.g, gold.b, .75f));
            var dia = TitleCzBar(mark, "Diamond", new Rect(p.Cx - p.Diamond * .5f, p.RuleY - p.Diamond * .5f, p.Diamond, p.Diamond),
                new Color(gold.r, gold.g, gold.b, 1f));
            dia.sprite = CzKit.Diamond();   // drawn: no face here has a diamond worth its gold

            // WRLDZ: its rect is the 1 em box DUEL's bands were set on (PuzzleLabel)
            var name = TitleCzLine(mark, "Name", TitleCzName, p.Cx, p.NameY, w, p.NameSize, p.NameTrack);
            TextFx.Spacing(name, 0f);   // the tracking runs before the bands, slant, keyline and drop (component order)
            AnimeType.Title(name, p.NameSize, p.NameKey, TitleCzBands, p.NameTrack);
            AnimeFit.Attach(name, p.NameSize, Mathf.RoundToInt(p.NameSize * .6f));
        }

        /// <summary>TOUCH TO BEGIN at its DOM rect, in the caption face, between two gold rules (the DOM line's own: 90 px, 26 px
        /// off its words).</summary>
        Text TitleCzTouch(RectTransform group, TitleCzPlan p)
        {
            var el = TitleCzDom("touch");
            var r = RJ.R(el, "rect");
            var t = TitleCzLine(group, TitleCzTouchName, RJ.S(el, "text") ?? "", r.center.x, r.center.y, r.width, r.height,
                p.TouchTrack);
            TitleCzLetter(t, p.TouchSize, p.TouchTrack, AnimeType.SubCream);
            t.color = TitleCzClear(t.color);

            // the drawn words' half width (CSS spacing after every letter, the last one's trailing space excluded)
            var n = t.text.Length;
            var half = (t.preferredWidth + p.TouchTrack * Mathf.Max(0, n - 1)) * .5f;
            var gold = CosmosPaint.Rim;
            foreach (var side in new[] { -1f, 1f })
            {
                var x0 = side < 0f ? r.center.x - half - p.TouchGap - p.TouchRule : r.center.x + half + p.TouchGap;
                var bar = TitleCzBar(group, side < 0f ? "TouchRuleL" : "TouchRuleR",
                    new Rect(x0, r.center.y - p.TouchRuleH * .5f, p.TouchRule, p.TouchRuleH), new Color(gold.r, gold.g, gold.b, 0f));
                _czFollow.Add((bar, t, gold.a));
            }

            return t;
        }

        /// <summary>The credit at its DOM rect (right-aligned; portrait: raised over the bottom stems, the plan's notes), in the
        /// caption face (Marcellus SC has its "·"), muted gold at the DOM colour's own .7.</summary>
        Text TitleCzCreditLine(RectTransform group, TitleCzPlan p)
        {
            var el = TitleCzDom("copy");
            var r = RJ.R(el, "rect");
            if (!float.IsNaN(p.CreditCy)) r.y = p.CreditCy - r.height * .5f;
            var t = TitleCzText(group, "Credit", RJ.S(el, "text") ?? "", r, TextAnchor.MiddleRight);
            TitleCzLetter(t, p.CreditSize, p.CreditTrack, TitleCzClear(TitleCzCredit));
            AnimeFit.Attach(t, p.CreditSize, Mathf.Max(9, Mathf.RoundToInt(p.CreditSize * .6f)));
            // the colour's alpha is the schedule's (SetDom writes it every frame): the DOM's own .7 multiplies on a group
            var g = t.gameObject.AddComponent<CanvasGroup>();
            g.alpha = MenuV6Linear.Fade(TitleCzCreditA);
            g.blocksRaycasts = false;
            g.interactable = false;
            return t;
        }

        /// <summary>The time-jump caption: its line (lore l.49) in the caption face, cream, on two lines broken after its "…",
        /// and its sub-line (l.64) in gold caps, over a soft dark backing (the DOM's own, title_&lt;layout&gt;.json). The page's
        /// text holds both, run together: the line ends at its last full stop.</summary>
        Text TitleCzCaption(RectTransform group, TitleCzPlan p)
        {
            var el = TitleCzDom("cap");
            var words = RJ.S(el, "text") ?? "";
            var stop = words.LastIndexOf('.');
            var line = stop >= 0 ? words.Substring(0, stop + 1).Trim() : words.Trim();
            var subWords = stop >= 0 ? words.Substring(stop + 1).Trim().ToUpperInvariant() : "";

            // the backing first (under the words): the DOM's radial ink, a little larger for this sprite's steeper falloff
            var bk = RJ.D(el, "backing");
            var bw = (float)RJ.N(bk, "w", 1100) * 1.3f;
            var bh = (float)RJ.N(bk, "h", 190) * 1.3f;
            var back = TitleCzBar(group, "CaptionBacking", new Rect(p.Cx - bw * .5f, p.BackingY - bh * .5f, bw, bh),
                new Color(2f / 255f, 1f / 255f, 6f / 255f, 0f));
            back.sprite = CzKit.Soft();

            var t = TitleCzText(group, "Caption", line,
                new Rect(p.Cx - p.CapW * .5f, p.CapY - p.CapSize * 1.4f, p.CapW, p.CapSize * 2.8f), TextAnchor.MiddleCenter);
            TitleCzLetter(t, p.CapSize, 0f, AnimeType.SubCream);
            t.text = TitleCzLines(t, line, p.CapW);
            AnimeFit.Attach(t, p.CapSize, Mathf.RoundToInt(p.CapSize * .6f));
            t.color = TitleCzClear(t.color);
            _czFollow.Add((back, t, .7f));

            if (subWords.Length > 0)
            {
                var sub = TitleCzLine(group, "CaptionSub", subWords, p.Cx, p.SubY, p.Hi - p.Lo, p.SubSize * 1.4f, p.SubTrack);
                TitleCzLetter(sub, p.SubSize, p.SubTrack, TitleCzClear(CosmosLetters.CapGold));
                AnimeFit.Attach(sub, p.SubSize, Mathf.RoundToInt(p.SubSize * .6f));
                _czFollow.Add((sub, t, 1f));
            }

            return t;
        }

        // ------------------------------------------------------------------ the lettering's parts

        Dictionary<string, object> TitleCzDom(string id) => RJ.D(RJ.D(RJ.D(_json, "dom"), "elements"), id);

        static Color TitleCzClear(Color c) => new(c.r, c.g, c.b, 0f);

        static RectTransform TitleCzNode(Transform parent, string name)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>A flat Image at a stage-px rect (a rule, the diamond, the backing).</summary>
        Image TitleCzBar(Transform parent, string name, Rect r, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = UiFoundation.WhiteSprite();
            img.color = c;
            img.raycastTarget = false;
            MenuV6Layout.Place(img.rectTransform, r, _stageRect);
            return img;
        }

        /// <summary>A one-line Text centred on (<paramref name="cx"/>, <paramref name="cy"/>), moved right by half its tracking:
        /// the letter spacing adds a space after every letter, the last one included, so the words sit centred as the DOM's
        /// (its padding-left of one tracking) did.</summary>
        Text TitleCzLine(Transform parent, string name, string words, float cx, float cy, float w, float h, float track) =>
            TitleCzText(parent, name, words, new Rect(cx - w * .5f + track * .5f, cy - h * .5f, w, h), TextAnchor.MiddleCenter);

        Text TitleCzText(Transform parent, string name, string words, Rect r, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            MenuV6Layout.Place(t.rectTransform, r, _stageRect);
            t.text = words;
            t.alignment = align;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1f;
            return t;
        }

        /// <summary>The caption face (AnimeType.Sub: Marcellus SC, ink keyline) at <paramref name="size"/>, tracked, in
        /// <paramref name="c"/>; small type gets a thinner keyline (CosmosLetters' rule). No line here holds a digit.</summary>
        static void TitleCzLetter(Text t, int size, float track, Color c)
        {
            if (track > 0f) TextFx.Spacing(t, 0f);   // the tracking runs before the keyline (component order)
            AnimeType.Sub(t, size);
            var ls = t.GetComponent<LetterSpacingEffect>();
            if (ls != null) ls.Spacing = track;
            if (t.TryGetComponent(out InkKeyline key))
                key.Set(AnimeType.Ink, Mathf.Max(.8f, AnimeType.KeySub * Mathf.Min(1f, size / 18f)));
            t.color = c;
        }

        /// <summary>The words on one line when they fit <paramref name="maxW"/>, else on two: broken after a word that ends a
        /// clause ("," "…" ";" ":") when such a break fits, the most even one; else the most even break.</summary>
        static string TitleCzLines(Text t, string s, float maxW)
        {
            t.text = s;
            if (t.preferredWidth <= maxW) return s;
            var words = s.Split(' ');
            string even = null, clause = null;
            float evenW = float.MaxValue, clauseW = float.MaxValue;
            for (var i = 1; i < words.Length; i++)
            {
                var a = string.Join(" ", words, 0, i);
                var b = string.Join(" ", words, i, words.Length - i);
                t.text = a;
                var wa = t.preferredWidth;
                t.text = b;
                var w = Mathf.Max(wa, t.preferredWidth);
                if (w < evenW)
                {
                    evenW = w;
                    even = a + "\n" + b;
                }

                var last = words[i - 1];
                if (w <= maxW && w < clauseW && last.Length > 0 && ",;:…".IndexOf(last[last.Length - 1]) >= 0)
                {
                    clauseW = w;
                    clause = a + "\n" + b;
                }
            }

            return clause ?? even ?? s;
        }

        // ------------------------------------------------------------------ clock, frame, hand-off

        /// <summary>GoLive: the universe's clock starts with the live title (t = raw - 21.6: the sky, the constellations and the
        /// cracks' growth begin as the title shows; captures hold it themselves), and the puzzle draws at the menu's size.</summary>
        void CosmosGoLive(double raw)
        {
            if (!Cosmos) return;
            TitleCzSkyOn();
            if (!MenuV6Clock.Frozen)
            {
                var t = TitleCzClockAt(raw);
                if (t <= 0f) MenuV6Clock.Restart();
                else
                {
                    MenuV6Clock.Freeze(t);
                    MenuV6Clock.Unfreeze();   // runs on from t
                }
            }

            var view = AssembledPuzzle.Current;
            if (view != null && _czPuzzle != null) view.SetResolution(SkyAscent.RiseResolution);
        }

        void TitleCzSkyOn()
        {
            if (_czLate == null) return;
            foreach (var go in _czLate)
                if (go != null)
                    go.SetActive(true);
            _czLate = null;
        }

        /// <summary>Freeze (captures, tests): the universe's clock holds at the same moment, unless someone else already holds
        /// it (theirs wins: a capture stepping the menu's clock and the title's together).</summary>
        void CosmosFreeze(double raw)
        {
            if (!Cosmos) return;
            if (MenuV6Clock.Frozen && !TitleCzHoldsClock)
            {
                _czClockHeld = false;
                return;
            }

            _czClockAt = TitleCzClockAt(raw);
            MenuV6Clock.Freeze(_czClockAt);
            _czClockHeld = true;
        }

        /// <summary>Unfreeze (and the title's end): the universe's clock runs on, only if this title held it.</summary>
        void CosmosUnfreeze()
        {
            if (TitleCzHoldsClock) MenuV6Clock.Unfreeze();
            _czClockHeld = false;
        }

        /// <summary>Render, after the chrome's opacities: the lines that follow them, the wordmark's leave, the puzzle's facing.</summary>
        void CosmosRender(double raw)
        {
            if (!Cosmos) return;
            if (_czLate != null && raw >= GenEndRaw - TitleCzSkyLead) TitleCzSkyOn();
            foreach (var (g, lead, k) in _czFollow) SetA(g, lead != null ? lead.color.a * k : 0);
            if (_czMark != null)
            {
                var a = HasLeft ? 1f - (float)MenuV6Math.InOut(MenuV6Math.Seg(raw, _leaving, _leaving + TitleCzNameFade)) : 1f;
                if (Mathf.Abs(_czMark.alpha - a) > 1e-4f) _czMark.alpha = a;
            }

            if (!Application.isPlaying) return;
            // the puzzle faces as the menu's rests (so TOUCH hands over without a turn), swaying gently; held under Battery Saver.
            // From TOUCH on the sky ascent owns its facing
            if (!HasLeft && AssembledPuzzle.Current != null)
                AssembledPuzzle.FaceYaw = SkyAscent.FaceYaw +
                                          (WrldzTheme.BatterySaver ? 0f : TitleCzSway * Mathf.Sin(MenuV6Clock.Now * TitleCzSwayRate));
        }

        /// <summary>LateUpdate: the ascent's own puzzle takes this one's place (the same texture at the same place) in its
        /// coroutine, which resumes after every Update; hidden here, in that same frame, so one copy draws.</summary>
        void CosmosLate()
        {
            if (_czHandoff && _czPuzzle != null && SkyAscent.Lifted && _czPuzzle.gameObject.activeSelf)
                _czPuzzle.gameObject.SetActive(false);
        }

        /// <summary>
        /// P5: TOUCH for a returning player in the universe (BootFlowUI.HandoffToMenu): the owner's transition grammar (PuzzleRig
        /// Q1, the map's Q8 ascent). The title's whole puzzle charges and flashes from its eye (<see cref="SkyAscent.FromTitle"/>,
        /// ≈ 0.45 s), <paramref name="loadMenu"/> loads the menu under the white, and the menu's puzzle, waiting whole at the same
        /// place, flies apart into its buttons as the white clears. The title leaves (<see cref="Leave"/>) here. False (nothing
        /// done: the caller takes the D8 hand-off) on the Stone, in edit mode, under Battery Saver, or when the ascent cannot run.
        /// </summary>
        public bool CosmosHandoff(Action loadMenu)
        {
            if (!Cosmos || loadMenu == null || !Application.isPlaying || WrldzTheme.BatterySaver || SkyAscent.Running || HasLeft)
                return false;
            if (_frozen) Unfreeze();   // a capture's held title: the hand-off runs in real time
            SkyAscent a;
            try
            {
                a = SkyAscent.FromTitle(PuzzleRest, loadMenu);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6] the title's flash did not start, the menu loads the old way: " + ex.Message);
                a = null;
            }

            if (a == null) return false;
            _czHandoff = true;
            if (_czHeldVideo != null) _czHeldVideo.FadeOutWithin(TitleCzHeldCut);   // the Stone frame clears before the glow
            _czHeldVideo = null;
            Leave();
            return true;
        }

        /// <summary>The held Genesis frame's remaining fade at TOUCH: the ascent's glow starts ~0.16 s after the tap.</summary>
        const float TitleCzHeldCut = .15f;

        /// <summary>The Genesis clip GoLive left fading over the universe title (null on the Stone, or once it is gone).</summary>
        GenesisVideo _czHeldVideo;

        /// <summary>P5 (GoLive): the universe keeps the fading clip so TOUCH can clear it (the Stone lets it fade alone).</summary>
        void CosmosHeldVideo(GenesisVideo v)
        {
            if (Cosmos) _czHeldVideo = v;
        }

        /// <summary>The title gone: a clock it still held runs on (the next screen's sky never stays frozen). Without the ascent
        /// (the first-time path's next step, a scene change) the shared puzzle turns freely again at its usual size; the
        /// running ascent puts both back itself.</summary>
        void OnDestroy()
        {
            CosmosUnfreeze();
            if (!Cosmos || !Application.isPlaying || SkyAscent.Running) return;
            AssembledPuzzle.FaceYaw = float.NaN;
            var view = AssembledPuzzle.Current;
            if (view != null) view.SetResolution(AssembledPuzzle.BaseResolution);
        }
    }
}
