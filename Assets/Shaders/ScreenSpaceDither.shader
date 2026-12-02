Shader "UI/ScreenSpaceDither"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _DitherSky ("Dither sky", Float) = 1
        _DitherEdge ("Dither ground below map", Float) = 1
        _SkyStart ("Sky start UV", Float) = 0.5

        [HideInInspector] _TextureSampleAdd ("Texture Sample Add", Vector) = (0,0,0,0)
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float4 _TextureSampleAdd;
            float4 _ClipRect;
            float _DitherSky;
            float _DitherEdge;
            float _SkyStart;

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                float4 worldPosition : TEXCOORD1;
                float2 texcoord      : TEXCOORD0;
                float4 color         : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            // Same Bayer 4x4 ordering as the former CPU painter. The input is the
            // rasterized fragment position, not the sampled texture coordinate.
            float Bayer4x4(float2 pixel)
            {
                float2 p = fmod(floor(pixel), 4.0);
                float x0 = fmod(p.x, 2.0);
                float y0 = fmod(p.y, 2.0);
                float x1 = floor(p.x * 0.5);
                float y1 = floor(p.y * 0.5);

                // Bayer2 = [0 2; 3 1]. High-frequency bits occupy the upper
                // two bits of the 4x4 matrix, low-frequency bits the lower ones.
                float lo = 2.0 * x0 + 3.0 * y0 - 4.0 * x0 * y0;
                float hi = 2.0 * x1 + 3.0 * y1 - 4.0 * x1 * y1;
                return 4.0 * lo + hi;
            }

            // Exact sRGB transfer functions. The ground layer is an sRGB RGBA32
            // texture, so its hardware decode uses this curve. Using Unity's
            // approximate GammaTo/LinearToGamma helpers for the float strip can
            // make identical seam colors render differently in Linear projects.
            float3 LinearToSrgbExact(float3 c)
            {
                c = max(c, 0.0);
                float3 lo = 12.92 * c;
                float3 hi = 1.055 * pow(c, 1.0 / 2.4) - 0.055;
                return lerp(hi, lo, 1.0 - step(0.0031308, c));
            }

            float3 SrgbToLinearExact(float3 c)
            {
                c = max(c, 0.0);
                float3 lo = c / 12.92;
                float3 hi = pow((c + 0.055) / 1.055, 2.4);
                return lerp(hi, lo, 1.0 - step(0.04045, c));
            }

            float3 QuantizeWithDither(float3 rgb, float threshold)
            {
                // Quantize 8-bit sRGB channels after sampling, in screen space.
                #if defined(UNITY_COLORSPACE_GAMMA)
                    float3 encoded = rgb;
                #else
                    float3 encoded = LinearToSrgbExact(rgb);
                #endif

                encoded = min(floor(saturate(encoded) * 255.0 + threshold), 255.0) * (1.0 / 255.0);

                #if defined(UNITY_COLORSPACE_GAMMA)
                    return encoded;
                #else
                    return SrgbToLinearExact(encoded);
                #endif
            }

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 color = (tex2D(_MainTex, i.texcoord) + _TextureSampleAdd) * i.color;

                float ditherEnabled = (i.texcoord.y >= _SkyStart) ? _DitherSky : _DitherEdge;
                if (ditherEnabled > 0.5)
                {
                    float bayer = Bayer4x4(i.vertex.xy);
                    float threshold = (bayer + 0.5) * (1.0 / 16.0);
                    color.rgb = QuantizeWithDither(color.rgb, threshold);
                }

                #ifdef UNITY_UI_CLIP_RECT
                    color.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                    clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
