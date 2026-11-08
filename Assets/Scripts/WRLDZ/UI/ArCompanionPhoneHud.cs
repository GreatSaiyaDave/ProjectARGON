using System;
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

            // Combat LP / phase / status live on DuelFloatingHud — this sheet is systems only.
            Text youLp = null;
            Text phase = null;
            Text oppLp = null;
            Text status = null;

            // Modal host first so close/toggle can clear nested menus.
            var modal = new GameObject("ModalHost", typeof(RectTransform)).GetComponent<RectTransform>();
            modal.SetParent(root, false);
            FloatingPanel.Stretch(modal);

            void ClearModal()
            {
                FloatingPanel.DestroyChildrenNow(modal);
            }

            DualMenuPresenter.Frame frame = default;
            Transform dim = null;
            void ShowSheet(bool open)
            {
                if (frame.Root != null) frame.Root.gameObject.SetActive(open);
                if (dim != null) dim.gameObject.SetActive(open);
                if (!open) ClearModal();
            }

            // ── Profile / systems sheet — starts HIDDEN (toggle with Systems) ──
            frame = DualMenuPresenter.BuildFrame(
                root, "PROFILE", "AR companion · systems", () => ShowSheet(false));
            var sheet = frame.BodyHost;
            if (sheet != null)
                SanctuaryChrome.Mark(sheet.gameObject, true, SanctuaryHost.Overlay);
            dim = root.Find("Dim");
            ShowSheet(false);

            var faceHost = new GameObject("Avatar", typeof(RectTransform), typeof(Image), typeof(Button));
            faceHost.transform.SetParent(sheet, false);
            FloatingPanel.Place(faceHost.GetComponent<RectTransform>(), 0.02f, 0.78f, 0.28f, 0.98f);
            var faceImg = faceHost.GetComponent<Image>();
            faceImg.sprite = DuelystUi.OrbRing() ?? DuelystUi.BtnCircle();
            faceImg.color = Color.white;
            faceImg.preserveAspect = true;
            var portrait = AvatarPortraitView.CreateFullBodyFill(faceHost.transform, hideBackground: true, badgeCrop: true);

            var nameT = frame.Title;
            if (nameT != null)
            {
                nameT.resizeTextForBestFit = false;
                nameT.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            var subT = frame.Subtitle;
            if (subT != null)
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

            var soul = SoulBadgeView.Create(sheet);
            FloatingPanel.Place(soul.GetComponent<RectTransform>(), 0.84f, 0.78f, 0.98f, 0.98f);

            var note = FloatingPanel.Body(sheet,
                "Deck, bag, and story. The duel stays on the field.",
                13);
            FloatingPanel.Grid.Full(note.rectTransform, 0.68f, 0.76f);
            WrldzType.StyleButtonLabel(note, 14);
            note.color = DuelystUi.TextMuted;
            note.alignment = TextAnchor.MiddleLeft;
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
            note.resizeTextForBestFit = false;

            // Two-column systems grid
            var tileY = new[] { 0.56f, 0.44f, 0.32f, 0.20f };
            var tileI = 0;
            void Tile(string label, string blurb, Action open, bool gold = false)
            {
                var b = HubChrome.Capsule(sheet, label, () =>
                {
                    FreeUiKit.PlaySelect();
                    ClearModal();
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
                DeckCollectionScreen.Build(modal, ClearModal, UiPresentation.ArDiskHolo);
            }, gold: true);

            Tile("BAG", NavCopy.BlurbFor(MenuId.Inventory), () =>
            {
                if (status != null)
                    status.text = NavCopy.ToastFor(MenuId.Inventory);
                InventoryScreen.Build(modal, ClearModal, UiPresentation.ArDiskHolo);
            });

            Tile("STORY", NavCopy.BlurbFor(MenuId.StorySeason), () =>
            {
                if (status != null)
                    status.text = NavCopy.ToastFor(MenuId.StorySeason, UiPresentation.ArDiskHolo);
                SystemsSheets.BuildStory(modal, ClearModal, UiPresentation.ArDiskHolo);
            });

            Tile(NavCopy.TitleFor(MenuId.Bazaar), NavCopy.BlurbFor(MenuId.Bazaar), () =>
            {
                if (status != null)
                    status.text = NavCopy.ToastFor(MenuId.Bazaar);
                SystemsSheets.BuildBazaar(modal, ClearModal, UiPresentation.ArDiskHolo);
            });

            Tile("TOME", NavCopy.BlurbFor(MenuId.TomeRaid), () =>
            {
                if (status != null)
                    status.text = NavCopy.ToastFor(MenuId.TomeRaid);
                SystemsSheets.BuildTome(modal, ClearModal, UiPresentation.ArDiskHolo);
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

            var leaveOnSheet = HubChrome.Capsule(sheet, "← MAP / LEAVE DUEL", () =>
            {
                FreeUiKit.PlayConfirm();
                onLeaveDuel?.Invoke();
            }, MenuCommandButton.Kind.Danger, centerTitle: true, titleSize: 16);
            FloatingPanel.Place(leaveOnSheet.GetComponent<RectTransform>(), 0.12f, 0.02f, 0.88f, 0.10f);

            // Tiny chips beside the floating action island — never over disk / holos.
            var systems = FloatingPanel.PrimaryButton(root, "SYS", () =>
            {
                FreeUiKit.PlaySelect();
                var open = frame.Root == null || !frame.Root.gameObject.activeSelf;
                ShowSheet(open);
                if (status != null)
                    status.text = open ? "Systems open · AR field behind" : "AR field · disks + holos";
            }, centerLabel: true);
            // Compact capsules, equal inset from each edge, same band as phase CTAs.
            DressFab(systems, ImagineAssets.IconArenaSys());
            FloatingPanel.Place(systems.GetComponent<RectTransform>(), 0.012f, 0.132f, 0.066f, 0.188f);

            var leaveFab = FloatingPanel.PrimaryButton(root, "MAP", () =>
            {
                FreeUiKit.PlayConfirm();
                onLeaveDuel?.Invoke();
            }, danger: true, centerLabel: true);
            DressFab(leaveFab, ImagineAssets.IconCompass());
            FloatingPanel.Place(leaveFab.GetComponent<RectTransform>(), 0.934f, 0.132f, 0.988f, 0.188f);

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
    }
}
