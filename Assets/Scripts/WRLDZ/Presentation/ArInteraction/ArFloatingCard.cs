using System.Collections;
using UnityEngine;
using WRLDZ.Core;
using WRLDZ.Data;
using WRLDZ.Duel;
using WRLDZ.Presentation;

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// Floating hologram card in the torso hand volume or locked on a disk zone.
    /// Hand pose uses a soft spring (not hard snap). Drag is free-roam on a plane.
    /// </summary>
    public class ArFloatingCard : MonoBehaviour
    {
        public CardInstance Card;
        public CardDatabase Db;
        public bool IsLockedToZone;
        public ArDiskZone LockedZone;
        public bool IsDragging;
        public int Layer = 28;
        /// <summary>
        /// The floating hand (<see cref="ArFloatingHand"/>) writes this card's transform every LateUpdate while it
        /// sits in the fan: it moves rigidly with the hand (no idle spring, no own bob) and only its lift / slot
        /// changes are eased, by the hand. A return to the fan (<see cref="ReturnToHandRest"/>) then tracks the
        /// live rest so the card lands exactly in its slot.
        /// </summary>
        public bool HeldByHand;

        MeshRenderer _mr;
        Material _mat;
        Vector3 _handRestLocal;
        Quaternion _handRestRot;
        Vector3 _handRestScale = Vector3.one * 0.12f;
        Coroutine _snapCo;
        /// <summary>True while a snap coroutine is easing into a lock/rest pose.</summary>
        public bool IsSnapAnimating => _snapCo != null;
        /// <summary>True while this card is flying out of the disk deck well.</summary>
        public bool IsDrawArriving { get; private set; }

        /// <summary>Opponent / hidden hand — never flip to the face during a draw.</summary>
        public bool KeepFaceHidden;
        /// <summary>
        /// A hand gesture owns this card past the moment it leaves the engine hand (a reveal activates it and then
        /// dissolves it): the hand volume's sync stops tracking it but does not destroy it.
        /// </summary>
        public bool HeldByGesture;

        public void MarkDrawArriving() => IsDrawArriving = true;
        ArDuelDiskRig _drawDeck;
        Vector3 _drawStartScale = Vector3.one * 0.04f;
        int _gatherCount = 1;
        int _gatherIndex;
        float _bobPhase;
        /// <summary>Soft offset from rest after free-roam — decays gently.</summary>
        Vector3 _freeOffsetLocal;
        bool _hasRest;

        /// <summary>How strongly idle cards spring home (higher = snappier, lower = freer).</summary>
        const float IdleSpring = 7.5f;
        /// <summary>Max free offset kept after a failed drop (stage units).</summary>
        const float FreeLeash = 0.08f;
        /// <summary>Local mesh box (PhysicalCard edge) — collider and fan spacing use this.</summary>
        public static readonly Vector3 BodyLocalSize = new(
            1.02f,
            ArAnimePresentation.CardAspectY * 1.02f,
            ArAnimePresentation.CardThickness);

        /// <summary>A real Yu-Gi-Oh-sized card, metres. The opponent holds one at the body's scale.</summary>
        public const float RealCardHeightM = 0.086f;

        /// <summary>Uniform scale that makes this mesh <paramref name="heightMetres"/> tall.</summary>
        public static float ScaleForCardHeight(float heightMetres) =>
            heightMetres / Mathf.Max(0.01f, BodyLocalSize.y);

        /// <summary>World-space push from card-card depenetration (consumed by the idle spring).</summary>
        Vector3 _physSepLocal;
        // Collision response. An overlap used to be resolved by teleporting the card apart — a positional
        // "avoid": a card shoved by a dragged neighbour slid away with no momentum and no spin, and how hard
        // it was hit made no difference. These carry the hit instead: velocity and in-plane spin, integrated
        // per frame and settled by the same springs as the rest offset.
        Vector3 _knockLocal;                 // parent-space offset the velocity has carried the card to
        Vector3 _knockVel;                   // parent-space velocity picked up from impacts
        float _spinDeg, _spinVel;            // in-plane spin, about the card's own face normal
        Vector3 _motionLocal, _prevLocal;    // frame-to-frame motion (layout, hand and drag all move it)
        bool _hasPrevLocal;
        const float MaxKnockSpeed = 2.5f;    // m/s cap, so a bad frame cannot fling a card
        const float SpinPerSpeedDeg = 70f;   // degrees/s of spin per m/s of impact

        public static ArFloatingCard Spawn(Transform parent, CardInstance card, CardDatabase db,
            int layer, Color tint)
        {
            var go = new GameObject(card != null ? $"Float_{card.Name}" : "FloatCard");
            go.transform.SetParent(parent, false);
            go.layer = layer;
            var fc = go.AddComponent<ArFloatingCard>();
            fc.Card = card;
            fc.Db = db;
            fc.Layer = layer;
            fc.BuildVisual(tint);
            // Solid body matching the PhysicalCard edge so cards cannot occupy the same volume.
            var col = go.AddComponent<BoxCollider>();
            col.size = BodyLocalSize;
            col.center = Vector3.zero;
            col.isTrigger = false;
            return fc;
        }

        void BuildVisual(Color tint)
        {
            // Anime physical card (2D art on 3D body) — default until per-monster meshes ship
            var art = Db != null && Card != null ? Db.GetArt(TokenArtCatalog.ResolveArtId(Card)) : null;
            var faceTex = art != null && art.texture != null ? art.texture : Texture2D.whiteTexture;
            var backSpr = StreamingSprite.CardBack()
                          ?? ImagineAssets.CardBackWrldz()
                          ?? YgoCardFrames.CardBack();
            var backTex = backSpr != null ? backSpr.texture : Texture2D.grayTexture;

            var parts = ArPhysicalCardBuilder.Build(transform, Layer, faceTex, backTex, tint);
            if (parts.Root != null)
            {
                // Hand scale is applied on the floating root; keep mesh unit size
                parts.Root.localScale = Vector3.one;
            }

            _mr = parts.FaceRenderer;
            _mat = parts.FaceMaterial;
            if (_mr != null)
                ArAnimePresentation.ConfigureHoloRenderer(_mr);
            RefreshArtFace(showFace: true);
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);
        }

        /// <summary>
        /// Update fan rest pose. Does not hard-teleport — idle spring eases toward it.
        /// </summary>
        public void SetHandRest(Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            _handRestLocal = localPos;
            _handRestRot = localRot;
            _handRestScale = localScale;
            if (!_hasRest && !IsLockedToZone && !IsDragging && !IsDrawArriving)
            {
                transform.localPosition = localPos;
                transform.localRotation = localRot;
                transform.localScale = localScale;
                _freeOffsetLocal = Vector3.zero;
            }

            _hasRest = true;
        }

        public Vector3 HandRestLocal => _handRestLocal;
        public Quaternion HandRestRotation => _handRestRot;
        public Vector3 HandRestScale => _handRestScale;

        /// <summary>
        /// Rest pose that is also applied this frame (no spring). <see cref="ArFloatingHand"/> uses it while it
        /// animates the fan itself (riffle), so the idle spring does not smear the flicks.
        /// </summary>
        public void SetHandRestImmediate(Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            _handRestLocal = localPos;
            _handRestRot = localRot;
            _handRestScale = localScale;
            _hasRest = true;
            if (IsLockedToZone || IsDragging || IsDrawArriving) return;
            if (_snapCo != null)
            {
                StopCoroutine(_snapCo);
                _snapCo = null;
            }

            _freeOffsetLocal = Vector3.zero;
            _physSepLocal = Vector3.zero;
            transform.localPosition = localPos;
            transform.localRotation = localRot;
            transform.localScale = localScale;
        }

        /// <summary>Stop a snap or a deck-flight coroutine so another owner (the NPC pinch) can move the card.</summary>
        public void CancelMotion()
        {
            if (_snapCo != null)
            {
                StopCoroutine(_snapCo);
                _snapCo = null;
            }
        }

        /// <summary>
        /// Hand-driven draw (<see cref="ArFloatingHand"/>): the card waits invisible "in the deck" until the hand
        /// reaches the well, then the hand writes its transform every frame. Idle spring and picks stay off.
        /// </summary>
        public void BeginHandDraw()
        {
            IsDrawArriving = true;
            if (_snapCo != null)
            {
                StopCoroutine(_snapCo);
                _snapCo = null;
            }

            transform.localScale = Vector3.one * 0.001f;
            RefreshArtFace(showFace: false);
        }

        /// <summary>End of the hand-driven draw: settle on the fan slot, face per <see cref="KeepFaceHidden"/>.</summary>
        public void EndHandDraw()
        {
            if (!IsDrawArriving) return;
            IsDrawArriving = false;
            _freeOffsetLocal = Vector3.zero;
            _physSepLocal = Vector3.zero;
            if (_hasRest && !IsLockedToZone)
            {
                transform.localPosition = _handRestLocal;
                transform.localRotation = _handRestRot;
                transform.localScale = _handRestScale;
            }

            RefreshArtFace(showFace: !KeepFaceHidden);
        }

        /// <summary>
        /// End the draw without snapping to the fan rest — keeps the live world pose so a RH→LH handoff
        /// that finished near (but not on) the slot can ease in with weight instead of teleporting.
        /// </summary>
        public void EndHandDrawKeepPose()
        {
            if (!IsDrawArriving) return;
            IsDrawArriving = false;
            _freeOffsetLocal = Vector3.zero;
            _physSepLocal = Vector3.zero;
            RefreshArtFace(showFace: !KeepFaceHidden);
        }

        public void ReturnToHandRest()
        {
            IsDragging = false;
            if (IsLockedToZone) return;
            if (HeldByHand)
            {
                // into the hand's fan: straight to the slot, following the rest as the hand moves (a stale target
                // plus a leftover free offset used to land the card beside its slot, then drift it in)
                _freeOffsetLocal = Vector3.zero;
                _physSepLocal = Vector3.zero;
                if (_snapCo != null) StopCoroutine(_snapCo);
                _snapCo = StartCoroutine(SnapRoutine(_handRestLocal, _handRestRot, _handRestScale, false, -1f,
                    trackRest: true));
                return;
            }

            // Capture residual free offset from current pose (light freeroam leftover)
            var delta = transform.localPosition - _handRestLocal;
            if (delta.magnitude > FreeLeash)
                delta = delta.normalized * FreeLeash;
            _freeOffsetLocal = delta * 0.45f; // keep a little freeroam feel, then spring home
            AnimateSnap(_handRestLocal + _freeOffsetLocal, _handRestRot, _handRestScale, worldSpace: false);
        }

        public void AnimateSnap(Vector3 localPos, Quaternion localRot, Vector3 localScale,
            bool worldSpace = false, float duration = -1f)
        {
            if (_snapCo != null) StopCoroutine(_snapCo);
            _snapCo = StartCoroutine(SnapRoutine(localPos, localRot, localScale, worldSpace, duration));
        }

        IEnumerator SnapRoutine(Vector3 pos, Quaternion rot, Vector3 scale, bool worldSpace,
            float duration, bool trackRest = false)
        {
            var startP = worldSpace ? transform.position : transform.localPosition;
            var startR = worldSpace ? transform.rotation : transform.localRotation;
            var startS = transform.localScale;
            // Solid physical pace (not instant) — default from ArDiskMotion
            var dur = duration > 0f ? duration : ArDiskMotion.PadSnap;
            var u = 0f;
            while (u < 1f)
            {
                u += Mathf.Min(Time.unscaledDeltaTime, 1f / 20f) / dur;
                var e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u));
                if (trackRest)
                {
                    // the hand keeps writing the live slot (SetHandRest) while this runs
                    pos = _handRestLocal;
                    rot = _handRestRot;
                    scale = _handRestScale;
                }

                if (worldSpace)
                {
                    transform.position = Vector3.Lerp(startP, pos, e);
                    transform.rotation = Quaternion.Slerp(startR, rot, e);
                }
                else
                {
                    transform.localPosition = Vector3.Lerp(startP, pos, e);
                    transform.localRotation = Quaternion.Slerp(startR, rot, e);
                }

                transform.localScale = Vector3.Lerp(startS, scale, e);
                yield return null;
            }

            if (trackRest)
            {
                pos = _handRestLocal;
                rot = _handRestRot;
                scale = _handRestScale;
            }

            if (!worldSpace)
            {
                transform.localPosition = pos;
                transform.localRotation = rot;
            }
            else
            {
                transform.position = pos;
                transform.rotation = rot;
            }

            transform.localScale = scale;
            _snapCo = null;
        }

        /// <summary>
        /// Peel this card off the live disk magazine and fly it into the hand rest.
        /// The path re-samples the deck and hand every frame so a moving disk still
        /// reads as one card leaving the well.
        /// </summary>
        public void PlayDrawFromDeck(ArDuelDiskRig deck, Vector3 startLocalScale, float delay = 0f,
            int gatherCount = 1, int gatherIndex = 0)
        {
            IsDrawArriving = true;
            _drawDeck = deck;
            _gatherCount = Mathf.Max(1, gatherCount);
            _gatherIndex = Mathf.Clamp(gatherIndex, 0, _gatherCount - 1);
            _drawStartScale = startLocalScale.sqrMagnitude > 1e-6f ? startLocalScale : Vector3.one * 0.04f;
            if (delay > 0.001f)
            {
                transform.localPosition = _handRestLocal;
                transform.localRotation = _handRestRot;
                transform.localScale = Vector3.one * 0.001f;
            }
            else if (TrySampleDeck(out var p, out var r, out _))
            {
                transform.position = p;
                transform.rotation = r;
                transform.localScale = _drawStartScale;
            }

            RefreshArtFace(showFace: false);
            if (_snapCo != null) StopCoroutine(_snapCo);
            _snapCo = StartCoroutine(DrawFromDeckCo(delay));
        }

        /// <summary>Fallback: rest pose fade-in when a deck origin is not available.</summary>
        public void PlayFadeInAtRest(float delay = 0f)
        {
            IsDrawArriving = true;
            if (_snapCo != null) StopCoroutine(_snapCo);
            _snapCo = StartCoroutine(FadeInAtRestCo(delay));
        }

        IEnumerator DrawFromDeckCo(float delay)
        {
            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);
            if (this == null) yield break;

            TrySampleDeck(out var startP, out var startR, out _);
            transform.position = startP;
            transform.rotation = startR;
            transform.localScale = _drawStartScale;
            RefreshArtFace(showFace: false);

            var parent = transform.parent;
            var startS = _drawStartScale;

            // Battle City: top of the well is zone +Y. Slide along the holder (zone +X) toward the hand.
            // One card length, not a 0.22 m swipe. A gather stacks the packet on that same slide.
            const float holdDur = 0.32f;
            const float slideDur = 0.45f;
            var slideM = NpcCardHand.DrawSlideDistance(1f);
            var stack = (_gatherCount > 1 ? _gatherIndex : 0) * 0.0036f;

            Vector3 DeckUp(Quaternion r)
            {
                var up = r * Vector3.up;
                if (Vector3.Dot(up, Vector3.up) < 0f) up = -up;
                return up.sqrMagnitude > 1e-8f ? up.normalized : Vector3.up;
            }

            Vector3 SlideDir(Vector3 p, Quaternion r, Vector3 up)
            {
                var alongHolder = Vector3.ProjectOnPlane(r * Vector3.right, up);
                Vector3 toFan;
                if (parent != null) toFan = parent.TransformPoint(_handRestLocal) - p;
                else toFan = (_handRestLocal - p);
                var toFanFlat = Vector3.ProjectOnPlane(toFan, up);
                if (alongHolder.sqrMagnitude > 1e-8f)
                {
                    alongHolder.Normalize();
                    if (toFanFlat.sqrMagnitude > 1e-8f && Vector3.Dot(alongHolder, toFanFlat) < 0f)
                        alongHolder = -alongHolder;
                    return alongHolder;
                }
                if (toFanFlat.sqrMagnitude > 1e-8f) return toFanFlat.normalized;
                return Vector3.right;
            }

            TrySampleDeck(out var logStart, out var logR, out _);
            var logUp = DeckUp(logR);
            var logSlide = SlideDir(logStart, logR, logUp);
            var logSlideEnd = logStart + logUp * 0.008f + logSlide * slideM;
            Debug.Log(
                $"[WRLDZ AR] {WRLDZ.Core.WrldzBuild.Stamp} path=ArFloatingCard.DrawFromDeckCo " +
                $"start={logStart:F3} slideEnd={logSlideEnd:F3} slideDir={logSlide:F2}");

            var u = 0f;
            while (u < 1f)
            {
                if (this == null) yield break;
                u += Time.unscaledDeltaTime / holdDur;
                TrySampleDeck(out var p, out var r, out _);
                var up = DeckUp(r);
                transform.position = p + up * (0.006f + stack);
                transform.rotation = r;
                transform.localScale = startS;
                yield return null;
            }

            u = 0f;
            Vector3 lastSlide = logSlideEnd;
            while (u < 1f)
            {
                if (this == null) yield break;
                u += Time.unscaledDeltaTime / slideDur;
                var e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u));
                TrySampleDeck(out var p, out var r, out _);
                var up = DeckUp(r);
                var slide = SlideDir(p, r, up);
                var from = p + up * (0.008f + stack);
                var to = from + slide * slideM + up * 0.012f;
                lastSlide = to;
                transform.position = Vector3.Lerp(from, to, e);
                transform.rotation = Quaternion.Slerp(r, r * Quaternion.Euler(-18f, 0f, 0f), e);
                transform.localScale = startS;
                yield return null;
            }
            Debug.Log(
                $"[WRLDZ AR] {WRLDZ.Core.WrldzBuild.Stamp} path=ArFloatingCard.DrawFromDeckCo.slideDone pos={lastSlide:F3}");

            // 2) Travel: arc from the slid pose into the fan rest
            u = 0f;
            var travelDur = ArDiskMotion.DrawTravel;
            var flipped = false;
            while (u < 1f)
            {
                if (this == null) yield break;
                u += Time.unscaledDeltaTime / travelDur;
                var k = Mathf.Clamp01(u);
                var e = k * k * (3f - 2f * k);
                TrySampleDeck(out var p, out var r, out _);
                var up = DeckUp(r);
                var slide = SlideDir(p, r, up);
                var from = p + up * (0.020f + stack) + slide * slideM;
                Vector3 to;
                Quaternion endR;
                if (parent != null)
                {
                    to = parent.TransformPoint(_handRestLocal);
                    endR = parent.rotation * _handRestRot;
                }
                else
                {
                    to = _handRestLocal;
                    endR = _handRestRot;
                }

                var span = to - from;
                var arcH = Mathf.Clamp(span.magnitude * 0.28f, 0.08f, 0.22f);
                var mid = from + span * 0.45f + Vector3.up * arcH;
                transform.position = QuadBezier(from, mid, to, e);
                transform.rotation = Quaternion.Slerp(r * Quaternion.Euler(-18f, 0f, 0f), endR, e);
                transform.localScale = Vector3.Lerp(startS, _handRestScale, e);

                if (!flipped && e >= 0.58f)
                {
                    flipped = true;
                    RefreshArtFace(showFace: !KeepFaceHidden);
                }

                yield return null;
            }

            if (parent != null)
            {
                transform.localPosition = _handRestLocal;
                transform.localRotation = _handRestRot;
            }

            transform.localScale = _handRestScale;
            RefreshArtFace(showFace: !KeepFaceHidden);
            _freeOffsetLocal = Vector3.zero;
            IsDrawArriving = false;
            _snapCo = null;
        }

        bool TrySampleDeck(out Vector3 pos, out Quaternion rot, out Vector3 worldScale)
        {
            if (_drawDeck != null && _drawDeck.TryGetDrawOriginWorldPose(out pos, out rot, out worldScale))
                return true;
            pos = transform.position;
            rot = transform.rotation;
            worldScale = _drawStartScale;
            return false;
        }

        static Vector3 QuadBezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            var u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        IEnumerator FadeInAtRestCo(float delay)
        {
            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);
            if (this == null) yield break;
            transform.localPosition = _handRestLocal;
            transform.localRotation = _handRestRot;
            transform.localScale = _handRestScale * 0.82f;
            RefreshArtFace(showFace: !KeepFaceHidden);
            var u = 0f;
            while (u < 1f)
            {
                if (this == null) yield break;
                u += Time.unscaledDeltaTime / 0.28f;
                var e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u));
                transform.localScale = Vector3.Lerp(_handRestScale * 0.82f, _handRestScale, e);
                yield return null;
            }

            transform.localScale = _handRestScale;
            IsDrawArriving = false;
            _snapCo = null;
        }

        void OnDisable()
        {
            // Unity stops the coroutine with the object: clear the handle too, or the idle spring and the disk's
            // flush lock (both gated on IsSnapAnimating) stay off for good once the card is shown again
            if (_snapCo != null)
            {
                StopCoroutine(_snapCo);
                _snapCo = null;
            }

            if (!IsDrawArriving) return;
            IsDrawArriving = false;

            if (_hasRest && !IsLockedToZone)
            {
                transform.localPosition = _handRestLocal;
                transform.localRotation = _handRestRot;
                transform.localScale = _handRestScale;
                RefreshArtFace(showFace: !KeepFaceHidden);
            }
        }

        void Update()
        {
            var dt = Time.deltaTime;
            // Measure how fast this card is really moving (the layout, the hand and the drag all move it).
            // That velocity is what a collision has to carry: a fast card throws its neighbours, a slow one
            // only nudges them. Tracked before the guards, because a dragged card returns early below.
            var now = transform.localPosition;
            if (_hasPrevLocal && dt > 1e-5f)
            {
                var v = (now - _prevLocal) / dt;
                // a re-slot (draw, snap, layout rebuild) teleports the card: not a velocity
                if (v.magnitude > MaxKnockSpeed * 2f) _motionLocal = Vector3.zero;
                else _motionLocal = Vector3.Lerp(_motionLocal, v, 0.35f);
            }
            _prevLocal = now;
            _hasPrevLocal = true;

            if (IsLockedToZone || IsDragging || !_hasRest || IsDrawArriving) return;
            if (_snapCo != null) return;
            // in the hand's fan the hand places this card rigidly every LateUpdate (ArFloatingHand.Tick): a spring
            // here lagged its slot by a frame plus a 0.13 s time constant, and the per-card bob had the cards
            // sloshing against each other in a hand that is supposed to be holding them
            if (HeldByHand) return;

            // Soft spring toward rest + free offset (not glued)
            _freeOffsetLocal = Vector3.Lerp(_freeOffsetLocal, Vector3.zero, Time.deltaTime * 1.8f);
            var bob = Mathf.Sin(Time.time * 2.0f + _bobPhase) * 0.006f;
            _physSepLocal = Vector3.Lerp(_physSepLocal, Vector3.zero, Time.deltaTime * 6f);
            // a hit carries the card away, then drag and the spring bring it home
            _knockLocal += _knockVel * Time.deltaTime;
            _knockVel *= Mathf.Exp(-6.5f * Time.deltaTime);
            _knockLocal *= Mathf.Exp(-4.5f * Time.deltaTime);
            _spinDeg += _spinVel * Time.deltaTime;
            _spinVel *= Mathf.Exp(-5.0f * Time.deltaTime);
            _spinDeg *= Mathf.Exp(-3.0f * Time.deltaTime);
            if (_knockLocal.sqrMagnitude < 1e-10f) _knockLocal = Vector3.zero;
            if (Mathf.Abs(_spinDeg) < 0.05f) _spinDeg = 0f;
            var target = _handRestLocal + _freeOffsetLocal + _physSepLocal + _knockLocal + new Vector3(0f, bob, 0f);
            var k = 1f - Mathf.Exp(-IdleSpring * Time.deltaTime);
            transform.localPosition = Vector3.Lerp(transform.localPosition, target, k);
            var restRot = _spinDeg != 0f
                ? _handRestRot * Quaternion.AngleAxis(_spinDeg, Vector3.forward)
                : _handRestRot;
            transform.localRotation = Quaternion.Slerp(transform.localRotation, restRot, k);
            transform.localScale = Vector3.Lerp(transform.localScale, _handRestScale, k);
        }

        public void RefreshArtFace(bool showFace)
        {
            if (_mat == null) return;
            Texture tex;
            if (showFace && Card != null && Db != null)
            {
                var art = Db.GetArt(TokenArtCatalog.ResolveArtId(Card));
                tex = art != null ? art.texture : Texture2D.whiteTexture;
            }
            else
            {
                var back = WRLDZ.Presentation.StreamingSprite.CardBack()
                           ?? WRLDZ.Presentation.YgoCardFrames.CardBack()
                           ?? WRLDZ.Presentation.ImagineAssets.CardBackWrldz();
                tex = back != null ? back.texture : Texture2D.grayTexture;
            }

            if (_mat.HasProperty("_BaseMap")) _mat.SetTexture("_BaseMap", tex);
            if (_mat.HasProperty("_MainTex")) _mat.SetTexture("_MainTex", tex);
            var col = ArAnimePresentation.Expose(Color.white);
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", col);
            if (_mat.HasProperty("_Color")) _mat.SetColor("_Color", col);
        }

        /// <summary>Apply a world-space depenetration step (other cards treated as solids).</summary>
        public void AddWorldSeparation(Vector3 worldDelta)
        {
            if (worldDelta.sqrMagnitude < 1e-12f) return;
            transform.position += worldDelta;
            if (transform.parent != null)
                _physSepLocal += transform.parent.InverseTransformVector(worldDelta);
            else
                _physSepLocal += worldDelta;
        }

        /// <summary>How fast this card is moving right now, parent space (own motion plus impact).</summary>
        public Vector3 LocalVelocity => _motionLocal + _knockVel;

        /// <summary>World-space velocity, for the collision pass.</summary>
        public Vector3 WorldVelocity =>
            transform.parent != null ? transform.parent.TransformVector(LocalVelocity) : LocalVelocity;

        /// <summary>
        /// Take a hit: a push along <paramref name="worldDir"/> of magnitude <paramref name="speed"/>, plus a
        /// spin about the card's own normal whose sign comes from which side of the card was struck. Nothing
        /// is teleported — the card travels, tumbles and settles back into the fan.
        /// </summary>
        public void ApplyKnock(Vector3 worldDir, float speed, float spinSign)
        {
            if (!_hasRest || IsLockedToZone || IsDrawArriving) return;
            var local = transform.parent != null
                ? transform.parent.InverseTransformVector(worldDir)
                : worldDir;
            var v = Mathf.Clamp(speed, 0f, MaxKnockSpeed);
            _knockVel += local * v;
            _spinVel += Mathf.Clamp(spinSign, -1f, 1f) * v * SpinPerSpeedDeg;
        }
    }
}
