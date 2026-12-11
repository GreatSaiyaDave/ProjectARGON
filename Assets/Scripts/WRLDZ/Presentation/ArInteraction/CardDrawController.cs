using System.Collections;
using UnityEngine;
#if DOTWEEN
using DG.Tweening;
#endif

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// Draws one card off the Spirit Dueler disk on the left forearm, then the right arm takes that
    /// card from the left hand and plays it. The body stays on its Animator idle (or the duel pose).
    /// The disk is reseated on the forearm after each arm solve. It is not parented to the bone.
    /// <list type="bullet">
    /// <item><b>DeckZoneSocket</b> — empty at the top card of the disk. The draw starts here.</item>
    /// <item><b>HandSocket</b> — empty near the left hand, kept in metre space (not parented to the
    /// forearm bone; those bones are scaled and shear a parented card).</item>
    /// <item><b>IK target</b> — the Two Bone IK Constraint target. The reach parks it just above the deck socket,
    /// then the constraint weight blends off so the arm returns to the Animator.</item>
    /// <item><b>Animator</b> — the duelist. The clip keeps playing; the IK weight is the only override.</item>
    /// </list>
    /// Put this on the duelist and call <see cref="DrawCard"/>. Does not replace <see cref="NpcCardHand"/>
    /// or <see cref="NpcDuelDisk"/>.
    /// </summary>
    [DefaultExecutionOrder(670)]
    [DisallowMultipleComponent]
    public sealed class CardDrawController : MonoBehaviour
    {
        [Tooltip("Duelist Animator. The idle clip keeps playing; DrawCard only overrides the left arm.")]
        [SerializeField] Animator animator;

        [Tooltip("Empty at the top card on the disk. The drawn card starts on this transform.")]
        [SerializeField] Transform deckZoneSocket;

        [Tooltip("Empty near the left hand. The card parents here once it arrives, then the arm returns.")]
        [SerializeField] Transform handSocket;

        [Tooltip("Left-arm IK target. Moved to a point just above DeckZoneSocket for the reach.")]
        [SerializeField] Transform ikTarget;

        [SerializeField] LeftArmDrawIk armIk;
        [SerializeField] ArDuelDiskRig disk;

        [Tooltip("Optional card to spawn. When empty, DrawCard takes the top child of Card Pile, or builds a plain card.")]
        [SerializeField] GameObject cardPrefab;
        [Tooltip("Optional pile. The last child is the top card.")]
        [SerializeField] Transform cardPile;

        [Tooltip("Card flight from the deck socket to the hand socket. Kept inside 0.4–0.6 s.")]
        [SerializeField] float flightSeconds = 0.5f;
        [SerializeField] float reachSeconds = 0.28f;
        [SerializeField] float returnSeconds = 0.35f;
        [SerializeField] float reachClearance = 0.035f;
        [SerializeField] float parentDistance = 0.02f;
        [SerializeField] float arcHeight = 0.06f;
        [Tooltip("Brief hand close once the card is in the hand. Uses an Animator trigger named Hand Close when that parameter exists.")]
        [SerializeField] bool closeHand = true;
        [SerializeField] string handCloseTrigger = "HandClose";

        bool _deckSocketOwned;
        bool _handSocketOwned;
        bool _holdReach;
        bool _parked;
        bool _usedTrigger;
        bool _running;
        float _closeUntil;
        Transform _leftHand;

        static readonly HumanBodyBones[] CurlBones =
        {
            HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate,
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate,
            HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate,
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate,
            HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate,
        };

        public bool IsDrawing => _running;

        /// <summary>
        /// Two or more cards arriving in one sync are one gathered take, not a single draw
        /// repeated. <see cref="ArHandVolume"/> asks this before <see cref="NpcCardHand.TryDrawGather"/>.
        /// </summary>
        public static bool UseGather(int arriving) => arriving >= 2;

        void Awake()
        {
            if (animator == null)
                animator = GetComponent<Animator>() ?? GetComponentInParent<Animator>();
        }

        void Start() => EnsureReady();

        /// <summary>Reach to the disk, fly one card into the left hand, then play it with the right arm.</summary>
        [ContextMenu("Draw Card")]
        public void DrawCard()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || _running) return;
            if (!EnsureReady())
            {
                Debug.LogWarning("[WRLDZ] CardDrawController needs an Animator, a left arm, and deck/hand sockets.");
                return;
            }
            _running = true;
            StartCoroutine(DrawCo());
        }

        void OnDisable()
        {
            StopAllCoroutines();
            _running = false;
            _holdReach = false;
            _closeUntil = 0f;
            if (armIk != null) armIk.Weight = 0f;
            var right = animator != null ? animator.GetComponent<RightArmPlayIk>() : GetComponent<RightArmPlayIk>();
            if (right != null) right.Weight = 0f;
        }

        void LateUpdate()
        {
            // After the arm IK (660): keep the owned hand socket on the solved hand, and hold the reach target
            // on the deck for the next solve. A designer-assigned socket is left where they put it.
            if (_holdReach) PlaceReachTarget();
            if (_handSocketOwned) PoseHandSocket();
            if (closeHand && !_usedTrigger && Time.unscaledTime < _closeUntil)
                CurlLeftHand();
        }

        IEnumerator DrawCo()
        {
            try
            {
                var card = CreateCard();
                if (card == null) yield break;

                if (armIk.Weight <= 0.01f) armIk.RememberHandFrame();
                SeatOnDeck(card);

                _holdReach = true;
                PlaceReachTarget();
                var reach = BlendWeight(armIk.Weight, 1f, reachSeconds);
                while (reach.MoveNext()) yield return reach.Current;
                var fly = FlyCard(card);
                while (fly.MoveNext()) yield return fly.Current;
                _holdReach = false;
                var back = BlendWeight(armIk.Weight, 0f, returnSeconds);
                while (back.MoveNext()) yield return back.Current;

                var play = GetComponent<CardPlaySet>();
                if (play == null) play = gameObject.AddComponent<CardPlaySet>();
                yield return StartCoroutine(play.Play(card));
            }
            finally
            {
                _holdReach = false;
                _running = false;
                if (armIk != null) armIk.Weight = 0f;
                var right = animator != null ? animator.GetComponent<RightArmPlayIk>() : null;
                if (right != null) right.Weight = 0f;
            }
        }

        IEnumerator BlendWeight(float from, float to, float seconds)
        {
            var dur = Mathf.Max(0.05f, seconds);
            var t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / dur;
                if (_holdReach) PlaceReachTarget();
                armIk.Weight = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
                yield return null;
            }
            armIk.Weight = to;
        }

        /// <summary>
        /// Short curve from the deck socket into the hand socket.
        /// When the project defines DOTWEEN, DOTween drives the same 0.4–0.6 s curve.
        /// This checkout has no DOTween plugin, so the curve runs in the coroutine (same arc, same parent check).
        /// </summary>
        IEnumerator FlyCard(Transform card)
        {
            PlaceDeckSocket();
            var worldScale = card.lossyScale;
            card.SetParent(null, true);
            card.SetPositionAndRotation(deckZoneSocket.position, deckZoneSocket.rotation);
            KeepWorldScale(card, worldScale);
            var from = card.position;
            var fromRot = card.rotation;
            var dur = Mathf.Clamp(flightSeconds, 0.4f, 0.6f);
            _parked = false;

#if DOTWEEN
            var cursor = 0f;
            var tween = DOTween.To(() => cursor, v =>
                {
                    cursor = v;
                    PoseCard(card, from, fromRot, v);
                }, 1f, dur)
                .SetEase(Ease.InOutQuad)
                .SetUpdate(true);
            while (!_parked && tween != null && tween.IsActive())
                yield return null;
            if (!_parked) ParkCard(card);
            if (tween != null && tween.IsActive()) tween.Kill(false);
#else
            var t = 0f;
            while (t < 1f && !_parked)
            {
                t += Time.unscaledDeltaTime / dur;
                if (_holdReach) PlaceReachTarget();
                PoseCard(card, from, fromRot, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
                yield return null;
            }
            if (!_parked) ParkCard(card);
#endif
        }

        void PoseCard(Transform card, Vector3 from, Quaternion fromRot, float e)
        {
            if (_parked || card == null || handSocket == null) return;
            e = Mathf.Clamp01(e);
            var to = handSocket.position;
            var toRot = handSocket.rotation;
            var mid = Vector3.Lerp(from, to, 0.5f) + Vector3.up * arcHeight;
            var pos = Quad(from, mid, to, e);
            card.SetPositionAndRotation(pos, Quaternion.Slerp(fromRot, toRot, e));
            if (e >= 0.999f || (e > 0.55f && (pos - to).sqrMagnitude <= parentDistance * parentDistance))
                ParkCard(card);
        }

        void ParkCard(Transform card)
        {
            if (_parked || card == null || handSocket == null) return;
            _parked = true;
            var worldScale = card.lossyScale;
            card.SetParent(handSocket, true);
            card.localPosition = Vector3.zero;
            card.localRotation = Quaternion.identity;
            KeepWorldScale(card, worldScale);
            if (closeHand) BeginHandClose();
        }

        void BeginHandClose()
        {
            _closeUntil = Time.unscaledTime + 0.22f;
            _usedTrigger = false;
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(handCloseTrigger))
                return;
            var ps = animator.parameters;
            for (var i = 0; i < ps.Length; i++)
            {
                if (ps[i].type != AnimatorControllerParameterType.Trigger || ps[i].name != handCloseTrigger)
                    continue;
                animator.SetTrigger(handCloseTrigger);
                _usedTrigger = true;
                return;
            }
        }

        void CurlLeftHand()
        {
            if (animator == null || !animator.isHuman || _leftHand == null) return;
            var mid = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            if (mid == null) return;
            var fingers = mid.position - _leftHand.position;
            if (fingers.sqrMagnitude < 1e-8f) return;
            var back = handSocket != null ? handSocket.up : animator.transform.up;
            var frame = Quaternion.LookRotation(back.sqrMagnitude > 1e-8f ? back.normalized : Vector3.up, fingers.normalized);
            var axis = Vector3.Cross(frame * Vector3.up, frame * Vector3.back);
            if (axis.sqrMagnitude < 1e-8f) return;
            axis.Normalize();
            for (var i = 0; i < CurlBones.Length; i++)
            {
                var bone = animator.GetBoneTransform(CurlBones[i]);
                if (bone == null) continue;
                bone.localRotation *= Quaternion.AngleAxis(28f, bone.InverseTransformDirection(axis));
            }
        }

        bool EnsureReady()
        {
            if (animator == null)
                animator = GetComponent<Animator>() ?? GetComponentInParent<Animator>() ?? GetComponentInChildren<Animator>(true);
            if (animator == null) return false;

            if (disk == null)
                disk = GetComponent<ArDuelDiskRig>() ?? GetComponentInChildren<ArDuelDiskRig>(true) ?? GetComponentInParent<ArDuelDiskRig>();
            if (disk == null)
            {
                var worn = GetComponent<NpcDuelDisk>() ?? GetComponentInChildren<NpcDuelDisk>(true) ?? GetComponentInParent<NpcDuelDisk>();
                if (worn != null && worn.DiskTransform != null)
                    disk = worn.DiskTransform.GetComponent<ArDuelDiskRig>();
            }

            if (animator.isHuman)
                _leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);

            if (deckZoneSocket == null)
                deckZoneSocket = ResolveDeckSocket();
            if (handSocket == null)
                handSocket = ResolveHandSocket();

            if (armIk == null)
                armIk = GetComponent<LeftArmDrawIk>() ?? animator.GetComponent<LeftArmDrawIk>();
            if (armIk == null)
                armIk = LeftArmDrawIk.Setup(animator, ikTarget);
            if (armIk == null || deckZoneSocket == null || handSocket == null) return false;
            ikTarget = armIk.Target;
            return ikTarget != null;
        }

        Transform ResolveDeckSocket()
        {
            var zone = disk != null ? disk.MainDeckZone : null;
            var found = zone != null ? zone.Find("DeckZoneSocket") : null;
            if (found == null) found = FindDeep(transform, "DeckZoneSocket");
            if (found != null)
            {
                _deckSocketOwned = zone != null && found.IsChildOf(zone);
                return found;
            }
            if (zone == null) return null;
            var go = new GameObject("DeckZoneSocket");
            var socket = go.transform;
            socket.SetParent(zone, false);
            socket.localPosition = new Vector3(0f, 0.012f, 0f);
            socket.localRotation = Quaternion.identity;
            socket.localScale = Vector3.one;
            _deckSocketOwned = true;
            return socket;
        }

        Transform ResolveHandSocket()
        {
            var found = _leftHand != null ? _leftHand.Find("HandSocket") : null;
            if (found == null) found = FindDeep(transform, "HandSocket");
            if (found != null) return found;

            var go = new GameObject("HandSocket");
            var socket = go.transform;
            // Metre-space parent. The hand bone's lossy scale shears anything parented to it.
            socket.SetParent(animator.transform, false);
            socket.localScale = Vector3.one;
            _handSocketOwned = true;
            handSocket = socket;
            PoseHandSocket();
            return socket;
        }

        void PlaceDeckSocket()
        {
            if (!_deckSocketOwned || deckZoneSocket == null || disk == null) return;
            if (!disk.TryGetDrawOriginWorldPose(out var pos, out var rot, out _)) return;
            deckZoneSocket.SetPositionAndRotation(pos, rot);
        }

        void PlaceReachTarget()
        {
            if (deckZoneSocket == null || ikTarget == null) return;
            PlaceDeckSocket();
            var up = deckZoneSocket.up;
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
            ikTarget.position = deckZoneSocket.position + up * reachClearance;
            if (armIk == null) return;
            armIk.PlaceHint();
            var fingers = Vector3.ProjectOnPlane(deckZoneSocket.forward, up);
            if (fingers.sqrMagnitude < 1e-6f)
                fingers = Vector3.ProjectOnPlane(animator != null ? animator.transform.forward : Vector3.forward, up);
            if (fingers.sqrMagnitude < 1e-6f) fingers = Vector3.forward;
            var canon = Quaternion.LookRotation(up.normalized, fingers.normalized);
            armIk.SetTipAim(armIk.TipRotationFor(canon));
        }

        void PoseHandSocket()
        {
            if (handSocket == null || _leftHand == null || animator == null) return;
            var mid = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            var index = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            var little = animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            var fingers = mid != null ? mid.position - _leftHand.position : animator.transform.forward;
            if (fingers.sqrMagnitude < 1e-8f) fingers = animator.transform.forward;
            fingers.Normalize();
            var thumbSide = (index != null && little != null) ? index.position - little.position : animator.transform.right;
            if (thumbSide.sqrMagnitude < 1e-8f) thumbSide = animator.transform.right;
            var back = Vector3.Cross(fingers, thumbSide.normalized);
            if (back.sqrMagnitude < 1e-8f) back = animator.transform.up;
            back.Normalize();
            handSocket.SetPositionAndRotation(_leftHand.position + fingers * 0.045f - back * 0.012f, Quaternion.LookRotation(fingers, back));
        }

        void SeatOnDeck(Transform card)
        {
            PlaceDeckSocket();
            var worldScale = card.lossyScale;
            card.SetParent(deckZoneSocket, false);
            card.localPosition = Vector3.zero;
            card.localRotation = Quaternion.identity;
            KeepWorldScale(card, worldScale);
        }

        Transform CreateCard()
        {
            if (cardPile != null && cardPile.childCount > 0)
                return cardPile.GetChild(cardPile.childCount - 1);

            if (cardPrefab != null)
            {
                var inst = Instantiate(cardPrefab);
                inst.name = "DrawCard";
                return inst.transform;
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "DrawCard";
            go.transform.localScale = new Vector3(ArDeckWellCards.Width, 0.0035f, ArDeckWellCards.Length);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            if (animator != null) go.layer = animator.gameObject.layer;
            return go.transform;
        }

        static void KeepWorldScale(Transform card, Vector3 worldScale)
        {
            var parent = card.parent;
            if (parent == null)
            {
                card.localScale = worldScale;
                return;
            }
            var s = parent.lossyScale;
            card.localScale = new Vector3(
                worldScale.x / Mathf.Max(1e-5f, s.x),
                worldScale.y / Mathf.Max(1e-5f, s.y),
                worldScale.z / Mathf.Max(1e-5f, s.z));
        }

        static Vector3 Quad(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            var u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        static Transform FindDeep(Transform root, string childName)
        {
            if (root == null) return null;
            if (root.name == childName) return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var hit = FindDeep(root.GetChild(i), childName);
                if (hit != null) return hit;
            }
            return null;
        }

        void OnDrawGizmosSelected()
        {
            if (deckZoneSocket != null)
            {
                Gizmos.color = new Color(0.35f, 0.75f, 1f);
                Gizmos.DrawWireSphere(deckZoneSocket.position, 0.015f);
            }
            if (handSocket != null)
            {
                Gizmos.color = new Color(0.4f, 1f, 0.55f);
                Gizmos.DrawWireSphere(handSocket.position, 0.015f);
            }
            if (ikTarget != null)
            {
                Gizmos.color = new Color(1f, 0.78f, 0.25f);
                Gizmos.DrawWireSphere(ikTarget.position, 0.012f);
            }
        }
    }
}
