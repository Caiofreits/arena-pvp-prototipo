// Shader único do cenário: cor por vértice (sem texturas) e brilho opcional.
// Vértice: rgb = cor do material; alfa = quanto aquela parte brilha (0 = nada).
//          uv.x = quanto a peça aceita "topo" automático (neve ou musgo nas faces viradas para cima);
//          uv.y = quanto balança com o vento (folhas, capim, chamas).
// O brilho pulsa devagar (brasas, cristais, lanternas), com fase pela posição para não pulsar tudo junto.
// Barato para celular: Lambert, sem texturas, um único material para o mapa inteiro.
// Primeiro SubShader: URP (recebe a sombra do sol no perfil Alto). Segundo: reserva para o Built-in.
Shader "Arena/VertexLit"
{
    Properties
    {
        _Color ("Tom", Color) = (1, 1, 1, 1)
        _EmissionBoost ("Força do brilho", Float) = 2
        _PulseSpeed ("Velocidade do pulso", Float) = 1.5
        _PulseAmount ("Intensidade do pulso", Range(0, 1)) = 0.3
        _TopColor ("Cor do topo (neve, musgo)", Color) = (1, 1, 1, 1)
        _TopAmount ("Cobertura do topo", Range(0, 1)) = 0
        _WindStrength ("Força do vento", Float) = 0.06
        _ShadowStrength ("Força da sombra", Range(0, 1)) = 0.65
        _AmbSky ("Ambiente de cima", Color) = (0.5, 0.5, 0.5, 1)
        _AmbEquator ("Ambiente do lado", Color) = (0.4, 0.4, 0.4, 1)
        _AmbGround ("Ambiente de baixo", Color) = (0.3, 0.3, 0.3, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 150

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _EmissionBoost;
            half _PulseSpeed;
            half _PulseAmount;
            half4 _TopColor;
            half _TopAmount;
            half _WindStrength;
            half _ShadowStrength;
            half4 _AmbSky;
            half4 _AmbEquator;
            half4 _AmbGround;
        CBUFFER_END

        // Balanço do vento só no plano, proporcional à altura do vértice acima da base da peça (uv.y).
        float3 ApplyWind(float3 positionWS, half sway)
        {
            float t = _Time.y;
            float w = sin(t * 1.7 + positionWS.x * 0.45 + positionWS.z * 0.3) + 0.5 * sin(t * 2.9 + positionWS.z * 0.8);
            positionWS.xz += float2(w, w * 0.6) * (_WindStrength * sway);
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Névoa de guerra (globais definidas pelo FogOfWar): textura de 1 pixel por metro, 1 = visto, 0 = névoa.
            // _ArenaFogRect = (x mínimo, z mínimo, 1 / comprimento, 1 / largura). Desligada (_ArenaFogOn = 0) fora da partida.
            TEXTURE2D(_ArenaFogTex);
            SAMPLER(sampler_ArenaFogTex);
            float4 _ArenaFogRect;
            half _ArenaFogOn;
            half4 _ArenaFogTint;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half topMask : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 positionWS = ApplyWind(TransformObjectToWorld(v.positionOS.xyz), v.uv.y);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.topMask = v.uv.x;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half3 albedo = i.color.rgb * _Color.rgb;
                half top = saturate((n.y - 0.6) * 5.0) * i.topMask * _TopAmount;
                albedo = lerp(albedo, _TopColor.rgb, top);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                half shadow = lerp(1.0, light.shadowAttenuation, _ShadowStrength);
                half ndl = saturate(dot(n, light.direction));
                // Ambiente em três cores (céu, horizonte, chão), igual ao Trilight do mapa e sem depender da sonda de luz.
                half3 ambient = n.y > 0 ? lerp(_AmbEquator.rgb, _AmbSky.rgb, n.y) : lerp(_AmbEquator.rgb, _AmbGround.rgb, -n.y);
                half3 lit = albedo * (light.color * ndl * shadow + ambient);

                half wave = sin(_Time.y * _PulseSpeed + i.positionWS.x * 0.7 + i.positionWS.z * 0.45);
                half pulse = 1.0 - _PulseAmount * (0.5 - 0.5 * wave); // entre 1 - A e 1: nunca negativo
                lit += i.color.rgb * i.color.a * _EmissionBoost * pulse;

                // Fora da visão do time: escuro, quase sem cor e puxado para o azul (o cenário ainda se lê).
                if (_ArenaFogOn > 0.5)
                {
                    float2 fogUv = (i.positionWS.xz - _ArenaFogRect.xy) * _ArenaFogRect.zw;
                    // 4 amostras a ~0,75 m em volta e uma curva suave: a borda vira um círculo, sem os degraus de 1 m da grade.
                    float2 o = _ArenaFogRect.zw * 0.75;
                    half seen = SAMPLE_TEXTURE2D(_ArenaFogTex, sampler_ArenaFogTex, fogUv + float2(o.x, o.y)).r
                              + SAMPLE_TEXTURE2D(_ArenaFogTex, sampler_ArenaFogTex, fogUv + float2(-o.x, o.y)).r
                              + SAMPLE_TEXTURE2D(_ArenaFogTex, sampler_ArenaFogTex, fogUv + float2(o.x, -o.y)).r
                              + SAMPLE_TEXTURE2D(_ArenaFogTex, sampler_ArenaFogTex, fogUv + float2(-o.x, -o.y)).r;
                    seen = smoothstep(0.15, 0.85, seen * 0.25);
                    half gray = dot(lit, half3(0.299, 0.587, 0.114));
                    half3 hidden = lerp(gray.xxx, lit, 0.3) * 0.4 + _ArenaFogTint.rgb * 0.08;
                    lit = lerp(hidden, lit, seen);
                }

                lit = MixFog(lit, i.fogFactor);
                return half4(lit, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            float4 vert(Attributes v) : SV_POSITION
            {
                float3 positionWS = ApplyWind(TransformObjectToWorld(v.positionOS.xyz), v.uv.y);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    // Reserva para o Built-in Render Pipeline (projeto sem URP configurado).
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 150

        CGPROGRAM
        #pragma surface surf Lambert noforwardadd nolightmap nodynlightmap nodirlightmap nometa nolppv noshadowmask

        fixed4 _Color;
        half _EmissionBoost;
        half _PulseSpeed;
        half _PulseAmount;
        fixed4 _TopColor;
        half _TopAmount;

        struct Input
        {
            float4 color : COLOR;
            float3 worldPos;
            float3 worldNormal;
        };

        void surf (Input IN, inout SurfaceOutput o)
        {
            half top = saturate((IN.worldNormal.y - 0.6) * 5.0) * _TopAmount;
            o.Albedo = lerp(IN.color.rgb * _Color.rgb, _TopColor.rgb, top * 0.5);
            half wave = sin(_Time.y * _PulseSpeed + IN.worldPos.x * 0.7 + IN.worldPos.z * 0.45);
            half pulse = 1.0 - _PulseAmount * (0.5 - 0.5 * wave);
            o.Emission = IN.color.rgb * IN.color.a * _EmissionBoost * pulse;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
