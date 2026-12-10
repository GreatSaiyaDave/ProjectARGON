using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using WRLDZ.Presentation.ArInteraction;

namespace WRLDZ.EditorTools
{
    /// <summary>
    /// Batch proof that the Battle City kit stays a visible plate on the left forearm.
    /// Compares the retired 1217 bone-parent scale compensation with the 1219 world-follow cradle
    /// on the real humanoid bone, then frames the worn kit.
    /// Run: Unity -batchmode -executeMethod WRLDZ.EditorTools.DiskVisibilityProbe.Run
    /// Writes DISK_VIS_OUT (default renders/disk-visibility).
    /// </summary>
    public static class DiskVisibilityProbe
    {
        public static void Run()
        {
            var dir = System.Environment.GetEnvironmentVariable("DISK_VIS_OUT");
            if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("renders/disk-visibility");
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
            body.name = "DiskVisBody";
            body.transform.position = Vector3.zero;
            body.transform.rotation = Quaternion.identity;
            body.transform.localScale = Vector3.one;
            var anim = body.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman)
            {
                log.AppendLine("FAIL animator human=" + (anim != null && anim.isHuman));
                return false;
            }
            var fore = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var hand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            if (fore == null || hand == null)
            {
                log.AppendLine("FAIL missing forearm bones");
                return false;
            }
            DumpChain(log, "bind", fore);
            // A bent elbow is the pose the strap actually runs in. Rotating a ×100 bone is what
            // makes lossyScale non-uniform.
            fore.localRotation = fore.localRotation * Quaternion.Euler(0f, 0f, -70f);
            DumpChain(log, "bent", fore);

            var handCanon = hand.rotation;
            var unlit = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            if (unlit.HasProperty("_BaseColor")) unlit.SetColor("_BaseColor", new Color(0.85f, 0.2f, 0.15f));
            else unlit.color = new Color(0.85f, 0.2f, 0.15f);

            var plate1217 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate1217.name = "Plate1217";
            plate1217.GetComponent<Renderer>().sharedMaterial = unlit;
            plate1217.transform.localScale = new Vector3(0.64f, 0.03f, 0.36f);
            Strap1217(plate1217.transform, fore, hand, handCanon, 1f);
            var b1217 = plate1217.GetComponent<Renderer>().bounds;
            log.AppendLine("1217 parent=" + ParentName(plate1217.transform, fore)
                + " localScale=" + plate1217.transform.localScale.ToString("F4")
                + " lossy=" + plate1217.transform.lossyScale.ToString("F4")
                + " det=" + plate1217.transform.localToWorldMatrix.determinant.ToString("G4", CultureInfo.InvariantCulture)
                + " boundsCenter=" + b1217.center.ToString("F3")
                + " boundsSize=" + b1217.size.ToString("F3")
                + " wristDist=" + Vector3.Distance(b1217.center, hand.position).ToString("F3"));

            var cradle = new GameObject("Cradle1219").transform;
            var plate1219 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate1219.name = "Plate1219";
            plate1219.GetComponent<Renderer>().sharedMaterial = unlit;
            plate1219.transform.SetParent(cradle, false);
            plate1219.transform.localScale = new Vector3(0.64f, 0.03f, 0.36f);
            var strapped = NpcDuelDisk.Strap(plate1219.transform, fore, hand, handCanon, 1f, cradle);
            var b1219 = plate1219.GetComponent<Renderer>().bounds;
            log.AppendLine("1219 cube ok=" + strapped
                + " parent=" + ParentName(plate1219.transform, fore)
                + " localScale=" + plate1219.transform.localScale.ToString("F4")
                + " lossy=" + plate1219.transform.lossyScale.ToString("F4")
                + " det=" + plate1219.transform.localToWorldMatrix.determinant.ToString("G4", CultureInfo.InvariantCulture)
                + " boundsCenter=" + b1219.center.ToString("F3")
                + " boundsSize=" + b1219.size.ToString("F3")
                + " wristDist=" + Vector3.Distance(b1219.center, hand.position).ToString("F3"));

