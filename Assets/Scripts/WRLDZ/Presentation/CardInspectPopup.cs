using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Data;
using WRLDZ.Duel;
using WRLDZ.UI;
using WRLDZ.UI.MenuV6;
using WRLDZ.UI.Shell;

namespace WRLDZ.Presentation
{
    /// <summary>
    /// Full legal TCG card popup — only when the player selects a card.
    /// Shows art, frame info, stats, and complete effect text, plus legal actions.
    /// Local-only (never reveals hidden info to the opponent).
    /// </summary>
    public class CardInspectPopup : MonoBehaviour
    {
        GameObject _root;
        Image _art;
        Image _cardFrame;
        Text _title;
        Text _typeLine;
        Text _stats;
        Text _desc;
        Transform _actionRow;
        CardDatabase _db;
        Action _onClose;
        Coroutine _hideCo;
        CardInstance _shownCard;
        int _showGen;

        /// <summary>Q9d: built in the universe look (DuelCosmos.On when Build ran); false keeps every path as before.</summary>
        bool _cosmos;

        /// <summary>Q9e: the rects <see cref="CosmosPlace"/> lays out on every show (universe only).</summary>
        RectTransform _panelRt, _previewRt, _descRt, _actionsRt;
        Button _cornerClose;

        /// <summary>Q9f: an action chip's inner margin each side (stage px): the pre-duel START DUEL's words sit 22 px inside
        /// its plate (q9e SetupConfirm / Title rects), clear of the 12 px chamfer and the rim.</summary>
        const float ChipPad = 22f;

        /// <summary>Q9f: the action row's words (the plays and CLOSE), lettered at one size by <see cref="EvenRow"/>.</summary>
        readonly List<RowWord> _rowWords = new();

        /// <summary>Card currently shown (null if closed).</summary>
        public CardInstance ShownCard => IsOpen ? _shownCard : null;

        public static CardInspectPopup Create(Transform canvasRoot)
        {
            var host = new GameObject("CardInspectPopup", typeof(RectTransform));
            host.transform.SetParent(canvasRoot, false);
            Stretch(host.GetComponent<RectTransform>());
            var pop = host.AddComponent<CardInspectPopup>();
            pop.Build(host.transform);
            host.SetActive(false);
            return pop;
        }

        void Build(Transform root)
        {
            _root = root.gameObject;
            // Q9d (owner 2026-11-10: "Be sure to include preduel and duel UI"): the universe look, decided once per build
            _cosmos = DuelCosmos.On;

            // Dimmer
            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image), typeof(Button));
            dim.transform.SetParent(root, false);
            Stretch(dim.GetComponent<RectTransform>());
            var dimImg = dim.GetComponent<Image>();
            dimImg.sprite = UiFoundation.WhiteSprite();
            dimImg.color = new Color(0f, 0f, 0f, 0.18f);
            dimImg.raycastTarget = true;
            dim.GetComponent<Button>().onClick.AddListener(Hide);
            // Q9d: the universe's dim ink at this popup's own light alpha (the field stays visible behind the card)
            if (_cosmos) DuelCosmos.Dim(dimImg, 0.18f);

            // Card panel — dark sheet with framed legal card (CYDB templates)
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(root, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.16f, 0.28f);
            prt.anchorMax = new Vector2(0.84f, 0.78f);
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;
            var pimg = panel.GetComponent<Image>();
            pimg.sprite = UiFoundation.WhiteSprite();
            pimg.color = new Color(0.04f, 0.06f, 0.10f, 0.55f);
            pimg.raycastTarget = true;
            // Q9d: under the universe a glass slate with its gold rim instead (no Eldritch slate, L-ticks, holo scan or callout
            // frame); the panel's own Image goes clear and stays the tap blocker. Q9e: opaque, so the board HUD, the 3D figures
            // and the world captions no longer read through under the card's words
            if (_cosmos) DuelCosmos.Panel(pimg, 22f, opaque: true);
            else HubChrome.QuietFill(pimg, new Color(0.04f, 0.06f, 0.10f, 0.55f), DuelystUi.Gold);
            if (!_cosmos) MenuHoloPulse.Attach(panel, scan: true, breathe: false);
            var glass = _cosmos ? null : ImagineAssets.HudCalloutGlass() ?? ImagineAssets.HudIslandGlass();
            if (glass != null)
            {
                var frame = new GameObject("Frame", typeof(RectTransform), typeof(Image));
                frame.transform.SetParent(panel.transform, false);
                Stretch(frame.GetComponent<RectTransform>());
                var fi = frame.GetComponent<Image>();
                fi.sprite = glass;
                fi.color = Color.white;
                fi.raycastTarget = false;
            }

