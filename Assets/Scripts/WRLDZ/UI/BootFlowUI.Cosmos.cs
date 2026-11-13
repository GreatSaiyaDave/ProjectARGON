using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Core;
using WRLDZ.Data;
using WRLDZ.Presentation;
using WRLDZ.UI.Eldritch;
using WRLDZ.UI.MenuV6;

namespace WRLDZ.UI
{
    /// <summary>
    /// P5 (owner 2026-11-12: "yes", the same space look on the title / onboarding screens): the parts of the account and
    /// onboarding cascade that BootFlowUI builds by hand, in the universe (FlowChrome.Cosmos.cs dresses the primitives). The
    /// look is decided once per build (<see cref="BootCzGate"/>); every hook in BootFlowUI.cs is one line and returns at once
    /// while <see cref="FlowChrome.Universe"/> is off, so the stone cascade is unchanged. Here: the boot canvas keeping the
    /// title's aspect plan, the centred column in landscape, the persistent sky, the step header, the loading panel with the
    /// Millennium Puzzle, the navi cards, the gift tiles and the spirit-magic chips (the seal plates they were drawn on do not
    /// exist in the universe), the Prologue's own window of the universe, the failed-field flash and the sworn contract's
    /// beat. Copy, routing, persistence and the Step enum are untouched: every write here is the stone handler's own call.
    /// </summary>
    public partial class BootFlowUI
    {
        /// <summary>The universe sheets' window in landscape (DualMenuPresenter's cosmos frame), as anchors on the canvas.</summary>
        static readonly Vector2 BootCzColumnMin = new(.245f, .03f), BootCzColumnMax = new(.755f, .97f);

        // ------------------------------------------------------------------ the look and the canvas

        /// <summary>P5 (BuildAndRun, once the v6 title gate is known): this build's look. The universe needs the universe menu
        /// to be the one the game shows (neither kill switch, play mode), the v6 title (the legacy cascade stays stone) and the
        /// cosmos shaders; the plan is the title's own, so its sky hands over to the cascade's.</summary>
        void BootCzGate()
        {
            FlowChrome.CosmosKind = _titleKind;
            FlowChrome.Universe = _v6Title && CosmosPaint.UniverseOn &&
                                  CosmosShaders.Get(CosmosSky.StarShaderName) != null;
        }

        /// <summary>P5 (BuildTitleV6's fallback): the legacy cascade is stone; a sky already built goes with the look.</summary>
        void BootCzOff()
        {
            if (!FlowChrome.Universe) return;
            FlowChrome.Universe = false;
            var back = _panelHost != null ? _panelHost.transform.Find(FlowChrome.CosmosBackName) : null;
            if (back == null) return;
            if (Application.isPlaying) Destroy(back.gameObject);
            else DestroyImmediate(back.gameObject);
        }

        /// <summary>P5 (ApplyScaler): every step stays on the plan the title used (1 stage px = 1 canvas unit, as the menu and
        /// its sheets). The stone's flip to the portrait phone scaler stretched each step over a landscape window, and the
        /// first step after it read the title's stale canvas rect for its size.</summary>
        bool BootCzScaler(CanvasScaler scaler)
        {
            if (!FlowChrome.Universe) return false;
            UiTheme.ApplyForAspect(scaler, MenuAspect.Surface);
            return true;
        }

        /// <summary>P5 (ShowBootDressing): no tentacles, rails, veil or living sky; the ember layer only for the action bursts
        /// (a pick, the load trail, a sworn contract), with the ambient dust off.</summary>
        bool BootCzDressing(bool on)
        {
            if (!FlowChrome.Universe) return false;
            var host = _panelHost != null ? _panelHost.transform : null;
            var dress = host != null ? host.Find("BootDressing") : null;
            if (dress != null) dress.gameObject.SetActive(false);
            var sky = host != null ? host.Find("LivingSky") : null;
            if (sky != null) sky.gameObject.SetActive(false);
            var layer = _canvas != null ? _canvas.Find("EmberField") : null;
            if (layer != null) layer.gameObject.SetActive(on);
            var embers = Embers();
            if (embers != null) embers.Ambient = false;
            return true;
        }

        /// <summary>P5 (ApplyBootBackdrop): the universe's sky, built once and kept, instead of each step's painting.</summary>
        bool BootCzBackdrop()
        {
            if (!FlowChrome.Universe) return false;
            BootCzFollowSurface();
            FlowChrome.SetBootBackdrop(_panelHost.transform, null);
            return true;
        }

        /// <summary>The steps follow the live surface (a phone turned or a window resized after the title, as BootCzScaler
        /// already does): the plan changes, so the kept sky is re-made at the new plan's size and the landscape column follows.
        /// The old sky is renamed first: Destroy waits for the frame's end, and FlowCzBackdrop finds the sky by name.</summary>
        void BootCzFollowSurface()
        {
            var kind = MenuAspect.Current;
            if (kind == FlowChrome.CosmosKind) return;
            FlowChrome.CosmosKind = kind;
            var back = _panelHost != null ? _panelHost.transform.Find(FlowChrome.CosmosBackName) : null;
            if (back == null) return;
            back.name = FlowChrome.CosmosBackName + "_old";
            Destroy(back.gameObject);
        }

