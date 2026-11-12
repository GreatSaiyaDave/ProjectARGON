using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WRLDZ.Core;
using WRLDZ.Data;
using WRLDZ.Presentation;
using WRLDZ.UI.MenuV6;
using WRLDZ.UI.Shell;

namespace WRLDZ.UI
{
    /// <summary>Battle City overworld — fixed avatar, pan map, compass nearby popout.</summary>
    public class OverworldUI : MonoBehaviour
    {
        RectTransform _mapContent, _mapRoot, _avatar, _weatherFxRoot;

        /// <summary>Q8b: the map content's parent, stretched over MapRoot with its pivot on the player's screen point: the sky
        /// transitions scale this, so they zoom about the player's spot whatever the GPS pan (the content itself keeps scale 1
        /// and its pan position).</summary>
        RectTransform _mapZoom;
        Image _mapRootImg;
        Color _mapNight;
        Text _status, _rankLabel, _xpLabel, _envLabel, _currencyLine, _curDigi, _curCoins, _curEnergy;
        // GDD 7.2 top band wallet (Digizeni · Duel-Coin · Set Energy), mirrors the Eye-sheet strip
        Text _topDigi, _topCoins, _topEnergy;
        // GPS state chip (hidden while the fix is good)
        GameObject _gpsChip;
        Text _gpsChipText;
        float _gpsChipPoll;
        Image _xpFill, _nearbyPlateImg;
        WrldzTheme.MapAtmosphereRefs _atmos;
        MapEnvironment _env;
        AvatarPortraitView _mapPortrait, _hudPortrait;
        SoulBadgeView _soulBadge;
        /// <summary>Screen-fixed avatar — aligned to map UV center used by distance math.</summary>
        static readonly Vector2 AvatarScreen = new(0.5f, 0.48f);
        const float MetersPerMapWidth = 280f;
        /// <summary>
        /// Map zoom: MapContent is a square MapWidthScreens canvas-widths on a side, and one side is
        /// MetersPerMapWidth metres, so pan, pins, NPCs and motes all use the same metres→UI scale
        /// (the distance model in MapEnvironment.DistanceMetersToMapPin).
        /// </summary>
        const float MapWidthScreens = 3f;
        /// <summary>Canvas height / width at build; pin and NPC rects are this much taller in UV so they keep their old on-screen shape on the square map.</summary>
        float _pinStretch = 1f;
        const int NearbySlotCount = 6;
        int _spiritRank = 1;
        float _fxTimer, _pulseT, _statusHideAt;
        Vector2 _panCurrent, _panTarget;
        MapWeatherFx _weatherFx;
        readonly List<PinView> _pinViews = new();
        readonly List<NearbySlot> _nearbySlots = new();
        readonly List<MapPin> _nearbySort = new(16);
        GameObject _statusToast, _menuExpand, _compassPop, _deckSwitchPop, _deckSwitchCatch;
        RectTransform _deckSwitchRt, _bagRt, _compassRt, _settingsRt, _eyeRt, _menuBoard, _profileRt, _eyeBurstRt, _eyeFlashRt;
        Image _mainMenuImg, _eyeWhiteGlow, _eyeBurst, _eyeFlash, _menuGlass;
        Material _eyeLightMat;
        MenuShell _menuShell;
        SetEnergyField _seField;
        OverworldNpcField _npcField;
        bool _menuOpen;

        // Q5d: the map's HUD in the universe style (read once at build: the Stone kill switches keep today's chrome)
        bool _dockCosmos, _eyeLeaving, _puzzleOnButton;

        /// <summary>Q8: true while the map's entry zoom runs (MapEnterCo, until the map has landed): the puzzle button's ascent
        /// waits for it.</summary>
        bool _mapEntering;

        /// <summary>Q8: the player's body's resting alpha (its slot's CanvasGroup before the entry hid it).</summary>
        float _youRest = 1f;
        RectTransform _dockSky;
        Color _eyeGlowTint = Color.white;
        bool _compassOpen;
        GameObject _menuVeil;
        CanvasGroup _menuVeilCg, _menuExpandCg, _compassCg, _currencyCg;
        Coroutine _menuMotion, _eyeFlashCo;

        const float MenuGlassX0 = 0.022f;
        const float MenuGlassX1 = 0.978f;
        const float MenuGlassY0 = 0.014f;
        const float MenuGlassClosedY1 = 0.118f;
        const float MenuGlassOpenY1 = 0.78f;
        /// <summary>The assembled puzzle on the dock. Half again the old 154 px eye.</summary>
        const float PuzzleButtonPx = 154f * 1.5f;

        /// <summary>Q8 (owner 2026-11-09: "Increase these button sizes to better match the height of the menu bar"): on the
        /// universe dock the button is the drawn puzzle's box (its hit area stays inside the band), and the medallion overhangs
        /// it: AssembledPuzzle's camera draws the puzzle .427 of its texture tall, its middle .543 up from the bottom (over a
        /// turn, q8/puzzle_sil.py), so a 336 px medallion draws it ~143 px tall, centred on the button in the 186 px band (Q8b:
        /// 352 left its hovered ring and tip a few px off the slate's rim).</summary>
        const float CosmosPuzzleBoxPx = 164f, CosmosPuzzleMedalPx = 336f, MedalPuzzleMid = .543f;

        float PuzzleBoxPx => _dockCosmos ? CosmosPuzzleBoxPx : PuzzleButtonPx;

        /// <summary>Q8: the dock objects' drawn art (their sprites' ink, <see cref="DockInk"/>): at most this tall and wide, its
        /// middle this far up the band (between the names' tops at ~.23 and the rim). Q8b: 112 at .575 (120 at .59 reached the
        /// slate's rim on the float's ±5 px bob and the hover lift).</summary>
        const float DockInkH = 112f, DockInkW = 150f, DockInkMid = .575f;
        float _menuGlassClosedY1 = MenuGlassClosedY1;

        // Q9j: the map's STORY button (lower right, over the dock's SETTINGS end) and its CHALLENGES ready badge
        RectTransform _storyRt;
        Image _storyArt;
        GameObject _storyBadge;
        Text _storyBadgeN;
        int _storyReady, _storyPieces = -1;
        bool _storySheetUp, _storyPort;
        Vector2 _storyPlacedFor;

        struct MapPin
        {
            public string id, title, kind;
            public float x, y, distanceM;
        }

        struct PinView
        {
            public MapPin pin;
            public Image pinImage, disc;
            public MapZoneKind kind;
        }

        struct NearbySlot
        {
            public GameObject root;
            public Image icon, slotBg;
            public Text title, dist;
            public MapPin pin;
            public bool filled;

            /// <summary>Q9b: the row's glass plate and its light (null under the Stone kill switches).</summary>
            public NearbyRowFeel feel;
        }

        /// <summary>
        /// Live map pins only: Tear, Raid, Bazaar, Training, Story, PvP.
        /// Display names are the zone kind only — no place nicknames.
        /// Street NPCs spawn around Tears, not as pins. Tournaments are not pins.
        /// UV center (0.5,0.5) = player. ~1 UV = MetersPerMapWidth m.
        /// </summary>
        static readonly MapPin[] Pins =
        {
            new() { id = "tear_a", title = "TEAR ZONE", kind = "tear", x = 0.50f, y = 0.56f },
            new() { id = "bazaar_1", title = "PREMIUM STORE", kind = "bazaar", x = 0.42f, y = 0.48f },
            new() { id = "train_1", title = "TRAINING ZONE", kind = "training", x = 0.60f, y = 0.48f },
            new() { id = "raid_1", title = "RAID ZONE", kind = "raid", x = 0.50f, y = 0.66f },
            new() { id = "pvp_1", title = "PvP ZONE", kind = "pvp", x = 0.38f, y = 0.58f },
            new() { id = "story_1", title = "STORY ZONE", kind = "story", x = 0.34f, y = 0.44f },
            new() { id = "tear_b", title = "TEAR ZONE", kind = "tear", x = 0.62f, y = 0.32f },
            new() { id = "tear_c", title = "TEAR ZONE", kind = "tear", x = 0.72f, y = 0.36f },
            new() { id = "bazaar_2", title = "PREMIUM STORE", kind = "bazaar", x = 0.30f, y = 0.60f },
        };

        /// <summary>How many Tear pins the map carries (read-only; the main menu's NEWS and WORLD MAP lines).</summary>
        public static int TearPinCount
        {
            get
            {
                var n = 0;
                foreach (var p in Pins)
                    if (p.kind == "tear")
                        n++;
                return n;
            }
        }

        public void Build()
        {
            WrldzTheme.ApplyPortrait();
            UiFoundation.EnsureEventSystem();
            FreeUiKit.EnsureLoaded();
            GoTheme.EnsureAssets();

            AppSession.Ensure();
            AppSession.Ensure().RefreshFromStore();
            var account = AppSession.Ensure().Account;
            if (account == null)
            {
                // One more hard load from DB before giving up
                PlayerAccountDatabase.Initialize();
                var dbAcc = PlayerAccountDatabase.GetSessionAccount();
                if (dbAcc != null)
                {
                    account = LocalAccountStore.Account.FromDb(dbAcc);
                    AppSession.Ensure().SetAccount(account);
                }
            }

            if (account == null)
            {
                Debug.LogWarning("[WRLDZ] Overworld: no session — Boot. DB=" + PlayerAccountDatabase.DatabasePath);
                AppSession.Ensure().GoBoot();
                return;
            }

            account.EnsureProgress();
            SoulFractureService.TickAndPersist(account);
            if (SoulFractureService.SyncDeactivation(account))
            {
                LocalAccountStore.UpdateAccount(account);
                AppSession.Ensure().Logout();
                AppSession.Ensure().GoBoot();
                return;
            }

            _spiritRank = Mathf.Max(1, account.progress.level);

            try
            {
                _env = MapEnvironment.Ensure();
                _env.OnEnvironmentChanged -= ApplyEnvironmentVisuals;
                _env.OnEnvironmentChanged += ApplyEnvironmentVisuals;
                _env.OnOriginRebased -= OnOriginRebased;
                _env.OnOriginRebased += OnOriginRebased;
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[WRLDZ] MapEnvironment failed: " + ex);
            }

            // ── MAP CANVAS — Battle City × Ingress night surface ──
            var mapCanvas = WrldzTheme.Canvas("OverworldMapCanvas", 10);
            // Night underlay so Imagine map / SE field read cleanly (not GO grass)
            var night = new Color(0.04f, 0.06f, 0.12f, 1f);
            var mapRoot = WrldzTheme.StretchFill(mapCanvas, "MapRoot", night);
            _mapRoot = mapRoot;
            var mapRootImg = mapRoot.GetComponent<Image>();
            mapRootImg.raycastTarget = true;
            mapRootImg.color = night;
            _mapRootImg = mapRootImg;
            _mapNight = night;

            // Soft sky/fog wash over night city
            _atmos = BuildGoStyleAtmosphere(mapRoot,
                _env != null ? _env.Daylight01 : 0.35f,
                _env != null ? _env.Weather : WeatherKind.Clear);
            DisableRaycastsUnder(mapRoot);

            // Map content: a square MapWidthScreens canvas-widths wide, centred on the fixed avatar.
            // UV (0.5, 0.5) sits under the avatar and one UV = MetersPerMapWidth metres on both axes,
            // so the GPS pan (ApplyMapPanSmooth) and the pin/NPC/mote UV anchors share one scale.
            _mapZoom = new GameObject("MapZoom", typeof(RectTransform)).GetComponent<RectTransform>();
            _mapZoom.SetParent(mapRoot, false);
            _mapZoom.anchorMin = Vector2.zero;
            _mapZoom.anchorMax = Vector2.one;
            _mapZoom.offsetMin = Vector2.zero;
            _mapZoom.offsetMax = Vector2.zero;
            _mapZoom.pivot = AvatarScreen;
            _mapContent = new GameObject("MapContent", typeof(RectTransform)).GetComponent<RectTransform>();
            _mapContent.SetParent(_mapZoom, false);
            _mapContent.anchorMin = AvatarScreen;
            _mapContent.anchorMax = AvatarScreen;
            _mapContent.pivot = new Vector2(0.5f, 0.5f);
            _mapContent.anchoredPosition = Vector2.zero;
            _mapContent.sizeDelta = Vector2.one * MapContentSidePx();
            _pinStretch = Screen.width > 0
                ? Mathf.Clamp(Screen.height / (float)Screen.width, 1f, 2.6f)
                : 1f;

            OverworldMapWorld.Build(_mapContent);

            var landmarks = new System.Collections.Generic.List<(float x, float y, MapZoneKind kind, string id)>();
            foreach (var pin in Pins)
                landmarks.Add((pin.x, pin.y, MapZoneCatalog.Parse(pin.kind), pin.id));
            OverworldMapWorld.StampLandmarks(_mapContent, landmarks);

            // Pins live ON the map content so they move with GPS pan
            _pinViews.Clear();
            foreach (var pin in Pins)
                MakePin(pin);

            var tears = new List<(string id, float x, float y)>();
            foreach (var pin in Pins)
            {
                if (MapZoneCatalog.Parse(pin.kind) != MapZoneKind.Tear) continue;
                tears.Add((pin.id, pin.x, pin.y));
            }

            _npcField = OverworldNpcField.Attach(
                _mapContent, _env, MetersPerMapWidth, tears,
                (x, y) => _env != null ? _env.DistanceMetersToMapPin(x, y, MetersPerMapWidth) : 999f,
                OnStreetNpc, _pinStretch);
            // GDD 7.2 pin priority (Tear > … > NPC): wandering NPCs draw and hit-test BELOW the pins,
            // so an NPC walking over a Tear never steals its tap.
            var firstPin = _pinViews.Count > 0 ? _mapContent.Find("Pin_" + _pinViews[0].pin.id) : null;
            if (_npcField != null && firstPin != null)
                _npcField.transform.SetSiblingIndex(firstPin.GetSiblingIndex());

            // Weather FX (screen space, not panned)
            _weatherFxRoot = new GameObject("WeatherFx", typeof(RectTransform)).GetComponent<RectTransform>();
            _weatherFxRoot.SetParent(mapRoot, false);
            WrldzTheme.Stretch(_weatherFxRoot);
            BuildWeatherDrops();

            // ── HUD — avatar fixed, menu chrome, no walk-stick ──
            var hudCanvas = WrldzTheme.Canvas("OverworldHudCanvas", 50);
            var hudRoot = new GameObject("HudRoot", typeof(RectTransform)).GetComponent<RectTransform>();
            hudRoot.SetParent(hudCanvas, false);
            WrldzTheme.Stretch(hudRoot);
            // Q5d (owner 2026-11-02: "Update the menu assets on the overworld to be more consistent with the new stuff"):
            // with the universe menu up, the HUD wears its cosmos glass (the map stays visible around it); the Stone kill
            // switches keep today's chrome
            _dockCosmos = UniverseMenuOn;
            if (_dockCosmos && hudCanvas.TryGetComponent(out CanvasScaler hudScaler))
            {
                // Q9b: the scaler applies its screen-size scaling only when enabled or before a render, and the HUD's cosmos type
                // and plates are sized from the canvas while it builds (HudK): apply it now, as the canvas will draw
                hudScaler.enabled = false;
                hudScaler.enabled = true;
                Canvas.ForceUpdateCanvases();
            }
            if (_dockCosmos)
                WRLDZ.UI.MenuV6.SanctuaryChrome.Mark(hudRoot.gameObject, true, WRLDZ.UI.MenuV6.SanctuaryHost.Cosmos, ownSky: true);

            // Fixed avatar on HUD (you don't drag around the map — you walk outside)
            _avatar = MakeAvatar(account);
            _avatar.SetParent(hudRoot, false);
            PlaceAvatarFixed();

            BuildGoTopHud(hudRoot, account);
            BuildGoBottomChrome(hudRoot, account);
            BuildGoStatusToast(hudRoot);

            // Set Energy motes (Ingress XM-style) — walk to attract & harvest
            _seField = SetEnergyField.Attach(
                _mapContent,
                hudRoot,
                _env,
                onGathered: (amt, toast) =>
                {
                    if (!string.IsNullOrEmpty(toast)) SetStatus(toast);
                    RefreshCurrencyStrip();
                },
                onCurrencyChanged: RefreshCurrencyStrip);
            // Motes (and the NPC field) rewrite anchors/colours every frame: give them their own
            // canvas so they stop re-batching the static map art and pins.
            if (_seField != null)
                UiFoundation.GetOrAdd<Canvas>(_seField.gameObject);

            if (_env != null)
            {
                _env.OnLocationMoved -= OnGpsMoved;
                _env.OnLocationMoved += OnGpsMoved;
            }

            ApplyEnvironmentVisuals();
            ApplyGpsMapPan();
            RefreshPinDistances();
            RefreshGpsChip();
            // Quiet boot — bottom badge already shows level / XP
            SetStatus("");
            RefreshXpBar(account);
            // Entry motion: zoom down from the sky into the map. Night underlay stays visible
            // the whole time so the screen is never blank.
            if (Application.isPlaying)
                StartCoroutine(MapEnterCo());
            Debug.Log("[WRLDZ] Overworld ready · " + account.displayName + " · " + WrldzBuild.Stamp);
            WrldzBuild.Log();
        }

        /// <summary>Entry motion after the puzzle flash: the map starts small and centred (the world
        /// viewed from the sky) and zooms down to full size. The night underlay stays opaque the
        /// whole time so the screen is never blank. Q7: from the menu's WORLD MAP, <see cref="SkyDescent"/>
        /// drives it (the sky, then the tilt down onto the map). Q8: <see cref="_mapEntering"/> is set while it runs.</summary>
        IEnumerator MapEnterCo()
        {
            _mapEntering = true;
            try
            {
                var e = MapEnterBody();
                while (e.MoveNext()) yield return e.Current;
            }
            finally
            {
                _mapEntering = false;
            }
        }

        IEnumerator MapEnterBody()
        {
            const float dur = 0.9f;
            const float fromScale = 0.22f;
            var t = 0f;
            if (_mapContent == null) yield break;
            // Q7c: the player's own body and companion sit in the HUD's avatar slot, not on the map, so they keep their
            // full size while the map zooms; like the street duelists' bodies they wait for the zoom to land
            var you = PlayerBody.Group(_avatar);
            var youAlpha = you != null ? you.alpha : 1f;
            _youRest = youAlpha;
            if (SkyDescent.Running)
            {
                // Q7: from the menu's WORLD MAP the sky descent drives the zoom: the map waits far below under the sky, comes
                // up at a grazing angle (squashed) and straightens as it zooms in
                while (SkyDescent.Running)
                {
                    if (_mapContent == null) yield break;
                    var s = SkyDescent.MapScale;
                    SetMapZoom(s, s * SkyDescent.PitchY, OverworldMapWorld.FarFor(s, SkyDescent.PitchY, _panTarget));
                    StreetBodiesAlpha(0f);
                    if (you != null) you.alpha = 0f;
                    yield return null;
                }
            }
            else
            {
                SetMapZoom(fromScale, fromScale, OverworldMapWorld.FarFor(fromScale, 1f, _panTarget));
                while (t < dur)
                {
                    if (_mapContent == null) yield break;
                    t += Time.unscaledDeltaTime;
                    var s = Mathf.Lerp(fromScale, 1f, MenuMotion.OutCubic(t / dur));
                    SetMapZoom(s, s, OverworldMapWorld.FarFor(s, 1f, _panTarget));
                    StreetBodiesAlpha(0f);
                    if (you != null) you.alpha = 0f;
                    yield return null;
                }
            }

            if (_mapContent == null) yield break;
            SetMapZoom(1f, 1f, 0f);
            // Q8: landed; a puzzle tap waiting for the entry goes now, and its ascent fades the bodies from where this left them
            _mapEntering = false;

            // Q6a: the street duelists' 3D bodies draw at full size whatever the map's scale, so they wait for the zoom
            // to land and then fade in (Q7c: the player's with them)
            t = 0f;
            while (t < .25f)
            {
                if (SkyAscent.Running) yield break;   // Q8: the ascent fades them out from here
                t += Time.unscaledDeltaTime;
                var k = Mathf.Clamp01(t / .25f);
                StreetBodiesAlpha(k);
                if (you != null) you.alpha = youAlpha * k;
                yield return null;
            }

            StreetBodiesAlpha(1f);
            if (you != null) you.alpha = youAlpha;
        }

        /// <summary>Q8b: the sky transitions' zoom and squash of the map (about the player's screen point, <see cref="_mapZoom"/>)
        /// and its far look (<see cref="OverworldMapWorld.SetFar"/>). (1, 1, 0) is the map at rest. Callers judge the far look by
        /// the player's real spot (_panTarget), not the smoothed pan, which starts at 0 on every map build.</summary>
        void SetMapZoom(float x, float y, float far)
        {
            var z = _mapZoom != null ? _mapZoom : _mapContent;
            if (z == null) return;
            z.localScale = new Vector3(x, y, 1f);
            OverworldMapWorld.SetFar(_mapContent, far, new Vector2(x, y));
        }

        /// <summary>Q7c: the player's body, token and companion, which all draw under the HUD's avatar slot.</summary>
        static class PlayerBody
        {
            /// <summary>The slot's CanvasGroup, added the first time; null before the slot is built.</summary>
            public static CanvasGroup Group(RectTransform slot)
            {
                if (slot == null) return null;
                if (!slot.TryGetComponent(out CanvasGroup g)) g = slot.gameObject.AddComponent<CanvasGroup>();
                return g;
            }
        }

        void StreetBodiesAlpha(float a) => StreetBodies.Alpha(_mapContent, a);

        /// <summary>Q6a: the street duelists' one 3D render (the NPC field's NpcFigures image under the map content).</summary>
        static class StreetBodies
        {
            public const string Path = "TearStreetNpcs/NpcFigures";

            /// <summary>Q8: their alpha now (1 before the field has built them, or with no group yet).</summary>
            public static float Current(RectTransform mapContent)
            {
                var figs = mapContent != null ? mapContent.Find(Path) : null;
                return figs != null && figs.TryGetComponent(out CanvasGroup g) ? g.alpha : 1f;
            }

            /// <summary>Its alpha through a CanvasGroup: the figures switch their image on and off themselves. No-op
            /// before the field has built it.</summary>
            public static void Alpha(RectTransform mapContent, float a)
            {
                var figs = mapContent != null ? mapContent.Find(Path) : null;
                if (figs == null) return;
                if (!figs.TryGetComponent(out CanvasGroup g)) g = figs.gameObject.AddComponent<CanvasGroup>();
                g.alpha = a;
                g.blocksRaycasts = false;
                g.interactable = false;
            }
        }

