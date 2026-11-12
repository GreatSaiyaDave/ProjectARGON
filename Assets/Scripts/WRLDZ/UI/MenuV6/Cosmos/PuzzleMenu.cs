using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.UI.Eldritch;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q1: the main menu in the universe. Applied to the built Stone (<see cref="MenuV6Stage"/>, its last build step): the
    /// stone room, the Stone and its torch give way to <see cref="CosmosSky"/>; the breach with his eye (still blinking),
    /// the vignette and the slates' content stay (Q7, owner 2026-11-08: "Remove the blue millennium ring from the main menu":
    /// the Ring's echo and the Ring over the WORLD MAP card's city go, <see cref="HideRing"/>); the slates stand on glass plates
    /// (<see cref="GlassPlate"/>); each main-menu control holds one piece of the owner's puzzle (<see cref="Table"/>,
    /// <see cref="PuzzleRig"/>) and keeps its name, hit area and handler.
    /// <para>Q3 (owner, 2026-11-01): the pieces stand staggered (<see cref="Stagger"/>: each its own offset, size, lean and
    /// slow turn; the control moves with its piece, <see cref="PuzzleSlotPlace"/>); each title floats centred on its piece
    /// (<see cref="PuzzleLabel"/>: the label plates go, the text rides the piece's float and shows once it has landed); the
    /// cracks are <see cref="TeslaCracks"/> (the Stone's crack layers, their grade copy and their black bolts are hidden);
    /// "Season 1 · Duelist Kingdom" is gone from the slate; the bag floats and fades in as the menu settles.</para>
    /// Kill switch: PlayerPrefs <see cref="KillSwitchPref"/> = 1 keeps the Stone (no recompile).
    /// </summary>
    public static class PuzzleMenu
    {
        public const string KillSwitchPref = "WRLDZ_MenuCosmosOff";

        /// <summary>Tests: build the Stone as before (no cosmos, no pieces).</summary>
        public static bool ForceOff;

        public static bool KillSwitchOn
        {
            get
            {
                try { return PlayerPrefs.GetInt(KillSwitchPref, 0) == 1; }
                catch { return false; }
            }
        }

        /// <summary>The piece each control holds (unique pieces; the eye piece is the center door), and its box as a multiple of the
        /// recess radius (the door: of the door's width).</summary>
        public static readonly (string id, string control, string piece, float k)[] Table =
        {
            ("duel", "Hero", "key-front-1", .86f),
            ("deck", "Dest_DECK", "front-2-1", 2.35f),
            ("story", "Dest_STORY", "top-ring-1-1", 2.35f),
            ("bazaar", "Dest_BAZAAR", "tip-2", 2.2f),
            ("view", "Tert_VIEW", "front-1-1", 2.4f),
            ("set", "Tert_SET", "corner-1", 2.2f),
            ("bag", "Dest_BAG", "triangle-3-1", 2.35f)   // Q2: only when the backpack icon is missing
        };

        /// <summary>Q3 (owner: "change the shaping of the menu to be more staggered and random"): each control's move off
        /// its recess (stage px, y down), its piece's size factor, its lean (deg about x, z) and its slow turn (deg / s, in
        /// the screen's plane).
        /// Hand-set per layout so the pieces never meet each other, the slates, the Ring or his eye.</summary>
        public static (float dx, float dy, float k, float tx, float tz, float spin) Stagger(MenuLayoutKind kind, string id) =>
            Places.Of(kind, id);

        /// <summary>Q3c: the staggered places themselves (see <see cref="Stagger"/>).</summary>
        public static class Places
        {
        public static (float dx, float dy, float k, float tx, float tz, float spin) Of(MenuLayoutKind kind, string id)
        {
            var port = kind == MenuLayoutKind.Portrait;
            switch (id)
            {
                // Q3c: no mirrored pairs (the review: the Q3 ring still read as nudged), DECK and BAG at different heights, the
                // thin T piece (SETTINGS) larger so its title sits on gold
                case "view": return port ? (18f, -72f, 1.10f, 12f, -8f, 11f) : (25f, -79f, 1.12f, 12f, -8f, 11f);
                case "set": return port ? (52f, 98f, 1.25f, -10f, 10f, -13f) : (70f, 61f, 1.25f, -10f, 10f, -13f);
                case "story": return port ? (-28f, -22f, 1f, 8f, 12f, -9f) : (-80f, -48f, 1f, 8f, 12f, -9f);
                case "bazaar": return port ? (18f, 78f, 1.15f, -14f, -6f, 12f) : (40f, 32f, 1.15f, -14f, -6f, 12f);
                case "deck": return port ? (-77f, 44f, .92f, 10f, -12f, 10f) : (-88f, -9f, .92f, 10f, -12f, 10f);
                case "bag": return port ? (77f, 104f, 1f, 0f, 0f, 0f) : (48f, 91f, 1f, 0f, 0f, 0f);
                default: return (0f, 0f, 1f, 0f, 0f, 0f);
            }
        }
        }

        /// <summary>Q2: the BAG control's backpack icon (the owner's Meshy pack, rendered), its box as a multiple of the
        /// recess radius.</summary>
        public const float BagIconK = 3.8f;

        /// <summary>The Stone's own layers that the universe replaces (static stills, by layout id).</summary>
        public static readonly string[] HiddenStatic =
        {
            "room", "nut", "stone_A", "stone_B", "torch_pool_b0", "torch_pool_b1", "stone_emiBlur", "stone_emi",
            "recess_bazaar_picto", "recess_story_picto", "recess_view_picto", "door_ring_add", "smoke", "motes_add",
            "flame_glow_add", "flame_tongues", "nut_twinkle_add", "keystone_over_f0", "keystone_over_f1",
            "keystone_add_flick0", "ring_refract", "ring_echo_add"   // Q7: the Ring's echo
        };

        /// <summary>The Stone's idle rigs that go with them (by rig name).</summary>
        public static readonly string[] HiddenRigs = { "recess", "door", "motes", "flame", "nut", "keystone", "ringEcho" };

        /// <summary>Q7: the blue Millennium Ring's own nodes, by name prefix, anywhere under the stage: the echo's hover zone
        /// ("RingEcho") and its drawn layers ("RingEcho_ring", "RingEcho_rays" ...), and the Ring over the WORLD MAP card's
        /// city ("Niche_Ring_..."; RingDraw names each layer "&lt;name&gt;_&lt;part&gt;").</summary>
        public static readonly string[] RingNodes = { "RingEcho", "Niche_Ring" };

        /// <summary>Q7: the margin (stage px) kept round his eye's breach, and the breach's largest growth on the omen
        /// (DreadMath.BreachGrow: 1 + .02 x the omen).</summary>
        public const float EyeMargin = 18f, EyeGrow = 1.12f;

        /// <summary>Q3: the Stone's crack nodes the Tesla cracks replace (by name, anywhere under the stage): the grade's
        /// crack copy, the black bolts that strike along the old breaks, Nut's fracture (Nut is gone) and (Q3c) the purple
        /// fissure along the bottom with its ink veins and glow (the live layer is <see cref="MenuV6Stage.Cracks"/>).</summary>
        public static readonly string[] HiddenCrackNodes =
            { "CracksGrade_live", "Dread_bolts", "NutCrackClip", "breach_fissure", "Dread_fissure", "Breach_fissureGlow" };

        /// <summary>The bottom strip's D17 note in the universe (the Stone's own lists the Stone too). Q7c: without the Ring, which
        /// the universe no longer draws (Q7). Q9g: without a "◇" of its own: the strip draws its diamond beside the words
        /// (MenuV6Stage.BuildPlaceholder; Cairo has no U+25C7), and the text's one came from an OS font as a second diamond.</summary>
        public const string PlaceholderText = "placeholder art · Rod · awaiting existing models";

        /// <summary>Tests: build the universe in edit mode too (MenuSmokeTest's edit-mode menus keep the Stone otherwise, so
        /// the Stone's own checks keep judging the Stone).</summary>
        public static bool ForceInEditMode;

        internal static bool Enabled => !ForceOff && !KillSwitchOn && (Application.isPlaying || ForceInEditMode);

        /// <summary>Applies the universe to <paramref name="stage"/>; null (the Stone unchanged) when switched off. Builds
        /// everything new first and hides the Stone's layers last, so a failure leaves the Stone whole.</summary>
        internal static PuzzleRig Apply(MenuV6Stage stage, StageParts parts)
        {
            if (!Enabled || stage == null || parts == null || parts.Stage == null || parts.Room == null)
            {
                WRLDZ.UI.DuelDiskMenuUI.DisassembleFromMap = false;
                return null;
            }
            var layout = stage.Layout;
            var sr = layout.StageRect;
            var kind = stage.Kind;

            // The Stone entrance is already running (flat puzzle pieces locking, the title puzzle dropping into the
            // door). The universe's own assemble replaces it; leaving both plays two puzzles at once.
            stage.Entrance?.Finish();
            var sky = CosmosSky.Build(parts.Room, sr, kind);
            stage.Cosmos = sky;

            // Q3: the Tesla cracks where the Stone's cracks were (the old ones are hidden below, only once these exist)
            var teslaShader = CosmosShaders.Get(TeslaCracks.ShaderName);
            TeslaCracks tesla = null;
            if (teslaShader != null)
            {
                var host = parts.CracksGroup != null ? parts.CracksGroup : parts.Room;
                var grow = Application.isPlaying && stage.Entry != MenuEntry.Mode.None && !WrldzTheme.BatterySaver;
                tesla = TeslaCracks.Create(host, teslaShader, sr, kind, grow);
                stage.Tesla = tesla;
            }

            var hidden = new List<GameObject>();

            // the slates on glass (their stone plates were part of the room). Q9h (owner 2026-11-11: off the main menu go the
            // NEWS, the EVENTS, the Pharaoh's voice, the chapter row, the deck plaque, the WORLD MAP card and the Millennium
            // Puzzle badge, "and restructure accordingly"): the profile is the one slate left, a card on its own glass; the
            // right slate and the portrait deck row go with their contents (MenuTrim)
            if (kind == MenuLayoutKind.Landscape)
            {
                if (parts.SlateL != null) GlassPlate.At(parts.SlateL, "GlassL", MenuTrim.ProfileCardLand, MenuV6Stage.SlateLRect);
                if (parts.SlateR != null) hidden.Add(parts.SlateR.gameObject);
            }
            else if (parts.SlateL != null)
            {
                // portrait: the identity band
                var gTop = GlassPlate.At(parts.SlateL, "GlassTop", new Rect(30f, 40f, 1020f, 210f), sr);
                // it moves with the band its content sits in (the safe area was laid before it)
                if (stage.Safe != null) stage.Safe.Follow(gTop.rectTransform, true);
            }

            // the pieces between the sky (and its cracks, breach and Ring) and the slates
            var sibling = parts.Slates != null ? parts.Slates.GetSiblingIndex() : -1;
            var rig = PuzzleRig.Create(parts.Stage, sr, kind, sibling);
            // Q9l: the profile card fades under a window (PuzzleRig.Profile)
            if (rig != null && parts.SlateL != null)
                rig.Profile = parts.SlateL.TryGetComponent<CanvasGroup>(out var pg) ? pg : parts.SlateL.gameObject.AddComponent<CanvasGroup>();
            // Q9h: portrait: the pieces (their hit areas and words with them) sit lower, centred in the room the deck row,
            // NEWS and EVENTS left (MenuTrim.PortDrop); the eye stays where the sky has it
            var drop = kind == MenuLayoutKind.Portrait ? MenuTrim.PortDrop : 0f;
            foreach (var row in Table)
            {
                if (row.id == "duel")
                {
                    if (parts.Hero == null) continue;
                    // Q3: the eye piece fills the door (DUEL floats on it now); the readouts go under it
                    var box = (layout.HasDoor ? layout.DoorButton.width : 280f) * row.k;
                    var c0 = layout.HasDoor ? layout.DoorCentre : new Vector2(960f, 556f);
                    var c = c0 + new Vector2(0f, drop);
                    if (drop != 0f && parts.Hero.transform is RectTransform heroRt)
                    {
                        heroRt.anchorMin -= new Vector2(0f, drop / sr.height);
                        heroRt.anchorMax -= new Vector2(0f, drop / sr.height);
                    }

                    var hs = rig.AddSlot(row.id, row.piece, c, box, parts.Hero.Button);
                    if (parts.Hero.Title != null)
                        PuzzleLabel.Attach(parts.Hero, parts.Stage, sr, hs, parts.Hero.Title, null, 0f, () => hs.Shown, () => hs.Bob,
                            kind == MenuLayoutKind.Portrait);
                    // the readouts sit inside the door's rect, which moved with it: placed from its unmoved centre
                    PlaceReadouts(parts, layout, c0.y + box * .5f);
                    continue;
                }

                if (!parts.Recess.TryGetValue(row.id, out var btn) || btn == null) continue;
                var rec = layout.RecessById(row.id);
                if (rec == null || rec.R <= 0f) continue;
                if (btn.Blurb != null) btn.Blurb.gameObject.SetActive(false);
                var st = Stagger(kind, row.id);
                st.dy += drop;   // Q9h
                var centre = rec.Centre + new Vector2(st.dx, st.dy);
                // the label plate goes: the title floats on the piece
                var plate = btn.transform.Find("Plate");
                if (plate != null) hidden.Add(plate.gameObject);
                // Q4a: a thumb-sized hit pad (48 dp: 150 px on the landscape stage, 190 on the portrait one)
                GrowHit(btn.transform as RectTransform, kind == MenuLayoutKind.Portrait ? 190f : 150f);
                PuzzleSlotPlace.Attach(btn.transform as RectTransform, new Vector2(st.dx, -st.dy));
                // Q2 (owner: "the inventory menu should open when the users tap on an icon version of the backpack")
                if (row.id == "bag")
                {
                    var icon = BagIcon.Attach(btn, centre, rec.R * BagIconK, sr, rig);
                    if (icon != null)
                    {
                        PuzzleLabel.Attach(btn, parts.Stage, sr, null, btn.Title, null, -rec.R * BagIconK * .05f,
                            () => rig.BagShown, () => BagIcon.BobAt(MenuV6Clock.Now), kind == MenuLayoutKind.Portrait);
                        continue;
                    }
                }

                var slot = rig.AddSlot(row.id, row.piece, centre, rec.R * row.k * st.k, btn.Button);
                slot.Tilt = new Vector2(st.tx, st.tz);
                slot.Spin = st.spin;
                PuzzleLabel.Attach(btn, parts.Stage, sr, slot, btn.Title, null, 0f, () => slot.Shown, () => slot.Bob,
                    kind == MenuLayoutKind.Portrait);
            }

            // Q4a: the slate buttons' words in the same lettering (their rects and sub-lines stay); QUIT keeps its carnelian
            AnimeType.Slate.Buttons(parts, kind == MenuLayoutKind.Portrait);

            // Q4d: sign-out moved into SETTINGS (Pokemon GO keeps it there), and the slates' news / event lines are links
            if (parts.Quit != null) hidden.Add(parts.Quit.gameObject);
            CosmosSlateDress.Apply(stage, parts, hidden);
            // Q9h: the removed rows go with their rigs (no tap links are made for them: SlateLink rows were the news, the
            // day's task and the chapter, all off the menu now)
            MenuTrim.Apply(stage, parts, hidden);
            // the Stone's label hover rig re-applies its own rest tracking and colours to the titles: the universe's labels
            // light through their pieces instead
            if (stage.Life != null) stage.Life.Rigs.RemoveAll(r => r != null && r.Name == "recessLabels");

            // the placeholder strip (portrait: the safe area moved it into Safe_footer)
            if (parts.Stage != null)
                foreach (var t in parts.Stage.GetComponentsInChildren<Text>(true))
                    if (t != null && t.name == "PlaceholderNote")
                        t.text = PlaceholderText;

            // Q3 (owner: "remove 'Season 1 duelist kingdom'"): the slate's season caption and its rule
            HideSeasonCaption(parts.Stage, hidden);

            // Q7: the blue Millennium Ring goes (its echo, its hover zone, the WORLD MAP card's Ring), and its rig stops
            HideRing(parts.Stage, hidden);
            if (stage.Life != null) stage.Life.Rigs.RemoveAll(r => r != null && r.Name == "ringEcho");
            // ... and when the WORLD MAP card's live window did not build (no rigs file, a missing part), its baked still
            // carries the same Ring: the card keeps its frame and its words, without the picture
            HideNicheStillWithoutRig(parts, hidden);

            // the Stone's layers that the universe replaces, last
            Hide(parts, hidden);
            if (tesla != null)
            {
                if (stage.Cracks != null) hidden.Add(stage.Cracks.gameObject);
                // the crack group's other nodes too (the baked crack plate when the live layer could not build)
                if (parts.CracksGroup != null)
                    for (var i = 0; i < parts.CracksGroup.childCount; i++)
                    {
                        var c = parts.CracksGroup.GetChild(i);
                        if (c != tesla.transform) hidden.Add(c.gameObject);
                    }
                foreach (var n in HiddenCrackNodes)
                {
                    var tr = FindDeep(parts.Stage, n);
                    if (tr != null) hidden.Add(tr.gameObject);
                }
            }

            foreach (var go in hidden)
                if (go != null && go.activeSelf)
                    go.SetActive(false);
            stage.CosmosHidden.Clear();
            stage.CosmosHidden.AddRange(hidden);
            var holder = rig.gameObject.AddComponent<CosmosKeepHidden>();
            holder.Targets = hidden;

            // Q7 (owner: "Make sure none of the floating pieces obscure the blinking Umbrax eye"): the loops keep off his eye
            rig.KeepClear = EyeZone(layout);
            WarnIfSlotsMeet(rig, EyeRect(layout));

            if (WRLDZ.UI.DuelDiskMenuUI.DisassembleFromMap)
            {
                WRLDZ.UI.DuelDiskMenuUI.DisassembleFromMap = false;
                rig.Begin(false);
                // Q8: under the sky ascent's white the puzzle waits whole at its assembled place (where the ascent's puzzle
                // flashed), then the pieces fly out as the white clears
                if (SkyAscent.Running) rig.PlayDisassemble(false, () => SkyAscent.Holding);
                else rig.PlayDisassemble();
            }
            else rig.Begin(Application.isPlaying && stage.Entry != MenuEntry.Mode.None);
            return rig;
        }

        /// <summary>Q3: the door's LP and DECK readouts in two rows under the eye piece (<paramref name="pieceBottom"/>,
        /// stage px).</summary>
        static void PlaceReadouts(StageParts parts, MenuV6Layout layout, float pieceBottom)
        {
            if (parts.Hero == null || !layout.HasDoor) return;
            var h = Mathf.Max(1f, parts.HeroRect.height);
            void Move(string[] names, Rect row, float top)
            {
                if (row.height <= 0f) return;
                var k = (top - row.y) / h;
                foreach (var n in names)
                {
                    var t = parts.Hero.transform.Find(n) as RectTransform;
                    if (t == null) continue;
                    t.anchorMin -= new Vector2(0f, k);
                    t.anchorMax -= new Vector2(0f, k);
                }
            }

            var lpTop = pieceBottom + 4f;
            Move(new[] { "Lp", "LpCap" }, layout.DoorLp, lpTop);
            Move(new[] { "DeckCap", "DeckCount" }, layout.DoorDeck, lpTop + Mathf.Max(layout.DoorLp.height, 16f) + 4f);
        }

        /// <summary>Q7: his eye's place on the stage (px, y down): the breach around it (the lid layers and the eye), grown to
        /// the omen's largest breach about its centre, plus <see cref="EyeMargin"/>. Empty when the layout has none.</summary>
        public static Rect EyeZone(MenuV6Layout layout)
        {
            if (layout == null) return Rect.zero;
            var any = false;
            var r = Rect.zero;
            foreach (var id in new[] { "breach_over", "breach_under", "eye_11", "eye_13" })
            {
                var L = layout.LayerById(id);
                if (L == null || L.Rect.width <= 0f || L.Rect.height <= 0f) continue;
                r = any ? Rect.MinMaxRect(Mathf.Min(r.xMin, L.Rect.xMin), Mathf.Min(r.yMin, L.Rect.yMin),
                    Mathf.Max(r.xMax, L.Rect.xMax), Mathf.Max(r.yMax, L.Rect.yMax)) : L.Rect;
                any = true;
            }

            if (!any) return Rect.zero;
            var c = r.center;
            var half = r.size * (.5f * EyeGrow) + Vector2.one * EyeMargin;
            return Rect.MinMaxRect(c.x - half.x, c.y - half.y, c.x + half.x, c.y + half.y);
        }

        /// <summary>Q7: the eye itself on the stage (px, y down): its flipbook layers (eye_11, eye_13), no margin. Empty when the
        /// layout has none.</summary>
        public static Rect EyeRect(MenuV6Layout layout)
        {
            if (layout == null) return Rect.zero;
            var any = false;
            var r = Rect.zero;
            foreach (var id in new[] { "eye_11", "eye_13" })
            {
                var L = layout.LayerById(id);
                if (L == null || L.Rect.width <= 0f || L.Rect.height <= 0f) continue;
                r = any ? Rect.MinMaxRect(Mathf.Min(r.xMin, L.Rect.xMin), Mathf.Min(r.yMin, L.Rect.yMin),
                    Mathf.Max(r.xMax, L.Rect.xMax), Mathf.Max(r.yMax, L.Rect.yMax)) : L.Rect;
                any = true;
            }

            return any ? r : Rect.zero;
        }

        /// <summary>Q7: a menu button's piece (they sway in place, a lit one grows 12 %) that can reach his eye is a layout
        /// fault: said once. The piece's reach is its box x .84 (the owner's pieces reach at most .84 of their longest side
        /// from their pivot), tested as a circle against the eye's rect.</summary>
        static void WarnIfSlotsMeet(PuzzleRig rig, Rect eye)
        {
            if (eye.width <= 0f) return;
            foreach (var s in rig.Slots)
            {
                var reach = s.Box * .84f * 1.12f + 8f;
                var dx = s.Centre.x - Mathf.Clamp(s.Centre.x, eye.xMin, eye.xMax);
                var dy = s.Centre.y - Mathf.Clamp(s.Centre.y, eye.yMin, eye.yMax);
                if (dx * dx + dy * dy < reach * reach)
                    Debug.LogWarning("[WRLDZ MenuV6] the " + s.Id + " piece can reach his eye (" + eye + ")");
            }
        }

        /// <summary>Q7: the WORLD MAP card's baked still (niche_still: the city with the Ring over it), hidden when its live
        /// window (the "niche" rig, which replaces the still) did not build.</summary>
        static void HideNicheStillWithoutRig(StageParts parts, List<GameObject> hidden)
        {
            if (parts.MapBack == null) return;
            var live = parts.Hosts != null && parts.Hosts.TryGetValue("niche", out var h) && h != null;
            if (live) return;
            var still = FindDeep(parts.MapBack.transform, "niche_still");
            if (still != null) hidden.Add(still.gameObject);
        }

        /// <summary>Q7: the Ring's nodes (<see cref="RingNodes"/>) under the stage.</summary>
        static void HideRing(RectTransform stage, List<GameObject> hidden)
        {
            if (stage == null) return;
            foreach (var t in stage.GetComponentsInChildren<Transform>(true))
                if (t != null && IsRingNode(t.name))
                    hidden.Add(t.gameObject);
        }

        public static bool IsRingNode(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (var p in RingNodes)
                if (name == p || name.StartsWith(p + "_", StringComparison.Ordinal))
                    return true;
            return false;
        }

        /// <summary>Q3: every SeasonCap node and the slate rule on its row (the landscape caption's trailing rule).</summary>
        static void HideSeasonCaption(RectTransform stage, List<GameObject> hidden)
        {
            if (stage == null) return;
            var w = new Vector3[4];
            foreach (var t in stage.GetComponentsInChildren<RectTransform>(true))
            {
                if (t == null || t.name != "SeasonCap") continue;
                hidden.Add(t.gameObject);
                t.GetWorldCorners(w);
                float y0 = Mathf.Min(w[0].y, w[2].y) - 4f, y1 = Mathf.Max(w[0].y, w[2].y) + 4f;
                var parent = t.parent;
                if (parent == null) continue;
                for (var i = 0; i < parent.childCount; i++)
                {
                    var c = parent.GetChild(i) as RectTransform;
                    if (c == null || !c.name.StartsWith("cap_rule")) continue;
                    c.GetWorldCorners(w);
                    var cy = (w[0].y + w[2].y) * .5f;
                    if (cy >= y0 && cy <= y1) hidden.Add(c.gameObject);
                }
            }
        }

        /// <summary>Q4a: grows a control's rect about its centre to at least <paramref name="min"/> stage px each way.</summary>
        static void GrowHit(RectTransform rt, float min)
        {
            if (rt == null) return;
            var r = rt.rect;
            var d = new Vector2(Mathf.Max(0f, min - r.width), Mathf.Max(0f, min - r.height));
            if (d.sqrMagnitude < .01f) return;
            rt.offsetMin -= d * .5f;
            rt.offsetMax += d * .5f;
        }

        /// <summary>Q9h (owner 2026-11-11): the main menu without its news, events, voice, chapter row, deck plaque, WORLD MAP card
        /// and Millennium Puzzle badge (see <see cref="Apply"/>).</summary>
        static class MenuTrim
        {
            /// <summary>Q9h: the landscape profile card, the left slate's header only (avatar, name, Lv · title, XP, the
            /// companion): its top at the slate's, its foot 16 px under the companion medal (stage px).</summary>
            internal static readonly Rect ProfileCardLand = new(100f, 214f, 426f, 184f);

            /// <summary>Q9h: the slate nodes off the menu (owner 2026-11-11), both layouts: the chapter row (and the portrait quote
            /// in it), the Millennium Puzzle badge, the Pharaoh's voice, the NEWS bar and the day's task. The landscape right
            /// slate goes whole (its node is hidden); portrait has them all on one chrome.</summary>
            static readonly string[] TrimmedSlateNodes =
            {
                "Chapter_0", "Chapter_1", "ChapterSub", "meter", "medal_ring_pz_0", "medal_puzzle", "ArtifactCap", "Voice",
                "Rig_voice", "news_band_0", "icon_tear", "NewsCap", "News1", "NewsGo", "icon_tower", "Event", "EventSub"
            };

            /// <summary>Q9h: the rigs of the removed pieces (the voice's typing, the WORLD MAP card's window and hover, the
            /// deck plaque's box and its hover reading) stop, so nothing hidden keeps ticking.</summary>
            static readonly string[] TrimmedRigs = { "voice", "niche", "nicheFrameHover", "box", "plaqueText" };

            /// <summary>Q9h: portrait: how far the pieces sit lower (stage px), so the cluster (VIEW's top at 725 to the BAG icon's
            /// foot at 1608, the eye above at 595) centres in the room between the identity band (its foot at 250) and the
            /// placeholder strip (2284) that the deck row, NEWS and EVENTS left; the status line stays at 2004-2043, under it.</summary>
            internal const float PortDrop = 160f;

            /// <summary>Q9h: portrait: the companion medal and its caption move into the band's right end, where the Millennium
            /// Puzzle disc was (the caption's right edge 14 px inside the band's rim at x 1050).</summary>
            const float CompanionShiftPort = 105f;

            /// <summary>
            /// Q9h (owner 2026-11-11, with pictures of the right slate, the left slate under the profile and the MILLENNIUM PUZZLE
            /// badge: "Remove these from the main menu and restructure accordingly"): the deck plaque, the WORLD MAP card and the
            /// slate nodes above hide (the Stone keeps them: the kill switch and the edit-mode checks build it), their rigs stop,
            /// and in portrait the companion takes the badge's place. DECK BUILDER, the WORLD MAP door and PREMIUM STORE keep
            /// those routes.
            /// </summary>
            internal static void Apply(MenuV6Stage stage, StageParts parts, List<GameObject> hidden)
            {
                if (parts.DeckPlaque != null) hidden.Add(parts.DeckPlaque.gameObject);
                if (parts.MapBack != null) hidden.Add(parts.MapBack.gameObject);
                var root = parts.Slates != null ? parts.Slates : parts.Stage;
                foreach (var n in TrimmedSlateNodes)
                {
                    var t = FindDeep(root, n);
                    if (t != null) hidden.Add(t.gameObject);
                }

                if (stage.Life != null)
                    stage.Life.Rigs.RemoveAll(r => r != null && System.Array.IndexOf(TrimmedRigs, r.Name) >= 0);
                if (stage.Kind == MenuLayoutKind.Portrait)
                    ShiftCompanion(root, CompanionShiftPort / (stage.Layout != null ? stage.Layout.StageRect.width : 1080f));
            }

            /// <summary>Q9h: the portrait companion medal, its ring and its caption <paramref name="dx"/> (a share of the stage
            /// width) to the right; their parent (Safe_top) spans the stage.</summary>
            static void ShiftCompanion(Transform root, float dx)
            {
                foreach (var n in new[] { "medal_ring_0", "TeamMedal", "kuriboh_medal", "Companion_0", "Companion_1" })
                {
                    var t = FindDeep(root, n) as RectTransform;
                    if (t == null) continue;
                    t.anchorMin += new Vector2(dx, 0f);
                    t.anchorMax += new Vector2(dx, 0f);
                }
            }
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == name)
                    return t;
            return null;
        }

        static void Hide(StageParts parts, List<GameObject> hidden)
        {
            if (parts.Static != null)
                foreach (var id in HiddenStatic)
                    if (parts.Static.TryGetValue(id, out var img) && img != null)
                        hidden.Add(img.gameObject);
            if (parts.Flip != null)
                foreach (var id in HiddenStatic)
                    if (parts.Flip.TryGetValue(id, out var go) && go != null)
                        hidden.Add(go);
            if (parts.Hosts != null)
                foreach (var id in HiddenRigs)
                    if (parts.Hosts.TryGetValue(id, out var h) && h != null)
                        hidden.Add(h.gameObject);
        }
    }

    /// <summary>
    /// Q3: moves a menu control by <see cref="Offset"/> (its parent's units, y up) and keeps it there: whatever else places
    /// the control (the entrance's rise, which writes its own base every frame and the base again when it ends) is taken as
    /// the base and the offset is laid on top, after every other script (execution order 1000), so the hit area always
    /// sits on its piece.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class PuzzleSlotPlace : MonoBehaviour
    {
        public Vector2 Offset;
        RectTransform _rt;
        Vector2 _base, _set;
        bool _has;

        public static PuzzleSlotPlace Attach(RectTransform rt, Vector2 offset)
        {
            if (rt == null) return null;
            var p = rt.gameObject.AddComponent<PuzzleSlotPlace>();
            p._rt = rt;
            p.Offset = offset;
            p.Place();
            return p;
        }

        void Place()
        {
            if (_rt == null) return;
            var cur = _rt.anchoredPosition;
            if (!_has || (cur - _set).sqrMagnitude > 1e-6f) _base = cur;   // someone else placed it: that is the base now
            _set = _base + Offset;
            _rt.anchoredPosition = _set;
            _has = true;
        }

        void LateUpdate() => Place();
    }

    /// <summary>
    /// Q3 (owner: "the menu title text should be floating centered on the piece it is in front of"): a control's title
    /// (and sub-line) moved into a "Float" child of the control, centred on its piece (the slot's centre, plus
    /// <paramref name="dy"/>), riding the piece's float and shown only while the piece is at its place (a CanvasGroup on
    /// Float, so the entrance's own fades on the control and on DUEL still apply). A dark ink outline keeps the letters
    /// readable on the gold. Q4a: the title in the anime display lettering (<see cref="AnimeType"/>: 42 / 54 px, DUEL 88 /
    /// 116 with its approved gold bands), the sub-line in the card caption face (22 / 30 px), and a stamp-in (220 ms,
    /// ease-out-back) each time the piece lands.
    /// </summary>
    public sealed class PuzzleLabel : MonoBehaviour
    {
        RectTransform _float;
        CanvasGroup _group;
        Func<float> _shown, _bob;
        float _prevA = -1f, _stampT = float.NaN;
        public const float StampTime = .22f, StampFrom = 1.22f;

        public float Alpha => _group != null ? _group.alpha : 1f;

        public static PuzzleLabel Attach(ArcaneButton btn, RectTransform stage, Rect stageRect, PuzzleRig.Slot slot, Text title,
            Text blurb, float dy, Func<float> shown, Func<float> bob, bool portrait = false)
        {
            if (btn == null || stage == null || (title == null && blurb == null)) return null;
            var rt = btn.transform as RectTransform;
            if (rt == null) return null;
            // the control's centre in stage px (y down), before any stagger is laid on it
            var w = new Vector3[4];
            rt.GetWorldCorners(w);
            var cw = stage.InverseTransformPoint((w[0] + w[2]) * .5f);
            var sRect = stage.rect;
            var ctl = new Vector2(cw.x - sRect.xMin, sRect.yMax - cw.y) * (stageRect.width / Mathf.Max(1f, sRect.width));
            // the piece's centre relative to it (a recess control moves with its piece, so only the hero differs)
            var pieceRel = Vector2.zero;
            if (slot != null && slot.Hero) pieceRel = slot.Centre - ctl;
            var go = new GameObject("Float", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(rt, false);
            var f = go.GetComponent<RectTransform>();
            UiTheme.Stretch(f);
            var label = btn.gameObject.AddComponent<PuzzleLabel>();
            label._float = f;
            label._group = go.GetComponent<CanvasGroup>();
            label._group.blocksRaycasts = false;
            label._group.interactable = false;
            label._shown = shown;
            label._bob = bob;
            // Q4a: the anime lettering first (the rects below are sized from it)
            var hero = slot != null && slot.Hero;
            var longHero = hero && title != null && title.text != null && title.text.Length > 6;
            var tSize = hero
                ? (longHero ? (portrait ? AnimeType.MapPort : AnimeType.MapLand) : (portrait ? AnimeType.DuelPort : AnimeType.DuelLand))
                : portrait ? AnimeType.TitlePort : AnimeType.TitleLand;
            var bSize = portrait ? AnimeType.SubPort : AnimeType.SubLand;
            if (title != null)
                AnimeType.Title(title, tSize, hero ? AnimeType.KeyDuel : AnimeType.KeyTitle, keepBands: hero,
                    tracking: hero ? (longHero ? 1.4f : 4f) : 1.5f);
            if (blurb != null) AnimeType.Sub(blurb, bSize);
            // Q6a: a recess title keeps clear of the slates (landscape) and the screen's sides (portrait): PREMIUM STORE and
            // DECK BUILDER run far wider than the one-word labels the pieces were laid out for. Q9i: the right slate is gone
            // (PuzzleMenu.MenuTrim) but its old edge stays the landscape bound: centred on its piece, PREMIUM STORE at full
            // size ran its P into the WORLD MAP piece's lower step (Q9h); at this size it keeps ~50 px clear, as approved
            if (title != null && !hero)
            {
                var cx = slot != null ? slot.Centre.x : ctl.x;
                var lo = portrait ? 16f : MenuV6Stage.SlateLRect.xMax + 16f;
                var hi = portrait ? stageRect.width - 16f : MenuV6Stage.SlateRRect.xMin - 16f;
                var room = 2f * Mathf.Min(cx - lo, hi - cx);
                if (room > 0f) TextFx.FitWidth(title, room * sRect.width / Mathf.Max(1f, stageRect.width), portrait ? 24 : 20);
            }

            var tH = title != null ? (hero ? tSize : tSize * 1.2f) : 0f;   // DUEL: the 1 em box its approved bands were set on
            var bH = blurb != null ? bSize * 1.3f : 0f;
            var gap = title != null && blurb != null ? 2f : 0f;
            var total = tH + bH + gap;
            var top = total * .5f;   // y up, about the piece's centre
            void Put(Text t, float h, float yCentre, bool sub)
            {
                if (t == null) return;
                var r = t.rectTransform;
                var wid = Mathf.Max(t.preferredWidth * 1.15f + 24f, 120f);   // the lettering's own width (it never wraps)
                r.SetParent(f, false);
                r.anchorMin = r.anchorMax = new Vector2(.5f, .5f);
                r.pivot = new Vector2(.5f, .5f);
                r.sizeDelta = new Vector2(wid, h);
                r.anchoredPosition = new Vector2(pieceRel.x, -pieceRel.y - dy + yCentre);
                t.alignment = TextAnchor.MiddleCenter;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
            }

            Put(title, tH, top - tH * .5f, false);
            Put(blurb, bH, top - tH - gap - bH * .5f, true);
            label.LateUpdate();
            return label;
        }

        void LateUpdate()
        {
            if (_float == null) return;
            float a, b;
            try
            {
                a = _shown != null ? Mathf.Clamp01(_shown()) : 1f;
                b = _bob != null ? _bob() : 0f;
            }
            catch
            {
                a = 1f;
                b = 0f;
            }

            if (Mathf.Abs(_group.alpha - a) > .002f) _group.alpha = a;
            var p = new Vector2(0f, -b);
            if ((_float.anchoredPosition - p).sqrMagnitude > 1e-4f) _float.anchoredPosition = p;
            // Q4a: the title stamps in each time its piece lands (not on the first frame, not in Battery Saver)
            var now = MenuV6Clock.Now;
            if (_prevA >= 0f && _prevA < .05f && a >= .05f && !WrldzTheme.BatterySaver) _stampT = now;
            _prevA = a;
            var s = 1f;
            if (!float.IsNaN(_stampT))
            {
                var u = Mathf.Clamp01((now - _stampT) / StampTime);
                s = Mathf.LerpUnclamped(StampFrom, 1f, EaseOutBack(u));
                if (u >= 1f) _stampT = float.NaN;
            }

            if (Mathf.Abs(_float.localScale.x - s) > 1e-4f) _float.localScale = new Vector3(s, s, 1f);
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            var y = x - 1f;
            return 1f + c3 * y * y * y + c1 * y * y;
        }
    }

    /// <summary>Q2: the BAG control's backpack icon: the owner's Meshy pack rendered (MenuV6/Bag/bag_icon), centred on
    /// the recess; it lifts and brightens under the pointer and sinks on a press. Q3 (owner: "give the bag animation like
    /// floating/hover, have it fade in after the menu is almost done transitioning so as to look like a natural part of the
    /// menu"): it floats (a slow bob, a gentle sway and breath) and its alpha follows <see cref="PuzzleRig.BagShown"/>.</summary>
    public sealed class BagIcon : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler,
        UnityEngine.EventSystems.IPointerExitHandler, UnityEngine.EventSystems.IPointerDownHandler,
        UnityEngine.EventSystems.IPointerUpHandler
    {
        Image _img;
        RectTransform _rt;
        Vector2 _base;
        float _hover, _hoverT, _press;
        PuzzleRig _rig;

        public Image Image => _img;

        /// <summary>The float (stage px, y down) at menu time <paramref name="t"/>: the icon and its label share it.</summary>
        public static float BobAt(float t) => Mathf.Sin(t * 1.9f) * 7f + Mathf.Sin(t * .7f + 1.3f) * 3f;

        /// <summary>The icon on <paramref name="btn"/> (its parent covers the stage); null when the sprite is missing.</summary>
        public static BagIcon Attach(ArcaneButton btn, Vector2 centre, float box, Rect stageRect, PuzzleRig rig = null)
        {
            var sp = MenuV6Art.Sprite(BagStage.IconPath);
            if (btn == null || sp == null) return null;
            var go = new GameObject("BagIcon", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(btn.transform.parent, false);
            go.transform.SetSiblingIndex(btn.transform.GetSiblingIndex());   // under the control's own label
            var img = go.GetComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = true;
            img.raycastTarget = false;
            MenuV6Layout.Place(img.rectTransform, new Rect(centre.x - box * .5f, centre.y - box * .55f, box, box), stageRect);
            var icon = btn.gameObject.AddComponent<BagIcon>();
            icon._img = img;
            icon._rt = img.rectTransform;
            icon._base = icon._rt.anchoredPosition;
            icon._rig = rig;
            icon.LateUpdate();
            return icon;
        }

        void LateUpdate()
        {
            if (_rt == null) return;
            var dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            _hover += (_hoverT - _hover) * (1f - Mathf.Exp(-dt * 12f));
            var t = MenuV6Clock.Now;
            _rt.anchoredPosition = _base + new Vector2(0f, -BobAt(t) + _hover * 6f);
            _rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f + .4f) * 3f);
            _rt.localScale = Vector3.one * (1f + .012f * Mathf.Sin(t * 2.3f) + .1f * _hover - .06f * _press);
            var a = _rig != null ? _rig.BagShown : 1f;
            var c = 1f + .18f * _hover;
            var col = new Color(Mathf.Min(1f, .92f * c), Mathf.Min(1f, .92f * c), Mathf.Min(1f, .92f * c), a);
            if (_img.color != col) _img.color = col;
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => _hoverT = 1f;

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e)
        {
            _hoverT = 0f;
            _press = 0f;
        }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) => _press = 1f;

        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) => _press = 0f;

        void OnDestroy()
        {
            if (_img != null) Destroy(_img.gameObject);
        }
    }

    /// <summary>
    /// Q4d: a slate line made a link (the NEWS "Tears open" line to the WORLD MAP, the Bazaar line to the BAZAAR, the day's
    /// task to STORY): an invisible button over the line's texts and icon that presses the target control (its own handler and
    /// transition), with a gold underline while the pointer is on it.
    /// </summary>
    public sealed class SlateLink : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler,
        UnityEngine.EventSystems.IPointerExitHandler
    {
        Image _line;
        readonly List<RectTransform> _targets = new();
        static readonly Vector3[] W = new Vector3[4];
        static readonly Vector2 Pad = new(14f, 10f);
        Image _wash;
        Image _mark;
        RectTransform _markOn;

        /// <summary>The union of the covered lines' rects in the link's parent, padded (they rise into place during the
        /// menu's entrance, after the link was made: the link follows them).</summary>
        void Follow()
        {
            var parent = transform.parent as RectTransform;
            if (parent == null || _targets.Count == 0) return;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var t in _targets)
            {
                if (t == null) continue;
                t.GetWorldCorners(W);
                var a = (Vector2)parent.InverseTransformPoint(W[0]);
                var b = (Vector2)parent.InverseTransformPoint(W[2]);
                min = Vector2.Min(min, Vector2.Min(a, b));
                max = Vector2.Max(max, Vector2.Max(a, b));
            }

            if (min.x > max.x) return;
            var rt = (RectTransform)transform;
            var size = max - min + Pad * 2f;
            var pos = (min + max) * .5f - parent.rect.center;
            if ((rt.sizeDelta - size).sqrMagnitude > .01f) rt.sizeDelta = size;
            if ((rt.anchoredPosition - pos).sqrMagnitude > .01f) rt.anchoredPosition = pos;
            // Q6a: the arrow on its own line's height (portrait chapter: on "Chapter 1", not on the quote's last word)
            if (_markOn != null && _mark != null)
            {
                _markOn.GetWorldCorners(W);
                var c = ((Vector2)parent.InverseTransformPoint(W[0]) + (Vector2)parent.InverseTransformPoint(W[2])) * .5f;
                var mrt = _mark.rectTransform;
                var my = c.y - (min.y + max.y) * .5f;
                if (Mathf.Abs(mrt.anchoredPosition.y - my) > .01f) mrt.anchoredPosition = new Vector2(mrt.anchoredPosition.x, my);
            }
        }

        void LateUpdate() => Follow();

        internal static SlateLink Make(RectTransform stage, string[] names, ArcaneButton target)
        {
            if (target == null) return null;
            var tb = target.Button as Button;
            return Make(stage, names, () =>
            {
                if (tb != null && tb.interactable) tb.onClick.Invoke();
            });
        }

        /// <summary>Q4e: a slate line linked to a route (no control on the stage to press).</summary>
        internal static SlateLink Make(RectTransform stage, string[] names, Action tap, string markOn = null)
        {
            if (stage == null || tap == null || names == null) return null;
            RectTransform first = null;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            var w = new Vector3[4];
            foreach (var n in names)
            {
                RectTransform hit = null;
                foreach (var t in stage.GetComponentsInChildren<RectTransform>(true))
                    if (t != null && t.name == n)
                    {
                        hit = t;
                        break;
                    }

                if (hit == null || !hit.gameObject.activeInHierarchy) continue;
                if (first == null) first = hit;
                hit.GetWorldCorners(w);
                min = Vector2.Min(min, w[0]);
                max = Vector2.Max(max, w[2]);
            }

            if (first == null || first.parent == null) return null;
            var parent = first.parent as RectTransform;
            var go = new GameObject("Link_" + names[0], typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.pivot = new Vector2(.5f, .5f);
            var pad = Pad;
            var img = go.GetComponent<Image>();
            img.sprite = UiFoundation.WhiteSprite();
            img.color = new Color(1f, 1f, 1f, 0f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => tap());
            var link = go.AddComponent<SlateLink>();
            var wash = new GameObject("Wash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            wash.transform.SetParent(go.transform, false);
            UiTheme.Stretch(wash.rectTransform);
            wash.sprite = UiFoundation.WhiteSprite();
            wash.color = new Color(CosmosPaint.Rim.r, CosmosPaint.Rim.g, CosmosPaint.Rim.b, .07f);
            wash.raycastTarget = false;
            link._wash = wash;
            var mark = new GameObject("Go", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            mark.transform.SetParent(go.transform, false);
            mark.sprite = UiFoundation.WhiteSprite();
            mark.color = new Color(1f, 1f, 1f, 0f);
            mark.raycastTarget = false;
            var mr = mark.rectTransform;
            mr.anchorMin = new Vector2(1f, .5f);
            mr.anchorMax = new Vector2(1f, .5f);
            mr.pivot = new Vector2(1f, .5f);
            mr.sizeDelta = new Vector2(16f, 16f);
            mr.anchoredPosition = new Vector2(-6f, 0f);
            Image Arm(string n, float z, float y)
            {
                var arm = new GameObject(n, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                arm.transform.SetParent(mark.transform, false);
                arm.sprite = UiFoundation.WhiteSprite();
                arm.color = CosmosPaint.Rim;
                arm.raycastTarget = false;
                var ar = arm.rectTransform;
                ar.anchorMin = ar.anchorMax = new Vector2(1f, .5f);
                ar.pivot = new Vector2(1f, .5f);
                ar.sizeDelta = new Vector2(2.2f, 9f);
                ar.anchoredPosition = new Vector2(0f, y);
                ar.localRotation = Quaternion.Euler(0f, 0f, z);
                return arm;
            }
            // Q6a: the arms meet on the right, a forward '›' (they met on the left, a back '‹')
            Arm("Up", 42f, 3.2f);
            Arm("Down", -42f, -3.2f);
            link._mark = mark;
            // Q6a: a row that already carries its own go arrow (portrait NEWS: the Stone's NewsGo '›') keeps that one
            foreach (var n in names)
                if (n == "NewsGo" && FindActive(stage, n) != null)
                    mark.gameObject.SetActive(false);
            var line = new GameObject("Underline", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            line.transform.SetParent(go.transform, false);
            line.sprite = UiFoundation.WhiteSprite();
            line.color = new Color(CosmosPaint.Rim.r, CosmosPaint.Rim.g, CosmosPaint.Rim.b, .9f);
            line.raycastTarget = false;
            var lr = line.rectTransform;
            lr.anchorMin = new Vector2(0f, 0f);
            lr.anchorMax = new Vector2(1f, 0f);
            lr.sizeDelta = new Vector2(-pad.x * 2f, 2f);
            lr.anchoredPosition = new Vector2(0f, 2f);
            line.enabled = false;
            link._line = line;
            foreach (var n in names)
                foreach (var t in stage.GetComponentsInChildren<RectTransform>(true))
                    if (t != null && t.name == n && t.gameObject.activeInHierarchy)
                    {
                        link._targets.Add(t);
                        break;
                    }

            if (markOn != null) link._markOn = FindActive(stage, markOn);
            link.Follow();
            return link;
        }

        static RectTransform FindActive(RectTransform stage, string name)
        {
            foreach (var t in stage.GetComponentsInChildren<RectTransform>(true))
                if (t != null && t.name == name && t.gameObject.activeInHierarchy)
                    return t;
            return null;
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e)
        {
            if (_line != null) _line.enabled = true;
            if (_wash != null) _wash.color = new Color(CosmosPaint.Rim.r, CosmosPaint.Rim.g, CosmosPaint.Rim.b, .16f);
            TintMark(CosmosPaint.RimLit);
        }

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e)
        {
            if (_line != null) _line.enabled = false;
            if (_wash != null) _wash.color = new Color(CosmosPaint.Rim.r, CosmosPaint.Rim.g, CosmosPaint.Rim.b, .07f);
            TintMark(CosmosPaint.Rim);
        }

        void TintMark(Color c)
        {
            if (_mark == null) return;
            foreach (var img in _mark.GetComponentsInChildren<Image>(true))
                if (img != _mark) img.color = c;
        }
    }

    /// <summary>
    /// Q5 (owner 2026-11-02: "Make sure to change any remnants of the old menus to match the new style"): the WORLD MAP card
    /// on the universe's slate keeps its live Battle City window and the Ring, but loses the Stone's niche around it (the stone
    /// lintel and ankh pillars, the rig's Niche_frame, and the layout's niche_frame layers); a rim-only cosmos plate frames
    /// the window instead. The rig is built after the universe applies, so this waits for its window clip.
    /// </summary>
    public sealed class CosmosNicheFrame : MonoBehaviour
    {
        readonly List<GameObject> _off = new();
        CosmosPlate _plate;
        int _tries;

        public bool Framed => _plate != null;

        void LateUpdate()
        {
            for (var i = 0; i < _off.Count; i++)
                if (_off[i] != null && _off[i].activeSelf) _off[i].SetActive(false);
            if (_plate != null || ++_tries > 900) return;
            RectTransform clip = null;
            foreach (var t in GetComponentsInChildren<RectTransform>(true))
            {
                if (t == null) continue;
                if (t.name == "NicheClip") clip = t;
                else if (t.name == "Niche_frame" || t.name.StartsWith("niche_frame") || t.name.StartsWith("nicheFrameHover") ||
                         t.name.StartsWith("Rig_nicheFrameHover"))
                {
                    if (!_off.Contains(t.gameObject)) _off.Add(t.gameObject);
                    t.gameObject.SetActive(false);
                }
            }

            if (clip == null || clip.parent == null) return;
            var go = new GameObject("CosmosNicheRim", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
            var rt = (RectTransform)go.transform;
            rt.SetParent(clip.parent, false);
            rt.SetSiblingIndex(clip.GetSiblingIndex() + 1);
            rt.anchorMin = clip.anchorMin;
            rt.anchorMax = clip.anchorMax;
            rt.pivot = clip.pivot;
            rt.anchoredPosition = clip.anchoredPosition;
            rt.sizeDelta = clip.sizeDelta + new Vector2(10f, 10f);
            rt.localScale = clip.localScale;
            _plate = go.GetComponent<CosmosPlate>();
            _plate.RimOnly = true;
            _plate.Chamfer = 10f;
            _plate.RimPx = 2.4f;
            _plate.raycastTarget = false;
            // the card's hover lights the new rim (the old hover border is gone)
            if (GetComponent<CosmosPlateHover>() == null) gameObject.AddComponent<CosmosPlateHover>().Plate = _plate;
        }
    }

    /// <summary>Keeps the Stone's replaced layers off while the universe shows (a rig or an entrance that wakes one
    /// cannot bring it back).</summary>
    public sealed class CosmosKeepHidden : MonoBehaviour
    {
        public List<GameObject> Targets;

        void LateUpdate()
        {
            if (Targets == null) return;
            foreach (var go in Targets)
                if (go != null && go.activeSelf)
                    go.SetActive(false);
        }
    }

    /// <summary>A Solid Vision glass plate under a slate's content (the universe shows through): a dark fill, a fine gold
    /// rim and a faint inner line. Drawn by UI/Default (vertex colours), no texture.</summary>
    public sealed class GlassPlate : MaskableGraphic
    {
        public Color Fill = new(0.020f, 0.028f, 0.070f, 0.42f);
        public Color Rim = new(0.86f, 0.68f, 0.33f, 0.85f);
        public Color Inner = new(0.55f, 0.65f, 0.95f, 0.16f);
        public float RimPx = 1.6f, InnerInset = 7f, Chamfer = 14f;

        /// <summary>A plate filling <paramref name="slate"/>, first child (under its content).</summary>
        public static GlassPlate Under(RectTransform slate, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(slate, false);
            go.transform.SetSiblingIndex(0);
            UiTheme.Stretch(go.GetComponent<RectTransform>());
            var g = go.AddComponent<GlassPlate>();
            g.raycastTarget = false;
            return g;
        }

        /// <summary>A plate at stage rect <paramref name="r"/> inside <paramref name="parent"/> (covering stage rect
        /// <paramref name="parentRect"/>), first child.</summary>
        public static GlassPlate At(RectTransform parent, string name, Rect r, Rect parentRect)
        {
            var g = Under(parent, name);
            MenuV6Layout.Place(g.rectTransform, r, parentRect);
            return g;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (r.width < 4f || r.height < 4f) return;
            var k = color.a;
            Fan(vh, r, Chamfer, Mul(Fill, k));
            Ring(vh, r, Chamfer, RimPx, Mul(Rim, k));
            var i = new Rect(r.xMin + InnerInset, r.yMin + InnerInset, r.width - 2f * InnerInset, r.height - 2f * InnerInset);
            if (i.width > 8f && i.height > 8f)
                Ring(vh, i, Mathf.Max(0f, Chamfer - InnerInset), 1f, Mul(Inner, k));
        }

        static void Outline(Rect r, float c, Vector2[] o)
        {
            c = Mathf.Min(c, Mathf.Min(r.width, r.height) * .3f);
            o[0] = new Vector2(r.xMin + c, r.yMin);
            o[1] = new Vector2(r.xMax - c, r.yMin);
            o[2] = new Vector2(r.xMax, r.yMin + c);
            o[3] = new Vector2(r.xMax, r.yMax - c);
            o[4] = new Vector2(r.xMax - c, r.yMax);
            o[5] = new Vector2(r.xMin + c, r.yMax);
            o[6] = new Vector2(r.xMin, r.yMax - c);
            o[7] = new Vector2(r.xMin, r.yMin + c);
        }

        static void Fan(VertexHelper vh, Rect r, float chamfer, Color c)
        {
            var o = new Vector2[8];
            Outline(r, chamfer, o);
            var b = vh.currentVertCount;
            vh.AddVert(r.center, c, Vector2.zero);
            for (var n = 0; n < 8; n++) vh.AddVert(o[n], c, Vector2.zero);
            for (var n = 0; n < 8; n++) vh.AddTriangle(b, b + 1 + n, b + 1 + (n + 1) % 8);
        }

        static void Ring(VertexHelper vh, Rect r, float chamfer, float w, Color c)
        {
            var o = new Vector2[8];
            var i = new Vector2[8];
            Outline(r, chamfer, o);
            Outline(new Rect(r.xMin + w, r.yMin + w, r.width - 2f * w, r.height - 2f * w), Mathf.Max(0f, chamfer - w), i);
            var b = vh.currentVertCount;
            for (var n = 0; n < 8; n++)
            {
                vh.AddVert(o[n], c, Vector2.zero);
                vh.AddVert(i[n], c, Vector2.zero);
            }

            for (var n = 0; n < 8; n++)
            {
                var a0 = b + n * 2;
                var a1 = b + ((n + 1) % 8) * 2;
                vh.AddTriangle(a0, a1, a1 + 1);
                vh.AddTriangle(a1 + 1, a0 + 1, a0);
            }
        }

        static Color Mul(Color c, float a) => new(c.r, c.g, c.b, c.a * a);

        static void Box(VertexHelper vh, Rect r, Color c)
        {
            var i = vh.currentVertCount;
            Color32 c32 = c;
            vh.AddVert(new Vector3(r.xMin, r.yMin), c32, Vector4.zero);
            vh.AddVert(new Vector3(r.xMin, r.yMax), c32, Vector4.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMax), c32, Vector4.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMin), c32, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