        /// <summary>P5 (Go, the step host made): in landscape the step is laid out in the universe sheets' centred window, so
        /// the steps drawn for a 1080×2340 column keep their proportions instead of stretching across the screen; portrait keeps
        /// the whole screen, as designed.</summary>
        void BootCzColumn()
        {
            if (!FlowChrome.Universe || !FlowChrome.CosmosLand || _stepHost == null) return;
            var rt = (RectTransform)_stepHost.transform;
            rt.anchorMin = BootCzColumnMin;
            rt.anchorMax = BootCzColumnMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>P5 (RetireStep): the v6 title's step carries its own opaque sky above the kept one, both drawn from the
        /// same clock. Settled 26 px down as the stone retires a step, every star and lane would show twice for the quarter
        /// second of the fade, so the title's step fades in place (same 0.24 s out-cubic). The glass slates of the later steps
        /// have no sky of their own and keep the stone's settle.</summary>
        bool BootCzRetire(GameObject step, CanvasGroup cg)
        {
            if (!FlowChrome.Universe || _title == null) return false;   // _title is cleared in Go only after ClearPanels
            MenuMotion.PlayOn(step, BootCzFadeOut(step, cg, 0.24f));
            return true;
        }

        /// <summary>FadeStepOut without the settle: runs on the step's own object, then destroys it.</summary>
        static IEnumerator BootCzFadeOut(GameObject step, CanvasGroup cg, float dur)
        {
            var t = 0f;
            while (t < dur)
            {
                // Go() may have destroyed the step out from under the fade (a fast tap)
                if (step == null || cg == null) yield break;
                t += Time.unscaledDeltaTime;
                cg.alpha = 1f - MenuMotion.OutCubic(Mathf.Clamp01(t / dur));
                yield return null;
            }

            if (step != null) Destroy(step);
        }

        // ------------------------------------------------------------------ shared chrome

        /// <summary>P5 (Header): the universe sheets' header over the sky: the title in the anime display face (cream to warm
        /// gold, ink keyline, fitted), the sub-line in the caption face, a small gold diamond between two short gold rules at
        /// its foot. Same "Header" shell, rect and "T" / "S" names.</summary>
        bool BootCzHeader(string title, string sub)
        {
            if (!FlowChrome.Universe) return false;
            var plate = FlowChrome.PanelBox(Panels, "Header");
            FlowChrome.Place(plate, 0.06f, 0.86f, 0.94f, 0.98f);
            var k = DuelCosmos.K(plate);

            var t = DuelCosmos.NewText(plate, "T", title);
            FlowChrome.Place(t.rectTransform, 0.02f, 0.40f, 0.98f, 1f);
            DuelCosmos.Title(t, 1f, CosmosPlate.Style.Glass, upper: true);
            FlowChrome.FlowCzSafeFace(t);

            var s = DuelCosmos.NewText(plate, "S", sub);
            FlowChrome.Place(s.rectTransform, 0.04f, 0.04f, 0.96f, 0.40f);
            DuelCosmos.Sub(s, 1f, figures: false);
            FlowCzText.Attach(s, s.fontSize, Mathf.Max(8, Mathf.RoundToInt(s.fontSize * .7f)), wrap: false, faces: true);

            BootCzOrnament(plate, k);
            return true;
        }

        /// <summary>The header's foot: a small warm-gold diamond between two short gold rules (drawn: no face has a bold ◆).</summary>
        static void BootCzOrnament(RectTransform host, float k)
        {
            var rim = CosmosPaint.Rim;
            var thick = Mathf.Max(1f, 2f * k);
            foreach (var (n, a, b) in new[] { ("RuleL", .30f, .47f), ("RuleR", .53f, .70f) })
            {
                var r = FlowChrome.MakeImage(host, n, null, new Color(rim.r, rim.g, rim.b, .7f));
                r.anchorMin = new Vector2(a, 0f);
                r.anchorMax = new Vector2(b, 0f);
                r.pivot = new Vector2(.5f, .5f);
                r.sizeDelta = new Vector2(0f, thick);
                r.anchoredPosition = Vector2.zero;
            }

            var d = FlowChrome.MakeImage(host, "Diamond", null, AnimeType.WarmGold);
            d.anchorMin = d.anchorMax = new Vector2(.5f, 0f);
            d.pivot = new Vector2(.5f, .5f);
            d.sizeDelta = Vector2.one * Mathf.Max(4f, 9f * k);
            d.anchoredPosition = Vector2.zero;
            d.localEulerAngles = new Vector3(0f, 0f, 45f);
        }

        /// <summary>
        /// q9o2: a light of <paramref name="c"/> on the glass: a square kept inside the slot <paramref name="x0"/>..
        /// <paramref name="y1"/> of <paramref name="host"/> (round marks stay round on a wide chip and on a tall one, and size
        /// with it), carrying a soft glow of the colour at <paramref name="glow"/> alpha. Drawn from CzKit's white procedural
        /// sprites, so the tint shows as itself. Returns the square: the caller seats its disc or portrait in it.
        /// </summary>
        static RectTransform BootCzLight(RectTransform host, string name, Color c, float x0, float y0, float x1, float y1,
            float glow)
        {
            var slot = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            slot.SetParent(host, false);
            FlowChrome.Place(slot, x0, y0, x1, y1);
            var square = new GameObject("Square", typeof(RectTransform), typeof(AspectRatioFitter)).GetComponent<RectTransform>();
            square.SetParent(slot, false);
            var fit = square.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            if (glow > 0f)
            {
                var g = FlowChrome.MakeImage(square, "Glow", CzKit.Soft(), new Color(c.r, c.g, c.b, glow));
                FlowChrome.Place(g, -0.22f, -0.22f, 1.22f, 1.22f);
            }

            return square;
        }

        /// <summary>q9o2: a thin ink edge round a drawn mark (a disc, a diamond), so a light colour keeps its shape on the
        /// gold and on the glass.</summary>
        static void BootCzInk(RectTransform mark, float px)
        {
            if (mark == null) return;
            var o = mark.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(AnimeType.Ink.r, AnimeType.Ink.g, AnimeType.Ink.b, .9f);
            o.effectDistance = new Vector2(Mathf.Max(1f, px), -Mathf.Max(1f, px));
            o.useGraphicAlpha = true;
        }

        /// <summary>A placed, clear Image under <paramref name="parent"/> (a tile, a well, a chip's hit area).</summary>
        static RectTransform BootCzBox(RectTransform parent, string name, float x0, float y0, float x1, float y1)
        {
            var rt = FlowChrome.MakeImage(parent, name, null, new Color(1f, 1f, 1f, 0f));
            FlowChrome.Place(rt, x0, y0, x1, y1);
            return rt;
        }

        // ------------------------------------------------------------------ BootLoad

        /// <summary>P5 (BuildLoadingPanel): the same header, box, status line and progress, in the universe: the owner's
        /// Millennium Puzzle (its 3D pieces) on a soft gold halo where the disk was (the disk sprite where the puzzle cannot
        /// render: edit mode, a missing shader), the status in the caption face, and a thin gold filament in a glass channel.
        /// SimulateLoad still drives the fill's anchors, the trail's marker and the status words.</summary>
        bool BootCzLoadingPanel(string title, string subtitle)
        {
            if (!FlowChrome.Universe) return false;
            Header(title, subtitle);

            var box = FlowChrome.PanelBox(Panels, "LoadBox");
            FlowChrome.Place(box, 0.1f, 0.38f, 0.9f, 0.62f);
            _loadSeal = null;   // no stone to escalate: the bar and its ember trail carry the load

            // the disk's slot, and a square kept inside it (FitInParent sizes to its parent: the slot, not the box)
            var slot = new GameObject("Disk", typeof(RectTransform)).GetComponent<RectTransform>();
            slot.SetParent(box, false);
            FlowChrome.Place(slot, 0.3f, 0.35f, 0.7f, 0.95f);
            var square = new GameObject("Square", typeof(RectTransform), typeof(AspectRatioFitter)).GetComponent<RectTransform>();
            square.SetParent(slot, false);
            var fit = square.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            var rim = CosmosPaint.Rim;
            var halo = FlowChrome.MakeImage(square, "Halo", CzKit.Soft(), new Color(rim.r, rim.g, rim.b, .16f));
            FlowChrome.Place(halo, -0.15f, -0.15f, 1.15f, 1.15f);
            if (AssembledPuzzle.Medallion(square, "Medallion", 0.06f) == null)
            {
                var diskSprite = FreeUiKit.DiskHolo();
                if (diskSprite == null) diskSprite = FreeUiKit.DuelHub();
                var disk = FlowChrome.MakeImage(square, "DiskArt", diskSprite, Color.white);
                FlowChrome.Stretch(disk);
                disk.GetComponent<Image>().preserveAspect = true;
            }

            _statusLine = FlowChrome.Label(box, "Status", "…", 15, FlowChrome.Cream, TextAnchor.MiddleCenter, false);
            FlowChrome.Place(_statusLine.rectTransform, 0.06f, 0.08f, 0.94f, 0.32f);

            var track = FlowChrome.MakeImage(Panels, "Track", null, Color.white);
            FlowChrome.Place(track, 0.12f, 0.310f, 0.88f, 0.325f);
            var fill = FlowChrome.MakeImage(track, "Fill", null, Color.white);
            FlowChrome.Place(fill, 0f, 0f, 0.05f, 1f);
            _loadFill = fill;
            _loadLead = FlowChrome.MakeImage(track, "Lead", null, Color.clear);
            FlowChrome.Place(_loadLead, 0.02f, 0f, 0.05f, 1f);
            // CosmosPaint.GoldBar's look (a glass channel, a gold fill), its chamfer on the boot canvas's own scale
            FlowChrome.FlowCzCell(track.GetComponent<Image>(), false, 6f);
            FlowChrome.FlowCzCell(fill.GetComponent<Image>(), false, 6f, CosmosPlate.Style.Gold);
            return true;
        }

        // ------------------------------------------------------------------ Login / Create / Terms / Prologue

        /// <summary>P5 (FlashFieldError): the failed wells go carnelian for a beat (the stone condemned its slots for 1 s) and
        /// throw a few carnelian sparks.</summary>
        bool BootCzFlashFields(InputField[] fields)
        {
            if (!FlowChrome.Universe) return false;
            if (fields == null) return true;
            foreach (var f in fields)
            {
                if (f == null || !f.TryGetComponent(out FlowCzField well)) continue;
                well.Flash(1f);
                Burst((RectTransform)f.transform, 10, UiEmberField.Kind.Spark, CosmosPaint.Carnelian);
            }

            return true;
        }

        /// <summary>
        /// P5 (end of BuildTerms): the contract is sworn, not clicked, as on the stone (whose beat ran on its seal, which the
        /// universe does not have): the button latches dead, the contract's glass slate lights and throws gold off its top,
        /// and the cascade goes on 0.62 s later. The accept's own words stay the stone handler's: the same write, at the same
        /// moment, and the same sounds (ArcaneButton's click went with the listener this replaces).
        /// </summary>
        void BootCzTermsLatch(ArcaneButton accept, RectTransform box)
        {
            if (!FlowChrome.Universe) return;
            BootCzTermsBody(box);
            if (accept == null || accept.Button == null) return;
            var b = accept.Button;
            var slate = box != null ? box.Find(DuelCosmos.SlatePlate) : null;
            var plate = slate != null ? slate.GetComponent<CosmosPlate>() : null;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() =>
            {
                FreeUiKit.PlayClick();
                LocalAccountStore.TermsAccepted = true;   // BuildTerms' accept, unchanged
                FreeUiKit.PlayConfirm();
                if (!Application.isPlaying)
                {
                    ContinueAfterAuth();
                    return;
                }

                accept.SetInteractable(false);
                DuelCosmos.ChipState(b, false);
                if (plate != null) plate.Lit = true;
                if (box != null) Burst(box, 16, UiEmberField.Kind.Ember, EldritchPalette.MillenniumGold, 0.9f, 1f);
                _beatCo = StartCoroutine(AfterBeat(0.62f, ContinueAfterAuth));
            });
        }

