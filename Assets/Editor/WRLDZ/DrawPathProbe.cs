using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using WRLDZ.Presentation.ArInteraction;

namespace WRLDZ.EditorTools
{
    /// <summary>
    /// Batch proof of the 1220 opponent draw: right hand from in front / over the well,
    /// a one-card slide out of the magazine toward the left hand, then a held-card lift,
    /// with the 1219 disk still a visible plate on the forearm (not parented to the bone).
    /// Run: Unity -batchmode -executeMethod WRLDZ.EditorTools.DrawPathProbe.Run
    /// Writes DRAW_PATH_OUT (default renders/draw-path).
    /// </summary>
    public static class DrawPathProbe
    {
        public static void Run()
        {
            var dir = System.Environment.GetEnvironmentVariable("DRAW_PATH_OUT");
            if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("renders/draw-path");
            Directory.CreateDirectory(dir);
            var log = new StringBuilder();
            var ok = true;
            try
            {
                ok = Prove(dir, log);
            }
            catch (System.Exception e)
            {
                ok = false;
                log.AppendLine("EXCEPTION " + e);
            }
            var text = log.ToString();
            File.WriteAllText(Path.Combine(dir, "probe.txt"), text);
            Debug.Log(text);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Prove(string dir, StringBuilder log)
        {
            var prefab = Resources.Load<GameObject>("WRLDZ/Avatar3D/argon_base_male");
            if (prefab == null)
            {
                log.AppendLine("FAIL no argon_base_male");
                return false;
            }

            var body = Object.Instantiate(prefab);
            body.name = "DrawPathBody";
            body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            body.transform.localScale = Vector3.one;
            var anim = body.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman)
            {
                log.AppendLine("FAIL animator");
                return false;
            }

            var lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lFore = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rFore = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (lUpper == null || lFore == null || lHand == null || rUpper == null || rFore == null || rHand == null)
            {
                log.AppendLine("FAIL missing arm bones");
                return false;
            }

            var facing = Vector3.forward;
            var right = Vector3.right;
            var armLen = (lFore.position - lUpper.position).magnitude + (lHand.position - lFore.position).magnitude;
            var yaw = 48f * Mathf.Deg2Rad;
            var rise = 14f * Mathf.Deg2Rad;
            var along = (right * Mathf.Cos(yaw) + facing * Mathf.Sin(yaw)) * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise);
            along.Normalize();
            var leftPos = lUpper.position + along * (armLen * 0.78f);
            var leftHint = lUpper.position - along * (0.26f) - Vector3.up * 0.06f;
            var handBack = Vector3.ProjectOnPlane(Vector3.up + facing * 0.55f, along).normalized;
            var leftRot = Quaternion.LookRotation(handBack, along);
            TwoBone(lUpper, lFore, lHand, leftPos, leftHint, leftRot, 1f);

            var stage = new GameObject("DrawPathStage").transform;
            var rig = ArDuelDiskRig.Create(stage, false, 0, Color.white);
            var worn = NpcDuelDisk.Wear(stage, rig, 0, 1f);
            if (worn == null || rig == null)
            {
                log.AppendLine("FAIL no worn disk");
                return false;
            }
            var plateCanon = leftRot;
            worn.Tick(lFore, lHand, plateCanon, 0f);
            if (!rig.TryGetDrawOriginWorldPose(out var deckTop, out var deckRot, out _))
            {
                log.AppendLine("FAIL no draw origin");
                return false;
            }

            var well = NpcCardHand.MeasureDrawWell(deckTop, deckRot, facing, lHand.position, true, 1f);
            var over = Vector3.Dot(well.Approach - well.Press, well.DeckUp);
            var front = Vector3.Dot(well.Approach - well.Press, facing);
            var slideAlong = Vector3.Dot(well.SlideEnd - well.Press, well.SlideDir);
            var slideUp = Vector3.Dot(well.SlideEnd - well.Press, well.DeckUp);
            var toHand = Vector3.ProjectOnPlane(lHand.position - deckTop, well.DeckUp);
            var towardHand = toHand.sqrMagnitude < 1e-8f || Vector3.Dot(well.SlideDir, toHand.normalized) > 0.5f;
            var hint = NpcCardHand.DrawElbowHint(well.Press, facing, right, 1f);
            var hintFront = Vector3.Dot(hint - well.Press, facing);
            var hintUp = Vector3.Dot(hint - well.Press, Vector3.up);

