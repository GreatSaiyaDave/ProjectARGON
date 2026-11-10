using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Duel;
using WRLDZ.UI;
using WRLDZ.UI.MenuV6;

namespace WRLDZ.Presentation.ArInteraction
{
    /// <summary>
    /// Mr. Referobot referees from the sideline at midfield, on the M5 side (away from the
    /// Field zone, banished button and opponent glance by M1). His post is outside every
    /// spot a hologram can stand — both players' monsters, S/T, Field and Pendulum — so he
    /// never stands in the street. When the viewer walks up to him, or he would block the
    /// camera's view of a hologram, the opponent or midfield, he rolls to another post on
    /// the same sideline (never across the field) and returns once his home spot is clear.
    /// He faces the field the whole time — short moves are side-steps or back-pedals, only a long
    /// run turns him — and repositions in dead time, not while an attack or card is live.
    /// He rolls on one self-balancing wheel (<see cref="ReferobotWheelMotion"/>); where he looks and what he
    /// signals is <see cref="ReferobotOfficiating"/>. Mesh local +Z is his face.
    /// </summary>
    public class ReferobotWorldBody : MonoBehaviour
    {
        const float LineSeconds = 4.5f;

        /// <summary>Half his shoulder width — the body he keeps out of the way.</summary>
        const float BodyRadius = 0.35f;
        /// <summary>Gap between the widest hologram footprint and his shoulder.</summary>
        const float SidelineGap = 0.45f;
        /// <summary>How much further out the back-off posts are than the sideline posts.</summary>
        const float BackOffStep = 1.20f;
        /// <summary>Clearance kept from a camera sight line, on top of his body.</summary>
        const float SightGap = 0.20f;
        /// <summary>He steps away when the viewer comes this close (arena-local, flat).</summary>
        const float PersonalSpace = 1.10f;
        const float WalkSpeed = 1.05f;
        const float RunSpeed = 2.30f;
        const float RunWhenFartherThan = 1.40f;
        /// <summary>Speeding up and slowing down (m/s²), so starts and stops are not instant.</summary>
        const float Accel = 2.6f;
        const float Brake = 3.2f;
        /// <summary>Talk nod length when the rig has no talk clip (the wheel rig).</summary>
        const float TalkSeconds = 2.2f;
        const float TurnDegPerSecond = 360f;
        /// <summary>Farther than this he turns and runs; closer he side-steps facing the field.</summary>
        const float TurnAndFollowBeyond = 1.5f;
        /// <summary>Home has to stay clear this long before he walks back to it.</summary>
        const float ReturnHomeAfter = 1.25f;
        /// <summary>While the arena is still anchoring he lands on his post instead of walking.</summary>
        const float SnapForSeconds = 1.0f;

        /// <summary>
        /// Sideline posts as fractions of the S/T row depth, home (midfield) first. No post at
        /// the player's own end: that end of the M5 sideline carries the You LP plate.
        /// </summary>
        static readonly float[] PostDepths = { 0f, 0.5f, 1f, -0.5f };

        internal static int PostCount => PostDepths.Length * 2;

        /// <summary>Nearest a zone centre may be to a post: his body plus the widest standing art.</summary>
        internal static float ZoneClearance => BodyRadius + HoloHalfWidth;

        RectTransform _captionRoot;
        Text _caption;
        float _hideAt;
        ReferobotActor _actor;
        ArArenaHologramManager _arena;
        float _talkLeft;
        float _snapUntil;
        int _post;
        float _homeClearSince = -1f;
        ReferobotOfficiating _officiating;
        ReferobotWheelMotion _wheel;
        DuelEngine _engine;
        float _speed;

        public static ReferobotWorldBody Ensure(Transform arenaRoot, int layer)
        {
            if (arenaRoot == null) return null;
            var existing = arenaRoot.Find("MrReferobotBody");
            if (existing != null)
            {
                var have = existing.GetComponent<ReferobotWorldBody>();
                if (have != null) return have;
                return existing.gameObject.AddComponent<ReferobotWorldBody>();
            }

            var actor = ReferobotActor.TryCreate(arenaRoot, layer);
            if (actor != null)
                return actor.gameObject.AddComponent<ReferobotWorldBody>();

            var go = FreeModelCatalog.SpawnReferobot(arenaRoot, layer);
            if (go == null) return null;
            return go.AddComponent<ReferobotWorldBody>();
        }