        /// <summary>q9o2 (BootCzTermsLatch): the five promises fill their slate instead of a quarter of it: the caption face
        /// set them in a fifth of the stone's rect (≈ 480 px of bare glass under them in portrait). They stand 1.6 lines
        /// apart, centred down the rect, and the portrait slate gives up the bottom of its empty glass (its lede and its
        /// accept keep their shares of it).</summary>
        static void BootCzTermsBody(RectTransform box)
        {
            if (box == null) return;
            if (!FlowChrome.CosmosLand) box.anchorMin = new Vector2(box.anchorMin.x, 0.34f);
            if (!(box.Find("Body") is RectTransform rt) || !rt.TryGetComponent(out Text body)) return;
            body.alignment = TextAnchor.MiddleLeft;
            if (!body.TryGetComponent(out FlowCzText fit)) return;
            fit.LineSpacing = 1.6f;
            fit.Refit();
        }

        /// <summary>q9o2 (end of BuildAuthChoice): the lab note (Editor / Development builds) in the free glass under the
        /// last door, clear of the slate's bottom rim: in the stone's band (0-.12) it fitted down to 13 px and still ran its
        /// last line, the database path, across the rim.</summary>
        void BootCzAuthChoice(RectTransform box)
        {
            if (!FlowChrome.Universe || box == null || _error == null) return;
            var floor = 1f;
            foreach (var n in new[] { "Create", "Login", "Google", "DeskLab", "TestDuel" })
                if (box.Find(n) is RectTransform door)
                    floor = Mathf.Min(floor, door.anchorMin.y);
            float y0 = 0.05f, y1 = floor - 0.03f;
            if (y1 - y0 < 0.10f)
            {
                y0 = 0.025f;
                y1 = floor - 0.015f;
            }

            FlowChrome.Place(_error.rectTransform, 0.05f, y0, 0.95f, y1);
            if (_error.TryGetComponent(out FlowCzText fit)) fit.Refit();
        }

