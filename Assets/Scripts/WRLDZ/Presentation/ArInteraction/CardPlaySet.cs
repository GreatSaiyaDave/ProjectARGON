using System.Collections;
using UnityEngine;

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// Battle City take-and-play, after the card is already in the left hand.
    /// The left arm offers the card (the disk stays on that forearm). The right arm coils,
    /// meets the card, grips it, carries it forward, sets it down, and both arms return.
    /// The card is parented to a hand socket the whole time it is held, so it cannot float.
    /// Sockets stay in metre space, never on the forearm bone.
    /// </summary>
    [DefaultExecutionOrder(675)]
    [DisallowMultipleComponent]
    public sealed class CardPlaySet : MonoBehaviour
    {
        public enum Id
        {
            Offer,
            Coil,
            Take,
            Grip,
            Carry,
            Set,
            Return,
        }

        public readonly struct Beat
        {
            public readonly Id Id;
            public readonly float Seconds;
            public Beat(Id id, float seconds)
            {
                Id = id;
                Seconds = seconds;
            }
        }

        /// <summary>One play: offer, take from the left hand, carry, set down, return.</summary>
        public static readonly Beat[] BattleCityTakeAndPlay =
        {
            new Beat(Id.Offer, 0.34f),
            new Beat(Id.Coil, 0.16f),
            new Beat(Id.Take, 0.42f),
            new Beat(Id.Grip, 0.12f),
            new Beat(Id.Carry, 0.48f),
            new Beat(Id.Set, 0.14f),
            new Beat(Id.Return, 0.34f),
        };

        /// <summary>
        /// Right-wrist path for a draw, called by <see cref="NpcCardHand"/>.
        /// 0–0.38 the hand stays by the shoulder (the shoulder swings).
        /// 0.38–0.72 the elbow opens and the forearm comes over the well.
        /// 0.72–1 the wrist drops onto the top of the deck.
        /// <paramref name="pronate"/> is 0 at the shoulder and 1 when the pads are flat.
        /// </summary>
        public static Vector3 DrawReach(float u, Vector3 atShoulder, Vector3 overWell, Vector3 onDeck, out float pronate)
        {
            u = Mathf.Clamp01(u);
            if (u < 0.38f)
            {
                var e = Mathf.SmoothStep(0f, 1f, u / 0.38f);
                pronate = e * 0.15f;
                return Vector3.Lerp(atShoulder, overWell, e * 0.22f);
            }

            if (u < 0.72f)
            {
                var e = Mathf.SmoothStep(0f, 1f, (u - 0.38f) / 0.34f);
                pronate = 0.15f + e * 0.25f;
                var from = Vector3.Lerp(atShoulder, overWell, 0.22f);
                return Vector3.Lerp(from, overWell, e);
            }

            var w = Mathf.SmoothStep(0f, 1f, (u - 0.72f) / 0.28f);
            pronate = 0.40f + w * 0.60f;
            return Vector3.Lerp(overWell, onDeck, w);
        }

        static readonly HumanBodyBones[] CurlBones =
        {
            HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate,
            HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate,
            HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate,
            HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate,
            HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate,
        };

        Animator _animator;
        LeftArmDrawIk _left;
        RightArmPlayIk _right;
        Transform _rightSocket;
        Transform _playSocket;
        Transform _card;
        Vector3 _offerLocal;
        Vector3 _playLocal;
        Vector3 _gripLocalPos;
        Quaternion _gripLocalRot;
        Quaternion[] _curlBase;
        bool _haveOffer;
        bool _havePlay;
        bool _watchGrip;
        bool _gripped;
        bool _released;
        bool _curling;
        float _gripSettle;

        /// <summary>Run <see cref="BattleCityTakeAndPlay"/> on <paramref name="card"/>.</summary>
        public IEnumerator Play(Transform card)
        {
            if (!Ensure(card)) yield break;
            _card = card;
            var gripPos = card.position;
            var carryFrom = card.position;
            var beats = BattleCityTakeAndPlay;
            for (var b = 0; b < beats.Length; b++)
            {
                var beat = beats[b];
                var dur = Mathf.Max(0.05f, beat.Seconds);
                var t = 0f;
                var captured = false;
                while (t < 1f)
                {
                    t += Time.unscaledDeltaTime / dur;
                    var u = Mathf.Clamp01(t);
                    if (beat.Id == Id.Carry && !captured)
                    {
                        gripPos = _card != null ? _card.position : gripPos;
                        carryFrom = _right.Target != null ? _right.Target.position : gripPos;
                        captured = true;
                    }
                    Step(beat.Id, u, gripPos, carryFrom);
                    yield return null;
                }
                Step(beat.Id, 1f, gripPos, carryFrom);
            }
            ReleaseCard();
            if (_left != null) _left.Weight = 0f;
            if (_right != null) _right.Weight = 0f;
            EndCurl();
            _card = null;
            _watchGrip = false;
        }

        void LateUpdate()
        {
            if (_right == null || _right.Tip == null || _rightSocket == null) return;
            PoseRightSocket();
            if (_watchGrip && !_gripped) TryGrip(0.055f);
            if (_gripped && !_released && _card != null && _gripSettle < 1f)
            {
                _gripSettle = Mathf.MoveTowards(_gripSettle, 1f, Time.unscaledDeltaTime / 0.12f);
                var e = Heavy(_gripSettle);
                _card.localPosition = Vector3.Lerp(_gripLocalPos, Vector3.zero, e);
                _card.localRotation = Quaternion.Slerp(_gripLocalRot, Quaternion.identity, e);
            }
            if (_curling) ApplyCurl();
        }

        bool Ensure(Transform card)
        {
            if (card == null) return false;
            _animator = GetComponent<Animator>() ?? GetComponentInParent<Animator>();
            if (_animator == null || !_animator.isHuman) return false;
            _left = GetComponent<LeftArmDrawIk>() ?? _animator.GetComponent<LeftArmDrawIk>();
            if (_left == null) _left = LeftArmDrawIk.Setup(_animator);
            _right = GetComponent<RightArmPlayIk>() ?? _animator.GetComponent<RightArmPlayIk>();
            if (_right == null) _right = RightArmPlayIk.Setup(_animator);
            if (_left == null || _right == null || !_right.IsReady) return false;
            _rightSocket = EnsureSocket("RightHandSocket");
            _playSocket = EnsureSocket("PlaySocket");
            _haveOffer = false;
            _havePlay = false;
            _released = false;
            _gripped = false;
            _watchGrip = false;
            _curling = false;
            _gripSettle = 1f;
            return _rightSocket != null && _playSocket != null;
        }

        void Step(Id id, float u, Vector3 gripPos, Vector3 carryFrom)
        {
            if (_animator == null || _left == null || _right == null) return;
            var body = _animator.transform;
            var heavy = Heavy(u);
            switch (id)
            {
                case Id.Offer:
                    _left.Weight = heavy;
                    _right.Weight = 0f;
                    AimLeft(OfferPoint(body));
                    break;
                case Id.Coil:
                    _left.Weight = 1f;
                    _right.Weight = Mathf.Lerp(0f, 0.45f, heavy);
                    AimLeft(OfferPoint(body));
                    AimRight(CoilPoint(body));
                    break;
                case Id.Take:
                    _left.Weight = 1f;
                    _right.Weight = Mathf.Lerp(0.45f, 1f, heavy);
                    AimLeft(OfferPoint(body));
                    AimRight(Vector3.Lerp(CoilPoint(body), CardPoint(), heavy));
                    _watchGrip = true;
                    break;
                case Id.Grip:
                    _left.Weight = 1f;
                    _right.Weight = 1f;
                    AimLeft(OfferPoint(body));
                    AimRight(CardPoint());
                    _watchGrip = true;
                    if (!_gripped && u > 0.55f) TryGrip(0.09f);
                    break;
                case Id.Carry:
                    if (!_gripped) TryGrip(0.12f);
                    _left.Weight = 1f - heavy;
                    _right.Weight = 1f;
                    AimRight(Vector3.Lerp(carryFrom, PlayPoint(body, gripPos), Commit(u)));
                    _left.PlaceHint();
                    break;
                case Id.Set:
                    _left.Weight = 0f;
                    _right.Weight = 1f;
                    AimRight(PlayPoint(body, gripPos));
                    if (u > 0.6f) ReleaseCard();
                    break;
                case Id.Return:
                    _left.Weight = 0f;
                    _right.Weight = 1f - heavy;
                    ReleaseCard();
                    break;
            }
        }

        Vector3 OfferPoint(Transform body)
        {
            if (!_haveOffer && _left != null && _left.Tip != null)
            {
                var hand = _left.Tip.position;
                var world = hand + body.TransformDirection(new Vector3(0.12f, 0.10f, 0.14f));
                _offerLocal = body.InverseTransformPoint(world);
                _haveOffer = true;
            }
            return body.TransformPoint(_offerLocal);
        }

        Vector3 CoilPoint(Transform body)
        {
            var shoulder = _right.Root != null ? _right.Root.position : body.position;
            var card = CardPoint();
            return Vector3.Lerp(shoulder, card, 0.38f) + body.TransformDirection(new Vector3(0.18f, 0.02f, -0.04f));
        }

        Vector3 CardPoint() => _card != null ? _card.position : _right.Tip != null ? _right.Tip.position : transform.position;

        Vector3 PlayPoint(Transform body, Vector3 gripPos)
        {
            if (!_havePlay)
            {
                var world = gripPos + body.TransformDirection(new Vector3(0.05f, -0.04f, 0.30f));
                _playLocal = body.InverseTransformPoint(world);
                _havePlay = true;
            }
            return body.TransformPoint(_playLocal);
        }

        void AimLeft(Vector3 world)
        {
            if (_left.Target == null) return;
            _left.Target.position = world;
            var body = _animator.transform;
            var back = body.up.sqrMagnitude > 1e-6f ? body.up.normalized : Vector3.up;
            var fingers = Vector3.ProjectOnPlane(body.forward, back);
            if (fingers.sqrMagnitude < 1e-6f) fingers = Vector3.forward;
            _left.SetTipAim(_left.TipRotationFor(Quaternion.LookRotation(back, fingers.normalized)));
            _left.PlaceHint();
        }

        void AimRight(Vector3 world)
        {
            if (_right.Target == null) return;
            _right.Target.position = world;
            var body = _animator.transform;
            var shoulder = _right.Root != null ? _right.Root.position : body.position;
            var back = shoulder - world;
            if (back.sqrMagnitude < 1e-6f) back = body.up;
            back.Normalize();
            var fingers = Vector3.ProjectOnPlane(body.forward, back);
            if (fingers.sqrMagnitude < 1e-6f) fingers = Vector3.ProjectOnPlane(Vector3.up, back);
            if (fingers.sqrMagnitude < 1e-6f) fingers = Vector3.forward;
            _right.SetTipAim(_right.TipRotationFor(Quaternion.LookRotation(back, fingers.normalized)));
            _right.PlaceHint();
        }

        void PoseRightSocket()
        {
            var hand = _right.Tip;
            var mid = _animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var index = _animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var little = _animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            var fingers = mid != null ? mid.position - hand.position : _animator.transform.forward;
            if (fingers.sqrMagnitude < 1e-8f) fingers = _animator.transform.forward;
            fingers.Normalize();
            var thumbSide = (index != null && little != null) ? index.position - little.position : _animator.transform.right;
            if (thumbSide.sqrMagnitude < 1e-8f) thumbSide = _animator.transform.right;
            var back = Vector3.Cross(fingers, thumbSide.normalized);
            if (back.sqrMagnitude < 1e-8f) back = _animator.transform.up;
            back.Normalize();
            _rightSocket.SetPositionAndRotation(hand.position + fingers * 0.04f - back * 0.015f, Quaternion.LookRotation(fingers, back));
        }

        void TryGrip(float metres)
        {
            if (_gripped || _released || _card == null || _rightSocket == null) return;
            if ((_rightSocket.position - _card.position).sqrMagnitude > metres * metres) return;
            var worldScale = _card.lossyScale;
            _card.SetParent(_rightSocket, true);
            KeepWorldScale(_card, worldScale);
            _gripLocalPos = _card.localPosition;
            _gripLocalRot = _card.localRotation;
            _gripSettle = 0f;
            _gripped = true;
            _watchGrip = false;
            BeginCurl();
        }

        void ReleaseCard()
        {
            if (_released || !_gripped || _card == null || _playSocket == null || _animator == null) return;
            _released = true;
            _curling = false;
            var worldScale = _card.lossyScale;
            var pos = _card.position;
            var upright = Quaternion.LookRotation(_animator.transform.forward, Vector3.up);
            _playSocket.SetPositionAndRotation(pos, Quaternion.Slerp(_card.rotation, upright, 0.65f));
            _card.SetParent(_playSocket, true);
            _card.localPosition = Vector3.zero;
            _card.localRotation = Quaternion.identity;
            KeepWorldScale(_card, worldScale);
            EndCurl();
        }

        Transform EnsureSocket(string socketName)
        {
            var found = _animator.transform.Find(socketName);
            if (found == null)
            {
                var go = new GameObject(socketName);
                found = go.transform;
                found.SetParent(_animator.transform, false);
            }
            found.localScale = Vector3.one;
            return found;
        }

        void BeginCurl()
        {
            _curlBase = new Quaternion[CurlBones.Length];
            for (var i = 0; i < CurlBones.Length; i++)
            {
                var bone = _animator.GetBoneTransform(CurlBones[i]);
                _curlBase[i] = bone != null ? bone.localRotation : Quaternion.identity;
            }
            _curling = true;
        }

        void ApplyCurl()
        {
            if (_animator == null || _curlBase == null || _right == null || _right.Tip == null) return;
            var mid = _animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            if (mid == null) return;
            var fingers = mid.position - _right.Tip.position;
            if (fingers.sqrMagnitude < 1e-8f) return;
            var back = _animator.transform.up;
            var frame = Quaternion.LookRotation(back.sqrMagnitude > 1e-8f ? back.normalized : Vector3.up, fingers.normalized);
            var axis = Vector3.Cross(frame * Vector3.up, frame * Vector3.back);
            if (axis.sqrMagnitude < 1e-8f) return;
            axis.Normalize();
            for (var i = 0; i < CurlBones.Length; i++)
            {
                var bone = _animator.GetBoneTransform(CurlBones[i]);
                if (bone == null) continue;
                bone.localRotation = _curlBase[i] * Quaternion.AngleAxis(22f, bone.InverseTransformDirection(axis));
            }
        }

        void EndCurl()
        {
            if (!_curling || _animator == null || _curlBase == null) return;
            for (var i = 0; i < CurlBones.Length; i++)
            {
                var bone = _animator.GetBoneTransform(CurlBones[i]);
                if (bone != null) bone.localRotation = _curlBase[i];
            }
            _curling = false;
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
                worldScale.x / Mathf.Max(1e-5f, Mathf.Abs(s.x)),
                worldScale.y / Mathf.Max(1e-5f, Mathf.Abs(s.y)),
                worldScale.z / Mathf.Max(1e-5f, Mathf.Abs(s.z)));
        }

        static float Heavy(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static float Commit(float t)
        {
            var s = Heavy(t);
            return s * s * (3f - 2f * s);
        }
    }
}