            // Framed card preview (left) — template + art hole
            var cardPreview = new GameObject("CardPreview", typeof(RectTransform), typeof(Image));
            cardPreview.transform.SetParent(panel.transform, false);
            var cprt = cardPreview.GetComponent<RectTransform>();
            cprt.anchorMin = new Vector2(0.04f, 0.22f);
            cprt.anchorMax = new Vector2(0.40f, 0.94f);
            cprt.offsetMin = Vector2.zero;
            cprt.offsetMax = Vector2.zero;
            _cardFrame = cardPreview.GetComponent<Image>();
            _cardFrame.sprite = UiFoundation.WhiteSprite();
            _cardFrame.preserveAspect = true;
            _cardFrame.color = Color.white;
            _cardFrame.raycastTarget = false;

            var artGo = new GameObject("Art", typeof(RectTransform), typeof(Image));
            artGo.transform.SetParent(cardPreview.transform, false);
            var artRt = artGo.GetComponent<RectTransform>();
            artRt.anchorMin = YgoCardFrames.ArtAnchorMin;
            artRt.anchorMax = YgoCardFrames.ArtAnchorMax;
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;
            _art = artGo.GetComponent<Image>();
            _art.sprite = UiFoundation.WhiteSprite();
            _art.preserveAspect = false;
            _art.color = Color.white;
            _art.raycastTarget = false;

            // Title / type / stats (right of card)
            _title = MakeText(panel.transform, "Title", 18, true,
                0.42f, 0.84f, 0.90f, 0.96f, WrldzTheme.GoldHot, TextAnchor.MiddleLeft);

            _typeLine = MakeText(panel.transform, "Type", 13, false,
                0.42f, 0.76f, 0.96f, 0.84f, WrldzTheme.Cyan, TextAnchor.MiddleLeft);

            _stats = MakeText(panel.transform, "Stats", 14, true,
                0.42f, 0.68f, 0.96f, 0.76f, Color.white, TextAnchor.MiddleLeft);

