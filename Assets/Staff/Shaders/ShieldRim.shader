// Force field bubble for see-through glasses: additive glowing grid lines plus a rim and a faint
// fill. The grid is what you see from inside the bubble (a rim alone is invisible from the centre).
Shader "ARena/Shield Rim"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (0.3, 0.75, 1, 0.16)
        _RimPower("Rim Sharpness", Range(0.5, 8)) = 2.5
        _Fill("Centre Glow", Range(0, 1)) = 0.15
        _LineStrength("Grid Brightness", Range(0, 2)) = 0.9
        _LineCount("Grid Lines", Float) = 16
        _AlphaBoost("Brightness From Alpha", Float) = 6
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "ShieldRim"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _RimPower;
                half _Fill;
                half _AlphaBoost;
                half _LineStrength;
                float _LineCount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float3 directionOS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewDirWS = GetWorldSpaceViewDir(positionWS);
                o.directionOS = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                half facing = abs(dot(normalize(i.normalWS), normalize(i.viewDirWS)));
                half rim = pow(1.0h - facing, _RimPower);
                half strength = saturate(_BaseColor.a * _AlphaBoost);

                // Latitude / longitude grid on the sphere, anti-aliased with fwidth.
                float3 d = normalize(i.directionOS);
                float2 grid = float2(atan2(d.z, d.x) / TWO_PI, asin(d.y) / PI) * _LineCount;
                float2 distToLine = abs(frac(grid - 0.5) - 0.5) / max(fwidth(grid), 1e-4);
                half lines = 1.0h - saturate(min(distToLine.x, distToLine.y) - 0.5h);

                half glow = rim + _Fill + lines * _LineStrength;
                return half4(_BaseColor.rgb * glow * strength, 1.0h);
            }
            ENDHLSL
        }
    }
}
