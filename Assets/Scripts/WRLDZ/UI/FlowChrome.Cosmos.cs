using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WRLDZ.UI.Eldritch;
using WRLDZ.UI.MenuV6;

namespace WRLDZ.UI
{
    /// <summary>
    /// P5 (owner 2026-11-12, asked whether the title and onboarding screens should wear the same space look: "yes"): the
    /// account / onboarding cascade (BootLoad → TutorialAsk) in the universe the main menu wears. No barrier-stone is drawn:
    /// the backdrop is one persistent window of the universe (the sky, its constellations and the Tesla cracks the title and
    /// the menu show, on the shared menu clock), panels are chamfered glass slates, titles and button words the anime
    /// display face, copy the caption face (real figures where a line holds a digit), buttons glass chips with one gold CTA
    /// per screen, the step pips a gold rail. <see cref="Universe"/> is decided once per BootFlowUI build
    /// (BootFlowUI.Cosmos.cs); every primitive in FlowChrome.cs branches here first (one line each), so the stone body under
    /// each branch is unchanged, and the legacy cascade and both kill switches stay stone. Signatures, node names and the
    /// callers' rects are kept; sizes are stage px × the canvas's stage scale (the boot canvas keeps the aspect plan under
    /// the universe: 1 stage px = 1 canvas unit at 1920×1080 and at 1080×2340).
    /// </summary>
    public static partial class FlowChrome
    {
        /// <summary>P5: the cascade wears the universe look (set per BootFlowUI build: the universe is up, the v6 title is the
        /// boot, the cosmos shaders resolve; never mixed within one build).</summary>
        public static bool Universe { get; internal set; }

        /// <summary>P5: the plan the sky and the layout are built for (the title's own kind, so its sky hands over).</summary>
        internal static MenuLayoutKind CosmosKind { get; set; } = MenuLayoutKind.Landscape;

        internal static bool CosmosLand => CosmosKind == MenuLayoutKind.Landscape;

        /// <summary>P5: the persistent sky's node under the panel host (BootFlowUI.ClearPanels keeps it across steps).</summary>
        public const string CosmosBackName = "CosmosBack";

        /// <summary>The stone's muted copy as a quiet cream on glass (the customizer's universe rule).</summary>
        static readonly Color FlowCzQuiet = new(.80f, .76f, .69f, 1f);

        /// <summary>Glyphs the anime display face (DFG SouGei, local-only) does not draw: a display line holding one takes
        /// Barlow Condensed (the open fallback of the same family, which has them).</summary>
        static readonly char[] FlowCzNotInDisplay = "·•—–‹›«»Đ€£©®™−".ToCharArray();

        static readonly char[] FlowCzDigits = "0123456789".ToCharArray();

        static float FlowCzK(Transform t) => DuelCosmos.K(t);

        static bool FlowCzPort(Transform t) => DuelCosmos.Port(t);

        internal static Font FlowCzBarlow(int weight) => TextFx.FontFor("Barlow Condensed", weight, out _);

        static Font FlowCzCairo() => TextFx.FontFor("Cairo", 500, out _);

        /// <summary>
        /// P5 (q9o2): Cairo's line box is 1.87 em (its ascent and descent leave room for Arabic marks), so wrapped copy in it
        /// stood almost a line apart and its fitter shrank it to the smallest words on the screen (DOB's age line at 15 px
        /// under 22-px caps). Its line spacing is scaled by this, a 1.25-em pitch: the caption face's (1.25 em) and Barlow's
        /// (1.2 em × 1.05).
        /// </summary>
        internal const float FlowCzCairoPitch = .67f;

        internal static bool FlowCzIsCairo(Font f) => f != null && f.name.StartsWith("Cairo", StringComparison.Ordinal);

        // ------------------------------------------------------------------ the step and the backdrop

        /// <summary>BeginStep: the ambient dust stays off (the action bursts keep their layer, re-seated over the backdrop).</summary>
        static void FlowCzAmbient(UiEmberField field)
        {
            field.Ambient = false;
            var layer = field.Host != null ? field.Host.Find("EmberField") : null;
            if (layer != null) layer.SetAsLastSibling();
        }

