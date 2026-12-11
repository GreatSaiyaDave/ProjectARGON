using System.Collections.Generic;
using UnityEngine;
using WRLDZ.Duel;

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// The AI duelist's own Battle City Duel Disk (Version 2): the same full-size kit the player's Spirit Dueler is built
    /// from (<see cref="ArDuelDiskRig"/> + <see cref="SpiritDuelerMechanics"/>: hub with deck holder, graveyard tray, LP
    /// counter and latch; both blade halves retracted into the hub in standby and shot out into play position on
    /// activation; field slot at the small blade's tip), worn as a real, solid object instead of a ghost:
    /// <list type="bullet">
    /// <item><b>World-follow cradle.</b> Every frame the kit is placed so the arm-mount cradle sits on the left forearm
    /// (axis elbow → hand, plate up out of the back of the forearm, wearer side toward the body), hub over the wrist.
    /// It is <b>not parented to the bone</b>. These humanoid bones live in the rig's ×100 space
    /// (<see cref="WRLDZ.Presentation.NeckPendant"/>); parenting inherited that matrix and a mirrored arm, and the
    /// 1217 per-axis lossyScale compensation sheared or collapsed the mesh so the plate did not draw.
    /// Measured in the rig's own root frame: the forearm runs along −X toward the hand, +Y is the plate normal, +Z the
    /// wearer's side; the cradle axis is 5.0 cm up the forearm from the wrist.</item>
    /// <item><b>Solid skin.</b> The ghost-glass skin, underglow and aura are replaced by opaque cel-shaded parts in the
    /// anime's Battle City colours (white plate, dark hub top, red latch button and counter plate, dark strap).</item>
    /// <item><b>Life size.</b> The rig is scaled to exactly the stage's units per metre; the kit itself is full size.</item>
    /// <item><b>Its own mechanism.</b> Fold / deploy go through the rig (<see cref="ArDuelDiskRig.Retract(float)"/> /
    /// <see cref="ArDuelDiskRig.DeployForDuel"/>), so the AI's blades shoot out exactly like the player's.</item>
    /// </list>
    /// Zones, cards, deck and graveyard piles, LP counter and labels are the rig's own — nothing is pinned or hidden.
    /// </summary>
    // After the opponent IK (650), the pendant (885, it can nudge the disk arm) and the last cloth pass (920).
    [DefaultExecutionOrder(930)]
    public sealed class NpcDuelDisk : MonoBehaviour
    {
        // rig-root frame (measured with SnapVisibleDeployed on the kit): the arm-mount cradle centre, and its axis (+X)
        static readonly Vector3 CradleCentre = new(0.093f, -0.004f, -0.007f);
        /// <summary>Rig-local axes → the canonical forearm frame (+Y toward the hand, +Z plate up, +X away from the body).</summary>
        static readonly Quaternion RigToCanon = Quaternion.LookRotation(Vector3.left, Vector3.forward);

        // Battle City V2 (anime) palette per kit part
        static readonly (string key, Color col)[] Palette =
        {
            ("BIG BLADE", Hex("#E9EBEF")), ("SMALL BLADE", Hex("#E9EBEF")), ("Card retainter", Hex("#C4C7CF")),
            ("BIG BLADE CONNECTOR", Hex("#B7BAC3")), ("SMALL BLADE CONNECTOR", Hex("#B7BAC3")),
            ("FIELD SPELL SLOT", Hex("#C4C7CF")), ("MAIN BODY", Hex("#DADCE2")), ("BOTTOM COVER", Hex("#4A4D56")),
            ("COUNTER TOP", Hex("#2C2F37")), ("counter top key plate", Hex("#C8302A")), ("electronics cover", Hex("#4A4D56")),
            ("DECK FLAP", Hex("#B7BAC3")), ("DECK SPRING HOLDER", Hex("#8A8D96")), ("GY COVER", Hex("#B7BAC3")),
            ("LATCH BUTTON", Hex("#C8302A")), ("LATCH BUTTON STEM", Hex("#8A8D96")), ("LATCH", Hex("#8A8D96")),
            ("arm mount", Hex("#3A3D45")), ("Body", Hex("#8FD9FF")),   // Body37..41: the clear projector parts
        };

        public string Id => "battle_city_v2";
        /// <summary>The worn rig's transform (previews).</summary>
        public Transform DiskTransform => _rig != null ? _rig.transform : transform;
        ArDuelDiskRig _rig;
        DuelEngine _engine;
        float _units = 1f;
        float _frame = 1f;   // the kit's size against a full-size wearer (Bonz: his own body's scale)
        bool? _override;
        Transform _button;
        readonly List<Material> _mats = new();
        Renderer _ghostMesh;
        SpiritDuelerAura _aura;
        Transform _strapArm, _strapHand;
        Quaternion _canonFromBone = Quaternion.identity;
        bool _haveStrap;

        /// <summary>Metre-space parent for the kit: the duelist root, never the forearm bone.</summary>
        Transform Cradle => transform.parent != null ? transform.parent : transform;

        /// <summary>Where the duelist presses to deploy: the kit's latch button (else the deck).</summary>
        public Transform ButtonAnchor => _button != null ? _button : _rig != null ? _rig.MainDeckZone : transform;

        /// <summary>
        /// The pre-duel deploy cinematic drives the blades: false folds them (standby), true shoots them out, null leaves the
        /// rig to its own deploy state.
        /// </summary>
        public bool? Override
        {
            get => _override;
            set
            {
                if (_override == value) return;
                _override = value;
                if (_rig == null || !value.HasValue) return;
                if (value.Value) _rig.DeployForDuel(0f);
                else _rig.Retract(0f);
            }
        }

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;

        /// <summary>Wear <paramref name="rig"/> (the opponent's disk) on the duelist whose transform is <paramref name="parent"/>;
        /// <paramref name="frame"/> sizes the kit to a small wearer's body (1 = the full-size kit; the cards on its pads follow).</summary>
        public static NpcDuelDisk Wear(Transform parent, ArDuelDiskRig rig, int layer, float unitsPerMetre, float frame = 1f)
        {
            if (rig == null) return null;
            var go = new GameObject("NpcDuelDisk");
            go.transform.SetParent(parent, false);
            go.layer = layer;
            var d = go.AddComponent<NpcDuelDisk>();
            d._rig = rig; d._units = unitsPerMetre; d._frame = Mathf.Clamp(frame, 0.25f, 1f);
            rig.ExternalPose = true;
            // Cradle lives on the duelist (metres). Never under the forearm bone (×100 rig units).
            if (rig.transform.parent != parent)
                rig.transform.SetParent(parent, worldPositionStays: true);
            ApplyUniformWorldScale(rig.transform, unitsPerMetre * d._frame);
            KeepKitFullSize(rig);
            // Refresh pad lock scales for the worn kit (zones were sized when the rig was built).
            foreach (var z in rig.Zones)
                if (z != null) z.LockLocalScale = ArZoneLayout.LocalScaleForWorldSize(z.transform, z.Kind);
            d.Reskin();
            return d;
        }

        /// <summary>
        /// The kit under the rig root stays 1:1. The life-size stage shrinks a floating disk's DiskRoot to 0.38
        /// (ArDuelInteractionSystem.ScaleDiskForLifeSize); on a worn disk that made the 64 cm plate 24 cm and moved the
        /// arm-mount cradle off the forearm (<see cref="CradleCentre"/> is measured on the unscaled kit).
        /// </summary>
        static void KeepKitFullSize(ArDuelDiskRig rig)
        {
            var dr = rig != null ? rig.DiskRoot : null;
            if (dr != null && (dr.localScale - Vector3.one).sqrMagnitude > 1e-8f) dr.localScale = Vector3.one;
        }

        public void Bind(DuelEngine engine) => _engine = engine;

        /// <summary>Opaque cel-shaded Battle City parts in place of the ghost glass; the aura and underglow go.</summary>
        void Reskin()
        {
            var tpl = Resources.Load<Material>("WRLDZ/Avatar3D/Materials/AvatarRecolor");
            foreach (var mr in _rig.GetComponentsInChildren<MeshRenderer>(true))
            {
                var n = mr.gameObject.name;
                if (n == "DiskMesh") { _ghostMesh = mr; mr.enabled = false; continue; }
                if (!n.StartsWith("DiskPart:")) continue;
                var part = n.Substring("DiskPart:".Length);
                var col = Hex("#DADCE2");
                foreach (var (key, c) in Palette) if (part.StartsWith(key)) { col = c; break; }
                var m = tpl != null ? new Material(tpl) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                m.name = "NpcDisk_" + part;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", 1.1f);
                if (m.HasProperty("_ShadowAmt")) m.SetFloat("_ShadowAmt", 0.10f);
                mr.sharedMaterial = m;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                _mats.Add(m);
                // the press lands on the red button itself: every kit part sits at the kit origin (the blade root, 23 cm
                // toward the elbow from the hand), so the part's own transform put every opponent's latch press on the
                // forearm mount (wf3 BZ2, 2026-11-10); "LATCH BUTTON STEM" only stands in until the button itself is seen
                if ((part == "LATCH BUTTON" || (part.StartsWith("LATCH BUTTON") && _button == null))
                    && mr.TryGetComponent<MeshFilter>(out var bmf) && bmf.sharedMesh != null)
                {
                    var a = _button != null && _button.name == "LatchButtonAnchor" ? _button : new GameObject("LatchButtonAnchor").transform;
                    a.SetParent(mr.transform, false);
                    // the button sits low on the back of the hub, its face looking toward the elbow, and clicks in along the
                    // kit's -X (SpiritDuelerMechanics.ApplyPose). The anchor is on that face, its up (the reach's face
                    // normal) out of it along +X: pressed down the plate normal, the finger met the main body 3.4 cm above
                    // the button and stopped there (Kaiba, PaniK: fingertip 6-10 cm off, probe 2026-11-10)
                    var bb = bmf.sharedMesh.bounds;
                    a.localPosition = bb.center + Vector3.right * bb.extents.x;
                    a.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.right);
                    _button = a;
                }
            }
            _aura = _rig.GetComponentInChildren<SpiritDuelerAura>(true);
            if (_aura != null) { _aura.Emphasis = 0f; _aura.gameObject.SetActive(false); }
            foreach (var mr in _rig.GetComponentsInChildren<MeshRenderer>(true))
                if (mr.gameObject.name.Contains("Underglow") || mr.gameObject.name.Contains("EnergyRing")) mr.enabled = false;
            _rig.PhaseButtons?.SetDeployed(false);
        }

        /// <summary>
        /// Strap the rig to the forearm: cradle axis on the bone (elbow → hand), plate up out of the back of the forearm, hub
        /// over the wrist. Called by <see cref="ArOpponentDuelist"/> after it has solved the arms this frame.
        /// The kit stays on <see cref="Cradle"/> and is written again in <see cref="LateUpdate"/> after later arm nudges.
        /// The plate canon is stored as an offset from the hand bone, so a later reach (<see cref="LeftArmDrawIk"/>)
        /// keeps the kit on the forearm without parenting to that bone.
        /// </summary>
        public void Tick(Transform lowerArm, Transform hand, Quaternion handCanon, float dt)
        {
            if (_rig == null || lowerArm == null || hand == null) return;
            _strapArm = lowerArm;
            _strapHand = hand;
            _canonFromBone = Quaternion.Inverse(hand.rotation) * handCanon;
            _haveStrap = true;
            PlaceNow();
        }

        /// <summary>Write the cradle onto the forearm as it is right now. Does not parent the kit to the bone.</summary>
        public void Reseat()
        {
            if (!_haveStrap) return;
            PlaceNow();
        }

        void LateUpdate()
        {
            if (!_haveStrap) return;
            PlaceNow();
        }

        void PlaceNow()
        {
            if (_rig == null || _strapArm == null || _strapHand == null) return;
            KeepKitFullSize(_rig);
            var worldScale = Mathf.Max(1e-5f, _units * _frame);
            // Live hand, not the canon from the start of the frame: the draw IK solves after Tick.
            var liveCanon = _strapHand.rotation * _canonFromBone;
            if (!Strap(_rig.transform, _strapArm, _strapHand, liveCanon, worldScale, Cradle)) return;
            if (_ghostMesh != null && _ghostMesh.enabled) _ghostMesh.enabled = false;
            if (_aura != null && _aura.gameObject.activeSelf) _aura.gameObject.SetActive(false);
            if (_rig.PhaseButtons != null && _rig.PhaseButtons.IsShowing) _rig.PhaseButtons.SetDeployed(false);
            EnsureSolidPartsVisible();
        }

        /// <summary>Solid DiskPart meshes stay on, on the duelist's layer, even if a bone parent had culled them.</summary>
        void EnsureSolidPartsVisible()
        {
            if (_rig == null) return;
            if (!_rig.gameObject.activeSelf) _rig.gameObject.SetActive(true);
            var layer = gameObject.layer;
            if (_rig.gameObject.layer != layer) _rig.gameObject.layer = layer;
            foreach (var mr in _rig.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                var n = mr.gameObject.name;
                if (n == "DiskMesh" || n.Contains("Underglow") || n.Contains("EnergyRing")) continue;
                if (!n.StartsWith("DiskPart:")) continue;
                if (!mr.gameObject.activeSelf) mr.gameObject.SetActive(true);
                if (!mr.enabled) mr.enabled = true;
                if (mr.forceRenderingOff) mr.forceRenderingOff = false;
                if (mr.gameObject.layer != layer) mr.gameObject.layer = layer;
            }
        }

        /// <summary>
        /// The canonical forearm frame at the wrist: +Y from the elbow toward the hand, +Z out of the back of the forearm,
        /// from the hand's own canonical frame (<paramref name="handCanon"/>). False on a degenerate arm.
        /// </summary>
        public static bool ForearmFrame(Transform lowerArm, Transform hand, Quaternion handCanon, out Quaternion canon, out Vector3 fwd)
        {
            canon = Quaternion.identity; fwd = Vector3.up;
            var along = hand.position - lowerArm.position;
            var len = along.magnitude;
            if (len < 1e-5f) return false;
            fwd = along / len;                                                       // elbow → hand
            var back = Vector3.ProjectOnPlane(handCanon * Vector3.forward, fwd);     // out of the back of the hand / forearm
            if (back.sqrMagnitude < 1e-6f) back = Vector3.up;
            canon = Quaternion.LookRotation(back.normalized, fwd);                   // +Z plate up, +Y toward the hand
            return true;
        }

        /// <summary>
        /// Strap a Battle City V2 kit rig (<see cref="ArDuelDiskRig"/>) to a forearm: the arm-mount cradle on the bone axis
        /// 5.0 cm up from the wrist, plate out of the back of the forearm. The AI duelists and the customizer's preview body
        /// (<see cref="WRLDZ.Presentation.AvatarSpiritDisk"/>) wear it the same way.
        /// <para>
        /// 1213 world pose (hub 5 cm up the wrist). 1214 parented the kit under the forearm bone so a later
        /// arm nudge could not leave it floating; that bone is ×100 rig units and often mirrored, so the mesh
        /// inherited a huge or inside-out matrix. 1217 divided localScale by the bone's lossyScale per axis —
        /// Unity's lossyScale on a rotated bone is non-uniform, and the plate sheared flat. Still invisible in
        /// Play Mode.
        /// </para>
        /// <para>
        /// 1219: never parent to the bone. The kit stays on <paramref name="cradle"/> (the duelist / map / spirit
        /// holder — metre space, uniform scale) and this writes the world cradle every call. Opponent disks call
        /// it again from <see cref="LateUpdate"/> (order 930) after the pendant and cloth, so the plate stays on
        /// the final forearm without inheriting the bone matrix.
        /// </para>
        /// </summary>
        /// <param name="worldScale">Desired kit lossy scale (metres in stage units). ≤0 = keep the current uniform lossy, or 1 when ripping the kit off a bone.</param>
        /// <param name="cradle">Parent that is not the forearm bone. Null keeps the current parent, or the bone's root if the kit is still under the arm.</param>
        public static bool Strap(Transform rig, Transform lowerArm, Transform hand, Quaternion handCanon, float worldScale = -1f, Transform cradle = null)
        {
            if (rig == null || lowerArm == null || hand == null) return false;
            if (!ForearmFrame(lowerArm, hand, handCanon, out var canon, out var fwd)) return false;
            var rot = canon * RigToCanon;
            var onBone = IsUnder(rig, lowerArm);
            var s = worldScale > 1e-5f ? worldScale : (onBone ? 1f : UniformLossy(rig));
            if (s < 1e-5f) s = 1f;
            DetachFromBone(rig, lowerArm, cradle);
            ApplyUniformWorldScale(rig, s);
            // Same world cradle as 1213: 5.0 cm up the forearm from the wrist, hub over the hand.
            var cradleWorld = hand.position - fwd * (0.050f * s);
            var pos = cradleWorld - rot * (CradleCentre * s);
            rig.SetPositionAndRotation(pos, rot);
            return true;
        }

        static bool IsUnder(Transform t, Transform ancestor)
        {
            if (t == null || ancestor == null) return false;
            for (var p = t; p != null; p = p.parent)
                if (p == ancestor) return true;
            return false;
        }

        /// <summary>Median absolute lossy axis. One exploded component from a rotated bone must not size the kit.</summary>
        static float UniformLossy(Transform t)
        {
            if (t == null) return 1f;
            var s = t.lossyScale;
            var a = Mathf.Abs(s.x);
            var b = Mathf.Abs(s.y);
            var c = Mathf.Abs(s.z);
            if (a > b) { var tmp = a; a = b; b = tmp; }
            if (b > c) { var tmp = b; b = c; c = tmp; }
            if (a > b) { var tmp = a; a = b; b = tmp; }
            return b;
        }

        static void ApplyUniformWorldScale(Transform rig, float worldScale)
        {
            var parentScale = rig.parent != null ? UniformLossy(rig.parent) : 1f;
            if (parentScale < 1e-5f) parentScale = 1f;
            var local = Mathf.Clamp(worldScale / parentScale, 1e-3f, 100f);
            rig.localScale = new Vector3(local, local, local);
        }

        static void DetachFromBone(Transform rig, Transform lowerArm, Transform cradle)
        {
            if (!IsUnder(rig, lowerArm)) return;
            var home = cradle;
            if (home == null || home == rig || IsUnder(home, lowerArm))
                home = lowerArm.root;
            if (home == null || home == rig || home == lowerArm) return;
            rig.SetParent(home, worldPositionStays: true);
        }

        void OnDestroy()
        {
            if (_rig != null) _rig.ExternalPose = false;
            foreach (var m in _mats) if (m != null) Destroy(m);
        }
    }
}
