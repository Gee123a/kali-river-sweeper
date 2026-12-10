// Wesley (Shaders): far scenery behind the scene fog (the volcanoes of SM_Env_LatarLuar).
// The scene uses ExponentialSquared fog at 0.004, so anything past ~450 m is fully fogged and
// would vanish. This shader draws a soft aerial-perspective silhouette instead: a ground-to-peak
// colour ramp, gentle sun shading on the facets, then a fixed blend towards the fog colour
// (_Haze) that does not grow with distance. Unlit, no shadows, opaque.
Shader "KALI/Env/DistantHaze"
{
    Properties
    {
        _BaseColor ("Foot Colour", Color) = (0.30, 0.40, 0.36, 1)
        _TopColor ("Peak Colour", Color) = (0.46, 0.44, 0.44, 1)
        _Haze ("Haze (blend to fog colour)", Range(0, 1)) = 0.55
        _Shade ("Sun Shading", Range(0, 1)) = 0.35
        _PeakY ("Peak Height (object space)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "DistantHaze"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TopColor;
                half _Haze;
                half _Shade;
                float _PeakY;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float h : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.h = saturate(v.positionOS.y / max(_PeakY, 1e-4));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                Light sun = GetMainLight();
                half ndl = saturate(dot(normalize(i.normalWS), sun.direction)) * 0.5 + 0.5;   // wrapped, no black side
                half3 col = lerp(_BaseColor.rgb, _TopColor.rgb, smoothstep(0.0, 1.0, i.h));
                col *= lerp(1.0, ndl * 1.25, _Shade);
                col = lerp(col, unity_FogColor.rgb, _Haze * (1.0 - 0.35 * i.h));               // peaks read a touch clearer
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
