using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Playables;

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// Left-arm reach for a card draw, driven by Animation Rigging's
    /// <see cref="TwoBoneIKConstraint"/>: root = upper arm, mid = forearm, tip = hand.
    /// <see cref="Target"/> is the constraint target (just above the deck socket).
    /// <see cref="Weight"/> is the constraint weight: 0 leaves the Animator pose alone, 1 plants the hand on the target.
    /// The rig graph is evaluated here, after the body solver. A right-arm play constraint on the same
    /// rig is solved in that same pass. The worn disk is then seated on the forearm in metre space.
    /// </summary>
    [DefaultExecutionOrder(660)]
    [DisallowMultipleComponent]
    public sealed class LeftArmDrawIk : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [Tooltip("Upper arm. Two Bone IK root.")]
        [SerializeField] Transform root;
        [Tooltip("Forearm. Two Bone IK mid.")]
        [SerializeField] Transform mid;
        [Tooltip("Hand. Two Bone IK tip.")]
        [SerializeField] Transform tip;
        [Tooltip("Two Bone IK target. CardDrawController parks this just above the deck socket.")]
        [SerializeField] Transform target;
        [Tooltip("Elbow hint. Kept out to the character's left so the arm does not collapse into the ribs.")]
        [SerializeField] Transform hint;
        [SerializeField] TwoBoneIKConstraint constraint;
        [SerializeField] Rig rig;
        [SerializeField] RigBuilder rigBuilder;
        [SerializeField, Range(0f, 1f)] float weight;

        Quaternion _tipFrameInv = Quaternion.identity;
        bool _haveFrame;
        Quaternion _tipWant;
        bool _haveWant;
        bool _manual;
        Transform[] _restore;
        Vector3[] _restorePos;
        Quaternion[] _restoreRot;
        RightArmPlayIk _right;
        NpcDuelDisk _disk;

        public Transform Target => target;
        public Transform Tip => tip;
        public TwoBoneIKConstraint Constraint => constraint;

        public float Weight
        {
            get => weight;
            set
            {
                weight = Mathf.Clamp01(value);
                if (constraint != null) constraint.weight = weight;
            }
        }

        /// <summary>
        /// Builds the left-arm Two Bone IK on <paramref name="anim"/>: root = left upper arm, mid = left forearm, tip = left hand.
        /// Creates the target, the elbow hint, the Rig, and the <see cref="TwoBoneIKConstraint"/> when they are missing.
        /// </summary>
        public static LeftArmDrawIk Setup(Animator anim, Transform ikTarget = null)
        {
            if (anim == null || !anim.isHuman) return null;
            var upper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var fore = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var hand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            if (upper == null || fore == null || hand == null) return null;

            var ik = anim.GetComponent<LeftArmDrawIk>();
            if (ik == null) ik = anim.gameObject.AddComponent<LeftArmDrawIk>();
            ik.animator = anim;
            ik.root = upper;
            ik.mid = fore;
            ik.tip = hand;

            if (ikTarget == null)
            {
                var existing = anim.transform.Find("DrawIkTarget");
                if (existing == null)
                {
                    var go = new GameObject("DrawIkTarget");
                    go.transform.SetParent(anim.transform, false);
                    existing = go.transform;
                }
                ikTarget = existing;
            }

            ik.target = ikTarget;
            ikTarget.position = hand.position;
            ikTarget.rotation = hand.rotation;

            var elbow = anim.transform.Find("DrawIkHint");
            if (elbow == null)
            {
                var go = new GameObject("DrawIkHint");
                go.transform.SetParent(anim.transform, false);
                elbow = go.transform;
            }
            ik.hint = elbow;
            ik.RememberHandFrame();
            ik.PlaceHint();
            ik.BindConstraint();
            return ik;
        }

        /// <summary>Bone-space frame of the hand, captured from the idle pose so the target rotation does not twist the wrist mesh.</summary>
        public void RememberHandFrame()
        {
            if (animator == null || !animator.isHuman || tip == null) return;
            var local = HandFrameLocal(
                tip,
                animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal),
                animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal),
                animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal));
            _tipFrameInv = Quaternion.Inverse(local);
            _haveFrame = true;
        }

        /// <summary>World rotation of the hand bone that puts the palm frame on <paramref name="canonical"/>.</summary>
        public Quaternion TipRotationFor(Quaternion canonical) =>
            _haveFrame ? canonical * _tipFrameInv : canonical;

        public void SetTipAim(Quaternion boneWorldRotation)
        {
            _tipWant = boneWorldRotation;
            _haveWant = true;
            if (target != null) target.rotation = boneWorldRotation;
        }

        public void PlaceHint()
        {
            if (hint == null || mid == null) return;
            var body = animator != null ? animator.transform : transform;
            hint.position = mid.position + body.TransformDirection(new Vector3(-0.28f, 0.08f, -0.05f));
        }

        /// <summary>Rebuild the manual rig graph after another constraint is added under <c>DrawArmRig</c>.</summary>
        public void RefreshGraph()
        {
            if (rigBuilder == null) return;
            if (rigBuilder.enabled) rigBuilder.enabled = false;
            _manual = true;
            _restore = null;
            if (Application.isPlaying) Rebuild();
        }

        void LateUpdate()
        {
            if (_right == null)
                _right = GetComponent<RightArmPlayIk>() ?? (animator != null ? animator.GetComponent<RightArmPlayIk>() : null);
            var useLeft = weight > 0.001f && constraint != null && root != null && mid != null && tip != null;
            var useRight = _right != null && _right.Weight > 0.001f && _right.IsReady;
            if (!useLeft && !useRight) return;
            if (!_manual || rigBuilder == null) return;

            if (constraint != null) constraint.weight = useLeft ? weight : 0f;
            if (_right != null) _right.PushToConstraint();
            if (useLeft && _haveWant && target != null)
                target.rotation = _tipWant;
            if (!rigBuilder.graph.IsValid() && !Rebuild())
                return;
            if (_restore == null) CacheRestore();

            for (var i = 0; i < _restore.Length; i++)
            {
                if (_restore[i] == null) continue;
                _restorePos[i] = _restore[i].localPosition;
                _restoreRot[i] = _restore[i].localRotation;
            }
            rigBuilder.Evaluate(Time.unscaledDeltaTime);

            // The graph writes the whole avatar. Keep the solved arms in world space and put every
            // other bone back, then seat the disk on the forearm that just moved.
            var lR = Quaternion.identity;
            var lM = Quaternion.identity;
            var lT = Quaternion.identity;
            var rR = Quaternion.identity;
            var rM = Quaternion.identity;
            var rT = Quaternion.identity;
            if (useLeft)
            {
                lR = root.rotation;
                lM = mid.rotation;
                lT = tip.rotation;
            }
            if (useRight)
            {
                rR = _right.Root.rotation;
                rM = _right.Mid.rotation;
                rT = _right.Tip.rotation;
            }
            for (var i = 0; i < _restore.Length; i++)
            {
                if (_restore[i] == null) continue;
                _restore[i].localPosition = _restorePos[i];
                _restore[i].localRotation = _restoreRot[i];
            }
            if (useLeft)
            {
                root.rotation = lR;
                mid.rotation = lM;
                tip.rotation = lT;
            }
            if (useRight)
            {
                _right.Root.rotation = rR;
                _right.Mid.rotation = rM;
                _right.Tip.rotation = rT;
            }
            ReseatDisk();
        }

        void ReseatDisk()
        {
            if (_disk == null)
            {
                _disk = GetComponent<NpcDuelDisk>() ?? GetComponentInChildren<NpcDuelDisk>(true);
                if (_disk == null && animator != null)
                    _disk = animator.GetComponent<NpcDuelDisk>() ?? animator.GetComponentInChildren<NpcDuelDisk>(true);
            }
            if (_disk != null) _disk.Reseat();
        }

        void OnDisable()
        {
            weight = 0f;
            if (constraint != null) constraint.weight = 0f;
        }

        void BindConstraint()
        {
            if (animator == null || root == null || mid == null || tip == null || target == null) return;

            var rigTransform = animator.transform.Find("DrawArmRig");
            if (rigTransform == null)
            {
                var go = new GameObject("DrawArmRig");
                go.transform.SetParent(animator.transform, false);
                rigTransform = go.transform;
            }
            rig = rigTransform.GetComponent<Rig>();
            if (rig == null) rig = rigTransform.gameObject.AddComponent<Rig>();
            rig.weight = 1f;

            var constraintTransform = rigTransform.Find("LeftArmTwoBoneIK");
            if (constraintTransform == null)
            {
                var go = new GameObject("LeftArmTwoBoneIK");
                go.transform.SetParent(rigTransform, false);
                constraintTransform = go.transform;
            }
            constraint = constraintTransform.GetComponent<TwoBoneIKConstraint>();
            if (constraint == null) constraint = constraintTransform.gameObject.AddComponent<TwoBoneIKConstraint>();

            // Root = upper arm, mid = forearm, tip = hand. The hand must stay under the forearm, and the forearm under the upper arm.
            constraint.data.root = root;
            constraint.data.mid = mid;
            constraint.data.tip = tip;
            constraint.data.target = target;
            constraint.data.hint = hint;
            constraint.data.targetPositionWeight = 1f;
            constraint.data.targetRotationWeight = 1f;
            constraint.data.hintWeight = 1f;
            constraint.data.maintainTargetPositionOffset = false;
            constraint.data.maintainTargetRotationOffset = false;
            constraint.weight = weight;

            if (!constraint.IsValid())
            {
                Debug.LogWarning("[WRLDZ] Left arm Two Bone IK needs the hand under the forearm and the forearm under the upper arm.");
                return;
            }

            rigBuilder = animator.GetComponent<RigBuilder>();
            if (rigBuilder == null) rigBuilder = animator.gameObject.AddComponent<RigBuilder>();
            var layers = rigBuilder.layers;
            var listed = false;
            for (var i = 0; i < layers.Count; i++)
            {
                if (layers[i].rig == rig) { listed = true; break; }
            }
            if (!listed) layers.Add(new RigLayer(rig, true));

            // Manual graph: this LateUpdate evaluates it after the body solver, instead of during the Animator pass.
            if (rigBuilder.enabled) rigBuilder.enabled = false;
            _manual = true;
            _restore = null;
            if (Application.isPlaying) Rebuild();
        }

        bool Rebuild()
        {
            if (rigBuilder == null || !rigBuilder.Build()) return false;
            rigBuilder.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            return true;
        }

        void CacheRestore()
        {
            var all = animator.GetComponentsInChildren<Transform>(true);
            var keep = new List<Transform>(all.Length);
            for (var i = 0; i < all.Length; i++)
                keep.Add(all[i]);
            _restore = keep.ToArray();
            _restorePos = new Vector3[_restore.Length];
            _restoreRot = new Quaternion[_restore.Length];
        }

        /// <summary>Canonical hand frame in bone space: +Y along the fingers, +Z out of the back of the hand.</summary>
        static Quaternion HandFrameLocal(Transform hand, Transform middle, Transform index, Transform little)
        {
            if (hand == null || middle == null || index == null || little == null) return Quaternion.identity;
            var fingers = hand.InverseTransformDirection(middle.position - hand.position).normalized;
            var thumbSide = hand.InverseTransformDirection(index.position - little.position).normalized;
            var back = Vector3.Cross(fingers, thumbSide);
            if (fingers.sqrMagnitude < 1e-6f || back.sqrMagnitude < 1e-6f) return Quaternion.identity;
            return Quaternion.LookRotation(back.normalized, fingers);
        }
    }
}
