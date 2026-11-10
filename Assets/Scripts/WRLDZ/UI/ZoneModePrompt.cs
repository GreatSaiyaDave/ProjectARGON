using System;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Core;
using WRLDZ.Presentation;
using WRLDZ.UI.Eldritch;
using WRLDZ.UI.Shell;

namespace WRLDZ.UI
{
    /// <summary>
    /// Zone Mode encounter gate (PRODUCT_VISION + UI_SPEC §3.1).
    /// In range → modal: ENTER AR · DIGITAL · Cancel.
    /// Never auto-force AR; Digital = same duel without camera passthrough.
    /// </summary>
    public static class ZoneModePrompt
    {
        public static GameObject Open(
            Transform lifetimeHost,
            string zoneId,
            string zoneTitle,
            string flavor = null,
            Action onClosed = null,
            MapZoneKind kind = MapZoneKind.Tear,
            int startingLp = 0,
            bool street8000Locked = false,
            bool bossReady = false,
            int bossLp = 0,
            int streak = 0)
        {
            UiFoundation.EnsureEventSystem();
            FreeUiKit.EnsureLoaded();
            var leftover = GameObject.Find("ZoneModePromptCanvas");
            if (leftover != null) UnityEngine.Object.DestroyImmediate(leftover);
            var canvas = WrldzTheme.Canvas("ZoneModePromptCanvas", 95);
            var host = canvas.gameObject;
            if (lifetimeHost != null)
                host.transform.SetParent(lifetimeHost, false);
            // Q5 (owner 2026-11-02: the old menus in the new style, integrated into the overworld): the Tear / Story / Raid /
            // encounter prompt wears the universe menu's cosmos slate with its own window of the sky, over the map
            if (WRLDZ.UI.MenuV6.CosmosPaint.UniverseOn)
                WRLDZ.UI.MenuV6.SanctuaryChrome.Mark(host, true, WRLDZ.UI.MenuV6.SanctuaryHost.Cosmos, ownSky: true);

            void Close()
            {
                onClosed?.Invoke();
                if (host != null) UnityEngine.Object.Destroy(host);
            }

            Build(canvas, zoneId, zoneTitle, flavor, Close, kind, startingLp, street8000Locked, bossReady, bossLp, streak);
            return host;
        }

        /// <summary>Q5a (owner 2026-11-02: "No AR will be done by phone right now, plan for all AR to be handled via AR
        /// lenses."): the AR choice without lenses — shut, and it says what to do instead.</summary>
        static class LensGate
        {
            public const string Label = "AR LENSES";
            public const string Note = "AR needs your lenses  ·  DIGITAL plays the same duel here";
        }

