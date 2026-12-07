// A standing pane of glass for the 2D renderer, drawn on a sprite quad
// (UV 0-1, pivot at the bottom): a plain rectangle with no frame, in a flat
// cartoon style. Two layers sandwich whatever stands "inside" the glass:
//   _Part 0 (back): the glass body: a light tint at _PaneAlpha, a touch
//                   brighter toward the top, so the stage shows through.
//   _Part 1 (front): reflections on the glass surface, over the figure:
//                   crisp, hard-edged light stripes along a slant (a wide +
//                   thin pair near the top-left corner, a smaller pair near
//                   the bottom-right), and now and then a sharp, opaque
//                   glint (a narrow bar trailed by a thinner one) that
//                   sweeps across, then rests for _GlintRest seconds. Each
//                   stripe pair flashes as the glint crosses it, with a
//                   four-point sparkle at the main stripe's tip, and
//                   shimmers faintly in between.
//   _Part 2 (edges): plain vertex colour, for the crack edges of the
//                   shards it breaks into (see MirrorScreenEffect.Shatter).
// _Ripple (0-1) sends rings out from the centre on both layers, for when
// something enters or leaves the glass. _Fade scales the whole thing.
// _Masked 1: the glass is a figure's shape, not a rectangle. _FigureTex (a
// snapshot of the figure over the same quad) cuts every layer to its
// outline, and the body takes the figure's light and dark (see
// MirrorScreenEffect.OpenFigure).
Shader "GARA/Mirror Pane"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Sprite (unused, white)", 2D) = "white" {}
        [Enum(Back,0,Front,1,Edges,2)] _Part ("Layer", Float) = 0
        _Aspect ("Width / Height", Float) = 0.5

        _PaneTint ("Pane Tint", Color) = (0.72, 0.86, 0.90, 1)
        _PaneAlpha ("Pane Opacity", Range(0, 1)) = 0.32
        _PaneTopLift ("Pane Brighter Toward Top", Range(0, 1)) = 0.12

        _ReflectionColor ("Reflection", Color) = (1, 1, 1, 0.55)
        _ReflectionFlash ("Reflection Flash (opacity added as the glint passes)", Range(0, 1)) = 0.45
        _Shimmer ("Reflection Shimmer Between Glints", Range(0, 0.5)) = 0.12
        _SparkleSize ("Sparkle Size (of glass height)", Range(0, 0.3)) = 0.09
        _Slant ("Slant (rise per run, in glass UV)", Float) = 0.7

        _GlintColor ("Glint", Color) = (1, 1, 1, 1)
        _GlintWidth ("Glint Bar Width", Range(0.005, 0.2)) = 0.035
        _GlintTrailWidth ("Glint Trailing Bar Width", Range(0.002, 0.1)) = 0.01
        _GlintGap ("Glint Gap", Range(0, 0.3)) = 0.07
        _GlintSweep ("Glint Sweep Seconds", Range(0.1, 3)) = 0.9
        _GlintRest ("Glint Rest Seconds", Range(0, 10)) = 2.5

        _Ripple ("Ripple", Range(0, 1)) = 0
        _RippleTime ("Ripple Time", Float) = 0
        _Fade ("Fade", Range(0, 1)) = 1

        [NoScaleOffset] _FigureTex ("Figure Snapshot", 2D) = "white" {}
        [Toggle] _Masked ("Figure-Shaped", Float) = 0
        _FigureAlpha ("Figure Glass Opacity", Range(0, 1)) = 0.85
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode"="Universal2D" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Part;
            float _Aspect;
            fixed4 _PaneTint;
            float _PaneAlpha;
            float _PaneTopLift;
            fixed4 _ReflectionColor;
            float _ReflectionFlash;
            float _Shimmer;
            float _SparkleSize;
            float _Slant;
            fixed4 _GlintColor;
            float _GlintWidth;
            float _GlintTrailWidth;
            float _GlintGap;
            float _GlintSweep;
            float _GlintRest;
            float _Ripple;
            float _RippleTime;
            float _Fade;
            sampler2D _FigureTex;
            float _Masked;
            float _FigureAlpha;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            // Signed distance (in glass heights) to the rectangle's edge:
            // negative inside. p.x is centred, p.y runs 0 (foot) to 1 (top).
            float RectDistance(float2 p)
            {
                float2 q = abs(p - float2(0.0, 0.5)) - float2(_Aspect * 0.5, 0.5);
                return max(q.x, q.y);
            }

            // A hard-edged stripe along the slant: centred at u0 across it,
            // halfWidth thick, running from v0 to v1 along it. aa softens
            // only the edge pixels.
            float Stripe(float u, float v, float u0, float halfWidth, float v0, float v1, float aa)
            {
                float across = 1.0 - smoothstep(halfWidth - aa, halfWidth + aa, abs(u - u0));
                float along = smoothstep(v0 - aa, v0 + aa, v) * (1.0 - smoothstep(v1 - aa, v1 + aa, v));
                return across * along;
            }

            // A four-point star: a bright core and two crossed rays,
            // tapering to points. d is the offset from its centre in glass
            // heights; size its ray length.
            float Sparkle(float2 d, float size)
            {
                float thin = size * 0.1;
                float rayX = saturate(1.0 - abs(d.y) / max(thin * saturate(1.0 - abs(d.x) / size), 1e-5)) * step(abs(d.x), size);
                float rayY = saturate(1.0 - abs(d.x) / max(thin * saturate(1.0 - abs(d.y) / size), 1e-5)) * step(abs(d.y), size);
                float core = saturate(1.0 - length(d) / (size * 0.22));
                return saturate(max(max(rayX, rayY), core));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 figure = tex2D(_FigureTex, i.uv);
                float mask = lerp(1.0, saturate(figure.a * 1.5), _Masked);

                if (_Part > 1.5)
                {
                    fixed4 edge = i.color;
                    edge.a *= _Fade * mask;
                    return edge;
                }

                float2 p = float2((i.uv.x - 0.5) * _Aspect, i.uv.y);
                float d = RectDistance(p);
                float aa = max(fwidth(d), 1e-4);
                float inPane = 1.0 - smoothstep(-aa, aa, d);

                // Rings from the pane's centre, fading as they spread.
                float r = length(p - float2(0.0, 0.5));
                float front = _RippleTime * 1.4;
                float ripple = sin((r - front) * 60.0) * exp(-abs(r - front) * 9.0) * _Ripple;

                fixed4 col;
                if (_Part < 0.5)
                {
                    float3 tint = _PaneTint.rgb + _PaneTopLift * p.y + ripple * 0.15;
                    float alpha = _PaneAlpha;
                    if (_Masked > 0.5)
                    {
                        // The figure's own light and dark, in the glass's tint.
                        float lum = dot(figure.rgb / max(figure.a, 1e-3), float3(0.299, 0.587, 0.114));
                        tint = _PaneTint.rgb * lerp(0.55, 1.2, lum) + _PaneTopLift * p.y + ripple * 0.15;
                        alpha = _FigureAlpha;
                    }

                    col = fixed4(tint, inPane * mask * saturate(alpha + abs(ripple) * 0.2));
                }
                else
                {
                    // Stripe space, in glass-relative units so the layout
                    // holds whatever the glass's shape: s runs 0-1 across
                    // the slant from the bottom-right corner to the
                    // top-left; t runs along it.
                    float2 q = float2(i.uv.x - 0.5, i.uv.y - 0.5);
                    float norm = rsqrt(1.0 + _Slant * _Slant);
                    float s = (q.y - q.x * _Slant) * norm / (norm * (1.0 + _Slant)) + 0.5;
                    float t = (q.x + q.y * _Slant) * norm;
                    s += ripple * 0.01;
                    float sAa = max(fwidth(s), 1e-4);

                    // The glint: an eased sweep from past one corner to past
                    // the other, then a rest with nothing showing.
                    float cycle = _GlintSweep + _GlintRest;
                    float k = saturate(fmod(_Time.y, cycle) / _GlintSweep);
                    float eased = k * k * (3.0 - 2.0 * k);
                    float at = lerp(-0.15, 1.25, eased);
                    float showing = step(k, 0.999);
                    float glint = max(Stripe(s, t, at, _GlintWidth * 0.5, -2.0, 2.0, sAa),
                                      Stripe(s, t, at - _GlintWidth * 0.5 - _GlintGap, _GlintTrailWidth * 0.5, -2.0, 2.0, sAa)) * showing;

                    // Fixed reflections: a wide + thin pair toward the
                    // top-left, a smaller pair toward the bottom-right. Each
                    // pair flashes as the glint crosses it, and shimmers
                    // faintly in between.
                    float pairA = max(Stripe(s, t, 0.80, 0.045, -0.30, 0.30, sAa), Stripe(s, t, 0.71, 0.012, -0.22, 0.22, sAa));
                    float pairB = max(Stripe(s, t, 0.24, 0.025, -0.18, 0.18, sAa), Stripe(s, t, 0.18, 0.008, -0.12, 0.12, sAa));
                    float flashA = exp(-abs(at - 0.76) * 14.0) * showing;
                    float flashB = exp(-abs(at - 0.21) * 14.0) * showing;
                    float shimmerA = _Shimmer * (0.5 + 0.5 * sin(_Time.y * 2.3));
                    float shimmerB = _Shimmer * (0.5 + 0.5 * sin(_Time.y * 2.3 + 2.1));
                    float reflectionAlpha = max(pairA * saturate(_ReflectionColor.a + shimmerA + flashA * _ReflectionFlash),
                                                pairB * saturate(_ReflectionColor.a + shimmerB + flashB * _ReflectionFlash));

                    // A sparkle at the top end of the main stripe, popping
                    // as the glint reaches it. Stripe space back to UV:
                    float slantSq = 1.0 + _Slant * _Slant;
                    float across = (0.80 - 0.5) * (1.0 + _Slant);
                    float alongTip = 0.30 / norm;
                    float2 tip = float2((alongTip - _Slant * across) / slantSq, (across + _Slant * alongTip) / slantSq) + 0.5;
                    float2 fromTip = float2((i.uv.x - tip.x) * _Aspect, i.uv.y - tip.y);
                    float sparkle = Sparkle(fromTip, _SparkleSize * (0.6 + 0.4 * flashA)) * flashA;

                    float reflection = max(reflectionAlpha, sparkle);
                    float rippleLight = abs(ripple) * 0.35;
                    float alpha = max(max(reflection, glint * _GlintColor.a), rippleLight);
                    float3 color = lerp(_ReflectionColor.rgb, _GlintColor.rgb, glint);
                    col = fixed4(color, alpha * inPane * mask);
                }

                col *= i.color;
                col.a *= _Fade;
                return col;
            }
            ENDCG
        }
    }
}