            log.AppendLine("deckTop=" + deckTop.ToString("F3") + " press=" + well.Press.ToString("F3")
                + " approach=" + well.Approach.ToString("F3") + " slideEnd=" + well.SlideEnd.ToString("F3"));
            log.AppendLine("over=" + over.ToString("F3") + " front=" + front.ToString("F3")
                + " slideM=" + well.SlideMeters.ToString("F3") + " slideAlong=" + slideAlong.ToString("F3")
                + " slideUp=" + slideUp.ToString("F3")
                + " towardHand=" + towardHand
                + " hintFront=" + hintFront.ToString("F3") + " hintUp=" + hintUp.ToString("F3"));

            var cardLong = ArDeckWellCards.Width;
            var pathOk = over > 0.20f && front > 0.12f
                && well.SlideMeters > cardLong * 0.5f && well.SlideMeters < cardLong * 1.2f
                && slideAlong > cardLong * 0.5f && Mathf.Abs(slideUp) < 0.02f
                && towardHand && hintFront > 0.10f && hintUp > 0.04f;
            log.AppendLine(pathOk ? "PASS draw path" : "FAIL draw path");

            var parentBone = rig.transform.IsChildOf(lFore);
            var parts = 0;
            var drawing = 0;
            Bounds kit = default;
            var haveKit = false;
            foreach (var mr in rig.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null || !mr.gameObject.name.StartsWith("DiskPart:")) continue;
                parts++;
                if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                drawing++;
                if (!haveKit) { kit = mr.bounds; haveKit = true; }
                else kit.Encapsulate(mr.bounds);
            }
            var wristDist = haveKit ? Vector3.Distance(kit.center, lHand.position) : 99f;
            var diskOk = !parentBone && drawing == parts && parts > 0 && haveKit
                && wristDist < 0.55f && kit.size.magnitude > 0.15f && kit.size.magnitude < 3f;
            log.AppendLine("disk parentBone=" + parentBone + " parts=" + drawing + "/" + parts
                + " wristDist=" + wristDist.ToString("F3")
                + (haveKit ? " size=" + kit.size.ToString("F3") : "")
                + (diskOk ? " PASS disk" : " FAIL disk"));

            var unlit = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            if (unlit.HasProperty("_BaseColor")) unlit.SetColor("_BaseColor", new Color(0.92f, 0.9f, 0.82f));
            else unlit.color = new Color(0.92f, 0.9f, 0.82f);
            var card = GameObject.CreatePrimitive(PrimitiveType.Cube);
            card.name = "DrawCard";
            Object.DestroyImmediate(card.GetComponent<Collider>());
            card.GetComponent<Renderer>().sharedMaterial = unlit;
            var longSide = Mathf.Max(0.04f, cardLong);
            card.transform.localScale = new Vector3(longSide * 0.15f, 0.004f, longSide);

            PoseHand(rUpper, rFore, rHand, well.Approach, NpcCardHand.DrawElbowHint(well.Approach, facing, right, 1f), well.DeckUp, well.SlideDir);
            card.transform.SetPositionAndRotation(well.Approach, Quaternion.LookRotation(well.SlideDir, well.DeckUp));
            Shoot(Path.Combine(dir, "1220-approach.png"), well.Press, body);
            var approachReach = Vector3.Distance(rHand.position, well.Approach);
            log.AppendLine("approach handDist=" + approachReach.ToString("F3"));

            PoseHand(rUpper, rFore, rHand, well.Press, hint, well.DeckUp, well.SlideDir);
            card.transform.SetPositionAndRotation(well.Press, Quaternion.LookRotation(well.SlideDir, well.DeckUp));
            Shoot(Path.Combine(dir, "1220-press.png"), well.Press, body);
            var pressReach = Vector3.Distance(rHand.position, well.Press);
            log.AppendLine("press handDist=" + pressReach.ToString("F3"));

