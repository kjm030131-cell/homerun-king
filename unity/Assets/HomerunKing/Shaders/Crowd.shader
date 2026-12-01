// Crowd.shader — 관중 빌보드 (웹 stadium/crowd.js 이식)
// 1명 = 사각형 1장. 4꼭짓점이 같은 좌석 위치(vertex)를 갖고, uv0.xy(-0.5~0.5, 0~1)만큼 카메라 쪽으로 세운다(세로축 고정 빌보드)
// 아틀라스 채널: R = 옷(정점색으로 칠함), G = 피부, B = 머리카락·모자, A = 모양
// uv0.zw = 아틀라스 칸(열, 0), uv1 = (난수, 응원석 1/0), uv2 = (피부 밝기, 음영, 크기)
Shader "HomerunKing/Crowd"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _Light ("Light", Color) = (0.7, 0.68, 0.66, 1)
        _QW ("Quad Width", Float) = 0.64
        _QH ("Quad Height", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "IgnoreProjector"="True" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _Light; float _CrowdExcite; // 전역(Shader.SetGlobalFloat) — 홈런 등 흥분도
             float _QW; float _QH;
            struct appdata { float4 vertex : POSITION; float4 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; float4 uv2 : TEXCOORD2; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 shirt : TEXCOORD1; float3 skin : TEXCOORD2; float shade : TEXCOORD3; UNITY_FOG_COORDS(4) };
            v2f vert (appdata v)
            {
                v2f o;
                float3 anchor = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                float rnd = v.uv1.x, cheer = v.uv1.y, sc = v.uv2.z;
                float t = _Time.y;
                float ph = t * (5.0 + rnd * 3.0) + rnd * 40.0;
                float act = saturate(cheer * 0.55 + _CrowdExcite) * step(0.3, rnd + _CrowdExcite * 0.8 + cheer * 0.4);
                float jump = max(0.0, sin(ph)) * 0.32 * act + sin(t * 1.1 + rnd * 20.0) * 0.012;
                float up = step(0.45, act) * step(0.0, sin(ph * 0.5 + rnd * 6.0));
                float3 toCam = _WorldSpaceCameraPos - anchor; toCam.y = 0;
                float3 right = normalize(float3(toCam.z, 0, -toCam.x) + float3(1e-4, 0, 0));
                float3 p = anchor + right * (v.uv0.x * _QW * sc) + float3(0, v.uv0.y * _QH * sc + jump, 0);
                o.pos = UnityWorldToClipPos(p);
                // 아틀라스 4열 x 2행 (아래 행 = 앉음, 위 행 = 만세)
                o.uv = float2((v.uv0.z + v.uv0.x + 0.5) / 4.0, (up + v.uv0.y) / 2.0);
                o.shirt = v.color.rgb;
                o.skin = float3(v.uv2.x, v.uv2.x * 0.74, v.uv2.x * 0.58);
                o.shade = v.uv2.y;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                clip(t.a - 0.4);
                float3 c = i.shirt * t.r + i.skin * t.g + float3(0.035, 0.03, 0.028) * t.b;
                fixed4 col = fixed4(c * _Light.rgb * i.shade, 1);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
