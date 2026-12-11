using UnityEngine;

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// Left-arm present for a draw. The duel does not run an Animation Rigging graph:
    /// <see cref="ArOpponentDuelist"/> already solves this arm, and a second solver
    /// fought it. <see cref="Present"/> is what that solve calls. The disk stays in
    /// metre space on the forearm cradle, never parented to the bone.
    /// </summary>
    [DefaultExecutionOrder(660)]
    [DisallowMultipleComponent]
    public sealed class LeftArmDrawIk : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] Transform root;
        [SerializeField] Transform mid;
        [SerializeField] Transform tip;
        [SerializeField] Transform target;
        [SerializeField] Transform hint;
        [SerializeField, Range(0f, 1f)] float weight;

        Quaternion _tipFrameInv = Quaternion.identity;
        bool _haveFrame;

        /// <summary>Hand-local seat of the fan: a little toward the thumb, into the fingers, into the palm.
        /// +Y is along the fingers, +Z is the back of the hand, so the palm is −Z.</summary>
        public static readonly Vector3 FanSeatLocal = new(0.016f, 0.038f, -0.026f);

        /// <summary>Cards lean back into the curl so the bottom edge has weight. Not a floating upright stack.</summary>
        public static readonly Quaternion FanTilt = Quaternion.Euler(18f, -8f, 4f);

        public Transform Target => target;
        public Transform Tip => tip;

        public float Weight
        {
            get => weight;
            set => weight = Mathf.Clamp01(value);
        }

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

        public void RememberHandFrame()
        {
            if (animator == null || !animator.isHuman || tip == null) return;
            var local = HandFrame(
                tip,
                animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal),
                animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal),
                animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal));
            _tipFrameInv = Quaternion.Inverse(local);
            _haveFrame = true;
        }

        public Quaternion TipRotationFor(Quaternion canonical) =>
            _haveFrame ? canonical * _tipFrameInv : canonical;

        public void SetTipAim(Quaternion boneWorldRotation)
        {
            if (target != null) target.rotation = boneWorldRotation;
        }

        public void PlaceHint()
        {
            if (hint == null || mid == null) return;
            var body = animator != null ? animator.transform : transform;
            hint.position = mid.position + body.TransformDirection(new Vector3(-0.28f, 0.08f, -0.05f));
        }

        public void RefreshGraph() { }

        /// <summary>
        /// Shoulder, then elbow, then wrist. <paramref name="shoulder"/> lifts the upper arm first,
        /// <paramref name="elbow"/> opens the forearm so the well turns toward the right hand,
        /// <paramref name="wrist"/> pronates last. The worn disk follows this arm in metre space.
        /// </summary>
        public static void Present(float shoulder, float elbow, float wrist, float scale,
            ref Vector3 leftPos, ref Vector3 leftHint, ref Quaternion leftRot, Vector3 right, Vector3 facing)
        {
            if (shoulder + elbow + wrist < 0.001f) return;
            var sc = Mathf.Max(0.05f, scale);
            if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
            else right.Normalize();
            if (facing.sqrMagnitude < 1e-6f) facing = Vector3.forward;
            else facing.Normalize();
            leftPos += Vector3.up * (0.035f * sc * shoulder) + facing * (0.012f * sc * shoulder);
            leftHint += Vector3.up * (0.10f * sc * elbow) - right * (0.06f * sc * elbow) + facing * (0.03f * sc * elbow);
            leftRot = Quaternion.AngleAxis(-10f * wrist, right) * Quaternion.AngleAxis(6f * wrist, facing) * leftRot;
        }

        static Quaternion HandFrame(Transform hand, Transform middle, Transform index, Transform little)
        {
            if (hand == null || middle == null || index == null || little == null) return Quaternion.identity;
            var fingers = (middle.position - hand.position).normalized;
            var thumbSide = (index.position - little.position).normalized;
            var back = Vector3.Cross(fingers, thumbSide);
            if (back.sqrMagnitude < 1e-8f) return hand.rotation;
            return Quaternion.LookRotation(back.normalized, fingers);
        }
    }
}