        /// <summary>Follow <paramref name="engine"/>'s turns, attacks and verdict.</summary>
        public void Bind(DuelEngine engine)
        {
            _engine = engine;
            _officiating?.Bind(engine);
        }

        void OnEnable()
        {
            MrReferobot.LineSpoken += OnLine;
            MrReferobot.IllegalCalled += OnIllegal;
        }

        void OnDisable()
        {
            MrReferobot.LineSpoken -= OnLine;
            MrReferobot.IllegalCalled -= OnIllegal;
        }

        void Start()
        {
            _actor = GetComponent<ReferobotActor>();
            _arena = GetComponentInParent<ArArenaHologramManager>();
            _snapUntil = Time.time + SnapForSeconds;
            _actor?.Play("idle", true);
            _officiating = new ReferobotOfficiating(transform, _arena);
            _officiating.Bind(_engine);
            _wheel = ReferobotWheelMotion.TryCreate(transform);
            EnsureCaption();
        }

        void OnIllegal() => _officiating?.CallIllegal();

        void OnLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            EnsureCaption();
            if (_captionCosmos)
            {
                // Q9e: shown, worded, then fitted. Q9f: under the VS sting it waits, and FaceCaption shows it after
                if (_captionRoot != null) _captionRoot.gameObject.SetActive(true);
                if (_caption != null) _caption.text = line;
                FitCosmosCaption();
                _stingHid = StingUp && _captionRoot != null;
                if (_stingHid) _captionRoot.gameObject.SetActive(false);
            }
            else
            {
                if (_caption != null) _caption.text = line;
                if (_captionRoot != null) _captionRoot.gameObject.SetActive(true);
            }

            _hideAt = Time.time + LineSeconds;
            if (_wheel != null)
            {
                _talkLeft = TalkSeconds;
            }
            else if (_actor != null)
            {
                _actor.Play("talk", false);
                _talkLeft = _actor.ClipLength("talk");
            }
        }

        void LateUpdate()
        {
            var cam = ArStageView.FindCamera(transform);
            var haveCam = cam != null && transform.parent != null;
            var camLocal = haveCam ? transform.parent.InverseTransformPoint(cam.transform.position) : Vector3.zero;

            ChoosePost(haveCam, camLocal);
            var speed = MoveToward(Post(_post));
            DriveClips(speed);
            _officiating?.Tick(Time.deltaTime);

            if (_captionRoot == null) return;
            if (_captionCosmos && StingUp)
            {
                // Q9f: the VS sting is on screen: the caption steps aside (it sat on the sting's rim under the crest and
                // said the sting's own line) and its line's time waits, so the line shows again once the sting is gone
                if (Time.time <= _hideAt)
                {
                    _hideAt += Time.deltaTime;
                    if (_captionRoot.gameObject.activeSelf) _stingHid = true;
                }

                _captionRoot.gameObject.SetActive(false);
                return;
            }

            if (Time.time > _hideAt)
            {
                _stingHid = false;
                _captionRoot.gameObject.SetActive(false);
                return;
            }

            if (_stingHid)
            {
                _stingHid = false;
                _captionRoot.gameObject.SetActive(true);
            }

            // Q9e: refit when the face or the screen changed
            if (_captionCosmos && _caption != null && (_caption.font != _fitFont || !MenuAspect.IsLandscape != _fitPort))
                FitCosmosCaption();
            if (cam == null) return;
            if (_captionCosmos) ReadableScale(cam);
            var toCam = _captionRoot.position - cam.transform.position;
            if (toCam.sqrMagnitude > 0.0001f)
                _captionRoot.rotation = Quaternion.LookRotation(toCam, Vector3.up);
        }

        // ── Where to stand ──────────────────────────────────────────────────

        /// <summary>M5 side of the player's field: +1 = arena +X.</summary>
        static float HomeSide => ArPlaymatLayout.PlayerColumnSign;

        /// <summary>
        /// Arena-local post. 0..3 are the sideline (midfield, toward the opponent, the
        /// opponent's S/T end, toward the player); 4..7 are the same depths backed off.
        /// </summary>
        internal static Vector3 Post(int index)
        {
            var side = HomeSide;
            var backOff = index >= PostDepths.Length ? BackOffStep : 0f;
            var x = side * (FieldEdge(side) + BodyRadius + SidelineGap + backOff);
            var z = PostDepths[index % PostDepths.Length] * ArPlaymatLayout.LiveSpellTrapRowFromMid;
            return new Vector3(x, 0f, z);
        }

