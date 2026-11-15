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
    /// the universe over <see cref="CosmosHandover"/> s, the puzzle and then the wordmark rising only as it clears (never two
    /// wordmarks at once), and the universe's clock (<see cref="MenuV6Clock"/>) starts with the live title. Decided once per
    /// build, play mode only: edit mode, the kill switches and missing shaders build the Stone.
    /// </summary>
    public sealed partial class TitleStage
    {
        /// <summary>P5: this build is the universe title (play mode, <see cref="CosmosPaint.UniverseOn"/>, the sky, crack and
        /// puzzle shaders found, nothing threw).</summary>
        public bool Cosmos { get; private set; }

        /// <summary>P5: the square where the title's puzzle draws (<see cref="SkyAscent.RestSquare"/>): TOUCH's flash starts
        /// there. Null on the Stone.</summary>
        public RectTransform PuzzleRest { get; private set; }

        /// <summary>P5: the held last frame of the Genesis (the Stone) fades over this long into the universe (s, eased). Its
        /// own curve (<see cref="GenesisVideo.HoldAndFade"/>, the Stone's arithmetic) is drawn through
        /// <see cref="MenuV6Linear.Fade"/> here (<see cref="CosmosLate"/>): a straight Linear-space blend leaves the Stone
        /// readable at a few % (q9o: its wordmark and shrines still showed at alpha .02, 1 s in), the a^2.2 one dissolves
        /// as the page's sRGB blend does and is gone ≈ 1.05 s in.</summary>
        public const float CosmosHandover = 1.2f;

        /// <summary>q9o: the puzzle rises only as the held Stone frame clears: from the moment the frame's own fade reaches
        /// <see cref="TitleCzRiseAt"/> over <see cref="TitleCzRise"/> s (smoothstep, a^2.2 as the page's fades). q9o3: at .3 /
        /// .5 s (cubic in-out, with the wordmark) the rise began ≈ .69 s in and the Stone was down to the sky by ≈ .80 s, so
        /// the sky stood empty (f49-f50) and the figure then came 14 % → 86 % in .18 s (f51-f56, a pop). Now the puzzle alone
        /// from .45 (≈ .62 s in) over .58 s with a gentler ease (max slope 1.5, not 3): ≈ 10 % at .75 s, 20 % at .80 s, whole
        /// ≈ 1.20 s. Like for like (the frame draws at h^2.2 linear, so it reads as h; the puzzle at SStep^2.2, so it reads as
        /// SStep) it crosses the Stone at ≈ .78 s, ≈ 17 % each: over the Stone's faint wordmark, which is why the wordmark
        /// keeps a later start of its own (<see cref="TitleCzMarkAt"/>). q9o4: the Stone now also yields to it
        /// (<see cref="TitleCzYield"/>): the crossing is at ≈ .75 s, ≈ 10-16 %.</summary>
        const float TitleCzRiseAt = .45f, TitleCzRise = .58f;

        /// <summary>q9o4 (q9o3 f37-f39 land, f42-f46 port: the fading Stone frame's serif WRLDZ, sun disk, emblem and Item
        /// medallions printed across the part-risen puzzle and the incoming wordmark for 70-100 ms): the held Stone frame
        /// yields as the puzzle comes in. Its shown alpha is its own fade x (1 - SStep(0, <see cref="TitleCzYield"/>, the
        /// puzzle's alpha)) (<see cref="CosmosLate"/>; the frame's own curve, which the Stone path uses, is untouched): at
        /// ≈ .75 s (the puzzle at 10 %) the Stone shows at ≈ .16 (was .21), at ≈ .80 s at ≈ .06 (was .15), gone once the
        /// puzzle passes 35 % (≈ .85 s). The puzzle's own rise is unchanged (q9o3's earlier start stays: no empty sky).</summary>
        const float TitleCzYield = .35f;

        /// <summary>q9o4 (q9o3: the wordmark entered as dim brown letters at .83-.92 s and went 14 % → 86 % only between
        /// .86 and 1.08 s): the wordmark (DUEL MONSTERS, its rules, WRLDZ) rises once the Stone frame as shown (its fade x
        /// the yield, <see cref="TitleCzYield"/>) is down to <see cref="TitleCzMarkAt"/> (≈ .77 s in; the puzzle at ≈ 17 %),
        /// over <see cref="TitleCzMarkRise"/> s with a cubic ease-out (fast start, soft landing), a^2.2 as the page's fades:
        /// 14 % at ≈ .80 s, 50 % at ≈ .88 s, 86 % at ≈ 1.01 s, whole ≈ 1.2 s with the puzzle. The two WRLDZ are never both
        /// over ≈ 7 % (q9o3: 12 % each). An earlier start (with the puzzle, ≈ .62 s) would rise over the Stone's own WRLDZ
        /// while it still shows at ≈ .45.</summary>
        const float TitleCzMarkAt = .1f, TitleCzMarkRise = .5f;

        /// <summary>q9o3 (landscape: the caption raised 10 px for its sub-line cut through the Stone frame's bottom ledge, y
        /// 961-983, while the frame was still at .6-.95): the caption and its backing sit <see cref="TitleCzPlan.CapLift"/> px
        /// lower while the held frame is strong and rise to their plan place as its own fade runs from
        /// <see cref="TitleCzLiftFrom"/> to <see cref="TitleCzLiftTo"/> (≈ .56 → .92 s in, smoothstep): through .55 s their
        /// caps stand at y 990 (7 px under the ledge's black edge), at .65 s (the frame at .12) at 982, and they reach the
        /// ledge's light rows (≤ 976) only once the frame's own fade is under .3 (it draws at ≈ .07). The sub-line shows once
        /// they have risen half way (SStep .5 → 1: ≈ .68 → .90 s), so the low caption never crowds it (at 10 % it already
        /// stands 15 px under the caption's second line; the place's own gap is 24 px). The price: the sub-line is at 90 % for
        /// ≈ .60 s before the schedule's fade-out (q9o2: ≈ .88 s; at 50 %: ≈ .79 s, was ≈ 1.15 s).</summary>
        const float TitleCzLiftFrom = .6f, TitleCzLiftTo = .05f;

        /// <summary>q9o4 (q9o3 touch_rt f007-f010: over .45 s from TOUCH the wordmark dimmed to muddy bronze through the charge
        /// and, still at ≈ 9 %, read as a dark brown word on the rising cream wash): it holds whole for
        /// <see cref="TitleCzNameHold"/> s and is gone at <see cref="TitleCzNameGone"/> s (smoothstep, a^2.2 as the page's
        /// fades: the half-lit stretch lasts ≈ 70 ms). The flash's wash (SkyAscent.FromTitle, the flash shader's disc at the
        /// wordmark, ≈ .18 diagonals from the eye) only starts there ≈ .33 s after the tap and passes half ≈ .36 s: the gold,
        /// its keyline and its drop leave together (<see cref="TitleCzInkFade"/>) before it.</summary>
        const float TitleCzNameHold = .1f, TitleCzNameGone = .3f;

        /// <summary>The puzzle's gentle sway about the rest's yaw (deg, rad/s of the universe's clock): the rig's own assembled
        /// sway is 6 deg (PuzzleRig: sin(2.2 u) x 6).</summary>
        const float TitleCzSway = 6f, TitleCzSwayRate = .5f;

        /// <summary>The credit line's colour (title_&lt;layout&gt;.json texts[] #copy, rgba(184, 150, 106, .7)); its opacity is the
        /// schedule's (SetA), the colour's own alpha rides on a CanvasGroup (<see cref="TitleCzCreditA"/>).</summary>
        static readonly Color TitleCzCredit = new(.722f, .588f, .416f, 1f);

        /// <summary>The #copy colour's alpha: the schedule's opacity multiplies it, both in Linear-space terms (the sprite's
        /// _lin twin carried it per pixel, MenuV6Linear.Fade). q9o: the DOM's .7 measured 2.5:1 over the universe's sky
        /// (its nebula is ~2x the Stone ground's level) against the Stone line's 2.9:1, so it is lifted to .8 here
        /// (≈ 3:1, estimated from the q9o capture: no capture of it yet).</summary>
        const double TitleCzCreditA = .8;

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

            /// <summary>q9o: the credit's rect may grow leftward to here (stage px) so its planned size fits (the DOM rect is
            /// narrower than Marcellus SC at the DOM's size and tracking: the fitter took 13 → 12 px, 18 → 17 px).</summary>
            public float CreditMinX;

            /// <summary>q9o3: how far under its place the caption (and its backing) waits while the held Stone frame is strong
            /// (stage px; 0: it never moves, its sub-line follows it at once). Portrait: nothing of the frame lies there.</summary>
            public float CapLift;
        }

        static readonly TitleCzPlan TitleCzLand = new()
        {
            Lo = 542f, Hi = 1378f, Cx = 960f,   // MenuV6Stage.SlateLRect.xMax + 16, SlateRRect.xMin - 16 (PuzzleLabel's column)
            SeriesSize = 38, SeriesTrack = 11f, SeriesY = 700f,   // stone.js: Marcellus SC 38, tracking 11
            RuleY = 746f, RuleIn = 22f, RuleOut = 140f, RuleH = 2f, Diamond = 12f,
            NameSize = 160, NameTrack = 4f, NameKey = 5f, NameY = 838f,
            // the DOM's 30 px, 12.6 px; its 90 px rules (x 638-728 / 1191-1281, y 1021) came within 12 / 14 px of the bottom
            // stems (q9o raw24.9, outline included: the left stem at (627, 1017), the right stem's lower branch tip at (1276,
            // 1036), which reaches under the rule's end; the trunks themselves stop at x 625 / 1305 on that row). 60 px rules
            // (x 668-728 / 1191-1251) keep 36 px off the left stem's inner branch (637, 1003) and 29 px off that branch tip
            TouchSize = 30, TouchTrack = 12.6f, TouchGap = 26f, TouchRule = 60f, TouchRuleH = 2f,
            // q9o: 10 px higher (its second line's ink ended 14 px over the sub-line's, the rects overlapping by 4 px): 24 px; the
            // backing follows half way
            CapSize = 30, CapY = 995.5f, CapW = 600f,
            SubSize = 18, SubTrack = 4f, SubY = 1056f, BackingY = 1015f,
            CreditSize = 13, CreditTrack = 3.9f,   // the DOM's 13 px, 3.9 px
            CreditMinX = 1400f,   // the nearest stem ends at x 1346 with its halo (the plan's notes)
            // q9o3 (q9o2 live+0.45, genesis_pre): the frame's ledge is a full-width band at y 961-976 with a black edge to
            // 983; the caption's caps start at y 966 → 24 px lower = 990
            CapLift = 24f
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
            CreditCy = 2180f,   // over the bottom stems' tips (the plan's notes)
            CreditMinX = 440f   // the middle stem's tip (x ≈ 340-420) rises to y ≈ 2186 (q9o): its words stay right of x ≈ 470
        };

        RawImage _czPuzzle;
        CanvasGroup _czMark;
        bool _czHandoff;

        /// <summary>q9o: the puzzle's rest (<see cref="PuzzleRest"/>) rises as the Stone clears (<see cref="TitleCzFigure"/>);
        /// q9o3: the wordmark after it (<see cref="TitleCzMarkFigure"/>).</summary>
        CanvasGroup _czRest;

        /// <summary>The held Genesis frame's own group: its fade drawn at a^2.2 (<see cref="CosmosLate"/>).</summary>
        CanvasGroup _czHeldGroup;

        /// <summary>When the puzzle started to rise (unscaled s; NaN: not yet), and its alpha last frame (held from TOUCH).</summary>
        float _czRiseT0 = float.NaN, _czFigure;

        /// <summary>q9o3: the same for the wordmark, which starts later (<see cref="TitleCzMarkAt"/>).</summary>
        float _czMarkT0 = float.NaN, _czMarkFig;

        /// <summary>q9o4: the puzzle's rise as seen (0-1, before its a^2.2: <see cref="TitleCzFigure"/>), and the held Stone
        /// frame as shown (its own fade x <see cref="TitleCzYieldK"/>; 0 without a held frame). Held from TOUCH.</summary>
        float _czPuzzleIn, _czStoneShown = 1f;

        /// <summary>A held Stone frame was handed over (<see cref="CosmosHeldVideo"/>): the rise waits for it, and starts at
        /// once if it went before its fade was seen to cross <see cref="TitleCzRiseAt"/> (a long hitch).</summary>
        bool _czHeldFrame;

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

        /// <summary>Lines that follow a scheduled line's opacity (TOUCH's rules, the caption's backing): x k. The caption's
        /// sub-line follows it in <see cref="TitleCzCaptionLift"/> (q9o3).</summary>
        readonly List<(Graphic g, Graphic lead, float k)> _czFollow = new();

        /// <summary>q9o3: the caption and its backing (lifted together, <see cref="TitleCzCaptionLift"/>), the sub-line (it
        /// shows as they rise), how far they wait under their place (stage px) and how far they have risen (0-1; held from
        /// TOUCH).</summary>
        RectTransform _czCapRt, _czBackRt;

        Graphic _czCapSub;
        float _czCapLift, _czLifted = 1f;

        /// <summary>q9o3: the wordmark's mesh-drawn ink (<see cref="TitleCzInkFade"/>): a keyline (its colour and width as
        /// set) and a drop (its colour as set), per line.</summary>
        readonly List<(InkKeyline key, Color keyC, float px, Shadow drop, Color dropC)> _czInk = new();

        /// <summary>The wordmark alpha its ink was last thinned for (1: the lettering's own ink).</summary>
        float _czInkAt = 1f;

        /// <summary>InkKeyline draws its ink this many times (its 8 directions) under the face.</summary>
        const int TitleCzKeyCopies = 8;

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
            _czKeep.Clear();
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
                var restGroup = rest.gameObject.AddComponent<CanvasGroup>();   // q9o: it rises as the held Stone frame clears
                restGroup.blocksRaycasts = false;
                restGroup.interactable = false;

                var group = TitleCzNode(Stage, "TitleCosmos");
                UiTheme.Stretch(group);
                made.Add(group.gameObject);
                var cap = TitleCzCaption(group, p);   // first: its soft backing lies under every other line
                TitleCzWordmark(group, p);
                var touch = TitleCzTouch(group, p);
                var copy = TitleCzCreditLine(group, p);
                try
                {
                    TitleCzLanesClear(sky);   // q9o4: the title's constellation lanes keep out of its words
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[WRLDZ MenuV6] the title's constellation keep-out was skipped: " + ex.Message);
                }

                _czKeep.Clear();

                // the schedule drives the live lines from here (Render: TitleMath.Chrome)
                _cap = cap;
                _touch = touch;
                _copy = copy;
                PuzzleRest = rest;
                _czPuzzle = puzzle;
                _czRest = restGroup;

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
                _czRest = null;
                _czMark = null;
                _czLate = null;
                _czFollow.Clear();
                _czInk.Clear();
                _czCapRt = _czBackRt = _czCoreRt = null;
                _czCapSub = null;
                _czKeep.Clear();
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
            TitleCzInkTrack(series, AnimeType.Ink, TitleCzKeyPx(p.SeriesSize));   // q9o3: as TitleCzLetter set it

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
            var nameW = Mathf.Min(name.preferredWidth + p.NameTrack * (TitleCzName.Length - 1), w) + 2f * p.NameKey;
            AnimeFit.Attach(name, p.NameSize, Mathf.RoundToInt(p.NameSize * .6f));
            TitleCzInkTrack(name, AnimeType.Ink, p.NameKey);   // q9o3: AnimeType.Title's keyline (Ink, key) and its drop

            // q9o4: the wordmark's ink, which the constellation lanes keep out of (TitleCzLanesClear)
            var seriesW = Mathf.Min(series.preferredWidth + p.SeriesTrack * (TitleCzSeries.Length - 1), w);
            _czKeep.Add(new Rect(p.Cx - seriesW * .5f, p.SeriesY - p.SeriesSize * .6f, seriesW, p.SeriesSize * 1.2f));
            _czKeep.Add(new Rect(p.Cx - p.RuleOut, p.RuleY - p.Diamond * .5f, p.RuleOut * 2f, p.Diamond));
            _czKeep.Add(new Rect(p.Cx - nameW * .5f, p.NameY - p.NameSize * .5f, nameW, p.NameSize + p.NameKey));
        }

        /// <summary>q9o3: remember a line's keyline (as set: <paramref name="keyC"/>, <paramref name="px"/>; InkKeyline
        /// keeps both private) and its drop, so <see cref="TitleCzInkFade"/> can thin them and put them back exactly.</summary>
        void TitleCzInkTrack(Text t, Color keyC, float px)
        {
            if (t == null) return;
            t.TryGetComponent(out InkKeyline key);
            t.TryGetComponent(out Shadow drop);   // AnimeType.Title's drop (Sub strips every Shadow: none on DUEL MONSTERS)
            if (key == null && drop == null) return;
            _czInk.Add((key, keyC, px, drop, drop != null ? drop.effectColor : default));
        }

        /// <summary>TOUCH TO BEGIN at its DOM rect, in the caption face, between two gold rules (p.TouchRule: the DOM line's own
        /// 90 px, 60 in landscape to clear the bottom stems; 26 px off its words).</summary>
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

            // q9o4: the line from rule to rule, which the constellation lanes keep out of (TitleCzLanesClear)
            var reach = half + p.TouchGap + p.TouchRule;
            _czKeep.Add(new Rect(r.center.x - reach, r.center.y - p.TouchSize * .6f, reach * 2f, p.TouchSize * 1.2f));
            return t;
        }

        /// <summary>The credit at its DOM rect (right-aligned; portrait: raised over the bottom stems, the plan's notes), in the
        /// caption face (Marcellus SC has its "·"), muted gold at <see cref="TitleCzCreditA"/> (the DOM colour's .7, lifted).</summary>
        Text TitleCzCreditLine(RectTransform group, TitleCzPlan p)
        {
            var el = TitleCzDom("copy");
            var r = RJ.R(el, "rect");
            if (!float.IsNaN(p.CreditCy)) r.y = p.CreditCy - r.height * .5f;
            var t = TitleCzText(group, "Credit", RJ.S(el, "text") ?? "", r, TextAnchor.MiddleRight);
            TitleCzLetter(t, p.CreditSize, p.CreditTrack, TitleCzClear(TitleCzCredit));
            // q9o: the words at their planned size (as the fitter measures them, TextFx.FitWidth, + the keyline) widen the
            // rect leftward, the right edge kept, no further than the plan's CreditMinX
            var need = t.preferredWidth + p.CreditTrack * t.text.Length + 4f;
            if (need > r.width && p.CreditMinX > 0f)
            {
                r.xMin = Mathf.Max(p.CreditMinX, r.xMax - need);
                MenuV6Layout.Place(t.rectTransform, r, _stageRect);
            }

            AnimeFit.Attach(t, p.CreditSize, Mathf.Max(9, Mathf.RoundToInt(p.CreditSize * .6f)));
            // the colour's alpha is the schedule's (SetDom writes it every frame): TitleCzCreditA multiplies on a group
            var g = t.gameObject.AddComponent<CanvasGroup>();
            g.alpha = MenuV6Linear.Fade(TitleCzCreditA);
            g.blocksRaycasts = false;
            g.interactable = false;

            // q9o4 (q9o3 port title_raw25.0: a blue star beside its "·" read as a second dot): a dark core hugs its words
            // (right-aligned: the ink ends at the rect's right edge), whole at the credit's full opacity
            // (TitleCzCreditCoreA). Its soft edge (1.3 em, even to the eye: a shadow, not a plate) leaves the portrait
            // bottom stems' tips (y 2211-2218) at ≤ 16 % darker, gone by y ≈ 2217
            var inkW = Mathf.Min(need, r.width);
            var ink = new Rect(r.xMax - inkW, r.center.y - p.CreditSize * .45f, inkW, p.CreditSize * .9f);
            var core = TitleCzCore(group, "CreditCore", ink, p.CreditSize * .3f, p.CreditSize * 1.3f, TitleCzCreditCoreA);
            core.transform.SetSiblingIndex(t.transform.GetSiblingIndex());   // under the words
            // q9o4 fix-up: the credit's alpha is the schedule's at a^2.2 (SetDom), which peaks at Fade(.8) ≈ .61: the core
            // follows it relative to that peak, not raw (raw, it topped out at ≈ .54 and the star stayed ≈ 1.8x the "·")
            _czFollow.Add((core, t, TitleCzCreditCoreA / Mathf.Max(.01f, MenuV6Linear.Fade(TitleCzCreditA))));
            _czKeep.Add(ink);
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
            // q9o3: lifted into place as the held Stone frame clears (TitleCzCaptionLift)
            _czCapRt = t.rectTransform;
            _czBackRt = back.rectTransform;
            _czCapLift = Mathf.Max(0f, p.CapLift);

            // q9o4: the words' ink (the caption's widest line on its one or two lines, then the sub-line): the dark core and
            // the constellations' keep-out (TitleCzLanesClear)
            var capW = Mathf.Min(t.preferredWidth, p.CapW);
            var capH = p.CapSize * (t.text.IndexOf('\n') >= 0 ? 2.3f : 1.2f);
            var ink = new Rect(p.Cx - capW * .5f, p.CapY - capH * .5f, capW, capH);
            if (subWords.Length > 0)
            {
                var sub = TitleCzLine(group, "CaptionSub", subWords, p.Cx, p.SubY, p.Hi - p.Lo, p.SubSize * 1.4f, p.SubTrack);
                TitleCzLetter(sub, p.SubSize, p.SubTrack, TitleCzClear(CosmosLetters.CapGold));
                var subW = Mathf.Min(sub.preferredWidth + p.SubTrack * Mathf.Max(0, subWords.Length - 1), p.Hi - p.Lo);
                AnimeFit.Attach(sub, p.SubSize, Mathf.RoundToInt(p.SubSize * .6f));
                _czCapSub = sub;   // q9o3: it follows the caption's opacity as it rises (TitleCzCaptionLift)
                ink = TitleCzUnion(ink, new Rect(p.Cx - subW * .5f, p.SubY - p.SubSize * .6f, subW, p.SubSize * 1.2f));
            }

            // q9o4 (q9o3 port genesis_live+1.00: a spiral galaxy sat in the gap of OPEN ACROSS, a star after ACROSS read as an
            // apostrophe; land: a galaxy before "Far"): a dark core hugs the words over the DOM's soft backing, at the
            // caption's opacity x TitleCzCoreA, lifted with it
            var core = TitleCzCore(group, "CaptionCore", ink, p.CapSize * .25f, p.CapSize * 1.2f, TitleCzCoreA);   // inside the stems
            core.transform.SetSiblingIndex(back.transform.GetSiblingIndex() + 1);   // over the backing, under the words
            _czFollow.Add((core, t, TitleCzCoreA));
            _czCoreRt = core.rectTransform;
            _czKeep.Add(ink);
            return t;
        }

        // ------------------------------------------------------------------ q9o4: dark cores, the constellations' keep-out

        /// <summary>q9o4: the caption's dark core at its centre (Linear space, x the caption's opacity, which peaks at 1): a
        /// bright star or galaxy under it (≈ .6-.9 linear) keeps ≈ 10 % (sRGB ≈ 70-90), far under the cream letters.</summary>
        const float TitleCzCoreA = .9f;

        /// <summary>q9o4 fix-up: the credit's core at its centre at the credit's full opacity (its follow divides out the
        /// schedule's peak, Fade(<see cref="TitleCzCreditA"/>)). Whole: the muted gold "·" is only sRGB ≈ 90 (q9o3 port
        /// title_raw25.0: (108, 88, 65)), so a star in the flat middle must go (.9 would leave a white one level with it,
        /// .95 at ≈ 56); off the flat middle the soft edge dims it less.</summary>
        const float TitleCzCreditCoreA = 1f;

        /// <summary>q9o4: the caption's core, lifted with it (<see cref="TitleCzCaptionLift"/>).</summary>
        RectTransform _czCoreRt;

        /// <summary>q9o4: the title's words (stage px, y down: the wordmark, TOUCH and its rules, the caption, the credit),
        /// which its constellation lanes keep out of (<see cref="TitleCzLanesClear"/>). Build time only.</summary>
        readonly List<Rect> _czKeep = new();

        /// <summary>q9o4: the cores' sliced sprites, one per design alpha (x100).</summary>
        static readonly Dictionary<int, Sprite> _czPills = new();

        /// <summary>q9o4 (fix-up: CzKit.Soft's (1 - d)^2.2, made for a light layer over black, put a dark core's visible edge
        /// in the inner fifth of its soft width, ≈ 5-9 px: a crisp dark plate): the core's own 9-slice sprite, 63-texel
        /// borders round a 2-texel flat middle, its falloff even to the eye for a dark layer drawn at alpha
        /// <paramref name="a0"/> (Linear blending: the sky shows at (1 - a)^(1/2.2) of itself, as the eye reads it). The
        /// seen factor runs from (1 - a0)^(1/2.2) at the flat middle to 1 at the rim along a smoothstep, so the darkening
        /// halves at mid-width. Runtime texture, DontSave, no Material (as CzKit.Make).</summary>
        static Sprite TitleCzPill(float a0)
        {
            var key = Mathf.RoundToInt(Mathf.Clamp(a0, .05f, 1f) * 100f);
            if (_czPills.TryGetValue(key, out var have) && have != null) return have;
            const int n = 128, b = n / 2 - 1;
            var a = key / 100f;
            var f0 = Mathf.Pow(1f - a, 1f / 2.2f);
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "TitleCzPill" + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color[n * n];
            for (var j = 0; j < n; j++)
            for (var i = 0; i < n; i++)
            {
                // texels past the flat middle, over the border's width: 0 inside, ≈ 1 at the rim
                var dx = Mathf.Max(0f, Mathf.Max(b - (i + .5f), i + .5f - (n - b))) / b;
                var dy = Mathf.Max(0f, Mathf.Max(b - (j + .5f), j + .5f - (n - b))) / b;
                var seen = f0 + (1f - f0) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy)));
                px[j * n + i] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - Mathf.Pow(seen, 2.2f)) / a));
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(b, b, b, b));
            sp.name = tex.name;
            sp.hideFlags = HideFlags.DontSave;
            _czPills[key] = sp;
            return sp;
        }

        /// <summary>q9o4: a dark core under <paramref name="ink"/> (stage px): flat (<paramref name="a0"/> at full) to
        /// <paramref name="pad"/> px round the words, falling off evenly to the eye over <paramref name="soft"/> px more.
        /// Alpha 0 until its line shows (<see cref="_czFollow"/>, which must bring it to <paramref name="a0"/>).</summary>
        Image TitleCzCore(Transform parent, string name, Rect ink, float pad, float soft, float a0)
        {
            var e = pad + soft;
            var img = TitleCzBar(parent, name, new Rect(ink.xMin - e, ink.yMin - e, ink.width + 2f * e, ink.height + 2f * e),
                new Color(2f / 255f, 1f / 255f, 6f / 255f, 0f));
            var pill = TitleCzPill(a0);
            img.sprite = pill;
            img.type = Image.Type.Sliced;
            img.fillCenter = true;
            // the border's units = its texels / (sprite ppu / the canvas's reference ppu x the multiplier): soft px
            var refPpu = img.canvas != null ? img.canvas.referencePixelsPerUnit : 100f;
            img.pixelsPerUnitMultiplier = Mathf.Max(.01f, pill.border.x * refPpu / (pill.pixelsPerUnit * Mathf.Max(1f, soft)));
            return img;
        }

        static Rect TitleCzUnion(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax),
                Mathf.Max(a.yMax, b.yMax));

        /// <summary>
        /// q9o4 (q9o3 port title_live f50-f52: the second lane's spot, the menu's band under the tiles at (186, 1852), began a
        /// figure ON the left end of TOUCH TO BEGIN's left rule): a lane any of whose figures' boxes (every monster, both
        /// senses of its turn; ConstellationField.BoxFor, the spot fitted inside the stage) comes within
        /// <see cref="TitleCzLaneGap"/> px of the title's words (<see cref="_czKeep"/>) is not drawn on the title, its stars
        /// and its ghost both off (the onboarding's prologue window turns its lanes off the same way). The menu's own sky is
        /// another CosmosSky: untouched. As planned: portrait lane 1 goes (its box covers TOUCH's left rule by ≈ 90 px);
        /// portrait lane 0 (upper left) and both landscape lanes (lower right from x ≈ 1329, ≈ 26 px past WRLDZ's ink, the
        /// figure q9o3's captures kept beside it; upper right) stay.
        /// </summary>
        void TitleCzLanesClear(CosmosSky sky)
        {
            if (sky == null || _czKeep.Count == 0) return;
            var set = ConstellationSet.Load();
            if (set == null || set.Monsters.Count == 0) return;
            foreach (var lane in new[] { sky.Figures, sky.Figures2 })
            {
                if (lane == null || TitleCzLaneClear(lane, set)) continue;
                if (lane.Ghost != null) lane.Ghost.gameObject.SetActive(false);
                lane.gameObject.SetActive(false);
            }
        }

        /// <summary>q9o4: the gap a figure's box keeps from the title's words (stage px): the kit's own spots keep 8 px past
        /// a figure's turn and drift from the menu's words (ConstellationField.StageSpots).</summary>
        const float TitleCzLaneGap = 8f;

        bool TitleCzLaneClear(ConstellationField lane, ConstellationSet set)
        {
            const float m = TitleCzLaneGap;
            foreach (var monster in set.Monsters)
                for (var k = lane.Lane; k <= lane.Lane + 2; k += 2)   // both senses of the turn (SpinOf)
                {
                    var box = lane.BoxFor(k, monster, out var slot);
                    if (slot < ConstellationField.MinFigurePx) continue;   // a knot: not drawn
                    foreach (var r in _czKeep)
                        if (new Rect(r.xMin - m, r.yMin - m, r.width + 2f * m, r.height + 2f * m).Overlaps(box))
                            return false;
                }

            return true;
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
            if (t.TryGetComponent(out InkKeyline key)) key.Set(AnimeType.Ink, TitleCzKeyPx(size));
            t.color = c;
        }

        /// <summary>The caption face's keyline width at <paramref name="size"/> (CosmosLetters' rule: thinner on small type).</summary>
        static float TitleCzKeyPx(int size) => Mathf.Max(.8f, AnimeType.KeySub * Mathf.Min(1f, size / 18f));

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
            TitleCzCaptionLift();
            var fig = _czFigure = TitleCzFigure();
            if (!HasLeft) _czStoneShown = _czHeldVideo != null ? _czHeldVideo.HeldAlpha * TitleCzYieldK() : 0f;   // q9o4
            var markFig = _czMarkFig = TitleCzMarkFigure();   // q9o3: the wordmark rises after the puzzle
            if (_czMark != null)
            {
                // q9o4: whole, then gone before the flash's wash reaches it (TitleCzNameHold / TitleCzNameGone)
                var a = HasLeft
                    ? MenuV6Linear.Fade(1 - MenuV6Math.SStep(_leaving + TitleCzNameHold, _leaving + TitleCzNameGone, raw))
                    : 1f;
                a *= markFig;
                if (Mathf.Abs(_czMark.alpha - a) > 1e-4f) _czMark.alpha = a;
                TitleCzInkFade(_czMark.alpha);
            }

            // from TOUCH the hand-off owns the puzzle's alpha (CosmosHandoff puts it whole)
            if (_czRest != null && !HasLeft && Mathf.Abs(_czRest.alpha - fig) > 1e-4f) _czRest.alpha = fig;

            if (!Application.isPlaying) return;
            // the puzzle faces as the menu's rests (so TOUCH hands over without a turn), swaying gently; held under Battery Saver.
            // From TOUCH on the sky ascent owns its facing
            if (!HasLeft && AssembledPuzzle.Current != null)
                AssembledPuzzle.FaceYaw = SkyAscent.FaceYaw +
                                          (WrldzTheme.BatterySaver ? 0f : TitleCzSway * Mathf.Sin(MenuV6Clock.Now * TitleCzSwayRate));
        }

        /// <summary>The puzzle's alpha now (Linear-space): 0 under the clip and while the held Stone frame is still strong,
        /// then rising over <see cref="TitleCzRise"/> s once its fade reaches <see cref="TitleCzRiseAt"/> (smoothstep); whole
        /// at once without a held frame (no clip, a skip under its dip, a capture's freeze, a failed clip). From TOUCH it
        /// holds.</summary>
        float TitleCzFigure()
        {
            if (HasLeft) return _czFigure;
            var u = TitleCzRiseU(ref _czRiseT0, TitleCzRiseAt, TitleCzRise);
            _czPuzzleIn = (float)MenuV6Math.SStep(0, 1, u);   // q9o4: the Stone frame yields to it (TitleCzYieldK)
            return MenuV6Linear.Fade(_czPuzzleIn);   // q9o3: smoothstep
        }

        /// <summary>q9o4: the held Stone frame's yield to the rising puzzle (1 until the puzzle starts, 0 once it passes
        /// <see cref="TitleCzYield"/>); held from TOUCH.</summary>
        float TitleCzYieldK() => 1f - (float)MenuV6Math.SStep(0, TitleCzYield, _czPuzzleIn);

        /// <summary>q9o3: the wordmark's alpha now (Linear-space), as <see cref="TitleCzFigure"/> but from the moment the Stone
        /// frame as shown is down to <see cref="TitleCzMarkAt"/>, over <see cref="TitleCzMarkRise"/> s; q9o4: a cubic ease-out
        /// (was smootherstep: its slow start was the dim brown phase). From TOUCH it holds (the wordmark leaves from where it
        /// was).</summary>
        float TitleCzMarkFigure()
        {
            if (HasLeft) return _czMarkFig;
            var u = TitleCzRiseU(ref _czMarkT0, TitleCzMarkAt, TitleCzMarkRise, true);
            return MenuV6Linear.Fade(MenuV6Math.Out(u));
        }

        /// <summary>How far a rise has run (0-1): 0 before go-live and while the held Stone frame's fade (q9o4,
        /// <paramref name="shown"/>: the frame as shown, its fade x its yield) is above <paramref name="at"/>; then over
        /// <paramref name="dur"/> s of real time from the first frame it is not (kept in <paramref name="t0"/>, NaN: not yet);
        /// 1 at once without a held frame. A frame gone before its fade was seen to cross <paramref name="at"/> (a long
        /// hitch) starts the rise at once.</summary>
        float TitleCzRiseU(ref float t0, float at, float dur, bool shown = false)
        {
            if (!_live) return 0f;
            if (float.IsNaN(t0))
            {
                if (_czHeldVideo != null && (shown ? _czStoneShown : _czHeldVideo.HeldAlpha) > at) return 0f;
                if (_czHeldVideo == null && !_czHeldFrame) return 1f;
                t0 = Time.unscaledTime;
            }

            return Mathf.Clamp01((Time.unscaledTime - t0) / dur);
        }

        /// <summary>q9o3: how far the caption has risen into place (0-1): with the held Stone frame on screen, by its own fade
        /// (<see cref="TitleCzLiftFrom"/> → <see cref="TitleCzLiftTo"/>, smoothstep); in place without one (no clip, a skip,
        /// a capture's freeze, the frame gone); held from TOUCH (the caption keeps its schedule and its place).</summary>
        float TitleCzLiftK()
        {
            if (HasLeft) return _czLifted;
            if (_czHeldVideo != null) return (float)MenuV6Math.SStep(TitleCzLiftFrom, TitleCzLiftTo, _czHeldVideo.HeldAlpha);
            return 1f;
        }

        /// <summary>q9o3: the caption and its backing at <see cref="TitleCzPlan.CapLift"/> x (1 - lifted) px under their place
        /// (anchors from MenuV6Layout.Place, so a y offset in stage px), and the sub-line at the caption's opacity once they
        /// have risen half way (it waited under the low caption's second line). No lift planned (portrait): the sub-line
        /// simply follows the caption, as before.</summary>
        void TitleCzCaptionLift()
        {
            var k = _czLifted = _czCapLift > 0f ? TitleCzLiftK() : 1f;
            var at = new Vector2(0f, -_czCapLift * (1f - k));
            if (_czCapRt != null && (_czCapRt.anchoredPosition - at).sqrMagnitude > 1e-4f) _czCapRt.anchoredPosition = at;
            if (_czBackRt != null && (_czBackRt.anchoredPosition - at).sqrMagnitude > 1e-4f) _czBackRt.anchoredPosition = at;
            if (_czCoreRt != null && (_czCoreRt.anchoredPosition - at).sqrMagnitude > 1e-4f) _czCoreRt.anchoredPosition = at;   // q9o4
            if (_czCapSub != null)
                SetA(_czCapSub, _cap != null ? _cap.color.a * (_czCapLift > 0f ? MenuV6Math.SStep(.5, 1, k) : 1) : 0);
        }

        /// <summary>
        /// q9o3 (q9o2 f51-f54: WRLDZ first showed as a dark smudge over the nebula): a group's alpha multiplies every copy a
        /// mesh effect drew, so at a low alpha the keyline's 8 overlapping ink copies and the drop's 9 cover far more than
        /// the face (alpha .07: ink .44, drop .42, gold .07). While the wordmark is part-way (its rise, its leave on TOUCH)
        /// each keyline copy draws at 1 / (8 - 7g) of its ink and the drop at (r + (1 - r) g²) of its own (r = .5 / its
        /// alpha), so both cover about what the face does (g = .07: .072 / .071; .5: .61 / .59) and reach the lettering's
        /// own ink smoothly as g → 1 (an exact match needs a root that jumps on the last frame). Whole (or gone): the ink
        /// exactly as set, once.
        /// </summary>
        void TitleCzInkFade(float g)
        {
            var at = g > 0f && g < 1f ? g : 1f;
            if (at == _czInkAt || (at < 1f && Mathf.Abs(at - _czInkAt) < .002f)) return;
            _czInkAt = at;
            var key = 1f / (TitleCzKeyCopies - (TitleCzKeyCopies - 1) * at);
            foreach (var (k, keyC, px, drop, dropC) in _czInk)
            {
                if (k != null) k.Set(new Color(keyC.r, keyC.g, keyC.b, keyC.a * key), px);
                if (drop == null) continue;
                var r = k != null && dropC.a > .5f ? .5f / dropC.a : 1f;
                drop.effectColor = new Color(dropC.r, dropC.g, dropC.b, dropC.a * (r + (1f - r) * at * at));
            }
        }

        /// <summary>LateUpdate: the ascent's own puzzle takes this one's place (the same texture at the same place) in its
        /// coroutine, which resumes after every Update; hidden here, in that same frame, so one copy draws. q9o: the held
        /// Stone frame's group turns its fade (this frame's, every Update done) into a^2.2: frame alpha a x group a^1.2.
        /// q9o4: of its fade x its yield to the rising puzzle (<see cref="TitleCzYieldK"/>, this frame's Render): the frame's
        /// own alpha (and so <see cref="GenesisVideo.HeldAlpha"/>, which the rises and the caption's lift read) keeps the
        /// Stone's curve.</summary>
        void CosmosLate()
        {
            if (_czHandoff && _czPuzzle != null && SkyAscent.Lifted && _czPuzzle.gameObject.activeSelf)
                _czPuzzle.gameObject.SetActive(false);
            if (_czHeldVideo != null && _czHeldGroup != null)
            {
                var h = _czHeldVideo.HeldAlpha;
                var g = h > 0f ? Mathf.Clamp01(MenuV6Linear.Fade(h * TitleCzYieldK()) / h) : 0f;
                if (Mathf.Abs(_czHeldGroup.alpha - g) > 1e-4f) _czHeldGroup.alpha = g;
            }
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
            // q9o: the ascent's own puzzle takes this one's place whole from its next frame: a TOUCH during the rise puts it
            // whole now (the wordmark holds where it was and leaves)
            if (_czRest != null) _czRest.alpha = 1f;
            // the Stone frame clears before the glow (its group keeps this frame's a^2.2 factor: no step)
            if (_czHeldVideo != null) _czHeldVideo.FadeOutWithin(TitleCzHeldCut);
            _czHeldVideo = null;
            Leave();
            return true;
        }

        /// <summary>The held Genesis frame's remaining fade at TOUCH: the ascent's glow starts ~0.16 s after the tap.</summary>
        const float TitleCzHeldCut = .15f;

        /// <summary>The Genesis clip GoLive left fading over the universe title (null on the Stone, or once it is gone).</summary>
        GenesisVideo _czHeldVideo;

        /// <summary>P5 (GoLive): the universe keeps the fading clip so TOUCH can clear it (the Stone lets it fade alone). q9o: a
        /// group on it draws its fade at a^2.2 (<see cref="CosmosLate"/>; its own alpha stays the Stone's curve).</summary>
        void CosmosHeldVideo(GenesisVideo v)
        {
            if (!Cosmos || v == null) return;
            _czHeldVideo = v;
            _czHeldFrame = true;
            _czHeldGroup = UiFoundation.GetOrAdd<CanvasGroup>(v.gameObject);
            _czHeldGroup.blocksRaycasts = false;
            _czHeldGroup.interactable = false;
            _czHeldGroup.alpha = 1f;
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
