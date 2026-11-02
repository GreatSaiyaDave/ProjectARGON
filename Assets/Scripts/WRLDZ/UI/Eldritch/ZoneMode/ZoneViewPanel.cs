using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Core;
using WRLDZ.Data;
using WRLDZ.Duel;
using WRLDZ.Duel.Rules;
using WRLDZ.Presentation;
using WRLDZ.Presentation.ArInteraction;
using WRLDZ.UI.MenuV6;
using WRLDZ.UI.Shell;

namespace WRLDZ.UI.Eldritch
{
    /// <summary>
    /// Q4c (owner, 2026-11-01): "The view mode is a zone mode for free viewing their cards assets using their spirit dueler in
    /// zone mode." VIEW enters Zone Mode (<see cref="ZoneModeSession.EnterView"/>) and opens this panel on the session's canvas:
    /// the player's OWN cards (the boxes and the collection box, not the whole database), filtered ALL / MONSTERS / SPELLS /
    /// TRAPS / MODELS; a tap seats the card on the Spirit Dueler's next free zone of its kind (M1-M5, ST1-ST5, FIELD), and the
    /// arena projects its Solid Vision model (or its art holo). CLEAR empties the field, HIDE folds the panel to a tab so the
    /// field can be seen whole, LEAVE ends Zone Mode. No rules, no opponent, no AI: a sandbox engine only holds the seated cards
    /// (as the hub's Free View did). Drawn in the universe's look (CosmosPlate, AnimeType).
    /// </summary>
    public sealed class ZoneViewPanel : MonoBehaviour
    {
        public enum Filter
        {
            All,
            Monsters,
            Spells,
            Traps,
            Models
        }

        public const int MaxShown = 240;
        const int NextIdStart = 900000;

        ZoneModeSession _s;
        CardDatabase _db;
        DuelEngine _engine;
        RectTransform _panel, _tab, _grid;
        Text _status;
        Filter _filter = Filter.All;
        int _nextId = NextIdStart;
        bool _bound, _port;
        float _k = 1f;
        readonly List<int> _owned = new();

        public bool Bound => _bound;
        public int OwnedCount => _owned.Count;
        public int Seated { get; private set; }
        public string LastSeated { get; private set; }

        public static ZoneViewPanel Open(ZoneModeSession s)
        {
            if (s == null || s.CanvasRoot == null) return null;
            var old = s.CanvasRoot.GetComponentInChildren<ZoneViewPanel>(true);
            if (old != null) return old;
            var go = new GameObject("ZoneView", typeof(RectTransform));
            go.transform.SetParent(s.CanvasRoot, false);
            UiTheme.Stretch(go.GetComponent<RectTransform>());
            var p = go.AddComponent<ZoneViewPanel>();
            p._s = s;
            return p;   // built in Start: the session's canvas is scaled by then (its CanvasScaler runs before the first render)
        }

        void Start()
        {
            Canvas.ForceUpdateCanvases();
            Build();
        }

        // ───────────────────────── the panel ─────────────────────────

