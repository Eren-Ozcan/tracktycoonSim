// Thin lines on the ground. The mesh is a wider strip whose uv.x is the distance from the middle of the line in
// metres. The line is drawn inside it at least a pixel wide, and paler instead of thinner, so it never breaks up.
Shader "Track Tycoon/Fading Line"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.62, 0.65, 0.7, 1)
        _HalfWidth ("Half Width (m)", Float) = 0.02
        _FadeStart ("Fade Start (m)", Float) = 8
        _FadeEnd ("Fade End (m)", Float) = 26
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            half4 _BaseColor;
            float _HalfWidth;
            float _FadeStart;
            float _FadeEnd;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float side : TEXCOORD1;
            };

            Varyings Vertex(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(position);
                output.world = mul(unity_ObjectToWorld, position).xyz;
                output.side = uv.x;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float range = distance(input.world, _WorldSpaceCameraPos);
                float fade = saturate((_FadeEnd - range) / (_FadeEnd - _FadeStart));
                float pixel = max(fwidth(input.side), 1e-5);
                float drawn = max(_HalfWidth, pixel * 0.5);
                float line01 = saturate((drawn - abs(input.side)) / pixel + 0.5) * (_HalfWidth / drawn);
                return half4(_BaseColor.rgb, _BaseColor.a * fade * line01);
            }
            ENDHLSL
        }
    }
}