        /// <summary>Thin XP track. Compact = fill only (level lives on the badge pip).</summary>
        void BuildXpBar(Transform root, LocalAccountStore.Account account, bool compact = false)
        {
            var host = new GameObject("XpBar", typeof(RectTransform), typeof(Image));
            host.transform.SetParent(root, false);
            GoTheme.Place(host.GetComponent<RectTransform>(), 0f, 0f, 1f, 1f);
            var bg = host.GetComponent<Image>();
            bg.sprite = UiFoundation.WhiteSprite();
            bg.color = new Color(0.04f, 0.05f, 0.08f, 0.88f);
            bg.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(host.transform, false);
            var frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0.01f, 1f);
            frt.offsetMin = new Vector2(2f, 2f);
            frt.offsetMax = new Vector2(-2f, -2f);
            _xpFill = fillGo.GetComponent<Image>();
            _xpFill.sprite = UiFoundation.WhiteSprite();
            _xpFill.color = GoTheme.LevelGold;
            _xpFill.raycastTarget = false;
            if (_dockCosmos)
            {
                // Q9b: a thin glass track in the gold rim, and a gold fill (GoldLow at the foot to GoldTop at the top), both
                // CosmosPlates; the two Images stay clear (RefreshXpBar still sizes the fill's rect)
                bg.color = new Color(0f, 0f, 0f, 0f);
                CosmosLayer(host.transform, "Track", WRLDZ.UI.MenuV6.CosmosPlate.Style.Glass, 3f, 1f);
                _xpFill.color = new Color(0f, 0f, 0f, 0f);
                CosmosLayer(fillGo.transform, "Gold", WRLDZ.UI.MenuV6.CosmosPlate.Style.Gold, 2f, 0f);
            }

            if (!compact)
            {
                _xpLabel = GoTheme.Label(host.transform, "XpLbl", "", 10, Color.white, TextAnchor.MiddleCenter, bold: false);
                GoTheme.Place(_xpLabel.rectTransform, 0.02f, 0f, 0.98f, 1f);
                _xpLabel.color = new Color(1f, 1f, 1f, 0.9f);
            }
            else
                _xpLabel = null;

            RefreshXpBar(account);
        }

        void RefreshXpBar(LocalAccountStore.Account account)
        {
            if (account?.progress == null) return;
            account.progress.EnsureValid();
            SoulFractureService.TickAndPersist(account);
            var p = account.progress;
            var t = p.XpProgress01();
            if (_xpFill != null)
            {
                var frt = _xpFill.rectTransform;
                frt.anchorMin = Vector2.zero;
                frt.anchorMax = new Vector2(Mathf.Clamp(t, 0.02f, 1f), 1f);
                frt.offsetMin = new Vector2(2f, 2f);
                frt.offsetMax = new Vector2(-2f, -2f);
            }

            if (_xpLabel != null)
            {
                var need = p.XpToNextLevel();
                if (need <= 0)
                    _xpLabel.text = $"Lv{p.level} MAX";
                else
                    _xpLabel.text = $"Lv{p.level}  {p.xp}/{need}";
            }

            if (_rankLabel != null)
            {
                _rankLabel.text = Mathf.Max(1, p.level).ToString();
                if (_dockCosmos) FitRankLabel();
            }
            _soulBadge?.Bind(p);
        }

        /// <summary>Q9b: the level on the cosmos ring's gold coin at 22, stepped down until it fits the coin's width on one line
        /// (re-run when the level changes).</summary>
        void FitRankLabel()
        {
            if (_rankLabel == null) return;
            var w = _rankLabel.rectTransform.rect.width;
            if (w < 2f) w = .8f * .36f * 112f;   // the coin's label box before layout: .80 of the .36 pip on the 112 ring
            _rankLabel.fontSize = 22;
            WRLDZ.UI.MenuV6.TextFx.FitWidth(_rankLabel, w, 9);
        }

        /// <summary>Q9b: the HUD canvas's layout and stage scale, as the cosmos sheets size their type (CosmosPaint).</summary>
        static bool HudPort(Transform t) =>
            WRLDZ.UI.MenuV6.SanctuaryPaint.Lay(t) == WRLDZ.UI.MenuV6.MenuLayoutKind.Portrait;

        static float HudK(Transform t) => WRLDZ.UI.MenuV6.SheetDraw.CanvasK(t);

        /// <summary>Q9b: CosmosPaint's caption size (the sheets' status line) at the HUD's stage scale.</summary>
        static int HudCaptionSize(Transform t) =>
            Mathf.Max(10, Mathf.RoundToInt(WRLDZ.UI.MenuV6.CosmosPaint.CaptionSize(HudPort(t)) * HudK(t)));

        /// <summary>Q9b: a CosmosPlate stretched over <paramref name="parent"/>, under its other children, no raycast.</summary>
        static WRLDZ.UI.MenuV6.CosmosPlate CosmosLayer(Transform parent, string name, WRLDZ.UI.MenuV6.CosmosPlate.Style look,
            float chamfer, float rimPx)
        {
            if (parent == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(WRLDZ.UI.MenuV6.CosmosPlate));
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling();
            WrldzTheme.Stretch(go.GetComponent<RectTransform>());
            var p = go.GetComponent<WRLDZ.UI.MenuV6.CosmosPlate>();
            p.Look = look;
            p.Chamfer = chamfer;
            p.RimPx = rimPx;
            p.raycastTarget = false;
            return p;
        }

        /// <summary>Q9b: a round button's gold rim as its tint (the rim Image is white): Rim at rest, RimLit under the pointer,
        /// GoldLow pressed, as a cosmos plate lights.</summary>
        static void CosmosRimTint(Button b, Graphic rim)
        {
            if (b == null) return;
            if (rim != null) b.targetGraphic = rim;
            b.transition = Selectable.Transition.ColorTint;
            var cols = b.colors;
            cols.normalColor = WRLDZ.UI.MenuV6.CosmosPaint.Rim;
            cols.highlightedColor = WRLDZ.UI.MenuV6.CosmosPaint.RimLit;
            cols.pressedColor = WRLDZ.UI.MenuV6.CosmosPaint.GoldLow;
            cols.selectedColor = WRLDZ.UI.MenuV6.CosmosPaint.Rim;
            cols.colorMultiplier = 1f;
            cols.fadeDuration = 0.08f;
            b.colors = cols;
        }

        /// <summary>Q9b: the universe's glass inside a round rim: an opaque GlassFill disc inset <paramref name="inset"/> of the
        /// rim's size (the universe header's avatar disc), placed before <paramref name="before"/> when given.</summary>
        static Image CosmosDiscGlass(Transform rim, string name, float inset, Transform before = null)
        {
            if (rim == null) return null;
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(rim, false);
            if (before != null && before.parent == rim) img.transform.SetSiblingIndex(before.GetSiblingIndex());
            GoTheme.Place(img.rectTransform, inset, inset, 1f - inset, 1f - inset);
            img.sprite = WRLDZ.UI.MenuV6.SheetDraw.Disc();
            img.preserveAspect = true;
            var g = WRLDZ.UI.MenuV6.CosmosPaint.GlassFill;
            img.color = new Color(g.r, g.g, g.b, 1f);
            img.raycastTarget = false;
            return img;
        }

        static void DisableRaycastsUnder(Transform root)
        {
            foreach (var img in root.GetComponentsInChildren<Image>(true))
            {
                // keep only explicit interaction layers
                if (img.gameObject.name is "DragLayer" or "MapRoot") continue;
                if (img.GetComponent<Button>() != null) continue;
                img.raycastTarget = false;
            }
        }

        void OnDestroy()
        {
            if (_env != null)
            {
                _env.OnEnvironmentChanged -= ApplyEnvironmentVisuals;
                _env.OnLocationMoved -= OnGpsMoved;
                _env.OnOriginRebased -= OnOriginRebased;
            }

            if (_eyeLightMat != null)
            {
                Destroy(_eyeLightMat);
                _eyeLightMat = null;
            }
        }

        void OnGpsMoved()
        {
            ApplyGpsMapPan(); // pan + pin distances + proximity toast
            if (_seField != null && _env != null)
                _seField.NotifyMoved(_env);
            RefreshGpsChip();
        }

        /// <summary>
        /// Origin re-based. The SE field resets its own walk baseline (it listens to the same
        /// event); the map snaps instead of sliding across the jump.
        /// </summary>
        void OnOriginRebased(string reason)
        {
            _panTarget = Vector2.zero;
            _panCurrent = Vector2.zero;
            _panPrevForSpeed = Vector2.zero;
            if (reason == "gps-jump")
                SetStatus("GPS moved far · map re-centred on you");
            RefreshGpsChip();
        }

        /// <summary>Side of the square MapContent in canvas units (see <see cref="MapWidthScreens"/>).</summary>
        float MapContentSidePx()
        {
            var w = _mapRoot != null ? _mapRoot.rect.width : 0f;
            if (w < 32f) w = UiTheme.PortraitReference.x;
            return w * MapWidthScreens;
        }

        /// <summary>
        /// Pokémon GO: avatar stays put on screen; map content shifts opposite real walk.
        /// East meters → map slides left; North meters → map slides down (north-up).
        /// </summary>
        void ApplyGpsMapPan()
        {
            if (_mapContent == null || _env == null) return;
            var east = _env.MetersEast / MetersPerMapWidth;
            var north = _env.MetersNorth / MetersPerMapWidth;
            // Target pan — smoothed in Update so walk feels GO-like
            _panTarget = new Vector2(-east, -north);
            RefreshPinDistances();
            CheckProximityGps();
        }

        /// <summary>Interact radius; slightly softer when not on real GPS (desk / editor lab).</summary>
        float InteractRadius(MapZoneKind k)
        {
            var r = MapZoneCatalog.InteractRadiusM(k);
            if (_env == null || !_env.UsingRealGps)
                r = Mathf.Max(r, 70f); // lab: easier to hit zones while walking pad / WASD
            return r;
        }

        OverworldAvatar3d _avatar3d;
        Vector2 _panPrevForSpeed;