        /// <summary>
        /// SetBootBackdrop: one window of the universe behind every step, built on the first and kept (the customizer's
        /// recipe): the near-black ground, a stage contain-fitted at the plan's size carrying the sky (nebula, stars, the two
        /// constellation lanes) and the menu's Tesla cracks. The title builds the same sky at the same stage rect, and both read
        /// the shared menu clock, so TOUCH → BootLoad shows no jump. A sky that cannot build leaves its ground.
        /// </summary>
        static RectTransform FlowCzBackdrop(Transform host)
        {
            var back = host.Find(CosmosBackName) as RectTransform;
            if (back == null)
            {
                var go = new GameObject(CosmosBackName, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(host, false);
                back = (RectTransform)go.transform;
                Stretch(back);
                var ground = go.GetComponent<Image>();
                ground.sprite = UiFoundation.WhiteSprite();
                ground.color = new Color(.010f, .012f, .035f, 1f);   // CosmosSky's ground: the letterbox reads as the same night
                ground.raycastTarget = false;                         // Root under it still takes the stray taps
                try
                {
                    var stage = CzKit.Node(back, "Stage");
                    var fit = stage.gameObject.AddComponent<CzStageFit>();
                    fit.Reference = CosmosLand ? new Vector2(1920f, 1080f) : new Vector2(1080f, 2340f);
                    fit.FitNow();
                    var rect = new Rect(0f, 0f, fit.Reference.x, fit.Reference.y);
                    CosmosSky.Build(stage, rect, CosmosKind);
                    var sh = CosmosShaders.Get(TeslaCracks.ShaderName);
                    if (sh != null) FlowCzCracks(stage, sh, rect);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[WRLDZ] Boot: the universe's sky could not be built (its ground stays): " + ex.Message);
                }
            }

            back.SetAsFirstSibling();
            return back;
        }

        /// <summary>
        /// q9o4: the menu's Tesla cracks (TeslaCracks.TerminalsFor, seed 2611) less the ones that hung into the step header:
        /// in landscape the two top-edge terminals ran behind the title's letters (x 534-635 and 1053-1143, down to y 127 of
        /// the header band x 529-1391 / y 0-185); in portrait the top-right one ran through the title's last letters and the
        /// two big side fans reached into it from y 133 (band x 65-1015 / y 0-215). Those terminals move (the table below)
        /// and the rest are the menu's, branch for branch: TeslaCracks.Build draws its random numbers by a terminal's
        /// length, width and arms only, never by its place or heading, so moving one (or leaving out the last) leaves every
        /// other branch where the title drew it. Checked against a replica of Build (seed 2611, at the 1920×1080 and
        /// 1080×2340 plans): no branch, with its 7-px halo, within 6 px of the landscape band (its widest gold rules, x
        /// 546-1374, lie inside it); the two portrait fans stay 30 px clear of every header piece at its widest (the title
        /// 88-992 / y 60-200, the sub-line's words 256-824 / y 230-300, and the gold rules BootCzRules sizes from them,
        /// 232-848 / y 326-330) and lie behind the steps' glass slates about as much as the menu's fans do (summed crack
        /// width inside the eleven portrait step slates 356 against 288). The kept cracks open on the menu's clock as
        /// TeslaCracks.Create's (TOUCH to BootLoad: no jump); the moved ones grow in at their new places as the first step
        /// arrives. Its own canvas, as Create gives the menu's.
        /// </summary>
        static void FlowCzCracks(RectTransform stage, Shader sh, Rect rect)
        {
            var grow = !WrldzTheme.BatterySaver;
            var now = grow ? CosmosSky.SkyTime : 0f;   // CreateWith adds it back to every delay when growing
            var menu = TeslaCracks.TerminalsFor(CosmosKind);
            var moves = CosmosLand ? FlowCzLandMoves : FlowCzPortMoves;
            var terms = new List<TeslaCracks.Terminal>(menu.Length);
            for (var i = 0; i < menu.Length; i++)
            {
                var t = menu[i];
                var m = Array.FindIndex(moves, v => v.Is(t));
                if (m < 0)
                {
                    terms.Add(new TeslaCracks.Terminal(t.X, t.Y, t.Heading, t.Length, t.Width, t.Arms, t.Delay - now));
                    continue;
                }

                var to = moves[m];
                if (to.Gone && i == menu.Length - 1) continue;   // the last terminal's numbers come after every other's
                terms.Add(to.Gone
                    ? new TeslaCracks.Terminal(-8000f, -8000f, t.Heading, t.Length, t.Width, t.Arms, t.Delay)   // far off the stage
                    : new TeslaCracks.Terminal(to.X, to.Y, to.Heading, t.Length, t.Width, t.Arms, t.Delay));
            }

            var g = TeslaCracks.CreateWith(stage, sh, rect, terms.ToArray(), TeslaCracks.Seed, grow);
            if (g == null) return;
            // its own canvas: the boot canvas's re-batches (a step's fades, the bursts) never carry these ~4k vertices
            var cv = UiFoundation.GetOrAdd<Canvas>(g.gameObject);
            cv.overrideSorting = false;
            cv.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
        }

        /// <summary>q9o4: one of the menu's crack terminals (matched by its place and heading) moved for the boot steps' header,
        /// or left out (<see cref="Gone"/>).</summary>
        readonly struct FlowCzMove
        {
            readonly float _x, _y, _h;
            public readonly float X, Y, Heading;
            public readonly bool Gone;

            public FlowCzMove(float x, float y, float h, float toX, float toY, float toH, bool gone = false)
            {
                _x = x;
                _y = y;
                _h = h;
                X = toX;
                Y = toY;
                Heading = toH;
                Gone = gone;
            }

            public bool Is(TeslaCracks.Terminal t) =>
                Mathf.Abs(t.X - _x) < .5f && Mathf.Abs(t.Y - _y) < .5f && Mathf.Abs(t.Heading - _h) < .5f;
        }

        static readonly FlowCzMove[] FlowCzLandMoves =
        {
            // behind 'W' of WAKING / 'T' of THE: to the left edge, in the free sky between the corner fan (y 150) and the
            // small one at y 640
            new(540f, 0f, 72f, 0f, 460f, 25f),
            // behind 'NA' of NAVI / 'A' of GRANT: right of the column (its halo ends 6 px right of the header's rect, 24 px
            // right of the widest title), beside the right corner fan
            new(1080f, 0f, 96f, 1440f, 0f, 100f)
        };

        static readonly FlowCzMove[] FlowCzPortMoves =
        {
            // the left fan (its upper arm reached the title at y 161) rooted 50 px higher and turned down the left edge, 8 to
            // 72 deg: its upper arm's tip ends 37 px under the widest left gold rule's end (x 232), 30 px clear with its halo,
            // and it lies behind the create slate no more than the menu's (207 against 231 of summed crack width)
            new(0f, 330f, 8f, 0f, 280f, 72f),
            // the right fan (its upper arm crossed the title's last letters from y 133) on its own root, turned down the right
            // edge, 175 to 116 deg: its nearest point is 63 px from the widest right gold rule's end (x 848), 53 px clear
            // with its halo, and it lies behind the create slate's top corner only (100 of summed crack width)
            new(1080f, 250f, 175f, 1080f, 250f, 116f),
            // the top-right one hung through the title from the top edge, and the 65 px beside the header hold no crack
            new(1060f, 0f, 94f, 0f, 0f, 0f, gone: true)
        };

        // ------------------------------------------------------------------ panels and words

        /// <summary>PanelBox: the transparent raycast shell callers anchor onto, as before, with a glass slate under it (chamfer
        /// 22, the gold filament rim, the stars reading through). The header is words over the sky: a bare shell.</summary>
        static RectTransform FlowCzPanel(Transform parent, string name)
        {
            var shell = MakeImage(parent, name, null, new Color(0f, 0f, 0f, 0f));
            var img = shell.GetComponent<Image>();
            img.raycastTarget = true;
            if (!Has(name ?? "", "Header")) DuelCosmos.Panel(img, 22f);
            return shell;
        }

        /// <summary>
        /// Label: a one-line display word (the Terms lede) in the anime display face (gold bands for a gold word, else flat in
        /// the mapped colour); gold caps (DOB's MONTH / DAY / YEAR) as the sheets' section caps (caption face, cap gold,
        /// tracked); everything else in the caption face, wrapping: copy at the header sub size, notes (≤ 12 pt) at the
        /// caption size, fitted to its rect. A line holding a digit takes real figures as its words change
        /// (<see cref="FlowCzText"/>).
        /// </summary>
        static Text FlowCzLabel(Transform parent, string name, string text, int size, Color color, TextAnchor align,
            bool display)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text;
            t.alignment = align;
            t.raycastTarget = false;
            t.lineSpacing = 1.05f;
            t.resizeTextForBestFit = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var k = FlowCzK(parent);
            var port = FlowCzPort(parent);
            var words = text ?? "";
            var oneLine = words.IndexOf('\n') < 0;
            var gold = FlowCzSame(color, Gold) || FlowCzSame(color, GoldHot);

            if (display && oneLine)
            {
                var px = Mathf.Max(8, Mathf.RoundToInt((size >= 30 ? CosmosPaint.HeadSize(port) : CosmosPaint.CapSize(port)) * k));
                TextFx.Spacing(t, 0f);   // the spacing runs before the bands, slant, keyline and drop (Title adds those after it)
                AnimeType.Title(t, px, Mathf.Max(1f, (px > 34 ? AnimeType.KeyTitle : 2f) * k), tracking: 1.2f * k,
                    upper: false, noBands: !gold);
                if (!gold) t.color = FlowCzColor(color, false);
                t.alignment = align;
                FlowCzSafeFace(t);
                FlowCzText.Attach(t, px, Mathf.Max(8, Mathf.RoundToInt(px * .6f)), wrap: false, faces: false);
                return t;
            }

            var cap = gold && oneLine && FlowCzCaps(words);
            var stage = cap ? CosmosPaint.CapSize(port)
                : size <= 12 ? CosmosPaint.CaptionSize(port)
                : CosmosPaint.HeadSub(port);
            var sub = Mathf.Max(8, Mathf.RoundToInt(stage * k));
            if (cap) TextFx.Spacing(t, 0f);
            AnimeType.Sub(t, sub);
            if (cap && t.TryGetComponent(out LetterSpacingEffect ls)) ls.Spacing = 3f * k;
            // small type keeps a thinner keyline (CosmosSlateDress's rule)
            if (t.TryGetComponent(out InkKeyline key))
                key.Set(AnimeType.Ink, Mathf.Max(.8f, AnimeType.KeySub * Mathf.Min(1f, sub / 18f)));
            t.color = FlowCzColor(color, cap);
            t.horizontalOverflow = cap ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            FlowCzText.Attach(t, sub, Mathf.Max(8, Mathf.RoundToInt(sub * (cap ? .6f : .7f))), wrap: !cap, faces: !cap);
            return t;
        }

