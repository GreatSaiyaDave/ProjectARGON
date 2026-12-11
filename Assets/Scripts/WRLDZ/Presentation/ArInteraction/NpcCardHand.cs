using System;
using System.Collections.Generic;
using UnityEngine;
using WRLDZ.Presentation;

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// The NPC duelist's right hand takes a card from the fan in the left hand, holds it between
    /// the index and middle fingers, and sets it down. The card is parented to that pinch, so it
    /// moves because the hand moved — not because a hidden spirit hand slid it along a separate path.
    ///
    /// The player's spirit hand is never this. The disk deploy is never this: <see cref="YieldToDeploy"/>
    /// lets the card go without writing a bone, so the deploy performance is unchanged.
    /// </summary>
    public sealed class NpcCardHand : MonoBehaviour
    {
        public enum Kind { Draw, Place, Reveal }

        /// <summary>Fingertips sit this far off the card's back face (m). Inside the mesh is a miss.</summary>
        public const float FaceClearM = 0.002f;

        public bool AcceptsCards => _ready && _duelist != null && !_duelist.IsReferobotSeat;
        public bool Busy => _job != null || _queue.Count > 0 || Time.unscaledTime < _holdUntil;
        /// <summary>No card is in the fingers and none is waiting. A hold (arm beats waiting) does not count.</summary>
        public bool HandsFree => _job == null && _queue.Count == 0;
        public bool Holding => _job != null && _job.Grabbed;
        public ArFloatingCard Held => Holding ? _job.Card : null;
        /// <summary>The job in hand is a draw (off the deck into the fan).</summary>
        public bool Drawing => _job != null && _job.Kind == Kind.Draw;

        /// <summary>
        /// How strongly the left arm / disk should present with this draw (0..1). Peaks through press and slide,
        /// eases out as the card joins the left-hand fan — so the body and disk move with the right-hand pull.
        /// </summary>
        public float DrawDiskCouple
        {
            get
            {
                if (_job == null || _job.Kind != Kind.Draw) return 0f;
                var pressEnd = CarryStart(_job);
                var reach = ReachLen(_job);
                if (_job.T < reach)
                    return Mathf.SmoothStep(0f, 1f, _job.T / Mathf.Max(0.05f, reach)) * 0.65f;
                if (_job.T < pressEnd + SlideLen(_job) + LiftLen(_job) * 0.55f) return 1f;
                var joinStart = pressEnd + SlideLen(_job) + LiftLen(_job);
                if (_job.T < joinStart) return 1f;
                return 1f - Mathf.SmoothStep(0f, 1f, (_job.T - joinStart) / Mathf.Max(0.05f, JoinLen(_job)));
            }
        }

        /// <summary>Opponent volume with a live body carrier. The player's volume must not take this branch.</summary>
        public static bool RouteToBody(bool opponent, NpcCardHand carrier) =>
            opponent && carrier != null && carrier.AcceptsCards;

        ArOpponentDuelist _duelist;
        Transform _hand, _shoulder, _index, _indexParent, _middle, _middleParent, _middleProx, _indexProx, _littleProx;
        Transform _pinch;
        Vector3 _pinchInCanon = new(0f, 0.08f, 0f);
        // the pinch as the fingers last had it (hand frame), with the job's present curl on them
        Vector3 _pinchLive;
        bool _pinchLiveOk;
        // the wrist the last frame's slot push aimed at (world)
        Vector3 _pushWrist;
        bool _pushWristOk;
        bool _ready;
        float _holdUntil = -1f;
        Job _job;
        readonly Queue<Job> _queue = new();

        sealed class Job
        {
            public Kind Kind;
            public ArFloatingCard Card;
            public ArDiskZone Zone;
            public ArZoneOrientation Orient;
            public Func<bool> AtContact;
            public Action<bool> Done;
            public string Then;
            public float T;
            public bool Grabbed;
            public bool Dispensed;
            public bool ContactFired;
            public Vector3 GrabScale;
            public Vector3 FromPinch;
            public bool HasFrom;
            public bool FaceUpKnown, FaceUp;   // a place whose card lands face up is laid palm-down from above
            // a face-down set into a disk slot: carried to the slot's mouth and pushed home in the fingers (SlotPose)
            public bool SlotPush;
            // where a card off the fan lay, kept from the last frame before the grab (after it, the card is in the fingers)
            public Vector3 SrcP, SrcS;
            public Quaternion SrcR = Quaternion.identity;
            public bool HasSrc;
            public KeptWay CarryWay;
            // draw waypoints locked at grab so the press / slide / look do not chase a moving deck or fan
            public Vector3 SlidePinch, LookPinch;
            public Quaternion LookCanon = Quaternion.identity;
            public bool HasDrawWay;
            /// <summary>1 is a single card. Kept at 1 for a chain: each card is its own top-slide.</summary>
            public int Gather = 1;
            public List<ArFloatingCard> Packet;
            /// <summary>One of several cards. Same top-slide as a single draw, then straight into the left hand, then the next reach.</summary>
            public bool Chain;
        }

        /// <summary>
        /// A slerp that keeps the way round it started on. <see cref="Quaternion.Slerp"/> takes the short way, so between
        /// two hands about 180° apart it swaps ways when either moves a degree, and the hand spins most of a turn in one
        /// frame (edit-mode probe 2026-11-08: the reach from the ready hand to the deck or the fan is 160-180°, a draw's
        /// carry 175-179°).
        /// </summary>
        public struct KeptWay
        {
            Quaternion _a, _b;
            bool _on;

            public void Reset() => _on = false;

            /// <param name="facing">Zero: the short way as the blend starts. Otherwise, for two hands over ~150° apart, the
            /// way whose halfway hand points its fingers (+Y) furthest along <paramref name="facing"/>: out in front of the
            /// body, not back into it.</param>
            public Quaternion Slerp(Quaternion a, Quaternion b, float t, Vector3 facing)
            {
                if (_on)
                {
                    a = Near(a, _a);
                    b = Near(b, _b);
                }
                else
                {
                    b = Near(b, a);
                    if (facing.sqrMagnitude > 1e-6f && Quaternion.Dot(a, b) < 0.26f)
                    {
                        var other = Neg(b);
                        if (Vector3.Dot(Raw(a, other, 0.5f) * Vector3.up, facing) > Vector3.Dot(Raw(a, b, 0.5f) * Vector3.up, facing))
                            b = other;
                    }
                    _on = true;
                }
                _a = a;
                _b = b;
                return Raw(a, b, Mathf.Clamp01(t));
            }

            static Quaternion Neg(Quaternion q) => new(-q.x, -q.y, -q.z, -q.w);
            static Quaternion Near(Quaternion q, Quaternion to) => Quaternion.Dot(q, to) < 0f ? Neg(q) : q;

            /// <summary>Slerp from <paramref name="a"/> to <paramref name="b"/> as given, without turning to the short way.</summary>
            static Quaternion Raw(Quaternion a, Quaternion b, float t)
            {
                var d = Quaternion.Dot(a, b);
                if (d > 0.9995f || d < -0.9995f) return Quaternion.Slerp(a, b, t);
                var th = Mathf.Acos(d);
                var sn = Mathf.Sin(th);
                var wa = Mathf.Sin((1f - t) * th) / sn;
                var wb = Mathf.Sin(t * th) / sn;
                return new Quaternion(wa * a.x + wb * b.x, wa * a.y + wb * b.y, wa * a.z + wb * b.z, wa * a.w + wb * b.w).normalized;
            }
        }

        public void Bind(ArOpponentDuelist duelist)
        {
            _duelist = duelist;
            var anim = duelist != null ? duelist.GetComponentInChildren<Animator>() : null;
            if (anim == null || !anim.isHuman)
            {
                _ready = false;
                return;
            }

            Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
            _hand = B(HumanBodyBones.RightHand);
            _shoulder = B(HumanBodyBones.RightUpperArm);
            _index = B(HumanBodyBones.RightIndexDistal);
            _indexParent = B(HumanBodyBones.RightIndexIntermediate);
            _middle = B(HumanBodyBones.RightMiddleDistal);
            _middleParent = B(HumanBodyBones.RightMiddleIntermediate);
            _middleProx = B(HumanBodyBones.RightMiddleProximal);
            _indexProx = B(HumanBodyBones.RightIndexProximal);
            _littleProx = B(HumanBodyBones.RightLittleProximal);
            _ready = _hand != null && _index != null && _middle != null;
            if (!_ready) return;

            if (_pinch == null)
            {
                var go = new GameObject("NpcCardPinch");
                go.transform.SetParent(transform, false);
                _pinch = go.transform;
            }

            _pinch.localScale = Vector3.one;
            MeasurePinch();
        }

        /// <summary>A card play is about to start. Arm beats wait so they do not pull the hand off it.</summary>
        public void HoldForIncoming() => _holdUntil = Mathf.Max(_holdUntil, Time.unscaledTime + 0.45f);

        public bool TryDraw(ArFloatingCard card)
        {
            if (!AcceptsCards || card == null) return false;
            var deck = _duelist.Disk;
            if (deck == null || !deck.TryGetDrawOriginWorldPose(out var origin, out var originR, out _)) return false;
            card.BeginHandDraw();
            deck.ReserveDraw();
            var queued = MeasureDrawWell(origin, originR, Vector3.forward, origin, false, 1f);
            var pressPinch = queued.Press;
            var slideDir = queued.SlideDir;
            var deckUp = queued.DeckUp;
            var slideEnd = queued.SlideEnd;
            Debug.Log(
                $"[WRLDZ AR] {WRLDZ.Core.WrldzBuild.Stamp} path=NpcCardHand.DrawTopSlide " +
                $"start={origin:F3} press={pressPinch:F3} slideEnd={slideEnd:F3} " +
                $"slideDir={slideDir:F2} deckUp={deckUp:F2}");
            Enqueue(new Job { Kind = Kind.Draw, Card = card, Gather = 1 });
            return true;
        }

        /// <summary>
        /// Two or more cards. Each one is its own reach and its own top-of-deck slide,
        /// then it joins the left hand, and the right hand comes back for the next.
        /// Not one stacked grab.
        /// </summary>
        public bool TryDrawGather(List<ArFloatingCard> cards)
        {
            if (!AcceptsCards || cards == null || cards.Count < 2) return false;
            var deck = _duelist.Disk;
            if (deck == null || !deck.TryGetDrawOriginWorldPose(out _, out _, out _)) return false;
            var ready = new List<ArFloatingCard>(cards.Count);
            foreach (var c in cards)
                if (c != null) ready.Add(c);
            if (ready.Count < 2) return false;
            foreach (var c in ready)
            {
                c.BeginHandDraw();
                deck.ReserveDraw();
                Enqueue(new Job { Kind = Kind.Draw, Card = c, Gather = 1, Chain = true });
            }

            Debug.Log(
                $"[WRLDZ AR] {WRLDZ.Core.WrldzBuild.Stamp} path=NpcCardHand.DrawChain count={ready.Count} each=top-slide");
            return true;
        }

        /// <summary>
        /// How far the left arm is through shoulder, elbow, and wrist for the draw in hand.
        /// The duelist applies these in that order so the disk arm does not jump as one piece.
        /// </summary>
        public void DrawLimbPhase(out float shoulder, out float elbow, out float wrist)
        {
            shoulder = elbow = wrist = 0f;
            if (_job == null || _job.Kind != Kind.Draw) return;
            var reach = ReachLen(_job);
            if (_job.T < reach)
            {
                var u = _job.T / Mathf.Max(0.05f, reach);
                shoulder = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.38f));
                elbow = u < 0.38f ? 0f : Mathf.SmoothStep(0f, 1f, (u - 0.38f) / 0.34f);
                wrist = u < 0.72f ? 0f : Mathf.SmoothStep(0f, 1f, (u - 0.72f) / 0.28f);
                return;
            }

            var join = CarryStart(_job) + SlideLen(_job) + LiftLen(_job);
            if (_job.T < join)
            {
                shoulder = elbow = wrist = 1f;
                return;
            }

            var fade = 1f - Mathf.SmoothStep(0f, 1f, (_job.T - join) / Mathf.Max(0.05f, JoinLen(_job)));
            shoulder = elbow = wrist = fade;
        }

        public bool TryPlace(ArFloatingCard card, ArDiskZone zone, ArZoneOrientation orient, Func<bool> atContact)
        {
            if (!AcceptsCards || card == null || zone == null) return false;
            Take(card);
            var then = _duelist.TakePlaceThen(zone.transform);
            Enqueue(new Job
            {
                Kind = Kind.Place, Card = card, Zone = zone, Orient = orient, AtContact = atContact, Then = then,
                SlotPush = ArZoneLayout.IsSlotKind(zone.Kind) && orient == ArZoneOrientation.FaceDownSet
            });
            return true;
        }

        public bool TryReveal(ArFloatingCard card, ArDiskZone zone, Func<bool> atReveal, Action<bool> done)
        {
            if (!AcceptsCards || card == null) return false;
            Take(card);
            card.HeldByGesture = true;
            card.KeepFaceHidden = false;
            card.RefreshArtFace(showFace: true);
            Enqueue(new Job { Kind = Kind.Reveal, Card = card, Zone = zone, AtContact = atReveal, Done = done });
            return true;
        }

        /// <summary>Deploy owns the arm. Let the card go. Do not write a bone.</summary>
        public void YieldToDeploy()
        {
            _holdUntil = -1f;
            if (_job != null) Finish(_job, yielded: true);
            while (_queue.Count > 0) Finish(_queue.Dequeue(), yielded: true);
            _job = null;
        }

        /// <summary>
        /// Own the right hand this frame. <paramref name="canonRot"/> is the hand frame
        /// (+Y fingers, +Z out of the back). The caller turns that into the bone rotation.
        /// </summary>
        public bool TryDrive(float dt, float scale, Vector3 facing, Vector3 right,
            out Vector3 wrist, out Vector3 hint, out Quaternion canonRot, out float present)
        {
            wrist = default;
            hint = default;
            canonRot = Quaternion.identity;
            present = 0f;
            if (!AcceptsCards || _duelist.IsDeploying) return false;
            if (_job == null && _queue.Count > 0) _job = _queue.Dequeue();
            if (_job == null) return false;
            if (_job.Card == null)
            {
                Finish(_job, yielded: true);
                _job = null;
                return false;
            }

            var sc = Mathf.Max(0.05f, scale);
            Step(_job, Mathf.Clamp(dt, 0f, 0.05f), sc);
            if (_job == null) return false;

            var pinchTarget = PinchTarget(_job, sc, facing, out canonRot);
            present = Present(_job);
            // a push into a slot puts the card where the fingers are, to the millimetre: aimed with the pinch measured at bind,
            // the present curl had the pads 2.6 cm further into the palm and 1.6 cm back, so the card went into the plate
            // (edit-mode probe 2026-11-09, Yugi, S/T 4). The other jobs keep the bind measure.
            // a draw's pinch moves the pads off the bind measure. Aim with where they were last frame, or the card
            // sits on the open hand while the thumb closes past it. A place keeps the bind measure: feeding the
            // live pads back walked the set off the slot (probe 2026-11-08).
            var aimLive = _pinchLiveOk && (_job.SlotPush || _job.Kind == Kind.Draw);
            wrist = pinchTarget - canonRot * (aimLive ? _pinchLive : _pinchInCanon);
            _pushWrist = wrist;
            _pushWristOk = _job.SlotPush && _job.Grabbed;
            if (_job.Kind == Kind.Draw)
            {
                // Shoulder first (elbow tucked), then the elbow opens, then the wrist is on the well.
                // A hint below and behind the wrist (−facing) folded the forearm up from behind the deck.
                var onWell = _job.T < CarryStart(_job) + SlideLen(_job);
                var reach = ReachLen(_job);
                var reachU = _job.T < reach ? _job.T / Mathf.Max(0.05f, reach) : 1f;
                hint = RightArmPlayIk.DrawElbowHint(reachU, onWell, wrist, facing, right, sc);
            }
            else
            {
                // a take from the left fan crosses the body. A low elbow puts the forearm through the chest.
                var across = _hand != null
                    ? Mathf.Clamp01(-Vector3.Dot(pinchTarget - _hand.position, right) / Mathf.Max(0.08f, 0.22f * sc))
                    : 0f;
                hint = wrist + right * (0.28f * sc) + Vector3.up * ((-0.18f + 0.10f * across) * sc) - facing * (0.08f * sc);
            }
            return true;
        }

        /// <summary>
        /// The wrist the push of a set into a slot aimed at last frame, from the grab to the release: the body leans toward
        /// it when the straight arm falls short (<see cref="ArOpponentDuelist"/>).
        /// </summary>
        public bool SlotPushWrist(out Vector3 wrist)
        {
            wrist = _pushWrist;
            return _pushWristOk && _job != null && _job.SlotPush && _job.Grabbed;
        }

        /// <summary>After the arm is solved: the pinch sits on the real fingers, and a held card sits on it.</summary>
        public void FollowFingers()
        {
            if (_pinch == null || _hand == null) return;
            var padI = Pad(_index, _indexParent);
            var padM = Pad(_middle, _middleParent);
            var at = (padI + padM) * 0.5f;
            var canon = CanonWorld();
            var back = canon * Vector3.forward;
            var up = canon * Vector3.up;
            _pinch.SetPositionAndRotation(at, Quaternion.LookRotation(-back, up));
            _pinchLive = Quaternion.Inverse(canon) * (at - _hand.position);
            _pinchLiveOk = true;
            if (_job == null || !_job.Grabbed || _job.Card == null) return;
            // a pad place has handed the card to the disk: seating it back on the pinch would pull it out of the snap
            if (_job.ContactFired && _job.Kind == Kind.Place && !_job.SlotPush) return;
            if (_job.Card.transform.parent != _pinch) Seat(_job.Card.transform, _pinch, FaceClearM, InsetOf(_job));
            else KeepScale(_job);
            // a face-up card turns over in the fingers on its way down, so the palm comes onto its face from above
            // (DM S2E5 10:19.1 and S1E4 12:06.8: fingers on the card's face as it is laid on the zone)
            if (_job.Kind == Kind.Place && _job.FaceUpKnown && _job.FaceUp && _job.Card.transform.parent == _pinch)
                _job.Card.transform.localRotation = Quaternion.AngleAxis(180f * CarryU(_job), Vector3.up);
            if (_job.Kind == Kind.Draw) StackPacket(_job);
        }

        static float CarryU(Job job)
        {
            var start = CarryStart(job);
            var carry = HoldAt(job);
            var u = job.T < start ? 0f : Mathf.Clamp01((job.T - start) / Mathf.Max(0.05f, carry - start));
            return u * u * (3f - 2f * u);
        }

        /// <summary>
        /// When the fingers close on the card.
        /// Draw: at the start of the press so the floating card is under the pads for the whole hold (A_pads_draw),
        /// not after the press (old path hid the card until the lift began).
        /// Place/reveal: after the reach.
        /// </summary>
        static float GrabAt(Job job) =>
            job != null && job.Kind == Kind.Draw ? ReachLen(job) : ReachS;

        /// <summary>
        /// When the carry leaves the source pose. A chain draw uses a shorter press than a
        /// single dramatic draw, then the same top-slide.
        /// </summary>
        static float CarryStart(Job job) =>
            job != null && job.Kind == Kind.Draw
                ? ReachLen(job) + PressLen(job)
                : GrabAt(job) + GrabS;

        /// <summary>When the job's hold ends (release / fan seat / reveal fire), before pad settle or dissolve.</summary>
        static float HoldAt(Job job)
        {
            if (job == null) return ReachS;
            var start = CarryStart(job);
            if (job.Kind == Kind.Draw) return start + SlideLen(job) + LiftLen(job) + JoinLen(job);
            if (job.Kind == Kind.Reveal) return start + CarryPlaceS + ArFloatingHand.RevealHoldSeconds;
            if (job.SlotPush) return start + CarryPlaceS + PushSlotS;
            return start + CarryPlaceS;
        }

        void Enqueue(Job job)
        {
            if (job.Card != null && job.Card.Card != null)
                Debug.Log($"[WRLDZ AR] NPC hand takes {job.Card.Card.Name} ({job.Kind})");
            if (_job == null) _job = job;
            else _queue.Enqueue(job);
            _holdUntil = Mathf.Max(_holdUntil, Time.unscaledTime + 0.45f);
        }

        static void Take(ArFloatingCard card)
        {
            card.IsDragging = true;
            card.CancelMotion();
        }

        // phase lengths (s). Draw: A_pads_draw (S3E32 09:53.5, S2E44 11:00.8, S2E7 14:27.9).
        // Place: C_body (S3E32 06:41 / Kaiba 07:53) — raise hold 0.5–0.95 s then slap in ≤0.25 s, palm hover after.
        // Reach is long enough to read shoulder, then elbow, then wrist. A 0.45s reach dumped the hand onto the deck.
        const float ReachS = 0.78f, PressS = 0.70f, GrabS = 0.12f;
        // 1212/1216: plate slide + soft RH→LH; 1218: look hold a beat longer (S2E44 chest/face)
        const float SlideS = 0.42f, LiftS = 0.42f, JoinFanS = 0.58f;
        // 1218: room for announce raise (~0.65 of carry) then fast slap (C.md raised→slap 0.05–0.23 s)
        const float CarryPlaceS = 1.05f;
        /// <summary>
        /// A set's push from the slot's mouth into its seat, the card in the fingers the whole way (DM S2E34 05:08.8: the
        /// card goes into the slit edge first in the duelist's fingers; S2E33 17:11.4: the hand leaves a seated card). The
        /// hand used to let go at the slot's present pose, 8 cm over the plate, and the disk flew the card into the slot on
        /// its own (~1 s, no hand on it); the edit-mode probe, which runs no field controller, left it standing there.
        /// </summary>
        const float PushSlotS = 0.45f;
        /// <summary>Palm hover after slap (C.md 0.55–2.05 s; ship the short end so AI pacing stays snappy).</summary>
        const float PlaceLiftS = 0.58f;
        /// <summary>How far the hand rises off a seated pad card (m, times the body scale).</summary>
        const float PlaceLiftM = 0.065f;
        /// <summary>
        /// How far the top card travels along the holder before the lift, as a fraction of the well card's long side.
        /// A fixed 0.28 m was several card lengths and read as a swipe off the disk.
        /// </summary>
        const float DrawSlideCardFrac = 0.82f;

        const float ChainReachS = 0.62f, ChainPressS = 0.34f, ChainLiftS = 0.08f, ChainJoinS = 0.40f;
        /// <summary>One successive pull: reach, press, the same top-slide, into the left hand.</summary>
        public static float ChainStepSeconds => ChainReachS + ChainPressS + SlideS + ChainLiftS + ChainJoinS;

        static float ReachLen(Job job) => job != null && job.Chain ? ChainReachS : ReachS;
        static float PressLen(Job job) => job != null && job.Chain ? ChainPressS : PressS;
        static bool IsGather(Job job) => job != null && job.Gather > 1;
        static float SlideLen(Job job) => SlideS;
        static float LiftLen(Job job) => job != null && job.Chain ? ChainLiftS : LiftS;
        static float JoinLen(Job job) => job != null && job.Chain ? ChainJoinS : JoinFanS;
        /// <summary>Draw look: card beside face/chest before fan seat (S2E7 14:28.5–31, S2E44 11:01.8).</summary>
        const float DrawLookUpM = 0.28f, DrawLookOutM = 0.06f, DrawLookSideM = 0.12f;
        /// <summary>Pad place overhead apex (m) — arm up beside/above head (C_body S3E32 06:42.4 / Kaiba 07:53.5).</summary>
        const float PlaceOverheadM = 0.48f;
        /// <summary>Fraction of place carry spent rising to / holding the announce pose (rest = fast slap).</summary>
        const float PlaceRaiseFrac = 0.68f;

        /// <summary>
        /// Where the fingertips hold a card pushed into a slot, from its outer end (fraction of its height). At
        /// <see cref="ArFloatingHand.GripInset"/> (0.28, the slot's own peek) the seated fingers sat on the slit, under
        /// the monster card of that column; here they are on the lip that stays out, just past the pocket's outer edge.
        /// </summary>
        const float SlotGripInset = 0.12f;

        /// <summary>
        /// A set card is held as its seat's twin, turned end over end: the same rectangle, both faces the card back, but
        /// with its top toward the slot's mouth. The fingers then point out of the slot (toward the opponent) and the
        /// palm is on top, as for a card laid on a pad. The slots' mouths face away from the wearer (ArPlaymatLayout), so
        /// held as the seat itself the fingers (along the card, toward its top) would point back at the duelist's own body
        /// from beyond the plate's outer edge, or, palm up, hold the card from underneath, inside the plate.
        /// </summary>
        static readonly Quaternion SlotTwin = Quaternion.AngleAxis(180f, Vector3.right);

        /// <summary>The grip's distance from the card's near end, as a fraction of its height (+: from its bottom, the
        /// usual grip; −: from its top).</summary>
        static float InsetOf(Job job) => job != null && job.SlotPush ? -SlotGripInset : ArFloatingHand.GripInset;

        void Step(Job job, float dt, float scale)
        {
            job.T += dt;
            var grab = GrabAt(job);
            var hold = HoldAt(job);
            var pad = job.Kind == Kind.Place && !job.SlotPush;

            if (!job.Grabbed && job.T >= grab)
                Grab(job);

            if (job.Kind == Kind.Reveal && job.T >= hold && !job.ContactFired)
            {
                Fire(job);
                // rejected: the card went back to the fan. Do not shrink it.
                if (job.Card == null || !job.Card.HeldByGesture)
                {
                    End(job, false);
                    return;
                }
            }

            if (job.T < hold) return;

            // a pad card is let go at the hover the snap starts from. The hand stays on it until it is flush, then lifts.
            if (pad && !job.ContactFired)
            {
                Release(job, flourish: false);
                if (job.Card == null || !job.Card.IsLockedToZone)
                {
                    End(job, false);
                    return;
                }
            }

            if (job.T < hold + (pad ? ArDiskMotion.PadSnap + PlaceLiftS : 0f)) return;

            if (job.Kind == Kind.Reveal)
            {
                var u = Mathf.Clamp01((job.T - hold) / ArFloatingHand.RevealDissolveSeconds);
                if (job.Card != null)
                    job.Card.transform.localScale = Vector3.Lerp(job.GrabScale, Vector3.zero, u);
                if (u < 1f) return;
                if (job.Card != null)
                {
                    _duelist.Hand?.RemoveCard(job.Card);
                    ArObjectUtil.Destroy(job.Card.gameObject);
                }
                End(job, true);
                return;
            }

            if (!job.ContactFired) Release(job);
            else PlayThen(job);
            End(job, true);
        }

        void Grab(Job job)
        {
            var card = job.Card;
            if (card == null) return;
            job.Grabbed = true;
            if (job.Kind == Kind.Draw)
            {
                if (!job.Dispensed)
                {
                    job.Dispensed = true;
                    var n = Mathf.Max(1, job.Gather);
                    for (var i = 0; i < n; i++)
                        _duelist.Disk?.TakeTopCardForDraw();
                    if (Application.isPlaying) WrldzAudio.PlayCardDraw();
                }

                if (_duelist.Disk != null && _duelist.Disk.TryGetDrawOriginWorldPose(out var p, out var r, out var wsz))
                {
                    var s = ArFloatingCard.ScaleForCardHeight(Mathf.Max(0.02f, wsz.x));
                    card.transform.SetParent(null, true);
                    card.transform.SetPositionAndRotation(p, r);
                    card.transform.localScale = Vector3.one * s;
                }
            }

            // a card that was still arriving when this job was queued (the AI draws a card and sets it straight away) had its
            // draw end in the meantime, which hands it back to the fan's idle spring (IsDragging off): in the fingers the
            // spring tugged it toward its fan slot every frame, and a set handed the disk that tugged pose, 6 cm off its
            // seat and turned 16° (Play-mode probe 2026-11-09)
            // Draw also Takes: 1212 seats the card under the pads for the press hold, so the fan spring must stay off.
            Take(card);
            job.GrabScale = card.transform.lossyScale;
            if (_pinch != null) Seat(card.transform, _pinch, FaceClearM, InsetOf(job));
            if (job.Packet != null)
            {
                foreach (var extra in job.Packet)
                {
                    if (extra == null || extra == card) continue;
                    Take(extra);
                    if (_duelist.Disk != null && _duelist.Disk.TryGetDrawOriginWorldPose(out var ep, out var er, out var ew))
                    {
                        var es = ArFloatingCard.ScaleForCardHeight(Mathf.Max(0.02f, ew.x));
                        extra.transform.SetParent(null, true);
                        extra.transform.SetPositionAndRotation(ep, er);
                        extra.transform.localScale = Vector3.one * es;
                    }
                    if (_pinch != null) Seat(extra.transform, _pinch, FaceClearM, InsetOf(job));
                }
            }
        }

        void Fire(Job job)
        {
            job.ContactFired = true;
            var ok = job.Card != null && (job.AtContact == null || job.AtContact());
            if (!ok && job.Card != null)
            {
                job.Card.HeldByGesture = false;
                job.Card.KeepFaceHidden = true;
                ReturnToFan(job.Card);
            }

            job.Done?.Invoke(ok);
            job.Done = null;
            job.AtContact = null;
        }

        void Release(Job job, bool flourish = true)
        {
            var card = job.Card;
            if (card == null) return;
            if (job.Kind == Kind.Draw)
            {
                SeatDrawIntoFan(card);
                if (job.Packet != null)
                {
                    foreach (var extra in job.Packet)
                    {
                        if (extra == null || extra == card) continue;
                        SeatDrawIntoFan(extra);
                    }
                }
                Debug.Log(
                    $"[WRLDZ AR] {WRLDZ.Core.WrldzBuild.Stamp} path=NpcCardHand.RH_to_LH_seat " +
                    $"card={(card.Card != null ? card.Card.Name : "?")} count={Mathf.Max(1, job.Gather)} pos={card.transform.position:F3}");
                return;
            }

            // the disk takes the card as the fingers last held it (the pinch is from the last frame's solve)
            if (job.SlotPush && _pinch != null && card.transform.parent == _pinch) Seat(card.transform, _pinch, FaceClearM, InsetOf(job));
            var ok = job.AtContact == null || job.AtContact();
            job.ContactFired = true;
            job.AtContact = null;
            if (!ok)
            {
                ReturnToFan(card);
                return;
            }

            // follow-through: the hand lingers a beat after releasing, like a real person.
            // a pad place flourishes after the hand has lifted off the card, not as the fingers let go
            _holdUntil = Mathf.Max(_holdUntil, Time.unscaledTime + 0.12f);

            if (flourish) PlayThen(job);
        }

        void SeatDrawIntoFan(ArFloatingCard card)
        {
            if (card == null) return;
            var root = _duelist != null && _duelist.Hand != null ? _duelist.Hand.VolumeRoot : null;
            if (root != null)
            {
                var worldP = card.transform.position;
                var worldR = card.transform.rotation;
                var worldS = card.transform.lossyScale;
                card.transform.SetParent(root, true);
                card.transform.SetPositionAndRotation(worldP, worldR);
                ApplyWorldScale(card.transform, worldS);
                var restP = root.TransformPoint(card.HandRestLocal);
                var near = (worldP - restP).sqrMagnitude < (0.065f * 0.065f);
                card.IsDragging = false;
                if (near) card.EndHandDraw();
                else card.EndHandDrawKeepPose();
            }
            else
            {
                card.IsDragging = false;
                card.EndHandDraw();
            }
        }

        /// <summary>
        /// Cards in a gathered take stay one packet on the pinch (stacked on the card back)
        /// until the join, then they spread a little as the left hand takes them.
        /// </summary>
        void StackPacket(Job job)
        {
            if (job == null || job.Packet == null || job.Packet.Count < 2 || _pinch == null) return;
            var n = job.Packet.Count;
            var join = CarryStart(job) + SlideLen(job) + LiftLen(job);
            var spread = job.T <= join ? 0f
                : Mathf.SmoothStep(0f, 1f, (job.T - join) / Mathf.Max(0.05f, JoinLen(job)));
            for (var i = 0; i < n; i++)
            {
                var c = job.Packet[i];
                if (c == null) continue;
                Seat(c.transform, _pinch, FaceClearM, InsetOf(job));
                var along = i - (n - 1) * 0.5f;
                c.transform.localPosition += new Vector3(along * 0.014f * spread, i * 0.0034f * (1f - spread * 0.45f), 0f);
                c.transform.localRotation *= Quaternion.Euler(0f, along * -8f * spread, 0f);
            }
        }

        void PlayThen(Job job)
        {
            if (job == null || string.IsNullOrEmpty(job.Then)) return;
            _duelist.Play(job.Then);
            job.Then = null;
        }

        /// <summary>
        /// A draw closes onto the deck through the press, holds the pinch through the slide / look, then eases open as the
        /// card joins the fan. A place or a reveal keeps the two-finger present grip. <paramref name="ik"/> is how far the
        /// arm is on the job.
        /// </summary>
        public void CardFingerWeights(float ik, out float pinch, out float present)
        {
            pinch = 0f;
            present = ik;
            var job = _job;
            if (job == null || job.Kind != Kind.Draw) return;
            var pressEnd = CarryStart(job);
            var reach = ReachLen(job);
            var joinStart = pressEnd + SlideLen(job) + LiftLen(job);
            var hold = HoldAt(job);
            float shut;
            if (job.T < reach)
                shut = Mathf.SmoothStep(0f, 0.55f, job.T / Mathf.Max(0.05f, reach));
            else if (job.T < pressEnd)
                shut = Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, (job.T - reach) / Mathf.Max(0.05f, PressLen(job))));
            else if (job.T < joinStart)
                shut = 1f;
            else
            {
                var along = Mathf.Clamp01((job.T - joinStart) / Mathf.Max(0.05f, hold - joinStart));
                shut = 1f - Mathf.SmoothStep(0.15f, 1f, along) * 0.92f;
            }

            // Index and middle stay flatter (present) on the card back. Ring, little, and thumb close.
            if (job.T < pressEnd)
            {
                pinch = shut * 0.28f * ik;
                present = shut * 0.92f * ik;
            }
            else
            {
                pinch = shut * 0.85f * ik;
                present = shut * 0.35f * ik;
            }
        }

        /// <summary>1 while the hand is lifting off a pad card: the curled fingers open. 0 otherwise.</summary>
        public float PlaceFingerOpen()
        {
            var job = _job;
            if (job == null || job.Kind != Kind.Place || job.SlotPush || !job.ContactFired) return 0f;
            var liftAt = HoldAt(job) + ArDiskMotion.PadSnap;
            if (job.T < liftAt) return 0f;
            return Mathf.SmoothStep(0f, 1f, (job.T - liftAt) / PlaceLiftS);
        }

        void Finish(Job job, bool yielded)
        {
            if (job == null) return;
            var card = job.Card;
            if (job.Kind == Kind.Draw && !job.Dispensed)
            {
                job.Dispensed = true;
                var n = Mathf.Max(1, job.Gather);
                for (var i = 0; i < n; i++)
                    _duelist.Disk?.TakeTopCardForDraw();
            }

            if (card != null)
            {
                if (job.Kind == Kind.Reveal)
                {
                    if (!job.ContactFired) Fire(job);
                    if (card != null)
                    {
                        _duelist.Hand?.RemoveCard(card);
                        ArObjectUtil.Destroy(card.gameObject);
                    }
                }
                else if (job.Kind == Kind.Place && !job.ContactFired)
                {
                    var ok = job.AtContact == null || job.AtContact();
                    job.ContactFired = true;
                    if (!ok) ReturnToFan(card);
                    if (ok) PlayThen(job);
                }
                else if (job.Kind == Kind.Place)
                    PlayThen(job);
                else if (job.Kind == Kind.Draw)
                {
                    SeatDrawIntoFan(card);
                    if (job.Packet != null)
                    {
                        foreach (var extra in job.Packet)
                        {
                            if (extra == null || extra == card) continue;
                            SeatDrawIntoFan(extra);
                        }
                    }
                }
            }

            job.Done?.Invoke(!yielded && job.ContactFired);
            if (_job == job) _job = null;
        }

        void End(Job job, bool ok)
        {
            job.Done?.Invoke(ok);
            if (_job == job) _job = null;
        }

        void ReturnToFan(ArFloatingCard card)
        {
            if (card == null) return;
            var root = _duelist.Hand != null ? _duelist.Hand.VolumeRoot : null;
            if (root != null) card.transform.SetParent(root, true);
            card.HeldByGesture = false;
            card.IsDragging = false;
            card.ReturnToHandRest();
        }

        Vector3 PinchTarget(Job job, float scale, Vector3 facing, out Quaternion canon)
        {
            // the disk owns the card now: the fingers follow it down onto the pad, then rise off it
            if (job.Kind == Kind.Place && !job.SlotPush && job.ContactFired && job.Card != null)
            {
                var card = job.Card.transform;
                var g = job.FaceUp
                    ? GripOnFace(card.position, card.rotation, card.lossyScale)
                    : GripForPose(card.position, card.rotation, card.lossyScale, InsetOf(job));
                canon = job.FaceUp ? CanonOnFace(card.rotation) : CanonFor(card.rotation, facing, false);
                var settleEnd = HoldAt(job) + ArDiskMotion.PadSnap;
                if (job.T >= settleEnd)
                {
                    var liftU = Mathf.SmoothStep(0f, 1f, (job.T - settleEnd) / PlaceLiftS);
                    g += Vector3.up * (PlaceLiftM * scale * liftU);
                }
                return g;
            }

            if (job.Kind == Kind.Draw)
                return DrawPinchTarget(job, scale, facing, out canon);

            var carryStart = CarryStart(job);
            var hold = HoldAt(job);
            var u = job.T < carryStart ? 0f : Mathf.Clamp01((job.T - carryStart) / Mathf.Max(0.05f, hold - carryStart));
            u = u * u * (3f - 2f * u);

            Source(job, scale, facing, out var fromP, out var fromR, out var fromS);
            // a card off the fan is read where it lies, and once grabbed it lies in the fingers: the target was the hand's own
            // last pinch (it walked off 3.1-3.6 cm a frame through the grab) and the carry's start hand was the last hand
            // turned by the card's turn-over in the fingers, every frame (edit-mode probe 2026-11-08, place / set f13-17
            // and f32-33). The pose it had before the grab is kept.
            if (!job.Grabbed || !job.HasSrc)
            {
                job.SrcP = fromP; job.SrcR = fromR; job.SrcS = fromS;
                job.HasSrc = true;
            }
            else
            {
                fromP = job.SrcP; fromR = job.SrcR; fromS = job.SrcS;
            }
            Dest(job, scale, facing, out var toP, out var toR, out var toS);
            var fromG = GripForPose(fromP, fromR, fromS, InsetOf(job));
            if (job.Kind == Kind.Place && !job.FaceUpKnown)
            {
                // a set lands face down whatever the slot's insert angle says: ArZoneLayout.GetSlotInsertStart ignores the
                // orientation (Euler -36° for every spell / trap slot), so every set read face up, turned over in the fingers on
                // the way down and was turned back by the zone's lock at the release (edit-mode probe 2026-11-08)
                job.FaceUp = job.Orient != ArZoneOrientation.FaceDownSet && Vector3.Dot(toR * Vector3.forward, Vector3.up) > 0.3f;
                job.FaceUpKnown = true;
            }
            var faceUp = job.Kind == Kind.Place && job.FaceUp;
            // a face-up card is laid with the palm on its face, from above; held by its back it went down palm up under
            // the card, like a tray (edit-mode probe 2026-11-08)
            var toG = faceUp ? GripOnFace(toP, toR, toS) : GripForPose(toP, toR, toS, InsetOf(job));
            // slight pull-back (anticipation) in the first 12% of the reach, so the hand doesn't start at full speed
            var reachU = job.T < ReachS ? Mathf.Clamp01(job.T / Mathf.Max(0.05f, ReachS)) : 1f;
            var anticip = reachU < 0.12f ? Mathf.Sin(reachU / 0.12f * Mathf.PI) * 0.015f * scale : 0f;
            var fromCanon = CanonFor(fromR, facing, false);
            if (job.T < carryStart)
            {
                job.FromPinch = fromG - facing * anticip;
                job.HasFrom = true;
                canon = fromCanon;
                return job.FromPinch;
            }

            var start = job.HasFrom ? job.FromPinch : fromG;
            var toCanon = faceUp ? CanonOnFace(toR) : CanonFor(toR, facing, false);
            // pad place: announce raise (hold beside head) then fast slap (C_body S3E32 / Kaiba 07:53).
            // Slot push keeps a low arc into the mouth.
            if (job.Kind == Kind.Place && !job.SlotPush)
            {
                var right = Vector3.Cross(Vector3.up, facing);
                if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
                right.Normalize();
                // Up and out to his right at head height — card back toward camera (C.md 2.1 #4)
                var overhead = Vector3.Lerp(start, toG, 0.28f)
                    + Vector3.up * (PlaceOverheadM * scale)
                    + right * (0.14f * scale)
                    - facing * (0.02f * scale);
                Vector3 pinch;
                float cu;
                if (u < PlaceRaiseFrac)
                {
                    // Ease up quickly, then linger in the raised pose (visible raise 0.5–0.95 s in anime)
                    var tRaise = u / PlaceRaiseFrac;
                    cu = tRaise < 0.45f
                        ? Mathf.SmoothStep(0f, 1f, tRaise / 0.45f)
                        : 1f;
                    pinch = Arc(start, overhead, Vector3.up, cu, 0.035f * scale);
                    canon = job.CarryWay.Slerp(fromCanon, fromCanon, cu, Vector3.zero);
                }
                else
                {
                    // Fast slap — anime hides most of the downward travel in a cut (0.05–0.23 s)
                    cu = Mathf.SmoothStep(0f, 1f, (u - PlaceRaiseFrac) / Mathf.Max(0.05f, 1f - PlaceRaiseFrac));
                    var e = cu * cu; // ease-in so the last frames hit the pad hard
                    pinch = Arc(overhead, toG, Vector3.up, e, 0.015f * scale);
                    canon = job.CarryWay.Slerp(fromCanon, toCanon, e, Vector3.zero);
                }
                return pinch;
            }

            var rise = 0.11f * scale;
            var pinchLow = Arc(start, toG, Vector3.up, u, rise);
            canon = job.CarryWay.Slerp(fromCanon, toCanon, u, Vector3.zero);
            return pinchLow;
        }

        /// <summary>
        /// Deck → pulled card → left-hand fan. Press on the magazine, slide out toward the hand end, lift to a look pose,
        /// then seat in the fan (A_pads_draw). A queued Place after this job takes over from the look / fan without a second
        /// deck reach.
        /// </summary>
        Vector3 DrawPinchTarget(Job job, float scale, Vector3 facing, out Quaternion canon)
        {
            var pressEnd = CarryStart(job); // ReachS + PressS — slide starts here
            Source(job, scale, facing, out var fromP, out var fromR, out _);
            // Live well every frame: the disk arm presents during the draw, so a slide target
            // cached on the first slide frame left the fingers swiping through last frame's air.
            var fanPos = Vector3.zero;
            var haveFan = _duelist != null && _duelist.TryGetFanRest(out fanPos);
            var well = MeasureDrawWell(fromP, fromR, facing, fanPos, haveFan, scale,
                _shoulder != null ? _shoulder.position : default, _shoulder != null);
            var pressPinch = well.Press;
            var pressCanon = well.PressCanon;
            var slideDir = well.SlideDir;
            var deckUp = well.DeckUp;
            var approachPinch = well.Approach;
            var approachCanon = Quaternion.LookRotation(deckUp, slideDir);
            var right = Vector3.Cross(Vector3.up, facing);
            if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
            right.Normalize();

            if (job.T < ReachLen(job))
            {
                var reach = ReachLen(job);
                var u = Mathf.Clamp01(job.T / Mathf.Max(0.05f, reach));
                var atShoulder = _shoulder != null
                    ? _shoulder.position + right * (0.11f * scale) - Vector3.up * (0.05f * scale)
                    : approachPinch;
                var overWell = pressPinch + deckUp * (0.09f * scale) + right * (0.08f * scale) + facing * (0.03f * scale);
                var wrist = CardPlaySet.DrawReach(u, atShoulder, overWell, pressPinch, out var pronate);
                job.FromPinch = wrist;
                job.HasFrom = true;
                canon = Quaternion.Slerp(approachCanon, pressCanon, pronate);
                return job.FromPinch;
            }

            if (job.T < pressEnd)
            {
                // Press hold: fingertips planted FLAT on the TOP of the well (A.md 0.4–0.7 s). Card already grabbed.
                job.FromPinch = pressPinch;
                job.HasFrom = true;
                canon = pressCanon;
                return job.FromPinch;
            }

            // Look rides the live left palm so the held card is carried into that hand, not a frozen chest point.
            var chest = haveFan ? fanPos : transform.position + Vector3.up * (1.15f * scale);
            var lookPinch = chest
                + Vector3.up * (DrawLookUpM * scale)
                + facing * (DrawLookOutM * scale)
                + right * (DrawLookSideM * scale);
            var away = lookPinch - fromP;
            var flat = Vector3.ProjectOnPlane(away, Vector3.up);
            if (flat.sqrMagnitude < (0.12f * scale) * (0.12f * scale))
                lookPinch += right * (0.10f * scale) + Vector3.up * (0.04f * scale);
            var lookCanon = CanonFor(Quaternion.LookRotation(facing, Vector3.up), facing, false);
            var slideEnd = pressPinch + slideDir * well.SlideMeters + deckUp * (0.004f * scale);
            if (!job.HasDrawWay)
            {
                job.HasDrawWay = true;
                Debug.Log(
                    $"[WRLDZ AR] {WRLDZ.Core.WrldzBuild.Stamp} path=NpcCardHand.slide " +
                    $"press={pressPinch:F3} slideEnd={slideEnd:F3} look={lookPinch:F3} dir={slideDir:F2} " +
                    $"slideM={well.SlideMeters:F3}");
            }

            // Resample fan Dest every frame so the seat tracks a moving LH (body+disk kit)
            Dest(job, scale, facing, out var toP, out var toR, out var toS);
            var toG = GripForPose(toP, toR, toS, InsetOf(job));
            var toCanon = CanonFor(toR, facing, false);
            var t = job.T - pressEnd;
            var slideS = SlideLen(job);
            var liftS = LiftLen(job);

            if (t < slideS)
            {
                var u = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.05f, slideS));
                canon = pressCanon;
                return Vector3.Lerp(pressPinch, slideEnd, u);
            }

            t -= slideS;
            if (t < liftS)
            {
                // A chain pull does not park the card by the face. It goes into the left hand,
                // and the next reach starts. A single draw still lifts to a look.
                var u = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.05f, liftS));
                var straightIn = job.Chain;
                var liftCanon = straightIn ? toCanon : lookCanon;
                canon = job.CarryWay.Slerp(pressCanon, liftCanon, u, facing);
                var liftTo = straightIn ? Vector3.Lerp(slideEnd, toG, 0.45f) : lookPinch;
                return Arc(slideEnd, liftTo, Vector3.up, u, (straightIn ? 0.012f : 0.045f) * scale);
            }

            t -= liftS;
            {
                var u = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.05f, JoinLen(job)));
                var e = u < 0.55f ? u / 0.55f * 0.62f : 0.62f + Mathf.SmoothStep(0f, 1f, (u - 0.55f) / 0.45f) * 0.38f;
                var fromCanon = job.Chain ? pressCanon : lookCanon;
                var fromPos = job.Chain ? Vector3.Lerp(slideEnd, toG, 0.45f) : lookPinch;
                canon = job.CarryWay.Slerp(fromCanon, toCanon, e, Vector3.zero);
                return Arc(fromPos, toG, Vector3.up, e, 0.022f * scale);
            }
        }

        /// <summary>
        /// Battle City draw well, shared by the live hand and the batch probe.
        /// Press is on the top face. Approach is over that face and toward <paramref name="facing"/>
        /// (in front of the well). Slide runs along zone local +X toward <paramref name="fanWorld"/>
        /// for one card, still on the plate.
        /// </summary>
        public struct DrawWellSample
        {
            public Vector3 DeckUp;
            public Vector3 SlideDir;
            public Vector3 Press;
            public Vector3 Approach;
            public Vector3 SlideEnd;
            public Quaternion PressCanon;
            public float SlideMeters;
        }

        public static float DrawSlideDistance(float scale)
        {
            var sc = Mathf.Max(0.05f, scale);
            var cardLong = ArDeckWellCards.Width * sc;
            return Mathf.Clamp(cardLong * DrawSlideCardFrac, 0.040f * sc, 0.095f * sc);
        }

        /// <summary>Elbow out, forward, and above the wrist so the draw comes down onto the well.</summary>
        public static Vector3 DrawElbowHint(Vector3 wrist, Vector3 facing, Vector3 right, float scale)
        {
            var sc = Mathf.Max(0.05f, scale);
            if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
            else right.Normalize();
            var f = facing.sqrMagnitude > 1e-6f ? facing.normalized : Vector3.forward;
            return wrist + right * (0.22f * sc) + f * (0.20f * sc) + Vector3.up * (0.10f * sc);
        }

        public static DrawWellSample MeasureDrawWell(
            Vector3 topCenter, Quaternion zoneRot, Vector3 facing, Vector3 fanWorld, bool haveFan, float scale,
            Vector3 elbowWorld = default, bool haveElbow = false)
        {
            scale = Mathf.Max(0.05f, scale);
            if (facing.sqrMagnitude < 1e-8f) facing = Vector3.forward;
            facing.Normalize();

            var deckUp = zoneRot * Vector3.up;
            if (deckUp.sqrMagnitude < 1e-8f) deckUp = Vector3.up;
            if (Vector3.Dot(deckUp, Vector3.up) < 0f) deckUp = -deckUp;
            deckUp.Normalize();

            var alongHolder = Vector3.ProjectOnPlane(zoneRot * Vector3.right, deckUp);
            if (alongHolder.sqrMagnitude < 1e-8f)
                alongHolder = Vector3.ProjectOnPlane(Vector3.Cross(Vector3.up, facing), deckUp);
            if (alongHolder.sqrMagnitude < 1e-8f) alongHolder = Vector3.right;
            alongHolder.Normalize();

            var bodyRight = Vector3.Cross(Vector3.up, facing);
            if (bodyRight.sqrMagnitude > 1e-8f) bodyRight.Normalize();
            else bodyRight = Vector3.right;

            var handEnd = alongHolder;
            if (haveFan)
            {
                var toFan = Vector3.ProjectOnPlane(fanWorld - topCenter, deckUp);
                if (toFan.sqrMagnitude > 1e-8f)
                    handEnd = Vector3.Dot(alongHolder, toFan) >= 0f ? alongHolder : -alongHolder;
            }
            else
                handEnd = Vector3.Dot(alongHolder, bodyRight) >= 0f ? alongHolder : -alongHolder;

            var slideDir = handEnd;
            // Deck top is zone +Y. The slide runs along the holder (zone +X) toward the hand end.
            // If that sign points at the right elbow, the fingers shove back into the arm. Flip it.
            if (haveElbow)
            {
                var toElbow = Vector3.ProjectOnPlane(elbowWorld - topCenter, deckUp);
                if (toElbow.sqrMagnitude > 1e-6f && Vector3.Dot(slideDir, toElbow) > 0f)
                    slideDir = -slideDir;
            }
            var canon = Quaternion.LookRotation(deckUp, slideDir);
            var cardLong = ArDeckWellCards.Width * scale;
            var press = topCenter + deckUp * (0.012f * scale) + slideDir * (0.08f * cardLong);
            // Over the top face and toward the opponent. No −slideDir term: that pulled the start back toward the elbow.
            var approach = press + deckUp * (0.36f * scale) + facing * (0.22f * scale) + bodyRight * (0.16f * scale);
            var slideM = DrawSlideDistance(scale);
            var slideEnd = press + slideDir * slideM + deckUp * (0.004f * scale);
            return new DrawWellSample
            {
                DeckUp = deckUp,
                SlideDir = slideDir,
                Press = press,
                Approach = approach,
                SlideEnd = slideEnd,
                PressCanon = canon,
                SlideMeters = slideM,
            };
        }

        /// <summary>
        /// Battle City magazine press (A_pads_draw / A.md): index+middle pads FLAT on the <b>top</b> card back
        /// (holder +Y / card-back face). Slide axis = holder long axis (zone local +X / forearm) toward the
        /// hand/wrist end (fan). Never GripForPose/−Z rim, never under the well, never elbow-end.
        /// </summary>
        void DeckTopPress(Vector3 topCenter, Quaternion zoneRot, float scale, Vector3 facing,
            out Vector3 pinch, out Quaternion canon, out Vector3 slideDir, out Vector3 deckUp)
        {
            var fanPos = Vector3.zero;
            var haveFan = _duelist != null && _duelist.TryGetFanRest(out fanPos);
            var well = MeasureDrawWell(topCenter, zoneRot, facing, fanPos, haveFan, scale);
            pinch = well.Press;
            canon = well.PressCanon;
            slideDir = well.SlideDir;
            deckUp = well.DeckUp;
        }

        static float Present(Job job)
        {
            // present weight builds through the reach and stays full through the press so the arm owns the deck pose
            var presentEnd = job.Kind == Kind.Draw ? ReachS + PressS * 0.35f : ReachS;
            if (job.T >= presentEnd) return 1f;
            return Mathf.SmoothStep(0f, 1f, job.T / Mathf.Max(0.05f, presentEnd));
        }

        void Source(Job job, float scale, Vector3 facing, out Vector3 pos, out Quaternion rot, out Vector3 worldScale)
        {
            if (job.Kind == Kind.Draw && _duelist.Disk != null &&
                _duelist.Disk.TryGetDrawOriginWorldPose(out pos, out rot, out var wsz))
            {
                worldScale = Vector3.one * ArFloatingCard.ScaleForCardHeight(Mathf.Max(0.02f, wsz.x));
                return;
            }

            var card = job.Card;
            pos = card != null ? card.transform.position : transform.position;
            rot = card != null ? card.transform.rotation : Quaternion.LookRotation(facing, Vector3.up);
            worldScale = card != null ? card.transform.lossyScale : Vector3.one * 0.05f;
        }

        void Dest(Job job, float scale, Vector3 facing, out Vector3 pos, out Quaternion rot, out Vector3 worldScale)
        {
            worldScale = job.Grabbed ? job.GrabScale : (job.Card != null ? job.Card.transform.lossyScale : Vector3.one * 0.05f);
            if (job.Kind == Kind.Place && job.Zone != null)
            {
                if (job.SlotPush)
                {
                    SlotPose(job, out pos, out rot, out worldScale);
                    return;
                }

                ZoneSeat(job.Zone, job.Orient, out pos, out rot, out var zs);
                if (zs.sqrMagnitude > 1e-8f) worldScale = zs;
                return;
            }

            if (job.Kind == Kind.Reveal)
            {
                var cam = ArStageView.FindCamera(transform);
                var toYou = cam != null ? cam.transform.position - transform.position : facing;
                toYou.y = 0f;
                if (toYou.sqrMagnitude < 1e-6f) toYou = facing;
                toYou.Normalize();
                // the right-hand hold at the chest, not the fan anchor: the fan is in the left hand while this card is shown
                var chest = _duelist.TryGetFanRest(out var rest) ? rest
                    : _duelist.Hand != null && _duelist.Hand.AnchorOverride != null
                    ? _duelist.Hand.AnchorOverride.position
                    : transform.position + Vector3.up * (1.2f * scale);
                pos = chest + Vector3.up * (0.22f * scale) + toYou * (0.12f * scale);
                rot = Quaternion.LookRotation(toYou, Vector3.up);
                return;
            }

            // draw lands in the fan slot the volume already measured
            var card = job.Card;
            var root = _duelist.Hand != null ? _duelist.Hand.VolumeRoot : null;
            if (card != null && root != null)
            {
                pos = root.TransformPoint(card.HandRestLocal);
                rot = root.rotation * card.HandRestRotation;
                worldScale = Vector3.Scale(card.HandRestScale, Abs(root.lossyScale));
                return;
            }

            pos = card != null ? card.transform.position : transform.position;
            rot = card != null ? card.transform.rotation : Quaternion.identity;
        }

        /// <summary>
        /// A set on its way into a slot (world pose of the card, held as <see cref="SlotTwin"/>): the carry ends at the slot's
        /// mouth (<see cref="ArZoneLayout.GetSlotMouthPose"/>: in line with the slit, its leading edge at it), then the push
        /// slides it into the zone's own seat (<see cref="ArDiskZone.LockLocalPosition"/>), the pose the disk's insert ends on.
        /// </summary>
        static void SlotPose(Job job, out Vector3 pos, out Quaternion rot, out Vector3 worldScale)
        {
            var zone = job.Zone;
            var zt = zone.transform;
            zone.RefreshFlushLock(job.Orient);
            ArZoneLayout.GetSlotMouthPose(zone.Kind, out var mouthP, out var mouthR, out var mouthS, zt);
            var v = Mathf.Clamp01((job.T - (CarryStart(job) + CarryPlaceS)) / PushSlotS);
            v = v * v * (3f - 2f * v);
            var lp = Vector3.Lerp(mouthP, zone.LockLocalPosition, v);
            var lr = Quaternion.Slerp(mouthR, zone.LockLocalRotation, v);
            var ls = Vector3.Lerp(mouthS, zone.LockLocalScale, v);
            pos = zt.TransformPoint(lp);
            rot = zt.rotation * lr * SlotTwin;
            worldScale = Vector3.Scale(ls, Abs(zt.lossyScale));
        }

        static void ZoneSeat(ArDiskZone zone, ArZoneOrientation orient, out Vector3 pos, out Quaternion rot, out Vector3 worldScale)
        {
            zone.RefreshFlushLock(orient);
            Vector3 lp;
            Quaternion lr;
            Vector3 ls;
            if (ArZoneLayout.IsSlotKind(zone.Kind))
                ArZoneLayout.GetSlotInsertStart(zone.Kind, orient, out lp, out lr, out ls, zone.transform);
            else
            {
                lp = zone.LockLocalPosition + new Vector3(0f, 0.06f, 0f);
                lr = zone.LockLocalRotation;
                ls = zone.LockLocalScale * 1.08f;
            }

            pos = zone.transform.TransformPoint(lp);
            rot = zone.transform.rotation * lr;
            worldScale = Vector3.Scale(ls, Abs(zone.transform.lossyScale));
        }

        void KeepScale(Job job)
        {
            if (job.Card == null || _pinch == null) return;
            if (job.SlotPush)
            {
                // the card goes into the slot at the slot's card size (the fan's is the same real card size; this keeps the
                // seat exact if they ever differ), and stays on the grip as it resizes
                SlotPose(job, out _, out _, out var slotS);
                var k = CarryU(job);
                ApplyWorldScale(job.Card.transform, Vector3.Lerp(job.GrabScale, slotS, k));
                Seat(job.Card.transform, _pinch, FaceClearM, InsetOf(job));
                return;
            }

            if (job.Kind != Kind.Draw) return;
            var root = _duelist.Hand != null ? _duelist.Hand.VolumeRoot : null;
            if (root == null) return;
            // resize through the look + join so the card reads full-size through the pull, then seats at fan scale
            var growStart = CarryStart(job) + SlideS;
            var growDur = LiftS + JoinFanS;
            var u = Mathf.Clamp01((job.T - growStart) / Mathf.Max(0.05f, growDur));
            u = u * u * (3f - 2f * u);
            var fan = Vector3.Scale(job.Card.HandRestScale, Abs(root.lossyScale));
            var s = Vector3.Lerp(job.GrabScale, fan, u);
            ApplyWorldScale(job.Card.transform, s);
        }

        static Vector3 JobScale(Job job) =>
            job.Card != null ? job.Card.transform.lossyScale : Vector3.one * 0.05f;

        Quaternion CanonFor(Quaternion cardRot, Vector3 facing, bool deckDown)
        {
            if (deckDown)
            {
                var up = cardRot * Vector3.up;
                var fingers = Vector3.ProjectOnPlane(cardRot * Vector3.right, up);
                // fingers away from the body: along the deck card's +X they pointed back at the chest, the wrist target sat
                // 8 cm past the deck (out of reach: the arm locked straight) and the hand folded back 130-160° (probe 2026-11-08)
                if (Vector3.Dot(fingers, facing) < 0f) fingers = -fingers;
                if (fingers.sqrMagnitude < 1e-6f) fingers = Vector3.ProjectOnPlane(facing, up);
                if (fingers.sqrMagnitude < 1e-6f) fingers = Vector3.forward;
                return Quaternion.LookRotation(up.sqrMagnitude > 1e-6f ? up.normalized : Vector3.up, fingers.normalized);
            }

            var face = cardRot * Vector3.forward;
            if (face.sqrMagnitude < 1e-6f) face = facing;
            var fingerUp = Vector3.ProjectOnPlane(cardRot * Vector3.up, face);
            if (fingerUp.sqrMagnitude < 1e-6f) fingerUp = Vector3.up;
            // Bone frame: +Z is the back of the hand. The palm (and the card face) point the other way.
            return Quaternion.LookRotation(-face.normalized, fingerUp.normalized);
        }

        void MeasurePinch()
        {
            var canon = CanonWorld();
            var at = (Pad(_index, _indexParent) + Pad(_middle, _middleParent)) * 0.5f;
            var local = Quaternion.Inverse(canon) * (at - _hand.position);
            if (local.sqrMagnitude > 1e-6f) _pinchInCanon = local;
        }

        Quaternion CanonWorld()
        {
            var fingers = _hand.InverseTransformDirection((_middleProx != null ? _middleProx.position : _middle.position) - _hand.position);
            var thumbSide = _indexProx != null && _littleProx != null
                ? _hand.InverseTransformDirection(_indexProx.position - _littleProx.position)
                : Vector3.right;
            if (fingers.sqrMagnitude < 1e-8f) fingers = Vector3.up;
            var back = Vector3.Cross(thumbSide, fingers);
            if (back.sqrMagnitude < 1e-8f) back = Vector3.forward;
            return _hand.rotation * Quaternion.LookRotation(back.normalized, fingers.normalized);
        }

        static Vector3 Pad(Transform distal, Transform parent)
        {
            if (distal == null) return Vector3.zero;
            if (parent == null) return distal.position;
            return distal.position + (distal.position - parent.position) * 0.45f;
        }

        /// <summary>How far the card centre sits above the pinch, along the card (m).</summary>
        public static float GripCenterRise(float cardHeight) =>
            (0.5f - ArFloatingHand.GripInset) * cardHeight;

        /// <summary>Quadratic arc. The midpoint is <paramref name="rise"/> along <paramref name="up"/>.</summary>
        public static Vector3 Arc(Vector3 from, Vector3 to, Vector3 up, float k, float rise)
        {
            k = Mathf.Clamp01(k);
            var mid = Vector3.Lerp(from, to, 0.5f) + up * rise;
            var o = 1f - k;
            return o * o * from + 2f * o * k * mid + k * k * to;
        }

        /// <summary>
        /// Parent <paramref name="card"/> to <paramref name="pinch"/> and seat the grip on the pinch.
        /// The pinch is <see cref="FaceClearM"/> behind the back face, not inside the card, <paramref name="inset"/> of its height
        /// in from its bottom (+) or its top (−). World scale is kept.
        /// </summary>
        public static void Seat(Transform card, Transform pinch, float faceClear, float inset = ArFloatingHand.GripInset)
        {
            if (card == null || pinch == null) return;
            var worldScale = card.lossyScale;
            card.SetParent(pinch, false);
            ApplyWorldScale(card, worldScale);
            card.localRotation = Quaternion.identity;
            var height = Mathf.Abs(worldScale.y) * ArFloatingCard.BodyLocalSize.y;
            var halfT = Mathf.Abs(worldScale.z) * ArFloatingCard.BodyLocalSize.z * 0.5f;
            var pls = pinch.lossyScale;
            card.localPosition = new Vector3(
                0f,
                -GripAlong(inset) * height / Mathf.Max(1e-6f, Mathf.Abs(pls.y)),
                (halfT + faceClear) / Mathf.Max(1e-6f, Mathf.Abs(pls.z)));
        }

        /// <summary>The grip with the fingers on the card's face (the card turned over in them): its back is away from the palm.</summary>
        static Vector3 GripOnFace(Vector3 center, Quaternion rot, Vector3 worldScale)
        {
            var up = rot * Vector3.up;
            var fwd = rot * Vector3.forward;
            var h = Mathf.Abs(worldScale.y) * ArFloatingCard.BodyLocalSize.y;
            var halfT = Mathf.Abs(worldScale.z) * ArFloatingCard.BodyLocalSize.z * 0.5f;
            return center + up * ((ArFloatingHand.GripInset - 0.5f) * h) + fwd * (halfT + FaceClearM);
        }

        /// <summary>Palm on the card's face: the back of the hand along the face normal (up for a card lying face up).</summary>
        static Quaternion CanonOnFace(Quaternion cardRot)
        {
            var face = cardRot * Vector3.forward;
            var fingerUp = Vector3.ProjectOnPlane(cardRot * Vector3.up, face);
            if (fingerUp.sqrMagnitude < 1e-6f) fingerUp = Vector3.forward;
            return Quaternion.LookRotation(face.normalized, fingerUp.normalized);
        }

        public static Vector3 GripForPose(Vector3 center, Quaternion rot, Vector3 worldScale, float inset = ArFloatingHand.GripInset)
        {
            var up = rot * Vector3.up;
            var fwd = rot * Vector3.forward;
            var h = Mathf.Abs(worldScale.y) * ArFloatingCard.BodyLocalSize.y;
            var halfT = Mathf.Abs(worldScale.z) * ArFloatingCard.BodyLocalSize.z * 0.5f;
            return center + up * (GripAlong(inset) * h) - fwd * (halfT + FaceClearM);
        }

        /// <summary>The grip's offset from the card's centre along its up axis, as a fraction of its height, for an inset
        /// from its bottom (+) or from its top (−).</summary>
        static float GripAlong(float inset) => inset >= 0f ? inset - 0.5f : 0.5f + inset;

        static void ApplyWorldScale(Transform card, Vector3 worldScale)
        {
            var pls = card.parent != null ? card.parent.lossyScale : Vector3.one;
            card.localScale = new Vector3(
                worldScale.x / Mathf.Max(1e-6f, Mathf.Abs(pls.x)),
                worldScale.y / Mathf.Max(1e-6f, Mathf.Abs(pls.y)),
                worldScale.z / Mathf.Max(1e-6f, Mathf.Abs(pls.z)));
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