            var stage = new GameObject("DiskVisStage").transform;
            var rig = ArDuelDiskRig.Create(stage, false, 0, Color.white);
            var worn = NpcDuelDisk.Wear(stage, rig, 0, 1f);
            var kitOk = worn != null;
            if (worn != null) worn.Tick(fore, hand, handCanon, 0f);
            var parts = 0;
            var enabled = 0;
            Bounds kit = default;
            var have = false;
            foreach (var mr in rig.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null || !mr.gameObject.name.StartsWith("DiskPart:")) continue;
                parts++;
                if (!mr.enabled || !mr.gameObject.activeInHierarchy || mr.forceRenderingOff) continue;
                enabled++;
                if (!have) { kit = mr.bounds; have = true; }
                else kit.Encapsulate(mr.bounds);
            }
            var underBone = rig.transform == fore || rig.transform.IsChildOf(fore);
            log.AppendLine("1219 kit parent=" + rig.transform.parent.name
                + " underBone=" + underBone
                + " lossy=" + rig.transform.lossyScale.ToString("F3")
                + " parts=" + parts + " drawing=" + enabled
                + " haveBounds=" + have
                + (have ? " size=" + kit.size.ToString("F3") + " center=" + kit.center.ToString("F3")
                    + " wristDist=" + Vector3.Distance(kit.center, hand.position).ToString("F3") : ""));

            var cubeOk = strapped
                && plate1219.transform.parent != fore
                && !plate1219.transform.IsChildOf(fore)
                && VisiblePlate(b1219, hand.position);
            var kitVisible = !underBone && enabled >= 8 && have && VisiblePlate(kit, hand.position);
            log.AppendLine("cubeOk=" + cubeOk + " kitVisible=" + kitVisible + " kitTick=" + kitOk);

            // 1214 used the bone's lossy scale (~100) as metres and parented under the forearm.
            var plate1214 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate1214.name = "Plate1214";
            plate1214.GetComponent<Renderer>().sharedMaterial = unlit;
            plate1214.transform.localScale = Vector3.one;
            Strap1214(plate1214.transform, fore, hand, handCanon);
            var b1214 = plate1214.GetComponent<Renderer>().bounds;
            log.AppendLine("1214 parent=" + ParentName(plate1214.transform, fore)
                + " localScale=" + plate1214.transform.localScale.ToString("F4")
                + " lossy=" + plate1214.transform.lossyScale.ToString("F3")
                + " boundsSize=" + b1214.size.ToString("F2")
                + " wristDist=" + Vector3.Distance(b1214.center, hand.position).ToString("F2"));

