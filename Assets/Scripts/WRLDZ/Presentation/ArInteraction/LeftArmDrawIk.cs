using UnityEngine;

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// Two-bone IK for the drawing arm. Root is the upper arm, mid is the forearm, tip is the hand.
    /// <see cref="Target"/> is the point the hand reaches. <see cref="Weight"/> blends that reach
    /// over the Animator pose: 0 leaves the clip (or the duel pose) alone, 1 plants the hand on the target.
    /// Runs after the body solver and before the disk cradle, so a draw moves only this arm and the disk follows it.
    /// </summary>
    [DefaultExecutionOrder(660)]
    [DisallowMultipleComponent]
    public sealed class LeftArmDrawIk : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [Tooltip("Upper arm. Two-bone IK root.")]
        [SerializeField] Transform root;
        [Tooltip("Forearm. Two-bone IK mid.")]
        [SerializeField] Transform mid;
        [Tooltip("Hand. Two-bone IK tip.")]
        [SerializeField] Transform tip;
        [Tooltip("Where the hand reaches. CardDrawController parks this just above the deck socket.")]
        [SerializeField] Transform target;
        [Tooltip("Elbow bend hint. Kept out to the character's left so the arm does not collapse into the ribs.")]
        [SerializeField] Transform hint;
        [SerializeField, Range(0f, 1f)] float weight;

        Quaternion _tipFrameInv = Quaternion.identity;
        bool _haveFrame;
        Quaternion _tipWant;
        bool _haveWant;

        public Transform Target => target;
        public Transform Tip => tip;
        public float Weight
        {
            get => weight;
            set => weight = Mathf.Clamp01(value);
        }

        /// <summary>
        /// Builds the left-arm chain on <paramref name="anim"/>: root = left upper arm, mid = left forearm, tip = left hand.
        /// Creates the IK target and elbow hint under the Animator when they are missing.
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
            return ik;
        }

        /// <summary>Bone-space frame of the hand, captured from the idle pose so a reach does not twist the wrist mesh.</summary>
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
        }

        public void PlaceHint()
        {
            if (hint == null || mid == null) return;
            var body = animator != null ? animator.transform : transform;
            hint.position = mid.position + body.TransformDirection(new Vector3(-0.28f, 0.08f, -0.05f));
        }

        void LateUpdate()
        {
            if (weight <= 0.001f || root == null || mid == null || tip == null || target == null)
                return;
            var handRot = _haveWant ? _tipWant : tip.rotation;
            Solve(target.position, hint != null ? hint.position : mid.position, handRot, weight);
        }

        /// <summary>Analytic two-bone solve. <paramref name="w"/> blends back to the pose already on the bones.</summary>
        void Solve(Vector3 targetPos, Vector3 hintPos, Quaternion handRot, float w)
        {
            var upper = root;
            var fore = mid;
            var hand = tip;
            var a = upper.position;
            var b = fore.position;
            var c = hand.position;
            var l1 = (b - a).magnitude;
            var l2 = (c - b).magnitude;
            if (l1 < 1e-4f || l2 < 1e-4f) return;
            var toT = targetPos - a;
            var d = Mathf.Clamp(toT.magnitude, 0.02f * (l1 + l2), (l1 + l2) * 0.999f);
            var dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : upper.forward;
            var along = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            var h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            var bend = Vector3.ProjectOnPlane(hintPos - a, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(b - a, dir);
            bend = bend.sqrMagnitude > 1e-8f ? bend.normalized : Vector3.Cross(dir, Vector3.up).normalized;
            var elbow = a + dir * along + bend * h;

            var u0 = upper.rotation;
            var f0 = fore.rotation;
            var h0 = hand.rotation;
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * u0;
            var c1 = hand.position;
            var b1 = fore.position;
            fore.rotation = Quaternion.FromToRotation(c1 - b1, a + dir * d - b1) * fore.rotation;
            hand.rotation = handRot;
            if (w < 0.999f)
            {
                upper.rotation = Quaternion.Slerp(u0, upper.rotation, w);
                fore.rotation = Quaternion.Slerp(f0, fore.rotation, w);
                hand.rotation = Quaternion.Slerp(h0, hand.rotation, w);
            }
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
