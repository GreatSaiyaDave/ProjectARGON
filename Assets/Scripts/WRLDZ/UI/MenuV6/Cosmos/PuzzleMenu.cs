using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.UI.Eldritch;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// Q1: the main menu in the universe. Applied to the built Stone (<see cref="MenuV6Stage"/>, its last build step): the
    /// stone room, the Stone and its torch give way to <see cref="CosmosSky"/>; the live cracks, the breach with his eye
    /// (still blinking), the Millennium Ring's echo, the vignette and the slates' content stay; the slates stand on glass
    /// plates (<see cref="GlassPlate"/>); each main-menu control holds one piece of the owner's puzzle (<see cref="Table"/>,
    /// <see cref="PuzzleRig"/>) and keeps its name, label, hit area and handler.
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

        /// <summary>The piece each control holds (unique pieces; the eye piece is DUEL), and its box as a multiple of the
        /// recess radius (the door: of the door's width).</summary>
        public static readonly (string id, string control, string piece, float k)[] Table =
        {
            ("duel", "Hero", "key-front-1", .82f),
            ("deck", "Dest_DECK", "front-2-1", 2.35f),
            ("story", "Dest_STORY", "top-ring-1-1", 2.35f),
            ("bazaar", "Dest_BAZAAR", "tip-2", 2.2f),
            ("view", "Tert_VIEW", "front-1-1", 2.4f),
            ("set", "Tert_SET", "corner-1", 2.2f),
            ("bag", "Dest_BAG", "triangle-3-1", 2.35f)
        };

        /// <summary>The Stone's own layers that the universe replaces (static stills, by layout id).</summary>
        public static readonly string[] HiddenStatic =
        {
            "room", "nut", "stone_A", "stone_B", "torch_pool_b0", "torch_pool_b1", "stone_emiBlur", "stone_emi",
            "recess_bazaar_picto", "recess_story_picto", "recess_view_picto", "door_ring_add", "smoke", "motes_add",
            "flame_glow_add", "flame_tongues", "nut_twinkle_add", "keystone_over_f0", "keystone_over_f1",
            "keystone_add_flick0"
        };

        /// <summary>The Stone's idle rigs that go with them (by rig name).</summary>
        public static readonly string[] HiddenRigs = { "recess", "door", "motes", "flame", "nut", "keystone" };

        public const string PlaceholderText = "◇ placeholder art · Ring · Rod · awaiting existing models";

        /// <summary>Tests: build the universe in edit mode too (MenuSmokeTest's edit-mode menus keep the Stone otherwise, so
        /// the Stone's own checks keep judging the Stone).</summary>
        public static bool ForceInEditMode;

        internal static bool Enabled => !ForceOff && !KillSwitchOn && (Application.isPlaying || ForceInEditMode);

        /// <summary>Applies the universe to <paramref name="stage"/>; null (the Stone unchanged) when switched off. Builds
        /// everything new first and hides the Stone's layers last, so a failure leaves the Stone whole.</summary>
        internal static PuzzleRig Apply(MenuV6Stage stage, StageParts parts)
        {
            if (!Enabled || stage == null || parts == null || parts.Stage == null || parts.Room == null) return null;
            var layout = stage.Layout;
            var sr = layout.StageRect;

            var sky = CosmosSky.Build(parts.Room, sr, stage.Kind);
            stage.Cosmos = sky;

            // the slates on glass (their stone plates were part of the room)
            if (stage.Kind == MenuLayoutKind.Landscape)
            {
                if (parts.SlateL != null) GlassPlate.Under(parts.SlateL, "GlassL");
                if (parts.SlateR != null) GlassPlate.Under(parts.SlateR, "GlassR");
            }
            else if (parts.SlateL != null)
            {
                // portrait: the identity band and the deck row
                var gTop = GlassPlate.At(parts.SlateL, "GlassTop", new Rect(30f, 40f, 1020f, 210f), sr);
                var gDeck = GlassPlate.At(parts.SlateL, "GlassDeck", new Rect(30f, 1716f, 1020f, 296f), sr);
                if (stage.Safe != null)
                {
                    // they move with the bands their content sits in (the safe area was laid before them)
                    stage.Safe.Follow(gTop.rectTransform, true);
                    stage.Safe.Follow(gDeck.rectTransform, false);
                }
            }

            // the pieces between the sky (and its cracks, breach and Ring) and the slates
            var sibling = parts.Slates != null ? parts.Slates.GetSiblingIndex() : -1;
            var rig = PuzzleRig.Create(parts.Stage, sr, stage.Kind, sibling);
            foreach (var row in Table)
            {
                if (row.id == "duel")
                {
                    if (parts.Hero == null) continue;
                    var box = (layout.HasDoor ? layout.DoorButton.width : 280f) * row.k;
                    var c = layout.HasDoor ? layout.DoorCentre : new Vector2(960f, 556f);
                    var textTop = layout.HasDoor && layout.DoorText.height > 0f ? layout.DoorText.y : c.y + 32f;
                    var centre = new Vector2(c.x, textTop - box * .33f - 6f);
                    rig.AddSlot(row.id, row.piece, centre, box, parts.Hero.Button);
                    continue;
                }

                if (!parts.Recess.TryGetValue(row.id, out var btn) || btn == null) continue;
                var rec = layout.RecessById(row.id);
                if (rec == null || rec.R <= 0f) continue;
                rig.AddSlot(row.id, row.piece, rec.Centre, rec.R * row.k, btn.Button);
            }

            // the door's DECK n readout sat on the bezel the eye piece now fills: under the LP line instead
            if (parts.Hero != null && layout.HasDoor && layout.DoorDeck.height > 0f && layout.DoorLp.height > 0f)
            {
                var dy = layout.DoorLp.yMax + 6f - layout.DoorDeck.y;
                foreach (var n in new[] { "DeckCap", "DeckCount" })
                {
                    var t = parts.Hero.transform.Find(n) as RectTransform;
                    if (t == null) continue;
                    var k = dy / Mathf.Max(1f, parts.HeroRect.height);
                    t.anchorMin -= new Vector2(0f, k);
                    t.anchorMax -= new Vector2(0f, k);
                }
            }

            if (parts.Ph5 != null)
            {
                var note = parts.Ph5.Find("PlaceholderNote");
                if (note != null && note.TryGetComponent<Text>(out var nt)) nt.text = PlaceholderText;
            }

            // the Stone's layers that the universe replaces, last
            Hide(parts, out var hidden);
            stage.CosmosHidden.Clear();
            stage.CosmosHidden.AddRange(hidden);
            var holder = rig.gameObject.AddComponent<CosmosKeepHidden>();
            holder.Targets = hidden;

            rig.Begin(Application.isPlaying && stage.Entry != MenuEntry.Mode.None);
            return rig;
        }

        static void Hide(StageParts parts, out List<GameObject> hidden)
        {
            hidden = new List<GameObject>();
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
            foreach (var go in hidden)
                if (go.activeSelf)
                    go.SetActive(false);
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
        public Color Fill = new(0.020f, 0.028f, 0.070f, 0.66f);
        public Color Rim = new(0.86f, 0.68f, 0.33f, 0.85f);
        public Color Inner = new(0.55f, 0.65f, 0.95f, 0.16f);
        public float RimPx = 1.6f, InnerInset = 7f;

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
            var k = color.a;
            Box(vh, r, Mul(Fill, k));
            var w = RimPx;
            Box(vh, new Rect(r.xMin, r.yMax - w, r.width, w), Mul(Rim, k));
            Box(vh, new Rect(r.xMin, r.yMin, r.width, w), Mul(Rim, k));
            Box(vh, new Rect(r.xMin, r.yMin + w, w, r.height - 2f * w), Mul(Rim, k));
            Box(vh, new Rect(r.xMax - w, r.yMin + w, w, r.height - 2f * w), Mul(Rim, k));
            var i = new Rect(r.xMin + InnerInset, r.yMin + InnerInset, r.width - 2f * InnerInset, r.height - 2f * InnerInset);
            if (i.width <= 2f || i.height <= 2f) return;
            Box(vh, new Rect(i.xMin, i.yMax - 1f, i.width, 1f), Mul(Inner, k));
            Box(vh, new Rect(i.xMin, i.yMin, i.width, 1f), Mul(Inner, k));
            Box(vh, new Rect(i.xMin, i.yMin + 1f, 1f, i.height - 2f), Mul(Inner, k));
            Box(vh, new Rect(i.xMax - 1f, i.yMin + 1f, 1f, i.height - 2f), Mul(Inner, k));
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
