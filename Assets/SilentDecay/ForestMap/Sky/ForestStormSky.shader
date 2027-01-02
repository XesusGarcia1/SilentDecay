Shader "SilentDecay/ForestStormSky"
{
    Properties
    {
        _CloudTex ("Storm Clouds RGB (Heavy/Wisp/Detail)", 2D) = "gray" {}
        _ZenithColor ("Zenith Night Color", Color) = (0.022, 0.034, 0.056, 1)
        _MidSkyColor ("Mid Sky Storm Color", Color) = (0.055, 0.078, 0.112, 1)
        _CloudDarkColor ("Storm Cloud Belly Color", Color) = (0.020, 0.026, 0.036, 1)
        _CloudLitColor ("Moonlit Cloud Edge Color", Color) = (0.19, 0.25, 0.34, 1)
        _HorizonFogColor ("Horizon Fog Color", Color) = (0.018, 0.024, 0.030, 1)
        _MoonDir ("Moon Direction (XYZ)", Vector) = (0.36, 0.62, 0.69, 0)
        _LightningDir ("Lightning Direction (XYZ)", Vector) = (0.0, 0.5, 0.86, 0)
        _LightningFlash ("Lightning Cloud Flash", Range(0, 1)) = 0
        _Tension ("Loop Tension", Range(0, 1)) = 0
        _WindSpeed ("Cloud Wind Speed", Range(0, 2)) = 1.0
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

        Pass
        {
            Name "ForestStormSkyPass"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirWS  : TEXCOORD0;
            };

            TEXTURE2D(_CloudTex);
            SAMPLER(sampler_CloudTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _MidSkyColor;
                float4 _CloudDarkColor;
                float4 _CloudLitColor;
                float4 _HorizonFogColor;
                float4 _MoonDir;
                float4 _LightningDir;
                float  _LightningFlash;
                float  _Tension;
                float  _WindSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.viewDirWS  = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.viewDirWS);
                float up = saturate(dir.y);

                // 1. Gradiente nocturno profundo (permite que las copas de los pinos recorten su silueta con realismo)
                float3 skyCol = lerp(_MidSkyColor.rgb, _ZenithColor.rgb, pow(up, 0.65));

                // 2. Proyección curva de domo de nubes de tormenta en 2 capas con paralaje real
                float2 domeUV = dir.xz / (max(dir.y, 0.0) + 0.30);
                float t = _Time.y * _WindSpeed;
                float2 uv1 = domeUV * 0.22 + t * float2(0.0085, 0.0050);
                float2 uv2 = domeUV * 0.40 + t * float2(0.0175, 0.0105) + float2(0.37, 0.19);

                float3 sample1 = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uv1).rgb;
                float3 sample2 = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uv2).rgb;

                // Densidad orgánica de nubes (se cierra un poco más conforme avanza la tensión del bucle)
                float cloudBase = sample1.r * 0.68 + sample2.g * 0.42;
                float cloudDensity = saturate((cloudBase - (0.24 - _Tension * 0.09)) * 1.65);
                float cloudWisp = saturate(sample2.g * 0.75 + sample1.g * 0.35);

                // 3. Luna llena pálida con cráteres reales y halo brumoso semitapado por las nubes
                float3 moonDir = normalize(_MoonDir.xyz);
                float moonDot = dot(dir, moonDir);

                // Disco lunar con cráteres (usando proyección tangencial local para que nunca se estire)
                float3 moonRight = normalize(cross(float3(0.0, 1.0, 0.0), moonDir));
                float3 moonUp    = cross(moonDir, moonRight);
                float2 moonLocalUV = float2(dot(dir, moonRight), dot(dir, moonUp)) * 10.5 + 0.5;
                float moonCrater = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, moonLocalUV).b;

                float moonDisc = smoothstep(0.9983, 0.9991, moonDot);
                float3 moonTint = lerp(float3(0.84, 0.90, 0.98), float3(0.88, 0.76, 0.70), _Tension * 0.55);
                float3 moonSurface = moonTint * lerp(0.62, 1.08, moonCrater);

                // Halo atmosférico húmedo de tormenta alrededor de la luna
                float haloTight = pow(saturate(moonDot), 46.0);
                float haloWide  = pow(saturate(moonDot), 6.5);
                float3 haloTint = lerp(float3(0.46, 0.60, 0.78), float3(0.62, 0.44, 0.42), _Tension * 0.65);

                // Las nubes oscuras que pasan frente a la luna la velan parcialmente y brillan en sus bordes (silver lining)
                float moonVisibility = saturate(1.0 - cloudDensity * 0.86);
                skyCol += moonSurface * moonDisc * (0.28 + 0.72 * moonVisibility);
                skyCol += haloTint * (haloTight * 0.42 + haloWide * 0.16) * (0.35 + 0.65 * moonVisibility);

                // 4. Sombreado realista de nubes: panzas oscuras + bordes plateados iluminados por la luna
                float silverEdge = saturate(cloudWisp * (1.0 - cloudDensity * 0.65)) * (0.22 + haloWide * 1.35 + haloTight * 0.9);
                float3 cloudCol = lerp(_CloudDarkColor.rgb, _CloudLitColor.rgb, saturate(sample1.g * 0.55 + silverEdge));

                // 5. Fogonazo eléctrico DENTRO de las nubes durante los relámpagos del ForestHorrorDirector
                if (_LightningFlash > 0.001)
                {
                    float3 boltDir = normalize(_LightningDir.xyz);
                    float boltFocus = pow(saturate(dot(dir, boltDir)), 2.6);
                    float crackLight = saturate(sample2.b * 0.75 + (1.0 - cloudDensity) * 0.45);
                    float3 electricCol = float3(0.58, 0.76, 1.0);
                    float flashStrength = _LightningFlash * (0.28 + boltFocus * 1.15) * (0.45 + crackLight * 0.85);
                    cloudCol += electricCol * flashStrength;
                    skyCol   += electricCol * (_LightningFlash * 0.22 * (0.4 + boltFocus * 0.6));
                }

                // Mezclar las nubes sobre el cielo nocturno (se atenúan naturalmente cerca del horizonte)
                float cloudMask = cloudDensity * smoothstep(0.02, 0.22, dir.y);
                float3 finalSky = lerp(skyCol, cloudCol, cloudMask * 0.92);

                // 6. Integración invisible con la niebla exponencial del bosque en el horizonte
                float horizonBlend = smoothstep(0.0, 0.26, dir.y);
                finalSky = lerp(_HorizonFogColor.rgb, finalSky, horizonBlend);

                return half4(finalSky, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