        void Build()
        {
            var root = (RectTransform)transform;
            var r = root.rect;
            _port = r.height > r.width;
            _k = Mathf.Max(.4f, (_port ? r.width / 1080f : r.height / 1080f));

            _panel = Node(root, "ViewPanel");
            if (_port) Place(_panel, .02f, .015f, .98f, .42f);
            else Place(_panel, .655f, .04f, .985f, .895f);   // under the session's LEAVE (y .925-.975)
            Plate(_panel, 22f);

            // the session's "Tap your Duel Disk" hint is the hub's; here the cards are seated from this panel
            var hint = _s != null && _s.CanvasRoot != null ? _s.CanvasRoot.Find("Hint") : null;
            if (hint != null && _s.Space != null && hint.TryGetComponent(out Text ht)) ht.text = "Tap a card to seat it on your field";

            var title = Label(_panel, "Title", "VIEW", 0f, .9f, 1f, .985f);
            AnimeType.Title(title, Px(_port ? 64 : 52), 2.6f * _k, tracking: 2f * _k);
            var sub = Label(_panel, "Sub", "Your cards on your Spirit Dueler", .03f, .845f, .97f, .9f);
            AnimeType.Sub(sub, Px(_port ? 26 : 20));

            // filters
            var names = new[] { "ALL", "MONSTERS", "SPELLS", "TRAPS", "MODELS" };
            var w = .94f / names.Length;
            for (var i = 0; i < names.Length; i++)
            {
                var f = (Filter)i;
                Chip(_panel, names[i], .03f + i * w, .775f, .03f + (i + 1) * w - .008f, .835f, Px(_port ? 24 : 18), () =>
                {
                    _filter = f;
                    RebuildGrid();
                });
            }

            // the grid of the player's cards
            var scrollGo = new GameObject("Cards", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_panel, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            Place(srt, .03f, .13f, .97f, .765f);
            var simg = scrollGo.GetComponent<Image>();
            simg.sprite = UiFoundation.WhiteSprite();
            simg.color = new Color(0f, 0f, 0f, .25f);
            var vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vp.transform.SetParent(scrollGo.transform, false);
            UiTheme.Stretch(vp.GetComponent<RectTransform>());
            var content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(vp.transform, false);
            _grid = content.GetComponent<RectTransform>();
            _grid.anchorMin = new Vector2(0f, 1f);
            _grid.anchorMax = new Vector2(1f, 1f);
            _grid.pivot = new Vector2(.5f, 1f);
            _grid.offsetMin = _grid.offsetMax = Vector2.zero;
            var gl = content.GetComponent<GridLayoutGroup>();
            var cw = Px(_port ? 150 : 96);
            gl.cellSize = new Vector2(cw, cw * 1.46f);
            gl.spacing = new Vector2(Px(8), Px(8));
            gl.padding = new RectOffset(Px(8), Px(8), Px(8), Px(8));
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sc = scrollGo.GetComponent<ScrollRect>();
            sc.viewport = vp.GetComponent<RectTransform>();
            sc.content = _grid;
            sc.horizontal = false;
            sc.movementType = ScrollRect.MovementType.Clamped;

            _status = Label(_panel, "Status", "", .04f, .085f, .96f, .13f);
            AnimeType.Sub(_status, Px(_port ? 22 : 16));

            Chip(_panel, "CLEAR", .03f, .015f, .33f, .08f, Px(_port ? 28 : 22), ClearField, danger: true);
            Chip(_panel, "HIDE", .35f, .015f, .65f, .08f, Px(_port ? 28 : 22), () => SetOpen(false));
            Chip(_panel, "LEAVE", .67f, .015f, .97f, .08f, Px(_port ? 28 : 22), () =>
            {
                FreeUiKit.PlaySelect();
                if (_s != null) _s.Exit();
            });

            // the tab HIDE leaves (tap: the panel back)
            _tab = Node(root, "ViewTab");
            if (_port) Place(_tab, .36f, .015f, .64f, .07f);
            else Place(_tab, .86f, .82f, .985f, .89f);
            Chip(_tab, "VIEW", 0f, 0f, 1f, 1f, Px(_port ? 30 : 24), () => SetOpen(true), gold: true);
            _tab.gameObject.SetActive(false);

            CollectOwned();
            RebuildGrid();
            StartCoroutine(BindWhenReady());
        }

        /// <summary>Q4e: open the session's VIEW panel (the hub's VIEW row).</summary>
        public static void Reveal(ZoneModeSession s)
        {
            var p = s != null && s.CanvasRoot != null ? s.CanvasRoot.GetComponentInChildren<ZoneViewPanel>(true) : null;
            if (p != null) p.SetOpen(true);
        }

        void SetOpen(bool open)
        {
            FreeUiKit.PlaySelect();
            if (_panel != null) _panel.gameObject.SetActive(open);
            if (_tab != null) _tab.gameObject.SetActive(!open);
        }

        int Px(float stagePx) => Mathf.Max(1, Mathf.RoundToInt(stagePx * _k));

        static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        static void Place(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        CosmosPlate Plate(RectTransform host, float chamfer, CosmosPlate.Style look = CosmosPlate.Style.Glass)
        {
            var go = new GameObject("Plate", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
            go.transform.SetParent(host, false);
            go.transform.SetAsFirstSibling();
            UiTheme.Stretch(go.GetComponent<RectTransform>());
            var p = go.GetComponent<CosmosPlate>();
            p.Look = look;
            p.Chamfer = chamfer * _k;
            p.RimPx = Mathf.Max(1.5f, 2f * _k);
            p.raycastTarget = true;   // taps on the panel never reach the stage under it
            return p;
        }

        Text Label(Transform host, string name, string text, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(host, false);
            var t = go.GetComponent<Text>();
            Place(t.rectTransform, x0, y0, x1, y1);
            t.text = text;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.font = AnimeType.Caption(out _);
            return t;
        }

        void Chip(Transform host, string text, float x0, float y0, float x1, float y1, int size, Action onClick,
            bool danger = false, bool gold = false)
        {
            var go = new GameObject("Chip_" + text, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(host, false);
            var rt = go.GetComponent<RectTransform>();
            Place(rt, x0, y0, x1, y1);
            var img = go.GetComponent<Image>();
            img.sprite = UiFoundation.WhiteSprite();
            img.color = new Color(1f, 1f, 1f, 0f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());
            var plate = Plate(rt, 10f, gold ? CosmosPlate.Style.Gold : danger ? CosmosPlate.Style.Danger : CosmosPlate.Style.Glass);
            plate.raycastTarget = false;
            go.AddComponent<CosmosPlateHover>().Plate = plate;
            var t = Label(rt, "Title", text, .04f, .05f, .96f, .95f);
            if (gold)
                AnimeType.Title(t, size, 1.4f * _k, tracking: 1f * _k, keyline: AnimeType.Cream,
                    bands: new List<(Color, float, float)>
                        { (new Color(.30f, .14f, .04f, 1f), 0f, .52f), (new Color(.16f, .07f, .02f, 1f), .52f, 1f) });
            else AnimeType.Title(t, size, 2f * _k, tracking: 1f * _k);
            TextFx.FitWidth(t, Mathf.Max(10f, rt.rect.width * .9f), Mathf.Max(10, size / 2));
        }

        // ───────────────────────── the player's cards ─────────────────────────

        /// <summary>The cards the player owns: every box (bag and home) and the collection box, each id once, by name.</summary>
        void CollectOwned()
        {
            _owned.Clear();
            _db = CardDatabase.Load();
            var inv = AppSession.Ensure().Account?.inventory;
            if (_db == null || inv == null) return;
            var seen = new HashSet<int>();
            void Take(CardStackEntry[] stacks)
            {
                if (stacks == null) return;
                foreach (var s in stacks)
                    if (s != null && s.cardId > 0 && s.qty > 0 && seen.Add(s.cardId) && _db.Get(s.cardId) != null)
                        _owned.Add(s.cardId);
            }

            if (inv.storageBoxes != null)
                foreach (var b in inv.storageBoxes)
                    if (b != null)
                        Take(b.stacks);
            if (inv.collectionBox != null && inv.collectionBox.owned) Take(inv.collectionBox.stacks);
            _owned.Sort((a, b) => string.Compare(_db.Get(a)?.name, _db.Get(b)?.name, StringComparison.OrdinalIgnoreCase));
        }

        bool Pass(CardDef d)
        {
            switch (_filter)
            {
                case Filter.Monsters: return d.IsMonster;
                case Filter.Spells: return d.IsSpell;
                case Filter.Traps: return d.IsTrap;
                case Filter.Models: return HasModel(d.id);
                default: return true;
            }
        }

        void RebuildGrid()
        {
            if (_grid == null) return;
            for (var i = _grid.childCount - 1; i >= 0; i--) Destroy(_grid.GetChild(i).gameObject);
            if (_db == null || _owned.Count == 0)
            {
                SetStatus(_db == null ? "No card database." : "No cards in your bag or boxes yet.");
                return;
            }

            var shown = 0;
            foreach (var id in _owned)
            {
                var d = _db.Get(id);
                if (d == null || !Pass(d)) continue;
                Card(d);
                if (++shown >= MaxShown) break;
            }

            SetStatus(shown + (shown >= MaxShown ? "+" : "") + " cards · tap one to seat it");
        }

        readonly Dictionary<int, Sprite> _art = new();
        readonly Dictionary<int, bool> _model = new();

        Sprite Art(int id)
        {
            if (_art.TryGetValue(id, out var s)) return s;
            s = _db.GetArt(id);
            if (s == null) s = StreamingSprite.CardBack();   // as the deck hall does for a card with no art yet
            _art[id] = s;
            return s;
        }

        bool HasModel(int id)
        {
            if (_model.TryGetValue(id, out var m)) return m;
            m = CardModelCatalog.HasDedicatedModel(id);
            _model[id] = m;
            return m;
        }

        void Card(CardDef d)
        {
            var go = new GameObject("C_" + d.id, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_grid, false);
            var img = go.GetComponent<Image>();
            img.sprite = Art(d.id);
            if (img.sprite == null) img.sprite = UiFoundation.WhiteSprite();
            img.preserveAspect = true;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var def = d;
            btn.onClick.AddListener(() => Seat(def));
            var name = Label(go.transform, "N", d.name ?? "", 0f, 0f, 1f, .22f);
            name.horizontalOverflow = HorizontalWrapMode.Wrap;
            AnimeType.Sub(name, Px(_port ? 15 : 11));
        }

        // ───────────────────────── seating ─────────────────────────

        IEnumerator BindWhenReady()
        {
            var t0 = Time.unscaledTime;
            while (_s != null && !_s.StageConfigured && Time.unscaledTime - t0 < 10f) yield return null;
            Bind();
        }

        /// <summary>A sandbox engine (no rules, no opponent) bound to the session's stage, the arena on and the disk open.</summary>
        void Bind()
        {
            if (_bound || _s == null || _s.Space == null || _db == null) return;
            var sys = _s.Space.Interaction;
            if (sys == null) return;
            try
            {
                var mine = CardDatabase.LoadDeck("player_starter.json") ?? CardDatabase.LoadDeck("lab_rules_player.json");
                var theirs = CardDatabase.LoadDeck("lab_rules_ai.json") ?? CardDatabase.LoadDeck("character_dk_kaiba.json");
                _engine = new DuelEngine { HumanVsHuman = true };
                _engine.StartDuel(_db, mine ?? new DeckFile { name = "View" }, theirs ?? new DeckFile { name = "—" },
                    cinematicOpening: true);
                if (_engine.Player == null) return;
                Clear(_engine.Player);
                Clear(_engine.Opponent);
                _engine.Player.Hand.Clear();
                _engine.Opponent?.Hand.Clear();
                _engine.Player.Deck.Clear();
                _engine.Player.ExtraDeck.Clear();
                if (_engine.Opponent != null)
                {
                    _engine.Opponent.Deck.Clear();
                    _engine.Opponent.ExtraDeck.Clear();
                }

                if (sys.Arena != null)
                {
                    sys.Arena.gameObject.SetActive(true);
                    sys.Arena.PreferDynamicModels = true;
                }

                sys.BindEngine(_engine, _db);
                if (sys.Referobot != null) sys.Referobot.gameObject.SetActive(false);   // VIEW has no referee
                if (sys.OppHandVolume != null) sys.OppHandVolume.gameObject.SetActive(false);
                if (_s.PlayerDisk != null)
                    foreach (var b in _s.PlayerDisk.GetComponentsInChildren<ArDiskDuelButton>(true))
                        if (b != null) b.gameObject.SetActive(false);   // a tap on the disk views, it never starts a duel here
                if (_s.TapRouter != null) _s.TapRouter.OnDuelMode = null;   // Q4e: nor does the disk's DUEL gesture
                sys.SetHandVolumeVisible(false);
                if (sys.OppDisk != null) sys.OppDisk.gameObject.SetActive(false);
                sys.DeployForDuelOnly(0f);
                _s.Space.SyncFromEngine(_engine, _db);
                _bound = true;
                Debug.Log("[WRLDZ Q4c] Zone Mode VIEW bound · " + _owned.Count + " owned cards");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ Q4c] Zone Mode VIEW could not bind its stage: " + ex.Message);
                SetStatus("The stage is not ready.");
            }
        }

        static void Clear(DuelistState who)
        {
            if (who == null) return;
            if (who.MonsterZones != null)
                foreach (var z in who.MonsterZones)
                    if (z != null) z.Occupant = null;
            if (who.SpellTrapZones != null)
                foreach (var z in who.SpellTrapZones)
                    if (z != null) z.Occupant = null;
            if (who.FieldSpellZone != null) who.FieldSpellZone.Occupant = null;
        }

        int _mRound, _stRound;

        /// <summary>Seat <paramref name="d"/> on its kind's next free zone (all full: the oldest of them, in turn).</summary>
        public void Seat(CardDef d)
        {
            if (d == null) return;
            if (!_bound) Bind();
            if (!_bound || _engine?.Player == null)
            {
                SetStatus("The stage is not ready.");
                return;
            }

            var p = _engine.Player;
            var inst = new CardInstance
            {
                InstanceId = _nextId++, CardId = d.id, Def = d, FaceUp = true,
                Position = d.IsMonster ? BattlePosition.Attack : BattlePosition.Defense
            };
            string where;
            if (d.IsFieldSpell)
            {
                p.FieldSpellZone.Occupant = inst;
                where = "FIELD";
            }
            else if (d.IsMonster)
            {
                var i = FreeIndex(p.MonsterZones, ref _mRound);
                p.MonsterZones[i].Occupant = inst;
                where = "M" + (i + 1);
            }
            else
            {
                var i = FreeIndex(p.SpellTrapZones, ref _stRound);
                p.SpellTrapZones[i].Occupant = inst;
                where = "ST" + (i + 1);
            }

            _s.Space.SyncFromEngine(_engine, _db);
            Seated++;
            LastSeated = d.name + " · " + where;
            FreeUiKit.PlayConfirm();
            // a card the database has no art for yet stands as a blank slab on the field (the panel shows its card back)
            SetStatus(d.name + " on " + where + (HasModel(d.id) ? " · model" : _db.GetArt(d.id) != null ? " · art holo" : " · no art yet"));
        }

        static int FreeIndex(IList<FieldZone> zones, ref int round)
        {
            for (var i = 0; i < zones.Count; i++)
                if (zones[i] != null && zones[i].Occupant == null)
                    return i;
            var r = round % zones.Count;
            round++;
            return r;
        }

        void ClearField()
        {
            FreeUiKit.PlaySelect();
            if (_engine?.Player == null) return;
            Clear(_engine.Player);
            _s.Space.SyncFromEngine(_engine, _db);
            SetStatus("Field cleared.");
        }

        void SetStatus(string msg)
        {
            if (_status != null) _status.text = msg ?? "";
        }
    }
}
