// Three colours from horizon to top, and a low sun with a glow around it.
Shader "Track Tycoon/Low Sun Sky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.25, 0.56, 0.86, 1)
        _MiddleColor ("Middle", Color) = (0.5, 0.75, 0.92, 1)
        _HorizonColor ("Horizon", Color) = (0.84, 0.93, 0.97, 1)
        _MiddleHeight ("Middle Height", Range(0.05, 0.9)) = 0.3
        _GlowColor ("Sky Around The Sun", Color) = (1, 0.8, 0.5, 1)
        _GlowAmount ("Glow Amount", Range(0, 1)) = 0
        _GlowNear ("Glow Near The Sun, Degrees", Range(1, 60)) = 10
        _GlowWide ("Glow Far Around, Degrees", Range(1, 120)) = 34
        _DiscColor ("Sun Disc", Color) = (1, 1, 1, 1)
        _DiscPower ("Sun Disc Brightness", Float) = 0
        _GroundColor ("Below The Horizon", Color) = (0.5, 0.5, 0.5, 0)
        _SunDirection ("Towards The Sun", Vector) = (0, 1, 0, 0)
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

            half4 _TopColor, _MiddleColor, _HorizonColor, _GlowColor, _DiscColor, _GroundColor;
            half _MiddleHeight, _GlowAmount, _GlowNear, _GlowWide, _DiscPower;
            float4 _SunDirection;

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
                float3 direction = normalize(input.direction);
                half height = saturate(direction.y);
                // Both blends run on without an end point. A blend that stops somewhere shows there as an arc in the sky.
                half3 color = lerp(_HorizonColor.rgb, _MiddleColor.rgb, 1 - exp(-2.2 * height / _MiddleHeight));
                color = lerp(color, _TopColor.rgb, pow(height, 1.5));
                float towards = dot(direction, normalize(_SunDirection.xyz));
                float angle = degrees(acos(clamp(towards, -1, 1)));
                // Mixed in and not added, so the sky never gets brighter than the glow itself and has no burnt-out edge.
                half glow = 0.45 * exp(-pow(angle / _GlowNear, 1.2)) + 0.55 * exp(-pow(angle / _GlowWide, 2));
                color = lerp(color, _GlowColor.rgb, _GlowAmount * glow);
                color += _DiscColor.rgb * (_DiscPower * smoothstep(0.9995, 0.99985, towards));
                color = lerp(color, _GroundColor.rgb, _GroundColor.a * smoothstep(0, 0.08, -direction.y));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
