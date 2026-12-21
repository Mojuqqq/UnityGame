Shader "TwistIQ/UI/RoundedImageAdvanced"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
        [HideInInspector] _HalfSize ("Half Size", Vector) = (50,50,0,0)
        [HideInInspector] _Radii ("TL TR BR BL", Vector) = (24,24,24,24)
        [HideInInspector] _FillStart ("Fill Start", Vector) = (1,1,1,1)
        [HideInInspector] _FillEnd ("Fill End", Vector) = (1,1,1,1)
        [HideInInspector] _BorderStart ("Border Start", Vector) = (0,0,0,1)
        [HideInInspector] _BorderEnd ("Border End", Vector) = (0,0,0,1)
        [HideInInspector] _FillGradientMode ("Fill Gradient Mode", Float) = 0
        [HideInInspector] _GradientDirs ("Gradient Directions", Vector) = (0,1,0,1)
        [HideInInspector] _BorderParams ("Width Softness Opacity Feather", Vector) = (0,0,1,1)
        [HideInInspector] _BorderReveal ("Direction Visibility Feather", Vector) = (1,0,1,0)
        [HideInInspector] _IsShapeMask ("Is Shape Mask", Float) = 0
        [HideInInspector] _ShadowCount ("Shadow Count", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Rounded UI"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #define MAX_SHADOWS 6
            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 local : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 local : TEXCOORD0;
                float4 mask : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float4 _Color, _ClipRect;
            float _UIMaskSoftnessX, _UIMaskSoftnessY;
            float4 _HalfSize, _Radii;
            float4 _FillStart, _FillEnd, _BorderStart, _BorderEnd;
            float4 _GradientDirs, _BorderParams, _BorderReveal;
            float _IsShapeMask, _ShadowCount, _FillGradientMode;
            float4 _ShadowColors[MAX_SHADOWS];
            float4 _ShadowGeometry[MAX_SHADOWS]; // offset.xy, blur, spread
            float4 _ShadowReveal[MAX_SHADOWS]; // direction.xy, visibility, feather
            float4 _ShadowSettings[MAX_SHADOWS]; // inner = x > .5

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.local = v.local;
                // Same coordinate convention as uGUI's rectangular clipping.
                float4 cr = clamp(_ClipRect, -2e10, 2e10);
                float2 pixelSize = o.vertex.w / max(abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy)), float2(0.0001,0.0001));
                o.mask = float4(v.vertex.xy * 2.0 - cr.xy - cr.zw,
                    0.25 / (0.25 * float2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize)));
                return o;
            }

            // Signed distance to a rounded rectangle. Radii are clamped to half
            // the smaller dimension by the C# component, so each corner fits its quadrant.
            float sdRounded(float2 p, float2 h, float4 radii)
            {
                float r = p.x < 0.0 ? (p.y >= 0.0 ? radii.x : radii.w)
                                    : (p.y >= 0.0 ? radii.y : radii.z);
                float2 q = abs(p) - h + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }
            // Intersection of a ray from the center with the rounded outline.
            // Dividing the point's radius by that intersection produces nested
            // scaled copies of the outline, instead of equidistant insets.
            float contourGradient(float2 p, float2 h, float4 radii)
            {
                float len = length(p);
                if (len <= 0.000001) return 0.0;

                float r = p.x < 0.0 ? (p.y >= 0.0 ? radii.x : radii.w)
                                    : (p.y >= 0.0 ? radii.y : radii.z);
                float2 dir = abs(p) / len;
                float2 side = h / max(dir, float2(0.000001, 0.000001));
                float edge = min(side.x, side.y);
                float2 core = max(h - r, 0.0);
                float2 hit = dir * edge;

                // On a straight edge, the ray meets the rectangle itself.
                // Only rays aimed at a rounded corner meet the corner circle.
                if (r > 0.0 && hit.x > core.x && hit.y > core.y)
                {
                    float along = dot(dir, core);
                    float2 offset = core - dir * along;
                    edge = along + sqrt(max(r * r - dot(offset, offset), 0.0));
                }
                float t = saturate(len / max(edge, 0.000001));
                return smoothstep(0.0, 1.0, t);
            }

            float coverage(float d, float softness)
            {
                float s = max(softness, 0.0001);
                return 1.0 - smoothstep(-s, s, d);
            }
            float projectionSpan(float2 h, float2 dir)
            {
                return max(2.0 * dot(h, abs(dir)), 0.0001);
            }
            float projection(float2 p, float2 h, float2 dir)
            {
                return saturate(0.5 + dot(p, dir) / projectionSpan(h, dir));
            }
            float reveal(float2 p, float2 h, float4 settings, float aa)
            {
                if (settings.z <= 0.0) return 0.0;
                if (settings.z >= 1.0) return 1.0;
                float span = projectionSpan(h, settings.xy);
                float t = 0.5 + dot(p, settings.xy) / span;
                float f = max(settings.w * 0.5, aa) / span;
                return 1.0 - smoothstep(settings.z - f, settings.z + f, t);
            }
            void over(inout float4 dst, float4 straightColor, float opacity)
            {
                float a = saturate(straightColor.a * opacity);
                dst.rgb = straightColor.rgb * a + dst.rgb * (1.0 - a);
                dst.a = a + dst.a * (1.0 - a);
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 p = i.local;
                float2 h = _HalfSize.xy;
                float d = sdRounded(p, h, _Radii);
                float aa = max(0.5 * fwidth(d), 0.001);
                float edge = max(aa, _BorderParams.w * 0.5);
                float body = coverage(d, edge);
                float4 result = float4(0,0,0,0);

                // Outer shadows are composited behind the body, outside the silhouette.
                // A transparent fill therefore stays transparent in the middle.
                [unroll] for (int j = 0; j < MAX_SHADOWS; j++)
                {
                    if (j < _ShadowCount && _ShadowSettings[j].x < 0.5)
                    {
                        float4 g = _ShadowGeometry[j];
                        float ds = sdRounded(p - g.xy, h, _Radii) - g.w;
                        float a = coverage(ds, max(aa, g.z)) * (1.0 - body);
                        a *= reveal(p - g.xy, h, _ShadowReveal[j], aa);
                        over(result, _ShadowColors[j], a);
                    }
                }
                float fillT = projection(p, h, _GradientDirs.xy);
                if (_FillGradientMode > 0.5)
                {
                    fillT = contourGradient(p, h, _Radii);
                }
                float4 fill = lerp(_FillStart, _FillEnd, fillT);
                over(result, fill, body);

                // Inner shadows/highlights are clipped to the original silhouette.
                [unroll] for (int k = 0; k < MAX_SHADOWS; k++)
                {
                    if (k < _ShadowCount && _ShadowSettings[k].x > 0.5)
                    {
                        float4 g = _ShadowGeometry[k];
                        float ds = sdRounded(p - g.xy, h, _Radii) + g.w;
                        float a = (1.0 - coverage(ds, max(aa, g.z))) * body;
                        a *= reveal(p, h, _ShadowReveal[k], aa);
                        over(result, _ShadowColors[k], a);
                    }
                }
                if (_BorderParams.x > 0.0 && _BorderParams.z > 0.0)
                {
                    float s = max(edge, _BorderParams.y);
                    float ring = saturate(coverage(d, s) - coverage(d + _BorderParams.x, s));
                    float4 bc = lerp(_BorderStart, _BorderEnd, projection(p, h, _GradientDirs.zw));
                    float a = ring * _BorderParams.z * reveal(p, h, _BorderReveal, aa);
                    over(result, bc, a);
                }

                float mask = 1.0;
                #ifdef UNITY_UI_CLIP_RECT
                    float2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(i.mask.xy)) * i.mask.zw);
                    mask = m.x * m.y;
                #endif
                result *= mask;
                result.rgb *= i.color.rgb * i.color.a;
                result.a *= i.color.a;
                #ifdef UNITY_UI_ALPHACLIP
                    // A stencil writer uses the shape, never the decorative shadow.
                    if (_IsShapeMask > 0.5)
                    {
                        clip(-d);
                        clip(mask - 0.001);
                    }
                    else clip(result.a - 0.001);
                #endif
                return result;
            }
            ENDCG
        }
    }
    Fallback Off
}
