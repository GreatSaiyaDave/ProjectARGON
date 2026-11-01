// Q3 (owner, 2026-11-01): "have the center of the puzzle's eye be the center of the transition shine". The screen
// flash of the puzzle transition (PuzzleRig.cs), drawn over the whole screen on the flash canvas: the assembled puzzle's
// eye charges into a four-point star, then a disc of light bursts out from it across the screen (the next menu opens
// under it), with rays turning about the eye, and fades. Uniforms (set per frame, no mesh rebuild): _Centre = the eye
// in this canvas's units (x, y), the screen's diagonal (z); _Flash = the flash's alpha (0..0.9); _Burst = the disc's
// radius in diagonals; _Charge = the eye's star before the flash. Premultiplied; colours are sRGB constants converted to
// linear.
Shader "WRLDZ/UI/PuzzleFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Centre ("Eye (canvas units), diagonal", Vector) = (0, 0, 2200, 0)
        _Flash ("Flash alpha", Float) = 0
        _Burst ("Burst radius (diagonals)", Float) = 0
        _Charge ("Eye star", Float) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float2 p : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            float4 _Centre;
            float _Flash, _Burst, _Charge;
            float _WrldzCosmosT;

            float3 ToLin(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 1e-5), 2.4), c / 12.92, step(c, 0.04045)); }

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.p = v.vertex.xy;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float T = _WrldzCosmosT;
                float2 d = (i.p - _Centre.xy) / max(_Centre.z, 1.0);
                float r = length(d);
                float th = atan2(d.y, d.x);
                float R = max(_Burst, 1e-3);
                float disc = 1.0 - smoothstep(R * 0.55, R, r);
                float rays = pow(abs(cos(th * 8.0 + T * 0.5)), 14.0) * exp(-r * 2.2) + pow(abs(cos(th * 13.0 - T * 0.3)), 30.0) * exp(-r * 3.0);
                float core = exp(-r * r * 2400.0) * 1.4 + exp(-r * r * 140.0) * 0.55;
                float star = exp(-abs(d.x) * 420.0 - abs(d.y) * 26.0) + exp(-abs(d.y) * 420.0 - abs(d.x) * 26.0);
                float a = saturate(_Flash * (disc * 0.94 + rays * 0.45 * (1.0 - disc * 0.6)) + _Charge * (core + star * 0.75));
                float3 warm = ToLin(float3(1.00, 0.93, 0.78));
                float3 white = float3(1, 1, 1);
                float3 rgb = lerp(warm, white, saturate(core + star * 0.5)) * a;
                return half4(rgb, a);
            }
        ENDCG
        }
    }
}
