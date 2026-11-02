using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Data;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q4d (owner: "add consistent looking menus to the missing areas"): a stone tablet's pull, shown. Offering Set Energy at the
    /// Bazaar opened a tablet and threw the cards away (the row only refreshed); now the pulled cards deal out over a dim in the
    /// universe's look: "TABLET OPENED · {SET}" in the anime lettering, the cards' art in a fan, each with its name, and a gold
    /// COLLECT plate that closes it (the cards are already in the bag: StoneTabletService.TryOpen put them there). On the
    /// root canvas of whatever opened it, over everything; a tap anywhere after the deal also closes it.
    /// </summary>
    public sealed class TabletReveal : MonoBehaviour
    {
        public const float DealStep = .09f, DealTime = .32f;

        readonly List<RectTransform> _cards = new();
        readonly List<Vector2> _home = new();
        float _t0;
        int _shown;

        public int CardCount => _cards.Count;

        public static TabletReveal Show(Transform anyUnderCanvas, string setCode, IList<int> cardIds)
        {
            if (anyUnderCanvas == null || cardIds == null || cardIds.Count == 0) return null;
            var cv = anyUnderCanvas.GetComponentInParent<Canvas>();
            if (cv == null) return null;
            var root = cv.rootCanvas.transform as RectTransform;
            var go = new GameObject("TabletReveal", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            go.transform.SetAsLastSibling();
            var rt = go.GetComponent<RectTransform>();
            UiTheme.Stretch(rt);
            var dim = go.GetComponent<Image>();
            dim.sprite = UiFoundation.WhiteSprite();
            // nearly opaque: UI blends in linear space here, so .82 left a white label at about 46 % brightness (18 % linear),
            // crossing the card names; .95 leaves it near 25 % (5 % linear) and the pull stands alone over a faint universe
            dim.color = new Color(CosmosPaint.DimInk.r, CosmosPaint.DimInk.g, CosmosPaint.DimInk.b, .95f);
            var r = go.AddComponent<TabletReveal>();
            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (r.Dealt) r.Close();
            });
            r.Build(rt, setCode, cardIds);
            return r;
        }

        public bool Dealt => _cards.Count == 0 || Time.unscaledTime - _t0 > (_cards.Count - 1) * DealStep + DealTime;

        void Build(RectTransform root, string setCode, IList<int> ids)
        {
            var size = root.rect.size;
            var port = size.y > size.x;
            var k = Mathf.Max(.4f, port ? size.x / 1080f : size.y / 1080f);
            var db = CardDatabase.Load();

            var title = Text(root, "Title", "TABLET OPENED", .5f, port ? .86f : .88f, size.x * .9f, 90f * k);
            AnimeType.Title(title, Mathf.RoundToInt((port ? 74 : 60) * k), 2.6f * k, tracking: 2f * k);
            var sub = Text(root, "Set", (setCode ?? "").ToUpperInvariant() + "  ·  " + ids.Count + " cards to your bag", .5f,
                port ? .815f : .805f, size.x * .9f, 40f * k);
            AnimeType.Sub(sub, Mathf.RoundToInt((port ? 30 : 22) * k));

            // the fan: one row in landscape, two in portrait; each card's art with its name under it
            var rows = port ? 2 : 1;
            var perRow = Mathf.CeilToInt(ids.Count / (float)rows);
            var cw = Mathf.Min(size.x * .9f / perRow - 10f * k, (port ? 190f : 150f) * k);
            var ch = cw * 1.46f;
            for (var i = 0; i < ids.Count; i++)
            {
                var row = i / perRow;
                var col = i % perRow;
                var n = Mathf.Min(perRow, ids.Count - row * perRow);
                var x = (col - (n - 1) * .5f) * (cw + 10f * k);
                var y = (port ? (row == 0 ? .14f : -.17f) : -.02f) * size.y;
                var card = new GameObject("Card" + i, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                card.SetParent(root, false);
                card.anchorMin = card.anchorMax = new Vector2(.5f, .5f);
                card.sizeDelta = new Vector2(cw, ch);
                var home = new Vector2(x, y);
                card.anchoredPosition = home;
                card.localRotation = Quaternion.Euler(0f, 0f, (col - (n - 1) * .5f) * -2.2f);
                var img = card.GetComponent<Image>();
                var def = db != null ? db.Get(ids[i]) : null;
                img.sprite = db != null ? db.GetArt(ids[i]) : null;
                if (img.sprite == null) img.sprite = WRLDZ.Presentation.StreamingSprite.CardBack();   // no art yet: the card back
                if (img.sprite == null) img.sprite = UiFoundation.WhiteSprite();
                img.preserveAspect = true;
                img.raycastTarget = false;
                var name = Text(card, "Name", def != null ? def.name : "#" + ids[i], .5f, 0f, cw * 1.1f, 40f * k);
                name.rectTransform.anchorMin = name.rectTransform.anchorMax = new Vector2(.5f, 0f);
                name.rectTransform.anchoredPosition = new Vector2(0f, -22f * k);
                AnimeType.Sub(name, Mathf.RoundToInt((port ? 20 : 15) * k));
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                card.localScale = Vector3.zero;
                _cards.Add(card);
                _home.Add(home);
            }

            // COLLECT
            var go = new GameObject("Collect", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            var brt = go.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(.5f, port ? .07f : .1f);
            brt.sizeDelta = new Vector2((port ? 420f : 340f) * k, (port ? 110f : 84f) * k);
            var hit = go.GetComponent<Image>();
            hit.sprite = UiFoundation.WhiteSprite();
            hit.color = new Color(1f, 1f, 1f, 0f);
            go.GetComponent<Button>().onClick.AddListener(Close);
            var plate = new GameObject("Plate", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
            plate.transform.SetParent(go.transform, false);
            UiTheme.Stretch(plate.GetComponent<RectTransform>());
            var p = plate.GetComponent<CosmosPlate>();
            p.Look = CosmosPlate.Style.Gold;
            p.Chamfer = 14f * k;
            p.raycastTarget = false;
            go.AddComponent<CosmosPlateHover>().Plate = p;
            var lbl = Text(go.transform, "Title", "COLLECT", .5f, .5f, brt.sizeDelta.x, brt.sizeDelta.y);
            AnimeType.Title(lbl, Mathf.RoundToInt((port ? 40 : 32) * k), 1.4f * k, tracking: 1.5f * k, keyline: AnimeType.Cream,
                bands: new List<(Color, float, float)>
                    { (new Color(.30f, .14f, .04f, 1f), 0f, .52f), (new Color(.16f, .07f, .02f, 1f), .52f, 1f) });
            _t0 = Time.unscaledTime;
            Tick();
        }

        static Text Text(Transform parent, string name, string text, float ax, float ay, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.sizeDelta = new Vector2(w, h);
            t.text = text;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.font = AnimeType.Caption(out _);
            return t;
        }

        void Update() => Tick();

        /// <summary>Its screen closed under it (BACK, a route): it goes too, never to come back over a later screen.</summary>
        void OnDisable()
        {
            if (gameObject != null) Destroy(gameObject);
        }

        /// <summary>The deal: each card in turn rises from below the fan and pops to size (ease-out-back).</summary>
        void Tick()
        {
            var now = Time.unscaledTime - _t0;
            var shown = 0;
            for (var i = 0; i < _cards.Count; i++)
            {
                var u = Mathf.Clamp01((now - i * DealStep) / DealTime);
                if (u > 0f) shown++;
                const float c1 = 1.70158f, c3 = c1 + 1f;
                var y = u - 1f;
                var e = u <= 0f ? 0f : 1f + c3 * y * y * y + c1 * y * y;
                _cards[i].localScale = Vector3.one * Mathf.Max(0f, e);
                _cards[i].anchoredPosition = _home[i] + new Vector2(0f, -(1f - Mathf.Clamp01(u * 1.4f)) * 80f);
            }

            if (shown != _shown)
            {
                if (shown > _shown) FreeUiKit.PlayClick();
                _shown = shown;
            }
        }

        public void Close()
        {
            FreeUiKit.PlaySelect();
            Destroy(gameObject);
        }
    }
}