        /// <summary>
        /// Outermost arena-local X (times <paramref name="side"/>) any hologram can reach on
        /// that side: every zone of both players plus half the widest standing art.
        /// </summary>
        static float FieldEdge(float side)
        {
            var edge = 0f;
            for (var zone = 0; zone < 5; zone++)
            {
                edge = Mathf.Max(edge, side * ArPlaymatLayout.MonsterArenaLocal(zone, true).x);
                edge = Mathf.Max(edge, side * ArPlaymatLayout.MonsterArenaLocal(zone, false).x);
                edge = Mathf.Max(edge, side * ArPlaymatLayout.SpellTrapArenaLocal(zone, true).x);
                edge = Mathf.Max(edge, side * ArPlaymatLayout.SpellTrapArenaLocal(zone, false).x);
            }

            edge = Mathf.Max(edge, side * ArPlaymatLayout.FieldSpellArenaLocal(true).x);
            edge = Mathf.Max(edge, side * ArPlaymatLayout.FieldSpellArenaLocal(false).x);
            edge = Mathf.Max(edge, side * ArPlaymatLayout.PendulumArenaLocal(0).x);
            edge = Mathf.Max(edge, side * ArPlaymatLayout.PendulumArenaLocal(1).x);
            return edge + HoloHalfWidth;
        }

        static float HoloHalfWidth =>
            Mathf.Max(CardArtFocus.MonsterArtworkScale.x, ArArenaCardVisual.CardPlateLong) * 0.5f *
            ArPlaymatLayout.LiveHoloScale;

        /// <summary>
        /// Stay on the current post unless something needs it; go home once home has been
        /// clear for <see cref="ReturnHomeAfter"/>.
        /// </summary>
        void ChoosePost(bool haveCam, Vector3 cam)
        {
            var here = transform.localPosition;
            if (_post != 0)
            {
                if (Obstructions(Post(0), haveCam, cam) == 0)
                {
                    if (_homeClearSince < 0f) _homeClearSince = Time.time;
                    // Reposition in dead time, not while an attack or card is live.
                    if (Time.time - _homeClearSince >= ReturnHomeAfter &&
                        (_officiating == null || !_officiating.PlayIsLive))
                    {
                        _post = 0;
                        _homeClearSince = -1f;
                    }
                }
                else
                {
                    _homeClearSince = -1f;
                }
            }

            if (Obstructions(Post(_post), haveCam, cam) == 0) return;

            var best = _post;
            var bestHits = int.MaxValue;
            var bestCost = float.MaxValue;
            for (var i = 0; i < PostCount; i++)
            {
                var post = Post(i);
                var hits = Obstructions(post, haveCam, cam);
                var cost = FlatDistance(here, post) +
                           0.6f * Mathf.Abs(PostDepths[i % PostDepths.Length]) +
                           (i >= PostDepths.Length ? 0.8f : 0f);
                // Do not walk past the viewer he is getting away from.
                if (haveCam &&
                    FlatSegmentDistance(here, post, cam) < Mathf.Min(FlatDistance(here, cam), PersonalSpace) - 0.05f)
                    cost += 2f;
                if (hits < bestHits || (hits == bestHits && cost < bestCost))
                {
                    best = i;
                    bestHits = hits;
                    bestCost = cost;
                }
            }

            _post = best;
            _homeClearSince = -1f;
        }

        /// <summary>How many things standing at <paramref name="post"/> would get in the way of.</summary>
        int Obstructions(Vector3 post, bool haveCam, Vector3 cam)
        {
            var hits = 0;
            if (haveCam)
            {
                if (FlatDistance(post, cam) < PersonalSpace) hits++;
                // Midfield and the opponent stay in view even before anything is summoned.
                if (BlocksSight(cam, Vector3.zero, 0f, post)) hits++;
                var opp = new Vector3(ArPlaymatLayout.OppHoloX, 0f,
                    ArPlaymatLayout.LiveSpellTrapRowFromMid + ArPlaymatLayout.LiveStandOff);
                if (BlocksSight(cam, opp, BodyRadius, post)) hits++;
            }

            if (_arena != null)
            {
                hits += HologramObstructions(_arena.MonsterPlane, post, haveCam, cam);
                hits += HologramObstructions(_arena.SpellTrapPlane, post, haveCam, cam);
            }

            return hits;
        }