        void ApplyMapPanSmooth()
        {
            if (_mapContent == null) return;
            _panCurrent = Vector2.Lerp(_panCurrent, _panTarget, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            // the token stays fixed and the map slides under it, so the avatar's walking speed is
            // how fast the map is sliding, in metres: pan is in map-widths
            if (_avatar3d != null)
            {
                var dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
                _avatar3d.Speed = (_panCurrent - _panPrevForSpeed).magnitude * MetersPerMapWidth / dt;
            }
            _panPrevForSpeed = _panCurrent;
            // One scale everywhere: 1 map-width of pan = the content's side, so a pin at UV u lands
            // (u - 0.5 - E/MetersPerMapWidth) * side from the avatar — the same metres the distance model uses.
            var side = MapContentSidePx();
            var size = new Vector2(side, side);
            if (_mapContent.sizeDelta != size) _mapContent.sizeDelta = size;
            var pos = _panCurrent * side;
            if (_mapContent.anchoredPosition != pos) _mapContent.anchoredPosition = pos;
        }

        void RefreshPinDistances()
        {
            if (_env == null) return;
            for (var i = 0; i < _pinViews.Count; i++)
            {
                var pv = _pinViews[i];
                var dist = _env.DistanceMetersToMapPin(pv.pin.x, pv.pin.y, MetersPerMapWidth);
                pv.pin.distanceM = dist;
                _pinViews[i] = pv;
                var zk = pv.kind;
                var inRange = dist <= InteractRadius(zk);

                // Unique pin art keeps its own colors; only the shadow blob pulses.
                if (pv.pinImage != null)
                    pv.pinImage.color = inRange
                        ? new Color(1.08f, 1.08f, 1.08f, 1f)
                        : Color.white;
                if (pv.disc != null)
                {
                    pv.disc.color = new Color(0f, 0f, 0f, inRange ? 0.48f : 0.32f);
                }
            }

            RefreshNearbyLegend();
        }

        void RefreshNearbyLegend()
        {
            if (_nearbySlots.Count == 0) return;
            _nearbySort.Clear();
            for (var i = 0; i < _pinViews.Count; i++)
                _nearbySort.Add(_pinViews[i].pin);
            _nearbySort.Sort((a, b) =>
            {
                var c = a.distanceM.CompareTo(b.distanceM);
                if (c != 0) return c;
                return MapZoneCatalog.RadarPriority(MapZoneCatalog.Parse(a.kind))
                    .CompareTo(MapZoneCatalog.RadarPriority(MapZoneCatalog.Parse(b.kind)));
            });

            for (var i = 0; i < _nearbySlots.Count; i++)
            {
                var slot = _nearbySlots[i];
                if (i >= _nearbySort.Count)
                {
                    if (slot.root != null) slot.root.SetActive(false);
                    slot.filled = false;
                    _nearbySlots[i] = slot;
                    continue;
                }

                var pin = _nearbySort[i];
                var zk = MapZoneCatalog.Parse(pin.kind);
                var inRange = pin.distanceM <= InteractRadius(zk);
                if (slot.root != null) slot.root.SetActive(true);
                slot.pin = pin;
                slot.filled = true;

                var cosmosRow = slot.feel != null;   // Q9b: built on a cosmos plate (BuildCompassNearby, under _dockCosmos)
                if (cosmosRow)
                {
                    // Q9b: the row's glass plate lights in range; its clear face (the hit area) is never repainted here
                    slot.feel.InRange = inRange;
                }
                else if (slot.slotBg != null)
                {
                    slot.slotBg.sprite = UiFoundation.WhiteSprite();
                    slot.slotBg.type = Image.Type.Simple;
                    slot.slotBg.color = inRange
                        ? new Color(0.12f, 0.42f, 0.55f, 1f)
                        : new Color(0.10f, 0.14f, 0.22f, 1f);
                }

                if (slot.icon != null)
                {
                    slot.icon.sprite = SpriteForKind(pin.kind) ?? UiFoundation.WhiteSprite();
                    slot.icon.color = Color.white;
                    slot.icon.preserveAspect = true;
                }

                if (slot.title != null)
                {
                    slot.title.text = MapZoneCatalog.Label(zk);
                    slot.title.color = cosmosRow ? WRLDZ.UI.MenuV6.AnimeType.Cream : Color.white;
                }

                if (slot.dist != null)
                {
                    slot.dist.text = pin.distanceM < 1000f
                        ? $"{pin.distanceM:0}m"
                        : $"{pin.distanceM / 1000f:0.0}k";
                    slot.dist.color = cosmosRow
                        ? WRLDZ.UI.MenuV6.AnimeType.WarmGold   // Q9b
                        : inRange ? Color.white : DuelystUi.Cyan;
                }

                _nearbySlots[i] = slot;
            }
        }

        void Update()
        {
            // Editor / Development builds: WASD or arrow keys walk the map (lab). Shipped builds
            // walk with real GPS only. Outdoor: real GPS also updates env.
            if (_env != null && KeyboardWalkAllowed)
            {
                var e = 0f;
                var n = 0f;
                // Faster in editor / sim so desk play can reach pins
                var speed = ((_env != null && _env.UsingRealGps) ? 8f : 22f) * Time.unscaledDeltaTime;
                if (WrldzInput.KeyHeld(KeyCode.W) || WrldzInput.KeyHeld(KeyCode.UpArrow)) n += speed;
                if (WrldzInput.KeyHeld(KeyCode.S) || WrldzInput.KeyHeld(KeyCode.DownArrow)) n -= speed;
                if (WrldzInput.KeyHeld(KeyCode.A) || WrldzInput.KeyHeld(KeyCode.LeftArrow)) e -= speed;
                if (WrldzInput.KeyHeld(KeyCode.D) || WrldzInput.KeyHeld(KeyCode.RightArrow)) e += speed;

                if (e * e + n * n > 0.0001f)
                    _env.SimulateWalkMeters(e, n);
            }

            _npcField?.Tick();
            ApplyMapPanSmooth();
            _gpsChipPoll -= Time.unscaledDeltaTime;
            if (_gpsChipPoll <= 0f)
            {
                _gpsChipPoll = 1f;
                RefreshGpsChip();
            }
            AnimateWeatherFx();
            AnimatePinsAndAvatar();
            AnimateEyeGlow();
            TickStatusToast();
            TickStoryButton();   // Q9j
        }

        /// <summary>Keyboard map walk is a lab tool: Editor and Development builds only (owner decision 5).</summary>
        static bool KeyboardWalkAllowed => Application.isEditor || Debug.isDebugBuild;

        /// <summary>
        /// GPS state chip under the top band: shown whenever the map is NOT following a good real
        /// fix (no permission, location off, acquiring, weak, keyboard walk), hidden otherwise.
        /// </summary>
        void RefreshGpsChip()
        {
            if (_gpsChip == null || _gpsChipText == null) return;
            var good = _env != null && _env.UsingRealGps && !_env.LastMoveSimulated &&
                       _env.HorizontalAccuracyM < 80f &&
                       !(_env.LocationStatus ?? "").StartsWith("GPS jump");
            var show = _env != null && !good;
            if (_gpsChip.activeSelf != show) _gpsChip.SetActive(show);
            if (!show) return;
            var line = string.IsNullOrEmpty(_env.LocationStatus) ? "No GPS" : _env.LocationStatus;
            if (_gpsChipText.text != line) _gpsChipText.text = line;
            if (_gpsCosmos)
            {
                // Q9b: cream while the lab walk drives the map (Editor / dev build, no real GPS), warm gold for a real fix problem
                var lab = KeyboardWalkAllowed && !_env.UsingRealGps;
                var c = lab ? WRLDZ.UI.MenuV6.AnimeType.Cream : WRLDZ.UI.MenuV6.AnimeType.WarmGold;
                if (_gpsChipText.color != c) _gpsChipText.color = c;
            }
        }

        /// <summary>Q9b: the GPS line wears the caption face (set once at build, with the chip's cosmos plate).</summary>
        bool _gpsCosmos;

        void BuildGpsChip(Transform root)
        {
            var chip = new GameObject("GpsChip", typeof(RectTransform), typeof(Image));
            chip.transform.SetParent(root, false);
            GoTheme.Place(chip.GetComponent<RectTransform>(), 0.14f, 0.862f, 0.98f, 0.892f);
            var img = chip.GetComponent<Image>();
            img.sprite = UiFoundation.WhiteSprite();
            img.color = new Color(0.03f, 0.05f, 0.10f, 0.82f);
            img.raycastTarget = false;
            var cosmos = _dockCosmos && WRLDZ.UI.MenuV6.CosmosPaint.On(chip.transform);
            if (WRLDZ.UI.MenuV6.CosmosPaint.On(chip.transform)) WRLDZ.UI.MenuV6.CosmosPaint.PlatePaint(img, false);   // Q5d
            _gpsChipText = GoTheme.Label(chip.transform, "T", "", 16, DuelystUi.Cyan,
                TextAnchor.MiddleCenter, bold: true);
            _gpsChipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _gpsChipText.verticalOverflow = VerticalWrapMode.Truncate;
            _gpsChipText.resizeTextForBestFit = true;
            _gpsChipText.resizeTextMinSize = 12;
            _gpsChipText.resizeTextMaxSize = 16;
            if (cosmos)
            {
                // Q9b: the line in the caption face at the caption size (the sheets' status line), cream; RefreshGpsChip turns
                // it warm gold for a real fix problem
                var size = HudCaptionSize(chip.transform);
                WRLDZ.UI.MenuV6.AnimeType.Sub(_gpsChipText, size, figures: true);   // Q9c: "GPS locked ±12m", "(1/3)"
                _gpsChipText.color = WRLDZ.UI.MenuV6.AnimeType.Cream;
                _gpsChipText.resizeTextMaxSize = size;
                _gpsChipText.resizeTextMinSize = Mathf.Min(12, size);
                _gpsCosmos = true;
            }

            GoTheme.Place(_gpsChipText.rectTransform, 0.03f, 0.05f, 0.97f, 0.95f);
            _gpsChip = chip;
            chip.SetActive(false);
        }

        void AnimatePinsAndAvatar()
        {
            _pulseT += Time.unscaledDeltaTime;
            var pulse = 0.5f + 0.5f * Mathf.Sin(_pulseT * 2.4f);
            for (var i = 0; i < _pinViews.Count; i++)
            {
                var pv = _pinViews[i];
                if (pv.disc == null) continue;
                var inRange = pv.pin.distanceM <= InteractRadius(pv.kind);
                if (!inRange) continue;
                var bob = 1f + 0.04f * pulse;
                pv.disc.rectTransform.localScale = new Vector3(bob, bob, 1f);
            }
        }

        void ApplyEnvironmentVisuals()
        {
            if (_env == null) return;
            // Day/night + weather only via soft sky/fog overlays — never recolor map tiles
            if (_atmos != null)
                ApplyGoAtmosphere(_atmos, _env.Daylight01, _env.Weather);

            if (_envLabel != null)
            {
                _envLabel.text = string.IsNullOrEmpty(_env.SummaryLine)
                    ? _env.Weather.ToString()
                    : _env.SummaryLine;
            }

            RefreshWeatherDropVisibility();
            RefreshPinDistances();
        }

        /// <summary>
        /// Minimal GO atmosphere: soft sky wash + fog only. No city neon / battle-city stacks.
        /// </summary>
        static WrldzTheme.MapAtmosphereRefs BuildGoStyleAtmosphere(
            Transform parent, float daylight01, WeatherKind weather)
        {
            daylight01 = Mathf.Clamp01(daylight01);
            var refs = new WrldzTheme.MapAtmosphereRefs();
            // Very light top sky gradient feel
            refs.Void = WrldzTheme.StretchFill(parent, "SkyWash",
                Color.Lerp(new Color(0.25f, 0.32f, 0.45f, 0.22f), new Color(0.55f, 0.75f, 0.95f, 0.12f), daylight01));
            WrldzTheme.Place(refs.Void, 0f, 0.55f, 1f, 1f);
            refs.Void.GetComponent<Image>().raycastTarget = false;

            refs.Fog = WrldzTheme.StretchFill(parent, "SoftFog", FogGo(weather, daylight01));
            refs.Fog.GetComponent<Image>().raycastTarget = false;

            refs.WeatherOverlay = WrldzTheme.StretchFill(parent, "WeatherOverlay",
                weather is WeatherKind.Rain or WeatherKind.Storm
                    ? new Color(0.5f, 0.6f, 0.7f, 0.08f)
                    : new Color(1f, 1f, 1f, 0f));
            refs.WeatherOverlay.GetComponent<Image>().raycastTarget = false;

            refs.Vignette = null;
            refs.Field = null;
            refs.City = null;
            refs.Glow = null;
            refs.Wash = null;
            return refs;
        }

        static void ApplyGoAtmosphere(WrldzTheme.MapAtmosphereRefs refs, float daylight01, WeatherKind weather)
        {
            if (refs == null) return;
            daylight01 = Mathf.Clamp01(daylight01);
            if (refs.Void != null)
            {
                var img = refs.Void.GetComponent<Image>();
                if (img != null)
                    img.color = Color.Lerp(
                        new Color(0.22f, 0.28f, 0.42f, 0.28f),
                        new Color(0.55f, 0.75f, 0.95f, 0.10f),
                        daylight01);
            }

            if (refs.Fog != null)
            {
                var img = refs.Fog.GetComponent<Image>();
                if (img != null) img.color = FogGo(weather, daylight01);
            }

            if (refs.WeatherOverlay != null)
            {
                var img = refs.WeatherOverlay.GetComponent<Image>();
                if (img != null)
                    img.color = weather switch
                    {
                        WeatherKind.Storm => new Color(0.4f, 0.45f, 0.55f, 0.14f),
                        WeatherKind.Rain => new Color(0.5f, 0.58f, 0.65f, 0.08f),
                        WeatherKind.Fog => new Color(0.85f, 0.88f, 0.9f, 0.12f),
                        WeatherKind.Snow => new Color(0.92f, 0.94f, 0.98f, 0.08f),
                        _ => new Color(1f, 1f, 1f, 0f)
                    };
            }
        }

        static Color FogGo(WeatherKind weather, float day) => weather switch
        {
            WeatherKind.Fog => new Color(0.88f, 0.90f, 0.92f, 0.22f),
            WeatherKind.Storm => new Color(0.45f, 0.5f, 0.55f, 0.12f),
            WeatherKind.Rain => new Color(0.7f, 0.75f, 0.8f, 0.06f),
            _ => new Color(1f, 1f, 1f, 0f)
        };

        /// <summary>The live weather's rain / storm streaks and snow flakes (<see cref="MapWeatherFx"/>), screen space over the
        /// map. Replaces 28 flat tinted rectangles that read as a rendering glitch, not as rain.</summary>
        void BuildWeatherDrops()
        {
            _weatherFx = MapWeatherFx.Create(_weatherFxRoot);
            RefreshWeatherDropVisibility();
        }

        void RefreshWeatherDropVisibility()
        {
            if (_env == null || _weatherFx == null) return;
            _weatherFx.SetWeather(_env.Weather);
        }

        /// <summary>The drops move themselves (MapWeatherFx.Update); the storm adds its lightning flash on the overlay.</summary>
        void AnimateWeatherFx()
        {
            if (_env == null) return;
            if (_env.Weather == WeatherKind.Storm && _atmos?.WeatherOverlay != null)
            {
                _fxTimer += Time.unscaledDeltaTime;
                if (_fxTimer > 2.5f && Random.value < 0.02f)
                {
                    _fxTimer = 0f;
                    var img = _atmos.WeatherOverlay.GetComponent<Image>();
                    if (img != null)
                        StartCoroutine(StormFlash(img));
                }
            }
        }

        System.Collections.IEnumerator StormFlash(Image img)
        {
            var baseC = img.color;
            img.color = new Color(0.85f, 0.9f, 1f, 0.35f);
            yield return new WaitForSecondsRealtime(0.07f);
            if (img != null) img.color = baseC;
        }

        /// <summary>Top chrome: trainer ring, wallet, GPS. Compass and settings live on the bottom bar.</summary>
        void BuildGoTopHud(Transform root, LocalAccountStore.Account account)
        {
            BuildTopWallet(root, account);
            BuildGpsChip(root);
            BuildCompassNearby(root);
        }

        /// <summary>
        /// GDD 7.2 overmap top: Digizeni · Duel-Coin · Set Energy, across the top band.
        /// </summary>
        void BuildTopWallet(Transform root, LocalAccountStore.Account account)
        {
            var row = new GameObject("TopWallet", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(root, false);
            GoTheme.Place(row.GetComponent<RectTransform>(), 0.14f, 0.915f, 0.98f, 0.965f);
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 6f;
            h.padding = new RectOffset(0, 0, 0, 0);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            h.childControlWidth = true;
            h.childControlHeight = true;

            var p = account?.progress;
            _topDigi = CurrencyChip(row.transform, "TopDigi", ImagineAssets.IconDigizeni(),
                DuelystUi.Cyan, p?.digizeni ?? 0, () => OpenArtifactsOverlay(ArtifactService.Digizeni));
            _topCoins = CurrencyChip(row.transform, "TopCoin", ImagineAssets.IconDuelCoin(),
                DuelystUi.GoldHot, p?.duelCoin ?? 0, () => OpenArtifactsOverlay(ArtifactService.DuelCoin));
            _topEnergy = CurrencyChip(row.transform, "TopSE", ImagineAssets.IconSetEnergy(),
                DuelystUi.Green, p?.setEnergy ?? 0, () =>
                {
                    var inv = AppSession.Ensure().Account?.inventory;
                    OpenArtifactsOverlay(ArtifactService.FirstSetEnergyId(inv) ?? ArtifactService.SetEnergyFocus);
                });
            foreach (var t in new[] { _topDigi, _topCoins, _topEnergy })
            {
                if (t == null) continue;
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = 11;
                t.resizeTextMaxSize = 16;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                // Q9b: the cosmos numerals keep their caption size (CurrencyChip set it); the fit only ever shrinks them
                if (_dockCosmos && WRLDZ.UI.MenuV6.CosmosPaint.On(t.transform))
                    t.resizeTextMaxSize = Mathf.Max(16, t.fontSize);
            }
        }

        /// <summary>
        /// Wallet as three stacked full-width rows (icon + amount). Three columns
        /// clip 7–8 digit comma values on a phone-width Eye sheet.
        /// </summary>
        void BuildCurrencyStrip(Transform root, LocalAccountStore.Account account)
        {
            var strip = new GameObject("Currency", typeof(RectTransform), typeof(Image),
                typeof(HorizontalLayoutGroup), typeof(CanvasGroup));
            strip.transform.SetParent(root, false);
            HubChrome.Place(strip.GetComponent<RectTransform>(), 0.04f, 0.90f, 0.96f, 0.99f);

            var plate = strip.GetComponent<Image>();
            plate.raycastTarget = false;
            HubChrome.QuietFill(plate, new Color(0.05f, 0.06f, 0.12f, 0.88f), DuelystUi.Cyan, millennia: true);
            MenuHoloPulse.Attach(strip, scan: true, breathe: false);
            MenuHoloPulse.AttachFeel(strip, press: false, sheen: true);

            var v = strip.GetComponent<HorizontalLayoutGroup>();
            v.spacing = 10f;
            v.padding = new RectOffset(10, 10, 6, 6);
            v.childAlignment = TextAnchor.MiddleCenter;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = true;
            v.childControlWidth = true;
            v.childControlHeight = true;
            _currencyCg = MenuMotion.EnsureGroup(strip);
            _currencyCg.alpha = 0f;

            var p = account?.progress;
            _curDigi = CurrencyChip(strip.transform, "Digi", ImagineAssets.IconDigizeni(),
                DuelystUi.Cyan, p?.digizeni ?? 0, () => OpenArtifactsOverlay(ArtifactService.Digizeni));
            _curCoins = CurrencyChip(strip.transform, "Coin", ImagineAssets.IconDuelCoin(),
                DuelystUi.GoldHot, p?.duelCoin ?? 0, () => OpenArtifactsOverlay(ArtifactService.DuelCoin));
            _curEnergy = CurrencyChip(strip.transform, "SE", ImagineAssets.IconSetEnergy(),
                DuelystUi.Green, p?.setEnergy ?? 0, () =>
                {
                    var inv = AppSession.Ensure().Account?.inventory;
                    OpenArtifactsOverlay(ArtifactService.FirstSetEnergyId(inv) ?? ArtifactService.SetEnergyFocus);
                });
            _currencyLine = _curDigi;
        }

        static Text CurrencyChip(Transform parent, string name, Sprite icon, Color accent, int value,
            System.Action onClick)
        {
            var go = new GameObject("Chip_" + name, typeof(RectTransform), typeof(Image), typeof(LayoutElement),
                typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.raycastTarget = true;
            HubChrome.PaintChip(img, accent);
            var cosmos = WRLDZ.UI.MenuV6.CosmosPaint.On(go.transform);
            if (cosmos) WRLDZ.UI.MenuV6.CosmosPaint.PlatePaint(img, false);   // Q5d: the rim on the glass
            var chipBtn = go.GetComponent<Button>();
            chipBtn.targetGraphic = img;
            chipBtn.transition = Selectable.Transition.None;
            if (onClick != null)
                chipBtn.onClick.AddListener(() => onClick());
            var le = go.GetComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.flexibleHeight = 0f;
            le.minHeight = 42f;
            le.preferredHeight = 44f;

            if (icon != null)
            {
                var ico = new GameObject("Ico", typeof(RectTransform), typeof(Image));
                ico.transform.SetParent(go.transform, false);
                var ir = ico.GetComponent<RectTransform>();
                ir.anchorMin = new Vector2(0.02f, 0.10f);
                ir.anchorMax = new Vector2(0.16f, 0.90f);
                ir.offsetMin = Vector2.zero;
                ir.offsetMax = Vector2.zero;
                var iimg = ico.GetComponent<Image>();
                iimg.sprite = icon;
                iimg.preserveAspect = true;
                iimg.raycastTarget = false;
            }

            var t = GoTheme.Label(go.transform, "V", FormatWallet(value), 16, Color.white,
                TextAnchor.MiddleLeft, bold: true);
            WrldzType.StyleButtonLabel(t, 16, display: false);
            t.color = Color.white;
            t.alignment = TextAnchor.MiddleLeft;
            t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (cosmos)
            {
                // Q9b: the numerals in the universe's caption face at its caption size (white Exo at 16 read tiny on the glass);
                // Q9c: with its figures (the face's own 1 and 0 read as I and O)
                WRLDZ.UI.MenuV6.AnimeType.Sub(t, HudCaptionSize(go.transform), figures: true);
                t.color = WRLDZ.UI.MenuV6.AnimeType.Cream;
                t.alignment = TextAnchor.MiddleLeft;
            }

            GoTheme.Place(t.rectTransform, 0.18f, 0.04f, 0.98f, 0.96f);
            return t;
        }

        static string FormatWallet(int n) => n.ToString("N0");

        void RefreshCurrencyStrip()
        {
            var acc = AppSession.Ensure()?.Account;
            acc?.EnsureProgress();
            var p = acc?.progress;
            if (_curDigi != null) _curDigi.text = FormatWallet(p?.digizeni ?? 0);
            if (_curCoins != null) _curCoins.text = FormatWallet(p?.duelCoin ?? 0);
            if (_curEnergy != null) _curEnergy.text = FormatWallet(p?.setEnergy ?? 0);
            if (_topDigi != null) _topDigi.text = FormatWallet(p?.digizeni ?? 0);
            if (_topCoins != null) _topCoins.text = FormatWallet(p?.duelCoin ?? 0);
            if (_topEnergy != null) _topEnergy.text = FormatWallet(p?.setEnergy ?? 0);
        }

        /// <summary>
        /// Compass popout: nearest landmarks, sorted by distance. Hidden until tapped.
        /// Solid navy plate + stacked header, matching the deck-switch list.
        /// </summary>
        void BuildCompassNearby(Transform root)
        {
            _nearbySlots.Clear();
            var plate = new GameObject("CompassNearby", typeof(RectTransform), typeof(Image));
            plate.transform.SetParent(root, false);
            // Above the bottom bar, on the compass side. The bar owns the compass now.
            GoTheme.Place(plate.GetComponent<RectTransform>(), 0.46f, 0.15f, 0.985f, 0.78f);
            _nearbyPlateImg = plate.GetComponent<Image>();
            _nearbyPlateImg.raycastTarget = true;
            HubChrome.PaintWell(_nearbyPlateImg);
            if (WRLDZ.UI.MenuV6.CosmosPaint.On(plate.transform)) WRLDZ.UI.MenuV6.CosmosPaint.PlatePaint(_nearbyPlateImg, false);   // Q5d
            plate.SetActive(false);
            _compassCg = MenuMotion.EnsureGroup(plate);
            // Q9b: the popout's type, rows and buttons in the universe style (the plate's glass is Q5d's)
            var cosmos = _dockCosmos && WRLDZ.UI.MenuV6.CosmosPaint.On(plate.transform);
            var port = HudPort(plate.transform);
            var k = HudK(plate.transform);

            var header = new GameObject("Header", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(plate.transform, false);
            GoTheme.Place(header.GetComponent<RectTransform>(), 0f, 0.80f, 1f, 1f);
            var headerImg = header.GetComponent<Image>();
            headerImg.raycastTarget = false;
            if (WRLDZ.UI.MenuV6.CosmosPaint.On(plate.transform))
                headerImg.color = new Color(0f, 0f, 0f, 0f);   // Q5d: the plate's glass is the header (a strip would cover its rim)
            else
                HubChrome.QuietFill(headerImg, new Color(0.06f, 0.09f, 0.14f, 0.92f));

            var cap = GoTheme.Label(header.transform, "Cap", "NEARBY", 16, Color.white,
                TextAnchor.MiddleLeft, bold: true);
            cap.horizontalOverflow = HorizontalWrapMode.Overflow;
            cap.resizeTextForBestFit = false;
            GoTheme.Place(cap.rectTransform, 0.05f, 0.46f, 0.62f, 0.92f);

            _envLabel = GoTheme.Label(header.transform, "W", "—", 13, DuelystUi.Cyan,
                TextAnchor.MiddleLeft, bold: false);
            _envLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _envLabel.verticalOverflow = VerticalWrapMode.Truncate;
            _envLabel.resizeTextForBestFit = false;
            GoTheme.Place(_envLabel.rectTransform, 0.05f, 0.08f, 0.62f, 0.46f);
            if (cosmos)
            {
                // Q9b: NEARBY in the anime lettering (a capsule's size: the popout is no full sheet), the weather line in the
                // caption face, cream, and the cosmos sheets' gold rule under the header
                cap.gameObject.AddComponent<WRLDZ.UI.MenuV6.LetterSpacingEffect>();
                WRLDZ.UI.MenuV6.AnimeType.Title(cap, Mathf.RoundToInt(WRLDZ.UI.MenuV6.CosmosPaint.CapsuleSize(port) * k), 2f * k,
                    tracking: 2f * k);
                cap.alignment = TextAnchor.MiddleLeft;
                WRLDZ.UI.MenuV6.AnimeType.Sub(_envLabel, HudCaptionSize(plate.transform));
                _envLabel.color = WRLDZ.UI.MenuV6.AnimeType.Cream;
                _envLabel.alignment = TextAnchor.MiddleLeft;
                var rule = new GameObject("HeadRule", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                rule.transform.SetParent(plate.transform, false);
                rule.sprite = UiFoundation.WhiteSprite();
                var rim = WRLDZ.UI.MenuV6.CosmosPaint.Rim;
                rule.color = new Color(rim.r, rim.g, rim.b, .7f);
                rule.raycastTarget = false;
                var rr = rule.rectTransform;
                rr.anchorMin = new Vector2(.05f, .79f);
                rr.anchorMax = new Vector2(.95f, .79f);
                rr.pivot = new Vector2(.5f, .5f);
                rr.sizeDelta = new Vector2(0f, Mathf.Max(1f, 2f * k));
                rr.anchoredPosition = Vector2.zero;
            }

            NearbyCircleAction(header.transform, "Recenter",
                ImagineAssets.PinAnchor() ?? GoTheme.PinAnchor() ?? ImagineAssets.IconCompass(),
                0.66f, 0.10f, 0.80f, 0.90f, () =>
                {
                    // RecenterOriginHere fires OnOriginRebased first: the SE field resets its walk
                    // baseline there, so the displacement is not credited a second time.
                    _env?.RecenterOriginHere();
                    ApplyGpsMapPan();
                    SetStatus("Recentered");
                }, cosmos);

            NearbyIconButton(header.transform, "Close",
                ImagineAssets.BtnClose() ?? DuelystUi.BtnClose() ?? UiFoundation.WhiteSprite(),
                0.82f, 0.10f, 0.96f, 0.90f, () => SetCompassOpen(false), cosmos);

            var list = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup));
            list.transform.SetParent(plate.transform, false);
            GoTheme.Place(list.GetComponent<RectTransform>(), 0.04f, 0.03f, 0.96f, 0.78f);
            var vlg = list.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.padding = new RectOffset(0, 0, 0, 0);

            // Walking tap targets: 140 ref-px rows (Android minimum 48 dp ≈ 126 px on a 1080-wide
            // phone). Six rows fit the list; on a short canvas the layout shrinks them to the minimum.
            const float rowH = 140f;
            const float rowMinH = 112f;
            for (var i = 0; i < NearbySlotCount; i++)
            {
                var slotGo = new GameObject("Near_" + i, typeof(RectTransform), typeof(Image),
                    typeof(Button), typeof(LayoutElement));
                slotGo.transform.SetParent(list.transform, false);
                var le = slotGo.GetComponent<LayoutElement>();
                le.minHeight = rowMinH;
                le.preferredHeight = rowH;
                le.flexibleHeight = 0f;
                var bg = slotGo.GetComponent<Image>();
                bg.sprite = UiFoundation.WhiteSprite();
                bg.type = Image.Type.Simple;
                bg.color = new Color(0.10f, 0.14f, 0.22f, 1f);
                bg.raycastTarget = true;

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(slotGo.transform, false);
                GoTheme.Place(iconGo.GetComponent<RectTransform>(), 0.03f, 0.14f, 0.16f, 0.86f);
                var icon = iconGo.GetComponent<Image>();
                icon.sprite = UiFoundation.WhiteSprite();
                icon.preserveAspect = true;
                icon.raycastTarget = false;

                var title = GoTheme.Label(slotGo.transform, "T", "", 16, Color.white,
                    TextAnchor.MiddleLeft, bold: true);
                title.horizontalOverflow = HorizontalWrapMode.Overflow;
                title.verticalOverflow = VerticalWrapMode.Truncate;
                title.resizeTextForBestFit = false;
                GoTheme.Place(title.rectTransform, 0.18f, 0.08f, 0.70f, 0.92f);

                var dist = GoTheme.Label(slotGo.transform, "D", "—", 16, DuelystUi.Cyan,
                    TextAnchor.MiddleRight, bold: true);
                dist.horizontalOverflow = HorizontalWrapMode.Overflow;
                dist.resizeTextForBestFit = false;
                GoTheme.Place(dist.rectTransform, 0.70f, 0.08f, 0.96f, 0.92f);

                var idx = i;
                var btn = slotGo.GetComponent<Button>();
                btn.targetGraphic = bg;
                btn.transition = Selectable.Transition.ColorTint;
                var cols = btn.colors;
                cols.normalColor = Color.white;
                cols.highlightedColor = new Color(0.75f, 0.92f, 1f, 1f);
                cols.pressedColor = new Color(0.55f, 0.78f, 0.95f, 1f);
                cols.selectedColor = Color.white;
                cols.fadeDuration = 0.04f;
                btn.colors = cols;
                btn.onClick.AddListener(() => OnNearbySlot(idx));

                NearbyRowFeel feel = null;
                if (cosmos)
                {
                    // Q9b: the row on a cosmos glass plate (its face stays the clear hit area), lit while the zone is in range
                    // (RefreshNearbyLegend) or under the pointer; the zone's name and distance in the anime lettering
                    var rowPlate = WRLDZ.UI.MenuV6.CosmosPlate.Under(btn, WRLDZ.UI.MenuV6.CosmosPlate.Style.Glass, 10f * k);
                    bg.canvasRenderer.cullTransparentMesh = false;   // a culled clear face gets no depth: the raycaster skips it
                    btn.transition = Selectable.Transition.None;
                    feel = slotGo.AddComponent<NearbyRowFeel>();
                    feel.Plate = rowPlate;
                    var rowSize = Mathf.RoundToInt(WRLDZ.UI.MenuV6.CosmosPaint.RowSize(port) * k);
                    WRLDZ.UI.MenuV6.AnimeType.Title(title, rowSize, 2f * k, upper: false, noBands: true);
                    title.color = WRLDZ.UI.MenuV6.AnimeType.Cream;
                    title.alignment = TextAnchor.MiddleLeft;
                    title.horizontalOverflow = HorizontalWrapMode.Wrap;   // a long name takes two lines (the cosmos rows' rule)
                    title.verticalOverflow = VerticalWrapMode.Overflow;
                    WRLDZ.UI.MenuV6.AnimeType.Title(dist, rowSize, 2f * k, upper: false, noBands: true);
                    dist.color = WRLDZ.UI.MenuV6.AnimeType.WarmGold;
                    dist.alignment = TextAnchor.MiddleRight;
                }

                _nearbySlots.Add(new NearbySlot
                {
                    root = slotGo, icon = icon, slotBg = bg,
                    title = title, dist = dist, filled = false, feel = feel
                });
                slotGo.SetActive(false);
            }

            plate.SetActive(false);
            _compassPop = plate;
            _compassOpen = false;
        }

        static void NearbyIconButton(Transform parent, string name, Sprite spr,
            float x0, float y0, float x1, float y1, System.Action onClick, bool cosmos = false)
        {
            var hold = new GameObject(name + "Hit", typeof(RectTransform));
            hold.transform.SetParent(parent, false);
            GoTheme.Place(hold.GetComponent<RectTransform>(), x0, y0, x1, y1);

            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button),
                typeof(AspectRatioFitter));
            go.transform.SetParent(hold.transform, false);
            GoTheme.Stretch(go.GetComponent<RectTransform>());
            var fit = go.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;

            var img = go.GetComponent<Image>();
            img.sprite = spr ?? UiFoundation.WhiteSprite();
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = true;
            img.type = Image.Type.Simple;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            var cols = btn.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(0.75f, 0.92f, 1f, 1f);
            cols.pressedColor = new Color(0.55f, 0.78f, 0.95f, 1f);
            cols.fadeDuration = 0.04f;
            btn.colors = cols;
            if (cosmos)
            {
                // Q9b: a glass disc in the gold rim (the button's own Image, tinted Rim / RimLit) with the cosmos frame's X in
                // the anime lettering, in place of the map-era close art
                img.sprite = WRLDZ.UI.MenuV6.SheetDraw.Disc();
                img.color = Color.white;
                CosmosRimTint(btn, img);
                CosmosDiscGlass(go.transform, "Glass", .06f);
                var x = GoTheme.Label(go.transform, "X", "X", 16, Color.white, TextAnchor.MiddleCenter, bold: true);
                GoTheme.Place(x.rectTransform, .2f, .2f, .8f, .8f);
                var k = HudK(parent);
                WRLDZ.UI.MenuV6.AnimeType.Title(x, Mathf.RoundToInt(WRLDZ.UI.MenuV6.CosmosPaint.CapsuleSize(HudPort(parent)) * k),
                    2f * k);
                x.alignment = TextAnchor.MiddleCenter;
                x.verticalOverflow = VerticalWrapMode.Truncate;
                x.resizeTextForBestFit = true;   // the X fills the disc's middle whatever the disc's size
                x.resizeTextMinSize = 10;
                x.resizeTextMaxSize = 160;
                x.raycastTarget = false;
            }

            if (onClick != null)
                btn.onClick.AddListener(() =>
                {
                    FreeUiKit.PlaySelect();
                    onClick();
                });
        }

        static void NearbyCircleAction(Transform parent, string name, Sprite icon,
            float x0, float y0, float x1, float y1, System.Action onClick, bool cosmos = false)
        {
            var hold = new GameObject(name + "Hit", typeof(RectTransform), typeof(Button));
            hold.transform.SetParent(parent, false);
            GoTheme.Place(hold.GetComponent<RectTransform>(), x0, y0, x1, y1);

            var discGo = new GameObject(name + "Disc", typeof(RectTransform), typeof(AspectRatioFitter));
            discGo.transform.SetParent(hold.transform, false);
            GoTheme.Stretch(discGo.GetComponent<RectTransform>());
            var fit = discGo.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;

            var disc = DuelystUi.BtnCircle() ?? UiFoundation.WhiteSprite();
            var ring = new GameObject("Ring", typeof(RectTransform), typeof(Image));
            ring.transform.SetParent(discGo.transform, false);
            GoTheme.Stretch(ring.GetComponent<RectTransform>());
            var ringImg = ring.GetComponent<Image>();
            ringImg.sprite = disc;
            ringImg.preserveAspect = true;
            ringImg.color = DuelystUi.Cyan;
            ringImg.raycastTarget = false;

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(discGo.transform, false);
            GoTheme.Place(fill.GetComponent<RectTransform>(), 0.12f, 0.12f, 0.88f, 0.88f);
            var fillImg = fill.GetComponent<Image>();
            fillImg.sprite = disc;
            fillImg.preserveAspect = true;
            fillImg.color = new Color(0.08f, 0.14f, 0.24f, 1f);
            fillImg.raycastTarget = false;

            if (icon != null)
            {
                var ico = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                ico.transform.SetParent(discGo.transform, false);
                GoTheme.Place(ico.GetComponent<RectTransform>(), 0.22f, 0.22f, 0.78f, 0.78f);
                var icoImg = ico.GetComponent<Image>();
                icoImg.sprite = icon;
                icoImg.preserveAspect = true;
                icoImg.color = Color.white;
                icoImg.raycastTarget = false;
            }

            var hit = new GameObject("Hit", typeof(RectTransform), typeof(Image));
            hit.transform.SetParent(hold.transform, false);
            GoTheme.Stretch(hit.GetComponent<RectTransform>());
            var hitImg = hit.GetComponent<Image>();
            hitImg.sprite = UiFoundation.WhiteSprite();
            hitImg.color = new Color(1f, 1f, 1f, 0.01f);
            hitImg.raycastTarget = true;

            var btn = hold.GetComponent<Button>();
            btn.targetGraphic = hitImg;
            btn.transition = Selectable.Transition.ColorTint;
            var cols = btn.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(0.75f, 0.92f, 1f, 1f);
            cols.pressedColor = new Color(0.55f, 0.78f, 0.95f, 1f);
            cols.fadeDuration = 0.04f;
            btn.colors = cols;
            if (cosmos)
            {
                // Q9b: a glass disc in the gold rim: the ring is a white disc the button tints Rim / RimLit, the fill the
                // universe's glass inside a thin rim. The hit is clear (white at 0.01 drew a light box in linear colour, as
                // the pins did); no cullTransparentMesh, or the raycaster would skip it
                var round = WRLDZ.UI.MenuV6.SheetDraw.Disc();
                ringImg.sprite = round;
                ringImg.color = Color.white;
                fillImg.sprite = round;
                var g = WRLDZ.UI.MenuV6.CosmosPaint.GlassFill;
                fillImg.color = new Color(g.r, g.g, g.b, 1f);
                GoTheme.Place(fillImg.rectTransform, .06f, .06f, .94f, .94f);
                hitImg.color = new Color(1f, 1f, 1f, 0f);
                hitImg.canvasRenderer.cullTransparentMesh = false;
                CosmosRimTint(btn, ringImg);
            }

            if (onClick != null)
                btn.onClick.AddListener(() =>
                {
                    FreeUiKit.PlaySelect();
                    onClick();
                });
        }

        /// <summary>Q9b: a NEARBY row's glass plate lights while its zone is in range (set by RefreshNearbyLegend on every
        /// refresh) or while it is under the pointer / the keyboard selection; one owner of Lit, so a refresh never drops the
        /// hover and the pointer never drops the range.</summary>
        sealed class NearbyRowFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
        {
            public WRLDZ.UI.MenuV6.CosmosPlate Plate;
            bool _in, _hover;

            public bool InRange
            {
                get => _in;
                set
                {
                    _in = value;
                    Apply();
                }
            }

            void Apply()
            {
                if (Plate != null) Plate.Lit = _in || _hover;
            }

            public void OnPointerEnter(PointerEventData e)
            {
                _hover = true;
                Apply();
            }

            public void OnPointerExit(PointerEventData e)
            {
                _hover = false;
                Apply();
            }

            public void OnSelect(BaseEventData e)
            {
                if (e is PointerEventData) return;   // a tap selects too; only a keyboard / pad selection lights the row
                _hover = true;
                Apply();
            }

            public void OnDeselect(BaseEventData e)
            {
                _hover = false;
                Apply();
            }

            void OnDisable()
            {
                _hover = false;
                Apply();
            }
        }

        void ToggleCompassNearby()
        {
            FreeUiKit.PlaySelect();
            SetCompassOpen(!_compassOpen);
        }

        void SetCompassOpen(bool open)
        {
            if (open == _compassOpen && (_compassPop == null || _compassPop.activeSelf == open))
                return;
            _compassOpen = open;
            if (open) SetMenuOpen(false);
            if (_compassPop == null) return;
            if (open)
            {
                _compassPop.transform.SetAsLastSibling();
                RefreshNearbyLegend();
                MenuMotion.Play(this, MenuMotion.SheetIn(_compassPop, MenuMotion.Sheet));
            }
            else
                MenuMotion.Play(this, MenuMotion.SheetOut(_compassPop, MenuMotion.Snap));
        }

        void OnNearbySlot(int index)
        {
            if (index < 0 || index >= _nearbySlots.Count) return;
            var slot = _nearbySlots[index];
            if (!slot.filled) return;
            FreeUiKit.PlaySelect();
            SetCompassOpen(false);
            InteractWithPin(slot.pin);
        }

        /// <summary>Distinct art per kind — never collapse all pins to one glyph.</summary>
        static Sprite SpriteForKind(string kind)
        {
            var k = MapZoneCatalog.Parse(kind);
            return k switch
            {
                MapZoneKind.Tear => GoTheme.PinTear(),
                MapZoneKind.Portal => GoTheme.PinPortal(),
                MapZoneKind.Raid => GoTheme.PinRaid(),
                MapZoneKind.Bazaar => GoTheme.PinBazaar(),
                MapZoneKind.Training => GoTheme.PinTraining(),
                MapZoneKind.Tournament => GoTheme.PinTournament(),
                MapZoneKind.Event => GoTheme.PinEvent(),
                MapZoneKind.Npc => GoTheme.PinNpc(),
                MapZoneKind.Treasure => GoTheme.PinTreasure(),
                MapZoneKind.Anchor => GoTheme.PinAnchor(),
                MapZoneKind.Story => GoTheme.PinStory(),
                MapZoneKind.Pvp => GoTheme.PinPvp(),
                _ => GoTheme.PinTear()
            } ?? FreeUiKit.Star();
        }

        /// <summary>
        /// Map chrome: DECK · BAG · assembled Puzzle (the menu) · COMPASS · SETTINGS.
        /// Trainer ring sits top-left. The compass list opens off the compass button.
        /// </summary>
        void BuildGoBottomChrome(Transform root, LocalAccountStore.Account account)
        {
            var veil = new GameObject("MenuVeil", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Button));
            veil.transform.SetParent(root, false);
            GoTheme.Stretch(veil.GetComponent<RectTransform>());
            var vImg = veil.GetComponent<Image>();
            vImg.sprite = UiFoundation.WhiteSprite();
            vImg.color = new Color(0.02f, 0.05f, 0.12f, 1f);
            // Q9b: the universe's dim (its ink at its alpha; the puzzle's Battery Saver fallback fades the group to 1)
            if (_dockCosmos) WRLDZ.UI.MenuV6.CosmosPaint.Dim(vImg);
            vImg.raycastTarget = true;
            _menuVeil = veil;
            _menuVeilCg = veil.GetComponent<CanvasGroup>();
            _menuVeilCg.alpha = 0f;
            _menuVeilCg.blocksRaycasts = false;
            _menuVeilCg.interactable = false;
            var vBtn = veil.GetComponent<Button>();
            vBtn.targetGraphic = vImg;
            vBtn.transition = Selectable.Transition.None;
            vBtn.onClick.AddListener(() => SetMenuOpen(false));
            veil.SetActive(false);

#if UNITY_EDITOR
            // Editor art hot-reload only: on device these re-decode ~30 PNGs on every Overworld build.
            StreamingSprite.ClearCache("WRLDZ/Imagine/ui/panel_menu_glass.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/ui/bar_bottom.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/ui/hud_chip_plate.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/ui/tile_hub.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/ui/tile_hub_gold.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/ui/button_gold_plate.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/ui/button_primary_plate.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/ui/hud_island_glass.png");
#endif
            var glassGo = new GameObject("MenuGlass", typeof(RectTransform), typeof(Image));
            glassGo.transform.SetParent(root, false);
            _menuGlass = glassGo.GetComponent<Image>();
            _menuGlass.raycastTarget = false;
            PlaceMenuGlass(false);

            BuildBottomProfile(root, account);
            BuildDeckSwitcher(root);
            var dockParent = _menuGlass != null ? _menuGlass.transform : root;
            BuildDockOrb(dockParent, "Nav_Bag",
                _dockCosmos ? DockArt.Bag() : ImagineAssets.IconBag() ?? DuelystUi.IconBag(),
                OpenBag3d, out _bagRt);
            var compassArt = _dockCosmos
                ? WRLDZ.UI.MenuV6.MenuV6Art.Sprite(WRLDZ.UI.MenuV6.MenuV6Art.Root + "Sheets/Port/ring/ring_ring")
                : null;
            if (compassArt == null) compassArt = ImagineAssets.IconCompass() ?? GoTheme.Compass();
            BuildDockOrb(dockParent, "Nav_Compass", compassArt, ToggleCompassNearby, out _compassRt);
            BuildDockOrb(dockParent, "Nav_Settings",
                ImagineAssets.IconSettings() ?? DuelystUi.IconSettings(),
                OpenSettingsOverlay, out _settingsRt);
            if (_dockCosmos) BuildStoryButton(root);   // Q9j: the universe HUD only (the Stone's main menu keeps its own STORY rows)

#if UNITY_EDITOR
            StreamingSprite.ClearCache("WRLDZ/Imagine/icons/icon_millennium_eye_menu.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/icons/icon_millennium_eye_open.png");
            foreach (var icon in new[]
                     {
                         "icon_deck", "icon_bag", "icon_story", "icon_settings", "icon_bazaar",
                         "icon_tome", "icon_duel", "icon_vs_pvp", "icon_practice", "icon_compass",
                         "icon_menu"
                     })
                StreamingSprite.ClearCache("WRLDZ/Imagine/icons/" + icon + ".png");
            foreach (var pin in new[]
                     {
                         "pin_tear", "pin_portal", "pin_raid", "pin_arena", "pin_bazaar",
                         "pin_training", "pin_tournament", "pin_event", "pin_npc",
                         "pin_treasure", "pin_anchor", "pin_story", "pin_pvp"
                     })
                StreamingSprite.ClearCache("WRLDZ/Imagine/pins/" + pin + ".png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/fx/fx_eye_pupil_red.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/fx/fx_eye_red_halo.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/fx/fx_eye_pupil_core.png");
#endif
            _eyeLightMat = MakeEyeLightMaterial();

            var flashGo = new GameObject("EyeOpenFlash", typeof(RectTransform), typeof(Image));
            flashGo.transform.SetParent(root, false);
            if (_menuVeil != null)
                flashGo.transform.SetSiblingIndex(_menuVeil.transform.GetSiblingIndex() + 1);
            _eyeFlashRt = flashGo.GetComponent<RectTransform>();
            _eyeFlashRt.anchorMin = new Vector2(0.5f, 0.5f);
            _eyeFlashRt.anchorMax = new Vector2(0.5f, 0.5f);
            _eyeFlashRt.pivot = new Vector2(0.5f, 0.5f);
            _eyeFlashRt.sizeDelta = new Vector2(160f, 160f);
            _eyeFlashRt.anchoredPosition = Vector2.zero;
            _eyeFlash = flashGo.GetComponent<Image>();
            _eyeFlash.sprite = ImagineAssets.FxEyeWhiteGlow()
                               ?? ImagineAssets.FxEyeBurstRing()
                               ?? GoTheme.LevelRing()
                               ?? UiFoundation.WhiteSprite();
            _eyeFlash.preserveAspect = true;
            _eyeFlash.raycastTarget = false;
            _eyeFlash.color = new Color(1f, 0.97f, 0.90f, 0f);
            if (_eyeLightMat != null)
                _eyeFlash.material = new Material(_eyeLightMat);
            flashGo.SetActive(false);

            var menuGo = new GameObject("MainMenuEye", typeof(RectTransform));
            menuGo.transform.SetParent(root, false);
            _eyeRt = menuGo.GetComponent<RectTransform>();
            _eyeRt.anchorMin = Vector2.zero;
            _eyeRt.anchorMax = Vector2.zero;
            _eyeRt.pivot = new Vector2(0.5f, 0.5f);
            _eyeRt.sizeDelta = new Vector2(PuzzleBoxPx, PuzzleBoxPx);
            var hostRt = root as RectTransform;
            var hostW = hostRt != null && hostRt.rect.width > 32f ? hostRt.rect.width : Screen.width;
            _eyeRt.anchoredPosition = new Vector2(Mathf.Max(180f, hostW - 90f), 90f);

            // Square disc so circular glows never stretch into the slot's rectangle.
            var discGo = new GameObject("EyeDisc", typeof(RectTransform), typeof(AspectRatioFitter));
            discGo.transform.SetParent(menuGo.transform, false);
            var discRt = discGo.GetComponent<RectTransform>();
            discRt.anchorMin = Vector2.zero;
            discRt.anchorMax = Vector2.one;
            discRt.offsetMin = Vector2.zero;
            discRt.offsetMax = Vector2.zero;
            discRt.pivot = new Vector2(0.5f, 0.5f);
            var discFit = discGo.GetComponent<AspectRatioFitter>();
            discFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            discFit.aspectRatio = 1f;

            Image GlowLayer(string name, Transform parent, Sprite spr, float discScale,
                Vector2 sizeDelta, Color tint, float span = 0f)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(parent, false);
                var rt = go.GetComponent<RectTransform>();
                rt.pivot = new Vector2(0.5f, 0.5f);
                if (span > 0.01f)
                {
                    var pad = (1f - span) * 0.5f;
                    rt.anchorMin = new Vector2(pad, pad);
                    rt.anchorMax = new Vector2(1f - pad, 1f - pad);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
                else if (sizeDelta.sqrMagnitude > 0.01f)
                {
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = Vector2.zero;
                    rt.sizeDelta = sizeDelta;
                }
                else
                {
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    go.transform.localScale = new Vector3(discScale, discScale, 1f);
                }

                var img = go.GetComponent<Image>();
                img.sprite = spr ?? UiFoundation.WhiteSprite();
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.color = tint;
                img.raycastTarget = false;
                if (_eyeLightMat != null)
                    img.material = new Material(_eyeLightMat);
                return img;
            }

            _eyeWhiteGlow = GlowLayer("EyeWhiteGlow", discGo.transform,
                ImagineAssets.FxEyeWhiteGlow() ?? WrldzPresentation.MenuGlow() ?? GoTheme.LevelRing(),
                1.08f, Vector2.zero, new Color(1f, 1f, 1f, 0.42f));

            var burstGo = new GameObject("EyeBurst", typeof(RectTransform), typeof(Image));
            burstGo.transform.SetParent(discGo.transform, false);
            burstGo.transform.SetAsFirstSibling();
            _eyeBurstRt = burstGo.GetComponent<RectTransform>();
            _eyeBurstRt.anchorMin = Vector2.zero;
            _eyeBurstRt.anchorMax = Vector2.one;
            _eyeBurstRt.offsetMin = Vector2.zero;
            _eyeBurstRt.offsetMax = Vector2.zero;
            _eyeBurstRt.localScale = Vector3.one;
            _eyeBurst = burstGo.GetComponent<Image>();
            _eyeBurst.sprite = ImagineAssets.FxEyeBurstRing() ?? GoTheme.LevelRing() ?? UiFoundation.WhiteSprite();
            _eyeBurst.preserveAspect = true;
            _eyeBurst.raycastTarget = false;
            _eyeBurst.color = new Color(0.45f, 0.95f, 1f, 0f);
            if (_eyeLightMat != null)
                _eyeBurst.material = new Material(_eyeLightMat);

            var shadow = new GameObject("EyeShadow", typeof(RectTransform), typeof(Image));
            shadow.transform.SetParent(discGo.transform, false);
            var srt = shadow.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.12f, -0.08f);
            srt.anchorMax = new Vector2(0.88f, 0.22f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            var sImg = shadow.GetComponent<Image>();
            sImg.sprite = UiFoundation.WhiteSprite();
            sImg.color = new Color(0f, 0f, 0f, 0.35f);
            sImg.raycastTarget = false;
            if (_dockCosmos)
            {
                shadow.SetActive(false);   // Q5d: a hard black block reads as a box on the glass
                _eyeGlowTint = WRLDZ.UI.MenuV6.CosmosPaint.RimLit;
            }

            var artGo = new GameObject("EyeArt", typeof(RectTransform), typeof(Image), typeof(Button));
            artGo.transform.SetParent(discGo.transform, false);
            GoTheme.Stretch(artGo.GetComponent<RectTransform>());
            _mainMenuImg = artGo.GetComponent<Image>();
            _mainMenuImg.sprite = GoTheme.LevelRing() ?? DuelystUi.BtnCircle() ?? UiFoundation.WhiteSprite();
            _mainMenuImg.type = Image.Type.Simple;
            _mainMenuImg.preserveAspect = true;
            _mainMenuImg.color = new Color(0.83f, 0.68f, 0.34f, 0.35f);
            _mainMenuImg.raycastTarget = true;
            // The completed puzzle, fitted inside the dock disc. Edit mode keeps the gold ring (no camera).
            // Once the model is actually drawing, the ring and the eye glow come off so the button is one puzzle.
            // Q6a: under the button's own art, so the hover lift and the press dip (DockIconFeel) move the puzzle too
            var medal = WRLDZ.UI.MenuV6.AssembledPuzzle.Medallion(artGo.transform, "PuzzleMedallion", 0.08f);
            if (medal != null && _dockCosmos)
            {
                // Q8: the medallion overhangs the button (relative, so the old zoom still grows it with the button) and rides
                // down so the drawn puzzle's middle sits on the button's
                var mr = medal.rectTransform;
                var over = (CosmosPuzzleMedalPx / CosmosPuzzleBoxPx - 1f) * .5f;
                var down = (MedalPuzzleMid - .5f) * CosmosPuzzleMedalPx / CosmosPuzzleBoxPx;
                mr.anchorMin = new Vector2(-over, -over - down);
                mr.anchorMax = new Vector2(1f + over, 1f + over - down);
                mr.offsetMin = Vector2.zero;
                mr.offsetMax = Vector2.zero;
            }

            if (medal != null) StartCoroutine(RetireEyeChrome(medal));

            var menuBtn = artGo.GetComponent<Button>();
            menuBtn.targetGraphic = _mainMenuImg;
            menuBtn.transition = Selectable.Transition.None;
            menuBtn.onClick.AddListener(() => ToggleMainMenu(root));
            if (_dockCosmos)
            {
                var feel = artGo.AddComponent<DockIconFeel>();
                feel.Tint = false;   // the owner's Eye keeps its own pixels
                feel.Lift = .05f;
                // Q8 review: the drawn puzzle is wider than its 164 px box (.54-.72 of the 352 px medallion over a turn): a clear
                // pad as wide as its widest, the box's height (inside the band); the click bubbles to the Button
                var pad = new GameObject("HitPad", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                pad.transform.SetParent(artGo.transform, false);
                pad.sprite = UiFoundation.WhiteSprite();
                pad.color = new Color(0f, 0f, 0f, 0f);
                pad.raycastTarget = true;
                var pr = pad.rectTransform;
                pr.anchorMin = pr.anchorMax = new Vector2(.5f, .5f);
                pr.pivot = new Vector2(.5f, .5f);
                pr.sizeDelta = new Vector2(Mathf.Round(CosmosPuzzleMedalPx * .75f), CosmosPuzzleBoxPx);
            }

            menuGo.transform.SetAsLastSibling();

            BuildEyeMenu(root, account);
            RelayoutDeckChipAndEye();
            StartCoroutine(RelayoutDeckChipAndEyeNextFrame());
        }

        System.Collections.IEnumerator RelayoutDeckChipAndEyeNextFrame()
        {
            for (var i = 0; i < 8; i++)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                RelayoutDeckChipAndEye();
                if (_eyeRt != null && _eyeRt.anchoredPosition.x > 32f)
                {
                    EnsureDockSky();
                    yield break;
                }
            }

            EnsureDockSky();
        }