            // Full legal text (scroll area) — right + bottom
            var scrollGo = new GameObject("DescScroll", typeof(RectTransform), typeof(Image), typeof(Mask));
            scrollGo.transform.SetParent(panel.transform, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.42f, 0.20f);
            srt.anchorMax = new Vector2(0.96f, 0.66f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            var simg = scrollGo.GetComponent<Image>();
            simg.sprite = UiFoundation.WhiteSprite();
            simg.color = new Color(0.02f, 0.03f, 0.06f, 0.35f);
            scrollGo.GetComponent<Mask>().showMaskGraphic = true;

            var descGo = new GameObject("Desc", typeof(RectTransform), typeof(Text));
            descGo.transform.SetParent(scrollGo.transform, false);
            Stretch(descGo.GetComponent<RectTransform>(), 8, 6);
            _desc = descGo.GetComponent<Text>();
            WrldzType.Style(_desc, 15, display: false);
            _desc.color = new Color(0.92f, 0.93f, 0.96f, 1f);
            _desc.alignment = TextAnchor.UpperLeft;
            _desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            _desc.verticalOverflow = VerticalWrapMode.Overflow;
            _desc.raycastTarget = false;

            // Actions row
            var acts = new GameObject("Actions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            acts.transform.SetParent(panel.transform, false);
            var art2 = acts.GetComponent<RectTransform>();
            art2.anchorMin = new Vector2(0.04f, 0.03f);
            art2.anchorMax = new Vector2(0.96f, 0.18f);
            art2.offsetMin = Vector2.zero;
            art2.offsetMax = Vector2.zero;
            var h = acts.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 8;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.padding = new RectOffset(4, 4, 2, 2);
            _actionRow = acts.transform;

            // Close chip
            var close = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
            close.transform.SetParent(panel.transform, false);
            var crt = close.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.88f, 0.92f);
            crt.anchorMax = new Vector2(0.98f, 0.99f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;
            var cimg = close.GetComponent<Image>();
            cimg.sprite = DuelystUi.BtnClose() ?? UiFoundation.WhiteSprite();
            cimg.color = Color.white;
            cimg.preserveAspect = true;
            var cbtn = close.GetComponent<Button>();
            cbtn.targetGraphic = cimg;
            cbtn.onClick.AddListener(Hide);
            var ct = MakeText(close.transform, "X", 18, true, 0, 0, 1, 1, Color.white, TextAnchor.MiddleCenter);
            ct.text = "✕";

            if (_cosmos)
            {
                // Q9d: the universe's lettering and plates over what was built (names, rects and taps stay): the name in the
                // anime display lettering at the universe popup's size (QUIT, the ARTIFACTS inspect), the type line warm gold
                // and the stats in the caption face, the card text in the caption face (stepping down to fit its box, which
                // no longer shows its navy fill), the card framed by a gold rim and the corner close as the cosmos gold X
                DuelCosmos.Title(_title, 0.63f);
                CosmosLine(_typeLine, true);
                CosmosLine(_stats, false);
                scrollGo.GetComponent<Mask>().showMaskGraphic = false;   // its Image stays the stencil
                DuelCosmos.Sub(_desc, CosmosPaint.CaptionSize(DuelCosmos.Port(_desc.transform)) /
                                      (float)CosmosPaint.HeadSub(DuelCosmos.Port(_desc.transform)), figures: false);
                _desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                _desc.verticalOverflow = VerticalWrapMode.Truncate;
                _desc.resizeTextMaxSize = _desc.fontSize;
                _desc.resizeTextMinSize = Mathf.Max(10, Mathf.RoundToInt(_desc.fontSize * 0.5f));
                _desc.resizeTextForBestFit = true;
                CardRim(_cardFrame);
                // Q9e: the universe popup's corner X (placed again on every show, CosmosPlace)
                _panelRt = prt;
                _previewRt = cprt;
                _descRt = srt;
                _actionsRt = art2;
                _cornerClose = cbtn;
                DuelCosmos.CloseCorner(cbtn);
            }
        }

        public void Show(CardInstance card, CardDatabase db, bool showFace, List<(string label, Color color, Action act)> actions,
            Action onClose = null, string closeLabel = "CLOSE")
        {
            if (card == null) return;
            _showGen++;
            _db = db;
            _onClose = onClose;
            _shownCard = card;
            if (_hideCo != null)
            {
                StopCoroutine(_hideCo);
                _hideCo = null;
            }
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            if (_cosmos) CosmosPlace();   // Q9e

            var def = card.Def ?? db?.Get(card.CardId);
            var face = showFace;

            // CardArt/{id}.jpg = full TCG face. Prefer that as the whole card image.
            // Backs use StreamingSprite / YgoFrames card-back packs.
            if (_cardFrame != null)
            {
                if (face)
                {
                    var fullFace = db?.GetArt(TokenArtCatalog.ResolveArtId(card));
                    _cardFrame.sprite = fullFace
                                        ?? YgoCardFrames.FrameFor(def)
                                        ?? UiFoundation.WhiteSprite();
                    _cardFrame.color = Color.white;
                    _cardFrame.preserveAspect = true;
                }
                else
                {
                    _cardFrame.sprite = StreamingSprite.CardBack()
                                        ?? YgoCardFrames.CardBack()
                                        ?? UiFoundation.WhiteSprite();
                    _cardFrame.color = Color.white;
                }
            }

            if (_cosmos) FitRim(_cardFrame);   // Q9d: the gold rim follows the face / back just set

            // Secondary art layer only needed for blank-template + crop path (no full face).
            if (_art != null)
            {
                var fullFace = face ? db?.GetArt(TokenArtCatalog.ResolveArtId(card)) : null;
                if (face && fullFace == null)
                {
                    _art.enabled = true;
                    _art.sprite = UiFoundation.WhiteSprite();
                    _art.color = new Color(0.2f, 0.25f, 0.35f, 1f);
                    var artRt = _art.rectTransform;
                    artRt.anchorMin = YgoCardFrames.ArtAnchorMin;
                    artRt.anchorMax = YgoCardFrames.ArtAnchorMax;
                }
                else
                {
                    // Full face already on _cardFrame, or face-down back — hide nested art
                    _art.enabled = false;
                }
            }

            if (_title != null)
                _title.text = face ? (card.Name ?? def?.name ?? "Card") : "Set Card";

            if (_typeLine != null)
            {
                if (!face)
                    _typeLine.text = "Face-down · information hidden";
                else if (def != null)
                    _typeLine.text = BuildTypeLine(def, _cosmos);
                else
                    _typeLine.text = card.Def?.type ?? "";
            }

            if (_stats != null)
            {
                if (!face)
                    _stats.text = "—";
                else if (def != null && def.IsMonster)
                {
                    var atk = $"ATK {card.CurrentAtk}  /  DEF {card.CurrentDef}";
                    var rest = $"Level {card.Level}   ·   {def.attribute} / {def.race}";
                    // Q9e: in portrait the line takes two rows (in one it stepped down to its smallest size, q9d port)
                    _stats.text = _cosmos && DuelCosmos.Port(_stats.transform) ? atk + "\n" + rest : atk + "   ·   " + rest;
                }
                else if (def != null)
                    _stats.text = def.type ?? "Spell/Trap";
                else
                    _stats.text = "";
            }

            if (_desc != null)
            {
                if (!face)
                    _desc.text = "This card is set. Its identity and text are hidden until it is flipped or activated.";
                else
                    _desc.text = BuildFullText(def, card);
            }

            // Actions — DestroyImmediate so a same-frame re-Show cannot stack duplicates
            for (var i = _actionRow.childCount - 1; i >= 0; i--)
                DestroyImmediate(_actionRow.GetChild(i).gameObject);
            _rowWords.Clear();   // Q9f

            if (actions != null)
            {
                var primary = true;   // Q9d: the first play wears the gold plate under the universe
                foreach (var a in actions)
                {
                    var label = a.label;
                    var col = a.color;
                    var act = a.act;
                    var btnGo = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button),
                        typeof(LayoutElement));
                    btnGo.transform.SetParent(_actionRow, false);
                    var le = btnGo.GetComponent<LayoutElement>();
                    le.preferredHeight = 58;
                    le.minHeight = 52;
                    le.minWidth = 72;
                    le.preferredWidth = Mathf.Clamp(18 + label.Length * 11, 88, 160);
                    le.flexibleWidth = 1;
                    var img = btnGo.GetComponent<Image>();
                    var chip = col.r > 0.45f && col.g < 0.35f
                        ? ImagineAssets.HudChipDanger()
                        : col.r > 0.5f && col.g > 0.4f
                            ? ImagineAssets.HudChipGold()
                            : ImagineAssets.HudChipCyan();
                    img.sprite = chip ?? UiFoundation.WhiteSprite();
                    img.type = Image.Type.Simple;
                    img.color = chip != null ? Color.white : new Color(col.r, col.g, col.b, 0.38f);
                    var btn = btnGo.GetComponent<Button>();
                    btn.targetGraphic = img;
                    btn.onClick.AddListener(() =>
                    {
                        FreeUiKit.PlayClick();
                        var gen = _showGen;
                        act?.Invoke();
                        // Close after the play, but keep the overlay up this frame
                        // so the same click cannot fall through onto the hand/field.
                        // If Invoke opened a new inspect (target menu), do not hide it.
                        HideAfterPointer(gen);
                    });
                    var t = MakeText(btnGo.transform, "L", 16, true, 0, 0, 1, 1, Color.white,
                        TextAnchor.MiddleCenter);
                    t.text = label;
                    WrldzType.StyleButtonLabel(t, 16, display: true);
                    t.resizeTextForBestFit = true;
                    t.resizeTextMinSize = 14;
                    t.resizeTextMaxSize = 24;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    if (_cosmos)
                    {
                        var look = CosmosLook(col, primary);
                        CosmosChip(btn, t, look);   // Q9d
                        // Q9f: as wide as its words at the capsule size plus its margins, at least the margins: a row too
                        // narrow for every word at that size gives each chip its words' share, so they step down together
                        var k = DuelCosmos.K(btnGo.transform);
                        le.minWidth = 2f * ChipPad * k;
                        le.preferredWidth = ChipWords(t) + 2f * ChipPad * k;
                        AddRowWord(t, look);
                    }

                    primary = false;
                }
            }