        int HologramObstructions(Transform plane, Vector3 post, bool haveCam, Vector3 cam)
        {
            if (plane == null || transform.parent == null) return 0;
            var hits = 0;
            var half = HoloHalfWidth;
            for (var i = 0; i < plane.childCount; i++)
            {
                var holo = plane.GetChild(i);
                if (!holo.gameObject.activeInHierarchy) continue;
                var at = transform.parent.InverseTransformPoint(holo.position);
                // A hologram sliding past (presentations, removals) — give it room.
                if (FlatDistance(post, at) < BodyRadius + SightGap + half) hits++;
                if (haveCam && BlocksSight(cam, at, half, post)) hits++;
            }

            return hits;
        }

        /// <summary>
        /// True when a body at <paramref name="post"/> sits inside the view cone from
        /// <paramref name="eye"/> to a target of <paramref name="targetHalfWidth"/> (flat XZ).
        /// </summary>
        static bool BlocksSight(Vector3 eye, Vector3 target, float targetHalfWidth, Vector3 post)
        {
            var a = new Vector2(eye.x, eye.z);
            var ab = new Vector2(target.x, target.z) - a;
            var len2 = ab.sqrMagnitude;
            if (len2 < 1e-6f) return false;
            var q = new Vector2(post.x, post.z);
            var t = Vector2.Dot(q - a, ab) / len2;
            // Behind the viewer, or behind what they are looking at.
            if (t <= 0f || t >= 1f) return false;
            var miss = (a + ab * t - q).magnitude;
            return miss < BodyRadius + SightGap + targetHalfWidth * t;
        }

