Shader "Redliner/RuneRing"
{
    Properties
    {
        _MainTex ("Rune Texture", 2D) = "white" {}
        [HDR] _Color ("Tint Color", Color) = (0.38, 0.74, 1.0, 0.85)
        _RotationSpeed ("Rotation Speed (rad/s)", Float) = 0.25
        _PulseSpeed ("Pulse Speed", Float) = 1.6
        _PulseMin ("Pulse Min", Range(0.1, 1.0)) = 0.72
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _RotationSpeed;
                float _PulseSpeed;
                float _PulseMin;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float angle = fmod(_Time.y * _RotationSpeed, 6.2831853);
                float s = sin(angle);
                float c = cos(angle);

                float2 centered = IN.uv - 0.5;
                float2 rotated;
                rotated.x = centered.x * c - centered.y * s;
                rotated.y = centered.x * s + centered.y * c;
                float2 uv = rotated + 0.5;

                // Smooth circular mask inside quad to avoid edge clipping
                float dist = length(centered) * 2.0;
                float edgeMask = 1.0 - smoothstep(0.92, 1.0, dist);

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float pulse = lerp(_PulseMin, 1.0, 0.5 + 0.5 * sin(_Time.y * _PulseSpeed));
                half4 outCol = tex * _Color;
                outCol.a *= edgeMask * pulse;
                outCol.rgb *= pulse;
                return outCol;
            }
            ENDHLSL
        }
    }
}