            var stage17 = new GameObject("DiskVisStage1217").transform;
            var rig17 = ArDuelDiskRig.Create(stage17, false, 0, Color.white);
            var worn17 = NpcDuelDisk.Wear(stage17, rig17, 0, 1f);
            if (worn17 != null) Strap1217(rig17.transform, fore, hand, handCanon, 1f);
            if (rig17 != null)
            {
                var parts17 = 0; var en17 = 0; var act17 = 0; var off17 = 0;
                foreach (var mr in rig17.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null || !mr.gameObject.name.StartsWith("DiskPart:")) continue;
                    parts17++;
                    if (mr.enabled) en17++;
                    if (mr.gameObject.activeInHierarchy) act17++;
                    if (mr.forceRenderingOff) off17++;
                    mr.gameObject.SetActive(true);
                    mr.enabled = true;
                    mr.forceRenderingOff = false;
                }
                log.AppendLine("1217 kit before-force parts=" + parts17 + " enabled=" + en17
                    + " active=" + act17 + " forceOff=" + off17
                    + " boneActive=" + fore.gameObject.activeInHierarchy
                    + " rigActive=" + rig17.gameObject.activeInHierarchy);
            }
            Bounds kit17 = default;
            var have17 = false;
            var draw17 = 0;
            if (rig17 != null)
            {
                foreach (var mr in rig17.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null || !mr.gameObject.name.StartsWith("DiskPart:")) continue;
                    if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                    draw17++;
                    if (!have17) { kit17 = mr.bounds; have17 = true; }
                    else kit17.Encapsulate(mr.bounds);
                }
            }
            log.AppendLine("1217 kit underBone=" + (rig17 != null && rig17.transform.IsChildOf(fore))
                + " lossy=" + (rig17 != null ? rig17.transform.lossyScale.ToString("F3") : "?")
                + " drawing=" + draw17
                + (have17 ? " size=" + kit17.size.ToString("F3") + " wristDist=" + Vector3.Distance(kit17.center, hand.position).ToString("F3") : " no-bounds"));

            try
            {
                plate1214.SetActive(false);
                if (rig17 != null) rig17.gameObject.SetActive(false);
                Shoot(Path.Combine(dir, "1217-bone-parent.png"), hand.position, plate1217, body);
                plate1217.SetActive(false);
                Shoot(Path.Combine(dir, "1219-world-follow-cube.png"), hand.position, plate1219, body);
                plate1219.SetActive(false);
                Shoot(Path.Combine(dir, "1219-battle-city-kit.png"), hand.position, rig.gameObject, body);
                ShootClose(Path.Combine(dir, "1219-kit-close.png"), have ? kit.center : hand.position, rig.gameObject, body);
                rig.gameObject.SetActive(false);
                if (rig17 != null)
                {
                    rig17.gameObject.SetActive(true);
                    Shoot(Path.Combine(dir, "1217-real-kit-on-bone.png"), hand.position, rig17.gameObject, body);
                }
                log.AppendLine("screenshots written");
            }
            catch (System.Exception e)
            {
                log.AppendLine("screenshot skipped: " + e.Message);
            }
            return cubeOk && kitVisible;
        }

        static bool VisiblePlate(Bounds b, Vector3 wrist)
        {
            var s = b.size;
            var min = Mathf.Min(s.x, s.y, s.z);
            var max = Mathf.Max(s.x, s.y, s.z);
            // A plate is thin, not a smear and not a room. It stays on the wrist.
            return min > 0.004f && max > 0.15f && max < 2.5f
                && Vector3.Distance(b.center, wrist) < 0.55f;
        }

        static void DumpChain(StringBuilder log, string tag, Transform bone)
        {
            log.Append("bone " + tag + " ");
            for (var t = bone; t != null; t = t.parent)
            {
                log.Append(t.name + " local=" + t.localScale.ToString("F3")
                    + " lossy=" + t.lossyScale.ToString("F3")
                    + " det=" + t.localToWorldMatrix.determinant.ToString("G3", CultureInfo.InvariantCulture) + " | ");
            }
            log.AppendLine();
        }

        static string ParentName(Transform t, Transform bone)
        {
            if (t.parent == null) return "(none)";
            if (t.parent == bone) return "FOREARM";
            if (t.IsChildOf(bone)) return "UNDER-FOREARM:" + t.parent.name;
            return t.parent.name;
        }

        /// <summary>The 1217 formula, kept here only so the probe can show why parenting still hid the plate.</summary>
        static void Strap1217(Transform rig, Transform lowerArm, Transform hand, Quaternion handCanon, float worldScale)
        {
            NpcDuelDisk.ForearmFrame(lowerArm, hand, handCanon, out var canon, out var fwd);
            var rot = canon * Quaternion.LookRotation(Vector3.left, Vector3.forward);
            var s = worldScale;
            var pos = hand.position - fwd * (0.050f * s) - rot * (new Vector3(0.093f, -0.004f, -0.007f) * s);
            if (rig.parent != lowerArm) rig.SetParent(lowerArm, false);
            var pl = lowerArm.lossyScale;
            float Axis(float v) => Mathf.Clamp(s / Mathf.Max(1e-6f, Mathf.Abs(v)), 1e-4f, 1e4f);
            rig.localScale = new Vector3(Axis(pl.x), Axis(pl.y), Axis(pl.z));
            rig.SetPositionAndRotation(pos, rot);
        }

        /// <summary>1214: bone lossyScale as metres, parented under the forearm, local scale left to SetParent.</summary>
        static void Strap1214(Transform rig, Transform lowerArm, Transform hand, Quaternion handCanon)
        {
            NpcDuelDisk.ForearmFrame(lowerArm, hand, handCanon, out var canon, out var fwd);
            var rot = canon * Quaternion.LookRotation(Vector3.left, Vector3.forward);
            var s = Mathf.Abs(lowerArm.lossyScale.x);
            if (s < 1e-5f) s = 1f;
            var pos = hand.position - fwd * (0.050f * s) - rot * (new Vector3(0.093f, -0.004f, -0.007f) * s);
            if (rig.parent != lowerArm) rig.SetParent(lowerArm, true);
            rig.SetPositionAndRotation(pos, rot);
        }

        static void Shoot(string path, Vector3 focus, GameObject subject, GameObject body)
        {
            var camGo = new GameObject("DiskVisCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f, 1f);
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 20f;
            cam.fieldOfView = 35f;
            cam.cullingMask = ~0;
            var from = focus + new Vector3(-0.55f, 0.35f, 0.85f);
            cam.transform.position = from;
            cam.transform.LookAt(focus, Vector3.up);
            Render(cam, path);
            Object.DestroyImmediate(camGo);
        }

        static void ShootClose(string path, Vector3 focus, GameObject subject, GameObject body)
        {
            var camGo = new GameObject("DiskVisCamClose");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 8f;
            cam.fieldOfView = 28f;
            cam.cullingMask = ~0;
            cam.transform.position = focus + new Vector3(-0.28f, 0.16f, 0.32f);
            cam.transform.LookAt(focus, Vector3.up);
            Render(cam, path);
            Object.DestroyImmediate(camGo);
        }

        static void Render(Camera cam, string path)
        {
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
        }
    }
}
