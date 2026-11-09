using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace WRLDZ.UI.MenuV6
{
    /// <summary>
    /// The completed Millennium Puzzle, the owner's 3D pieces in their assembled places
    /// (<see cref="PuzzlePieces"/>), drawn once into a small texture. The overworld home
    /// button and the cosmos sheet medallions share it. Edit mode builds nothing: menu
    /// smoke does not spawn a camera. A missing shader leaves the caller with no medallion.
    /// </summary>
    public sealed class AssembledPuzzle : MonoBehaviour
    {
        public const int Layer = 23;

        public static AssembledPuzzle Current { get; private set; }

        public static bool Live => Current != null && Current._rt != null && Current._shown;

        /// <summary>The texture's side (px) for the small medallions (the dock button, the sheets' crests).</summary>
        public const int BaseResolution = 512;

        /// <summary>Q8 (the sky ascent): NaN, the puzzle turns slowly; else it eases round to this total yaw (deg; 0: the eye
        /// face square to the camera) and holds it.</summary>
        public static float FaceYaw = float.NaN;

        /// <summary>Q8 (the sky ascent's charge before its flash): added to the pieces' resting glow.</summary>
        public static float ExtraGlow;

        RenderTexture _rt;
        Camera _cam;
        Transform _root;
        Material _gold, _viewMat;
        bool _goldReady, _viewReady, _shown;
        float _yaw;
        readonly List<Mesh> _meshes = new();
        readonly List<MeshRenderer> _renderers = new();
        readonly List<MaterialPropertyBlock> _blocks = new();
        readonly List<float> _extents = new();
        readonly List<RawImage> _views = new();
        Transform _pivot, _eyeT;
        Vector3 _eyeLocal;
        bool _owner;

        static readonly int DimId = Shader.PropertyToID("_Dim");
        static readonly int HoverId = Shader.PropertyToID("_Hover");
        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int ShineId = Shader.PropertyToID("_Shine");
        static readonly int ExtentId = Shader.PropertyToID("_Extent");

        public static AssembledPuzzle Ensure()
        {
            if (!Application.isPlaying) return null;
            if (Current != null) return Current;
            // Q6a: across scene loads (the map's button, then the menu's medallions), but gone when Play ends; HideAndDontSave
            // outlived Play mode and leaked the texture, materials and meshes into the Editor every session
            var go = new GameObject("AssembledPuzzle") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            return go.AddComponent<AssembledPuzzle>();
        }

        /// <summary>A square of the assembled puzzle filling a stage-px rect. Null in edit mode or without the shader.</summary>
        public static RawImage Place(Transform parent, string name, Rect stagePx, Rect frame)
        {
            var raw = Medallion(parent, name, 0f);
            if (raw == null) return null;
            // Q6a: relative to the frame's own origin (a false-door frame does not start at the stage's 0,0)
            MenuV6Layout.Place(raw.rectTransform, stagePx, frame);
            return raw;
        }

        /// <summary>A square of the assembled puzzle under <paramref name="parent"/>. Null in edit mode or without the shader.</summary>
        public static RawImage Medallion(Transform parent, string name, float inset = 0.1f)
        {
            var view = Ensure();
            if (view == null || view._rt == null || parent == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            var pad = Mathf.Clamp(inset, 0f, 0.4f);
            rt.anchorMin = new Vector2(pad, pad);
            rt.anchorMax = new Vector2(1f - pad, 1f - pad);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var raw = go.GetComponent<RawImage>();
            raw.texture = view._rt;
            raw.material = view._viewMat;
            raw.raycastTarget = false;
            raw.enabled = view._shown;
            view._views.Add(raw);
            return raw;
        }

        void Awake()
        {
            if (Current != null && Current != this)
            {
                Destroy(gameObject);
                return;
            }

            Current = this;
            if (!Application.isPlaying)
            {
                Destroy(gameObject);
                return;
            }

            var goldShader = CosmosShaders.Get(PuzzleRig.GoldShader);
            var viewShader = CosmosShaders.Get(PuzzleRig.ViewShader);
            if (goldShader == null || viewShader == null)
            {
                Current = null;
                Destroy(gameObject);
                return;
            }

            _gold = CosmosShaders.Make(goldShader, "AssembledPuzzleGold");
            _viewMat = CosmosShaders.Make(viewShader, "AssembledPuzzleView");
            var pieces = PuzzlePieces.Load(out _owner);
            if (pieces == null || pieces.Count == 0)
            {
                Current = null;
                Destroy(gameObject);
                return;
            }

            var reach = 0.001f;
            foreach (var p in pieces)
            {
                var h = p.Home.magnitude + p.Extent * 0.35f;
                if (h > reach) reach = h;
            }

            // The square top is 1 wide. Fit that inside the square view with a margin, not edge to edge.
            var fit = 0.46f / reach;

            SweepOrphans();
            var root = new GameObject("WRLDZ_AssembledPuzzle3D").transform;
            root.gameObject.hideFlags = HideFlags.HideInHierarchy;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, 820f, 0f);
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;
            root.gameObject.layer = Layer;
            _root = root;
            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(root, false);
            _pivot.gameObject.layer = Layer;

            foreach (var p in pieces)
            {
                var go = new GameObject("Whole_" + p.Name, typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = Layer;
                go.transform.SetParent(_pivot, false);
                go.transform.localPosition = p.Home * fit;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one * fit;
                go.GetComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _gold;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                mr.enabled = false;
                _meshes.Add(p.Mesh);
                _renderers.Add(mr);
                _blocks.Add(new MaterialPropertyBlock());
                _extents.Add(p.Extent);
                if (p.Name == PuzzleRig.EyePiece)
                {
                    // Q8: the eye's centre on its piece, as PuzzleRig finds it (the owner's pupil; the plain pieces' face)
                    _eyeT = go.transform;
                    _eyeLocal = _owner ? PuzzleRig.OwnerEyeLocal : p.Face * .03f;
                }
            }

            var camGo = new GameObject("AssembledCam", typeof(Camera));
            camGo.layer = Layer;
            camGo.transform.SetParent(root, false);
            camGo.transform.localPosition = new Vector3(0f, 0.02f, -3.15f);
            camGo.transform.localRotation = Quaternion.identity;
            _cam = camGo.GetComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.fieldOfView = 22f;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 20f;
            _cam.cullingMask = 1 << Layer;
            _cam.depth = -46;
            _cam.allowHDR = false;
            _cam.allowMSAA = true;
            _cam.useOcclusionCulling = false;
            _rt = MakeTexture(BaseResolution);
            _cam.targetTexture = _rt;
            _pivot.localRotation = Quaternion.Euler(16f, 18f, 0f);
        }

        static RenderTexture MakeTexture(int px)
        {
            var rt = new RenderTexture(px, px, 16, RenderTextureFormat.ARGB32)
            {
                name = "AssembledPuzzleRT",
                antiAliasing = Application.isMobilePlatform ? 2 : 4,
                hideFlags = HideFlags.DontSave
            };
            rt.Create();
            return rt;
        }

        /// <summary>Q8: the texture's side (px), every medallion re-pointed at the new one. The sky ascent raises it while its
        /// puzzle is screen-sized and puts <see cref="BaseResolution"/> back after.</summary>
        public void SetResolution(int px)
        {
            px = Mathf.Clamp(px, 128, 2048);
            if (_cam == null || _rt == null || _rt.width == px) return;
            var old = _rt;
            _rt = MakeTexture(px);
            _cam.targetTexture = _rt;
            foreach (var v in _views)
                if (v != null)
                    v.texture = _rt;
            old.Release();
            Destroy(old);
        }

        /// <summary>Q8: the eye's centre in the texture (viewport: 0..1 from the bottom left; z = its depth). False before the
        /// pieces draw or without the eye piece.</summary>
        public bool EyeViewport(out Vector3 vp)
        {
            vp = new Vector3(.5f, .5f, 1f);
            if (_cam == null || _eyeT == null || !_shown) return false;
            vp = _cam.WorldToViewportPoint(_eyeT.TransformPoint(_eyeLocal));
            return vp.z > 0f;
        }

        void LateUpdate()
        {
            if (_cam == null || _gold == null) return;
            if (!_goldReady) _goldReady = CosmosShaders.PassesReady(_gold, 2);
            if (!_viewReady) _viewReady = CosmosShaders.PassesReady(_viewMat, 1);
            _shown = _goldReady && _viewReady;
            for (var v = _views.Count - 1; v >= 0; v--)
            {
                if (_views[v] == null) { _views.RemoveAt(v); continue; }
                if (_views[v].enabled != _shown) _views[v].enabled = _shown;
            }

            // Q6a: no medallion on screen (an AR duel, a scene without one): the camera stops drawing the puzzle
            var wanted = _shown && _views.Count > 0;
            if (_cam.enabled != wanted) _cam.enabled = wanted;
            if (!wanted) return;
            KeepOffOtherCameras();
            if (!float.IsNaN(FaceYaw))
                _yaw += Mathf.DeltaAngle(_yaw, FaceYaw - 18f) * (1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f));
            else if (!WrldzTheme.BatterySaver)
                _yaw += Time.unscaledDeltaTime * 12f;
            _pivot.localRotation = Quaternion.Euler(16f, 18f + _yaw, 0f);
            for (var i = 0; i < _renderers.Count; i++)
            {
                var b = _blocks[i];
                b.SetFloat(DimId, 0f);
                b.SetFloat(HoverId, 0f);
                b.SetFloat(GlowId, 0.15f + ExtraGlow);
                b.SetFloat(ShineId, 0f);
                b.SetFloat(ExtentId, _extents[i]);
                _renderers[i].SetPropertyBlock(b);
                _renderers[i].enabled = true;
            }
        }

        /// <summary>A play-mode exit used to leave the model in the scene. The next play then drew that copy and a new one into the same button.</summary>
        static void SweepOrphans()
        {
            var doomed = new List<GameObject>();
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null || t.name != "WRLDZ_AssembledPuzzle3D") continue;
                if ((t.gameObject.hideFlags & HideFlags.DontSave) == 0) continue;
                doomed.Add(t.gameObject);
            }

            foreach (var go in doomed)
                if (go != null) DestroyImmediate(go);
        }

        void KeepOffOtherCameras()
        {
            var bit = 1 << Layer;
            foreach (var cam in Camera.allCameras)
            {
                if (cam == null || cam == _cam) continue;
                if ((cam.cullingMask & bit) != 0) cam.cullingMask &= ~bit;
            }
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_root != null) Destroy(_root.gameObject);
            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
            }

            if (_gold != null) Destroy(_gold);
            if (_viewMat != null) Destroy(_viewMat);
            foreach (var m in _meshes)
                if (m != null) Destroy(m);
        }
    }
}
