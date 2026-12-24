Shader "Track Tycoon/Gradient Sky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.29, 0.58, 0.86, 1)
        _HorizonColor ("Horizon", Color) = (0.81, 0.91, 0.96, 1)
        _Falloff ("Falloff", Range(0.2, 2)) = 0.55
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            half4 _TopColor;
            half4 _HorizonColor;
            half _Falloff;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vertex(float4 vertex : POSITION)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex);
                output.direction = vertex.xyz;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half height = saturate(normalize(input.direction).y);
                return lerp(_HorizonColor, _TopColor, pow(height, _Falloff));
            }
            ENDHLSL
        }
    }
}
