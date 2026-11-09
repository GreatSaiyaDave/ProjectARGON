using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Core;
using WRLDZ.Presentation;

namespace WRLDZ.UI
{
    /// <summary>
    /// One painted city. GPS pans the same map under a fixed avatar.
    /// Bazaar pins sit on gold plaza discs — never a grid of photos.
    /// </summary>
    public static class OverworldMapWorld
    {
        /// <summary>
        /// OSM raster tiles under the painted map. Off: the opaque painting hides them completely,
        /// and tile.openstreetmap.org use needs attribution, caching and an identifying User-Agent
        /// first (OSM tile policy). OverworldOsmTiles stays in the project until a provider is chosen.
        /// </summary>
        const bool EnableOsmTiles = false;

        public static void Build(Transform mapContent)
        {
            if (mapContent == null) return;
#if UNITY_EDITOR
            // Editor art hot-reload only (re-decodes the map PNG on every Overworld build).
            StreamingSprite.ClearCache("WRLDZ/Imagine/bg/bg_overworld_map.png");
            StreamingSprite.ClearCache("WRLDZ/Imagine/bg/bg_overworld_district.png");
#endif

            var live = UiFoundation.GetOrAdd<OverworldAnimeCity>(mapContent.gameObject);
            live.BuildSurface();
        }

        /// <summary>
        /// Q8b: the map seen from far away (the sky transitions shrink it to a third and tip it): <paramref name="far"/> 0 the map
        /// as it always is; 1 the city's painting alone, its edges fading out (a soft RectMask2D, so whatever ground is under the
        /// map shows: the night, the sky wash, fog) and the eight dimmed copies round it gone. Shrunk, those copies showed as a
        /// second, misaligned city with hard seams (Q8 visual review, worst in portrait). The two never overlap: the copies fade
        /// over far 0..½ (the painting's edge still hard against them), the edge softens over ½..1 (the copies gone), so no dark
        /// trough opens between them. <paramref name="zoom"/>: the map's drawn scale (x, y), for the edge's width. No-op before
        /// the map is built.
        /// </summary>
        public static void SetFar(Transform mapContent, float far, Vector2 zoom)
        {
            if (mapContent == null) return;
            var live = mapContent.GetComponent<OverworldAnimeCity>();
            live?.SetFar(far, zoom);
        }