            PoseHand(rUpper, rFore, rHand, well.SlideEnd, NpcCardHand.DrawElbowHint(well.SlideEnd, facing, right, 1f), well.DeckUp, well.SlideDir);
            card.transform.SetPositionAndRotation(well.SlideEnd, Quaternion.LookRotation(well.SlideDir, well.DeckUp));
            Shoot(Path.Combine(dir, "1220-slide.png"), well.SlideEnd, body);
            var slideReach = Vector3.Distance(rHand.position, well.SlideEnd);
            log.AppendLine("slide handDist=" + slideReach.ToString("F3"));

            var look = lHand.position + Vector3.up * 0.28f + facing * 0.06f + right * 0.12f;
            PoseHand(rUpper, rFore, rHand, look, look + right * 0.24f + facing * 0.10f + Vector3.up * 0.04f, facing, Vector3.up);
            card.transform.SetPositionAndRotation(look, Quaternion.LookRotation(facing, Vector3.up));
            Shoot(Path.Combine(dir, "1220-handoff.png"), Vector3.Lerp(well.Press, look, 0.5f), body);
            var lookReach = Vector3.Distance(rHand.position, look);
            log.AppendLine("look handDist=" + lookReach.ToString("F3"));

            var reachOk = approachReach < 0.08f && pressReach < 0.08f && slideReach < 0.08f && lookReach < 0.12f;
            log.AppendLine(reachOk ? "PASS arm reach" : "FAIL arm reach");
            log.AppendLine("screenshots " + dir);
            return pathOk && diskOk && reachOk;
        }

        static void PoseHand(Transform upper, Transform fore, Transform hand, Vector3 wrist, Vector3 hint, Vector3 palmBack, Vector3 fingers)
        {
            if (palmBack.sqrMagnitude < 1e-8f) palmBack = Vector3.up;
            if (fingers.sqrMagnitude < 1e-8f) fingers = Vector3.forward;
            fingers = Vector3.ProjectOnPlane(fingers, palmBack);
            if (fingers.sqrMagnitude < 1e-8f) fingers = Vector3.Cross(palmBack, Vector3.right);
            var rot = Quaternion.LookRotation(palmBack.normalized, fingers.normalized);
            TwoBone(upper, fore, hand, wrist, hint, rot, 1f);
        }

        static void TwoBone(Transform upper, Transform fore, Transform hand, Vector3 target, Vector3 hint, Quaternion handRot, float w)
        {
            var a = upper.position;
            var b = fore.position;
            var c = hand.position;
            var l1 = (b - a).magnitude;
            var l2 = (c - b).magnitude;
            var toT = target - a;
            var d = Mathf.Clamp(toT.magnitude, 0.02f * (l1 + l2), (l1 + l2) * 0.999f);
            var dir = toT.normalized;
            var along = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            var h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            var bend = Vector3.ProjectOnPlane(hint - a, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(b - a, dir);
            bend = bend.sqrMagnitude > 1e-8f ? bend.normalized : Vector3.Cross(dir, Vector3.up).normalized;
            var elbow = a + dir * along + bend * h;
            var u0 = upper.rotation;
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * u0;
            var c1 = hand.position;
            var b1 = fore.position;
            fore.rotation = Quaternion.FromToRotation(c1 - b1, a + dir * d - b1) * fore.rotation;
            hand.rotation = handRot;
            if (w < 0.999f)
            {
                upper.rotation = Quaternion.Slerp(u0, upper.rotation, w);
                fore.rotation = Quaternion.Slerp(fore.rotation, fore.rotation, w);
            }
        }

        static void Shoot(string path, Vector3 focus, GameObject body)
        {
            var camGo = new GameObject("DrawPathCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f, 1f);
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 20f;
            cam.fieldOfView = 32f;
            var from = focus + new Vector3(-0.42f, 0.28f, 0.55f);
            cam.transform.position = from;
            cam.transform.LookAt(focus, Vector3.up);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
        }
    }
}