        /// <summary>The stone palette roles the callers pass, in the universe palette (alpha kept).</summary>
        static Color FlowCzColor(Color c, bool cap)
        {
            Color m;
            if (FlowCzSame(c, Gold) || FlowCzSame(c, GoldHot)) m = cap ? CosmosLetters.CapGold : AnimeType.WarmGold;
            else if (FlowCzSame(c, Cream)) m = AnimeType.SubCream;
            else if (FlowCzSame(c, EldritchPalette.TextMuted) || FlowCzSame(c, FlowCzQuiet)) m = FlowCzQuiet;
            else if (FlowCzSame(c, Danger)) m = CosmosPaint.Carnelian;
            else m = c;
            return new Color(m.r, m.g, m.b, c.a);
        }

        static bool FlowCzSame(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < .01f && Mathf.Abs(a.g - b.g) < .01f && Mathf.Abs(a.b - b.b) < .01f;

        /// <summary>Letters and no lower case (a section cap).</summary>
        static bool FlowCzCaps(string s)
        {
            var letters = false;
            foreach (var ch in s)
            {
                if (!char.IsLetter(ch)) continue;
                if (char.IsLower(ch)) return false;
                letters = true;
            }

            return letters;
        }

        /// <summary>
        /// P5: a word lettered in the display face whose words hold a glyph that face does not draw ("I ACCEPT — CONTINUE",
        /// "Original ERAZ · whole") takes Barlow Condensed 700 with the fallback's slant (the display family's open twin),
        /// instead of an OS fallback glyph in the middle of it. A no-op without the local display face (the fallback IS
        /// Barlow, slanted) and on any other face. Its fitter fits again in the new face.
        /// </summary>
        internal static void FlowCzSafeFace(Text t)
        {
            if (t == null) return;
            FlowCzBaselineDots(t);
            if ((t.text ?? "").IndexOfAny(FlowCzNotInDisplay) < 0) return;
            var display = AnimeType.Display(out var local);
            if (!local || t.font != display) return;
            var barlow = MenuV6Art.Font(AnimeType.DisplayFallback);
            if (barlow == null) return;
            t.font = barlow;
            if (!t.TryGetComponent(out AnimeSlant _)) t.gameObject.AddComponent<AnimeSlant>().Shear = .2f;
            if (t.TryGetComponent(out DuelTextFit dfit)) dfit.Refit();
            if (t.TryGetComponent(out FlowCzText ffit)) ffit.Refit();
        }

        /// <summary>
        /// q9o3: DFG SouGei's ellipsis is the CJK one, three dots centred at mid-cap ("WAKING THE SPIRITS···"); its full stop
        /// sits on the baseline, so a display-face line shows its "…" as three of them. Only the lettered Text changes (the
        /// caller's words stay as written), only in the local display face (the fallback Barlow draws "…" on the baseline).
        /// </summary>
        static void FlowCzBaselineDots(Text t)
        {
            var s = t.text;
            if (string.IsNullOrEmpty(s) || s.IndexOf('…') < 0) return;
            var display = AnimeType.Display(out var local);
            if (!local || t.font != display) return;
            t.text = s.Replace("…", "...");
        }

        /// <summary>
        /// The face a caption-face line takes for its words: a digit → Cairo 500 for wrapped copy, Barlow Condensed 700 for one
        /// line (real figures, and both draw the middle dot); otherwise the caption face (Marcellus SC draws 1 and 0 as I and
        /// O). <see cref="FlowCzText"/> calls it again whenever the words change (SetError, the loading status).
        /// </summary>
        internal static void FlowCzFace(Text t, bool wrap)
        {
            if (t == null) return;
            var want = (t.text ?? "").IndexOfAny(FlowCzDigits) >= 0
                ? (wrap ? FlowCzCairo() : FlowCzBarlow(700))
                : AnimeType.Caption(out _);
            if (want != null && t.font != want) t.font = want;
        }

        // ------------------------------------------------------------------ fields, buttons, steps

        /// <summary>
        /// Field: a glass well with a gold rim (CosmosPaint.Cell), lit while it is being typed in, carnelian for a beat after a
        /// failed login (<see cref="FlowCzField"/>). The words in Barlow Condensed 600 (a username keeps its case and draws
        /// real figures) with no mesh effect at all: a spaced, slanted or keylined InputField text puts the caret beside its
        /// letters. A warm-gold caret, the inner blue as the selection.
        /// </summary>
        static InputField FlowCzField(Transform parent, string name, string placeholder, bool password)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = UiFoundation.WhiteSprite();
            img.raycastTarget = true;
            var k = FlowCzK(parent);
            var px = Mathf.Max(10, Mathf.RoundToInt(CosmosPaint.RowSize(FlowCzPort(parent)) * k));
            var face = FlowCzBarlow(600);
            var pad = 18f * k;

            var text = FlowCzFieldText(go.transform, "Text", face, px, AnimeType.Cream, pad, k);
            text.supportRichText = false;
            var ph = FlowCzFieldText(go.transform, "Placeholder", face, px, new Color(.62f, .6f, .56f, 1f), pad, k);
            ph.text = placeholder;

            var input = go.GetComponent<InputField>();
            input.textComponent = text;
            input.placeholder = ph;
            input.lineType = InputField.LineType.SingleLine;
            input.contentType = password
                ? InputField.ContentType.Password
                : InputField.ContentType.Standard;
            input.customCaretColor = true;
            input.caretColor = AnimeType.WarmGold;
            input.caretWidth = Mathf.Max(2, Mathf.RoundToInt(2f * k));
            var inner = CosmosPaint.Inner;
            input.selectionColor = new Color(inner.r, inner.g, inner.b, .45f);

            var watch = go.AddComponent<FlowCzField>();
            watch.Field = input;
            watch.Plate = FlowCzCell(input, false, 14f);
            return input;
        }

