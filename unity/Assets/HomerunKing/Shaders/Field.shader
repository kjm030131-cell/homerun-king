// Field.shader — 그라운드 (URP). 예전: 260m 를 4096 텍스처 한 장에 구워서 잔디가 흐리고 들쭉날쭉(6cm/픽셀 + 최근접 샘플)
//  지금: 영역 마스크(R 잔디 · G 흙 · B 워닝트랙 · A 바깥) 위에 실제 크기로 반복하는 잔디·흙 텍스처(밉맵·이방성) +
//        두 배율 섞기(반복 무늬 안 보이게) + 잔디 깎은 대각 체크 무늬 + 잔디/흙 경계 립 → 가까이서도 멀리서도 고른 잔디
//  라인(석회)은 텍스처가 아니라 얇은 메시(BallparkBuilder)라 항상 선명
Shader "HomerunKing/Field"
{
    Properties
    {
        _Mask ("Region Mask (R grass G dirt B track A outside)", 2D) = "red" {}
        _Grass ("Grass", 2D) = "green" {}
        _Dirt ("Infield Dirt", 2D) = "white" {}
        _Track ("Warning Track", 2D) = "white" {}
        _Outside ("Outside", 2D) = "gray" {}
        _GrassTile ("Grass tile (m)", Float) = 2.2
        _DirtTile ("Dirt tile (m)", Float) = 2.6
        _GrassTint ("Grass tint", Color) = (0.78, 0.86, 0.72, 1)
        _DirtTint ("Dirt tint", Color) = (0.92, 0.86, 0.82, 1)
        _StripeW ("Mow stripe (m)", Float) = 7.0
        _StripeK ("Mow contrast", Float) = 0.07
        _Spec ("Grass sheen", Float) = 0.06
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Mask_ST; float _GrassTile, _DirtTile, _StripeW, _StripeK, _Spec; float4 _GrassTint, _DirtTint;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            TEXTURE2D(_Grass); SAMPLER(sampler_Grass);
            TEXTURE2D(_Dirt); SAMPLER(sampler_Dirt);
            TEXTURE2D(_Track); SAMPLER(sampler_Track);
            TEXTURE2D(_Outside); SAMPLER(sampler_Outside);
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; float fog : TEXCOORD2; };
            V vert (A i)
            {
                V o; o.wp = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.wp); o.uv = i.uv; o.fog = ComputeFogFactor(o.pos.z); return o;
            }
            // 두 배율 섞기: 같은 텍스처를 1배·0.27배(회전) 로 뽑아 밝기만 섞음 → 반복 격자 안 보임
            float3 Tile2(TEXTURE2D_PARAM(t, s), float2 p, float tile)
            {
                float3 a = SAMPLE_TEXTURE2D(t, s, p / tile).rgb;
                float2 q = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) / (tile * 3.7);
                float3 b = SAMPLE_TEXTURE2D(t, s, q).rgb;
                float lb = dot(b, float3(0.3, 0.59, 0.11)), la = dot(a, float3(0.3, 0.59, 0.11));
                return lerp(a, a * (lb / max(la, 0.05)), 0.45);
            }
            float4 frag (V i) : SV_Target
            {
                float4 m = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv);
                float2 p = i.wp.xz;
                // 잔디 + 깎은 무늬(45° 체크, 바깥으로 갈수록 넓게) + 결
                float3 g = Tile2(TEXTURE2D_ARGS(_Grass, sampler_Grass), p, _GrassTile) * _GrassTint.rgb;
                float sw = _StripeW * (1 + saturate(length(p) / 120) * 0.4);
                float c45 = 0.70710678; float2 r = float2(p.x * c45 + p.y * c45, -p.x * c45 + p.y * c45) / sw;
                float2 fr = abs(frac(r) - 0.5); float2 sq = smoothstep(0.23, 0.27, fr); // 칸 경계를 살짝 부드럽게
                float chk = abs(sq.x - sq.y);                                        // 0/1 체크
                float3 V3 = normalize(_WorldSpaceCameraPos - i.wp);
                float view = saturate(abs(dot(normalize(float2(c45, c45)), normalize(V3.xz + 1e-4)))); // 보는 방향에 따라 무늬 세기 달라짐(실제 잔디 결)
                g *= 1 + _StripeK * (chk * 2 - 1) * (0.6 + 0.8 * view);
                float3 d = Tile2(TEXTURE2D_ARGS(_Dirt, sampler_Dirt), p, _DirtTile) * _DirtTint.rgb;
                float3 t = Tile2(TEXTURE2D_ARGS(_Track, sampler_Track), p, _DirtTile * 1.3) * float3(0.86, 0.8, 0.78);
                float3 o = SAMPLE_TEXTURE2D(_Outside, sampler_Outside, p / 4).rgb * 0.6;
                float wsum = max(1e-3, m.r + m.g + m.b + m.a);
                float3 alb = (g * m.r + d * m.g + t * m.b + o * m.a) / wsum;
                // 잔디 옆 흙 립(살짝 어둡게)
                float lip = saturate(m.r * 3) * saturate(m.g * 3); alb *= 1 - 0.22 * lip;
                // 조명
                float3 n = float3(0, 1, 0);
                float4 sc = TransformWorldToShadowCoord(i.wp);
                Light L = GetMainLight(sc);
                float ndl = saturate(dot(n, L.direction));
                float3 col = alb * (L.color * ndl * L.shadowAttenuation + SampleSH(n));
                float3 h = normalize(L.direction + V3); col += L.color * pow(saturate(dot(n, h)), 24) * _Spec * m.r * L.shadowAttenuation;
                #if defined(_ADDITIONAL_LIGHTS)
                uint cnt = GetAdditionalLightsCount();
                InputData inputData = (InputData)0; inputData.positionWS = i.wp; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                LIGHT_LOOP_BEGIN(cnt)
                    Light a = GetAdditionalLight(lightIndex, i.wp, half4(1, 1, 1, 1));
                    col += alb * a.color * saturate(dot(n, a.direction)) * a.distanceAttenuation * a.shadowAttenuation;
                LIGHT_LOOP_END
                #endif
                col = MixFog(col, i.fog);
                return float4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            float4 v (float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half f () : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            float4 v (float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 f () : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
}
