using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// Right-arm Two Bone IK for taking a card from the left hand and playing it.
    /// Root = right upper arm, mid = right forearm, tip = right hand.
    /// Shares the draw rig on the Animator. <see cref="LeftArmDrawIk"/> evaluates the graph.
    /// <see cref="Weight"/> 0 leaves the pose alone. 1 plants the hand on <see cref="Target"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RightArmPlayIk : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [Tooltip("Upper arm. Two Bone IK root.")]
        [SerializeField] Transform root;
        [Tooltip("Forearm. Two Bone IK mid.")]
        [SerializeField] Transform mid;
        [Tooltip("Hand. Two Bone IK tip.")]
        [SerializeField] Transform tip;
        [Tooltip("Where the right hand reaches. The play set moves this from the left hand out to the play point.")]
        [SerializeField] Transform target;
        [Tooltip("Elbow hint. Kept out to the character's right so the arm swings clear of the ribs.")]
        [SerializeField] Transform hint;
        [SerializeField] TwoBoneIKConstraint constraint;
        [SerializeField, Range(0f, 1f)] float weight;

        Quaternion _tipFrameInv = Quaternion.identity;
        bool _haveFrame;
        Quaternion _tipWant;
        bool _haveWant;

        public Transform Target => target;
        public Transform Root => root;
        public Transform Mid => mid;
        public Transform Tip => tip;
        public bool IsReady => constraint != null && root != null && mid != null && tip != null && target != null;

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
        /// Builds the right-arm constraint on <paramref name="anim"/> and adds it to the existing draw rig.
        /// </summary>
        public static RightArmPlayIk Setup(Animator anim)
        {
            if (anim == null || !anim.isHuman) return null;
            var upper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var fore = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (upper == null || fore == null || hand == null) return null;

            var left = anim.GetComponent<LeftArmDrawIk>() ?? LeftArmDrawIk.Setup(anim);
            if (left == null) return null;

            var ik = anim.GetComponent<RightArmPlayIk>();
            if (ik == null) ik = anim.gameObject.AddComponent<RightArmPlayIk>();
            ik.animator = anim;
            ik.root = upper;
            ik.mid = fore;
            ik.tip = hand;

            var ikTarget = anim.transform.Find("PlayIkTarget");
            if (ikTarget == null)
            {
                var go = new GameObject("PlayIkTarget");
                go.transform.SetParent(anim.transform, false);
                ikTarget = go.transform;
            }
            ik.target = ikTarget;
            ikTarget.position = hand.position;
            ikTarget.rotation = hand.rotation;

            var elbow = anim.transform.Find("PlayIkHint");
            if (elbow == null)
            {
                var go = new GameObject("PlayIkHint");
                go.transform.SetParent(anim.transform, false);
                elbow = go.transform;
            }
            ik.hint = elbow;
            ik.RememberHandFrame();
            ik.PlaceHint();
            ik.Bind(left);
            return ik.IsReady ? ik : null;
        }

        public void RememberHandFrame()
        {
            if (animator == null || !animator.isHuman || tip == null) return;
            var local = HandFrameLocal(
                tip,
                animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
                animator.GetBoneTransform(HumanBodyBones.RightIndexProximal),
                animator.GetBoneTransform(HumanBodyBones.RightLittleProximal));
            _tipFrameInv = Quaternion.Inverse(local);
            _haveFrame = true;
        }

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
            hint.position = mid.position + body.TransformDirection(new Vector3(0.26f, 0.04f, 0.10f));
        }

        /// <summary>Copy the weight and the aim onto the constraint before the shared rig evaluates.</summary>
        public void PushToConstraint()
        {
            if (constraint != null) constraint.weight = weight;
            if (_haveWant && target != null) target.rotation = _tipWant;
        }

        void OnDisable()
        {
            weight = 0f;
            if (constraint != null) constraint.weight = 0f;
        }

        void Bind(LeftArmDrawIk left)
        {
            if (animator == null || root == null || mid == null || tip == null || target == null) return;
            var rigTransform = animator.transform.Find("DrawArmRig");
            if (rigTransform == null) return;

            var constraintTransform = rigTransform.Find("RightArmTwoBoneIK");
            if (constraintTransform == null)
            {
                var go = new GameObject("RightArmTwoBoneIK");
                go.transform.SetParent(rigTransform, false);
                constraintTransform = go.transform;
            }
            constraint = constraintTransform.GetComponent<TwoBoneIKConstraint>();
            if (constraint == null) constraint = constraintTransform.gameObject.AddComponent<TwoBoneIKConstraint>();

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
                Debug.LogWarning("[WRLDZ] Right arm Two Bone IK needs the hand under the forearm and the forearm under the upper arm.");
                return;
            }
            left.RefreshGraph();
        }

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