        /// <summary>q9o2 (end of BuildDob): landscape gives the age line (the step's one instruction) the room for its two
        /// lines at the copy size: 57 px held them only at 15 px, under the 22-px MONTH / DAY / YEAR. The caps, the bars and
        /// the error band move down into the error band's spare glass; CONTINUE stays. Portrait has the room already.</summary>
        static void BootCzDob(RectTransform box)
        {
            if (!FlowChrome.Universe || !FlowChrome.CosmosLand || box == null) return;
            BootCzPlace(box, "H", 0.06f, 0.76f, 0.94f, 0.96f);
            BootCzPlace(box, "Lm", 0.04f, 0.66f, 0.40f, 0.75f);
            BootCzPlace(box, "Ld", 0.41f, 0.66f, 0.62f, 0.75f);
            BootCzPlace(box, "Ly", 0.63f, 0.66f, 0.96f, 0.75f);
            BootCzPlace(box, "Month", 0.04f, 0.44f, 0.40f, 0.65f);
            BootCzPlace(box, "Day", 0.41f, 0.44f, 0.62f, 0.65f);
            BootCzPlace(box, "Year", 0.63f, 0.44f, 0.96f, 0.65f);
            BootCzPlace(box, "Err", 0.06f, 0.24f, 0.94f, 0.42f);
        }