        static Text FlowCzFieldText(Transform parent, string name, Font face, int px, Color c, float pad, float k)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = face;
            t.fontSize = px;
            t.fontStyle = FontStyle.Normal;
            t.color = c;
            t.alignment = TextAnchor.MiddleLeft;
            t.raycastTarget = false;
            Stretch((RectTransform)go.transform, pad, 4f * k, pad, 4f * k);
            return t;
        }

        /// <summary>
        /// BtnEx: a quiet ArcaneButton (no flow material, an invisible face that stays the hit area; Title / Rect / Button /
        /// SetInteractable as callers use them) dressed as a cosmos chip. The intent the caller encoded in its tint and seal
        /// picks the plate: Danger for a condemned seal, Gold for a primary or arcane action the seal leaves loud (Intact,
        /// Breached), glass for everything else: one gold CTA per screen (DOB CONTINUE, NEW PLAYER, LOG IN, REGISTER, I
        /// ACCEPT, the Prologue / Gift / Magic CONTINUE, DUEL MR. REFEROBOT).
        /// </summary>
        static ArcaneButton FlowCzButton(Transform parent, string name, string label, Color tint, Action onClick,
            SealState? seal)
        {
            var swatch = !string.IsNullOrEmpty(label) && label.Trim().Length <= 2;
            var tier = swatch ? EldritchTier.Secondary : TierForTint(tint);
            var ab = ArcaneButton.Create(parent, label, onClick, tier, blurb: null, icon: null,
                titleSize: swatch ? 30 : 20, centerTitle: true, hieroglyphBorder: false, quiet: true);
            if (ab == null) return null;
            ab.name = name;
            var state = seal ?? (swatch ? SealState.Fractured : SealForTint(tint, _quietStep));
            var loud = (tier == EldritchTier.Primary || tier == EldritchTier.Eldritch) &&
                       state != SealState.Sealed && state != SealState.Fractured;
            var look = state == SealState.Condemned ? CosmosPlate.Style.Danger
                : loud ? CosmosPlate.Style.Gold
                : CosmosPlate.Style.Glass;
            // q9o3: a danger door its caller quieted (TEST DUEL (LAB), Sealed) keeps the glass of its neighbours but its words
            // in carnelian, as the stone's coral label set the lab escape hatch apart from DESKTOP LAB
            var hatch = look == CosmosPlate.Style.Glass && tier == EldritchTier.Danger;
            var plate = ab.Button != null ? DuelCosmos.Chip(ab.Button, hatch ? CosmosPlate.Style.Danger : look) : null;
            if (hatch && plate != null)
            {
                plate.Look = CosmosPlate.Style.Glass;
                plate.SetVerticesDirty();
            }
            // a swatch glyph is its colour sample (the stone's rule)
            if (swatch && ab.Title != null) ab.Title.color = new Color(tint.r, tint.g, tint.b, 1f);
            FlowCzSafeFace(ab.Title);
            return ab;
        }

