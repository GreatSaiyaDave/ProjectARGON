using System;
using System.Collections;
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
    /// Q9m (owner 2026-11-12: "The character customization menus needs an upgrade and polish as well."): PROFILE and
    /// CUSTOMIZE in the universe the other menus wear since Q9a. The duelist stands in its own window of the universe (the
    /// sky, the Tesla cracks, a cool glow behind the body) shared by both sheets, so a swap between them never shows the menu
    /// or the map underneath; the side panels are glass slates; every word, button, tab, card and slider is the universe kit
    /// (<see cref="CzKit.Cosmos"/>). The duelist, its outfits, hair, aura and the stage's key light are untouched.
    /// Also, in both looks: the back key (the confirm, CUSTOMIZE, then PROFILE), the main menu counts the customizer as a
    /// window over it, the profile card shows a saved look at once. Gated per build on <see cref="CosmosPaint.UniverseOn"/>; the
    /// stone sanctuary is built when it is off or the sky cannot be built.
    /// </summary>
    public partial class AvatarCustomizerUI
    {
        static AvatarCustomizerUI _instance;
        GameObject _cosmosBack;
        CanvasGroup _cosmosBackGroup;
        Coroutine _cosmosBackCo;
        bool _cosmosWant, _builtUniverse, _closing;
        int _nameFocusFrame = -10;
        Text _detailDecks;

        /// <summary>Q9m: PROFILE or CUSTOMIZE is on screen (the main menu counts it as a window over it).</summary>
        public static bool IsUp =>
            _instance != null && _instance.isActiveAndEnabled &&
            ((_instance._profileSheet != null && _instance._profileSheet.activeInHierarchy) ||
             (_instance._customizerSheet != null && _instance._customizerSheet.activeInHierarchy));

        /// <summary>Q9m: the frame the customizer last took the back key in (the menu's own MenuBack sees the same press).</summary>
        public static int LastBackFrame = -1;

        /// <summary>Q9m (Awake): the back key, and the sky hidden until a sheet opens.</summary>
        void CosmosAwake()
        {
            _instance = this;
            MenuBack.Attach(gameObject, BackPress);
            if (_cosmosBack != null) _cosmosBack.SetActive(false);
        }

        void LateUpdate()
        {
            if (_nameField == null) return;
            if (_nameField.isFocused) _nameFocusFrame = Time.frameCount;
            // the field makes its caret as its first child on its first rebuild: the glass plate goes back under it
            if (CzKit.Cosmos && _customizerSheet != null && _customizerSheet.activeSelf)
            {
                var p = _nameField.transform.Find("Plate");
                if (p != null && p.GetSiblingIndex() != 0) p.SetAsFirstSibling();
            }
        }

        /// <summary>The object was hidden while the sheets were closing (their fade coroutines died with it): finish the close,
        /// so nothing is half-shown, or blocks the menu, when it comes back.</summary>
        void OnDisable()
        {
            if (!_closing) return;
            _closing = false;
            HideAllNow();
            _cosmosWant = false;
            _cosmosBackCo = null;
            if (_cosmosBack != null) _cosmosBack.SetActive(false);
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>One back press: the confirm closes (KEEP EDITING), CUSTOMIZE goes back (asking first when the look is not
        /// saved), PROFILE closes. Typing a name keeps the key.</summary>
        bool BackPress()
        {
            // typing a name keeps the key (the field may have let go of its focus on this same press)
            if (_nameField != null && (_nameField.isFocused || _nameFocusFrame >= Time.frameCount - 1)) return false;
            if (_confirm != null)
            {
                FreeUiKit.PlayClick();
                CloseConfirm();
            }
            else if (_customizerSheet != null && _customizerSheet.activeSelf) OnBack();
            else if (_profileSheet != null && _profileSheet.activeSelf)
            {
                FreeUiKit.PlayClick();
                HideAll();
            }
            else return false;

            LastBackFrame = Time.frameCount;
            return true;
        }

        // ------------------------------------------------------------------ the universe behind both sheets

        /// <summary>Q9m (first in BuildSheets): this build's look, decided once (one sheet never mixes looks).</summary>
        void CosmosBegin()
        {
            CzKit.CosmosPort = !_landscape;
            _builtUniverse = CosmosPaint.UniverseOn;
            CzKit.Cosmos = _builtUniverse && BuildCosmosBack();
            if (!CzKit.Cosmos && _cosmosBack != null)
            {
                Destroy(_cosmosBack);
                _cosmosBack = null;
            }

            // the canvas's chrome mark (re-marked each build: an OwnSky mark is otherwise sticky): HubChrome.PaintWell paints
            // the 2D fallback's well as glass under the universe
            SanctuaryChrome.Mark(_canvasRoot.gameObject, CzKit.Cosmos, SanctuaryHost.Cosmos, ownSky: true);
        }

        /// <summary>Q9m (OpenProfile / OpenCustomizer): the universe was switched on or off since the sheets were built.</summary>
        void CosmosFlip()
        {
            if (_builtUniverse == CosmosPaint.UniverseOn) return;
            BuildSheets();
            HideAllNow();
        }

        /// <summary>The sky the duelist stands in, shared by both sheets (first under the canvas): the near-black ground (it
        /// takes the taps), the nebula, stars and constellation lanes, two Tesla cracks, and a soft cool glow behind the body
        /// (a dark outfit still reads). False when the cosmos shaders are missing (the stone sanctuary builds instead).</summary>
        bool BuildCosmosBack()
        {
            if (_cosmosBack != null)
            {
                Destroy(_cosmosBack);
                _cosmosBack = null;
            }

            GameObject go = null;
            try
            {
                if (CosmosShaders.Get(CosmosSky.StarShaderName) == null) return false;
                go = new GameObject("CosmosBack", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                go.transform.SetParent(_canvasRoot, false);
                go.transform.SetAsFirstSibling();
                CzKit.Fill((RectTransform)go.transform);
                var ground = go.GetComponent<Image>();
                ground.sprite = UiFoundation.WhiteSprite();
                ground.color = new Color(.010f, .012f, .035f, 1f);
                ground.raycastTarget = true;
                _cosmosBackGroup = go.GetComponent<CanvasGroup>();
                var stage = CzKit.Node(go.transform, "Stage");
                var fit = stage.gameObject.AddComponent<CzStageFit>();
                fit.Reference = _landscape ? new Vector2(1920f, 1080f) : new Vector2(1080f, 2340f);
                fit.FitNow();
                var lay = _landscape ? MenuLayoutKind.Landscape : MenuLayoutKind.Portrait;
                var rect = new Rect(0f, 0f, fit.Reference.x, fit.Reference.y);
                CosmosSky.Build(stage, rect, lay);
                var sh = CosmosShaders.Get(TeslaCracks.ShaderName);
                if (sh != null) TeslaCracks.Create(stage, sh, rect, lay, !WrldzTheme.BatterySaver);
                var inner = CosmosPaint.Inner;
                var glow = CzKit.Img(stage, "DuelistGlow", CzKit.Soft(), new Color(inner.r, inner.g, inner.b, .10f));
                if (_landscape) CzKit.Place(glow, 610f, 170f, 700f, 900f);
                else CzKit.Place(glow, 90f, 140f, 900f, 1120f);
                go.SetActive(false);
                _cosmosBack = go;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ Customizer] the universe behind the customizer could not be built (the sanctuary instead): " + ex.Message);
                if (go != null) Destroy(go);
                _cosmosBack = null;
                return false;
            }
        }

        /// <summary>Q9m (SheetIn): the sky comes with the first sheet (and stays through a swap: no flash of the menu).</summary>
        void CosmosBackIn(bool animate)
        {
            _closing = false;
            if (!CzKit.Cosmos || _cosmosBack == null) return;
            _cosmosWant = true;
            if (_cosmosBackCo != null) StopCoroutine(_cosmosBackCo);
            _cosmosBackCo = null;
            var was = _cosmosBack.activeSelf ? _cosmosBackGroup.alpha : 0f;
            _cosmosBack.SetActive(true);
            if (!animate || !isActiveAndEnabled || was >= .99f)
            {
                _cosmosBackGroup.alpha = 1f;
                return;
            }

            _cosmosBackGroup.alpha = was;
            _cosmosBackCo = StartCoroutine(MenuMotion.Fade(_cosmosBackGroup, was, 1f, .28f));
        }

        /// <summary>Q9m (HideAll): the sky goes with the last sheet.</summary>
        void CosmosBackOut()
        {
            _closing = true;
            _cosmosWant = false;
            if (_cosmosBack == null || !_cosmosBack.activeSelf) return;
            if (_cosmosBackCo != null) StopCoroutine(_cosmosBackCo);
            _cosmosBackCo = isActiveAndEnabled ? StartCoroutine(CosmosBackOutCo()) : null;
            if (_cosmosBackCo == null) _cosmosBack.SetActive(false);
        }

        IEnumerator CosmosBackOutCo()
        {
            yield return MenuMotion.Fade(_cosmosBackGroup, _cosmosBackGroup.alpha, 0f, .18f);
            // a sheet opened during the fade took the sky back (CosmosBackIn); else it goes, so its ground never blocks the menu
            if (!_cosmosWant && _cosmosBack != null) _cosmosBack.SetActive(false);
            _cosmosBackCo = null;
        }

        /// <summary>Q9m (Sanctuary): under the universe a sheet's own backdrop is clear (the shared sky shows; it still takes
        /// the taps) and the stone room is not built. True = the stage is ready.</summary>
        bool CosmosStage(Image backdrop)
        {
            if (!CzKit.Cosmos) return false;
            backdrop.color = new Color(0f, 0f, 0f, 0f);
            return true;
        }

        /// <summary>The 3D view's top and sides fade into the sky (its render texture's edge cut the coat in a straight line in
        /// the low framings); the bottom, under the plinth, stays hard: its fade lies below the slot.</summary>
        static void CosmosFeather(RectTransform slot)
        {
            if (slot == null) return;
            if (!slot.TryGetComponent(out RectMask2D m)) m = slot.gameObject.AddComponent<RectMask2D>();
            // portrait: the slot spans the screen, so its sides are the screen's edges (a shoe there faded into nothing)
            m.softness = new Vector2Int(slot.rect.width > 1000f ? 0 : 36, 56);
            m.padding = new Vector4(0f, -56f, 0f, 0f);
        }

        /// <summary>A glass slate (stage px) as the first child of <paramref name="stage"/>, under every word and control.</summary>
        static Image CosmosSlate(RectTransform stage, string name, float x, float y, float w, float h, bool opaque = false)
        {
            var im = CzKit.Img(stage, name, UiFoundation.WhiteSprite(), new Color(0f, 0f, 0f, 0f));
            CzKit.Place(im, x, y, w, h);
            CzKit.GlassUnder(im, 26f, opaque);
            im.transform.SetAsFirstSibling();
            return im;
        }

        // ------------------------------------------------------------------ CUSTOMIZE

        /// <summary>Q9m (BuildCustomizerSheet, before the right panel is placed): the universe plan. Landscape: the side
        /// slates widen into the free space round the duelist (the rail and the editor get room; the duelist's slot is
        /// unchanged). Portrait: the lower slate, the categories in two rows (no hidden sideways strip), the editor and the
        /// detail strip under them.</summary>
        void CosmosLayoutCustomize(RectTransform stage)
        {
            if (!CzKit.Cosmos) return;
            if (_landscape)
            {
                CzKit.Place(_railHost, 92f, 214f, 401f, 812f);
                if (_railHost.TryGetComponent(out RectMask2D railMask)) railMask.enabled = false;   // the rows end at 684: nothing to clip, and a lit row's rims stay whole
                _rRight = new Rect(1414f, 212f, 426f, 690f);    // the list ends at 902: a third row of cards shows whole
                _rDetail = new Rect(1414f, 914f, 426f, 116f);   // name, blurb, meta (to 1030, inside the slate)
                CosmosSlate(stage, "SlateR", 1398f, 196f, 458f, 848f);
                CosmosSlate(stage, "SlateL", 64f, 196f, 458f, 848f);
            }
            else
            {
                var slate = stage.Find("LowerSlate");
                if (slate != null)
                {
                    CzKit.Place((RectTransform)slate, 20f, 1250f, 1040f, 1070f);   // its rim clear of the name title's feet (1251)
                    slate.SetAsFirstSibling();   // under every word (the name title's foot reaches y 1251)
                    if (slate.TryGetComponent(out Image si)) CzKit.GlassUnder(si, 26f, false);   // glass like the landscape slates
                }
                CzKit.Place(_railHost, 44f, 1264f, 992f, 156f);
                if (stage.Find("Title") is RectTransform ttl) CzKit.Place(ttl, 288f, 40f, 504f, 70f);   // ~56 px clear of BACK and SAVE
                _rRight = new Rect(44f, 1428f, 992f, 706f);
                _rDetail = new Rect(44f, 2142f, 992f, 164f);
            }

            // the duelist behind the header and the controls (portrait RESET sat half under the 3D view and lost its taps)
            if (_customizerStage != null) _customizerStage.SetSiblingIndex(_landscape ? 2 : 1);
            CosmosFeather(_customizerStage);
        }

        /// <summary>Q9m (end of BuildCustomizerSheet): the parts built by hand round the kit.</summary>
        void CosmosDressCustomize(RectTransform stage)
        {
            if (!CzKit.Cosmos) return;
            var backing = stage.Find("DetailBacking");
            if (backing != null && backing.TryGetComponent(out Image b)) b.color = new Color(0f, 0f, 0f, 0f);
            if (_subTitle != null)
            {
                _subTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
                CzKit.KeepSpacing(_subTitle);
                AnimeFit.Attach(_subTitle, _subTitle.fontSize, Mathf.RoundToInt(_subTitle.fontSize * .7f));
            }

            // the deck count reads in its own figures (a mixed "· 2 ON-HAND DECKS" line had no dot in the display face)
            if (_detailMeta != null)
            {
                var m = (RectTransform)_detailMeta.transform;
                _detailDecks = CzKit.Txt(stage, "DetailDecks", "", CzKit.Body(600), _detailMeta.fontSize, CzKit.GoldHi, TextAnchor.MiddleRight);
                CzKit.Place(_detailDecks, _rDetail.x + _rDetail.width * .55f, -m.anchoredPosition.y - m.sizeDelta.y * .5f,
                    _rDetail.width * .45f - 10f * _k, m.sizeDelta.y);
                AnimeType.Sub(_detailDecks, _detailMeta.fontSize, figures: true);
                _detailDecks.color = AnimeType.WarmGold;
                m.sizeDelta = new Vector2(_rDetail.width * .55f - 10f * _k, m.sizeDelta.y);
                m.anchoredPosition = new Vector2(_rDetail.x + 10f * _k + m.sizeDelta.x * .5f, m.anchoredPosition.y);
                CzKit.KeepSpacing(_detailMeta);
                AnimeFit.Attach(_detailMeta, _detailMeta.fontSize, Mathf.Max(10, Mathf.RoundToInt(_detailMeta.fontSize * .7f)));
            }

            // landscape: the strip grew to 190 px; the blurb fills it down to the meta line
            if (_landscape && _detailBlurb != null)
                CzKit.Place(_detailBlurb, _rDetail.x + 10f, _rDetail.y + 40f, _rDetail.width - 20f, _rDetail.height - 74f);

            CosmosNameField();
            CosmosViewChips();
        }

        /// <summary>The name field: a glass cell that lights while typing; the words in the caption face with no letter
        /// spacing (a spaced or slanted InputField text puts the caret beside the letters).</summary>
        void CosmosNameField()
        {
            if (_nameField == null) return;
            CzKit.CosmosCell(_nameField, false, 14f);
            foreach (var t in new[] { _nameField.textComponent, _nameField.placeholder as Text })
            {
                if (t == null) continue;
                var size = t.fontSize;
                if (t.TryGetComponent(out AnimeFit fit)) Destroy(fit);
                AnimeType.Sub(t, size);
                if (t.TryGetComponent(out LetterSpacingEffect ls)) Destroy(ls);
                foreach (var e in t.GetComponents<AnimeSlant>()) Destroy(e);
                t.color = t == _nameField.textComponent ? AnimeType.Cream : new Color(.62f, .6f, .56f, 1f);
            }

            if (_nameField.transform.parent is RectTransform st)
            {
                var nf = (RectTransform)_nameField.transform;
                var bottom = -nf.anchoredPosition.y + nf.sizeDelta.y * .5f;
                foreach (Transform c in st)
                    if (c.name == "Rule" && c is RectTransform rr && Mathf.Abs(-rr.anchoredPosition.y - rr.sizeDelta.y * .5f - bottom) < 4f)
                        c.gameObject.SetActive(false);
            }

            _nameField.caretColor = AnimeType.WarmGold;
            _nameField.selectionColor = new Color(CosmosPaint.Inner.r, CosmosPaint.Inner.g, CosmosPaint.Inner.b, .45f);
            if (_nameTitle != null) _nameTitle.color = CosmosLetters.CapGold;
        }

        /// <summary>Q9m (RefreshViewChips): the chosen view's chip is gold.</summary>
        void CosmosViewChips()
        {
            var cur = _preview3d != null ? _preview3d.CurrentFocus : AvatarPreview3d.Focus.Full;
            foreach (var (b, f) in _viewChips) CzKit.ChipOn(b, f == cur);
        }

        /// <summary>Q9m (end of RebuildRail): the rail's rows re-dressed; in portrait the categories wrap into rows across the
        /// slate (the sideways strip hid DUELIST and CARDS off its edge and snapped back on every tap).</summary>
        void CosmosRail()
        {
            if (!CzKit.Cosmos || _railHost == null) return;
            if (!_landscape)
            {
                Transform strip = null;   // the newest strip (the old one is inactive, destroyed at the end of the frame)
                for (var i = _railHost.childCount - 1; i >= 0 && strip == null; i--)
                {
                    var ch = _railHost.GetChild(i);
                    if (ch.name == "Strip" && ch.gameObject.activeSelf) strip = ch;
                }
                var content = strip != null ? strip.Find("Content") as RectTransform : null;
                if (content != null)
                {
                    if (strip.TryGetComponent(out ScrollRect sr)) sr.enabled = false;
                    if (strip.TryGetComponent(out RectMask2D mask)) mask.enabled = false;
                    content.anchorMin = Vector2.zero;
                    content.anchorMax = Vector2.one;
                    content.pivot = new Vector2(.5f, .5f);
                    content.offsetMin = content.offsetMax = Vector2.zero;
                    var chips = new System.Collections.Generic.List<RectTransform>();
                    foreach (Transform t in content) chips.Add((RectTransform)t);
                    const float h = 70f, gap = 10f, rowGap = 14f;
                    var width = _railHost.rect.width > 1f ? _railHost.rect.width : 992f;
                    var rows = new System.Collections.Generic.List<System.Collections.Generic.List<RectTransform>>();
                    var cur = new System.Collections.Generic.List<RectTransform>();
                    var used = 0f;
                    foreach (var c in chips)
                    {
                        var w = c.sizeDelta.x;
                        if (cur.Count > 0 && used + gap + w > width)
                        {
                            rows.Add(cur);
                            cur = new System.Collections.Generic.List<RectTransform>();
                            used = 0f;
                        }

                        used += (cur.Count > 0 ? gap : 0f) + w;
                        cur.Add(c);
                    }

                    if (cur.Count > 0) rows.Add(cur);
                    var y = 0f;
                    foreach (var row in rows)
                    {
                        var rw = 0f;
                        foreach (var c in row) rw += c.sizeDelta.x;
                        rw += gap * (row.Count - 1);
                        var x = Mathf.Max(0f, (width - rw) * .5f);
                        foreach (var c in row)
                        {
                            CzKit.Place(c, x, y, c.sizeDelta.x, h);
                            x += c.sizeDelta.x + gap;
                        }

                        y += h + rowGap;
                    }
                }
            }

            CzKit.Sweep(_railHost);
        }

        /// <summary>Q9m (end of UpdateLabels): the subtitle names the tab only when it adds something ("SERIES · SERIES"
        /// read twice; portrait drops the CUSTOMIZE prefix it has no room for), the deck count shows where clothes change it,
        /// in its own figures; words that changed are fitted again.</summary>
        void CosmosLabels()
        {
            if (!CzKit.Cosmos || _draft == null) return;
            (Cat cat, string name, string caption, Part[] tabs) def = Cats[0];
            foreach (var c in Cats)
                if (c.cat == _cat)
                    def = c;
            if (_subTitle != null)
            {
                var tab = TabLabel(_focus);
                var parts = _landscape ? "CUSTOMIZE  ·  " + def.name : def.name;
                if (def.tabs.Length > 1 && !string.Equals(tab, def.name, StringComparison.OrdinalIgnoreCase)) parts += "  ·  " + tab;
                _subTitle.text = parts.ToUpperInvariant() + (Dirty ? "  ·  UNSAVED" : "");
                CzKit.Refit(_subTitle);
            }

            if (_detailMeta != null && _detailDecks != null)
            {
                var (_, _, meta) = DetailFor(_focus);
                _detailMeta.text = meta ?? "";
                CzKit.FigureFace(_detailMeta);   // "1 POCKET · ..." in real figures
                if (_detailBlurb != null) CzKit.FigureFace(_detailBlurb);   // "186 cm · 6'1"", "Long 100%" 
                var clothes = def.name == "Series" || def.name == "Outfits" || def.name == "Wardrobe";
                var pockets = ClothingService.PreviewPockets(_draft, _wardrobe);
                _detailDecks.text = clothes ? (pockets == 1 ? "1 ON-HAND DECK" : pockets + " ON-HAND DECKS") : "";
                // the meta line takes the whole strip when there is no deck count beside it, and is fitted to its box
                var m = (RectTransform)_detailMeta.transform;
                var mw = clothes ? _rDetail.width * .55f - 10f * _k : _rDetail.width - 20f * _k;
                m.sizeDelta = new Vector2(mw, m.sizeDelta.y);
                m.anchoredPosition = new Vector2(_rDetail.x + 10f * _k + mw * .5f, m.anchoredPosition.y);
                CzKit.Refit(_detailMeta);
            }

            CzKit.Refit(_detailName);
        }

        // ------------------------------------------------------------------ PROFILE

        /// <summary>Q9m (end of BuildProfileSheet): the glass slates round the identity and the record, the level medal as a
        /// glass disc in a gold ring, the experience bar in gold, the record rows as glass cells; portrait gets the turn
        /// buttons the landscape plan has.</summary>
        void CosmosDressProfile(RectTransform stage, RectTransform left, RectTransform right)
        {
            if (!CzKit.Cosmos) return;
            if (_landscape)
            {
                CosmosSlate(stage, "SlateR", 1398f, 196f, 458f, 800f);
                CosmosSlate(stage, "SlateL", 64f, 196f, 458f, 800f);
            }
            else
            {
                var slate = stage.Find("LowerSlate");
                if (slate != null)
                {
                    slate.SetAsFirstSibling();
                    if (slate.TryGetComponent(out Image si)) CzKit.GlassUnder(si, 26f, false);
                }
                CzKit.Round(stage, "TurnLeft", 84f, 1000f, 80f, "‹", () => { FreeUiKit.PlaySelect(); _preview3d?.Turn(45f); });
                CzKit.Round(stage, "TurnRight", 996f, 1000f, 80f, "›", () => { FreeUiKit.PlaySelect(); _preview3d?.Turn(-45f); });
            }

            if (_profileStage != null) _profileStage.SetSiblingIndex(_landscape ? 2 : 1);
            CosmosFeather(_profileStage);
            // the level inside the medal's ring (the display face's 100 spanned the whole medal)
            var lvMedal = left != null ? left.Find("LevelMedal") as RectTransform : null;
            if (lvMedal != null && _prLevel != null)
            {
                var d = lvMedal.sizeDelta.x;
                CzKit.Place(_prLevel, d * .15f, d * .30f, d * .70f, d * .5f);
            }
            var medal = left != null ? left.Find("LevelMedal") : null;
            if (medal != null && medal.TryGetComponent(out Image disc))
            {
                var gf = CosmosPaint.GlassFill;
                disc.color = new Color(gf.r, gf.g, gf.b, 1f);
                var ring = medal.Find("Ring");
                if (ring != null && ring.TryGetComponent(out Image r)) r.color = CosmosPaint.Rim;
            }

            var track = left != null ? left.Find("XpTrack") : null;
            if (track != null && track.TryGetComponent(out Image tr) && _prXpFill != null)
            {
                CzKit.CosmosCell(tr, false, 4f);
                var fp = CzKit.CosmosCell(_prXpFill, false, 4f, CosmosPlate.Style.Gold);
                if (fp != null) fp.RimPx = 1.4f;
            }

            if (right != null)
                foreach (Transform t in right)
                    if (t.name.StartsWith("Stat_", StringComparison.Ordinal))
                    {
                        var p = t.Find("CosmosSlate");
                        if (p != null && p.TryGetComponent(out CosmosPlate plate))
                        {
                            plate.Chamfer = 10f;
                            plate.SetVerticesDirty();
                        }
                    }

            if (_soulBadge != null) _soulBadge.CosmosCount(Mathf.RoundToInt(17f * (_landscape ? 1f : 1.45f)));   // 1 and 0, not I and O
            CzKit.Sweep(stage);
        }

        /// <summary>Q9m (end of RefreshProfile): the words that changed are fitted again (the name, the level).</summary>
        void CosmosProfileRefresh()
        {
            if (!CzKit.Cosmos) return;
            CzKit.FigureFace(_prHandle);   // a handle with digits ("@duelist01 · ...") in real figures
            foreach (var t in new[] { _prName, _prNameplate, _prLevel, _prXp, _prTeam })
                CzKit.Refit(t);
            foreach (var v in new[] { _statDuels, _statCards, _statPath, _statSe, _prWallet0, _prWallet1, _prWallet2 })
                CosmosFitValue(v);
            // each column at one size (the longest value's fit), so the record reads as one column
            foreach (var col in new[] { new[] { _statDuels, _statCards, _statPath, _statSe }, new[] { _prWallet0, _prWallet1, _prWallet2 } })
            {
                var size = int.MaxValue;
                foreach (var v in col)
                    if (v != null && !string.IsNullOrEmpty(v.text))
                        size = Mathf.Min(size, v.fontSize);
                if (size == int.MaxValue) continue;
                foreach (var v in col)
                    if (v != null)
                        v.fontSize = size;
            }
        }

        /// <summary>A record or wallet value keeps to the right of its caption's ink (SET ENERGY ran into 10,000,158) and is
        /// fitted to that width; its right edge stays where it was.</summary>
        void CosmosFitValue(Text v)
        {
            if (v == null || !(v.transform.parent is RectTransform row)) return;
            var capName = v.name == "Val" ? "Cap" : v.name.StartsWith("Val_", StringComparison.Ordinal) ? "Cap_" + v.name.Substring(4) : null;
            var capT = capName != null ? row.Find(capName) : null;
            if (capT == null || !capT.TryGetComponent(out Text cap)) return;
            var cr = (RectTransform)cap.transform;
            var vr = (RectTransform)v.transform;
            var k = _landscape ? 1f : 1.45f;
            var track = cap.TryGetComponent(out LetterSpacingEffect ls) ? ls.Spacing * (cap.text ?? "").Length : 0f;
            var x0 = cr.anchoredPosition.x - cr.sizeDelta.x * .5f + cap.preferredWidth + track + 12f * k;
            var right = vr.anchoredPosition.x + vr.sizeDelta.x * .5f;
            var w = Mathf.Max(24f, right - x0);
            vr.sizeDelta = new Vector2(w, vr.sizeDelta.y);
            vr.anchoredPosition = new Vector2(x0 + w * .5f, vr.anchoredPosition.y);
            if (v.TryGetComponent(out AnimeFit _)) CzKit.Refit(v);
            else
            {
                CzKit.KeepSpacing(v);
                AnimeFit.Attach(v, v.fontSize, Mathf.Max(10, Mathf.RoundToInt(v.fontSize * .6f)));
            }
        }
    }
}