        void PlaceMenuGlass(bool menuOpen)
        {
            if (_menuGlass == null) return;
            var rt = _menuGlass.rectTransform;
            float y1 = menuOpen ? MenuGlassOpenY1 : _menuGlassClosedY1;
            GoTheme.Place(rt, MenuGlassX0, MenuGlassY0, MenuGlassX1, y1);
            ApplyMenuGlassSprite(menuOpen);
            _menuGlass.raycastTarget = menuOpen;
        }

        /// <summary>
        /// Closed HUD is the dock lip. Open Eye is an opaque slate so dest
        /// tiles read as a grid — map NPCs never show through.
        /// </summary>
        void ApplyMenuGlassSprite(bool eyeOpen)
        {
            if (_menuGlass == null) return;
            var ol = _menuGlass.GetComponent<Outline>();
            if (eyeOpen)
            {
                HubChrome.QuietFill(_menuGlass, new Color(0.03f, 0.035f, 0.08f, 0.94f), DuelystUi.Cyan);
                HubChrome.RiftWash(_menuGlass.transform);
                _menuGlass.raycastTarget = true;
                return;
            }

            if (_dockCosmos)
            {
                PaintCosmosDock();
                return;
            }

            var bar = ImagineAssets.BarBottom();
            if (bar != null)
            {
                HubChrome.HideFilament(_menuGlass.transform);
                _menuGlass.sprite = bar;
                _menuGlass.type = bar.border.sqrMagnitude > 0.1f ? Image.Type.Sliced : Image.Type.Simple;
                _menuGlass.color = Color.white;
                if (ol != null) ol.enabled = false;
                return;
            }

            HubChrome.QuietFill(_menuGlass, new Color(0.03f, 0.04f, 0.08f, 0.62f), DuelystUi.Cyan);
            if (ol != null) ol.enabled = false;
        }