        /// <summary>
        /// StepIndicator: the same "Steps" rect; the pips as small chamfered plates (behind you gold, the live one lit glass
        /// breathing on the stone's timing, ahead a quiet rim), joined by short gold links (brighter behind you), so an unlit
        /// pip reads as a hollow, not a strike-through.
        /// </summary>
        static void FlowCzSteps(Transform parent, int current, int total)
        {
            var bar = new GameObject("Steps", typeof(RectTransform));
            bar.transform.SetParent(parent, false);
            Place((RectTransform)bar.transform, 0.18f, 0.02f, 0.82f, 0.045f);
            var k = FlowCzK(parent);
            var rim = CosmosPaint.Rim;
            total = Mathf.Max(1, total);
            for (var i = 0; i < total - 1; i++)
            {
                var x = (i + 1) / (float)total;
                var link = MakeImage(bar.transform, "Rail" + i, null,
                    new Color(rim.r, rim.g, rim.b, i + 1 <= current ? .85f : .45f));
                link.anchorMin = new Vector2(x - 0.03f, 0.5f);
                link.anchorMax = new Vector2(x + 0.03f, 0.5f);
                link.pivot = new Vector2(0.5f, 0.5f);
                link.sizeDelta = new Vector2(0f, Mathf.Max(1f, 2f * k));
                link.anchoredPosition = Vector2.zero;
            }

            for (var i = 0; i < total; i++)
            {
                float x0 = i / (float)total + 0.03f, x1 = (i + 1) / (float)total - 0.03f;
                // q9o4: every pip on an opaque glass ground first (the clear ahead pips and the breathing live one let a
                // crack or a star read through: "a crack in a box"), cut to the pip's chamfer under its rim
                var back = new GameObject("Back" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(FlowCzPipFill));
                back.transform.SetParent(bar.transform, false);
                Place((RectTransform)back.transform, x0, 0.12f, x1, 0.88f);
                var fill = back.GetComponent<FlowCzPipFill>();
                fill.Chamfer = 6f * k;
                fill.raycastTarget = false;

                var go = new GameObject("P" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
                go.transform.SetParent(bar.transform, false);
                Place((RectTransform)go.transform, x0, 0.12f, x1, 0.88f);
                var p = go.GetComponent<CosmosPlate>();
                p.Chamfer = 6f * k;
                p.RimPx = Mathf.Max(1f, 1.5f * k);
                p.raycastTarget = false;
                if (i < current) p.Look = CosmosPlate.Style.Gold;
                else if (i == current)
                {
                    p.Look = CosmosPlate.Style.Glass;
                    p.Lit = true;
                    var glow = FlowCzPipCore((RectTransform)go.transform, k);
                    if (Application.isPlaying) go.AddComponent<FlowCzBreathe>().Glow = glow;
                }
                else
                {
                    p.Look = CosmosPlate.Style.Glass;
                    p.RimOnly = true;
                    p.color = new Color(1f, 1f, 1f, .55f);
                }
            }
        }

        /// <summary>
        /// q9o4: "you are here": the live pip's warm-gold core, a lozenge (a diamond drawn 1.7 times as wide as tall, inked)
        /// in the middle of the lit glass on a soft warm glow that breathes with the pip, so the live pip reads lit beside
        /// the gold pips behind it and the dark ones ahead (lit glass alone read as one more dark pip). Returns the glow.
        /// </summary>
        static Image FlowCzPipCore(RectTransform pip, float k)
        {
            var wg = AnimeType.WarmGold;
            var glow = MakeImage(pip, "Glow", CzKit.Soft(), new Color(wg.r, wg.g, wg.b, .5f));
            Place(glow, 0.08f, -0.10f, 0.92f, 1.10f);
            var slot = new GameObject("Core", typeof(RectTransform)).GetComponent<RectTransform>();
            slot.SetParent(pip, false);
            Place(slot, 0.20f, 0.19f, 0.80f, 0.81f);
            var gem = MakeImage(slot, "Gem", CzKit.Diamond(), wg);
            var fit = gem.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1.7f;
            var ink = gem.gameObject.AddComponent<Outline>();
            ink.effectColor = new Color(AnimeType.Ink.r, AnimeType.Ink.g, AnimeType.Ink.b, .85f);
            ink.effectDistance = new Vector2(Mathf.Max(1f, k), -Mathf.Max(1f, k));
            ink.useGraphicAlpha = true;
            return glow.GetComponent<Image>();
        }

        // ------------------------------------------------------------------ the dropdown

        /// <summary>
        /// Dropdown: the closed bar a glass well with a gold rim (lit under the pointer) and a drawn warm-gold chevron where the
        /// hieroglyph tick was; the caption and the rows in Barlow Condensed (a day and a year in real figures: the rows are
        /// copies of the template item, so a face that follows its words would not follow into them); the list an opaque glass
        /// slate (no word reads through it), a row lit gold under the pointer and on the current value. CosmosPlate draws on
        /// UI/Default, so the list's Mask stencil is fine here (the stone kept its list flat for its own material).
        /// </summary>
        static Dropdown FlowCzDropdown(Transform parent, string name, IList<string> options, int defaultIndex)
        {
            FreeUiKit.EnsureLoaded();
            var k = FlowCzK(parent);
            var port = FlowCzPort(parent);
            var face = FlowCzBarlow(600);
            var px = Mathf.Max(10, Mathf.RoundToInt(CosmosPaint.RowSize(port) * k));
            // q9o4: the open list shows a half row under its last whole one (five whole rows, no thumb, read as the whole
            // list: June to December looked missing) and a slim gold thumb (FlowCzThumb). Landscape's rows are 44 px, so its
            // five and a half end 16 px over the age note's words under the slate (at 48 they would cut through them);
            // portrait has the room for seven and a half (to y ~1590 of the ~1650 free)
            var rowH = Mathf.Round((port ? 64f : 44f) * k);
            var rows = port ? 7.5f : 5.5f;

            var root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Dropdown));
            root.transform.SetParent(parent, false);
            var rootImg = root.GetComponent<Image>();
            rootImg.sprite = UiFoundation.WhiteSprite();
            rootImg.raycastTarget = true;
            var dd = root.GetComponent<Dropdown>();

            var caption = FlowCzFigures(root.transform, "Label", face, px, AnimeType.Cream);
            Stretch(caption.rectTransform, 16f * k, 4f * k, 48f * k, 4f * k);
            FlowCzChevron(root.transform, k * (port ? 1.3f : 1f));

