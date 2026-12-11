// a stamp struck into the item (maker's mark, date letter, assay mark) as the appraiser sees it.
// Looked at straight it is only a faint dent. Tilt the item until the desk lamp's light skims across the
// surface (raking light, the way worn hallmarks are really read): the metal around it lights up while the dent
// stays dark, so the mark reads crisp, and the rim of the dent on the lamp's side catches a thin bright line.
// Light from straight on washes the dent flat again, light from behind does nothing.
// The desk tells the shader where its lamp is (_HallmarkLight, _HallmarkLightColor)
Shader "Osama/Shop/Hallmark"
{
    Properties
    {
        [PerRendererData] _MainTex ("Stamp", 2D) = "white" {}
        _Ink ("Inside The Dent", Color) = (0.11, 0.085, 0.06, 1)
        _Rest ("Seen Without The Lamp", Range(0, 1)) = 0.35
        _Catch ("Mirror Glint (higher = tighter)", Range(2, 64)) = 9
        _Sheen ("Shine Around It", Range(0, 2)) = 0.9
        _Edge ("Lit Rim Of The Dent", Range(0, 40)) = 14
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Cull Off
        Lighting Off
        ZWrite Off
        // premultiplied: the shine adds light, the dent takes it away
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Ink;
            float _Rest, _Catch, _Sheen, _Edge;

            // from the appraisal desk: where its lamp is (w = 1 when there is one) and its colour times its strength
            float4 _HallmarkLight;
            float4 _HallmarkLightColor;

            v2f vert(appdata v)
            {
                v2f o;
                // sprites are often batched with their vertices already in world space, the matrix copes with both
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.world);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                float a = tex.a * i.color.a;

                // the stamp lies flat on the item: its facing comes from how the position changes across the screen
                float3 n = normalize(cross(ddy(i.world), ddx(i.world)));
                float3 v = normalize(_WorldSpaceCameraPos - i.world);
                if (dot(n, v) < 0.0) n = -n;

                float3 l = _HallmarkLight.w > 0.5 ? normalize(_HallmarkLight.xyz - i.world) : v;
                float3 h = normalize(l + v);
                float nl = dot(n, l);
                // raking light: strongest when the lamp only just reaches over the surface (about 85 degrees off
                // it), gone once the lamp is behind it, fading as the light comes round to the front
                float rake = smoothstep(-0.22, 0.06, nl) * (1.0 - smoothstep(0.3, 0.62, nl));
                // and on a shiny piece, the lamp bouncing straight into the eye
                float mirror = pow(saturate(dot(n, h)), _Catch) * saturate(nl * 4.0);
                float glint = saturate(max(rake, mirror)) * _HallmarkLight.w;
                float3 lamp = _HallmarkLightColor.rgb;

                // a soft round patch of shine over the spot, the stamp sits inside it
                float2 q = i.uv * 2.0 - 1.0;
                float patch = saturate(1.0 - dot(q, q));
                patch *= patch;

                // the rim of the dent that faces the lamp: where the stamp's edge runs across the light's direction on screen
                float3 lv = mul((float3x3)UNITY_MATRIX_V, l);
                float2 toLight = normalize(lv.xy + 1e-5);
                float2 slope = float2(ddx(a), -ddy(a));
                float rimLit = saturate(dot(slope, toLight) * _Edge);

                float seen = lerp(_Rest, 1.0, saturate(glint * 1.6));
                float3 ink = lerp(_Ink.rgb, tex.rgb * 0.6, 0.35);

                float3 col = ink * a * seen;
                col += lamp * glint * (patch * _Sheen * (1.0 - a) + rimLit * 1.4);
                return fixed4(col, a * seen);
            }
            ENDCG
        }
    }
}
