using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Core;
using WRLDZ.Data;
using WRLDZ.Presentation;
using WRLDZ.UI.MenuV6;
using WRLDZ.UI.Shell;

namespace WRLDZ.UI
{
    /// <summary>
    /// Phone companion during AR duels / Zone Mode AR:
    /// profile + non-duel systems (decks, backpack, tome, artifacts, settings).
    /// Card play stays on the AR field / Spirit Dueler disk — not this screen.
    /// </summary>
    public static class ArCompanionPhoneHud
    {
        public sealed class Host
        {
            public RectTransform Root;
            public RectTransform ModalHost;
            public Text StatusLine;
            public Text YouLp;
            public Text OppLp;
            public Text PhaseLabel;
            public Action RefreshProfile;
        }

        public static Host Build(Transform parent, Action onLeaveDuel, Action onOpenReview = null)
        {
            FreeUiKit.EnsureLoaded();
            var root = new GameObject("ArCompanionPhone", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            FloatingPanel.Stretch(root);
            // Q9d (owner 2026-11-10: "Be sure to include preduel and duel UI"): under the universe the companion is a cosmos
            // host with its own sky (the ZoneModePrompt pattern), so its sheet is the map's cosmos slate and its tiles cosmos
            // capsules; without lenses (no phone AR, owner 2026-11-02) its sheets open as phone sheets, as ArHoloHubMenu's
            var cosmos = DuelCosmos.On;
            if (cosmos) DuelCosmos.Mark(root);
            var pres = cosmos && !ArPresentationTarget.IsWearable ? UiPresentation.NonArPortrait : UiPresentation.ArDiskHolo;
            var framePres = pres == UiPresentation.NonArPortrait ? UiPresentation.NonArPortrait : (UiPresentation?)null;

            // Combat LP / phase / status live on DuelFloatingHud — this sheet is systems only.
            Text youLp = null;
            Text phase = null;
            Text oppLp = null;
            Text status = null;

            // Modal host first so close/toggle can clear nested menus.
            var modal = new GameObject("ModalHost", typeof(RectTransform)).GetComponent<RectTransform>();
            modal.SetParent(root, false);
            FloatingPanel.Stretch(modal);
            if (pres == UiPresentation.NonArPortrait)
                SanctuaryChrome.Mark(modal.gameObject, true, SanctuaryHost.Cosmos, ownSky: true);   // Q9d

            void ClearModal()
            {
                FloatingPanel.DestroyChildrenNow(modal);
            }

            DualMenuPresenter.Frame frame = default;
            Transform dim = null;
            // Q9f: under the universe the opponent board HUD hides while the sheet is open (its islands ran under the sheet's
            // right rim: "AIN PHASE 1", the M1 pip cut, field slots under the corner) and shows again when it closes or the
            // companion goes
            var boardCover = cosmos ? root.gameObject.AddComponent<ArCompanionBoardCover>() : null;
            void ShowSheet(bool open)
            {
                if (frame.Root != null) frame.Root.gameObject.SetActive(open);
                if (dim != null) dim.gameObject.SetActive(open);
                if (boardCover != null) boardCover.Set(open && frame.Root != null);
                if (!open) ClearModal();
            }

            // ── Profile / systems sheet — starts HIDDEN (toggle with Systems) ──
            frame = DualMenuPresenter.BuildFrame(
                root, "PROFILE", "AR companion · systems", () => ShowSheet(false), framePres);
            var sheet = frame.BodyHost;
            // Q9d: on the cosmos slate the body stays a cosmos host (a painted marker, as the smoke test asks); the Overlay
            // re-mark would turn its tiles back into Stone chips. Any other frame (lenses, a fallback) keeps today's mark.
            var cosmosSheet = cosmos && sheet != null && DuelCosmos.Over(sheet);
            if (cosmosSheet)
            {
                DuelCosmos.Mark(sheet);
                DropCrest(frame);   // Q9f
            }
            else if (sheet != null)
                SanctuaryChrome.Mark(sheet.gameObject, true, SanctuaryHost.Overlay);
            dim = root.Find("Dim");
            ShowSheet(false);
            var port = cosmosSheet && DuelCosmos.Port(sheet);
            var k = cosmosSheet ? DuelCosmos.K(sheet) : 1f;

            var faceHost = new GameObject("Avatar", typeof(RectTransform), typeof(Image), typeof(Button));
            faceHost.transform.SetParent(sheet, false);
            FloatingPanel.Place(faceHost.GetComponent<RectTransform>(), 0.02f, 0.78f, 0.28f, 0.98f);
            var faceImg = faceHost.GetComponent<Image>();
            faceImg.sprite = DuelystUi.OrbRing() ?? DuelystUi.BtnCircle();
            faceImg.color = Color.white;
            faceImg.preserveAspect = true;
            // Q9e: on the cosmos sheet the badge-cropped figure sits inside the ring's glass disc (its calves ran ~60 px
            // below the ring and under the hint line); the legacy ring keeps it as it was
            var portrait = AvatarPortraitView.CreateFullBodyFill(
                cosmosSheet ? RingClip(faceHost.transform) : faceHost.transform, hideBackground: true, badgeCrop: true);
            if (cosmosSheet)
            {
                FaceFrame(portrait);
                CosmosRing(faceHost.GetComponent<Button>(), faceImg);
            }

            var nameT = frame.Title;
            if (nameT != null)
            {
                nameT.resizeTextForBestFit = false;
                nameT.horizontalOverflow = HorizontalWrapMode.Overflow;
                // Q9d: the header's lettering, refitted to the header when the duelist's name replaces PROFILE
                if (cosmosSheet) DuelCosmos.Title(nameT);
            }

            var subT = frame.Subtitle;
            if (subT != null && cosmosSheet)
            {
                // Q9e: "Lv100 · team · title" in figures (the caption face's 1 and 0 read as I and O: "LvIOO")
                var c = subT.color;
                AnimeType.Sub(subT, subT.fontSize, figures: true);
                subT.color = c;
            }
            if (subT != null && !cosmosSheet)   // Q9d: the cosmos header already letters its sub-line (CosmosPaint.HeaderType)
            {
                WrldzType.StyleButtonLabel(subT, 14);
                subT.color = new Color(0.90f, 0.94f, 1f, 0.96f);
                subT.alignment = TextAnchor.MiddleLeft;
                subT.resizeTextForBestFit = false;
                subT.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            var currT = FloatingPanel.Body(sheet, "Đ0 · DC0 · SE0", 14);
            FloatingPanel.Place(currT.rectTransform, 0.30f, 0.78f, 0.82f, 0.88f);
            WrldzType.StyleButtonLabel(currT, 15);
            currT.color = DuelystUi.Cyan;
            currT.alignment = TextAnchor.MiddleLeft;
            currT.resizeTextForBestFit = false;
            currT.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (cosmosSheet)
            {
                // Q9d: the wallet in the universe's caption face, warm gold (the map wallet's numerals). Q9e: in figures, as
                // the map wallet's (the caption face's own 1 and 0 read "DCIO,OOO")
                CosmosPaint.Caption(currT, port, warm: true, figures: true);
                currT.alignment = TextAnchor.MiddleLeft;
            }

            var soul = SoulBadgeView.Create(sheet);
            FloatingPanel.Place(soul.GetComponent<RectTransform>(), 0.84f, 0.78f, 0.98f, 0.98f);
            if (cosmosSheet) soul.CosmosCount(Mathf.Max(10, Mathf.RoundToInt(CosmosPaint.CaptionSize(port) * k)));   // Q9d

            var note = FloatingPanel.Body(sheet,
                "Deck, bag, and story. The duel stays on the field.",
                13);
            FloatingPanel.Grid.Full(note.rectTransform, 0.68f, 0.76f);
            WrldzType.StyleButtonLabel(note, 14);
            note.color = DuelystUi.TextMuted;
            note.alignment = TextAnchor.MiddleLeft;
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
            note.resizeTextForBestFit = false;
            if (cosmosSheet)
            {
                CosmosPaint.BodyText(note, port);   // Q9d: the cosmos sheets' body copy (cream caption face, wrapping)
                note.alignment = TextAnchor.MiddleLeft;
            }

            // Two-column systems grid
            var tileY = new[] { 0.56f, 0.44f, 0.32f, 0.20f };
            var tileI = 0;
            void Tile(string label, string blurb, Action open, bool gold = false)
            {
                var b = HubChrome.Capsule(sheet, label, () =>
                {
                    FreeUiKit.PlaySelect();
                    ClearModal();
                    // Q9d: the cosmos sub-sheet takes the same window as this slate: its host comes to the front
                    if (cosmosSheet) modal.SetAsLastSibling();
                    open?.Invoke();
                }, gold ? MenuCommandButton.Kind.Gold : MenuCommandButton.Kind.Primary,
                    blurb, centerTitle: false, titleSize: 16);
                var col = tileI % 2;
                var row = tileI / 2;
                var y1 = tileY[Mathf.Min(row, tileY.Length - 1)];
                var y0 = y1 - 0.10f;
                if (col == 0)
                    FloatingPanel.Place(b.GetComponent<RectTransform>(), 0.02f, y0, 0.48f, y1);
                else
                    FloatingPanel.Place(b.GetComponent<RectTransform>(), 0.52f, y0, 0.98f, y1);
                tileI++;
            }

            Tile("DECK", NavCopy.BlurbFor(MenuId.DeckCollection), () =>
            {
                if (status != null)
                    status.text = NavCopy.ToastFor(MenuId.DeckCollection, UiPresentation.ArDiskHolo);
                DeckCollectionScreen.Build(modal, ClearModal, pres);
            }, gold: true);

            Tile("BAG", NavCopy.BlurbFor(MenuId.Inventory), () =>
            {
                if (status != null)
                    status.text = NavCopy.ToastFor(MenuId.Inventory);
                InventoryScreen.Build(modal, ClearModal, pres, inDuel: true);
            });

            Tile("STORY", NavCopy.BlurbFor(MenuId.StorySeason), () =>
            {
                if (status != null)
                    status.text = NavCopy.ToastFor(MenuId.StorySeason, UiPresentation.ArDiskHolo);
                SystemsSheets.BuildStory(modal, ClearModal, pres, inDuel: true);
            });

            Tile(NavCopy.TitleFor(MenuId.Bazaar), NavCopy.BlurbFor(MenuId.Bazaar), () =>
            {
                if (status != null)
                    status.text = NavCopy.ToastFor(MenuId.Bazaar);
                SystemsSheets.BuildBazaar(modal, ClearModal, pres);
            });

            Tile("TOME", NavCopy.BlurbFor(MenuId.TomeRaid), () =>
            {
                if (status != null)
                    status.text = NavCopy.ToastFor(MenuId.TomeRaid);
                SystemsSheets.BuildTome(modal, ClearModal, pres);
            });

            Tile("SETTINGS", NavCopy.BlurbFor(MenuId.Settings), () =>
            {
                if (status != null)
                    status.text = NavCopy.ToastFor(MenuId.Settings);
                SettingsScreen.Build(modal, null, ClearModal);
            });

            if (onOpenReview != null)
            {
                Tile("DUEL LOG", "Read-only lines · × / hide to return", () =>
                {
                    ClearModal();
                    onOpenReview.Invoke();
                });
            }

            // Q9f: on the cosmos sheet no "←" (the display face has none: a thin fallback glyph on another baseline)
            var leaveOnSheet = HubChrome.Capsule(sheet, cosmosSheet ? "MAP / LEAVE DUEL" : "← MAP / LEAVE DUEL", () =>
            {
                FreeUiKit.PlayConfirm();
                onLeaveDuel?.Invoke();
            }, MenuCommandButton.Kind.Danger, centerTitle: true, titleSize: 16);
            FloatingPanel.Place(leaveOnSheet.GetComponent<RectTransform>(), 0.12f, 0.02f, 0.88f, 0.10f);
            if (cosmosSheet && tileI > 0)
            {
                // Q9f: the leave bar sits on the tile grid, the next cell at the tiles' columns, height and gaps: beside DUEL
                // LOG when the tiles leave a cell free (centred at 0.12-0.88 it lined up with neither column and the right
                // cell stayed empty), else a row of both columns under the grid
                var row = tileI / 2;
                var y1 = Mathf.Max(0.10f, tileY[0] - 0.12f * row);
                var x0 = tileI % 2 == 1 ? 0.52f : 0.02f;
                FloatingPanel.Place(leaveOnSheet.GetComponent<RectTransform>(), x0, y1 - 0.10f, 0.98f, y1);
            }

            // Tiny chips beside the floating action island — never over disk / holos.
            var systems = FloatingPanel.PrimaryButton(root, "SYS", () =>
            {
                FreeUiKit.PlaySelect();
                var open = frame.Root == null || !frame.Root.gameObject.activeSelf;
                ShowSheet(open);
                if (status != null)
                    status.text = open ? "Systems open · AR field behind" : "AR field · disks + holos";
            }, centerLabel: true);
            // Compact capsules, equal inset from each edge, same band as phase CTAs. Q9f: under the universe the Solid Vision
            // cyan line icons in the universe's gold (DuelUI.GoldIcon), as the shuffle fab's
            DressFab(systems, cosmos ? DuelUI.GoldIcon(ImagineAssets.IconArenaSys()) : ImagineAssets.IconArenaSys());
            FloatingPanel.Place(systems.GetComponent<RectTransform>(), 0.012f, 0.132f, 0.066f, 0.188f);

            var leaveFab = FloatingPanel.PrimaryButton(root, "MAP", () =>
            {
                FreeUiKit.PlayConfirm();
                onLeaveDuel?.Invoke();
            }, danger: true, centerLabel: true);
            DressFab(leaveFab, cosmos ? DuelUI.GoldIcon(ImagineAssets.IconCompass()) : ImagineAssets.IconCompass());
            FloatingPanel.Place(leaveFab.GetComponent<RectTransform>(), 0.934f, 0.132f, 0.988f, 0.188f);
            if (cosmos)
            {
                // Q9d: the fabs as small cosmos octagons (glass SYS, danger MAP) under their icons; the orb face stays the
                // clear hit area (MenuSmokeTest's size and alpha guards), its rect and name unchanged
                DuelCosmos.Fab(systems, CosmosPlate.Style.Glass);
                DuelCosmos.Fab(leaveFab, CosmosPlate.Style.Danger);
            }

            // Close systems when tapping… (sheet has leave; Systems toggles)

            faceHost.GetComponent<Button>().onClick.AddListener(() =>
            {
                FreeUiKit.PlaySelect();
                ClearModal();
                AvatarCustomizerUI.Ensure().OpenProfile(() => Refresh());
            });

            void Refresh()
            {
                var acc = AppSession.Ensure().Account;
                acc?.EnsureProgress();
                acc?.EnsureInventory();
                var p = acc?.progress;
                var who = acc?.displayName ?? acc?.username ?? "Duelist";
                var lvl = p?.level ?? 1;
                var team = p != null
                    ? KuribohTeamInfo.DisplayName(p.Team)
                    : "—";
                var title = acc != null ? acc.GetAvatarOrDefault()?.title : null;
                if (string.IsNullOrEmpty(title)) title = "Spirit Dueler";

                nameT.text = who;
                subT.text = $"Lv{lvl}  ·  {team}  ·  {title}";
                currT.text =
                    $"Đ{(p?.digizeni ?? 0):N0}  ·  DC{(p?.duelCoin ?? 0):N0}  ·  SE{(p?.setEnergy ?? 0):N0}";
                soul.Bind(p);

                if (portrait != null)
                    portrait.Apply(acc != null ? acc.GetAvatarOrDefault() : AvatarAppearance.Default());
            }

            Refresh();

            return new Host
            {
                Root = root,
                ModalHost = modal,
                StatusLine = status,
                YouLp = youLp,
                OppLp = oppLp,
                PhaseLabel = phase,
                RefreshProfile = Refresh
            };
        }

        static void DressFab(Button btn, Sprite icon)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            var orb = ImagineAssets.HudFabOrb();
            if (img != null && orb != null)
            {
                img.sprite = orb;
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Color.white;
                var ol = btn.GetComponent<Outline>();
                if (ol != null) ol.enabled = false;
            }
            var title = btn.transform.Find("Title");
            if (title != null) title.gameObject.SetActive(false);
            if (icon == null) return;
            var ico = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            ico.transform.SetParent(btn.transform, false);
            FloatingPanel.Place(ico.GetComponent<RectTransform>(), 0.20f, 0.20f, 0.80f, 0.80f);
            var ii = ico.GetComponent<Image>();
            ii.sprite = icon;
            ii.preserveAspect = true;
            ii.raycastTarget = false;
            ii.color = Color.white;
        }

        /// <summary>Q9d: the avatar ring as the universe header's avatar disc (the map trainer ring, Q9b): the ring Image a
        /// white disc the button tints gold (Rim at rest, RimLit under the pointer), an opaque glass disc inside it under the
        /// portrait.</summary>
        static void CosmosRing(Button btn, Image ring)
        {
            if (btn == null || ring == null) return;
            ring.sprite = SheetDraw.Disc();
            ring.color = Color.white;
            ring.preserveAspect = true;
            btn.targetGraphic = ring;
            btn.transition = Selectable.Transition.ColorTint;
            var cols = btn.colors;
            cols.normalColor = CosmosPaint.Rim;
            cols.highlightedColor = CosmosPaint.RimLit;
            cols.pressedColor = CosmosPaint.GoldLow;
            cols.selectedColor = CosmosPaint.Rim;
            cols.colorMultiplier = 1f;
            cols.fadeDuration = 0.08f;
            btn.colors = cols;
            var glass = new GameObject("RingGlass", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            glass.transform.SetParent(ring.transform, false);
            glass.transform.SetAsFirstSibling();   // under the portrait
            FloatingPanel.Place(glass.rectTransform, RingInset, RingInset, 1f - RingInset, 1f - RingInset);
            glass.sprite = SheetDraw.Disc();
            glass.preserveAspect = true;
            var g = CosmosPaint.GlassFill;
            glass.color = new Color(g.r, g.g, g.b, 1f);
            glass.raycastTarget = false;
        }

        /// <summary>Q9e: the ring's glass disc inset (CosmosRing's RingGlass), the window the figure shows through.</summary>
        const float RingInset = .035f;

        /// <summary>Q9e: a circular mask over the ring's glass disc (the map trainer ring's FaceClip pattern): the figure's
        /// calves and shoes stop at the disc. Takes the ring's layer.</summary>
        static Transform RingClip(Transform ring)
        {
            var go = new GameObject("FaceClip", typeof(RectTransform), typeof(Image), typeof(Mask));
            go.layer = ring.gameObject.layer;
            go.transform.SetParent(ring, false);
            FloatingPanel.Place(go.GetComponent<RectTransform>(), RingInset, RingInset, 1f - RingInset, 1f - RingInset);
            var img = go.GetComponent<Image>();
            img.sprite = SheetDraw.Disc();
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;
            go.GetComponent<Mask>().showMaskGraphic = false;
            return go.transform;
        }

        /// <summary>Q9e: the figure keeps the ring's frame (its layers' crop is relative to the ring, not the smaller clip).</summary>
        static void FaceFrame(AvatarPortraitView portrait)
        {
            if (portrait == null || !(portrait.transform is RectTransform rt)) return;
            var o = RingInset / (1f - 2f * RingInset);
            rt.anchorMin = new Vector2(-o, -o);
            rt.anchorMax = new Vector2(1f + o, 1f + o);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void ShowInfoSheet(Transform modalHost, string title, string body, Action onClose)
        {
            var panel = FloatingPanel.Create(modalHost, "Info_" + title, goldEdge: true);
            FloatingPanel.Place(panel, 0.06f, 0.22f, 0.94f, 0.78f);
            var t = FloatingPanel.Title(panel, title, 22);
            FloatingPanel.Place(t.rectTransform, 0.06f, 0.82f, 0.94f, 0.96f);
            var b = FloatingPanel.Body(panel, body, 15);
            FloatingPanel.Place(b.rectTransform, 0.08f, 0.22f, 0.92f, 0.80f);
            b.alignment = TextAnchor.UpperLeft;
            b.color = DuelystUi.TextCream;
            var close = HubChrome.Capsule(panel, "CLOSE", onClose, MenuCommandButton.Kind.Gold,
                centerTitle: true, titleSize: 16);
            HubChrome.LiftPlate(panel.GetComponent<Image>(), DuelystUi.Cyan);
            FloatingPanel.Place(close.GetComponent<RectTransform>(), 0.25f, 0.06f, 0.75f, 0.16f);
        }

        /// <summary>
        /// Q9f: the PROFILE slate without the puzzle crest, as the duel's other slates (VS, leave, result): at this size the
        /// medallion read as a smudge on a flat disc with the rim through it, and it kept a puzzle camera in the duel. The
        /// header, its rule and the body well go back up by the drop the frame gave them for the crest (DualMenuPresenter:
        /// the header's top 10 px in, then the drop).
        /// </summary>
        static void DropCrest(DualMenuPresenter.Frame frame)
        {
            var root = frame.Root;
            var crest = root != null ? root.Find("EyeCrest") : null;
            if (crest == null) return;
            crest.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(crest.gameObject);
            var header = frame.Title != null ? frame.Title.transform.parent as RectTransform : null;
            if (header == null) return;
            var k = SheetDraw.CanvasK(root);
            var drop = -header.offsetMax.y - 10f * k;
            if (drop <= .5f) return;
            var up = new Vector2(0f, drop);
            header.offsetMin += up;
            header.offsetMax += up;
            if (root.Find("HeadRule") is RectTransform rule) rule.anchoredPosition += up;
            if (root.Find("BodyWell") is RectTransform well) well.offsetMax += up;
        }
    }

    /// <summary>
    /// Q9f: the AR companion's PROFILE sheet covers the opponent board HUD (ArOppFieldGlance.SetCovered) while it is open: the
    /// board's islands ran under the sheet's right rim. Sits on the companion's root; the board shows again when the sheet
    /// closes or the companion is destroyed.
    /// </summary>
    sealed class ArCompanionBoardCover : MonoBehaviour
    {
        readonly List<WRLDZ.Presentation.ArInteraction.ArOppFieldGlance> _covered = new();

        public void Set(bool covered)
        {
            if (!covered)
            {
                Release();
                return;
            }

            foreach (var g in FindObjectsByType<WRLDZ.Presentation.ArInteraction.ArOppFieldGlance>(FindObjectsInactive.Include))
            {
                if (g == null) continue;
                // by name: SetCovered comes with the board's universe dress (ArOppFieldGlance, landed with another
                // session's uncommitted rework of that file); without it the board simply stays
                g.SendMessage("SetCovered", true, SendMessageOptions.DontRequireReceiver);
                if (!_covered.Contains(g)) _covered.Add(g);
            }
        }

        void Release()
        {
            foreach (var g in _covered)
                if (g != null)
                    g.SendMessage("SetCovered", false, SendMessageOptions.DontRequireReceiver);
            _covered.Clear();
        }

        void OnDestroy() => Release();
    }
}
