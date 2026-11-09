using System;
using UnityEngine;
using UnityEngine.UI;
using WRLDZ.Core;

namespace WRLDZ.UI
{
    /// <summary>
    /// The world map's live weather (<see cref="MapEnvironment.Weather"/>), drawn in screen space over the map and under
    /// the HUD. It replaces 28 flat tinted rectangles that read as a rendering glitch, not as rain.
    /// <para>
    /// Rain: thin slanted streaks in three depths (far: short, dim and slow; near: long, bright and fast), each soft across
    /// its width, brightest at its leading tip and fading up its tail. Storm: the same rain, denser, longer, faster and more
    /// slanted, leaning with slow gusts (OverworldUI keeps the storm's lightning flash). Snow: soft round flakes in three
    /// depths, drifting down with a sway. Clear, Cloudy and Fog draw nothing (the object is inactive).
    /// </para>
    /// One graphic on UI/Default with two small textures generated once (no shader, no art file). It sits on its own
    /// nested Canvas, so moving the drops every frame re-batches only this canvas and never the map's. It is never a
    /// raycast target, so map taps are unchanged.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapWeatherFx : MaskableGraphic
    {
        enum Kind { None, Rain, Storm, Snow }

        struct Drop
        {
            public float X, Y;          // px from the rect's bottom-left: a streak's leading tip, a flake's centre
            public float Len;           // px: a streak's length, a flake's diameter
            public float Wid;           // px: a streak's visible width
            public float Speed;         // px per second
            public float A;             // alpha
            public float Sway, Freq, Phase;   // snow: the sideways sway (px, radians per second, radians)
            public int Layer;           // 0 far, 1 mid, 2 near
        }

        // Per depth layer (0 far, 1 mid, 2 near). Lengths, sizes, sways and speeds are fractions of the screen's short
        // side (px at 1080: a near rain streak is ~95-125 px long, a near flake ~14-19 px across), widths are px.
        static readonly float[] Share = { .50f, .33f, .17f };
        static readonly float[] RainLenMin = { .030f, .052f, .088f };
        static readonly float[] RainLenMax = { .044f, .072f, .115f };
        static readonly float[] RainWidth = { 1.3f, 1.8f, 2.5f };
        static readonly float[] RainSpeed = { 1.10f, 1.55f, 2.10f };
        static readonly float[] RainAlpha = { .36f, .48f, .60f };
        static readonly Color32[] RainTint =
        {
            new Color32(186, 210, 246, 255), new Color32(210, 228, 255, 255), new Color32(234, 243, 255, 255)
        };

        static readonly float[] SnowSizeMin = { .0044f, .0076f, .0130f };
        static readonly float[] SnowSizeMax = { .0060f, .0100f, .0180f };
        static readonly float[] SnowSpeed = { .045f, .068f, .100f };
        static readonly float[] SnowSway = { .004f, .007f, .012f };
        static readonly float[] SnowAlpha = { .60f, .78f, .90f };
        static readonly Color32[] SnowTint =
        {
            new Color32(222, 232, 250, 255), new Color32(240, 245, 255, 255), new Color32(255, 255, 255, 255)
        };

        /// <summary>Drops at 1920x1080; other screens scale by area (x0.5..x1.6).</summary>
        const int RainCount = 180, StormCount = 300, SnowCount = 140;

        /// <summary>The fall's lean from vertical (degrees): rain, storm (+ the gust's swing either way).</summary>
        const float RainSlant = 13f, StormSlant = 22f, StormGust = 4f;

        /// <summary>Snow's sideways drift, short sides per second.</summary>
        const float SnowWind = .015f;

        /// <summary>A streak quad is this many visible widths wide (the texture's soft falloff fills it).</summary>
        const float StreakQuadWidths = 4.8f;

        /// <summary>A flake quad is this many diameters wide (room for its soft edge).</summary>
        const float FlakeQuad = 1.5f;

        static Texture2D s_streak, s_flake;
        static readonly Vector3[] Corners = new Vector3[4];

        Kind _kind;
        Drop[] _drops = Array.Empty<Drop>();
        int _count;
        bool _seeded;
        float _t, _fade;
        Vector2 _px;      // the rect in screen px
        float _unit = 1f; // rect units per screen px
        System.Random _rng = new System.Random(11);

        public override Texture mainTexture => _kind == Kind.Snow ? FlakeTexture : StreakTexture;

        /// <summary>The weather layer under <paramref name="parent"/> (stretched over it, inactive until
        /// <see cref="SetWeather"/> asks for rain, storm or snow).</summary>
        public static MapWeatherFx Create(Transform parent)
        {
            var go = new GameObject("WeatherDrops", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.SetActive(false);
            // its own nested canvas: the per-frame vertex rewrite re-batches this canvas only, never the map's
            var nested = go.AddComponent<Canvas>();
            nested.overrideSorting = false;
            var fx = go.AddComponent<MapWeatherFx>();
            fx.raycastTarget = false;
            fx.maskable = false;
            var rt = fx.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return fx;
        }

        /// <summary>Show the weather's drops (rain, storm, snow) or nothing. The same weather again keeps the drops as
        /// they are (the environment's 30 s day tick must not restart the rain).</summary>
        public void SetWeather(WeatherKind weather)
        {
            var k = weather switch
            {
                WeatherKind.Rain => Kind.Rain,
                WeatherKind.Storm => Kind.Storm,
                WeatherKind.Snow => Kind.Snow,
                _ => Kind.None
            };
            var on = k != Kind.None;
            if (k == _kind && gameObject.activeSelf == on) return;
            var texSwap = (k == Kind.Snow) != (_kind == Kind.Snow);
            _kind = k;
            _seeded = false;
            _fade = 0f;
            gameObject.SetActive(on);
            if (!on) return;
            if (texSwap) SetMaterialDirty();
            SetVerticesDirty();
        }

        void Update()
        {
            if (_kind == Kind.None || !Measure()) return;
            if (!_seeded) Seed();
            Step(Mathf.Min(Time.unscaledDeltaTime, .1f));
            SetVerticesDirty();
        }

        /// <summary>The rect in screen px (Screen Space Overlay: world space is screen px). False until laid out.</summary>
        bool Measure()
        {
            var r = rectTransform.rect;
            rectTransform.GetWorldCorners(Corners);
            var px = new Vector2(Corners[2].x - Corners[0].x, Corners[2].y - Corners[0].y);
            if (px.x < 8f || px.y < 8f || r.width < 1f) return false;
            if (_seeded && (px - _px).sqrMagnitude > .25f)
            {
                // a resize or rotation: keep the drops where they were, proportionally
                var sx = px.x / _px.x;
                var sy = px.y / _px.y;
                for (var i = 0; i < _count; i++)
                {
                    _drops[i].X *= sx;
                    _drops[i].Y *= sy;
                }
            }

            _px = px;
            _unit = r.width / px.x;
            return true;
        }

        float ShortSide => Mathf.Min(_px.x, _px.y);

        float Slant => _kind == Kind.Storm
            ? StormSlant + StormGust * Mathf.Sin(_t * .9f)
            : RainSlant;

        float MaxSlant => _kind == Kind.Storm ? StormSlant + StormGust : RainSlant;

        void Seed()
        {
            var area = Mathf.Clamp(_px.x * _px.y / (1920f * 1080f), .5f, 1.6f);
            var n = Mathf.RoundToInt((_kind == Kind.Snow ? SnowCount : _kind == Kind.Storm ? StormCount : RainCount) * area);
            if (_drops.Length < n) _drops = new Drop[n];
            _count = n;
            _rng = new System.Random(_kind == Kind.Snow ? 7 : _kind == Kind.Storm ? 13 : 11);
            _t = 0f;
            var cut0 = Share[0];
            var cut1 = Share[0] + Share[1];
            for (var i = 0; i < n; i++)
            {
                var f = (i + .5f) / n;
                // far drops first, so the near ones draw over them
                _drops[i] = Make(f < cut0 ? 0 : f < cut1 ? 1 : 2);
                Respawn(ref _drops[i], true);
            }

            _seeded = true;
        }

        float Rand() => (float)_rng.NextDouble();

        float Rand(float a, float b) => a + (b - a) * Rand();

        Drop Make(int layer)
        {
            var s = ShortSide;
            var d = new Drop { Layer = layer };
            if (_kind == Kind.Snow)
            {
                d.Len = Rand(SnowSizeMin[layer], SnowSizeMax[layer]) * s;
                d.Speed = SnowSpeed[layer] * Rand(.85f, 1.15f) * s;
                d.Sway = SnowSway[layer] * Rand(.6f, 1.2f) * s;
                d.Freq = Rand(.7f, 1.6f);
                d.Phase = Rand(0f, 2f * Mathf.PI);
                d.A = SnowAlpha[layer] * Rand(.85f, 1f);
                return d;
            }

            var storm = _kind == Kind.Storm;
            d.Len = Rand(RainLenMin[layer], RainLenMax[layer]) * s * (storm ? 1.3f : 1f);
            d.Wid = RainWidth[layer] * (storm ? 1.1f : 1f);
            d.Speed = RainSpeed[layer] * Rand(.9f, 1.1f) * s * (storm ? 1.3f : 1f);
            d.A = Mathf.Min(.75f, RainAlpha[layer] * Rand(.8f, 1.05f) * (storm ? 1.1f : 1f));
            return d;
        }

        /// <summary>Back above the top edge (or, when <paramref name="anywhere"/>, anywhere on the fall's path: the
        /// first frame is already full of rain).</summary>
        void Respawn(ref Drop d, bool anywhere)
        {
            var s = ShortSide;
            float w = _px.x, h = _px.y;
            if (_kind == Kind.Snow)
            {
                d.X = Rand(0f, w);
                d.Y = anywhere ? Rand(-d.Len, h + d.Len) : h + d.Len + Rand(0f, .05f * s);
                return;
            }

            // slanted: the tips start left of the screen too, so the lean covers the whole width evenly
            var lead = .3f * s;
            var span = (h + lead) * Mathf.Tan(MaxSlant * Mathf.Deg2Rad);
            d.X = Rand(-span, w);
            d.Y = anywhere ? Rand(0f, h + lead) : h + Rand(0f, lead);
        }

        void Step(float dt)
        {
            _t += dt;
            _fade = Mathf.Min(1f, _fade + dt / .6f);
            float w = _px.x;
            if (_kind == Kind.Snow)
            {
                var wind = SnowWind * ShortSide * dt;
                for (var i = 0; i < _count; i++)
                {
                    ref var d = ref _drops[i];
                    d.Y -= d.Speed * dt;
                    d.X += wind;
                    if (d.X > w + d.Len + d.Sway) d.X -= w + 2f * (d.Len + d.Sway);
                    if (d.Y < -d.Len - 2f) Respawn(ref d, false);
                }

                return;
            }

            var a = Slant * Mathf.Deg2Rad;
            var dx = Mathf.Sin(a);
            var dy = -Mathf.Cos(a);
            for (var i = 0; i < _count; i++)
            {
                ref var d = ref _drops[i];
                d.X += dx * d.Speed * dt;
                d.Y += dy * d.Speed * dt;
                // gone once the whole streak (its tail is up the slant from the tip) is below or right of the screen
                if (d.Y - dy * d.Len < -2f || d.X - dx * d.Len > w + 2f) Respawn(ref d, false);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_kind == Kind.None || !_seeded || _count == 0) return;
            var o = rectTransform.rect.min;
            var u = _unit;
            var master = color.a * _fade;
            if (master <= .001f) return;

            if (_kind == Kind.Snow)
            {
                for (var i = 0; i < _count; i++)
                {
                    var d = _drops[i];
                    var cx = d.X + d.Sway * Mathf.Sin(d.Freq * _t + d.Phase);
                    var half = d.Len * FlakeQuad * .5f;
                    var c = SnowTint[d.Layer];
                    c.a = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * d.A * master), 0, 255);
                    Quad(vh, c,
                        o + new Vector2(cx - half, d.Y - half) * u, o + new Vector2(cx + half, d.Y - half) * u,
                        o + new Vector2(cx + half, d.Y + half) * u, o + new Vector2(cx - half, d.Y + half) * u);
                }

                return;
            }

            var a = Slant * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));   // the fall
            var side = new Vector2(-dir.y, dir.x);                 // across the streak
            for (var i = 0; i < _count; i++)
            {
                var d = _drops[i];
                var tip = new Vector2(d.X, d.Y);
                var tail = tip - dir * d.Len;
                var hw = side * (d.Wid * StreakQuadWidths * .5f);
                var c = RainTint[d.Layer];
                c.a = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * d.A * master), 0, 255);
                // texture v: 0 at the tail, 1 at the tip
                Quad(vh, c, o + (tail - hw) * u, o + (tail + hw) * u, o + (tip + hw) * u, o + (tip - hw) * u);
            }
        }

        /// <summary>One quad: (0,0) (1,0) (1,1) (0,1).</summary>
        static void Quad(VertexHelper vh, Color32 c, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3)
        {
            var b = vh.currentVertCount;
            vh.AddVert(p0, c, new Vector4(0f, 0f));
            vh.AddVert(p1, c, new Vector4(1f, 0f));
            vh.AddVert(p2, c, new Vector4(1f, 1f));
            vh.AddVert(p3, c, new Vector4(0f, 1f));
            vh.AddTriangle(b, b + 1, b + 2);
            vh.AddTriangle(b + 2, b + 3, b);
        }

        // ------------------------------------------------------------------ the two textures (white, shape in alpha)

        /// <summary>A rain streak: soft across its width (u), brightest just behind its tip (v = 1) and fading up its tail
        /// (v = 0). The visible width is the middle ~1/5 of u; the rest is falloff, so the quad's edges never show.</summary>
        static Texture2D StreakTexture => s_streak != null ? s_streak : s_streak = Build("MapRainStreak", 16, 64, (u, v) =>
        {
            var x = (u - .5f) / .104f;
            var across = Mathf.Exp(-x * x);
            var along = Mathf.Pow(v, 1.6f) * (1f - Mathf.SmoothStep(0f, 1f, (v - .9f) / .1f));
            var tipGlint = .25f * Mathf.Exp(-Mathf.Pow((v - .9f) / .045f, 2f));
            return across * Mathf.Clamp01(along + tipGlint);
        });

        /// <summary>A snow flake: a solid round core with a soft edge (anime cel snow, not a glow).</summary>
        static Texture2D FlakeTexture => s_flake != null ? s_flake : s_flake = Build("MapSnowFlake", 32, 32, (u, v) =>
        {
            var dx = u - .5f;
            var dy = v - .5f;
            var r = Mathf.Sqrt(dx * dx + dy * dy) * 2f * FlakeQuad;   // 1 = the flake's visible radius
            return 1f - Mathf.SmoothStep(0f, 1f, (r - .55f) / .45f);
        });

        static Texture2D Build(string name, int w, int h, Func<float, float, float> alpha)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            var px = new Color32[w * h];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var a = Mathf.Clamp01(alpha((x + .5f) / w, (y + .5f) / h));
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }

            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