        /// <summary>
        /// q9o2 (end of BuildCreate): the form inside its slate with real insets (the slate a little lower, clear of the
        /// header's diamond; the first well 35 px under the top rim, REGISTER 20 px over the bottom one), REGISTER the larger
        /// chip, and BACK below the slate a smaller glass one (<see cref="BootCzLoginBack"/>): the gold CTA was 51 px tall
        /// under a 81-px BACK, so its words came out smaller than the secondary's.
        /// </summary>
        void BootCzCreate(RectTransform box, Button back)
        {
            if (!FlowChrome.Universe || box == null) return;
            box.anchorMin = new Vector2(box.anchorMin.x, 0.33f);
            box.anchorMax = new Vector2(box.anchorMax.x, 0.825f);
            BootCzPlace(box, "Disp", 0.06f, 0.81f, 0.94f, 0.93f);
            BootCzPlace(box, "User", 0.06f, 0.67f, 0.94f, 0.79f);
            BootCzPlace(box, "Pass", 0.06f, 0.53f, 0.94f, 0.65f);
            BootCzPlace(box, "Pass2", 0.06f, 0.39f, 0.94f, 0.51f);
            BootCzPlace(box, "Email", 0.06f, 0.25f, 0.94f, 0.37f);
            BootCzPlace(box, "Err", 0.05f, 0.17f, 0.95f, 0.245f);
            if (box.Find("Google") != null)
            {
                BootCzPlace(box, "Go", 0.08f, 0.045f, 0.48f, 0.165f);
                BootCzPlace(box, "Google", 0.52f, 0.045f, 0.92f, 0.165f);
            }
            else
                BootCzPlace(box, "Go", 0.22f, 0.045f, 0.78f, 0.165f);

            if (back != null) FlowChrome.Place((RectTransform)back.transform, 0.30f, 0.225f, 0.70f, 0.27f);
        }

        /// <summary>q9o2 (end of BuildLogin): BACK under the slate as a smaller glass chip than the gold LOG IN (it was the
        /// larger of the two), as on REGISTER.</summary>
        void BootCzLoginBack(Button back)
        {
            if (!FlowChrome.Universe || back == null) return;
            FlowChrome.Place((RectTransform)back.transform, 0.30f, 0.205f, 0.70f, 0.25f);
        }

        /// <summary>
        /// q9o2 (end of BuildTutorialAsk): the rune ring stands behind Mr. Referobot inside the slate (behind the slate's glass
        /// it never showed, and its rune texture is a faint dark one): a warm-gold ring with eight small gold diamonds on it,
        /// turning on the stone's spin. Landscape also gives the slate room: it was packed to its rims (the copy 8 px over
        /// DUEL MR. REFEROBOT, SKIP 17 px over the bottom rim).
        /// </summary>
        void BootCzTutorialAsk(RectTransform box, RectTransform rune)
        {
            if (!FlowChrome.Universe || box == null) return;
            if (FlowChrome.CosmosLand)
            {
                box.anchorMin = new Vector2(box.anchorMin.x, 0.24f);
                box.anchorMax = new Vector2(box.anchorMax.x, 0.78f);
                BootCzPlace(box, "Referobot", 0.30f, 0.60f, 0.70f, 0.95f);
                BootCzPlace(box, "B", 0.06f, 0.38f, 0.94f, 0.58f);
                BootCzPlace(box, "Duel", 0.10f, 0.20f, 0.90f, 0.34f);
                BootCzPlace(box, "Skip", 0.10f, 0.07f, 0.90f, 0.16f);
            }

            var robot = box.Find("Referobot") as RectTransform;
            if (rune == null || robot == null || !rune.TryGetComponent(out Image ring)) return;
            rune.SetParent(box, false);
            rune.SetSiblingIndex(robot.GetSiblingIndex());   // under the portrait
            FlowChrome.Place(rune, robot.anchorMin.x, robot.anchorMin.y + 0.02f, robot.anchorMax.x, robot.anchorMax.y - 0.02f);
            var wg = AnimeType.WarmGold;
            ring.sprite = CzKit.Ring();
            ring.color = new Color(wg.r, wg.g, wg.b, .5f);
            ring.preserveAspect = true;

            // the runes: a square kept inside the ring's rect (the ring is drawn as its largest circle), so they sit on it
            var runes = new GameObject("Runes", typeof(RectTransform), typeof(AspectRatioFitter)).GetComponent<RectTransform>();
            runes.SetParent(rune, false);
            var fit = runes.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            for (var i = 0; i < 8; i++)
            {
                var a = i * Mathf.PI / 4f;
                var c = new Vector2(.5f + .45f * Mathf.Cos(a), .5f + .45f * Mathf.Sin(a));
                var d = FlowChrome.MakeImage(runes, "R" + i, CzKit.Diamond(), new Color(wg.r, wg.g, wg.b, .8f));
                FlowChrome.Place(d, c.x - .03f, c.y - .03f, c.x + .03f, c.y + .03f);
            }
        }

        /// <summary>q9o2: re-place <paramref name="host"/>'s child <paramref name="name"/>, when it exists.</summary>
        static void BootCzPlace(RectTransform host, string name, float x0, float y0, float x1, float y1)
        {
            if (host != null && host.Find(name) is RectTransform rt) FlowChrome.Place(rt, x0, y0, x1, y1);
        }