        /// <summary>Closest flat distance from <paramref name="p"/> to the path a→b.</summary>
        static float FlatSegmentDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            var a2 = new Vector2(a.x, a.z);
            var ab = new Vector2(b.x, b.z) - a2;
            var q = new Vector2(p.x, p.z);
            var len2 = ab.sqrMagnitude;
            var t = len2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(q - a2, ab) / len2);
            return (a2 + ab * t - q).magnitude;
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            var dx = a.x - b.x;
            var dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ── Getting there ───────────────────────────────────────────────────

        /// <summary>Walk (or run) to the post; returns ground speed for the clips.</summary>
        float MoveToward(Vector3 target)
        {
            var from = transform.localPosition;
            var gap = FlatDistance(from, target);
            // Opening placement, or the disk moved to the other arm and flipped his sideline:
            // land directly instead of walking through the holograms.
            var snap = Time.time < _snapUntil || Mathf.Sign(from.x) != Mathf.Sign(target.x);
            float speed;
            Vector3 to;
            if (snap)
            {
                to = target;
                speed = 0f;
                _speed = 0f;
                // A landing is not a roll: no lean or wheel spin from the jump.
                _wheel?.Settle();
            }
            else
            {
                // Speed up and brake smoothly, arriving at rest on the post.
                var pace = gap > RunWhenFartherThan ? RunSpeed : WalkSpeed;
                var canStopFrom = Mathf.Sqrt(2f * Brake * gap);
                var wantSpeed = Mathf.Min(pace, canStopFrom);
                _speed = Mathf.MoveTowards(_speed, wantSpeed, (wantSpeed > _speed ? Accel : Brake) * Time.deltaTime);
                if (gap < 0.002f) _speed = 0f;
                to = Vector3.MoveTowards(from, target, _speed * Time.deltaTime);
                speed = Time.deltaTime > 0f ? FlatDistance(from, to) / Time.deltaTime : 0f;
            }

            transform.localPosition = to;

            // Never turn his back on play: short moves side-step / back-pedal with the chest on the
            // field; only a long run turns him toward travel (the head keeps watching either way).
            var field = FieldFacing(to);
            var travel = new Vector3(target.x - to.x, 0f, target.z - to.z);
            var face = field;
            if (!snap && travel.sqrMagnitude > 0.0004f)
            {
                var step = gap > TurnAndFollowBeyond ? travel.normalized : travel.normalized + field * 1.2f;
                if (step.sqrMagnitude > 1e-4f) face = step.normalized;
            }

            var want = Quaternion.LookRotation(face, Vector3.up);
            transform.localRotation = snap
                ? want
                : Quaternion.RotateTowards(transform.localRotation, want, TurnDegPerSecond * Time.deltaTime);
            return speed;
        }

        /// <summary>
        /// Square to the field so both duelists stay in view, turned part way toward the duelist whose
        /// turn it is. The head does the rest of the looking.
        /// </summary>
        Vector3 FieldFacing(Vector3 at)
        {
            var look = Vector3.zero;
            if (_officiating != null && _officiating.TryGetBodyFocus(out var focus, out var share))
                look = Vector3.Lerp(look, focus, share);
            var face = new Vector3(look.x - at.x, 0f, look.z - at.z);
            return face.sqrMagnitude > 1e-4f ? face.normalized : new Vector3(-Mathf.Sign(at.x), 0f, 0f);
        }

        void DriveClips(float speed)
        {
            if (_wheel != null)
            {
                // Rolling rig: no clips, the wheel, lean and balance are procedural.
                if (_talkLeft > 0f) _talkLeft -= Time.deltaTime;
                _wheel.Tick(Time.deltaTime, _talkLeft > 0f);
                return;
            }

            if (_actor == null) return;
            if (_talkLeft > 0f)
            {
                _talkLeft -= Time.deltaTime;
                _actor.Play("talk", false);
                return;
            }

            if (speed > (WalkSpeed + RunSpeed) * 0.5f) _actor.Play("run", true);
            else if (speed > 0.06f) _actor.Play("walk", true);
            else _actor.Play("idle", true);
        }

        // ── Caption ─────────────────────────────────────────────────────────

        /// <summary>The caption canvas: its centre over his origin, its scale (canvas units to his local units), its box.</summary>
        const float CaptionY = 1.68f;
        const float CaptionScale = 0.00115f;
        const float CaptionBoxW = 920f, CaptionBoxH = 150f;

        // Q9e: the universe caption, in canvas units. The em is CaptionFont units; the wrap measure is the legacy box width
        // (14.4 em: every scripted line fits in three lines, Q9f: in the display face too, the widest at 14.2 em). Pads and
        // chamfer are stage px (the status strip's 18 px pad, the toast's 8 px chamfer), turned into canvas units by the
        // caption's units per stage px.
        const int CaptionFont = 64;
        const int CaptionMaxLines = 3;
        const float CaptionPadX = 18f, CaptionPadY = 12f, CaptionChamfer = 8f;
        static readonly Vector2 PortStage = new(1080f, 2340f);
        static TextGenerator _captionGen;

        bool _captionCosmos;
        CosmosPlate _captionSlate;
        Font _fitFont;
        bool _fitPort;
        /// <summary>Q9f: the VS sting hid the caption while its line was still up (it shows again after).</summary>
        bool _stingHid;

        /// <summary>Q9f: the VS sting is on screen (DuelUI.VsStingUntil is 0 when it is not).</summary>
        static bool StingUp => Time.unscaledTime < WRLDZ.UI.DuelUI.VsStingUntil;

        void EnsureCaption()
        {
            var cosmos = DuelCosmos.On;
            if (_captionRoot != null)
            {
                if (cosmos == _captionCosmos) return;
                // Q9e: the universe was switched on or off: rebuild in the other look
                if (Application.isPlaying) Destroy(_captionRoot.gameObject);
                else DestroyImmediate(_captionRoot.gameObject);
                _captionRoot = null;
                _caption = null;
                _captionSlate = null;
                _stingHid = false;
            }

            if (cosmos)
            {
                EnsureCosmosCaption();
                return;
            }

            _captionCosmos = false;
            var go = new GameObject("Line", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            _captionRoot = go.GetComponent<RectTransform>();
            _captionRoot.sizeDelta = new Vector2(CaptionBoxW, CaptionBoxH);
            _captionRoot.localScale = Vector3.one * CaptionScale;
            _captionRoot.localPosition = new Vector3(0f, CaptionY, 0f);
            ApplyLayer(go);

            var textGo = new GameObject("Words", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            var tr = textGo.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;
            _caption = textGo.GetComponent<Text>();
            _caption.font = WrldzType.Body();
            _caption.fontSize = 64;
            _caption.fontStyle = FontStyle.Bold;
            _caption.alignment = TextAnchor.MiddleCenter;
            _caption.color = new Color(0.96f, 0.93f, 0.84f, 1f);
            _caption.horizontalOverflow = HorizontalWrapMode.Wrap;
            _caption.verticalOverflow = VerticalWrapMode.Truncate;
            _caption.raycastTarget = false;
            _caption.text = "";
            ApplyLayer(textGo);
            go.SetActive(false);
        }

        /// <summary>
        /// Q9e: the caption in the universe lettering, on a small glass slate with the gold rim sized to the words. The whole
        /// line shows: it wraps, shrinks only past three lines and is never cut. The slate's bottom stays where the legacy
        /// box's bottom was, over his head. Q9f: one face for every line, the display face, flat cream, as written (manga
        /// speech lettering, its figures read right), not the caption face switching to the display face on a digit.
        /// </summary>
        void EnsureCosmosCaption()
        {
            var go = new GameObject("Line", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            _captionRoot = go.GetComponent<RectTransform>();
            _captionRoot.pivot = new Vector2(.5f, 0f);
            _captionRoot.sizeDelta = new Vector2(CaptionBoxW, CaptionBoxH);
            _captionRoot.localScale = Vector3.one * CaptionScale;
            _captionRoot.localPosition = new Vector3(0f, CaptionY - CaptionBoxH * .5f * CaptionScale, 0f);

            var slateGo = new GameObject("Slate", typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmosPlate));
            slateGo.transform.SetParent(go.transform, false);
            _captionSlate = slateGo.GetComponent<CosmosPlate>();
            _captionSlate.Look = CosmosPlate.Style.Glass;
            _captionSlate.Chamfer = CaptionChamfer;
            _captionSlate.raycastTarget = false;

            var textGo = new GameObject("Words", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            _caption = textGo.GetComponent<Text>();
            _caption.text = "";
            _caption.alignment = TextAnchor.MiddleCenter;
            _caption.raycastTarget = false;
            var key = AnimeType.KeySub * CaptionFont / CosmosPaint.CaptionSize(!MenuAspect.IsLandscape);
            AnimeType.Title(_caption, CaptionFont, key, tracking: 0f, upper: false, noBands: true);
            if (_caption.font == null) _caption.font = WrldzType.Body();
            _caption.horizontalOverflow = HorizontalWrapMode.Wrap;
            _caption.verticalOverflow = VerticalWrapMode.Overflow;
            _caption.resizeTextForBestFit = false;
            ApplyLayer(go);
            _captionCosmos = true;
            _fitFont = null;
            go.SetActive(false);
        }

        /// <summary>
        /// Q9e: wraps the words at the box width, steps the size down only past three lines (to 60 %; past that it runs on,
        /// never cut), and sizes the slate to the widest line and the lines plus the pads. Q9f: measured in the display face;
        /// the lines are then balanced: the narrowest measure that keeps the line count, so they run even and the last one is
        /// never a lone word ("Arena sealed. / Disks linked. IT'S / TIME TO DUEL!", not "… IT'S TIME TO / DUEL!").
        /// </summary>
        void FitCosmosCaption()
        {
            var t = _caption;
            if (t == null || _captionRoot == null || t.font == null) return;
            var port = !MenuAspect.IsLandscape;
            var k = CaptionFont / (float)CosmosPaint.CaptionSize(port);   // canvas units per stage px
            var words = t.text ?? "";
            var gen = _captionGen ??= new TextGenerator();
            var ppu = Mathf.Max(.01f, t.pixelsPerUnit);
            var min = Mathf.RoundToInt(CaptionFont * .6f);
            var size = CaptionFont;
            float textH;
            while (true)
            {
                t.fontSize = size;
                textH = gen.GetPreferredHeight(words, WrapAt(t, CaptionBoxW)) / ppu;
                if (gen.lineCount <= CaptionMaxLines || size <= min) break;
                size = Mathf.Max(min, size - 2);
            }

            // Q9f: balance the lines (12 halvings of the box: under a quarter of a canvas unit)
            var lines = gen.lineCount;
            var wrapW = CaptionBoxW;
            if (lines > 1)
            {
                float lo = 0f, hi = CaptionBoxW;
                for (var i = 0; i < 12; i++)
                {
                    var mid = (lo + hi) * .5f;
                    gen.Populate(words, WrapAt(t, mid));
                    if (gen.lineCount <= lines) hi = mid;
                    else lo = mid;
                }

                wrapW = hi;
                textH = gen.GetPreferredHeight(words, WrapAt(t, wrapW)) / ppu;
            }

            var textW = Mathf.Min(wrapW, WidestLine(gen, words) / ppu);
            if (textW <= 0f) textW = wrapW;
            var w = textW + 2f * CaptionPadX * k;
            var h = textH + 2f * CaptionPadY * k;
            _captionRoot.sizeDelta = new Vector2(w, h);

            var tr = t.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(.5f, .5f);
            tr.anchoredPosition = Vector2.zero;
            tr.sizeDelta = new Vector2(wrapW, textH);
            // the keyline and (Q9f) the display face's drop follow the size, as AnimeType.Title sets them
            var keyPx = AnimeType.KeySub * k * size / CaptionFont;
            if (t.TryGetComponent(out InkKeyline key)) key.Set(AnimeType.Ink, keyPx);
            foreach (var drop in t.GetComponents<Shadow>())
                if (drop.GetType() == typeof(Shadow))
                    drop.effectDistance = new Vector2(keyPx * .6f, -keyPx * 1.3f);

            if (_captionSlate != null)
            {
                // the plate's own units are stage px, so its chamfer, rim and inner line match the duel's toasts
                var sr = _captionSlate.rectTransform;
                sr.anchorMin = sr.anchorMax = new Vector2(.5f, .5f);
                sr.anchoredPosition = Vector2.zero;
                sr.localScale = Vector3.one * k;
                sr.sizeDelta = new Vector2(w / k, h / k);
                _captionSlate.SetVerticesDirty();
            }

            _fitFont = t.font;
            _fitPort = port;
        }

        /// <summary>Q9f: the caption's generation settings wrapping at <paramref name="width"/> canvas units, never cut.</summary>
        static TextGenerationSettings WrapAt(Text t, float width)
        {
            var set = t.GetGenerationSettings(new Vector2(width, 0f));
            set.horizontalOverflow = HorizontalWrapMode.Wrap;
            set.verticalOverflow = VerticalWrapMode.Overflow;
            return set;
        }

        /// <summary>Q9e: the widest laid-out line (generator px), from its first to its last visible glyph.</summary>
        static float WidestLine(TextGenerator gen, string words)
        {
            var lines = gen.lines;
            var chars = gen.characters;
            var n = Mathf.Min(chars.Count, words.Length);
            var widest = 0f;
            for (var l = 0; l < lines.Count; l++)
            {
                var from = Mathf.Max(0, lines[l].startCharIdx);
                var to = Mathf.Min(n, l + 1 < lines.Count ? lines[l + 1].startCharIdx : n);
                float x0 = float.MaxValue, x1 = float.MinValue;
                for (var i = from; i < to; i++)
                {
                    if (char.IsWhiteSpace(words[i])) continue;
                    var c = chars[i];
                    x0 = Mathf.Min(x0, c.cursorPos.x);
                    x1 = Mathf.Max(x1, c.cursorPos.x + c.charWidth);
                }

                if (x1 > x0) widest = Mathf.Max(widest, x1 - x0);
            }

            return widest;
        }

        /// <summary>
        /// Q9e: from the player's camera the caption's em never reads smaller than the universe's caption size
        /// (CosmosPaint.CaptionSize stage px, the stage fitted to the screen as the duel canvases are). Nearer, it keeps its
        /// authored world size. The stage view fills the screen, so a share of the view's height is a share of the screen's.
        /// </summary>
        void ReadableScale(Camera cam)
        {
            var parent = _captionRoot.parent;
            var em = CaptionFont * CaptionScale * (parent != null ? Mathf.Abs(parent.lossyScale.y) : 1f);
            var mul = 1f;
            var at = _captionRoot.position;
            var a = cam.WorldToViewportPoint(at);
            if (a.z > 0f && em > 0f)
            {
                var seen = Mathf.Abs(cam.WorldToViewportPoint(at + cam.transform.up * em).y - a.y);
                var surface = MenuAspect.Surface;
                var port = !MenuAspect.IsLandscape;
                var stage = port ? PortStage : MenuAspect.LandStage;
                var fit = Mathf.Min(surface.x / stage.x, surface.y / stage.y);
                var want = CosmosPaint.CaptionSize(port) * fit / Mathf.Max(1f, surface.y);
                if (seen > 1e-6f) mul = Mathf.Max(1f, want / seen);
            }

            _captionRoot.localScale = Vector3.one * (CaptionScale * mul);
        }

        void ApplyLayer(GameObject go)
        {
            go.layer = gameObject.layer;
            foreach (Transform t in go.transform)
                ApplyLayer(t.gameObject);
        }
    }
}