        public static RectTransform Build(
            Transform parent,
            string zoneId,
            string zoneTitle,
            string flavor,
            Action onClose,
            MapZoneKind kind = MapZoneKind.Tear,
            int startingLp = 0,
            bool street8000Locked = false,
            bool bossReady = false,
            int bossLp = 0,
            int streak = 0)
        {
            var accent = MapZoneCatalog.Accent(kind);
            var head = MapZoneCatalog.Label(kind);
            if (startingLp > 0) head += " · " + startingLp + " LP";
            var frame = DualMenuPresenter.BuildFrame(
                parent, head, zoneTitle ?? MapZoneCatalog.Label(kind), onClose);
            if (frame.Title != null) frame.Title.color = accent;
            var panel = frame.Root;
            panel.gameObject.name = "ZoneModePrompt";
            MenuMotion.PlayOn(panel.gameObject, MenuMotion.PopIn(panel.gameObject, MenuMotion.Sheet));
            var host = frame.BodyHost;
            // Q9a (owner 2026-11-10: the remaining menus in the new style): on cosmos glass CANCEL goes (the footer BACK runs
            // the same onClose) and the choice rows stand on the body's foot where it was, 0.12 tall at 0.14 steps as before,
            // so no empty band is left above BACK; the purpose line takes the room above them
            var cosmos = WRLDZ.UI.MenuV6.CosmosPaint.On(host);
            var rowsN = kind == MapZoneKind.Raid || kind == MapZoneKind.Tear ? 3 : 2;
            float SlotY(int i) => 0.06f + 0.14f * i;

            var purpose = string.IsNullOrEmpty(flavor)
                ? MapZoneCatalog.PurposeTitle(kind)
                : flavor;
            var body = FloatingPanel.Body(host, purpose, 13);
            var purposeY0 = cosmos ? SlotY(rowsN) + 0.02f
                : kind == MapZoneKind.Raid || kind == MapZoneKind.Tear ? 0.78f : 0.70f;
            FloatingPanel.Grid.Full(body.rectTransform, purposeY0, 0.98f);
            body.alignment = TextAnchor.UpperCenter;
            body.color = DuelystUi.TextCream;
            if (cosmos)
            {
                // Q9a: the universe's sub-line lettering (cream caption face); the LensGate note and the harvest toast
                // only swap the words, so they keep it. Centred in its band, which runs down to the choice rows.
                WRLDZ.UI.MenuV6.CosmosPaint.BodyText(body, WRLDZ.UI.MenuV6.CosmosPaint.PortOf(host));
                body.alignment = TextAnchor.MiddleCenter;
            }

            var locked = street8000Locked;
            var raidSeats = 1;
            var raidFillAi = false;
            if (kind == MapZoneKind.Raid)
            {
                var solo = HubChrome.Capsule(host, "SOLO", () =>
                {
                    raidSeats = 1;
                    raidFillAi = false;
                    FreeUiKit.PlayClick();
                }, MenuCommandButton.Kind.Gold, centerTitle: true, titleSize: 16);
                var trio = HubChrome.Capsule(host, "3-ON-1  AI", () =>
                {
                    raidSeats = 3;
                    raidFillAi = true;
                    FreeUiKit.PlayConfirm();
                }, MenuCommandButton.Kind.Primary, centerTitle: true, titleSize: 16);
                FloatingPanel.Grid.Pair(
                    solo.GetComponent<RectTransform>(),
                    trio.GetComponent<RectTransform>(),
                    cosmos ? SlotY(2) : 0.62f, cosmos ? SlotY(2) + 0.12f : 0.74f);
            }

            // Tear pair lifts to leave room for ZONE MODE above the HARVEST / BOSS row.
            var enterY0 = cosmos ? SlotY(kind == MapZoneKind.Tear ? 2 : 1)
                : kind == MapZoneKind.Raid ? 0.46f : kind == MapZoneKind.Tear ? 0.64f : 0.52f;
            var enterY1 = enterY0 + 0.12f;
            // owner 2026-11-02: no phone AR — the AR choice means the lenses; without them it stays shut and says so
            // (the three-choice prompt of GDD:111 stays: ENTER AR / DIGITAL / back)
            var lensGate = kind != MapZoneKind.Npc && !ArPresentationTarget.LensesReady;
            var enterLabel = kind == MapZoneKind.Npc ? "ENCOUNTER" : lensGate ? LensGate.Label : "ENTER AR";
            var enterAr = HubChrome.Capsule(host, locked ? "LOCKED" : enterLabel, () =>
            {
                if (locked)
                {
                    FreeUiKit.PlayClick();
                    return;
                }

                if (lensGate)
                {
                    FreeUiKit.PlayClick();
                    body.text = LensGate.Note;
                    return;
                }

                FreeUiKit.PlayConfirm();
                Launch(zoneId, zoneTitle, digital: false, onClose, kind, startingLp, boss: false,
                    raidSeats, raidFillAi);
            }, locked || lensGate ? MenuCommandButton.Kind.Secondary : MenuCommandButton.Kind.Gold,
                centerTitle: true, titleSize: 18);

            var digital = HubChrome.Capsule(host, locked ? "—" : "DIGITAL", () =>
            {
                if (locked)
                {
                    FreeUiKit.PlayClick();
                    return;
                }

                FreeUiKit.PlayConfirm();
                Launch(zoneId, zoneTitle, digital: true, onClose, kind, startingLp, boss: false,
                    raidSeats, raidFillAi);
            }, lensGate && !locked ? MenuCommandButton.Kind.Gold : MenuCommandButton.Kind.Primary, centerTitle: true, titleSize: 18);
            FloatingPanel.Grid.Pair(
                enterAr.GetComponent<RectTransform>(),
                digital.GetComponent<RectTransform>(),
                enterY0, enterY1);

            // ZONE MODE — Eldritch Solid Vision: the whole menu lives on the disk hub in AR
            // (ELDRITCH_CONTRACT §7). Sits between the ENTER AR / DIGITAL pair and the Tear row.
            var zoneY1 = enterY0 - 0.02f;
            var zoneY0 = zoneY1 - 0.12f;
            var zoneLifetime = parent;
            void OnZoneMode()
            {
                if (locked)
                {
                    FreeUiKit.PlayClick();
                    return;
                }

                FreeUiKit.PlayConfirm();
                EnterZoneMode(zoneLifetime, zoneId, zoneTitle, kind, onClose, startingLp);
            }

            // Q5 (owner 2026-11-02: the old menus in the new style): on cosmos glass a cosmos capsule, not the violet slate
            if (cosmos)
            {
                var zm = HubChrome.Capsule(host, "ZONE MODE", OnZoneMode, MenuCommandButton.Kind.Primary,
                    centerTitle: true, titleSize: 18);
                FloatingPanel.Grid.Full(zm.GetComponent<RectTransform>(), zoneY0, zoneY1);
            }
            else
            {
                var zoneMode = ArcaneButton.Create(host, "ZONE MODE", OnZoneMode, EldritchTier.Eldritch, titleSize: 18,
                    centerTitle: true);
                if (zoneMode != null && zoneMode.Rect != null)
                    FloatingPanel.Grid.Full(zoneMode.Rect, zoneY0, zoneY1);
            }

            if (kind == MapZoneKind.Tear)
            {
                var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var harvestReady = SetOrbService.TearHarvestReady(zoneId, now);
                var harvestLbl = harvestReady
                    ? "HARVEST"
                    : $"COOL {SetOrbService.TearHarvestRemainSec(zoneId, now)}s";
                var harvest = HubChrome.Capsule(host, harvestLbl, () =>
                {
                    if (!SetOrbService.TryHarvestTear(zoneId, out _, out var toast))
                    {
                        FreeUiKit.PlayClick();
                        body.text = toast ?? "Rift cooling.";
                        return;
                    }

                    FreeUiKit.PlayConfirm();
                    body.text = toast;
                }, harvestReady ? MenuCommandButton.Kind.Gold : MenuCommandButton.Kind.Secondary,
                    centerTitle: true, titleSize: 16);

                var bossLbl = bossReady
                    ? $"TEAR BOSS · {bossLp} LP"
                    : $"BOSS  {streak}/{MapZoneCatalog.TearBossNeedStreak}";
                var boss = HubChrome.Capsule(host, bossLbl, () =>
                {
                    if (!bossReady)
                    {
                        FreeUiKit.PlayClick();
                        return;
                    }

                    FreeUiKit.PlayConfirm();
                    Launch(zoneId, zoneTitle, digital: false, onClose, kind, bossLp, boss: true);
                }, bossReady ? MenuCommandButton.Kind.Gold : MenuCommandButton.Kind.Secondary,
                    centerTitle: true, titleSize: 16);
                FloatingPanel.Grid.Pair(
                    harvest.GetComponent<RectTransform>(),
                    boss.GetComponent<RectTransform>(),
                    cosmos ? SlotY(0) : 0.36f, cosmos ? SlotY(0) + 0.12f : 0.48f);
            }

            // Q9a: the cosmos slate's footer BACK is the way out (it runs onClose); CANCEL stays on the kill-switch frame
            if (!cosmos)
            {
                var cancel = HubChrome.Capsule(host, "CANCEL", () =>
                {
                    FreeUiKit.PlayClick();
                    onClose?.Invoke();
                }, MenuCommandButton.Kind.Secondary, centerTitle: true, titleSize: 16);
                FloatingPanel.Grid.Full(cancel.GetComponent<RectTransform>(), 0.06f, 0.18f);
            }

            return panel;
        }

