// A cartoon smear behind a thrown projectile (see ProjectileSmear): inked
// streaks, each in the colour of its own band of the projectile's sprite.
// Drawn on a TrailRenderer whose alpha runs from 1 (head) to 0 (tail).
Shader "GARA/ProjectileSmear"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Projectile Sprite", 2D) = "white" {}
        _SpriteRect ("Sprite UV Rect (min, max)", Vector) = (0, 0, 1, 1)
        _OutlineColor ("Outline", Color) = (0.03, 0.02, 0.04, 1)
        _OutlineWidth ("Outline Width (of the trail's)", Range(0, 0.2)) = 0.055
        _Streaks ("Streaks", Range(1, 8)) = 5
        _Raggedness ("Tail Raggedness", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode"="Universal2D" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            #define BAND_SAMPLES 12

            sampler2D _MainTex;
            float4 _SpriteRect;
            fixed4 _OutlineColor;
            float _OutlineWidth;
            float _Streaks;
            float _Raggedness;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 along : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.along = float2(1 - v.color.a, v.uv.y);
                return o;
            }

            // The band's main colour: the sample most like the others. Vivid
            // ones count for more, the sprite's ink for nothing.
            float3 BandColor(float height)
            {
                float3 colors[BAND_SAMPLES];
                float weights[BAND_SAMPLES];
                int s;
                for (s = 0; s < BAND_SAMPLES; s++)
                {
                    float2 at = lerp(_SpriteRect.xy, _SpriteRect.zw, float2((s + 0.5) / BAND_SAMPLES, height));
                    float4 c = tex2Dlod(_MainTex, float4(at, 0, 2));
                    float high = max(c.r, max(c.g, c.b));
                    float low = min(c.r, min(c.g, c.b));
                    colors[s] = c.rgb;
                    weights[s] = c.a * smoothstep(0.02, 0.2, high) * (0.15 + high - low);
                }

                float3 best = 1;
                float bestScore = -1;
                for (s = 0; s < BAND_SAMPLES; s++)
                {
                    float score = 0;
                    for (int other = 0; other < BAND_SAMPLES; other++)
                    {
                        float3 gap = colors[s] - colors[other];
                        score += weights[other] * exp(-12 * dot(gap, gap));
                    }

                    score *= weights[s];
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = colors[s];
                    }
                }

                return best;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float along = i.along.x;
                float across = i.along.y;
                float count = round(_Streaks);

                // Rounded head, so it isn't cut flat once the projectile lands.
                float nose = saturate(along / 0.15);
                float head = sqrt(saturate(1 - (1 - nose) * (1 - nose)));

                // How deep inside the closest streak this pixel is.
                float depth = -1;
                float band = 0;
                for (int s = 0; s < 8; s++)
                {
                    if (s >= count)
                    {
                        break;
                    }

                    float middle = (s + 0.5) / count;
                    float side = abs(middle - 0.5) * 2;
                    float reach = 1 - _Raggedness * (0.55 * side + 0.45 * frac(s * 0.618 + 0.3));
                    float taper = sqrt(saturate(1 - along / reach));
                    float centre = lerp(0.5, middle, head * (1 - 0.35 * along));
                    float streakWidth = (0.5 / count + _OutlineWidth) * taper * head;
                    // Keeps the outer streaks inside the trail's own edges.
                    centre = clamp(centre, streakWidth, 1 - streakWidth);
                    float inside = streakWidth - abs(across - centre);
                    if (inside > depth)
                    {
                        depth = inside;
                        band = middle;
                    }
                }

                float soft = max(fwidth(across), 0.0001);
                float alpha = saturate(depth / soft);
                clip(alpha - 0.01);
                float fill = saturate((depth - _OutlineWidth) / soft);
                float3 color = lerp(_OutlineColor.rgb, BandColor(lerp(0.12, 0.88, band)), fill);
                return fixed4(color, alpha);
            }
            ENDCG
        }
    }
}
