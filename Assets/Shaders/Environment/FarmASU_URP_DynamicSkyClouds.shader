Shader "FarmASU/URP_DynamicSkyClouds"
{
    Properties
    {
        [Header(Tenkoku Cloud and Star Textures)]
        _CloudTexA ("Clouds A (Cirrus G / Stratus B)", 2D) = "black" {}
        _CloudTexB ("Clouds B (Cumulus R / Detail A)", 2D) = "black" {}
        _StarTex ("Night Starfield (Tycho)", 2D) = "black" {}
        _MoonTex ("Moon Surface Texture", 2D) = "white" {}

        [Header(Sky Gradient)]
        _SkyZenithColor ("Sky Zenith Color", Color) = (0.18, 0.44, 0.82, 1)
        _SkyHorizonColor ("Sky Horizon Color", Color) = (0.66, 0.82, 0.94, 1)
        _GroundColor ("Ground Bounce Color", Color) = (0.36, 0.44, 0.30, 1)
        _HorizonExponent ("Horizon Exponent", Range(0.5, 8.0)) = 2.6

        [Header(Sun and Moon)]
        _SunDir ("Sun Direction", Vector) = (0.3, 0.6, 0.5, 0)
        _SunColor ("Sun Color", Color) = (1.0, 0.95, 0.82, 1)
        _SunDiscSize ("Sun Disc Size", Range(0.005, 0.08)) = 0.026
        _SunHaloIntensity ("Sun Halo Intensity", Range(0.0, 3.0)) = 0.85
        _MoonDir ("Moon Direction", Vector) = (-0.3, 0.5, -0.5, 0)
        _MoonColor ("Moon Color", Color) = (0.94, 0.96, 1.0, 1)
        _MoonSize ("Moon Angular Radius", Range(0.02, 0.14)) = 0.052
        _NightFactor ("Night Factor", Range(0.0, 1.0)) = 0.0
        _StarIntensity ("Star Intensity", Range(0.0, 2.0)) = 1.0

        [Header(Cloud Lighting and Coverage)]
        _CloudLightColor ("Cloud Lit Top Color", Color) = (1.0, 0.99, 0.96, 1)
        _CloudShadowColor ("Cloud Shadow Belly Color", Color) = (0.58, 0.66, 0.78, 1)
        _CloudSilverLiningColor ("Cloud Silver Lining Color", Color) = (1.0, 0.82, 0.55, 1)
        _CloudCoverage ("Cumulus Coverage", Range(0.0, 1.0)) = 0.46
        _CirrusCoverage ("Cirrus Coverage", Range(0.0, 1.0)) = 0.35
        _CloudDensity ("Cloud Density", Range(0.0, 1.5)) = 0.92
        _CloudScale ("Cloud UV Scale", Range(0.08, 1.5)) = 0.28
        _CloudOffset ("Cloud Wind Offset", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "FarmASUDynamicSkyClouds"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudTexA);
            SAMPLER(sampler_CloudTexA);
            TEXTURE2D(_CloudTexB);
            SAMPLER(sampler_CloudTexB);
            TEXTURE2D(_StarTex);
            SAMPLER(sampler_StarTex);
            TEXTURE2D(_MoonTex);
            SAMPLER(sampler_MoonTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _SkyZenithColor;
                float4 _SkyHorizonColor;
                float4 _GroundColor;
                float _HorizonExponent;

                float4 _SunDir;
                float4 _SunColor;
                float _SunDiscSize;
                float _SunHaloIntensity;
                float4 _MoonDir;
                float4 _MoonColor;
                float _MoonSize;
                float _NightFactor;
                float _StarIntensity;

                float4 _CloudLightColor;
                float4 _CloudShadowColor;
                float4 _CloudSilverLiningColor;
                float _CloudCoverage;
                float _CirrusCoverage;
                float _CloudDensity;
                float _CloudScale;
                float4 _CloudOffset;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirWS  : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.viewDirWS = input.positionOS.xyz;
                return output;
            }

            float SampleCumulusDensity(float2 uv, float coverage)
            {
                float4 cB = SAMPLE_TEXTURE2D(_CloudTexB, sampler_CloudTexB, uv);
                float4 cA = SAMPLE_TEXTURE2D(_CloudTexA, sampler_CloudTexA, uv * 0.62 + float2(0.17, 0.31));
                float detail = SAMPLE_TEXTURE2D(_CloudTexB, sampler_CloudTexB, uv * 2.85 + float2(0.41, -0.23)).a;

                float baseShape = max(cB.r, max(cB.g, cB.b)) * 0.72 + cA.b * 0.36;
                float sculpted = baseShape - (1.0 - detail) * 0.16;

                float threshold = lerp(0.76, 0.14, saturate(coverage));
                float softness = lerp(0.24, 0.32, saturate(coverage));
                return smoothstep(threshold, threshold + softness, sculpted);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDirWS);
                float3 sunDir = normalize(_SunDir.xyz);
                float3 moonDir = normalize(_MoonDir.xyz);

                // 1. Atmospheric Sky Gradient
                float up = saturate(dir.y);
                float horizonBlend = pow(1.0 - up, _HorizonExponent);
                float3 skyCol = lerp(_SkyZenithColor.rgb, _SkyHorizonColor.rgb, horizonBlend);

                if (dir.y < 0.0)
                {
                    float groundT = saturate(-dir.y * 5.5);
                    skyCol = lerp(_SkyHorizonColor.rgb, _GroundColor.rgb, groundT);
                }

                // 2. Directional Sun Glow and Disc
                float sunDot = dot(dir, sunDir);
                float sunAboveHorizon = smoothstep(-0.08, 0.12, sunDir.y);
                float dayVis = (1.0 - _NightFactor * 0.92) * sunAboveHorizon;

                float sunHalo = pow(saturate(sunDot), 10.0) * 0.38 + pow(saturate(sunDot), 96.0) * 0.75;
                float sunDisc = smoothstep(1.0 - _SunDiscSize * 0.015, 1.0 - _SunDiscSize * 0.004, sunDot);
                skyCol += _SunColor.rgb * (sunHalo * _SunHaloIntensity + sunDisc * 2.4) * dayVis;

                float sunHorizonScatter = pow(saturate(sunDot * 0.5 + 0.5), 3.0) * pow(1.0 - up, 3.2);
                skyCol += _CloudSilverLiningColor.rgb * sunHorizonScatter * 0.22 * dayVis;

                // 3. Starry Night Sky and Detailed Textured Full Moon (Tenkoku tex_moonsphere)
                if (_NightFactor > 0.01 && dir.y > -0.02)
                {
                    float2 starUV = float2(atan2(dir.z, dir.x) * 0.15915494 + 0.5, asin(clamp(dir.y, -1.0, 1.0)) * 0.31830989 + 0.5);
                    float3 starSample = SAMPLE_TEXTURE2D(_StarTex, sampler_StarTex, starUV * float2(2.0, 1.5)).rgb;
                    float starLuma = max(starSample.r, max(starSample.g, starSample.b));
                    float starMask = smoothstep(0.14, 0.55, starLuma) * smoothstep(0.02, 0.28, dir.y);
                    float twinkle = 0.80 + 0.20 * sin(_Time.y * 2.4 + starUV.x * 180.0 + starUV.y * 130.0);
                    skyCol += starSample * starMask * twinkle * _NightFactor * _StarIntensity * 1.45;

                    float moonAbove = smoothstep(-0.04, 0.10, moonDir.y);
                    float moonVis = saturate(_NightFactor * 1.35) * moonAbove;
                    float moonDot = dot(dir, moonDir);

                    // Soft silvery atmospheric moonlight halo around the moon
                    float moonHalo = pow(saturate(moonDot), 18.0) * 0.34 + pow(saturate(moonDot), 90.0) * 0.45;
                    skyCol += _MoonColor.rgb * moonHalo * moonVis;

                    // Crisp textured lunar disc projected onto local moon tangent basis
                    float3 worldUpRef = abs(moonDir.y) > 0.96 ? float3(1.0, 0.0, 0.0) : float3(0.0, 1.0, 0.0);
                    float3 moonRight = normalize(cross(worldUpRef, moonDir));
                    float3 moonUp = normalize(cross(moonDir, moonRight));

                    float2 moonLocal = float2(dot(dir, moonRight), dot(dir, moonUp)) / max(0.01, _MoonSize);
                    float moonRad = length(moonLocal);
                    if (moonDot > 0.0 && moonRad < 1.06)
                    {
                        float2 moonUV = moonLocal * 0.48 + 0.5;
                        float3 moonTex = SAMPLE_TEXTURE2D(_MoonTex, sampler_MoonTex, moonUV).rgb;
                        float discMask = 1.0 - smoothstep(0.92, 1.02, moonRad);
                        // Gentle spherical limb darkening + luminous pale-silver boost
                        float limb = lerp(0.76, 1.15, sqrt(saturate(1.0 - moonRad * moonRad)));
                        float3 moonSurface = lerp(float3(0.78, 0.84, 0.92), moonTex * 1.35 + 0.18, 0.82) * _MoonColor.rgb * limb;
                        skyCol = lerp(skyCol, moonSurface * 1.45, discMask * moonVis);
                    }
                }

                // 4. Perspective-Projected Multi-Layer Clouds
                if (dir.y > 0.005)
                {
                    float2 domeUV = dir.xz / (dir.y + 0.24);
                    float horizonFade = smoothstep(0.005, 0.18, dir.y);

                    // High-altitude Cirrus streaks (Tenkoku CloudsA.g)
                    float2 cirrusUV = domeUV * (_CloudScale * 0.68) + _CloudOffset.zw;
                    float cirrusRaw = SAMPLE_TEXTURE2D(_CloudTexA, sampler_CloudTexA, cirrusUV).g;
                    float cirrusAlpha = smoothstep(0.32, 0.82, cirrusRaw) * _CirrusCoverage * 0.52 * horizonFade;

                    float3 cirrusCol = lerp(_CloudShadowColor.rgb, _CloudLightColor.rgb, 0.78);
                    skyCol = lerp(skyCol, cirrusCol, cirrusAlpha);

                    // Billowy Sculpted Cumulus with Sun Self-Shadowing and Silver Lining
                    float2 cumulusUV = domeUV * _CloudScale + _CloudOffset.xy;
                    float density = SampleCumulusDensity(cumulusUV, _CloudCoverage);

                    float3 activeLightDir = lerp(sunDir, moonDir, _NightFactor);
                    float2 lightStep = normalize(activeLightDir.xz + float2(0.0001, 0.0001)) * 0.032;
                    float shadowSample = SampleCumulusDensity(cumulusUV + lightStep, _CloudCoverage);

                    float selfLight = saturate(1.0 - shadowSample * 0.72 + (1.0 - density) * 0.22);
                    float forwardScatter = pow(saturate(dot(dir, activeLightDir)), 6.0);
                    float silverLining = forwardScatter * (1.0 - density * 0.55) * saturate(density * 1.8);

                    float3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudLightColor.rgb, selfLight);
                    cloudCol += _CloudSilverLiningColor.rgb * silverLining * lerp(0.85, 0.28, _NightFactor);

                    cloudCol = lerp(_SkyHorizonColor.rgb, cloudCol, lerp(0.38, 1.0, smoothstep(0.03, 0.34, dir.y)));

                    float cumulusAlpha = saturate(density * _CloudDensity) * horizonFade;
                    skyCol = lerp(skyCol, cloudCol, cumulusAlpha);
                }

                return half4(skyCol, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
