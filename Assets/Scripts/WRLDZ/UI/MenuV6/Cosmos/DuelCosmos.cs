using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WRLDZ.UI.Eldritch;
using WRLDZ.UI.Shell;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q9d (owner 2026-11-10: "Work on upgrading the remaining menus to be consistent with the new style", "Be sure to
    /// include preduel and duel UI"): the duel scene's universe look, one set of helpers for DuelUI, CardInspectPopup, the
    /// browsers, ArCompanionPhoneHud, DuelFloatingHud, ArDragActionHud, PreDuelCinematic and DeployCutIn.
    /// The duel canvases carry no Cosmos marker, so <see cref="CosmosPaint.On"/> is false there: a caller either marks its
    /// canvas (<see cref="Mark(Component)"/>, the ZoneModePrompt pattern: the shared frame and the HubChrome painters switch)
    /// or gates its own paint on <see cref="On"/>. Every helper is a no-op (null / false) while the universe is off (the kill
    /// switch), so the old look stays exactly as it is. The helpers restyle what the caller built (plates, faces, lettering)
    /// and keep its rects, LayoutElements, names, words and hit areas. Sizes are stage px times <see cref="K"/>, so the type
    /// reads at the universe sheets' size on any canvas scaler (the duel's portrait 1080x2340 / .65, the cut-in's 1920x1080).
    /// </summary>
    public static class DuelCosmos
    {
        /// <summary>The plate a chip / fab / close wears (CosmosPaint.Cell and FacePaint find the same child).</summary>
        public const string ChipPlate = "Plate";

        /// <summary>The plate a panel / banner / toast wears (DualMenuPresenter.BuildCosmosFrame's name).</summary>
        public const string SlatePlate = "CosmosSlate";

        static readonly Vector2 PortStage = new(1080f, 2340f);
        static readonly Color Dead = new(.62f, .6f, .56f, 1f);

        /// <summary>The universe menu is the one the game shows (neither kill switch is set).</summary>
        public static bool On => CosmosPaint.UniverseOn;

        /// <summary>True when <paramref name="t"/> sits under a Cosmos marker and the universe is up (the shared painters'
        /// own test).</summary>
        public static bool Over(Transform t) => CosmosPaint.On(t);

        /// <summary>Q9d: marks <paramref name="root"/> (a canvas, a sheet's root) as a cosmos host with its own sky, as
        /// ZoneModePrompt marks its canvas: DualMenuPresenter.BuildFrame then builds the cosmos slate (SlateSky, crest, BACK)
        /// and HubChrome's painters (Capsule, QuietFill, PaintPlate, OverlayDim, HeaderBar, CloseChip) paint the cosmos look
        /// for everything under it. A nearer marker (e.g. a body marked Overlay) still wins for its subtree. Null when the
        /// universe is off (nothing is marked).</summary>
        public static SanctuaryChrome Mark(Component root) => root == null ? null : Mark(root.gameObject);

        public static SanctuaryChrome Mark(GameObject root)
        {
            if (!On || root == null) return null;
            return SanctuaryChrome.Mark(root, true, SanctuaryHost.Cosmos, ownSky: true);
        }

        /// <summary>MenuCommandButton.Kind to the plate it wears (Gold, Danger; everything else glass).</summary>
        public static CosmosPlate.Style StyleOf(MenuCommandButton.Kind kind) => kind switch
        {
            MenuCommandButton.Kind.Gold => CosmosPlate.Style.Gold,
            MenuCommandButton.Kind.Danger => CosmosPlate.Style.Danger,
            _ => CosmosPlate.Style.Glass
        };

        // ------------------------------------------------------------------ scale

        /// <summary>Canvas units per stage px under <paramref name="t"/> (SheetDraw.CanvasK; a canvas made this frame that is
        /// not laid out yet is sized from its scaler and the screen).</summary>
        public static float K(Transform t)
        {
            var s = CanvasSize(t);
            if (s.x < 2f || s.y < 2f) return SheetDraw.CanvasK(t);
            var stage = s.x >= s.y ? MenuAspect.LandStage : PortStage;
            return Mathf.Max(.05f, Mathf.Min(s.x / stage.x, s.y / stage.y));
        }

        /// <summary>True when <paramref name="t"/>'s canvas is portrait (the <c>port</c> CosmosPaint's sizes take).</summary>
        public static bool Port(Transform t)
        {
            var s = CanvasSize(t);
            return s.x >= 2f && s.y >= 2f ? s.y > s.x : CosmosPaint.PortOf(t);
        }

        /// <summary>The root canvas's size in canvas units; zero when there is none.</summary>
        static Vector2 CanvasSize(Transform t)
        {
            if (t == null) return Vector2.zero;
            var cv = t.GetComponentInParent<Canvas>();
            var root = cv != null ? cv.rootCanvas : null;
            if (root == null) return Vector2.zero;
            var rt = root.transform as RectTransform;
            if (rt != null && (rt.rect.width > 128f || rt.rect.height > 128f)) return rt.rect.size;
            // Q9d: not laid out yet (a new RectTransform reads 100 x 100): the screen over the scaler's factor
            float sw = Screen.width, sh = Screen.height;
            if (sw < 2f || sh < 2f) return rt != null ? rt.rect.size : Vector2.zero;
            var f = 1f;
            if (root.TryGetComponent(out CanvasScaler sc))
            {
                if (sc.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                {
                    var r = sc.referenceResolution;
                    if (r.x > 0f && r.y > 0f)
                        f = sc.screenMatchMode switch
                        {
                            CanvasScaler.ScreenMatchMode.Expand => Mathf.Min(sw / r.x, sh / r.y),
                            CanvasScaler.ScreenMatchMode.Shrink => Mathf.Max(sw / r.x, sh / r.y),
                            _ => Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(sw / r.x, 2f), Mathf.Log(sh / r.y, 2f),
                                sc.matchWidthOrHeight))
                        };
                }
                else if (sc.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize) f = sc.scaleFactor;
            }

            f = Mathf.Max(.01f, f);
            return new Vector2(sw / f, sh / f);
        }

        // ------------------------------------------------------------------ chips

        /// <summary>
        /// Q9d: an existing button as a cosmos chip, as the universe sheets' capsules: its own face goes clear and stays the
        /// hit area (alpha 0, sprite kept: the smoke test's alpha guards on SYS / MAP pass), a CosmosPlate child "Plate"
        /// (Glass / Gold / Danger, chamfer 12 stage px, ignored by layout, no raycast) draws the look, the label wears the
        /// anime lettering (Gold: ink bands on a cream keyline; Danger: carnelian bands; Glass: flat cream) and the plate
        /// lights under the pointer (CosmosPlateHover). The rect, the LayoutElement and the words stay; the case stays unless
        /// <paramref name="upper"/>. <paramref name="size"/> is stage px; 0 sizes the words to the chip's height (48 %,
        /// at most the universe capsule size) and refits them when the chip is laid out or its words change. Re-calls
        /// restyle the same plate. Returns the plate (null when the universe is off).
        /// </summary>
        public static CosmosPlate Chip(Button b, CosmosPlate.Style kind = CosmosPlate.Style.Glass, int size = 0,
            bool lit = false, bool upper = false, Text label = null)
        {
            if (!On || b == null) return null;
            var t = b.transform;
            var k = K(t);
            var p = PlateOf(t, ChipPlate);
            if (p == null) p = NewPlate(t, ChipPlate, false);
            p.Look = kind;
            p.Chamfer = 12f * k;
            p.RimPx = Mathf.Max(1.5f, 2f * k);
            p.RimOnly = false;
            p.color = PlateAlpha(b.interactable);
            p.SetVerticesDirty();
            ClearFaces(b);
            HideDecor(t, true);
            var text = label != null ? label : LabelOf(b);
            if (text != null) Letter(text, kind, size, k, Port(t), upper, b.interactable, (RectTransform)t);
            // a capsule's blurb in the caption face, as CosmosPaint.Capsule letters it (ink on gold)
            var blurb = t.Find("Blurb");
            if (blurb != null && blurb.TryGetComponent(out Text bt) && bt != text)
            {
                Unletter(bt);
                AnimeType.Sub(bt, Mathf.Max(8, Mathf.RoundToInt(CosmosPaint.CaptionSize(Port(t)) * k)));
                if (kind == CosmosPlate.Style.Gold) bt.color = new Color(.16f, .07f, .02f, 1f);
            }

            Hover(b, p, lit);
            SanctuaryPainted.Tag(b, "DuelChip");
            return p;
        }

        /// <summary>
        /// Q9d: a chip's state on refresh, in place of tinting its face (StylePhaseBtn's img.color, SetBtn): the plate at
        /// full or .55 alpha, the words cream or the dead grey (banded words dim to .7), the face re-cleared (a caller that
        /// re-tinted it is undone) and the rest light. No-op on a button Chip never dressed.
        /// </summary>
        public static void ChipState(Button b, bool live, bool lit = false)
        {
            if (!On || b == null) return;
            var p = PlateOf(b.transform, ChipPlate);
            if (p == null) return;
            p.color = PlateAlpha(live);
            ClearFaces(b);
            var t = LabelOf(b);
            if (t != null)
            {
                if (t.TryGetComponent(out BandFaceEffect _)) t.color = new Color(1f, 1f, 1f, live ? 1f : .7f);
                else t.color = live ? AnimeType.Cream : Dead;
            }

            if (b.TryGetComponent(out CosmosPlateHover h)) h.Rest(lit);
            else p.Lit = lit;
        }

        /// <summary>Q9d: a small round fab (the companion's SYS / MAP) as a cosmos octagon: Chip's plate kept square in the
        /// middle of the rect (as the orb sprite was, preserveAspect) with its corners cut to an octagon; the icon child stays
        /// as it is (its pixels untinted, as the map dock's orbs).</summary>
        public static CosmosPlate Fab(Button b, CosmosPlate.Style kind = CosmosPlate.Style.Glass, bool lit = false)
        {
            var p = Chip(b, kind, lit: lit);
            if (p == null) return null;
            p.Chamfer = 1000f;   // CosmosPlate cuts at most 30 % of the short side: an octagon
            Square(p);
            return p;
        }

        /// <summary>Q9d: a close chip as the cosmos sheets' header close (HubChrome.CloseChip under cosmos): a square gold plate
        /// with an ink "X" (the ✕ / × glyph becomes the X the universe close wears: the display face has no ✕).</summary>
        public static CosmosPlate Close(Button b)
        {
            if (!On || b == null) return null;
            var t = LabelOf(b);
            if (t != null)
            {
                var s = (t.text ?? "").Trim();
                if (s == "✕" || s == "✖" || s == "×" || s == "x") t.text = "X";
            }

            var p = Chip(b, CosmosPlate.Style.Gold, label: t);
            if (p == null) return null;
            p.Chamfer = 10f * K(b.transform);
            Square(p);
            return p;
        }

        /// <summary>Q9e: the universe popup's corner close (the ARTIFACTS inspect's InspectClose, the sheets' header X): a
        /// <see cref="Close"/> 56 stage px square, 12 px in from its slate's top-right corner (clear of a 22 px chamfer and its
        /// rim), its X centred. The duel popups (inspect, the GY / hand / banished browsers) all close here. A re-call (each
        /// show) places it again and keeps its dress.</summary>
        public static CosmosPlate CloseCorner(Button b)
        {
            if (!On || b == null) return null;
            var k = K(b.transform);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
            rt.sizeDelta = Vector2.one * (56f * k);
            rt.anchoredPosition = new Vector2(-12f * k, -12f * k);
            var dressed = PlateOf(b.transform, ChipPlate);
            if (dressed != null) return dressed;
            var t = LabelOf(b);
            if (t != null)
            {
                UiTheme.Stretch(t.rectTransform);
                t.alignment = TextAnchor.MiddleCenter;
            }

            return Close(b);
        }

        // ------------------------------------------------------------------ slates

        /// <summary>
        /// Q9d: a duel panel (the inspect sheet, a browser, the drop chooser, a confirm) as a cosmos slate: its own face goes
        /// clear and stays the tap blocker (alpha 0, sprite kept), the old dress hides (Solid Vision slate shader, L-ticks,
        /// filament, Umbrax wash, hieroglyph ring, the holo scan sweep; a direct "Frame" child goes clear, its sprite kept for
        /// the smoke test), and a CosmosPlate child "CosmosSlate" draws the glass with its gold rim (<paramref name="chamfer"/>
        /// stage px). <paramref name="dim"/> takes the universe's dim (CosmosPaint.Dim, or <paramref name="dimAlpha"/> when
        /// given). <paramref name="sky"/> adds the slate's own window of the universe (CosmosPaint.SlateSky), with the
        /// Millennium crest when <paramref name="crest"/>. Q9e: <paramref name="opaque"/> draws the glass at full (a modal
        /// popup: nothing behind reads through its words). Re-calls restyle the same plate. Returns the plate.
        /// </summary>
        public static CosmosPlate Panel(Image panel, float chamfer = 22f, Image dim = null, bool sky = false,
            bool crest = false, float dimAlpha = -1f, bool opaque = false)
        {
            if (!On || panel == null) return null;
            return Slate(panel.rectTransform, panel, chamfer, CosmosPlate.Style.Glass, dim, sky, crest, dimAlpha, "DuelPanel",
                opaque);
        }

        /// <summary>Panel on a bare RectTransform (no Image): the plate itself blocks taps, as the cosmos sheet's slate does.
        /// A RectTransform with an Image goes through the Image overload.</summary>
        public static CosmosPlate Panel(RectTransform panel, float chamfer = 22f, Image dim = null, bool sky = false,
            bool crest = false, float dimAlpha = -1f, bool opaque = false)
        {
            if (!On || panel == null) return null;
            if (panel.TryGetComponent(out Image img)) return Panel(img, chamfer, dim, sky, crest, dimAlpha, opaque);
            return Slate(panel, null, chamfer, CosmosPlate.Style.Glass, dim, sky, crest, dimAlpha, "DuelPanel", opaque);
        }

        // ------------------------------------------------------------------ the board island

        /// <summary>Q9e: the board island's edges on screen (ArOppFieldGlance: a world canvas at a fixed offset from the eye, so
        /// its place is a fixed share of the screen's height at any width), measured in the q9d captures (y from the top):
        /// landscape its top at 695 of 1080, portrait its bottom at 667 of 2340. As shares of the height from the bottom.</summary>
        const float BoardTopLand = (1080f - 695f) / 1080f, BoardBottomPort = (2340f - 667f) / 2340f;

        /// <summary>Q9e: the bottom of the HUD's status line (DuelFloatingHud "Status", anchored 0.848 to 0.898).</summary>
        const float StatusBottom = .848f;

        /// <summary>
        /// Q9e: a duel popup's panel (the inspect sheet, the browsers) clear of the board island, so the island's name and LP
        /// never sit under its rim or its words: landscape it spans from the island's top to the HUD's status line, portrait
        /// from <paramref name="portY0"/> (a share of the height) to the island's bottom; 16 stage px clear of each. The x
        /// anchors stay. Call it on every show (the canvas may have turned since the build). No-op while the universe is off.
        /// </summary>
        public static void ClearOfBoard(RectTransform panel, float portY0)
        {
            if (!On || panel == null) return;
            var gap = 16f * K(panel);
            float y0, y1, o0, o1 = gap;
            if (Port(panel))
            {
                y0 = portY0;
                y1 = BoardBottomPort;
                o0 = 0f;
                // the HUD's status toast hangs 16 px under the board there (DuelFloatingHud.LayoutToast: at most two caption
                // lines, at least 3 caption sizes tall, 9 px pads): the popup starts under it, so a countdown stays readable
                o1 = gap + (Mathf.Max(3f, 2.5f) * CosmosPaint.CaptionSize(true) + 18f + 16f) * K(panel);
            }
            else
            {
                y0 = BoardTopLand;
                y1 = StatusBottom;
                o0 = gap;
            }

            panel.anchorMin = new Vector2(panel.anchorMin.x, y0);
            panel.anchorMax = new Vector2(panel.anchorMax.x, y1);
            panel.offsetMin = new Vector2(panel.offsetMin.x, o0);
            panel.offsetMax = new Vector2(panel.offsetMax.x, -o1);
        }

        /// <summary>Q9d: a full-screen backdrop (a popup's "Dim") as the universe's light dim (CosmosPaint.Dim: the field stays
        /// visible); <paramref name="alpha"/> (0..1) overrides its alpha. Its Button and raycast stay.</summary>
        public static void Dim(Image dim, float alpha = -1f)
        {
            if (!On || dim == null) return;
            CosmosPaint.Dim(dim);
            if (alpha >= 0f)
            {
                var c = dim.color;
                dim.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
            }
        }

        /// <summary>
        /// Q9d: a strip with a title (a phase / activation banner, the cut-in band, a VS sting, a beat stamp) as a cosmos
        /// strip: the plate (<paramref name="look"/>, chamfer 14 stage px) under <paramref name="band"/>, its face clear, the
        /// title in the anime display lettering (<see cref="Title"/> at <paramref name="titleScale"/> of the sheet header, in
        /// the plate's tone) and the sub-line in the caption face. Other children (a live shot, an accent edge) stay.
        /// </summary>
        public static CosmosPlate Banner(RectTransform band, Text title = null, Text sub = null,
            CosmosPlate.Style look = CosmosPlate.Style.Glass, float titleScale = 1f, bool upper = false)
        {
            if (!On || band == null) return null;
            band.TryGetComponent(out Image face);
            var p = Slate(band, face, 14f, look, null, false, false, -1f, "DuelBanner");
            if (title != null) Title(title, titleScale, look, upper);
            if (sub != null) Sub(sub);
            return p;
        }

        /// <summary>
        /// Q9d: a one-line notice (the HUD status toast, a drag hint, a pre-duel beat) as the universe sheets' status line: a
        /// glass strip (chamfer 8 stage px) under <paramref name="strip"/> (an Image: its face goes clear; or a bare
        /// RectTransform), the words in the caption face at the sheets' caption size × <paramref name="scale"/>, cream or warm
        /// gold, wrapping. The rect, the alignment and a CanvasGroup's fade stay.
        /// </summary>
        public static CosmosPlate Toast(Component strip, Text line, bool warm = false, float scale = 1f)
        {
            if (!On || strip == null) return null;
            var rt = strip.transform as RectTransform;
            if (rt == null) return null;
            rt.TryGetComponent(out Image face);
            var p = Slate(rt, face, 8f, CosmosPlate.Style.Glass, null, false, false, -1f, "DuelToast");
            if (line != null)
            {
                Unletter(line);
                // Q9e: with real figures ("Main 1", "LP 0"): the caption face's 1 and 0 read as I and O
                AnimeType.Sub(line, Mathf.Max(8, Mathf.RoundToInt(CosmosPaint.CaptionSize(Port(line.transform)) *
                                                             K(line.transform) * Mathf.Max(.1f, scale))), figures: true);
                if (warm) line.color = AnimeType.WarmGold;
                line.resizeTextForBestFit = false;
                line.horizontalOverflow = HorizontalWrapMode.Wrap;
                SanctuaryPainted.Tag(line, "DuelToastLine");
            }

            return p;
        }

        /// <summary>
        /// Q9d: a cosmos slate's puzzle crest (SlateSky's "EyeCrest") is live only while its sheet shows. The assembled puzzle's
        /// camera draws whenever any medallion exists (AssembledPuzzle.LateUpdate: none on screen in an AR duel, the camera
        /// stops), so a hidden sheet gives its medallion back and keeps the gold disc; showing the sheet puts it back.
        /// </summary>
        public static void CrestLive(Transform host, bool live)
        {
            if (!On || host == null) return;
            var crest = host.Find("EyeCrest");
            if (crest == null || !crest.TryGetComponent(out Image disc)) return;
            var medal = crest.Find("PuzzleMedallion");
            if (live)
            {
                if (medal == null && AssembledPuzzle.Medallion(crest, "PuzzleMedallion", 0.08f) != null)
                    disc.color = new Color(0.83f, 0.68f, 0.34f, 0.4f);   // SlateSky's disc under a medallion
            }
            else if (medal != null)
            {
                medal.gameObject.SetActive(false);
                if (Application.isPlaying) Object.Destroy(medal.gameObject);
                else Object.DestroyImmediate(medal.gameObject);
                disc.color = new Color(0.83f, 0.68f, 0.34f, 0.92f);   // SlateSky's disc alone
            }
        }

        // ------------------------------------------------------------------ lettering

        /// <summary>
        /// Q9d: a title in the universe header's lettering: the display face at the sheet header size (CosmosPaint.HeadSize,
        /// 58 / 74 stage px) × <paramref name="scale"/>, with the tone of the plate it stands on (Glass: the header's cream to
        /// warm gold; Gold: ink bands on a cream keyline; Danger: carnelian), fitted to its rect's width and refitted when its
        /// words change. Keeps the words (the case too unless <paramref name="upper"/>), rect and alignment.
        /// </summary>
        public static Text Title(Text t, float scale = 1f, CosmosPlate.Style tone = CosmosPlate.Style.Glass,
            bool upper = false)
        {
            if (!On || t == null) return null;
            var k = K(t.transform);
            var size = Mathf.Max(8, Mathf.RoundToInt(CosmosPaint.HeadSize(Port(t.transform)) * k * Mathf.Max(.1f, scale)));
            var key = Mathf.Max(1f, 2.6f * k * Mathf.Clamp(scale, .4f, 2f));
            var track = 2f * k * Mathf.Clamp(scale, .4f, 2f);
            DuelTextFit.Pause(t);
            PrepareSpacing(t);
            t.resizeTextForBestFit = false;
            var align = t.alignment;
            switch (tone)
            {
                case CosmosPlate.Style.Gold:
                    AnimeType.Title(t, size, key * .55f, CosmosPaint.InkBands, tracking: track, keyline: AnimeType.Cream,
                        upper: upper);
                    break;
                case CosmosPlate.Style.Danger:
                    AnimeType.Title(t, size, key * .75f, CosmosPaint.CarnelianBands, tracking: track, upper: upper);
                    break;
                default:
                    AnimeType.Title(t, size, key, tracking: track, upper: upper);
                    break;
            }

            t.alignment = align;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            DuelTextFit.Attach(t, size, Mathf.Max(8, Mathf.RoundToInt(size * .4f)), tracking: track);
            SanctuaryPainted.Tag(t, "DuelTitle");
            return t;
        }

        /// <summary>Q9d: a sub-line in the universe header's caption face (CosmosPaint.HeadSub, 22 / 30 stage px) ×
        /// <paramref name="scale"/>, cream (warm gold when <paramref name="warm"/>). Keeps the words, rect, alignment and
        /// overflow. For body copy use CosmosPaint.BodyText, for a one-line caption CosmosPaint.Caption.</summary>
        public static Text Sub(Text t, float scale = 1f, bool warm = false, bool figures = true)
        {
            if (!On || t == null) return null;
            Unletter(t);
            var size = Mathf.Max(8, Mathf.RoundToInt(CosmosPaint.HeadSub(Port(t.transform)) * K(t.transform) *
                                                     Mathf.Max(.1f, scale)));
            // Q9e: with real figures: the duel's sub-lines carry LP, counts and stats ("LP 0", "GY 0", "ATK 1200"), and the
            // caption face's own 1 and 0 read as I and O
            AnimeType.Sub(t, size, figures);   // body copy (card text, a hint, a confirm's body) passes figures: false
            if (warm) t.color = AnimeType.WarmGold;
            t.resizeTextForBestFit = false;
            SanctuaryPainted.Tag(t, "DuelSub");
            return t;
        }

        /// <summary>Q9d: a new Text (stretched over <paramref name="parent"/>, no raycast) for a line a cosmos banner or slate
        /// adds; dress it with <see cref="Title"/> or <see cref="Sub"/>. Works with the universe off too (a plain line).</summary>
        public static Text NewText(Transform parent, string name, string text, TextAnchor align = TextAnchor.MiddleCenter)
        {
            if (parent == null) return null;
            var t = new GameObject(string.IsNullOrEmpty(name) ? "Text" : name, typeof(RectTransform), typeof(Text))
                .GetComponent<Text>();
            t.transform.SetParent(parent, false);
            UiTheme.Stretch(t.rectTransform);
            t.font = AnimeType.Caption(out _);
            if (t.font == null) t.font = UiFoundation.BuiltinFont();
            t.text = text ?? "";
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        // ------------------------------------------------------------------ internals

        static Color PlateAlpha(bool live) => new(1f, 1f, 1f, live ? 1f : .55f);

        static CosmosPlate Slate(RectTransform host, Image face, float chamfer, CosmosPlate.Style look, Image dim,
            bool sky, bool crest, float dimAlpha, string tag, bool opaque = false)
        {
            var k = K(host);
            if (face != null) ClearFace(face);
            HideDecor(host, false);
            var frame = host.Find("Frame");
            if (frame != null && frame.TryGetComponent(out Image fi)) ClearFace(fi);
            var p = PlateOf(host, SlatePlate);
            if (p == null) p = NewPlate(host, SlatePlate, face == null);
            p.Look = look;
            p.Chamfer = chamfer * k;
            p.RimPx = Mathf.Max(1.5f, 2.2f * k);
            p.RimOnly = false;
            // Q9e: opaque as the ARTIFACTS popup (ArtifactBoxScreen, Q9a2): CosmosPlate scales its fills (GlassFill .86,
            // GlassFillLow .9) by its colour's alpha and the vertex colours clamp at 1, so this alpha draws them at full
            p.color = opaque ? new Color(1f, 1f, 1f, 1f / CosmosPaint.GlassFill.a) : Color.white;
            p.SetVerticesDirty();
            if (sky && host.Find("SlateSky") == null)
                CosmosPaint.SlateSky(host, p.transform, k, Port(host), (p.Chamfer + 2f * p.RimPx) * .5f + 3f * k, crest);
            if (dim != null) Dim(dim, dimAlpha);
            SanctuaryPainted.Tag(p, tag);
            return p;
        }

        /// <summary>A direct child <paramref name="name"/> carrying a CosmosPlate, or null.</summary>
        static CosmosPlate PlateOf(Transform t, string name)
        {
            if (t == null) return null;
            for (var i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.name == name && c.TryGetComponent(out CosmosPlate p)) return p;
            }

            return null;
        }

        static CosmosPlate NewPlate(Transform host, string name, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate),
                typeof(LayoutElement));
            go.transform.SetParent(host, false);
            go.transform.SetAsFirstSibling();
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            UiTheme.Stretch(go.GetComponent<RectTransform>());
            var p = go.GetComponent<CosmosPlate>();
            p.raycastTarget = raycast;
            return p;
        }

        /// <summary>Keeps a chip's plate square in the middle of its rect (a fab / close drawn as the orb sprite was).</summary>
        static void Square(CosmosPlate p)
        {
            if (p == null) return;
            if (!p.TryGetComponent(out AspectRatioFitter f)) f = p.gameObject.AddComponent<AspectRatioFitter>();
            f.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            f.aspectRatio = 1f;
        }

        /// <summary>The button's words: its "Title" child, else its first Text (inactive ones included).</summary>
        static Text LabelOf(Button b)
        {
            if (b == null) return null;
            var title = b.transform.Find("Title");
            if (title != null && title.TryGetComponent(out Text tt)) return tt;
            foreach (var t in b.GetComponentsInChildren<Text>(true))
                if (t != null)
                    return t;
            return null;
        }

        /// <summary>The button's own Image and its target graphic go clear (the hit area stays).</summary>
        static void ClearFaces(Button b)
        {
            if (b == null) return;
            if (b.TryGetComponent(out Image own)) ClearFace(own);
            if (b.targetGraphic is Image tg && tg != own) ClearFace(tg);
        }

        /// <summary>A face a cosmos plate stands in for: clear (sprite and raycast kept), no slate shader, no outline / shadow.</summary>
        static void ClearFace(Graphic face)
        {
            if (face == null) return;
            if (face.TryGetComponent(out SolidVisionSlate slate))
            {
                slate.enabled = false;
                face.material = null;
            }

            foreach (var fx in face.GetComponents<Shadow>())
                if (fx != null)
                    fx.enabled = false;
            var c = face.color;
            face.color = new Color(c.r, c.g, c.b, 0f);
        }

        static readonly string[] DecorNames =
        {
            "TickTL_H", "TickTL_V", "TickTR_H", "TickTR_V", "TickBL_H", "TickBL_V", "TickBR_H", "TickBR_V",
            "FilamentT", "FilamentB", "FilamentL", "FilamentR", "RiftWash", "HoloScan", "ChromeSheen", "Rail", "Glyph",
            "LabelScrim"
        };

        /// <summary>A button's carved dress (MenuCommandButton's rail and hieroglyph).</summary>
        static readonly string[] ChipDecorNames = { "Rail", "Glyph" };

        /// <summary>The old dress under a host (L-ticks, filament, Umbrax wash, holo scan / sheen, label scrim, a hieroglyph
        /// ring; on a chip also the rail and glyph) hides; a MenuHoloPulse stops sweeping (its breathe / press stay). A panel's
        /// own "Glyph" / "Rail" are its content (the response tray's warning icon), so they stay.</summary>
        static void HideDecor(Transform t, bool chip)
        {
            if (t == null) return;
            foreach (var n in DecorNames)
            {
                if (!chip && System.Array.IndexOf(ChipDecorNames, n) >= 0) continue;
                var c = t.Find(n);
                if (c != null) c.gameObject.SetActive(false);
            }

            for (var i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.TryGetComponent(out HieroglyphBorder _)) c.gameObject.SetActive(false);
            }

            if (t.TryGetComponent(out MenuHoloPulse pulse))
            {
                pulse.Scan = false;
                pulse.Sheen = false;
                pulse.PulseFilament = false;
            }
        }

        static void Hover(Button b, CosmosPlate p, bool lit)
        {
            if (!b.TryGetComponent(out CosmosPlateHover hover)) hover = b.gameObject.AddComponent<CosmosPlateHover>();
            hover.Plate = p;
            hover.Rest(lit);
        }

        /// <summary>A chip's words in the plate's lettering, sized by stage px or by the chip's height.</summary>
        static void Letter(Text t, CosmosPlate.Style kind, int size, float k, bool port, bool upper, bool live,
            RectTransform box)
        {
            var cap = Mathf.Max(10, Mathf.RoundToInt(CosmosPaint.CapsuleSize(port) * k));
            var auto = size <= 0;
            var px = auto ? cap : Mathf.Max(8, Mathf.RoundToInt(size * k));
            var key = Mathf.Max(1f, px * (kind == CosmosPlate.Style.Gold ? .047f : .067f));
            var track = px * .04f;
            DuelTextFit.Pause(t);
            PrepareSpacing(t);
            t.resizeTextForBestFit = false;
            var align = t.alignment;
            switch (kind)
            {
                case CosmosPlate.Style.Gold:
                    AnimeType.Title(t, px, key, CosmosPaint.InkBands, tracking: track, keyline: AnimeType.Cream, upper: upper);
                    break;
                case CosmosPlate.Style.Danger:
                    AnimeType.Title(t, px, key, CosmosPaint.CarnelianBands, tracking: track, upper: upper);
                    break;
                default:
                    // flat cream (no bands), so a caller's live / dead colour still shows (CosmosPaint.Capsule's rows)
                    AnimeType.Title(t, px, key, tracking: track, upper: upper, noBands: true);
                    t.color = live ? AnimeType.Cream : Dead;
                    break;
            }

            t.alignment = align;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (t.TryGetComponent(out AnimeFit af))
            {
                af.enabled = false;   // one fitter per Text
                Object.Destroy(af);
            }

            DuelTextFit.Attach(t, px, Mathf.Max(8, Mathf.RoundToInt(px * .6f)), auto ? .48f : 0f, auto ? box : null, track);
        }

        /// <summary>The letter spacing must run before the bands, slant, keyline and drop (they copy the glyph quads): a Text
        /// without one loses those effects first and gets the spacing; AnimeType.Title puts them back after it.</summary>
        static void PrepareSpacing(Text t)
        {
            if (t.TryGetComponent(out LetterSpacingEffect _)) return;
            foreach (var e in t.GetComponents<BaseMeshEffect>())
                if (e is BandFaceEffect || e is AnimeSlant || e is InkKeyline)
                    Object.DestroyImmediate(e);
            TextFx.Spacing(t, 0f);
        }

        /// <summary>An earlier display face's bands and slant go (the caption face is flat and upright).</summary>
        static void Unletter(Text t)
        {
            foreach (var e in t.GetComponents<BaseMeshEffect>())
                if (e is BandFaceEffect || e is AnimeSlant)
                    Object.DestroyImmediate(e);
            if (t.TryGetComponent(out DuelTextFit fit)) Object.DestroyImmediate(fit);
        }
    }

    /// <summary>
    /// Q9d: keeps a duel Text at its size as its rect is laid out and as its words change (the drop chooser and the phase
    /// chips get their words after they are built): from <see cref="BaseSize"/>, or from <see cref="HeightShare"/> of
    /// <see cref="Box"/>'s height (a chip's words), down to <see cref="MinSize"/> to fit the rect's width, its letter spacing
    /// scaled with it.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Text))]
    public sealed class DuelTextFit : UIBehaviour
    {
        public int BaseSize = 30, MinSize = 10;
        public float HeightShare;
        public float Tracking;
        public RectTransform Box;
        Text _t;
        bool _busy, _hooked;
        string _text;
        float _w = -1f, _h = -1f;

        /// <summary><paramref name="tracking"/>: the letter spacing at <paramref name="baseSize"/> (null: the Text's current
        /// spacing, read before a new fitter's first fit).</summary>
        public static DuelTextFit Attach(Text t, int baseSize, int minSize, float heightShare = 0f, RectTransform box = null,
            float? tracking = null)
        {
            if (t == null) return null;
            var track = tracking ?? (t.TryGetComponent(out LetterSpacingEffect ls) ? ls.Spacing : 0f);
            if (!t.TryGetComponent(out DuelTextFit f)) f = t.gameObject.AddComponent<DuelTextFit>();
            f._t = t;
            f.BaseSize = Mathf.Max(1, baseSize);
            f.MinSize = Mathf.Clamp(minSize, 1, f.BaseSize);
            f.HeightShare = Mathf.Max(0f, heightShare);
            f.Box = box;
            f.Tracking = track;
            f.enabled = true;   // a restyle switched it off (Pause)
            f.Hook();
            f.Refit();
            return f;
        }

        /// <summary>Off while a painter restyles the Text (its size and words change), so it never fits mid-restyle;
        /// Attach switches it back on.</summary>
        public static void Pause(Text t)
        {
            if (t != null && t.TryGetComponent(out DuelTextFit f)) f.enabled = false;
        }

        /// <summary>Fit again now (after the caller changed the rect by hand).</summary>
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

        void OnDirty()
        {
            if (_busy || _t == null || _t.text == _text) return;
            Fit(true);
        }

        void Fit(bool force)
        {
            if (_busy) return;
            if (_t == null) _t = GetComponent<Text>();
            if (_t == null) return;
            var w = _t.rectTransform.rect.width;
            var box = Box != null ? Box : _t.rectTransform;
            var h = box.rect.height;
            if (!force && Mathf.Abs(w - _w) < .5f && Mathf.Abs(h - _h) < .5f) return;
            _busy = true;
            try
            {
                _w = w;
                _h = h;
                _text = _t.text;
                var size = BaseSize;
                if (HeightShare > 0f && h > 1f) size = Mathf.Clamp(Mathf.RoundToInt(h * HeightShare), MinSize, BaseSize);
                _t.resizeTextForBestFit = false;
                _t.fontSize = size;
                if (_t.TryGetComponent(out LetterSpacingEffect ls)) ls.Spacing = Tracking * size / Mathf.Max(1f, BaseSize);
                if (w > 1f) TextFx.FitWidth(_t, w, MinSize);
            }
            finally
            {
                _busy = false;
            }
        }
    }
}