        // ------------------------------------------------------------------ Q5d: the dock in the universe style

        /// <summary>Q5d: the dock as a cosmos glass slate: the gold rim, the faint inner line, cut corners, no ticks (its window
        /// of the universe comes once the band has its height: <see cref="EnsureDockSky"/>). Idempotent: every relayout
        /// re-places the glass.</summary>
        void PaintCosmosDock()
        {
            HubChrome.HideFilament(_menuGlass.transform);
            _menuGlass.sprite = UiFoundation.WhiteSprite();
            _menuGlass.type = Image.Type.Simple;
            _menuGlass.color = new Color(0f, 0f, 0f, 0f);
            var ol = _menuGlass.GetComponent<Outline>();
            if (ol != null) ol.enabled = false;
            var t = _menuGlass.transform.Find("CosmosDock");
            WRLDZ.UI.MenuV6.CosmosPlate plate = null;
            if (t != null) plate = t.GetComponent<WRLDZ.UI.MenuV6.CosmosPlate>();
            if (plate == null)
            {
                var go = new GameObject("CosmosDock", typeof(RectTransform), typeof(CanvasRenderer), typeof(WRLDZ.UI.MenuV6.CosmosPlate),
                    typeof(LayoutElement));
                go.transform.SetParent(_menuGlass.transform, false);
                go.transform.SetAsFirstSibling();
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                WrldzTheme.Stretch(go.GetComponent<RectTransform>());
                plate = go.GetComponent<WRLDZ.UI.MenuV6.CosmosPlate>();
                plate.raycastTarget = false;
            }

            plate.Look = WRLDZ.UI.MenuV6.CosmosPlate.Style.Glass;
            plate.Chamfer = DockChamfer;
            plate.RimPx = DockRimPx;
            plate.SetVerticesDirty();
        }

        const float DockChamfer = 18f, DockRimPx = 2.2f;

        /// <summary>Q5d: the dock's window of the universe (the map sheets' SlateSky: the ground, the nebula, the stars, the two
        /// constellation lanes, two Tesla cracks), inside the rim, under the dock's objects; the crest is the dock's own Eye.</summary>
        void EnsureDockSky()
        {
            if (!_dockCosmos || _menuGlass == null || _dockSky != null) return;
            var r = _menuGlass.rectTransform.rect;
            if (r.width < 64f || r.height < 64f) return;   // not laid out yet: the sky would build on a stand-in stage
            var plate = _menuGlass.transform.Find("CosmosDock");
            var port = WRLDZ.UI.MenuV6.SanctuaryPaint.Lay(_menuGlass.transform) == WRLDZ.UI.MenuV6.MenuLayoutKind.Portrait;
            _dockSky = WRLDZ.UI.MenuV6.CosmosPaint.SlateSky(_menuGlass.rectTransform, plate, 1f, port, (DockChamfer + 2f * DockRimPx) * .5f + 3f, crest: false);
            // Q5e: the constellation lanes stay on the big sheets; on the dock's thin band they read as smudges
            var sky = _dockSky != null ? _dockSky.GetComponentInChildren<WRLDZ.UI.MenuV6.CosmosSky>(true) : null;
            if (sky != null)
            {
                if (sky.Figures != null) Destroy(sky.Figures.gameObject);
                if (sky.Figures2 != null) Destroy(sky.Figures2.gameObject);
                foreach (var n in new[] { "ConstellationGhost0", "ConstellationGhost1" })
                {
                    var g = sky.transform.Find(n);
                    if (g != null) Destroy(g.gameObject);
                }
            }
        }

        /// <summary>Q5d: a dock object's name in the anime lettering, its feel, and a finger-sized hit pad.</summary>
        void DressDockObject(RectTransform nav, Image art, string word, float phase)
        {
            if (nav == null || art == null) return;
            var feel = art.gameObject.AddComponent<DockIconFeel>();
            feel.Float = true;
            feel.Phase = phase;
            // Q8 review: the art's square is now sized by its ink and reaches past the band's top and over its neighbour; only
            // the pad (inside the band) takes the taps
            art.raycastTarget = false;
            var pad = new GameObject("HitPad", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            pad.transform.SetParent(art.transform, false);
            pad.sprite = UiFoundation.WhiteSprite();
            pad.color = new Color(0f, 0f, 0f, 0f);
            pad.raycastTarget = true;   // the click reaches the Button on the art (its parent)
            var pr = pad.rectTransform;
            pr.anchorMin = pr.anchorMax = new Vector2(.5f, .5f);
            pr.pivot = new Vector2(.5f, .5f);
            // Four side buttons share the band. A 180 px pad overlaps COMPASS and SETTINGS.
            pr.sizeDelta = new Vector2(128f, 160f);
            var longWord = word.Length > 6;
            var labelPx = longWord ? 16 : 22;
            var lab = GoTheme.Label(nav, "Label", word, labelPx, Color.white, TextAnchor.MiddleCenter, bold: true);
            WRLDZ.UI.MenuV6.AnimeType.Title(lab, labelPx, longWord ? 1.15f : 1.6f, tracking: longWord ? 0.35f : 1.1f);
            lab.alignment = TextAnchor.MiddleCenter;
            lab.raycastTarget = false;
            var lr = lab.rectTransform;
            lr.anchorMin = lr.anchorMax = new Vector2(.5f, .5f);
            lr.pivot = new Vector2(.5f, .5f);
            lr.sizeDelta = new Vector2(longWord ? 132f : 148f, 32f);
        }

        /// <summary>Q5d: a dock object's name under it on the band, and its hit pad over the band's height. Q8: both centred
        /// <paramref name="dx"/> from the object's middle (under its ink).</summary>
        static void PlaceDockLabel(RectTransform nav, float labelDy, float padDy, float dx = 0f)
        {
            if (nav == null) return;
            var lab = nav.Find("Label") as RectTransform;
            if (lab != null) lab.anchoredPosition = new Vector2(dx, labelDy);
            foreach (var pad in nav.GetComponentsInChildren<Image>(true))
                if (pad != null && pad.name == "HitPad")
                    pad.rectTransform.anchoredPosition = new Vector2(dx, padDy);
        }

        /// <summary>Q5d: a top-bar orb in the universe style: no Eldritch rune halo, the universe's own object, its pixels
        /// untinted.</summary>
        static void CosmosHudOrb(Button b, Sprite art)
        {
            if (b == null) return;
            b.transition = Selectable.Transition.None;   // the feel lifts it; no colour tint over the art
            var halo = b.transform.Find("RuneHalo");
            if (halo != null) halo.gameObject.SetActive(false);
            if (b.targetGraphic is Image img)
            {
                if (art != null) img.sprite = art;
                img.color = Color.white;
            }

            var feel = b.gameObject.AddComponent<DockIconFeel>();
            feel.Tint = false;
            feel.Lift = .06f;
        }

        /// <summary>Q5d/Q5e: the dock's objects in the universe's art (each null-safe: the caller keeps its map icon).</summary>
        static class DockArt
        {
            /// <summary>The golden deck box (the owner's local render, else the tracked plaque art).</summary>
            public static Sprite Deck() =>
                WRLDZ.UI.MenuV6.MenuV6Art.LocalOr(WRLDZ.UI.MenuV6.MenuV6Art.LocalRoot + "Box/box_rest", WRLDZ.UI.MenuV6.MenuV6Art.Root + "Main/Land/slate/box_fallback");

            /// <summary>The owner's pack as the universe menu shows it (BagStage's icon), else the map icon.</summary>
            public static Sprite Bag()
            {
                var s = WRLDZ.UI.MenuV6.MenuV6Art.Sprite(WRLDZ.UI.MenuV6.BagStage.IconPath);
                if (s == null) s = ImagineAssets.IconBag();
                if (s == null) s = DuelystUi.IconBag();
                return s;
            }

        }

        /// <summary>
        /// The assembled puzzle opens the universe. The map falls back and the puzzle grows (the world zooming out
        /// around it), then the main menu pulls the camera back and the pieces fly to their buttons.
        /// Q8 (owner 2026-11-09: "implement an appropriate transition effect for the world map button on the main menu as the
        /// main menu button on the world map"): the menu's WORLD MAP descent backwards (<see cref="SkyAscent"/>): the map falls
        /// away and tips to a grazing angle while the sky comes down over it, the puzzle rises with the view into the sky,
        /// flashes, and the menu's puzzle flies apart into its buttons. The old grow-and-flash stays for Battery Saver and for
        /// an ascent that cannot build.
        /// </summary>
        IEnumerator EyeToUniverseCo()
        {
            _eyeLeaving = true;
            if (_bag3d != null) _bag3d.Close();
            if (_compassOpen) SetCompassOpen(false);
            var saver = WrldzTheme.BatterySaver;
            if (!saver && (_mapEntering || SkyDescent.Running))
            {
                // the map's own entry (the descent's zoom in, or the plain zoom) lands first: two zooms on one map would fight
                // over its scale (under a second: the descent lets taps through from 1.41 s, its zoom lands at 2.27 s); the
                // puzzle stays pressed meanwhile
                var feel = _eyeRt != null ? _eyeRt.GetComponentInChildren<DockIconFeel>(true) : null;
                if (feel != null) feel.Held = true;
                while (_mapEntering || SkyDescent.Running) yield return null;
                if (feel != null) feel.Held = false;
            }

            var ascent = saver ? null : SkyAscent.Begin(DockMedallion(), LoadUniverseMenu);
            if (ascent != null)
            {
                // the map is read from the ascent each frame (the descent's MapEnterCo backwards); the street duelists' and the
                // player's full-size bodies fade out (from where the entry left them) before the zoom gets going (the descent
                // fades them in after it lands), and the overlay's own puzzle takes the button's place
                var you = PlayerBody.Group(_avatar);
                var youAlpha = _youRest;
                var you0 = you != null ? you.alpha : 1f;
                var street0 = StreetBodies.Current(_mapContent);
                var button = PlayerBody.Group(_eyeRt);
                while (SkyAscent.Running && !SkyAscent.LoadFailed)
                {
                    if (_mapContent != null)
                    {
                        var sc = SkyAscent.MapScale;
                        SetMapZoom(sc, sc * SkyAscent.PitchY, OverworldMapWorld.FarFor(sc, SkyAscent.PitchY, _panTarget));
                    }

                    var bodies = SkyAscent.BodiesAlpha;
                    StreetBodiesAlpha(street0 * bodies);
                    if (you != null) you.alpha = you0 * bodies;
                    if (button != null) button.alpha = SkyAscent.Lifted ? 0f : 1f;
                    yield return null;
                }

                // still here: the menu did not load; the map comes back as it was (under the clearing white)
                SetMapZoom(1f, 1f, 0f);
                StreetBodiesAlpha(1f);
                if (you != null) you.alpha = youAlpha;
                if (button != null) button.alpha = 1f;
                _eyeLeaving = false;
                yield break;
            }

            if (_menuVeil != null)
            {
                _menuVeil.SetActive(true);
                if (_menuVeilCg != null)
                {
                    _menuVeilCg.alpha = 0f;
                    _menuVeilCg.blocksRaycasts = true;
                    // Q9b: under the universe the veil's own alpha is the dim's (CosmosPaint.DimAlpha)
                    StartCoroutine(MenuMotion.Fade(_menuVeilCg, 0f, _dockCosmos ? 1f : 0.78f, 0.55f));
                }
            }

            if (_eyeRt != null) _eyeRt.SetAsLastSibling();
            var parent = _eyeRt != null ? _eyeRt.parent as RectTransform : null;
            var startPos = _eyeRt != null ? _eyeRt.anchoredPosition : Vector2.zero;
            var startSize = _eyeRt != null ? _eyeRt.sizeDelta : new Vector2(PuzzleButtonPx, PuzzleButtonPx);
            var endPos = startPos;
            var endSize = startSize;
            if (parent != null && parent.rect.width > 32f && parent.rect.height > 32f)
            {
                endPos = new Vector2(parent.rect.width * 0.5f, parent.rect.height * 0.46f);
                var s = Mathf.Min(parent.rect.width, parent.rect.height) * 0.56f;
                // Q8: the cosmos button is the puzzle's box with the medallion 352/164 of it; the drawn puzzle ends the size it
                // always did (the medallion .84 of the old box), so its 512 px texture is not blown up
                if (_dockCosmos) s *= .84f * CosmosPuzzleBoxPx / CosmosPuzzleMedalPx;
                endSize = new Vector2(s, s);
            }

            var t = 0f;
            const float zoom = 0.55f;
            while (t < zoom)
            {
                t += Time.unscaledDeltaTime;
                var e = MenuMotion.OutCubic(Mathf.Clamp01(t / zoom));
                if (_eyeRt != null)
                {
                    _eyeRt.anchoredPosition = Vector2.Lerp(startPos, endPos, e);
                    _eyeRt.sizeDelta = Vector2.Lerp(startSize, endSize, e);
                }

                yield return null;
            }

            if (_eyeFlashRt != null)
            {
                _eyeFlashRt.SetAsLastSibling();
                if (_eyeFlashCo != null) StopCoroutine(_eyeFlashCo);
                _eyeFlashCo = StartCoroutine(EyeOpenFlashCo());
            }

            t = 0f;
            while (t < .12f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            LoadUniverseMenu();
            t = 0f;
            while (t < 1.5f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            _eyeLeaving = false;   // still here: the load did not happen (a second tap may try again)
        }

        /// <summary>The universe main menu, opened from this map (one-shot flags: its back key returns here, its puzzle flies
        /// apart from whole).</summary>
        static void LoadUniverseMenu()
        {
            // Q6a: a sign-in bounce loads Boot, not this menu; the one-shot flags would then wait for a later, unrelated menu
            var session = AppSession.Ensure();
            session.RefreshFromStore();
            if (session.IsLoggedIn)
            {
                DuelDiskMenuUI.ReturnToMap = true;
                DuelDiskMenuUI.DisassembleFromMap = true;
            }

            session.GoMainMenu();
        }

        /// <summary>Q8: the dock button's puzzle while it draws (the ascent's puzzle starts there), else null.</summary>
        RectTransform DockMedallion()
        {
            if (_eyeRt == null || !_puzzleOnButton) return null;
            foreach (var raw in _eyeRt.GetComponentsInChildren<RawImage>(false))
                if (raw != null && raw.name == "PuzzleMedallion" && raw.enabled)
                    return raw.rectTransform;
            return null;
        }

        /// <summary>Q5d: a dock object's feel (the universe menu's BagIcon): it lifts and brightens under the pointer, dips on
        /// press, and (the side objects) floats on the band.</summary>
        sealed class DockIconFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
            IPointerUpHandler
        {
            public bool Float, Tint = true;

            /// <summary>Q8: held pressed (the puzzle while its tap waits for the map's entry to land).</summary>
            public bool Held;

            public float Phase, Lift = .08f;
            float _hover, _press, _h, _p;
            RectTransform _rt;
            Image _img;

            void Awake()
            {
                _rt = transform as RectTransform;
                _img = GetComponent<Image>();
            }

            public void OnPointerEnter(PointerEventData e) => _hover = 1f;

            public void OnPointerExit(PointerEventData e)
            {
                _hover = 0f;
                _press = 0f;
            }

            public void OnPointerDown(PointerEventData e) => _press = 1f;
            public void OnPointerUp(PointerEventData e) => _press = 0f;

            void OnDisable()
            {
                _hover = _press = _h = _p = 0f;
                if (_rt != null) _rt.localScale = Vector3.one;
            }

            void Update()
            {
                if (_rt == null) return;
                var k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f);
                _h += (_hover - _h) * k;
                _p += ((Held ? 1f : _press) - _p) * k;
                var s = 1f + Lift * _h - .06f * _p;
                _rt.localScale = new Vector3(s, s, 1f);
                if (Tint && _img != null)
                {
                    var c = .92f * (1f + .18f * _h);
                    _img.color = new Color(c, c, c, 1f);
                }

                if (!Float) return;
                if (WrldzTheme.BatterySaver)
                {
                    _rt.anchoredPosition = Vector2.zero;
                    _rt.localRotation = Quaternion.identity;
                    return;
                }

                var t = WRLDZ.UI.MenuV6.MenuV6Clock.Now + Phase;
                _rt.anchoredPosition = new Vector2(0f, -.5f * WRLDZ.UI.MenuV6.BagIcon.BobAt(t));
                _rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f + .4f + Phase) * 2f);
            }
        }

        static Material MakeEyeLightMaterial()
        {
            // UI/Default keeps circular PNG alpha. Particle additive stretched the slot rect.
            var sh = Shader.Find("UI/Default");
            if (sh == null) return null;
            var mat = new Material(sh) { name = "EyeLightUi" };
            if (mat.HasProperty("_SrcBlend"))
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend"))
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            return mat;
        }

