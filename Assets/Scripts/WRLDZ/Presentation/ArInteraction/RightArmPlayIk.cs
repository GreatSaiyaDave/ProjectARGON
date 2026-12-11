using UnityEngine;

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// Right-arm aim for a draw or a play. The duel solves the arm in
    /// <see cref="ArOpponentDuelist"/>; this type only places the elbow hint so the
    /// shoulder leads, the elbow opens, and the wrist lands last. It does not run
    /// a second IK graph.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RightArmPlayIk : MonoBehaviour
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

        public Transform Target => target;
        public Transform Root => root;
        public Transform Mid => mid;
        public Transform Tip => tip;
        public bool IsReady => root != null && mid != null && tip != null && target != null;

        public float Weight
        {
            get => weight;
            set => weight = Mathf.Clamp01(value);
        }

        public static RightArmPlayIk Setup(Animator anim)
        {
            if (anim == null || !anim.isHuman) return null;
            var upper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var fore = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (upper == null || fore == null || hand == null) return null;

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
            return ik.IsReady ? ik : null;
        }

        public void RememberHandFrame()
        {
            if (animator == null || !animator.isHuman || tip == null) return;
            var local = HandFrame(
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
            if (target != null) target.rotation = boneWorldRotation;
        }

        public void PlaceHint()
        {
            if (hint == null || mid == null) return;
            var body = animator != null ? animator.transform : transform;
            hint.position = mid.position + body.TransformDirection(new Vector3(0.26f, 0.04f, 0.10f));
        }

        public void PushToConstraint()
        {
            if (target != null && tip != null) target.rotation = tip.rotation;
        }

        /// <summary>
        /// Elbow hint for a draw. Early in the reach the elbow stays tucked so the shoulder
        /// swings first. Then it opens out to the right. On the well it stays forward and
        /// above the wrist, so the hand comes down onto the top of the deck from the shoulder,
        /// not up from behind the magazine.
        /// </summary>
        public static Vector3 DrawElbowHint(float reachU, bool onWell, Vector3 wrist, Vector3 facing, Vector3 right, float scale)
        {
            var sc = Mathf.Max(0.05f, scale);
            if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
            else right.Normalize();
            var f = facing.sqrMagnitude > 1e-6f ? facing.normalized : Vector3.forward;
            if (!onWell)
                return wrist + right * (0.24f * sc) + f * (0.10f * sc) + Vector3.up * (0.04f * sc);
            if (reachU < 0.38f)
                return wrist + right * (0.05f * sc) + Vector3.up * (0.02f * sc);
            if (reachU < 0.72f)
                return wrist + right * (0.22f * sc) + f * (0.08f * sc) + Vector3.up * (0.05f * sc);
            return NpcCardHand.DrawElbowHint(wrist, f, right, sc);
        }

        static Quaternion HandFrame(Transform hand, Transform middle, Transform index, Transform little)
        {
            if (hand == null || middle == null || index == null || little == null) return Quaternion.identity;
            var fingers = (middle.position - hand.position).normalized;
            var thumbSide = (index.position - little.position).normalized;
            var back = Vector3.Cross(thumbSide, fingers);
            if (back.sqrMagnitude < 1e-8f) return hand.rotation;
            return Quaternion.LookRotation(back.normalized, fingers);
        }
    }
}
