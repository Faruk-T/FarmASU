Shader "FarmASU/OrganicSoilBlend"
{
    Properties
    {
        _BaseMap ("Soil Diffuse (World XZ)", 2D) = "white" {}
        _BumpMap ("Soil Normal (World XZ)", 2D) = "bump" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _WorldScale ("World UV Scale", Float) = 0.42
        _BumpScale ("Normal Strength", Range(0, 2)) = 1.0
        _EdgeSoftness ("Outer Edge Feather", Range(0.02, 0.35)) = 0.14
        _NoiseAmp ("Outer Edge Organic Noise", Range(0.0, 0.25)) = 0.085
        _Smoothness ("Wet Sheen", Range(0, 1)) = 0.15
        [PerRendererData] _Neighbors ("Neighbors (N,S,E,W)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Geometry+10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float  _WorldScale;
                float  _BumpScale;
                float  _EdgeSoftness;
                float  _NoiseAmp;
                float  _Smoothness;
                float4 _Neighbors; // x = North (+Z), y = South (-Z), z = East (+X), w = West (-X)
            CBUFFER_END

            // Smooth 2D value noise for organic soil-to-grass border
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float FbmNoise(float2 p)
            {
                float v = 0.0;
                v += ValueNoise(p * 2.2) * 0.60;
                v += ValueNoise(p * 5.7) * 0.30;
                v += ValueNoise(p * 12.4) * 0.10;
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Continuous world-space XZ UVs eliminate all repeating seams between adjacent plots!
                float2 worldUV = IN.positionWS.xz * _WorldScale;
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, worldUV) * _BaseColor;

                // Subtle macro color variation across the merged field so it looks completely natural
                float macro = FbmNoise(IN.positionWS.xz * 0.35);
                albedo.rgb *= lerp(0.90, 1.08, macro);

                // World-space normal perturbation
                half3 tangentNorm = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, worldUV), _BumpScale);
                float3 N = normalize(IN.normalWS + float3(tangentNorm.x, 0.0, tangentNorm.y) * 0.65);

                // Organic feathered mask ONLY on outer edges (sides without a neighbor plot)
                // uv.x: 0 = West (-X), 1 = East (+X); uv.y: 0 = South (-Z), 1 = North (+Z)
                float edgeNoise = (FbmNoise(IN.positionWS.xz * 1.9) - 0.5) * 2.0 * _NoiseAmp;

                float distN = (1.0 - IN.uv.y) + edgeNoise;
                float distS = IN.uv.y + edgeNoise;
                float distE = (1.0 - IN.uv.x) + edgeNoise;
                float distW = IN.uv.x + edgeNoise;

                float maskN = lerp(smoothstep(0.02, 0.02 + _EdgeSoftness, distN), 1.0, step(0.5, _Neighbors.x));
                float maskS = lerp(smoothstep(0.02, 0.02 + _EdgeSoftness, distS), 1.0, step(0.5, _Neighbors.y));
                float maskE = lerp(smoothstep(0.02, 0.02 + _EdgeSoftness, distE), 1.0, step(0.5, _Neighbors.z));
                float maskW = lerp(smoothstep(0.02, 0.02 + _EdgeSoftness, distW), 1.0, step(0.5, _Neighbors.w));

                float alpha = maskN * maskS * maskE * maskW;
                clip(alpha - 0.02);

                // URP Directional Sun Lighting + Shadows + Ambient SH
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndotl = saturate(dot(N, mainLight.direction));
                half3 diffuse = mainLight.color * (ndotl * mainLight.shadowAttenuation);

                // Subtle wet soil specular highlight
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 halfVec = normalize(mainLight.direction + viewDir);
                half spec = pow(saturate(dot(N, halfVec)), 28.0) * _Smoothness * 0.35 * mainLight.shadowAttenuation;

                half3 ambient = SampleSH(N);
                half3 finalColor = albedo.rgb * (ambient + diffuse) + mainLight.color * spec;
                finalColor = MixFog(finalColor, IN.fogFactor);

                return half4(finalColor, saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