        /// <summary>Close the prompt, then hand the zone to <see cref="ZoneModeSession"/>.</summary>
        static void EnterZoneMode(Transform parent, string zoneId, string zoneTitle, MapZoneKind kind,
            Action onClose, int startingLp)
        {
            // contract note: the prompt is transient — its host canvas is either destroyed
            // ("ZoneModePromptCanvas") or DEACTIVATED (MenuShell overlay Root.SetActive(false))
            // by onClose a frame later. Parenting the session there would freeze its coroutines,
            // so the session always lands at scene root and cleans itself up in OnDestroy.
            onClose?.Invoke();
            ZoneModeSession.Enter(null, zoneId, zoneTitle, kind, onExit: null, startingLp: startingLp);
        }

        /// <summary>Shared with <see cref="ArHoloHubMenu"/> (DUEL HERE) — same config path as ENTER AR.</summary>
        internal static void Launch(string zoneId, string zoneTitle, bool digital, Action onClose,
            MapZoneKind kind, int startingLp, bool boss, int raidSeats = 1, bool raidFillAi = false)
        {
            ArDuelMatchConfig cfg;
            if (kind == MapZoneKind.Training)
                cfg = MapZoneService.MakeTrainingConfig(zoneTitle);
            else if (kind == MapZoneKind.Npc)
            {
                var band = startingLp >= MapZoneCatalog.Street8000Lp
                    ? StreetLpBand.Street8000
                    : StreetLpBand.Street4000;
                cfg = MapZoneService.MakeStreetNpc(zoneId, zoneTitle, band, digital);
            }
            else if (kind == MapZoneKind.Raid)
                cfg = MapZoneService.MakeRaidBoss(zoneId, zoneTitle, digital, raidSeats, raidFillAi);
            else if (kind == MapZoneKind.Story)
            {
                var acc = AppSession.Ensure()?.Account;
                acc?.EnsureProgress();
                var stage = StoryCampaignService.Current(acc?.progress);
                cfg = MapZoneService.MakeStoryEra(stage, zoneId, digital);
            }
            else if (kind == MapZoneKind.Pvp)
                cfg = MapZoneService.MakePvpZone(zoneTitle);
            else if (kind == MapZoneKind.Tear && boss)
                cfg = MapZoneService.MakeTearBoss(zoneId, zoneTitle, digital);
            else
                cfg = MapZoneService.MakeTearConfig(zoneId, zoneTitle, digital);

            cfg.PreferDigital = digital;
            onClose?.Invoke();
            AppSession.Ensure().StartArDuel(cfg);
        }
    }
}