        /// <summary>Q8b: the far amount for the map content's <paramref name="scale"/> and <paramref name="pitchY"/> (0 at rest,
        /// 1 once its smaller side is under .7 of its rest size), kept at 0 while the player stands near or past the painting's
        /// edge (<paramref name="pan"/>, map widths from its centre): there the dimmed copies are the player's own surroundings.</summary>
        public static float FarFor(float scale, float pitchY, Vector2 pan)
        {
            var shrink = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.95f, .7f, scale * Mathf.Min(1f, pitchY)));
            var toEdge = .5f - Mathf.Max(Mathf.Abs(pan.x), Mathf.Abs(pan.y));
            return shrink * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FarEdge.KeepNear, FarEdge.FullFrom, toEdge));
        }

        /// <summary>Q8b: the far map's soft edge.</summary>
        static class FarEdge
        {
            /// <summary>The edge's fade at far 1, as a fraction of the painting's side (RectMask2D fades over half its softness:
            /// the softness is twice this).</summary>
            public const float Band = .09f;

            /// <summary>The player this close to the painting's edge, or past it (map widths), keeps the copies (they are the
            /// ground under the player, and the zoom is about the player); this far in, the far look is whole. Narrow, so a
            /// partial far is rare outside the zoom's own ramp.</summary>
            public const float KeepNear = .04f, FullFrom = .08f;
        }

        public static void StampLandmarks(Transform mapContent,
            System.Collections.Generic.IEnumerable<(float x, float y, MapZoneKind kind, string id)> pins)
        {
            if (mapContent == null) return;
            var live = mapContent.GetComponent<OverworldAnimeCity>();
            live?.StampLandmarks(pins);
        }

        public class OverworldAnimeCity : MonoBehaviour
        {
            Image _map;
            RectMask2D _clip;
            float _far;
            Vector2 _zoom = Vector2.one;
            readonly System.Collections.Generic.List<Image> _ring = new();
            readonly System.Collections.Generic.List<Color> _ringTint = new();
            Transform _marks;
            MapEnvironment _env;
            (float x, float y, MapZoneKind kind, string id)[] _pins;

            void OnEnable()
            {
                _env = MapEnvironment.Ensure();
                if (_env != null)
                {
                    _env.OnEnvironmentChanged -= TintFromEnv;
                    _env.OnEnvironmentChanged += TintFromEnv;
                }

                TintFromEnv();
            }

            void OnDisable()
            {
                if (_env != null)
                    _env.OnEnvironmentChanged -= TintFromEnv;
            }

            public void BuildSurface()
            {
                // Wipe only our layers — pins may already exist if rebuilt
                Wipe("NightBase");
                Wipe("ImagineMap");
                Wipe("ImagineMapRing");
                Wipe("XmHaze");
                Wipe("GoldHaze");
                Wipe("VignetteN");
                Wipe("VignetteS");
                Wipe("ImagineMapClip");
                Wipe("Landmarks");

                Fill(transform, "NightBase", 0f, 0f, 1f, 1f, new Color(0.06f, 0.08f, 0.14f, 1f));

#pragma warning disable CS0162 // EnableOsmTiles is a compile-time switch
                if (EnableOsmTiles)
                {
                    var osm = OverworldOsmTiles.Ensure(transform);
                    osm.BuildUnderMap(transform);
                }
#pragma warning restore CS0162

                var art = ImagineAssets.BgOverworldMap();
                // The painting is opaque and covers NightBase exactly: skip the extra full-rect blend.
                if (art != null)
                {
                    var nightBase = transform.Find("NightBase");
                    var nbImg = nightBase != null ? nightBase.GetComponent<Image>() : null;
                    if (nbImg != null) nbImg.enabled = false;
                }

                // One map-width of city (MetersPerMapWidth) around the zone painting, dimmed, so
                // walking past the painted square shows more city instead of the void.
                BuildRing(art);
                // Q8b: the painting and its own washes under one clip, whose softness fades their edges while the map is far
                var clipGo = new GameObject("ImagineMapClip", typeof(RectTransform), typeof(RectMask2D));
                clipGo.transform.SetParent(transform, false);
                var crt = clipGo.GetComponent<RectTransform>();
                crt.anchorMin = Vector2.zero;
                crt.anchorMax = Vector2.one;
                crt.offsetMin = Vector2.zero;
                crt.offsetMax = Vector2.zero;
                _clip = clipGo.GetComponent<RectMask2D>();
                _clip.enabled = false;   // on only while the far map's edge is soft (ApplyFar)
                var mapGo = new GameObject("ImagineMap", typeof(RectTransform), typeof(Image));
                mapGo.transform.SetParent(clipGo.transform, false);
                var rt = mapGo.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                _map = mapGo.GetComponent<Image>();
                _map.sprite = art ?? UiFoundation.WhiteSprite();
                _map.type = Image.Type.Simple;
                _map.preserveAspect = false;
                _map.raycastTarget = false;
                _map.color = Color.white;

                // Quiet atmosphere — do not draw a second city on top
                Fill(clipGo.transform, "XmHaze", 0f, 0f, 1f, 1f, new Color(0.20f, 0.70f, 0.90f, 0.04f));
                Fill(clipGo.transform, "VignetteN", 0f, 0.93f, 1f, 1f, new Color(0.02f, 0.03f, 0.08f, 0.30f));
                Fill(clipGo.transform, "VignetteS", 0f, 0f, 1f, 0.07f, new Color(0.02f, 0.03f, 0.08f, 0.34f));
                ApplyFar();

                TintFromEnv();
                if (_pins != null)
                    StampLandmarks(_pins);
            }

            /// <summary>Q8b: see <see cref="OverworldMapWorld.SetFar"/>.</summary>
            public void SetFar(float far, Vector2 zoom)
            {
                far = Mathf.Clamp01(far);
                if (far <= 0f && _far <= 0f) return;   // at rest: nothing to do (the edge's width follows the zoom while far)
                _far = far;
                _zoom = zoom;
                ApplyFar();
            }

            void ApplyFar()
            {
                var copies = 1f - Mathf.SmoothStep(0f, 1f, _far * 2f);
                var soft = Mathf.SmoothStep(0f, 1f, _far * 2f - 1f);
                for (var i = 0; i < _ring.Count; i++)
                {
                    if (_ring[i] == null) continue;
                    var c = _ringTint[i];
                    _ring[i].color = new Color(c.r, c.g, c.b, c.a * copies);
                    _ring[i].enabled = copies > .001f;
                }

                if (_clip == null) return;
                // the clip only while the edge is soft: at rest the painting draws exactly as before (no clip rect: its edge
                // pixels stay opaque against the copies, and it batches with them again)
                var on = soft > .001f;
                if (_clip.enabled != on) _clip.enabled = on;
                if (!on)
                {
                    _clip.softness = Vector2Int.zero;
                    return;
                }

                // RectMask2D's softness is in the root canvas's units and fades over half of it: twice the band's share of the
                // painting's side as it is drawn now
                var side = ((RectTransform)transform).rect.width;
                _clip.softness = new Vector2Int(Mathf.RoundToInt(2f * soft * FarEdge.Band * side * Mathf.Abs(_zoom.x)),
                    Mathf.RoundToInt(2f * soft * FarEdge.Band * side * Mathf.Abs(_zoom.y)));
            }

            public void StampLandmarks(
                System.Collections.Generic.IEnumerable<(float x, float y, MapZoneKind kind, string id)> pins)
            {
                if (pins != null)
                {
                    var list = new System.Collections.Generic.List<(float x, float y, MapZoneKind kind, string id)>();
                    foreach (var p in pins) list.Add(p);
                    _pins = list.ToArray();
                }

                if (_marks != null)
                    Destroy(_marks.gameObject);
                _marks = new GameObject("Landmarks", typeof(RectTransform)).transform;
                _marks.SetParent(transform, false);
                var tr = _marks.GetComponent<RectTransform>();
                tr.anchorMin = Vector2.zero;
                tr.anchorMax = Vector2.one;
                tr.offsetMin = Vector2.zero;
                tr.offsetMax = Vector2.zero;
                // Sit above the painting, below pins (pins are added after this in OverworldUI if we stamp first)
                var map = transform.Find("ImagineMap");
                if (map != null)
                    _marks.SetSiblingIndex(map.GetSiblingIndex() + 1);

                if (_pins == null) return;
                var ring = ImagineAssets.LevelRing() ?? ImagineAssets.HudChip();
                foreach (var p in _pins)
                {
                    if (p.kind != MapZoneKind.Bazaar) continue;
                    const float s = 0.05f;
                    var go = new GameObject("BazaarPlaza_" + p.id, typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(_marks, false);
                    var prt = go.GetComponent<RectTransform>();
                    prt.anchorMin = new Vector2(p.x - s, p.y - s);
                    prt.anchorMax = new Vector2(p.x + s, p.y + s);
                    prt.offsetMin = Vector2.zero;
                    prt.offsetMax = Vector2.zero;
                    var img = go.GetComponent<Image>();
                    img.sprite = ring ?? UiFoundation.WhiteSprite();
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                    img.color = new Color(1f, 0.82f, 0.30f, 0.35f);
                }
            }

            void TintFromEnv()
            {
                if (_map == null) return;
                _env ??= MapEnvironment.Ensure();
                if (_env == null)
                {
                    _map.color = Color.white;
                    return;
                }

                var day = Mathf.Clamp01(_env.Daylight01);
                // Night: cooler and a touch darker. Day: warm paper. Never a second overlay city.
                var night = new Color(0.62f, 0.70f, 0.92f, 1f);
                var noon = new Color(1.05f, 1.00f, 0.92f, 1f);
                _map.color = Color.Lerp(night, noon, day);
            }

            /// <summary>Eight dimmed copies of the painting around UV 0..1 (one batch: same sprite).</summary>
            void BuildRing(Sprite art)
            {
                _ring.Clear();
                _ringTint.Clear();
                var ring = new GameObject("ImagineMapRing", typeof(RectTransform));
                ring.transform.SetParent(transform, false);
                var rrt = ring.GetComponent<RectTransform>();
                rrt.anchorMin = Vector2.zero;
                rrt.anchorMax = Vector2.one;
                rrt.offsetMin = Vector2.zero;
                rrt.offsetMax = Vector2.zero;
                var nightBase = transform.Find("NightBase");
                ring.transform.SetSiblingIndex(nightBase != null ? nightBase.GetSiblingIndex() + 1 : 0);
                for (var gx = -1; gx <= 1; gx++)
                for (var gy = -1; gy <= 1; gy++)
                {
                    if (gx == 0 && gy == 0) continue;
                    var go = new GameObject($"Ring_{gx}_{gy}", typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(ring.transform, false);
                    var rt = go.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(gx, gy);
                    rt.anchorMax = new Vector2(gx + 1, gy + 1);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    var img = go.GetComponent<Image>();
                    img.sprite = art ?? UiFoundation.WhiteSprite();
                    img.type = Image.Type.Simple;
                    img.preserveAspect = false;
                    img.raycastTarget = false;
                    img.color = art != null
                        ? new Color(0.55f, 0.60f, 0.72f, 1f)
                        : new Color(0.05f, 0.07f, 0.12f, 1f);
                    _ring.Add(img);
                    _ringTint.Add(img.color);
                }
            }

            void Wipe(string name)
            {
                var t = transform.Find(name);
                if (t != null)
                    Destroy(t.gameObject);
            }
        }

        static void Fill(Transform parent, string name, float x0, float y0, float x1, float y1, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = UiFoundation.WhiteSprite();
            img.color = c;
            img.raycastTarget = false;
        }
    }
}