        /// <summary>
        /// Trainer badge on the bottom-left of the menu bar — same family as the
        /// Millennium Eye: glass circle, gold pip, XP chord. Tap opens avatar.
        /// </summary>
        void BuildBottomProfile(Transform root, LocalAccountStore.Account account)
        {
            var go = new GameObject("GoProfile", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            var rt = go.GetComponent<RectTransform>();
            _profileRt = rt;
            rt.anchorMin = new Vector2(0.038f, 0f);
            rt.anchorMax = new Vector2(0.038f, 0f);
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(154f, 154f);

            var frame = go.GetComponent<Image>();
            frame.sprite = DuelystUi.BtnCircle() ?? GoTheme.OrbProfile() ?? UiFoundation.WhiteSprite();
            frame.preserveAspect = true;
            frame.color = Color.white;
            frame.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = frame;
            btn.transition = Selectable.Transition.ColorTint;
            var cols = btn.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(1.05f, 1.02f, 0.9f, 1f);
            cols.pressedColor = new Color(0.88f, 0.82f, 0.65f, 1f);
            cols.selectedColor = Color.white;
            cols.colorMultiplier = 1f;
            cols.fadeDuration = 0.08f;
            btn.colors = cols;
            btn.onClick.AddListener(() =>
            {
                FreeUiKit.PlaySelect();
                SetMenuOpen(false);
                OpenAvatarMenus();
            });

            var shadow = new GameObject("BadgeShadow", typeof(RectTransform), typeof(Image));
            shadow.transform.SetParent(go.transform, false);
            shadow.transform.SetAsFirstSibling();
            var srt = shadow.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.12f, -0.08f);
            srt.anchorMax = new Vector2(0.88f, 0.20f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            var sImg = shadow.GetComponent<Image>();
            sImg.sprite = UiFoundation.WhiteSprite();
            sImg.color = new Color(0f, 0f, 0f, 0.38f);
            sImg.raycastTarget = false;

            var clip = new GameObject("FaceClip", typeof(RectTransform), typeof(Image), typeof(Mask));
            clip.transform.SetParent(go.transform, false);
            GoTheme.Place(clip.GetComponent<RectTransform>(), 0.16f, 0.16f, 0.84f, 0.84f);
            var clipImg = clip.GetComponent<Image>();
            clipImg.sprite = DuelystUi.BtnCircle() ?? UiFoundation.WhiteSprite();
            clipImg.preserveAspect = true;
            clipImg.color = Color.white;
            clipImg.raycastTarget = false;
            clip.GetComponent<Mask>().showMaskGraphic = false;

            _hudPortrait = AvatarPortraitView.CreateFullBodyFill(clip.transform, hideBackground: true, badgeCrop: true);
            _hudPortrait.Apply(account != null ? account.GetAvatarOrDefault() : AvatarAppearance.Default());

            var pip = new GameObject("LevelPip", typeof(RectTransform));
            pip.transform.SetParent(go.transform, false);
            GoTheme.Place(pip.GetComponent<RectTransform>(), 0.62f, 0.02f, 0.98f, 0.38f);
            var disc = DuelystUi.BtnCircle() ?? UiFoundation.WhiteSprite();
            var ring = new GameObject("Ring", typeof(RectTransform), typeof(Image));
            ring.transform.SetParent(pip.transform, false);
            GoTheme.Stretch(ring.GetComponent<RectTransform>());
            var ringImg = ring.GetComponent<Image>();
            ringImg.sprite = disc;
            ringImg.preserveAspect = true;
            ringImg.color = DuelystUi.Cyan;
            ringImg.raycastTarget = false;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(pip.transform, false);
            GoTheme.Place(fill.GetComponent<RectTransform>(), 0.12f, 0.12f, 0.88f, 0.88f);
            var fillImg = fill.GetComponent<Image>();
            fillImg.sprite = disc;
            fillImg.preserveAspect = true;
            fillImg.color = new Color(0.08f, 0.14f, 0.24f, 1f);
            fillImg.raycastTarget = false;

            var lv = account?.progress != null ? Mathf.Max(1, account.progress.level) : _spiritRank;
            _rankLabel = GoTheme.Label(pip.transform, "Lv", lv.ToString(), 15, Color.white,
                TextAnchor.MiddleCenter, bold: true);
            _rankLabel.resizeTextForBestFit = true;
            _rankLabel.resizeTextMinSize = 10;
            _rankLabel.resizeTextMaxSize = 16;
            GoTheme.Place(_rankLabel.rectTransform, 0.12f, 0.12f, 0.88f, 0.88f);

            _soulBadge = SoulBadgeView.Create(go.transform);
            GoTheme.Place(_soulBadge.GetComponent<RectTransform>(), -0.04f, 0.62f, 0.36f, 1.02f);
            _soulBadge.Bind(account?.progress);

            var xpSlot = new GameObject("XpSlot", typeof(RectTransform));
            xpSlot.transform.SetParent(go.transform, false);
            GoTheme.Place(xpSlot.GetComponent<RectTransform>(), 0.16f, 0.00f, 0.84f, 0.10f);
            BuildXpBar(xpSlot.transform, account, compact: true);

            if (_dockCosmos) DressCosmosProfile(btn, shadow, clipImg, ringImg, fillImg);
            go.transform.SetAsLastSibling();
        }

        /// <summary>
        /// Q9b (owner 2026-11-10: "upgrading the remaining menus to be consistent with the new style"): the trainer ring as
        /// the universe header's avatar ring: a glass disc in a thin gold rim that lights under the pointer (the frame is a
        /// white disc the button tints), no black box under it (as Q5d's EyeShadow / DeckShadow), the level pip a gold coin with
        /// the anime numerals in ink, the soul count in the caption face, and the dock's lift and press (CosmosHudOrb). Every
        /// place stays where it was; the XP track is BuildXpBar's.
        /// </summary>
        void DressCosmosProfile(Button btn, GameObject shadow, Image clip, Image pipRing, Image pipFill)
        {
            if (btn == null) return;
            var round = WRLDZ.UI.MenuV6.SheetDraw.Disc();
            if (shadow != null) shadow.SetActive(false);
            CosmosHudOrb(btn, round);   // the frame is the white disc; the feel lifts it and dips it on press
            var frame = btn.targetGraphic as Image;
            if (frame != null) frame.preserveAspect = true;
            CosmosRimTint(btn, frame);
            CosmosDiscGlass(btn.transform, "RingGlass", .035f, clip != null ? clip.transform : null);
            if (clip != null) clip.sprite = round;   // a clean round face

            // the level coin: the gold plate's dark keyline round a gold face, the numerals in ink with a cream keyline (the
            // universe's gold CTA lettering)
            if (pipRing != null)
            {
                pipRing.sprite = round;
                pipRing.color = new Color(.30f, .16f, .04f, 1f);
            }

            if (pipFill != null)
            {
                pipFill.sprite = round;
                pipFill.color = Color.Lerp(WRLDZ.UI.MenuV6.CosmosPaint.GoldLow, WRLDZ.UI.MenuV6.CosmosPaint.GoldTop, .35f);
                GoTheme.Place(pipFill.rectTransform, .07f, .07f, .93f, .93f);
            }

            if (_rankLabel != null)
            {
                WRLDZ.UI.MenuV6.AnimeType.Title(_rankLabel, 22, 1f, WRLDZ.UI.MenuV6.CosmosPaint.InkBands, tracking: 0f,
                    keyline: WRLDZ.UI.MenuV6.AnimeType.Cream);
                _rankLabel.alignment = TextAnchor.MiddleCenter;
                // the coin fits its number on one line whatever the level (100 shrinks, never wraps to "10" over "0")
                _rankLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
                _rankLabel.verticalOverflow = VerticalWrapMode.Overflow;
                _rankLabel.resizeTextForBestFit = false;
                GoTheme.Place(_rankLabel.rectTransform, .10f, .10f, .90f, .90f);
                FitRankLabel();
            }

            if (_soulBadge != null) _soulBadge.CosmosCount(17);
        }

        /// <summary>Deck orb — same circular family as the Eye, no glow or flash. Tap lists on-hand decks.</summary>
        void BuildDeckSwitcher(Transform overlayRoot)
        {
            const float eyePx = 154f;
            var orbPx = eyePx * 0.8f;

            var go = new GameObject("Nav_MainDeck", typeof(RectTransform));
            var host = _menuGlass != null ? _menuGlass.transform : overlayRoot;
            go.transform.SetParent(host, false);
            _deckSwitchRt = go.GetComponent<RectTransform>();
            _deckSwitchRt.anchorMin = new Vector2(0.5f, 0f);
            _deckSwitchRt.anchorMax = new Vector2(0.5f, 0f);
            _deckSwitchRt.pivot = new Vector2(0.5f, 0.5f);
            _deckSwitchRt.sizeDelta = new Vector2(orbPx, orbPx);
            _deckSwitchRt.anchoredPosition = Vector2.zero;

            var discGo = new GameObject("DeckDisc", typeof(RectTransform), typeof(AspectRatioFitter));
            discGo.transform.SetParent(go.transform, false);
            var discRt = discGo.GetComponent<RectTransform>();
            discRt.anchorMin = Vector2.zero;
            discRt.anchorMax = Vector2.one;
            discRt.offsetMin = Vector2.zero;
            discRt.offsetMax = Vector2.zero;
            discRt.pivot = new Vector2(0.5f, 0.5f);
            var discFit = discGo.GetComponent<AspectRatioFitter>();
            discFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            discFit.aspectRatio = 1f;

            var shadow = new GameObject("DeckShadow", typeof(RectTransform), typeof(Image));
            shadow.transform.SetParent(discGo.transform, false);
            var srt = shadow.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.12f, -0.08f);
            srt.anchorMax = new Vector2(0.88f, 0.22f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            var sImg = shadow.GetComponent<Image>();
            sImg.sprite = UiFoundation.WhiteSprite();
            sImg.color = new Color(0f, 0f, 0f, 0.35f);
            sImg.raycastTarget = false;
            if (_dockCosmos) shadow.SetActive(false);   // Q5d

            var artGo = new GameObject("DeckArt", typeof(RectTransform), typeof(Image), typeof(Button));
            artGo.transform.SetParent(discGo.transform, false);
            GoTheme.Stretch(artGo.GetComponent<RectTransform>());
            var art = artGo.GetComponent<Image>();
            art.sprite = ImagineAssets.IconDeck() ?? DuelystUi.IconDeck() ?? DuelystUi.BtnCircle()
                         ?? UiFoundation.WhiteSprite();
            if (_dockCosmos)
            {
                var box = DockArt.Deck();
                if (box != null) art.sprite = box;
            }
            art.type = Image.Type.Simple;
            art.preserveAspect = true;
            art.color = Color.white;
            art.raycastTarget = true;

            var btn = artGo.GetComponent<Button>();
            btn.targetGraphic = art;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                FreeUiKit.PlaySelect();
                SetMenuOpen(false);
                OpenSystemsMenu(MenuId.DeckCollection);
            });
            if (_dockCosmos) DressDockObject(_deckSwitchRt, art, "DECK", 0f);