        /// <summary>P5 (BuildPrologue, before the beats): the violet epigraphy rail goes (the universe has no hieroglyph
        /// chrome) and the slate becomes its own window of the universe, whose two Tesla cracks open as the story of the seal
        /// that failed is told (the universe's own crack language; no new words).</summary>
        void BootCzPrologue(RectTransform box, HieroglyphBorder rail)
        {
            if (!FlowChrome.Universe) return;
            if (rail != null) rail.gameObject.SetActive(false);
            if (box == null || !box.TryGetComponent(out Image face)) return;
            DuelCosmos.Panel(face, 22f, sky: true, crest: false);
            // q9o2: the window keeps its nebula, stars and two cracks, not its constellation lanes: a figure drawn behind the
            // story ran its lines through the words (a star read as a stop in "into.Egypt"), and the backdrop's own lanes
            // already draw beside the slate (a second Kuriboh inside it doubled them). The ghost is the lane's sibling, and the
            // lane's tick re-enables the ghost's RawImage each appearance: both GameObjects go.
            var sky = box.GetComponentInChildren<CosmosSky>(true);
            if (sky == null) return;
            foreach (var lane in new[] { sky.Figures, sky.Figures2 })
            {
                if (lane == null) continue;
                if (lane.Ghost != null) lane.Ghost.gameObject.SetActive(false);
                lane.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ PickKuriboh

        /// <summary>P5 (BuildNaviCard): a navi card as a glass chip: a quiet ArcaneButton (same "Navi_" name, rect, Title and
        /// Blurb), the navi's portrait in its ring, the ring in the team's own light (the three teams still read apart on one
        /// glass), the name in the display face and the blurb in the caption face, wrapping.</summary>
        bool BootCzNaviCard(Transform parent, KuribohTeam team, Sprite portrait, float x0, float y0, float x1, float y1,
            Color tint)
        {
            if (!FlowChrome.Universe) return false;
            var ab = ArcaneButton.Create(parent, KuribohTeamInfo.DisplayName(team), null, EldritchTier.Secondary,
                KuribohTeamInfo.Blurb(team), null, 17, false, false, quiet: true);
            if (ab == null) return true;
            ab.name = "Navi_" + team;
            FlowChrome.Place(ab.Rect, x0, y0, x1, y1);

            // q9o2: the portrait in a round window ringed in the team's light, on a soft glow of it (the stone's OrbRing is a
            // faint sprite: on the near-opaque glass it never showed, and the three cards read alike). The glow at full
            // alpha: the Ring covers its core (d < .64 of the Soft falloff), so what shows is its ~10 % tail fading to
            // ~2 % at the card's rim. The band is .06 of the square (~9 px at the landscape 153 px, ~15 px at 247 px).
            var lightC = Color.Lerp(tint, Color.white, .35f);
            var medal = BootCzLight(ab.Rect, "Medal", lightC, 0.03f, 0.08f, 0.30f, 0.92f, 1f);
            var ring = FlowChrome.MakeImage(medal, "Ring", CzKit.Circle(), new Color(lightC.r, lightC.g, lightC.b, 1f));
            FlowChrome.Place(ring, 0.04f, 0.04f, 0.96f, 0.96f);
            var well = FlowChrome.MakeImage(medal, "Well", CzKit.Circle(), new Color(.012f, .016f, .045f, 1f));
            FlowChrome.Place(well, 0.10f, 0.10f, 0.90f, 0.90f);
            // a stencil Mask clips hard (alpha > .001, no anti-aliasing): it sits a hair inside the Well, so its stepped
            // edge falls on the dark Well (the portrait's own dark-violet ground) and the Well's anti-aliased disc is
            // what meets the bright ring
            var window = FlowChrome.MakeImage(well, "Window", CzKit.Circle(), Color.white);
            FlowChrome.Place(window, 0.03f, 0.03f, 0.97f, 0.97f);
            window.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var port = FlowChrome.MakeImage(window, "Port",
                portrait != null ? portrait : WrldzPresentation.SpiritEye(), Color.white);
            FlowChrome.Stretch(port);
            port.GetComponent<Image>().preserveAspect = true;

            if (ab.Title != null) FlowChrome.Place(ab.Title.rectTransform, 0.34f, 0.52f, 0.96f, 0.88f);
            if (ab.Blurb != null) FlowChrome.Place(ab.Blurb.rectTransform, 0.34f, 0.12f, 0.96f, 0.55f);
            if (ab.Button == null) return true;
            DuelCosmos.Chip(ab.Button, CosmosPlate.Style.Glass);
            FlowChrome.FlowCzSafeFace(ab.Title);
            if (ab.Blurb != null)
            {
                ab.Blurb.horizontalOverflow = HorizontalWrapMode.Wrap;   // a button word never wraps; a blurb in a card does
                FlowCzText.Attach(ab.Blurb, ab.Blurb.fontSize, Mathf.Max(8, Mathf.RoundToInt(ab.Blurb.fontSize * .7f)),
                    wrap: true, faces: false);
            }

            ab.Button.onClick.AddListener(() =>
            {
                FreeUiKit.PlayConfirm();
                BootCzPickNavi(team, ab, tint);
            });
            return true;
        }

        /// <summary>P5 (the navi card's tap): the chosen card turns gold and lit and throws its team's light, the other two
        /// latch and dim, and the same 0.35 s later OnKuribohPicked runs as on the stone (it persists the team and the kit).</summary>
        void BootCzPickNavi(KuribohTeam team, ArcaneButton chosen, Color tint)
        {
            if (!Application.isPlaying || chosen == null)
            {
                OnKuribohPicked(team);
                return;
            }

            var host = chosen.transform.parent;
            for (var i = 0; host != null && i < host.childCount; i++)
            {
                var c = host.GetChild(i);
                if (!c.name.StartsWith("Navi_", StringComparison.Ordinal) || !c.TryGetComponent(out ArcaneButton ab) ||
                    ab.Button == null)
                    continue;
                if (ab == chosen)
                {
                    DuelCosmos.Chip(ab.Button, CosmosPlate.Style.Gold, lit: true);
                    FlowChrome.FlowCzSafeFace(ab.Title);
                    if (ab.Blurb != null && ab.Blurb.TryGetComponent(out FlowCzText fit)) fit.Refit();
                    Burst(ab.Rect, 26, UiEmberField.Kind.Ember, tint);
                }
                else
                {
                    var cg = MenuMotion.EnsureGroup(c.gameObject);
                    cg.blocksRaycasts = false;
                    Fx(MenuMotion.Fade(cg, 1f, 0.45f, 0.30f));
                }

                // latched: the dim's fade gives the raycasts back when it lands
                ab.Button.interactable = false;
            }

            _beatCo = StartCoroutine(AfterBeat(0.35f, () => OnKuribohPicked(team)));
        }

        // ------------------------------------------------------------------ GiftSummary

        /// <summary>
        /// P5 (end of BuildGiftSummary): the pieces the stone drew on seal plates (none in the universe, so the stone build
        /// skipped them): "whole" as the one lit plate with gold lettering, the six granted artifacts as glass tiles (their
        /// glyphs in warm gold) arriving one by one with a little Millennium gold, and the economy rules in a dark well, the
        /// stone's own body line moved into it. Landscape sets the tiles three across, so the well has room for its words.
        /// The words are BuildGiftSummary's, verbatim; its CONTINUE (the badge and the save) is untouched.
        /// </summary>
        void BootCzGiftSummary(RectTransform box)
        {
            if (!FlowChrome.Universe || box == null) return;
            var land = FlowChrome.CosmosLand;
            var k = DuelCosmos.K(box);

            // q9o2: lit glass, its words in the display gold: a gold plate beside CONTINUE read as a second call to action
            var eraz = BootCzBox(box, "Eraz", 0.06f, 0.670f, 0.94f, 0.750f);
            FlowChrome.FlowCzPlate(eraz, CosmosPlate.Style.Glass, 10f * k, k, "Plate").Lit = true;
            var et = DuelCosmos.NewText(eraz, "T", "Original ERAZ  ·  whole");
            FlowChrome.Place(et.rectTransform, 0.04f, 0.05f, 0.96f, 0.95f);
            var px = Mathf.Max(8, Mathf.RoundToInt(CosmosPaint.CapSize(DuelCosmos.Port(box)) * k));
            TextFx.Spacing(et, 0f);   // before the bands, slant, keyline and drop (Title re-adds those after it)
            AnimeType.Title(et, px, Mathf.Max(1f, 1.4f * k), tracking: 1.2f * k, upper: false);
            et.alignment = TextAnchor.MiddleCenter;
            FlowChrome.FlowCzSafeFace(et);   // the display face has no middle dot
            FlowCzText.Attach(et, px, Mathf.Max(8, Mathf.RoundToInt(px * .6f)), wrap: false, faces: false);

            string[] gifts = { "BACKPACK", "CARD BOX · 1000", "BINDER", "PLAY DECK", "SPIRIT DUELER", "TOME" };
            var atlas = EldritchGlyphs.Atlas();
            var wg = AnimeType.WarmGold;
            var cols = land ? 3 : 2;
            var tiles = new CanvasGroup[gifts.Length];
            for (var i = 0; i < gifts.Length; i++)
            {
                var col = i % cols;
                var row = i / cols;
                var w = land ? 0.29f : 0.44f;
                var x0 = 0.05f + col * (land ? 0.305f : 0.46f);
                var y1 = 0.655f - row * 0.135f;
                var tile = BootCzBox(box, "Gift" + i, x0, y1 - 0.115f, x0 + w, y1);
                FlowChrome.FlowCzCell(tile.GetComponent<Image>(), false, 10f);

                if (atlas != null && atlas.Length > 0)
                {
                    var glyph = FlowChrome.MakeImage(tile, "G", atlas[(i * 3 + 2) % atlas.Length],
                        new Color(wg.r, wg.g, wg.b, .9f));
                    glyph.GetComponent<Image>().preserveAspect = true;
                    FlowChrome.Place(glyph, 0.04f, 0.18f, 0.22f, 0.82f);
                }

                var cap = FlowChrome.Label(tile, "C", gifts[i], 13, FlowChrome.Cream, TextAnchor.MiddleLeft, false);
                FlowChrome.Place(cap.rectTransform, 0.26f, 0.10f, 0.96f, 0.90f);
                // one line: "CARD BOX · 1000" takes Barlow's real figures and its dot
                cap.horizontalOverflow = HorizontalWrapMode.Overflow;
                var size = cap.TryGetComponent(out FlowCzText capFit) ? capFit.BaseSize : cap.fontSize;
                FlowCzText.Attach(cap, size, Mathf.Max(8, Mathf.RoundToInt(size * .6f)), wrap: false, faces: true);

                tiles[i] = MenuMotion.EnsureGroup(tile.gameObject);
                if (Application.isPlaying) tiles[i].alpha = 0f;
            }

            Fx(BootCzTilesIn(tiles));

            // the rules are reference, not ceremony: a quiet chamfered well in the slate (q9o2: its gold rim at .7, clear of
            // the tile row above it), the stone's body line inside it
            var well = BootCzBox(box, "Rules", 0.05f, 0.155f, 0.95f, land ? 0.385f : 0.255f);
            FlowChrome.FlowCzPlate(well, CosmosPlate.Style.Glass, 10f * k, k, "Plate").color = new Color(1f, 1f, 1f, .7f);
            if (box.Find("B") is RectTransform body)
            {
                body.SetParent(well, false);
                FlowChrome.Place(body, 0.03f, 0.06f, 0.97f, 0.94f);
                if (body.TryGetComponent(out FlowCzText bodyFit)) bodyFit.Refit();
            }
        }

        /// <summary>The gift tiles arrive one at a time, each throwing a little Millennium gold (GiftTilesCo's beat).</summary>
        IEnumerator BootCzTilesIn(CanvasGroup[] tiles)
        {
            yield return null;   // let layout resolve before any rect is sampled
            var field = Embers();
            foreach (var g in tiles)
            {
                if (g == null) continue;
                MenuMotion.PlayOn(g.gameObject, MenuMotion.Fade(g, 0f, 1f, 0.24f));
                if (field != null)
                    field.BurstFromRect((RectTransform)g.transform, 5, UiEmberField.Kind.Ember, EldritchPalette.MillenniumGold);
                yield return new WaitForSecondsRealtime(0.10f);
            }
        }

        // ------------------------------------------------------------------ SpiritMagic

        /// <summary>
        /// P5 (end of BuildSpiritMagic): the six lights the stone drew on seal plates (none in the universe, so its loop made
        /// none): glass chips in the same 3×2 places, each showing its colour as a light (<see cref="BootCzLight"/>: a soft
        /// glow, a ring and a disc of the colour itself) and, on the light that holds the player's fragment, a small gold
        /// diamond on the disc and a lit plate (not gold: a gold plate would drown the light). A tap runs the stone handler
        /// (SelectSpiritMagic: the accent saved, the select sound) and moves the light and the diamond.
        /// </summary>
        void BootCzSpiritMagic(RectTransform box)
        {
            if (!FlowChrome.Universe || box == null) return;
            var acc = AppSession.Ensure().Account;
            var current = acc?.avatar?.accentHex ?? "#3ECFFF";   // BuildSpiritMagic's own read (it gave a missing look its default)
            var presets = AvatarCatalog.AccentPresets;
            var stones = new BarrierStone[presets.Length];   // SelectSpiritMagic's seal handles: none in the universe
            var ticks = new GameObject[presets.Length];
            var chips = new Button[presets.Length];
            var k = DuelCosmos.K(box);

            for (var i = 0; i < presets.Length; i++)
            {
                var hex = presets[i];
                var idx = i;
                var col = i % 3;
                var row = i / 3;
                var x0 = 0.08f + col * 0.30f;
                var y1 = 0.66f - row * 0.22f;
                var on = string.Equals(current, hex, StringComparison.OrdinalIgnoreCase);
                var tint = AvatarPortraitView.Parse(hex, Color.gray);

                var chip = BootCzBox(box, "C" + i, x0, y1 - 0.18f, x0 + 0.26f, y1);
                var hit = chip.GetComponent<Image>();
                hit.raycastTarget = true;
                var btn = chip.gameObject.AddComponent<Button>();
                btn.targetGraphic = hit;
                btn.transition = Selectable.Transition.None;   // the plate shows the state
                FlowChrome.FlowCzCell(btn, on, 14f);
                chips[i] = btn;

                // q9o2: the colour as a light (the stone's rune ring is a dark, faint texture: tinted, it read near-black)
                var light = BootCzLight(chip, "Light", tint, 0.08f, 0.10f, 0.92f, 0.90f, 0.50f);
                var swatch = FlowChrome.MakeImage(light, "Swatch", CzKit.Circle(), new Color(tint.r, tint.g, tint.b, 1f));
                FlowChrome.Place(swatch, 0.20f, 0.20f, 0.80f, 0.80f);
                BootCzInk(swatch, 1.4f * k);   // the white and the gold lights stay apart from the gold rim and the glass

                // the diamond on the disc, edged in ink so it reads on the gold and the white lights too
                var tick = FlowChrome.MakeImage(light, "Tick", CzKit.Diamond(), AnimeType.WarmGold);
                FlowChrome.Place(tick, 0.35f, 0.35f, 0.65f, 0.65f);
                BootCzInk(tick, 1.6f * k);
                tick.gameObject.SetActive(on);
                ticks[i] = tick.gameObject;

                btn.onClick.AddListener(() =>
                {
                    SelectSpiritMagic(idx, hex, tint, stones, ticks, null);
                    // SelectSpiritMagic moves a diamond only beside a seal stone (it skips every null one), so the light
                    // and the diamond move here, or the screen would mark another colour than the one just saved
                    for (var j = 0; j < chips.Length; j++)
                    {
                        if (ticks[j] != null) ticks[j].SetActive(j == idx);
                        if (chips[j] != null && chips[j].TryGetComponent(out CosmosPlateHover h))
                            h.Rest(j == idx);
                    }
                    Burst((RectTransform)chips[idx].transform, 14, UiEmberField.Kind.Ember, tint);
                });
            }
        }
    }
}