            var template = new GameObject("Template", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            template.transform.SetParent(root.transform, false);
            var templateRt = (RectTransform)template.transform;
            templateRt.anchorMin = new Vector2(0f, 0f);
            templateRt.anchorMax = new Vector2(1f, 0f);
            templateRt.pivot = new Vector2(0.5f, 1f);
            templateRt.anchoredPosition = new Vector2(0f, -4f * k);
            templateRt.sizeDelta = new Vector2(0f, rowH * rows + 12f * k);
            var templateImg = template.GetComponent<Image>();
            templateImg.sprite = UiFoundation.WhiteSprite();
            templateImg.type = Image.Type.Simple;
            templateImg.color = new Color(1f, 1f, 1f, 0f);
            templateImg.raycastTarget = true;
            var slate = FlowCzPlate(templateRt, CosmosPlate.Style.Glass, 10f * k, k, "Plate");
            slate.color = new Color(1f, 1f, 1f, 1f / CosmosPaint.GlassFill.a);   // opaque: vertex colours clamp at 1

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(template.transform, false);
            var viewportRt = (RectTransform)viewport.transform;
            Stretch(viewportRt, 6f * k, 6f * k, 6f * k, 6f * k);
            viewport.GetComponent<Image>().sprite = UiFoundation.WhiteSprite();
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var contentRt = (RectTransform)content.transform;
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = new Vector2(0f, rowH);

            var item = new GameObject("Item", typeof(RectTransform), typeof(Toggle), typeof(Image));
            item.transform.SetParent(content.transform, false);
            var itemRt = (RectTransform)item.transform;
            itemRt.anchorMin = new Vector2(0f, 0.5f);
            itemRt.anchorMax = new Vector2(1f, 0.5f);
            itemRt.sizeDelta = new Vector2(0f, rowH);
            var itemImg = item.GetComponent<Image>();
            itemImg.sprite = UiFoundation.WhiteSprite();
            var rim = CosmosPaint.Rim;
            itemImg.color = new Color(rim.r, rim.g, rim.b, .18f);

            var il = FlowCzFigures(item.transform, "Item Label", face, px, AnimeType.SubCream);
            Stretch(il.rectTransform, 16f * k, 2f, 16f * k, 2f);

            // the row's gold light only under the pointer / on the current value: clear at rest
            var toggle = item.GetComponent<Toggle>();
            toggle.targetGraphic = itemImg;
            toggle.transition = Selectable.Transition.ColorTint;
            var cb = ColorBlock.defaultColorBlock;
            cb.normalColor = new Color(1f, 1f, 1f, 0f);
            cb.highlightedColor = Color.white;
            cb.pressedColor = Color.white;
            cb.selectedColor = new Color(1f, 1f, 1f, .6f);
            cb.disabledColor = new Color(1f, 1f, 1f, 0f);
            cb.fadeDuration = .08f;
            toggle.colors = cb;
            toggle.isOn = true;

            var scroll = template.GetComponent<ScrollRect>();
            scroll.content = contentRt;
            scroll.viewport = viewportRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = rowH;   // a wheel notch moves a row (the year list is 108 long)
            scroll.verticalScrollbar = FlowCzThumb(templateRt, k);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;   // the viewport keeps its insets

            dd.captionText = caption;
            dd.itemText = il;
            dd.template = templateRt;
            dd.ClearOptions();
            var opts = new List<Dropdown.OptionData>();
            if (options != null)
                foreach (var o in options)
                    opts.Add(new Dropdown.OptionData(o));
            dd.AddOptions(opts);
            dd.value = Mathf.Clamp(defaultIndex, 0, Mathf.Max(0, opts.Count - 1));
            dd.RefreshShownValue();
            template.SetActive(false);

            // the bar's glass plate goes first, under the words and the chevron
            FlowCzCell(dd, false, 10f);
            return dd;
        }

        /// <summary>
        /// q9o4: the open list's scroll thumb, inside the slate's right rim over the rows' empty right end (their words keep
        /// 16 px clear of it): a 4-px warm-gold bar on a faint gold hairline track, in a 14-px hit band 10 px short of the
        /// slate's top and bottom. Part of the template, so every opened list copies it (Dropdown clones the whole template);
        /// no keyboard / gamepad stop (the rows keep the navigation).
        /// </summary>
        static Scrollbar FlowCzThumb(RectTransform template, float k)
        {
            var go = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            var rt = (RectTransform)go.transform;
            rt.SetParent(template, false);
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, .5f);
            rt.sizeDelta = new Vector2(14f * k, -20f * k);
            rt.anchoredPosition = new Vector2(-6f * k, 0f);
            var hit = go.GetComponent<Image>();
            hit.sprite = UiFoundation.WhiteSprite();
            hit.color = new Color(1f, 1f, 1f, 0f);   // the hit band only: a tap on the track pages the list
            hit.raycastTarget = true;

            var area = new GameObject("Sliding Area", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(rt, false);
            Stretch(area, 5f * k, 0f, 5f * k, 0f);
            var rim = CosmosPaint.Rim;
            var track = MakeImage(area, "Track", null, new Color(rim.r, rim.g, rim.b, .22f));
            track.anchorMin = new Vector2(.5f, 0f);
            track.anchorMax = new Vector2(.5f, 1f);
            track.pivot = new Vector2(.5f, .5f);
            track.sizeDelta = new Vector2(Mathf.Max(1f, 1.5f * k), 0f);
            track.anchoredPosition = Vector2.zero;
            var handle = MakeImage(area, "Handle", null, AnimeType.WarmGold);
            Stretch(handle);
            var handleImg = handle.GetComponent<Image>();
            handleImg.raycastTarget = true;

            var sb = go.GetComponent<Scrollbar>();
            sb.handleRect = handle;
            sb.targetGraphic = handleImg;
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.navigation = new Navigation { mode = Navigation.Mode.None };
            sb.transition = Selectable.Transition.ColorTint;
            var cb = ColorBlock.defaultColorBlock;
            cb.normalColor = new Color(1f, 1f, 1f, .8f);
            cb.highlightedColor = Color.white;
            cb.pressedColor = Color.white;
            cb.selectedColor = new Color(1f, 1f, 1f, .8f);
            cb.disabledColor = new Color(1f, 1f, 1f, 0f);
            cb.fadeDuration = .08f;
            sb.colors = cb;
            return sb;
        }