            RefreshDeckSwitchLabel();
        }

        void RefreshDeckSwitchLabel()
        {
            RelayoutDeckChipAndEye();
        }

        void RelayoutDeckChipAndEye()
        {
            if (_deckSwitchRt == null) return;
            var glass = _deckSwitchRt.parent as RectTransform;
            if (glass == null) return;
            var hud = glass.parent as RectTransform;
            var hudW = hud != null ? hud.rect.width : glass.rect.width;
            var glassW = glass.rect.width;
            var hudH = hud != null ? hud.rect.height : 0f;
            if (hudW < 32f) hudW = Mathf.Max(32f, Screen.width);
            if (hudH < 32f) hudH = Mathf.Max(32f, Screen.height);
            if (glassW < 32f)
                glassW = Mathf.Max(32f, hudW * (MenuGlassX1 - MenuGlassX0));

            const float insetY = 12f;

            const float orbPx = 154f;
            var deckPx = orbPx * 0.8f;
            if (!_menuOpen && _deckSwitchPop == null)
            {
                var closedPx = orbPx + insetY * 2f + 8f;
                _menuGlassClosedY1 = MenuGlassY0 + closedPx / Mathf.Max(1f, hudH);
                PlaceMenuGlass(false);
                Canvas.ForceUpdateCanvases();
            }

            // Orb / profile / Eye stay on the closed band even when the glass grows
            // for the on-hand list.
            var barH = (_menuGlassClosedY1 - MenuGlassY0) * hudH;
            glassW = glass.rect.width > 16f ? glass.rect.width : (MenuGlassX1 - MenuGlassX0) * hudW;
            var midY = barH * 0.5f;

            var sidePx = orbPx * 0.62f;
            if (_dockCosmos)
            {
                // Q5d: the objects ride a little high so their names sit under them on the band. Q8 (owner 2026-11-09:
                // "Increase these button sizes to better match the height of the menu bar"): each object is sized by its drawn
                // art (DockInk), not its padded square: about 112 px tall in the 186 px band (61-75 px before)
                var inkY = barH * DockInkMid;
                PlaceDockObject(_deckSwitchRt, -glassW * 0.40f, inkY, barH * .17f, midY);
                PlaceDockObject(_bagRt, -glassW * 0.24f, inkY, barH * .17f, midY);
                PlaceDockObject(_compassRt, glassW * 0.24f, inkY, barH * .17f, midY);
                PlaceDockObject(_settingsRt, glassW * 0.40f, inkY, barH * .17f, midY);
            }
            else
            {
                PlaceGlassOrb(_deckSwitchRt, -glassW * 0.40f, midY, deckPx);
                PlaceGlassOrb(_bagRt, -glassW * 0.24f, midY, sidePx);
                PlaceGlassOrb(_compassRt, glassW * 0.24f, midY, sidePx);
                PlaceGlassOrb(_settingsRt, glassW * 0.40f, midY, sidePx);
            }

            // Trainer ring: top-left, same job as the GO profile bubble.
            if (_profileRt != null)
            {
                _profileRt.anchorMin = new Vector2(0f, 1f);
                _profileRt.anchorMax = new Vector2(0f, 1f);
                _profileRt.pivot = new Vector2(0f, 1f);
                _profileRt.anchoredPosition = new Vector2(16f, -16f);
                _profileRt.sizeDelta = new Vector2(112f, 112f);
                if (_dockCosmos)
                {
                    // Q9b: the same spot, pivoted on its middle, so the dock's hover lift (DockIconFeel) grows the ring about
                    // its centre, not its corner
                    _profileRt.pivot = new Vector2(.5f, .5f);
                    _profileRt.anchoredPosition = new Vector2(16f + 56f, -16f - 56f);
                }
            }

            PlaceStoryButton();   // Q9j: over the band's right end, wherever the band now is

            if (_eyeRt == null || _eyeLeaving) return;
            _eyeRt.anchorMin = Vector2.zero;
            _eyeRt.anchorMax = Vector2.zero;
            _eyeRt.pivot = new Vector2(0.5f, 0.5f);
            _eyeRt.sizeDelta = new Vector2(PuzzleBoxPx, PuzzleBoxPx);
            var puzzleY = MenuGlassY0 * hudH + midY;
            var clearance = puzzleY - PuzzleBoxPx * 0.5f;
            if (clearance < 6f) puzzleY += 6f - clearance;
            _eyeRt.anchoredPosition = new Vector2(
                MenuGlassX0 * hudW + glassW * 0.5f,
                puzzleY);
        }

        static void PlaceGlassOrb(RectTransform rt, float x, float y, float size)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>Q8: a dock object whose drawn art (its sprite's ink) is at most <see cref="DockInkW"/> x <see cref="DockInkH"/>,
        /// its middle at (<paramref name="x"/>, <paramref name="inkY"/>); its name under the ink at <paramref name="labelY"/>,
        /// its hit pad over the ink, centred on the band's <paramref name="padY"/> (band px from the glass's bottom).</summary>
        static void PlaceDockObject(RectTransform nav, float x, float inkY, float labelY, float padY)
        {
            if (nav == null) return;
            var btn = nav.GetComponentInChildren<Button>(true);
            var art = btn != null ? btn.targetGraphic as Image : null;
            var fit = DockInk.Fit(art != null ? art.sprite : null, DockInkW, DockInkH);
            var navX = x - fit.Offset.x;
            var navY = inkY - fit.Offset.y;
            PlaceGlassOrb(nav, navX, navY, fit.Side);
            PlaceDockLabel(nav, labelY - navY, padY - navY, fit.Offset.x);
            foreach (var pad in nav.GetComponentsInChildren<Image>(true))
                if (pad != null && pad.name == "HitPad")
                    pad.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(fit.Ink.x + 16f, 128f, 156f), 160f);
        }

        /// <summary>
        /// Q8: the dock's pictures measured by their ink, the part of each sprite with alpha over 32, as a rect of fractions of
        /// the sprite from its bottom left. The universe's own pictures are measured offline (their textures are not readable;
        /// q8/ink.py over the PNGs); a readable texture (the map's streamed icons) is measured here once; anything else counts
        /// as all ink (the old square fit).
        /// </summary>
        static class DockInk
        {
            static readonly Dictionary<string, Rect> Known = new()
            {
                { "box_rest", new Rect(.0067f, 0f, .9200f, .7617f) },
                { "box_fallback", new Rect(.0100f, 0f, .9000f, .7695f) },
                { "bag_icon", new Rect(.2383f, .1309f, .5801f, .6914f) },
                { "ring_ring", new Rect(.0931f, .0931f, .8139f, .8333f) },
                // Q9j: the chapter row's pyramid meter (Main/Land|Port/slate/meter/meter_n0..8; land and port averaged, within
                // .015 of each other)
                { "meter_n0", new Rect(.1325f, .1106f, .7996f, .7383f) },
                { "meter_n1", new Rect(.1325f, .1106f, .7996f, .7383f) },
                { "meter_n2", new Rect(.1363f, .1106f, .7958f, .7383f) },
                { "meter_n3", new Rect(.1363f, .1106f, .7845f, .7212f) },
                { "meter_n4", new Rect(.1363f, .1106f, .7845f, .7212f) },
                { "meter_n5", new Rect(.1363f, .1106f, .7845f, .7212f) },
                { "meter_n6", new Rect(.1363f, .1106f, .7845f, .7212f) },
                { "meter_n7", new Rect(.1363f, .1106f, .7845f, .7212f) },
                { "meter_n8", new Rect(.1363f, .1106f, .7845f, .7212f) }
            };

            static readonly Dictionary<Sprite, Rect> Measured = new();

            public static Rect Of(Sprite s)
            {
                var all = new Rect(0f, 0f, 1f, 1f);
                if (s == null) return all;
                if (Known.TryGetValue(s.name, out var k)) return k;
                if (Measured.TryGetValue(s, out var m)) return m;
                m = all;
                try
                {
                    var tex = s.texture;
                    if (tex != null && tex.isReadable)
                    {
                        var tr = s.textureRect;
                        int x0 = Mathf.RoundToInt(tr.x), y0 = Mathf.RoundToInt(tr.y);
                        int w = Mathf.RoundToInt(tr.width), h = Mathf.RoundToInt(tr.height);
                        var px = tex.GetPixels32();
                        int minX = w, minY = h, maxX = -1, maxY = -1;
                        for (var y = 0; y < h; y++)
                        for (var xx = 0; xx < w; xx++)
                        {
                            if (px[(y0 + y) * tex.width + x0 + xx].a <= 32) continue;
                            if (xx < minX) minX = xx;
                            if (xx > maxX) maxX = xx;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }

                        if (maxX >= minX && w > 0 && h > 0)
                            m = new Rect((float)minX / w, (float)minY / h, (float)(maxX - minX + 1) / w, (float)(maxY - minY + 1) / h);
                    }
                }
                catch
                {
                    m = all;
                }

                Measured[s] = m;
                return m;
            }

            public struct Fitted
            {
                /// <summary>The square box's side; the ink's centre from the box's centre; the ink's drawn size (px).</summary>
                public float Side;
                public Vector2 Offset, Ink;
            }

            /// <summary>The square box that draws <paramref name="s"/> (preserveAspect) with its ink at most
            /// <paramref name="maxW"/> x <paramref name="maxH"/>.</summary>
            public static Fitted Fit(Sprite s, float maxW, float maxH)
            {
                var ink = Of(s);
                var aspect = s != null && s.rect.height > 0f ? s.rect.width / s.rect.height : 1f;
                // the picture drawn in a unit box: its long side fills it
                var dw = aspect >= 1f ? 1f : aspect;
                var dh = aspect >= 1f ? 1f / aspect : 1f;
                var side = Mathf.Min(maxW / Mathf.Max(.05f, ink.width * dw), maxH / Mathf.Max(.05f, ink.height * dh));
                return new Fitted
                {
                    Side = side,
                    Offset = new Vector2((ink.center.x - .5f) * dw * side, (ink.center.y - .5f) * dh * side),
                    Ink = new Vector2(ink.width * dw * side, ink.height * dh * side)
                };
            }
        }

        void BuildDockOrb(Transform parent, string name, Sprite icon, System.Action action, out RectTransform rt)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            rt = go.GetComponent<RectTransform>();

            var artGo = new GameObject("Art", typeof(RectTransform), typeof(Image), typeof(Button));
            artGo.transform.SetParent(go.transform, false);
            GoTheme.Stretch(artGo.GetComponent<RectTransform>());
            var art = artGo.GetComponent<Image>();
            art.sprite = icon ?? DuelystUi.BtnCircle() ?? UiFoundation.WhiteSprite();
            art.type = Image.Type.Simple;
            art.preserveAspect = true;
            art.color = Color.white;
            art.raycastTarget = true;
            var btn = artGo.GetComponent<Button>();
            btn.targetGraphic = art;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                FreeUiKit.PlaySelect();
                SetMenuOpen(false);
                action?.Invoke();
            });
            if (_dockCosmos)
            {
                var word = name == "Nav_Bag" ? "BAG" : name.Replace("Nav_", "").ToUpperInvariant();
                var phase = name == "Nav_Bag" ? 1.1f : name == "Nav_Compass" ? 2.2f : 3.1f;
                DressDockObject(rt, art, word, phase);
            }
        }

        // ------------------------------------------------------------------ Q9j: the map's STORY button

        /// <summary>Q9j: STORY's drawn art at most this wide and tall (a notch under the dock objects' <see cref="DockInkW"/> x
        /// <see cref="DockInkH"/>, so the dock stays the main row); its caption's middle this far over the closed band's top
        /// (the caption box is 32 tall: 14 clear of the band).</summary>
        const float StoryInkW = 128f, StoryInkH = 96f, StoryCaptionGap = 30f;

        /// <summary>
        /// Q9j (Q9h took STORY &amp; SEASON and CHALLENGES off the main menu; Pokémon GO keeps its quests and storyline on one map
        /// button at the lower right, over Nearby, marked when a reward is ready; GDD:413 and UI_SPEC.md:83 "[STORY] → Story &amp;
        /// Season"): STORY over the dock's right end. Under the universe it is a dock object (the main menu's chapter-row pyramid
        /// meter, its pieces the story's cleared stages; its name under it in the dock's lettering; the float and the hover
        /// lift); under the Stone the plain story icon. A gold coin on it counts CHALLENGES' rewards ready to claim.
        /// </summary>
        void BuildStoryButton(Transform root)
        {
            var go = new GameObject("Nav_Story", typeof(RectTransform));
            go.transform.SetParent(root, false);
            _storyRt = go.GetComponent<RectTransform>();
            _storyRt.anchorMin = Vector2.zero;
            _storyRt.anchorMax = Vector2.zero;
            _storyRt.pivot = new Vector2(.5f, .5f);
            _storyPort = HudPort(_storyRt);

            var artGo = new GameObject("Art", typeof(RectTransform), typeof(Image), typeof(Button));
            artGo.transform.SetParent(go.transform, false);
            GoTheme.Stretch(artGo.GetComponent<RectTransform>());
            _storyArt = artGo.GetComponent<Image>();
            _storyArt.type = Image.Type.Simple;
            _storyArt.preserveAspect = true;
            _storyArt.color = Color.white;
            _storyArt.raycastTarget = true;
            var btn = artGo.GetComponent<Button>();
            btn.targetGraphic = _storyArt;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                FreeUiKit.PlaySelect();
                SetMenuOpen(false);
                OpenStoryFromMap();
            });
            if (_dockCosmos) DressDockObject(_storyRt, _storyArt, "STORY", 4.0f);
            BuildStoryBadge(artGo.transform);
            _storyPieces = -1;
            RefreshStoryBadge();   // the meter's pieces (its sprite) and the coin
            PlaceStoryButton();
        }

        /// <summary>Q9j: CHALLENGES at once when a reward is ready (its BACK returns to STORY &amp; SEASON, as from STORY's row),
        /// else STORY &amp; SEASON (the read-only log, with its CHALLENGES row); through the map's own sheet path.</summary>
        void OpenStoryFromMap()
        {
            RefreshStoryBadge();   // the count as of this tap
            if (_storyReady > 0)
            {
                EnsureMenuShell().ChallengesBackToStory();
                OpenSystemsMenu(MenuId.Challenges);
            }
            else
                OpenSystemsMenu(MenuId.StorySeason);
        }

        /// <summary>Q9j: the ready coin: under the universe the trainer ring's level coin (a dark keyline round a gold face, the
        /// numerals in the display face, ink with a cream keyline); under the Stone the level pip's look in gold. Hidden at 0.
        /// </summary>
        void BuildStoryBadge(Transform art)
        {
            var go = new GameObject("ReadyBadge", typeof(RectTransform));
            go.transform.SetParent(art, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(40f, 40f);
            var round = _dockCosmos ? WRLDZ.UI.MenuV6.SheetDraw.Disc() : null;
            if (round == null) round = DuelystUi.BtnCircle() ?? UiFoundation.WhiteSprite();

            Image Disc(string n, Color c, float inset)
            {
                var img = new GameObject(n, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                img.transform.SetParent(rt, false);
                GoTheme.Place(img.rectTransform, inset, inset, 1f - inset, 1f - inset);
                img.sprite = round;
                img.preserveAspect = true;
                img.color = c;
                img.raycastTarget = false;
                return img;
            }

            if (_dockCosmos)
            {
                Disc("Rim", new Color(.30f, .16f, .04f, 1f), 0f);
                Disc("Face", Color.Lerp(WRLDZ.UI.MenuV6.CosmosPaint.GoldLow, WRLDZ.UI.MenuV6.CosmosPaint.GoldTop, .35f), .07f);
                _storyBadgeN = GoTheme.Label(rt, "N", "0", 22, Color.white, TextAnchor.MiddleCenter, bold: true);
                WRLDZ.UI.MenuV6.AnimeType.Title(_storyBadgeN, 22, 1f, WRLDZ.UI.MenuV6.CosmosPaint.InkBands, tracking: 0f,
                    keyline: WRLDZ.UI.MenuV6.AnimeType.Cream);
            }
            else
            {
                Disc("Rim", DuelystUi.GoldHot, 0f);
                Disc("Face", new Color(0.08f, 0.14f, 0.24f, 1f), .12f);
                _storyBadgeN = GoTheme.Label(rt, "N", "0", 16, Color.white, TextAnchor.MiddleCenter, bold: true);
            }

            _storyBadgeN.alignment = TextAnchor.MiddleCenter;
            _storyBadgeN.horizontalOverflow = HorizontalWrapMode.Overflow;
            _storyBadgeN.verticalOverflow = VerticalWrapMode.Overflow;
            _storyBadgeN.resizeTextForBestFit = false;
            _storyBadgeN.raycastTarget = false;
            GoTheme.Place(_storyBadgeN.rectTransform, .10f, .10f, .90f, .90f);
            _storyBadge = go;
            go.SetActive(false);
        }

        /// <summary>Q9j: CHALLENGES' ready count and the story's pieces, read now (the map's build, a closed map sheet, the app's
        /// focus, a tap; never per frame): the coin shows the count when there is one, the meter its pieces.</summary>
        void RefreshStoryBadge()
        {
            if (_storyRt == null) return;
            PlayerProgress p = null;
            var ready = 0;
            try
            {
                var acc = AppSession.Ensure()?.Account;
                acc?.EnsureProgress();
                p = acc?.progress;
                ready = SystemsSheets.ChallengesReadyCount(p);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[WRLDZ] STORY badge: " + ex.Message);
            }

            _storyReady = Mathf.Max(0, ready);
            if (_storyBadge != null)
            {
                var show = _storyReady > 0;
                if (show && _storyBadgeN != null)
                {
                    _storyBadgeN.text = Mathf.Min(_storyReady, 99).ToString();
                    var w = _storyBadgeN.rectTransform.rect.width;
                    WRLDZ.UI.MenuV6.TextFx.FitWidth(_storyBadgeN, w > 2f ? w : 30f, 9);
                }

                if (_storyBadge.activeSelf != show) _storyBadge.SetActive(show);
            }

            var pieces = StoryMeterPieces(p);
            if (pieces == _storyPieces) return;
            _storyPieces = pieces;
            if (_storyArt != null) _storyArt.sprite = StoryArt();
            PlaceStoryButton();
        }

        /// <summary>Q9j: the chapter row's meter pieces as the main menu reads them (MenuV6Data.ReadStory: round(8 × cleared
        /// stages / all stages)).</summary>
        static int StoryMeterPieces(PlayerProgress p)
        {
            if (p == null) return 0;
            try
            {
                var stages = StoryCampaignService.Stages();
                int total = 0, cleared = 0;
                for (var i = 0; i < stages.Count; i++)
                {
                    if (stages[i] == null || string.IsNullOrEmpty(stages[i].id)) continue;
                    total++;
                    if (StoryCampaignService.IsCleared(p, stages[i].id)) cleared++;
                }

                return total > 0 ? Mathf.Clamp((int)System.Math.Floor(8.0 * cleared / total + 0.5), 0, 8) : 0;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>Q9j: under the universe the meter for this layout (Main/Land|Port/slate/meter/meter_n{pieces}), else the
        /// story icon in the universe's gold; under the Stone the plain story icon.</summary>
        Sprite StoryArt()
        {
            Sprite s = null;
            if (_dockCosmos)
            {
                var n = Mathf.Clamp(_storyPieces, 0, 8);
                s = WRLDZ.UI.MenuV6.MenuV6Art.Sprite(WRLDZ.UI.MenuV6.MenuV6Art.Root + "Main/" + (_storyPort ? "Port" : "Land") +
                                                    "/slate/meter/meter_n" + n);
                if (s == null) s = DuelUI.GoldIcon(ImagineAssets.IconStory());
            }

            if (s == null) s = ImagineAssets.IconStory();
            if (s == null) s = DuelystUi.BtnCircle();
            return s != null ? s : UiFoundation.WhiteSprite();
        }

        /// <summary>
        /// Q9j: STORY's place in the HUD's canvas units (the dock's own: the 186 tall band, its objects by their ink): centred
        /// over SETTINGS (.40 of the band's width right of its middle), its caption's middle <see cref="StoryCaptionGap"/> over
        /// the closed band's top, its art over the caption as a dock object's (~20 from the caption's middle to the ink); under
        /// the Stone a side orb's square 12 over the band. Every dock relayout re-runs it, and so does a HUD size change
        /// (<see cref="TickStoryButton"/>).
        /// </summary>
        void PlaceStoryButton()
        {
            if (_storyRt == null) return;
            var hud = _storyRt.parent as RectTransform;
            if (hud == null) return;
            var hudW = hud.rect.width > 32f ? hud.rect.width : Mathf.Max(32f, Screen.width);
            var hudH = hud.rect.height > 32f ? hud.rect.height : Mathf.Max(32f, Screen.height);
            _storyPlacedFor = hud.rect.size;
            var port = HudPort(_storyRt);
            if (port != _storyPort)
            {
                _storyPort = port;
                if (_storyArt != null) _storyArt.sprite = StoryArt();   // the meter drawn for this layout
            }

            var glassW = (MenuGlassX1 - MenuGlassX0) * hudW;
            var x = MenuGlassX0 * hudW + glassW * (.5f + .40f);   // SETTINGS' middle (RelayoutDeckChipAndEye)
            // Q9j: over where SETTINGS actually is (a resize re-places STORY, not the dock: a fresh middle would drift off it)
            if (_settingsRt != null)
            {
                var c = hud.InverseTransformPoint(_settingsRt.TransformPoint(_settingsRt.rect.center));
                x = c.x - hud.rect.xMin;
            }
            var top = _menuGlassClosedY1 * hudH;                 // the closed band's top

            void Seat(float cx, float cy, float side)
            {
                _storyRt.anchorMin = Vector2.zero;
                _storyRt.anchorMax = Vector2.zero;
                _storyRt.pivot = new Vector2(.5f, .5f);
                _storyRt.sizeDelta = new Vector2(side, side);
                _storyRt.anchoredPosition = new Vector2(cx, cy);
            }

            void SeatBadge(Vector2 at, float d)
            {
                if (_storyBadge == null) return;
                var br = (RectTransform)_storyBadge.transform;
                br.sizeDelta = new Vector2(d, d);
                br.anchoredPosition = at;
            }

            if (_dockCosmos)
            {
                var fit = DockInk.Fit(_storyArt != null ? _storyArt.sprite : null, StoryInkW, StoryInkH);
                var labelY = top + StoryCaptionGap;
                var inkY = labelY + 20f + fit.Ink.y * .5f;
                var navX = x - fit.Offset.x;
                var navY = inkY - fit.Offset.y;
                Seat(navX, navY, fit.Side);
                // the pad: from 2 under the caption box to just over the ink (taps on the map around it stay the map's)
                var padLo = labelY - 18f;
                var padHi = inkY + fit.Ink.y * .5f + 4f;
                PlaceDockLabel(_storyRt, labelY - navY, (padLo + padHi) * .5f - navY, fit.Offset.x);
                foreach (var pad in _storyRt.GetComponentsInChildren<Image>(true))
                    if (pad != null && pad.name == "HitPad")
                        pad.rectTransform.sizeDelta = new Vector2(Mathf.Max(fit.Ink.x + 16f, 120f), padHi - padLo);
                // the coin on the ink's top right corner (the pyramid's top edge)
                SeatBadge(fit.Offset + new Vector2(fit.Ink.x * .5f - 14f, fit.Ink.y * .5f - 8f), 40f);
            }
            else
            {
                const float side = 154f * .62f;   // the dock's side orbs (RelayoutDeckChipAndEye's sidePx)
                Seat(x, top + 12f + side * .5f, side);
                SeatBadge(new Vector2(side * .34f, side * .34f), 34f);
            }
        }

        /// <summary>Q9j (every frame, flags only): STORY steps aside while NEARBY is up (its plate covers this corner), the Eye's
        /// board or the deck list; it is re-placed when the HUD canvas changes size; the badge is re-read once a map sheet has
        /// closed (the overlay shell hides when it empties).</summary>
        void TickStoryButton()
        {
            if (_storyRt == null) return;
            var show = !_compassOpen && (_compassPop == null || !_compassPop.activeSelf) && !_menuOpen && _deckSwitchPop == null;
            if (_storyRt.gameObject.activeSelf != show) _storyRt.gameObject.SetActive(show);
            var hud = _storyRt.parent as RectTransform;
            if (hud != null && (hud.rect.size - _storyPlacedFor).sqrMagnitude > 1f) PlaceStoryButton();
            var up = _menuShell != null && _menuShell.Root != null && _menuShell.Root.gameObject.activeInHierarchy;
            if (_storySheetUp && !up) RefreshStoryBadge();
            _storySheetUp = up;
        }

        /// <summary>Q9j: back from another app (a day may have turned): STORY's badge is read again.</summary>
        void OnApplicationFocus(bool focus)
        {
            if (focus) RefreshStoryBadge();
        }

        void ToggleDeckSwitchMenu(Transform overlayRoot)
        {
            if (_deckSwitchPop != null)
            {
                CloseDeckSwitchMenu();
                return;
            }

            var acc = AppSession.Ensure()?.Account;
            acc?.EnsureInventory();
            var inv = acc?.inventory;
            inv?.EnsureDeckBoxSlots();
            var hands = inv != null ? inv.OnHandDeckIndices() : new List<int>();

            var hud = overlayRoot as RectTransform;
            if (hud == null) return;
            Canvas.ForceUpdateCanvases();
            _deckSwitchPop = OnHandDeckSwitchMenu.Build(hud, inv, SelectMainDeck);
            PlaceDeckSwitchPop(hud, inv, hands.Count);
            BuildDeckSwitchCatch(overlayRoot);
            PlaceMenuGlass(_menuOpen);
            RelayoutDeckChipAndEye();
            if (_deckSwitchPop != null)
            {
                var glassIx = _menuGlass != null ? _menuGlass.transform.GetSiblingIndex() : 0;
                _deckSwitchPop.transform.SetSiblingIndex(glassIx + 1);
                MenuMotion.Play(this, MenuMotion.PopIn(_deckSwitchPop, MenuMotion.Pop));
            }
        }

        void PlaceDeckSwitchPop(RectTransform hud, PlayerInventory inv, int handCount)
        {
            if (_deckSwitchPop == null || hud == null) return;
            var hudW = hud.rect.width > 16f ? hud.rect.width : 1080f;
            var hudH = hud.rect.height > 16f ? hud.rect.height : 1920f;
            var rt = _deckSwitchPop.GetComponent<RectTransform>();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);

            var n = Mathf.Max(1, handCount);
            var w = rt.rect.width;
            var h = rt.rect.height;
            if (w < 8f) w = OnHandDeckSwitchMenu.PreferredWidth(hudW, inv);
            if (h < 8f) h = OnHandDeckSwitchMenu.ContentHeight(n);
            w = Mathf.Min(w, hudW * 0.96f);

            var glass = _menuGlass != null ? _menuGlass.rectTransform : null;
            var glassW = glass != null && glass.rect.width > 16f
                ? glass.rect.width
                : (MenuGlassX1 - MenuGlassX0) * hudW;
            var cx = MenuGlassX0 * hudW + glassW * 0.5f;
            var half = w * 0.5f;
            if (cx + half > hudW - 12f) cx = hudW - 12f - half;
            if (cx - half < 12f) cx = 12f + half;

            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(cx, _menuGlassClosedY1 * hudH + 8f);
        }

        void BuildDeckSwitchCatch(Transform overlayRoot)
        {
            if (_deckSwitchCatch != null)
            {
                Destroy(_deckSwitchCatch);
                _deckSwitchCatch = null;
            }

            var go = new GameObject("DeckSwitchCatch", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(overlayRoot, false);
            GoTheme.Stretch(go.GetComponent<RectTransform>());
            var img = go.GetComponent<Image>();
            img.sprite = UiFoundation.WhiteSprite();
            img.color = new Color(0f, 0f, 0f, 0.01f);
            img.raycastTarget = true;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(CloseDeckSwitchMenu);
            _deckSwitchCatch = go;
            if (_menuGlass != null)
                go.transform.SetSiblingIndex(_menuGlass.transform.GetSiblingIndex());
        }

        void SelectMainDeck(int boxIndex)
        {
            var acc = AppSession.Ensure()?.Account;
            string err = null;
            if (acc == null || !InventoryService.TrySetActivePlayDeck(acc, boxIndex, out err))
            {
                SetStatus(string.IsNullOrEmpty(err) ? "Could not set main deck." : err);
                CloseDeckSwitchMenu();
                return;
            }

            FreeUiKit.PlayConfirm();
            RefreshDeckSwitchLabel();
            CloseDeckSwitchMenu();
            var nm = acc.inventory.DeckBoxDisplayName(boxIndex);
            SetStatus("Main deck: " + nm);
        }

        void CloseDeckSwitchMenu()
        {
            if (_deckSwitchCatch != null)
            {
                Destroy(_deckSwitchCatch);
                _deckSwitchCatch = null;
            }

            if (_deckSwitchPop != null)
            {
                Destroy(_deckSwitchPop);
                _deckSwitchPop = null;
            }

            PlaceMenuGlass(_menuOpen);
            RelayoutDeckChipAndEye();
        }

        /// <summary>Home menu unfolding from the Millennium Eye — DUEL + COMMAND grid.</summary>
        void BuildEyeMenu(Transform root, LocalAccountStore.Account account)
        {
            var panel = new GameObject("EyeMenu", typeof(RectTransform), typeof(CanvasGroup));
            panel.transform.SetParent(root, false);
            SanctuaryChrome.Mark(panel, true, SanctuaryHost.Overlay);
            // Sit ABOVE the dock. Do not parent to MenuGlass — dest tiles then
            // layout at HUD-bar height and the Eye gets covered.
            HubChrome.Place(panel.GetComponent<RectTransform>(),
                MenuGlassX0, 0.18f, MenuGlassX1, 0.94f);
            _menuExpand = panel;
            _menuExpandCg = panel.GetComponent<CanvasGroup>();
            _menuExpandCg.alpha = 0f;
            _menuExpandCg.blocksRaycasts = false;
            _menuExpandCg.interactable = false;

            BuildCurrencyStrip(panel.transform, account);

            var boardGo = new GameObject("MenuBoard", typeof(RectTransform));
            boardGo.transform.SetParent(panel.transform, false);
            _menuBoard = boardGo.GetComponent<RectTransform>();
            GoTheme.Stretch(_menuBoard);
            _menuBoard.pivot = new Vector2(0.5f, 0.5f);

            HubChrome.SectionCap(_menuBoard, "DuelCap", "DUEL", DuelystUi.GoldHot, 0.04f, 0.84f, 0.40f, 0.89f);
            KcTile(_menuBoard, "Nav_VsAi", 0.04f, 0.62f, 0.49f, 0.83f,
                NavCopy.VsAi, "Practice · table · street", ImagineAssets.IconDuel(), true, OpenCreateArDuelMenu);
            KcTile(_menuBoard, "Nav_VsPvp", 0.51f, 0.62f, 0.96f, 0.83f,
                "VS PLAYER", "Scan · shared arena", ImagineAssets.IconVsPvp(), false, OpenPlayerVsPlayerMenu);

            HubChrome.SectionCap(_menuBoard, "SysCap", "COMMAND", DuelystUi.Cyan, 0.04f, 0.54f, 0.50f, 0.60f);
            KcTile(_menuBoard, "Nav_Deck", 0.04f, 0.36f, 0.34f, 0.52f,
                NavCopy.DeckShort, null, ImagineAssets.IconDeck() ?? DuelystUi.IconDeck(), false,
                () => OpenSystemsMenu(MenuId.DeckCollection));
            KcTile(_menuBoard, "Nav_Bag", 0.35f, 0.36f, 0.65f, 0.52f,
                NavCopy.BagShort, null, ImagineAssets.IconBag() ?? DuelystUi.IconBag(), false,
                OpenBag3d);
            KcTile(_menuBoard, "Nav_Compass", 0.66f, 0.36f, 0.96f, 0.52f,
                "COMPASS", null, ImagineAssets.IconCompass() ?? GoTheme.Compass(), false, ToggleCompassNearby);
            KcTile(_menuBoard, "Nav_Bazaar", 0.04f, 0.18f, 0.34f, 0.34f,
                NavCopy.TitleFor(MenuId.Bazaar), null, ImagineAssets.IconBazaar(), false,
                () => OpenSystemsMenu(MenuId.Bazaar));
            KcTile(_menuBoard, "Nav_Tome", 0.35f, 0.18f, 0.65f, 0.34f,
                NavCopy.TitleFor(MenuId.TomeRaid), null, ImagineAssets.IconTome(), false,
                () => OpenSystemsMenu(MenuId.TomeRaid));
            KcTile(_menuBoard, "Nav_Set", 0.66f, 0.18f, 0.96f, 0.34f,
                "SET", null, ImagineAssets.IconSettings() ?? DuelystUi.IconSettings(), false, OpenSettingsOverlay);

            panel.SetActive(false);
            _menuOpen = false;
        }

        Button KcTile(Transform parent, string name, float x0, float y0, float x1, float y1,
            string title, string blurb, Sprite icon, bool gold, System.Action action)
        {
            // Eye dest/featured tiles are HUB plates — AGENTS.md says so and
            // hub_overlay_chrome_check.py enforces it. This used to hand-roll both variants;
            // the presence of a blurb is exactly the featured/dest split the two shared mounters
            // already model, so it delegates instead of maintaining a third copy of the painter.
            var featured = !string.IsNullOrEmpty(blurb);
            // The menu must close before the destination opens, or the Eye panel stays over it.
            System.Action wrapped = () =>
            {
                FreeUiKit.PlaySelect();
                SetMenuOpen(false);
                action?.Invoke();
            };

            var btn = featured
                ? HubChrome.MountFeatured(parent, title, blurb, icon, wrapped, gold)
                : HubChrome.MountDest(parent, title, icon, wrapped);
            if (btn == null) return null;

            btn.gameObject.name = name;
            HubChrome.Place(btn.GetComponent<RectTransform>(), x0, y0, x1, y1);
            return btn;
        }

        void ToggleMainMenu(Transform root)
        {
            FreeUiKit.PlayMillenniumEye();
            // Q5 (UI_SPEC.md:86 "MENU (center) -> Systems Hub (MainMenu)"; owner 2026-11-02: integrate the menus with the
            // overworld): the Eye opens the universe main menu, where every screen lives; Android back there returns to the map.
            // The map's own Eye board stays for the Stone kill switches.
            if (UniverseMenuOn)
            {
                // Q5d: a flash grows out of the Eye, then the universe main menu loads (once: a second tap waits)
                if (!_eyeLeaving) StartCoroutine(EyeToUniverseCo());
                return;
            }

            SetMenuOpen(!_menuOpen);
        }

        void SetMenuOpen(bool open)
        {
            if (open == _menuOpen && (open || _menuExpand == null || !_menuExpand.activeSelf))
            {
                if (!open) PlaceMenuGlass(false);
                return;
            }

            if (_menuMotion != null)
            {
                StopCoroutine(_menuMotion);
                _menuMotion = null;
            }

            if (_eyeFlashCo != null)
            {
                StopCoroutine(_eyeFlashCo);
                _eyeFlashCo = null;
            }

            if (!open)
                HideEyeFlash();

            _menuOpen = open;
            if (open)
            {
                CloseDeckSwitchMenu();
                if (_compassOpen) SetCompassOpen(false);
            }

            _menuMotion = StartCoroutine(open ? OpenEyeMenuCo() : CloseEyeMenuCo());
        }

        IEnumerator OpenEyeMenuCo()
        {
            PlaceMenuGlass(false);
            if (_menuVeil != null)
                _menuVeil.SetActive(true);

            if (_menuExpand != null)
            {
                _menuExpand.SetActive(true);
                _menuExpand.transform.SetAsLastSibling();
                if (_menuExpandCg == null)
                    _menuExpandCg = MenuMotion.EnsureGroup(_menuExpand);
                _menuExpandCg.alpha = 1f;
                _menuExpandCg.blocksRaycasts = true;
                _menuExpandCg.interactable = true;
            }

            SetEyeOpened(true);
            RelayoutDeckChipAndEye();
            if (_eyeRt != null)
            {
                _eyeRt.SetAsLastSibling();
                StartCoroutine(MenuMotion.PunchScale(_eyeRt, 1.16f, 0.22f));
            }

            if (_profileRt != null)
                _profileRt.SetAsLastSibling();

            if (_menuVeilCg != null)
                StartCoroutine(MenuMotion.Fade(_menuVeilCg, _menuVeilCg.alpha, 0.86f, MenuMotion.Snap));
            if (_currencyCg != null)
                StartCoroutine(MenuMotion.Fade(_currencyCg, 0f, 1f, MenuMotion.Sheet));

            _eyeFlashCo = StartCoroutine(EyeOpenFlashCo());
            _menuMotion = null;
            yield break;
        }

        IEnumerator CloseEyeMenuCo()
        {
            if (_currencyCg != null)
                StartCoroutine(MenuMotion.Fade(_currencyCg, _currencyCg.alpha, 0f, MenuMotion.Snap));

            SetEyeOpened(false);

            if (_menuExpandCg != null)
            {
                _menuExpandCg.alpha = 0f;
                _menuExpandCg.blocksRaycasts = false;
            }

            if (_menuExpand != null)
                _menuExpand.SetActive(false);

            if (_menuVeilCg != null && _menuVeil != null && _menuVeil.activeSelf)
                yield return MenuMotion.Fade(_menuVeilCg, _menuVeilCg.alpha, 0f, MenuMotion.Snap);
            if (_menuVeil != null)
                _menuVeil.SetActive(false);

            PlaceMenuGlass(false);

            if (_eyeRt != null)
                _eyeRt.SetAsLastSibling();
            if (_profileRt != null)
                _profileRt.SetAsLastSibling();

            _menuMotion = null;
        }

        /// <summary>The 3D puzzle starts hidden until its shader is ready. The ring stays until then, then drops out.</summary>
        IEnumerator RetireEyeChrome(RawImage medal)
        {
            while (medal != null && !medal.enabled)
                yield return null;
            if (medal == null || !medal.enabled) yield break;
            _puzzleOnButton = true;
            if (_eyeWhiteGlow != null) _eyeWhiteGlow.gameObject.SetActive(false);
            if (_eyeBurst != null) _eyeBurst.gameObject.SetActive(false);
            var shadow = _eyeRt != null ? _eyeRt.Find("EyeDisc/EyeShadow") : null;
            if (shadow != null) shadow.gameObject.SetActive(false);
            if (_mainMenuImg != null)
            {
                var c = _mainMenuImg.color;
                _mainMenuImg.color = new Color(c.r, c.g, c.b, 0f);
            }
        }

        void SetEyeOpened(bool open)
        {
            if (_mainMenuImg == null || _puzzleOnButton) return;
            _mainMenuImg.color = open
                ? new Color(0.95f, 0.86f, 0.55f, 0.55f)
                : new Color(0.83f, 0.68f, 0.34f, 0.35f);
        }

        IEnumerator EyeOpenFlashCo()
        {
            if (_eyeFlash == null || _eyeFlashRt == null) yield break;
            PlaceEyeFlashAtEye();
            _eyeFlash.gameObject.SetActive(true);

            var hud = _eyeFlashRt.parent as RectTransform;
            var cover = 160f;
            if (hud != null)
            {
                var r = hud.rect;
                cover = Mathf.Max(r.width, r.height) * 2.4f;
            }

            // Brightness ramps up almost immediately, then the wash clears so the menu is readable.
            const float up = 0.11f;
            const float down = 0.22f;
            var t = 0f;
            var peak = new Color(1f, 0.97f, 0.88f, 0.92f);
            while (t < up + down)
            {
                t += Time.unscaledDeltaTime;
                PlaceEyeFlashAtEye();
                var u = Mathf.Clamp01(t / up);
                var grow = MenuMotion.OutCubic(u);
                var size = Mathf.Lerp(96f, cover, grow);
                _eyeFlashRt.sizeDelta = new Vector2(size, size);
                float a;
                if (t <= up)
                    a = Mathf.Lerp(0.08f, peak.a, MenuMotion.OutCubic(t / up));
                else
                    a = Mathf.Lerp(peak.a, 0f, MenuMotion.InCubic((t - up) / down));
                var c = peak;
                // Q9b: the universe's gold light (the rim's lit gold as it grows, paling to the plates' top gold), not warm white
                if (_dockCosmos) c = Color.Lerp(_eyeGlowTint, WRLDZ.UI.MenuV6.CosmosPaint.GoldTop, grow);
                _eyeFlash.color = new Color(c.r, c.g, c.b, a);
                yield return null;
            }

            HideEyeFlash();
            _eyeFlashCo = null;
        }

        void PlaceEyeFlashAtEye()
        {
            if (_eyeFlashRt == null || _eyeRt == null) return;
            var parent = _eyeFlashRt.parent as RectTransform;
            if (parent == null) return;
            var corners = new Vector3[4];
            _eyeRt.GetWorldCorners(corners);
            var world = (corners[0] + corners[2]) * 0.5f;
            _eyeFlashRt.anchoredPosition = parent.InverseTransformPoint(world);
        }

        void HideEyeFlash()
        {
            if (_eyeFlash != null)
                _eyeFlash.color = new Color(1f, 0.97f, 0.88f, 0f);
            if (_eyeFlashRt != null)
                _eyeFlashRt.sizeDelta = new Vector2(160f, 160f);
            if (_eyeFlash != null)
                _eyeFlash.gameObject.SetActive(false);
        }

        void AnimateEyeGlow()
        {
            if (_puzzleOnButton) return;
            var pulse = 0.5f + 0.5f * Mathf.Sin(_pulseT * 2.1f);
            if (_eyeWhiteGlow != null)
            {
                var a = _menuOpen ? 0.12f + 0.06f * pulse : 0.34f + 0.22f * pulse;
                _eyeWhiteGlow.color = new Color(_eyeGlowTint.r, _eyeGlowTint.g, _eyeGlowTint.b, a);
                var s = 1.08f * (_menuOpen ? 1.02f + 0.03f * pulse : 1.02f + 0.04f * pulse);
                _eyeWhiteGlow.rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }

        void OpenArtifactsOverlay(string focusDefId)
        {
            ScreenRouter.Ensure().PendingArtifactFocus = focusDefId;
            OpenSystemsMenu(MenuId.Artifacts);
        }

        /// <summary>Open collection / deck / economy screens via MenuShell overlay (stay on overworld).</summary>
        void OpenSystemsMenu(MenuId id)
        {
            CloseDeckSwitchMenu();
            SetMenuOpen(false);
            DualMenuPresenter.HideTransientMenus();
            DestroyNamed("PlayerVsAiCreateCanvas");
            DestroyNamed("PvpCreateCanvas");
            DestroyNamed("ZoneModePromptCanvas");
            if (id == MenuId.AvatarProfile)
            {
                OpenAvatarMenus();
                return;
            }

            if (id == MenuId.Settings)
            {
                OpenSettingsOverlay();
                return;
            }

            ScreenRouter.Ensure().Presentation = UiPresentation.NonArPortrait;
            var shell = EnsureMenuShell();
            ScreenRouter.Ensure(shell);
            shell.ShowOverlay(id);
            SetStatus(NavCopy.ToastFor(id));
        }

        MenuShell EnsureMenuShell()
        {
            if (_menuShell == null)
            {
                // Prefer an overlay-only shell (no second bottom nav on the map)
                var existing = FindObjectsByType<MenuShell>(FindObjectsSortMode.None);
                foreach (var s in existing)
                {
                    if (s != null && s.OverlayOnly)
                    {
                        _menuShell = s;
                        break;
                    }
                }

                if (_menuShell == null) _menuShell = MenuShell.CreateOverlay(85);
            }

            // Q5 (owner 2026-11-02: "Make sure these menus are appropriately integrated into the overworld menus"): the map's
            // sheets wear the universe menu's cosmos slate, each with its own window of the sky (the map stays visible around
            // it); the Stone kill switches keep today's map look
            _menuShell.SetSanctuaryHost(UniverseMenuOn
                    ? WRLDZ.UI.MenuV6.SanctuaryHost.Cosmos
                    : WRLDZ.UI.MenuV6.SanctuaryHost.Overlay,
                ownSky: UniverseMenuOn);
            return _menuShell;
        }

        /// <summary>Q5: the universe main menu is the one the game shows (neither the v6 nor the cosmos kill switch is set).</summary>
        static bool UniverseMenuOn => WRLDZ.UI.MenuV6.CosmosPaint.UniverseOn;

        /// <summary>Q5: the map's BAG opens the 3D backpack (as the universe menu's BAG does); MANAGE leads to the bag list and
        /// DECK BOXES to the deck screen; the list when the pack cannot open here.</summary>
        void OpenBag3d()
        {
            if (_bag3d != null) return;
            if (!UniverseMenuOn || !WRLDZ.UI.MenuV6.BagStage.Available)
            {
                OpenSystemsMenu(MenuId.Inventory);
                return;
            }

            var acc = AppSession.Ensure().Account;
            if (acc == null)
            {
                OpenSystemsMenu(MenuId.Inventory);
                return;
            }

            acc.EnsureProgress();
            acc.EnsureInventory();
            FreeUiKit.PlaySelect();
            _bag3d = WRLDZ.UI.MenuV6.BagStage.Open(
                manage: () => CloseBag3dThen(() => OpenSystemsMenu(MenuId.Inventory)),
                openDecks: () => CloseBag3dThen(() => OpenSystemsMenu(MenuId.DeckCollection)),
                closed: () =>
                {
                    _bag3d = null;
                    var a = _afterBag3d;
                    _afterBag3d = null;
                    a?.Invoke();
                });
            if (_bag3d == null) OpenSystemsMenu(MenuId.Inventory);
        }

        void CloseBag3dThen(System.Action next)
        {
            _afterBag3d = next;
            if (_bag3d != null) _bag3d.Close();
            else next?.Invoke();
        }

        WRLDZ.UI.MenuV6.BagStage _bag3d;
        System.Action _afterBag3d;

        void OpenSettingsOverlay()
        {
            FreeUiKit.PlaySelect();
            var shell = EnsureMenuShell();
            shell.ShowOverlay(MenuId.Settings);
            SetStatus(NavCopy.ToastFor(MenuId.Settings));
        }

        void BuildGoStatusToast(Transform root)
        {
            // Slim toast above bottom dock (MENU)
            RectTransform toast;
            if (_dockCosmos)
            {
                // Q5d: the shell's toast look (MenuShell.CosmosToast): a glass strip under the caption face. Q9b: built directly
                // (WhiteChip made a Solid Vision slate whose material stayed on the cleared face under the strip)
                toast = new GameObject("Toast", typeof(RectTransform)).GetComponent<RectTransform>();
                toast.SetParent(root, false);
                GoTheme.Place(toast, 0.18f, 0.50f, 0.82f, 0.545f);
                var go = new GameObject("CosmosToast", typeof(RectTransform), typeof(CanvasRenderer), typeof(WRLDZ.UI.MenuV6.CosmosPlate));
                go.transform.SetParent(toast, false);
                go.transform.SetAsFirstSibling();
                WrldzTheme.Stretch(go.GetComponent<RectTransform>());
                var plate = go.GetComponent<WRLDZ.UI.MenuV6.CosmosPlate>();
                plate.Chamfer = 12f;
                plate.raycastTarget = false;
                _status = GoTheme.Label(toast, "S", "", 13, GoTheme.Ink,
                    TextAnchor.MiddleCenter, bold: false);
                GoTheme.Place(_status.rectTransform, 0.04f, 0.1f, 0.96f, 0.9f);
                WRLDZ.UI.MenuV6.AnimeType.Sub(_status, 20);
                _status.alignment = TextAnchor.MiddleCenter;
            }
            else
            {
                toast = GoTheme.WhiteChip(root, "Toast", 0.18f, 0.50f, 0.82f, 0.545f);
                toast.GetComponent<Image>().sprite = GoTheme.ToastPlate() ?? GoTheme.NearbyPlate();
                toast.GetComponent<Image>().type = Image.Type.Sliced;
                toast.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.88f);
                _status = GoTheme.Label(toast, "S", "", 13, GoTheme.Ink,
                    TextAnchor.MiddleCenter, bold: false);
                GoTheme.Place(_status.rectTransform, 0.04f, 0.1f, 0.96f, 0.9f);
            }

            toast.gameObject.SetActive(false);
            _statusToast = toast.gameObject;
        }

        void MakePin(MapPin pin)
        {
            var zk = MapZoneCatalog.Parse(pin.kind);
            // Compact icon pin — no floating labels (tap identifies)
            var half = MapZoneCatalog.PinHalfHeight(zk) * 1.05f;

            var go = new GameObject("Pin_" + pin.id, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_mapContent, false);
            var rt = go.GetComponent<RectTransform>();
            var w = half * 0.85f;
            var tall = half * _pinStretch; // square map: keep the pin's portrait on-screen shape
            rt.anchorMin = new Vector2(pin.x - w, pin.y - tall * 0.15f);
            rt.anchorMax = new Vector2(pin.x + w, pin.y + tall * 1.05f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var hit = go.GetComponent<Image>();
            hit.sprite = UiFoundation.WhiteSprite();
            // Clear: it only takes the tap (white at 0.01 drew a light box round every pin in linear colour). No
            // cullTransparentMesh: a culled graphic gets no depth and the raycaster would skip it (as OverworldNpcField).
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.canvasRenderer.cullTransparentMesh = false;
            hit.raycastTarget = true;

            // Soft ground blob only — unique silhouettes must not sit in a circle.
            var discGo = new GameObject("Disc", typeof(RectTransform), typeof(Image));
            discGo.transform.SetParent(go.transform, false);
            GoTheme.Place(discGo.GetComponent<RectTransform>(), 0.18f, -0.06f, 0.82f, 0.18f);
            var disc = discGo.GetComponent<Image>();
            disc.sprite = PinShadow.Get();
            disc.color = new Color(0f, 0f, 0f, 0.38f);
            disc.raycastTarget = false;

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            GoTheme.Place(iconGo.GetComponent<RectTransform>(), 0.00f, 0.08f, 1f, 1f);
            var img = iconGo.GetComponent<Image>();
            img.sprite = SpriteForKind(pin.kind) ?? FreeUiKit.Star() ?? UiFoundation.WhiteSprite();
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;

            var captured = pin;
            go.GetComponent<Button>().onClick.AddListener(() => OnPin(captured));
            _pinViews.Add(new PinView
            {
                pin = pin,
                pinImage = img,
                disc = disc,
                kind = zk
            });
        }

        /// <summary>
        /// The pins' ground shadow: an ellipse filling the Disc's rect, full in the middle and fading smoothly to nothing at
        /// its rim (the WhiteSprite square drew a hard dark box under every pin). White, so the Disc's black tint and its
        /// 0.32-0.48 alpha work as before. Made once, shared by every pin.
        /// </summary>
        static class PinShadow
        {
            const int Size = 64;
            const float Core = 0.35f;   // radius (of the rim's 1) that keeps the full alpha
            static Sprite _sprite;

            public static Sprite Get()
            {
                if (_sprite != null) return _sprite;   // Unity's ==: a destroyed texture is made again
                var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
                {
                    name = "WRLDZ_PinShadow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave
                };
                var px = new Color32[Size * Size];
                for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var dx = (x + 0.5f) / Size * 2f - 1f;
                    var dy = (y + 0.5f) / Size * 2f - 1f;
                    var t = Mathf.InverseLerp(Core, 1f, Mathf.Sqrt(dx * dx + dy * dy));
                    var a = 1f - t * t * (3f - 2f * t);   // smoothstep: no step at the core or at the rim
                    px[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }

                tex.SetPixels32(px);
                tex.Apply(false, true);
                _sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                _sprite.name = "WRLDZ_PinShadow";
                _sprite.hideFlags = HideFlags.DontSave;
                return _sprite;
            }
        }

        RectTransform MakeAvatar(LocalAccountStore.Account account)
        {
            var go = new GameObject("Avatar", typeof(RectTransform), typeof(Image));
            var img = go.GetComponent<Image>();
            img.sprite = UiFoundation.WhiteSprite();
            img.color = Color.clear;
            img.raycastTarget = false;

            var shadow = new GameObject("Shadow", typeof(RectTransform), typeof(Image));
            shadow.transform.SetParent(go.transform, false);
            GoTheme.Place(shadow.GetComponent<RectTransform>(), 0.18f, -0.04f, 0.82f, 0.10f);
            var sImg = shadow.GetComponent<Image>();
            sImg.sprite = UiFoundation.WhiteSprite();
            sImg.color = new Color(0f, 0f, 0f, 0.32f);
            sImg.raycastTarget = false;

            _mapPortrait = AvatarPortraitView.CreateFullBodyFill(go.transform, hideBackground: true, badgeCrop: false);
            var look = account != null ? account.GetAvatarOrDefault() : AvatarAppearance.Default();
            _mapPortrait.Apply(look);
            var slot = go.GetComponent<RectTransform>();
            // modular 3D body when the base FBX is present; the OBJ token stays as the fallback
            _avatar3d = OverworldAvatar3d.Attach(slot, look);
            if (_avatar3d == null) OverworldAvatarToken.Attach(slot, look);
            KuribohCompanion.AttachMap(slot);

            return slot;
        }

        void PlaceAvatarFixed()
        {
            if (_avatar == null) return;
            const float halfW = 0.055f;
            _avatar.anchorMin = new Vector2(AvatarScreen.x - halfW, AvatarScreen.y - 0.02f);
            _avatar.anchorMax = new Vector2(AvatarScreen.x + halfW, AvatarScreen.y + 0.26f);
            _avatar.offsetMin = Vector2.zero;
            _avatar.offsetMax = Vector2.zero;
            _avatar.SetAsLastSibling();
        }

        void OpenAvatarMenus()
        {
            var ui = AvatarCustomizerUI.Ensure(transform);
            ui.OpenProfile(OnAvatarSaved);
        }

        void OnAvatarSaved()
        {
            AppSession.Ensure().RefreshFromStore();
            var acc = AppSession.Ensure().Account;
            if (acc == null) return;
            var look = acc.GetAvatarOrDefault();
            _mapPortrait?.Apply(look);
            _hudPortrait?.Apply(look);
            if (_avatar != null)
            {
                _avatar3d = OverworldAvatar3d.Attach(_avatar, look);
                if (_avatar3d == null) OverworldAvatarToken.Attach(_avatar, look);
                KuribohCompanion.AttachMap(_avatar);
            }
            SetStatus(look.title);
        }

        /// <summary>Pin id last toasted as "in range" — avoid per-meter spam.</summary>
        string _lastProximityId;

        void CheckProximityGps()
        {
            // No auto text spam — player learns pin names by selecting them.
            if (_env == null) return;
            string nearestId = null;
            var nearestDist = float.MaxValue;
            foreach (var pv in _pinViews)
            {
                var zk = pv.kind;
                var distM = _env.DistanceMetersToMapPin(pv.pin.x, pv.pin.y, MetersPerMapWidth);
                if (distM > InteractRadius(zk)) continue;
                if (distM >= nearestDist) continue;
                nearestDist = distM;
                nearestId = pv.pin.id;
            }

            if (nearestId == null)
                _lastProximityId = null;
            else
                _lastProximityId = nearestId;
        }

        void OnPin(MapPin pin)
        {
            FreeUiKit.PlaySelect();
            InteractWithPin(pin);
        }

        /// <summary>Identify pin on select; act only when in range.</summary>
        void InteractWithPin(MapPin pin)
        {
            var dist = _env != null
                ? _env.DistanceMetersToMapPin(pin.x, pin.y, MetersPerMapWidth)
                : pin.distanceM;
            pin.distanceM = dist;
            var zk = MapZoneCatalog.Parse(pin.kind);
            // Always name the icon on select (replaces permanent map labels)
            DescribePin(pin, zk, dist);

            if (dist > InteractRadius(zk))
                return;

            switch (MapZoneCatalog.Action(zk))
            {
                case MapZoneAction.ZoneModeDuel:
                    ShowArZonePrompt(pin, zk);
                    break;
                case MapZoneAction.TrainingDuel:
                    ShowArZonePrompt(pin, zk);
                    break;
                case MapZoneAction.OpenBazaar:
                    OpenSystemsMenu(MenuId.Bazaar);
                    break;
                case MapZoneAction.OpenRaid:
                    ShowArZonePrompt(pin, zk);
                    break;
                case MapZoneAction.OpenStory:
                    ShowArZonePrompt(pin, zk);
                    break;
                case MapZoneAction.OpenPvp:
                    ShowArZonePrompt(pin, zk);
                    break;
                case MapZoneAction.NpcPossessDuel:
                    ShowArZonePrompt(pin, zk);
                    break;
                case MapZoneAction.LootGrant:
                    if (MapZoneService.TryLootGrant(pin.id, zk, out _, out var toast))
                        RefreshCurrencyStrip();
                    if (!string.IsNullOrEmpty(toast))
                        SetStatus($"{PinIdentity(pin, zk)} · {toast}");
                    break;
                case MapZoneAction.Toast:
                    SetStatus(MapZoneCatalog.PurposeTitle(zk));
                    break;
                default:
                    break;
            }
        }

        static string PinIdentity(MapPin pin, MapZoneKind zk) =>
            MapZoneCatalog.Label(zk);

        void DescribePin(MapPin pin, MapZoneKind zk, float distM)
        {
            var id = PinIdentity(pin, zk);
            if (distM < 1000f)
                SetStatus($"{id} · {distM:0}m");
            else
                SetStatus($"{id} · {distM / 1000f:0.0}km");
        }

        /// <summary>Zone Mode gate — never auto-force AR (PRODUCT_VISION).</summary>
        void ShowArZonePrompt(MapPin pin, MapZoneKind kind = MapZoneKind.Tear)
        {
            var acc = AppSession.Ensure()?.Account;
            acc?.EnsureProgress();
            var now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var p = acc?.progress;
            var streak = p != null && p.tearStreakZoneId == pin.id ? p.tearStreak8000 : 0;
            var bossReady = p != null && p.TearBossReady(pin.id);
            // Zone Mode: the avatar ghosts -- the player's own body is about to inhabit that space
            _avatar3d?.SetPresence(0.3f);
            ZoneModePrompt.Open(
                transform,
                pin.id,
                MapZoneCatalog.Label(kind),
                MapZoneCatalog.PurposeTitle(kind),
                () => { SetStatus(""); _avatar3d?.SetPresence(1f); RefreshStoryBadge(); },   // Q9j: a harvest can ready a challenge
                kind,
                startingLp: kind == MapZoneKind.Raid ? MapZoneCatalog.RaidBossLp : 0,
                street8000Locked: false,
                bossReady: kind == MapZoneKind.Tear && bossReady,
                bossLp: kind == MapZoneKind.Tear ? MapZoneCatalog.TearBossLpFor(pin.id) : 0,
                streak: streak);
        }

        void OnStreetNpc(OverworldNpcField.Agent npc)
        {
            FreeUiKit.PlaySelect();
            var dist = npc.distanceM;
            if (_env != null)
                dist = _env.DistanceMetersToMapPin(npc.x, npc.y, MetersPerMapWidth);
            var lp = npc.band == StreetLpBand.Street8000
                ? MapZoneCatalog.Street8000Lp
                : MapZoneCatalog.Street4000Lp;
            SetStatus($"{npc.displayName} · {lp} LP · {dist:0}m");
            if (dist > MapZoneCatalog.StreetInteractM)
                return;

            var acc = AppSession.Ensure()?.Account;
            acc?.EnsureProgress();
            var now = ClockGuard.NowUnix(acc?.progress);
            var locked = npc.band == StreetLpBand.Street8000
                         && (acc?.progress == null || !acc.progress.HasStreet8000Access(now));
            var flavor = locked
                ? "Win one 4000 LP street duel in the last 24 hours to challenge 8000 LP wanderers."
                : "They look human until a Tear opens behind them and a spirit takes the body. No disk until then.";
            // Zone Mode: the avatar ghosts -- the player's own body is about to inhabit that space
            _avatar3d?.SetPresence(0.3f);
            ZoneModePrompt.Open(
                transform,
                npc.tearId,
                npc.displayName,
                flavor,
                () => { SetStatus(""); _avatar3d?.SetPresence(1f); RefreshStoryBadge(); },   // Q9j: a harvest can ready a challenge
                MapZoneKind.Npc,
                startingLp: lp,
                street8000Locked: locked);
        }

        /// <summary>Primary overworld entry: Player vs AI → opponent → field scan → AR duel.</summary>
        static void DestroyNamed(string name)
        {
            var go = GameObject.Find(name);
            if (go != null) DestroyImmediate(go);
        }

        void OpenCreateArDuelMenu() => OpenSystemsMenu(MenuId.ArDuelCreate);

        /// <summary>Player vs Player: auto-scan distance between duelists → AR arena.</summary>
        void OpenPlayerVsPlayerMenu() => OpenSystemsMenu(MenuId.ArDuelPvpCreate);

        void SetStatus(string msg)
        {
            if (_status != null) _status.text = msg ?? "";
            if (_statusToast != null)
            {
                var show = !string.IsNullOrEmpty(msg);
                _statusToast.SetActive(show);
                _statusHideAt = show ? Time.unscaledTime + 2.4f : 0f;
            }

            if (!string.IsNullOrEmpty(msg))
                Debug.Log("[WRLDZ] " + msg);
        }

        void TickStatusToast()
        {
            if (_statusToast == null || !_statusToast.activeSelf) return;
            if (_statusHideAt > 0f && Time.unscaledTime >= _statusHideAt)
            {
                _statusToast.SetActive(false);
                _statusHideAt = 0f;
            }
        }
    }
}

