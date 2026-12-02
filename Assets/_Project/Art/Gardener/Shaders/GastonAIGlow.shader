// owner 5 - the soft border of Gaston's bubble when the AI answers: the garden's colours (leaf, sky, lilac, sun)
// turn slowly around the bubble, with one brighter head, like the "thinking" glow of AI assistants.
// A UI shader (same base as UI/Default): one pass, no blur, works on the Quest.
Shader "GardenWise/GastonAIGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Glow shape", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Turn ("How far the colours have turned (set by GardenerPanel)", Float) = 0
        _Aspect ("Width / height of the bubble", Float) = 3
        _Head ("Brightness of the running head", Range(0, 1)) = 0.5
        _Leaf ("Leaf", Color) = (0.71, 0.89, 0.55, 1)
        _Sky ("Sky", Color) = (0.49, 0.78, 0.95, 1)
        _Lilac ("Lilac", Color) = (0.79, 0.72, 1, 1)
        _Sun ("Sun", Color) = (1, 0.78, 0.34, 1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 world : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipRect;
            float _Turn;
            float _Aspect;
            float _Head;
            fixed4 _Leaf;
            fixed4 _Sky;
            fixed4 _Lilac;
            fixed4 _Sun;

            v2f vert(appdata input)
            {
                v2f output;
                output.world = input.vertex;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }

            // the four colours one after the other, around the bubble, back to the first one
            fixed3 Palette(float t)
            {
                float step = frac(t) * 4.0;
                float blend = smoothstep(0.0, 1.0, frac(step));
                if (step < 1.0) return lerp(_Leaf.rgb, _Sky.rgb, blend);
                if (step < 2.0) return lerp(_Sky.rgb, _Lilac.rgb, blend);
                if (step < 3.0) return lerp(_Lilac.rgb, _Sun.rgb, blend);
                return lerp(_Sun.rgb, _Leaf.rgb, blend);
            }

            fixed4 frag(v2f input) : SV_Target
            {
                // angle around the centre of the bubble, measured as if it were square
                float2 p = input.uv - 0.5;
                p.x *= _Aspect;
                float turn = atan2(p.y, p.x) / 6.2831853 + 0.5;
                float moving = turn + _Turn;

                fixed3 colour = Palette(moving);
                // one brighter head runs around the edge, the rest stays soft
                float head = pow(0.5 + 0.5 * cos(6.2831853 * (turn - _Turn * 1.5)), 6.0);
                colour *= lerp(0.85, 1.25, head * _Head);

                fixed4 result = fixed4(colour, tex2D(_MainTex, input.uv).a) * input.color;
                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(input.world.xy, _ClipRect);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