        /// <summary>A word in Barlow Condensed (real figures) with the universe's thin ink keyline, never wrapping.</summary>
        internal static Text FlowCzFigures(Transform parent, string name, Font face, int px, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            AnimeType.Sub(t, px);
            t.font = face;
            t.color = c;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;
            t.raycastTarget = false;
            if (t.TryGetComponent(out InkKeyline key)) key.Set(AnimeType.Ink, Mathf.Max(.8f, 1.2f * Mathf.Min(1f, px / 18f)));
            return t;
        }

        /// <summary>A down chevron drawn from two warm-gold bars with an ink drop (no face draws a bold one), near the bar's
        /// right end, in the slot the hieroglyph tick had.</summary>
        static void FlowCzChevron(Transform parent, float k)
        {
            var node = new GameObject("Mark", typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent, false);
            node.anchorMin = node.anchorMax = new Vector2(1f, 0.5f);
            node.pivot = new Vector2(0.5f, 0.5f);
            node.sizeDelta = Vector2.one * (24f * k);
            node.anchoredPosition = new Vector2(-26f * k, 0f);
            var len = 14f * k;
            var th = Mathf.Max(2f, 3.5f * k);
            var c = Mathf.Cos(45f * Mathf.Deg2Rad) * len * .5f;
            var tip = new Vector2(0f, -len * .32f);
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0;
                var bar = MakeImage(node, left ? "ChevronL" : "ChevronR", null, AnimeType.WarmGold);
                bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 0.5f);
                bar.sizeDelta = new Vector2(len + th * .5f, th);
                bar.anchoredPosition = tip + new Vector2(left ? -c : c, c);
                bar.localEulerAngles = new Vector3(0f, 0f, left ? -45f : 45f);
                var drop = bar.gameObject.AddComponent<Shadow>();
                drop.effectColor = new Color(AnimeType.Ink.r, AnimeType.Ink.g, AnimeType.Ink.b, .9f);
                drop.effectDistance = new Vector2(1.2f * k, -1.6f * k);
            }
        }

        /// <summary>P5: CosmosPaint.Cell (a "Plate" under the host, its face clear and still the hit area, lit under the pointer
        /// when it is a Selectable) with its chamfer in stage px × <see cref="DuelCosmos.K"/>: Cell scales by the canvas
        /// rect, which reads 100 × 100 on a canvas made this frame.</summary>
        internal static CosmosPlate FlowCzCell(Component host, bool lit, float chamfer,
            CosmosPlate.Style look = CosmosPlate.Style.Glass)
        {
            var p = host != null ? CosmosPaint.Cell(host, lit, chamfer, look) : null;
            if (p == null) return null;
            p.Chamfer = chamfer * FlowCzK(host.transform);
            p.SetVerticesDirty();
            return p;
        }

        /// <summary>P5: a chamfered plate stretched under <paramref name="host"/> (first child, ignored by layout, no raycast);
        /// <paramref name="chamfer"/> in canvas units.</summary>
        internal static CosmosPlate FlowCzPlate(RectTransform host, CosmosPlate.Style look, float chamfer, float k, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate),
                typeof(LayoutElement));
            go.transform.SetParent(host, false);
            go.transform.SetAsFirstSibling();
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            Stretch((RectTransform)go.transform);
            var p = go.GetComponent<CosmosPlate>();
            p.Look = look;
            p.Chamfer = chamfer;
            p.RimPx = Mathf.Max(1.5f, 2f * k);
            p.raycastTarget = false;
            return p;
        }
    }

    /// <summary>
    /// P5: a boot Text in the universe keeps its size and face as it is laid out and as its words change (SetError, the
    /// loading status): a one-line word is fitted to its rect's width, wrapped copy to its rect's height, from
    /// <see cref="BaseSize"/> down to <see cref="MinSize"/>, its letter spacing from the lettered one (TextFx.FitWidth alone
    /// ratchets smaller on every refit). With <see cref="Faces"/> the face follows the words (FlowChrome.FlowCzFace: real
    /// figures for a line holding a digit). One fitter per Text: never on a Text a DuelTextFit or an AnimeFit fits.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Text))]
    public sealed class FlowCzText : UIBehaviour
    {
        public int BaseSize = 22, MinSize = 12;
        public bool Wrap, Faces;

        /// <summary>The letter spacing at <see cref="BaseSize"/>.</summary>
        public float Tracking;

        /// <summary>P5 (q9o2): the Text's line spacing in the faces it was lettered for; with <see cref="Faces"/>, Cairo takes
        /// it × <see cref="FlowChrome.FlowCzCairoPitch"/> (its tall line box). A caller that re-spaces the copy sets this and
        /// refits.</summary>
        public float LineSpacing = 1.05f;

        Text _t;
        string _seen;
        float _w = -1f, _h = -1f;
        bool _busy, _hooked, _attached;

        public static FlowCzText Attach(Text t, int baseSize, int minSize, bool wrap, bool faces)
        {
            if (t == null) return null;
            // the lettered spacing, read before any fit: a fitter already attached has shrunk the live spacing, so it keeps
            // its own; a new one is read before AddComponent (an active Text runs OnEnable at once)
            var had = t.TryGetComponent(out FlowCzText f);
            var tracking = had && f._attached ? f.Tracking
                : t.TryGetComponent(out LetterSpacingEffect ls) ? ls.Spacing : 0f;
            var spacing = had && f._attached ? f.LineSpacing : t.lineSpacing;   // a fitter already set Cairo's pitch
            if (!had) f = t.gameObject.AddComponent<FlowCzText>();
            f._t = t;
            f.BaseSize = Mathf.Max(1, baseSize);
            f.MinSize = Mathf.Clamp(minSize, 1, f.BaseSize);
            f.Wrap = wrap;
            f.Faces = faces;
            f.Tracking = tracking;
            f.LineSpacing = spacing;
            f._attached = true;
            f.Hook();
            f.Refit();
            return f;
        }

        /// <summary>Fit again now (after the caller moved the Text or changed its face).</summary>
        public void Refit() => Fit(true);

        protected override void OnEnable()
        {
            base.OnEnable();
            Hook();
            Fit(true);
        }

        protected override void OnDisable()
        {
            Unhook();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            Unhook();
            base.OnDestroy();
        }

        protected override void OnRectTransformDimensionsChange() => Fit(false);

        void Hook()
        {
            if (_hooked) return;
            if (_t == null) _t = GetComponent<Text>();
            if (_t == null) return;
            _t.RegisterDirtyLayoutCallback(OnDirty);
            _hooked = true;
        }

        void Unhook()
        {
            if (!_hooked) return;
            if (_t != null) _t.UnregisterDirtyLayoutCallback(OnDirty);
            _hooked = false;
        }

        /// <summary>The words changed (a font or size change of its own is guarded by <see cref="_busy"/>).</summary>
        void OnDirty()
        {
            if (_busy || _t == null || ReferenceEquals(_t.text, _seen)) return;
            Fit(true);
        }

        void Fit(bool force)
        {
            // not before Attach: the field defaults (BaseSize 22, Tracking 0) would overwrite the lettered size and spacing
            if (_busy || !_attached) return;
            if (_t == null) _t = GetComponent<Text>();
            if (_t == null) return;
            var r = _t.rectTransform.rect;
            if (!force && Mathf.Abs(r.width - _w) < .5f && Mathf.Abs(r.height - _h) < .5f) return;
            _busy = true;
            try
            {
                _w = r.width;
                _h = r.height;
                _seen = _t.text;
                if (Faces)
                {
                    FlowChrome.FlowCzFace(_t, Wrap);
                    _t.lineSpacing = FlowChrome.FlowCzIsCairo(_t.font) ? LineSpacing * FlowChrome.FlowCzCairoPitch : LineSpacing;
                }

                _t.fontSize = BaseSize;
                if (_t.TryGetComponent(out LetterSpacingEffect ls)) ls.Spacing = Tracking;
                if (r.width <= 1f || string.IsNullOrEmpty(_t.text)) return;
                if (!Wrap)
                {
                    TextFx.FitWidth(_t, r.width, MinSize);
                    return;
                }

                if (r.height <= 1f) return;
                for (var s = BaseSize - 1; s >= MinSize && _t.preferredHeight > r.height + 1f; s--)
                    _t.fontSize = s;
            }
            finally
            {
                _busy = false;
            }
        }
    }

    /// <summary>
    /// P5: a boot input field's glass well: kept under the caret (the field makes its caret as its first child on its first
    /// rebuild, which put the plate over it), lit while the field is focused (CosmosPlateHover ignores a pointer-driven
    /// select), and carnelian for <see cref="Flash"/>'s beat after a failed login (the stone condemned its slot).
    /// </summary>
    public sealed class FlowCzField : MonoBehaviour
    {
        internal InputField Field;
        internal CosmosPlate Plate;
        float _errorUntil = -1f;
        bool _focus, _error, _set;

        /// <summary>Carnelian for <paramref name="seconds"/>, then glass again.</summary>
        internal void Flash(float seconds)
        {
            _errorUntil = Time.unscaledTime + Mathf.Max(0f, seconds);
            Sync();
        }

        void LateUpdate()
        {
            if (Plate == null) return;
            if (Plate.transform.GetSiblingIndex() != 0) Plate.transform.SetAsFirstSibling();
            Sync();
        }

        void Sync()
        {
            if (Plate == null) return;
            var focus = Field != null && Field.isFocused;
            var error = Time.unscaledTime < _errorUntil;
            if (_set && focus == _focus && error == _error) return;
            _set = true;
            _focus = focus;
            _error = error;
            Plate.Look = error ? CosmosPlate.Style.Danger : CosmosPlate.Style.Glass;
            Plate.SetVerticesDirty();
            if (TryGetComponent(out CosmosPlateHover hover)) hover.Rest(focus);
            else Plate.Lit = focus;
        }
    }

    /// <summary>P5: the live step pip breathes (the stone pip's timing), on its plate's alpha. q9o4: its core's warm glow
    /// (<see cref="Glow"/>) breathes with it, between .3 and .6.</summary>
    public sealed class FlowCzBreathe : MonoBehaviour
    {
        internal Image Glow;
        CosmosPlate _plate;
        float _t;

        void Update()
        {
            if (_plate == null && !TryGetComponent(out _plate)) return;
            _t += Time.unscaledDeltaTime;
            var wave = .5f + .5f * Mathf.Sin(_t * 2.2f);
            _plate.color = new Color(1f, 1f, 1f, .55f + .45f * wave);
            if (Glow == null) return;
            var c = Glow.color;
            c.a = .3f + .3f * wave;
            Glow.color = c;
        }
    }

    /// <summary>
    /// q9o4: a step pip's opaque ground: CosmosPlate's chamfered outline (its chamfer capped at 30 % of the short side the
    /// same way), filled flat in the glass's dark with no rim and no inner line, under the pip's own plate, whose rim and
    /// line draw over it as they did over the sky (a second CosmosPlate would add its own rim and hairline).
    /// </summary>
    public sealed class FlowCzPipFill : MaskableGraphic
    {
        public float Chamfer = 6f;
        static readonly Color Ground = new(.018f, .024f, .062f, 1f);   // between CosmosPaint.GlassFill and GlassFillLow

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (r.width < 2f || r.height < 2f) return;
            var c = Mathf.Min(Chamfer, Mathf.Min(r.width, r.height) * .3f);
            Color32 col = new Color(Ground.r, Ground.g, Ground.b, color.a);
            vh.AddVert(r.center, col, Vector2.zero);
            vh.AddVert(new Vector2(r.xMin + c, r.yMin), col, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax - c, r.yMin), col, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax, r.yMin + c), col, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax, r.yMax - c), col, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax - c, r.yMax), col, Vector2.zero);
            vh.AddVert(new Vector2(r.xMin + c, r.yMax), col, Vector2.zero);
            vh.AddVert(new Vector2(r.xMin, r.yMax - c), col, Vector2.zero);
            vh.AddVert(new Vector2(r.xMin, r.yMin + c), col, Vector2.zero);
            for (var i = 0; i < 8; i++) vh.AddTriangle(0, 1 + i, 1 + (i + 1) % 8);
        }
    }
}
