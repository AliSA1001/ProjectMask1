// rain hitting the porch boards in the main menu: a bright speck where each drop lands and a faint ring opening
// round it, each in its own square of the deck.
// a drop of water throws light every way, so the rings are seen wherever light reaches them:
// warm near the lantern, white for a moment when the lightning goes, and hardly at all in the dark
Shader "Osama/Menu/Splash"
{
    Properties
    {
        _Cell ("Square Size (m)", Float) = 0.07
        _Ring ("Ring Size (m)", Float) = 0.024
        _Life ("Ring Life (s)", Float) = 0.28
        _Every ("Seconds Between Drops In A Square", Float) = 2.2
        _LampTint ("By The Lantern", Color) = (1, 0.66, 0.34, 1)
        _FlashTint ("In The Lightning", Color) = (0.8, 0.88, 1, 1)
        _Bright ("Brightness", Float) = 1.1
        _Reach ("Lantern Reach (m)", Float) = 1.7
        _Dark ("Seen In The Dark", Range(0, 0.2)) = 0.015
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            float _Cell, _Ring, _Life, _Every, _Bright, _Reach, _Dark;
            float4 _LampTint, _FlashTint;
            // set by MainMenu, ShopFront and Storm
            float _MenuTime, _MenuLampFlicker, _MenuLightning, _MenuIndoors;
            float4 _MenuLampWorld;

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.world.xz / _Cell;
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;

                // every square has its own clock, so the drops never fall in step
                float wait = _Every * (0.6 + 0.8 * Hash21(cell));
                float t = _MenuTime / wait + Hash21(cell + 17.3) * 7.0;
                float drop = floor(t);
                float age = frac(t) * wait;                       // seconds since this square's last drop
                // each drop lands somewhere else in its square
                float2 c = (float2(Hash21(cell + drop * 1.31), Hash21(cell + drop * 2.17 + 5.0)) - 0.5) * 0.5;

                float life = saturate(age / _Life);
                float r = length(f - c) * _Cell;                  // metres from where it landed
                float fade = (1.0 - life) * (1.0 - life) * (1.0 - life);
                float ring = smoothstep(_Ring * 0.3, 0.0, abs(r - _Ring * sqrt(life))) * fade * 0.22;
                float speck = smoothstep(_Ring * 0.3, 0.0, r) * saturate(1.0 - life * 3.0);
                float splash = (ring + speck * 1.5) * step(age, _Life);

                float3 toLamp = _MenuLampWorld.xyz - i.world;
                float lamp = _Reach * _Reach / max(dot(toLamp, toLamp), 0.01) * (1.0 + _MenuLampFlicker);
                float3 light = _LampTint.rgb * lamp + _FlashTint.rgb * _MenuLightning * 0.45 + _Dark;
                return fixed4(splash * light * _Bright * (1.0 - _MenuIndoors), 1.0);
            }
            ENDCG
        }
    }
}
