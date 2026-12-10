Shader "FarmASU/LockedLandBoundary"
{
    Properties
    {
        _LineColor ("Line Color", Color) = (1.0, 0.20, 0.16, 1.0)
        _CurtainColor ("Curtain Color", Color) = (0.95, 0.14, 0.12, 0.45)
        _GroundLineHeight ("Ground Line Height UV", Range(0.02, 0.35)) = 0.12
        _CurtainPower ("Curtain Fade Power", Range(1.0, 5.0)) = 2.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+50"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _LineColor;
                half4 _CurtainColor;
                half _GroundLineHeight;
                half _CurtainPower;
            CBUFFER_END

            // Driven globally by LandExpansionManager.Update():
            // _BoundaryFocusPos.xyz = player world pos (or build focus)
            // _BoundaryRevealParams = (innerRadius, outerRadius, intensity, pulseTime)
            float4 _BoundaryFocusPos;
            float4 _BoundaryRevealParams;

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float innerR = max(0.5, _BoundaryRevealParams.x);
                float outerR = max(innerR + 0.5, _BoundaryRevealParams.y);
                float intensity = _BoundaryRevealParams.z;
                float animTime = _BoundaryRevealParams.w;

                // Horizontal distance from player/build focus to this exact boundary pixel
                float2 deltaXZ = IN.positionWS.xz - _BoundaryFocusPos.xz;
                float distXZ = length(deltaXZ);

                // Smooth local reveal: 1.0 when close, 0.0 when far away
                float prox = 1.0 - smoothstep(innerR, outerR, distXZ);
                if (prox <= 0.002)
                {
                    discard;
                }
                prox = prox * prox * (3.0 - 2.0 * prox);

                float v = saturate(IN.uv.y);

                // 1. Crisp glowing red ground line hugging the terrain
                float groundLine = smoothstep(_GroundLineHeight, 0.0, v);
                groundLine = groundLine * groundLine;

                // 2. Soft translucent upward-fading red energy curtain
                float curtain = pow(saturate(1.0 - v), _CurtainPower);
                // Gentle vertical scan-shimmer so it feels alive & polished
                float wave = 0.88 + 0.12 * sin(IN.positionWS.x * 1.9 + IN.positionWS.z * 1.9 - animTime * 2.4);
                float topFade = smoothstep(1.0, 0.72, v);

                half3 rgb = lerp(_CurtainColor.rgb, _LineColor.rgb * 1.25, groundLine);
                float alpha = saturate((groundLine * _LineColor.a + curtain * _CurtainColor.a * wave * topFade) * prox * intensity);

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