            // Always Close
            var closeGo = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button),
                typeof(LayoutElement));
            closeGo.transform.SetParent(_actionRow, false);
            var closeLe = closeGo.GetComponent<LayoutElement>();
            closeLe.preferredHeight = 58;
            closeLe.minWidth = 72;
            closeLe.preferredWidth = 96;
            closeLe.flexibleWidth = 0;
            var cImg = closeGo.GetComponent<Image>();
            cImg.sprite = DuelystUi.BtnSecondary() ?? UiFoundation.WhiteSprite();
            cImg.type = cImg.sprite != null && cImg.sprite.border.sqrMagnitude > 0
                ? Image.Type.Sliced
                : Image.Type.Simple;
            cImg.color = Color.white;
            closeGo.GetComponent<Button>().onClick.AddListener(Hide);
            var ct = MakeText(closeGo.transform, "L", 16, true, 0, 0, 1, 1, Color.white, TextAnchor.MiddleCenter);
            ct.text = string.IsNullOrEmpty(closeLabel) ? "CLOSE" : closeLabel;
            WrldzType.StyleButtonLabel(ct, 16, display: true);
            ct.resizeTextForBestFit = true;
            ct.resizeTextMinSize = 14;
            ct.resizeTextMaxSize = 22;
            if (_cosmos)
            {
                // Q9d: CLOSE / CANCEL on a glass chip
                var k = DuelCosmos.K(closeGo.transform);
                CosmosChip(closeGo.GetComponent<Button>(), ct, CosmosPlate.Style.Glass);
                // Q9f: sized as the plays are (its words at the capsule size plus its margins), then the row's words at one size
                closeLe.minWidth = 2f * ChipPad * k;
                closeLe.preferredWidth = ChipWords(ct) + 2f * ChipPad * k;
                AddRowWord(ct, CosmosPlate.Style.Glass);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_actionsRt != null ? _actionsRt : (RectTransform)_actionRow);
                EvenRow();
            }
        }

        /// <summary>Q9f: a resize (the canvas turned, its first layout) fits the action words again and evens them.</summary>
        void LateUpdate()
        {
            if (!_cosmos || _rowWords.Count == 0) return;
            foreach (var w in _rowWords)
                if (w.Moved())
                {
                    EvenRow();
                    return;
                }
        }

        public void Hide()
        {
            Hide(invokeClose: true);
        }

        /// <summary>Close without firing onClose (switching to another overlay).</summary>
        public void HideQuiet() => Hide(invokeClose: false);

        void Hide(bool invokeClose)
        {
            if (_hideCo != null)
            {
                StopCoroutine(_hideCo);
                _hideCo = null;
            }

            if (_root != null) _root.SetActive(false);
            _shownCard = null;
            var close = _onClose;
            _onClose = null;
            if (invokeClose)
                close?.Invoke();
        }

        /// <summary>
        /// Close after a play/action without letting this pointer click land on
        /// the hand or field underneath (which would reopen the viewer).
        /// Skips hide when <see cref="Show"/> ran during the click (target menu).
        /// </summary>
        public void HideAfterPointer(int gen = -1)
        {
            if (gen >= 0 && _showGen != gen)
                return;

            if (_root == null || !_root.activeSelf)
            {
                // Action already closed the sheet (disk placement). Do not fire onClose.
                return;
            }

            if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                if (gen < 0 || _showGen == gen)
                    Hide();
                return;
            }

            if (_hideCo != null) StopCoroutine(_hideCo);
            var captured = gen >= 0 ? gen : _showGen;
            _hideCo = StartCoroutine(HideEndOfFrame(captured));
        }

        System.Collections.IEnumerator HideEndOfFrame(int gen)
        {
            // Two frames: EventSystem finishes the click, then any same-frame
            // Refresh/rebuild cannot reopen before we go away.
            yield return null;
            yield return null;
            _hideCo = null;
            if (_showGen != gen) yield break;
            Hide();
        }

        public bool IsOpen => _root != null && _root.activeSelf;

        static string BuildTypeLine(CardDef def, bool cosmos = false)
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(def.type)) sb.Append(def.type);
            // Q9e: the frame is the data's lowercase restatement of the type ("Effect Monster · effect"): not shown
            if (!cosmos && !string.IsNullOrEmpty(def.frameType)) sb.Append("  ·  ").Append(def.frameType);
            if (!string.IsNullOrEmpty(def.archetype)) sb.Append("  ·  ").Append(def.archetype);
            return sb.ToString();
        }

        static string BuildFullText(CardDef def, CardInstance card)
        {
            if (def == null)
                return card?.Name ?? "No text available.";

            var sb = new StringBuilder();
            // Official-style card text block
            if (def.IsMonster)
            {
                sb.AppendLine($"[{def.race}/{(def.type.Contains("Effect") ? "Effect" : "Normal")}]");
                if (def.level > 0) sb.AppendLine($"Level {def.level}");
            }
            else
            {
                sb.AppendLine($"[{def.type}]");
            }

            sb.AppendLine();
            var text = string.IsNullOrWhiteSpace(def.desc) ? "(No card text in database.)" : def.desc.Trim();
            sb.Append(text);
            return sb.ToString();
        }

        static Text MakeText(Transform parent, string name, int size, bool title,
            float x0, float y0, float x1, float y1, Color c, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var t = go.GetComponent<Text>();
            WrldzType.Style(t, size, display: title);
            t.color = c;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        static void Stretch(RectTransform r, float padX = 0, float padY = 0)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(padX, padY);
            r.offsetMax = new Vector2(-padX, -padY);
        }

        /// <summary>
        /// Q9e: the sheet's geometry on every show (the canvas may have turned since the build): clear of the board island
        /// (DuelCosmos.ClearOfBoard; portrait from the built 28 %), the plays one row of universe capsules
        /// (CosmosPaint.CapsuleMin: 72 / 96 stage px, 16 px off the slate's foot) instead of 15 % of the sheet's height, the
        /// card and its text down to 12 px above that row, the X in the corner.
        /// </summary>
        void CosmosPlace()
        {
            if (_panelRt == null) return;
            DuelCosmos.ClearOfBoard(_panelRt, 0.28f);
            var k = DuelCosmos.K(_panelRt);
            var foot = 16f * k;
            var row = CosmosPaint.CapsuleMin(DuelCosmos.Port(_panelRt)) * k;
            if (_actionsRt != null)
            {
                _actionsRt.anchorMin = new Vector2(_actionsRt.anchorMin.x, 0f);
                _actionsRt.anchorMax = new Vector2(_actionsRt.anchorMax.x, 0f);
                _actionsRt.offsetMin = new Vector2(0f, foot);
                _actionsRt.offsetMax = new Vector2(0f, foot + row);
            }

            var floor = foot + row + 12f * k;
            foreach (var rt in new[] { _previewRt, _descRt })
            {
                if (rt == null) continue;
                rt.anchorMin = new Vector2(rt.anchorMin.x, 0f);
                rt.offsetMin = new Vector2(rt.offsetMin.x, floor);
            }

            DuelCosmos.CloseCorner(_cornerClose);
        }

        /// <summary>Q9e: the width a chip's words take at their fitter's base size (the size the chip's height gives them),
        /// letter spacing included. Q9f: measured as TextFx.FitWidth measures (the spacing after every letter), rounded up
        /// and a px spare, so a label given exactly this width keeps that size.</summary>
        static float ChipWords(Text t)
        {
            if (t == null || !t.TryGetComponent(out DuelTextFit fit)) return 0f;
            var keep = t.fontSize;
            t.fontSize = fit.BaseSize;
            var w = t.preferredWidth + (t.text ?? "").Length * fit.Tracking;
            t.fontSize = keep;
            return Mathf.Ceil(w) + 1f;
        }

        /// <summary>Q9d: a one-line caption in the universe's caption face (the sheets' caption size on this canvas), cream or
        /// warm gold, refitted to its rect whenever its words change.</summary>
        static void CosmosLine(Text t, bool warm)
        {
            if (t == null) return;
            var port = DuelCosmos.Port(t.transform);
            DuelCosmos.Sub(t, CosmosPaint.CaptionSize(port) / (float)CosmosPaint.HeadSub(port), warm);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            DuelTextFit.Attach(t, t.fontSize, Mathf.Max(8, Mathf.RoundToInt(t.fontSize * 0.6f)), tracking: 0f);
        }

        /// <summary>Q9d: a gold rim (a rim-only cosmos plate) hugging the card picture inside a preserve-aspect Image; the card
        /// keeps its own pixels. <see cref="FitRim"/> follows the sprite's shape.</summary>
        static void CardRim(Image card)
        {
            if (card == null) return;
            var go = new GameObject("CardRim", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate),
                typeof(AspectRatioFitter));
            go.transform.SetParent(card.transform, false);
            var k = DuelCosmos.K(card.transform);
            var p = go.GetComponent<CosmosPlate>();
            p.Look = CosmosPlate.Style.Glass;
            p.RimOnly = true;
            p.Chamfer = 6f * k;
            p.RimPx = Mathf.Max(1.5f, 2f * k);
            p.raycastTarget = false;
            go.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            FitRim(card);
        }

        static void FitRim(Image card)
        {
            if (card == null) return;
            var rim = card.transform.Find("CardRim");
            if (rim == null || !rim.TryGetComponent(out AspectRatioFitter f)) return;
            var s = card.sprite;
            f.aspectRatio = s != null && s.rect.height > 1f ? s.rect.width / s.rect.height : 0.686f;
        }

        /// <summary>Q9d: an action chip as a DuelCosmos chip (the plate, the anime lettering in the plate's tone, the hover
        /// light). Q9e: the words in upper case, as every other duel chip ("SUMMON ATK"); they step down further than a menu
        /// chip's (the long plays, "SPECIAL SUMMON (1/2)"). Q9f: <see cref="ChipPad"/> inside each side (was 10 px: SUMMON ATK
        /// ran to the gold plate's rims).</summary>
        static void CosmosChip(Button b, Text label, CosmosPlate.Style look)
        {
            if (b == null || label == null) return;
            var pad = ChipPad * DuelCosmos.K(b.transform);
            var rt = label.rectTransform;
            rt.offsetMin = new Vector2(pad, 0f);
            rt.offsetMax = new Vector2(-pad, 0f);
            DuelCosmos.Chip(b, look, upper: true, label: label);
            if (label.TryGetComponent(out DuelTextFit fit))
            {
                fit.MinSize = Mathf.Max(10, Mathf.RoundToInt(fit.BaseSize * 0.4f));
                fit.Refit();
            }
        }

        /// <summary>Q9f: one word of the action row, with what its fitter and its lettering were built at.</summary>
        sealed class RowWord
        {
            public Text T;
            public DuelTextFit Fit;
            public InkKeyline Line;
            public Shadow Drop;
            public Color LineColor;
            public int Base, Min;
            public float Share, Track, Key;
            public Vector2 Drop0, Seen = new(-1f, -1f);

            /// <summary>Its rect changed since <see cref="EvenRow"/> last saw it.</summary>
            public bool Moved()
            {
                if (T == null) return false;
                var s = T.rectTransform.rect.size;
                return Mathf.Abs(s.x - Seen.x) > .5f || Mathf.Abs(s.y - Seen.y) > .5f;
            }
        }

        /// <summary>Q9f: records a chip's words after <see cref="CosmosChip"/> lettered them (DuelCosmos.Letter: the fitter,
        /// the keyline in cream on gold and in ink otherwise, AnimeType.Title's drop at (.6, -1.3) x the keyline).</summary>
        void AddRowWord(Text t, CosmosPlate.Style look)
        {
            if (t == null || !t.TryGetComponent(out DuelTextFit fit)) return;
            var w = new RowWord
            {
                T = t,
                Fit = fit,
                Base = fit.BaseSize,
                Min = fit.MinSize,
                Share = fit.HeightShare,
                Track = fit.Tracking,
                LineColor = look == CosmosPlate.Style.Gold ? AnimeType.Cream : AnimeType.Ink
            };
            t.TryGetComponent(out w.Line);
            foreach (var s in t.GetComponents<Shadow>())
                if (!(s is Outline))
                {
                    w.Drop = s;
                    break;
                }

            if (w.Drop != null)
            {
                w.Drop0 = w.Drop.effectDistance;
                w.Key = -w.Drop0.y / 1.3f;
            }

            _rowWords.Add(w);
        }

        /// <summary>
        /// Q9f: the action row's words at one size (q9e port: SUMMON ATK, SET FACE-DOWN and CLOSE each best-fitted to its own
        /// chip at three sizes): each fitted to its own chip from the capsule size, then all set to the smallest of those. Each
        /// fitter then holds that size through its own refits; the keyline, the drop and the letter spacing scale with it, so
        /// the gold chip's ink keeps its full-size proportions (ink on gold, as START DUEL). Again on every show and on a resize
        /// (<see cref="LateUpdate"/>).
        /// </summary>
        void EvenRow()
        {
            var size = int.MaxValue;
            foreach (var w in _rowWords)
            {
                if (w.T == null || w.Fit == null) continue;
                w.Fit.BaseSize = w.Base;
                w.Fit.MinSize = w.Min;
                w.Fit.HeightShare = w.Share;
                w.Fit.Tracking = w.Track;
                w.Fit.Refit();
                size = Mathf.Min(size, w.T.fontSize);
            }

            foreach (var w in _rowWords)
            {
                if (w.T == null) continue;
                w.Seen = w.T.rectTransform.rect.size;
                if (w.Fit == null || size == int.MaxValue) continue;
                var r = size / (float)Mathf.Max(1, w.Base);
                w.Fit.BaseSize = size;
                w.Fit.MinSize = Mathf.Min(w.Min, size);
                w.Fit.HeightShare = 0f;
                w.Fit.Tracking = w.Track * r;
                w.Fit.Refit();
                if (w.Line != null && w.Key > 0f) w.Line.Set(w.LineColor, Mathf.Max(1f, w.Key * r));
                if (w.Drop != null) w.Drop.effectDistance = w.Drop0 * r;
            }
        }

        /// <summary>Q9d: the plate an action wears: the red chip (Attack) stays danger, the first play (the primary, unless it
        /// is a muted note such as "Need 2 on field") and a gold chip go gold, the rest glass.</summary>
        static CosmosPlate.Style CosmosLook(Color col, bool primary)
        {
            if (col.r > 0.45f && col.g < 0.35f) return CosmosPlate.Style.Danger;
            if ((primary && col != GbaTheme.CmdMuted) || (col.r > 0.5f && col.g > 0.4f)) return CosmosPlate.Style.Gold;
            return CosmosPlate.Style.Glass;
        }
    }
}
