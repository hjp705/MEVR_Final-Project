Shader "Marine/Flight Deck"
{
    Properties
    {
        _MainTex ("Asphalt 02 base color", 2D) = "white" {}
        _BumpMap ("Asphalt 02 normal", 2D) = "bump" {}
        _Roughness ("Asphalt 02 roughness", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface Surf Standard fullforwardshadows
        #pragma target 3.0
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex, _BumpMap, _Roughness;

        struct Input
        {
            float2 uv_MainTex;
        };

        float Stripe(float distance, float halfWidth)
        {
            float aa = max(0.015, 0.5 * fwidth(distance));
            return 1 - smoothstep(halfWidth - aa, halfWidth + aa, abs(distance));
        }

        float Span(float x, float start, float end)
        {
            float aa = max(0.035, 0.5 * fwidth(x));
            return smoothstep(start - aa, start + aa, x) * (1 - smoothstep(end - aa, end + aa, x));
        }

        void Surf(Input input, inout SurfaceOutputStandard output)
        {
            float2 deck = input.uv_MainTex;
            float x = deck.x;
            float z = deck.y;
            float2 uv = deck / 3.0;
            float3 asphalt = tex2D(_MainTex, uv).rgb;
            float3 macro = tex2D(_MainTex, uv * 0.24 + 0.37).rgb;
            float3 baseColor = asphalt * (0.58 + 0.45 * macro) + float3(0.018, 0.023, 0.029);
            float wear = saturate(dot(asphalt, float3(0.35, 0.4, 0.25)) * 2.1);

            float lane = Span(z, -13, 110);
            float dash = Span(frac((z + 3) / 13), 0.09, 0.57);
            float white = (Stripe(x, 0.18) * dash + Stripe(abs(x) - 6, 0.13)) * lane;
            white = saturate(white + Stripe(z + 9.0, 0.22) * Span(x, -6, 6));
            float yellow = (Stripe(abs(x) - 8.5, 0.15) + Stripe(abs(x) - 8.95, 0.105)) * lane;
            yellow = saturate(yellow + Stripe(z + 5, 0.23) * Span(x, -5.85, 5.85));
            baseColor = lerp(baseColor, float3(0.68, 0.70, 0.68) * (0.68 + 0.32 * wear), white * 0.91);
            baseColor = lerp(baseColor, float3(0.86, 0.58, 0.085) * (0.74 + 0.26 * wear), yellow * 0.93);

            float offset = 0.19 * sin(z * 0.24) + 0.13 * sin(z * 0.57);
            float tracks = Stripe(abs(x - offset) - 1.55, 0.27);
            tracks += Stripe(abs(x + 0.22) - 2.03, 0.19) * 0.48;
            tracks += Stripe(x - 0.21 * sin(z * 0.34), 0.18) * 0.33;
            float rubber = tracks * Span(z, -4, 42) * (1 - smoothstep(9, 42, z));
            rubber *= (0.52 + 0.28 * sin(z * 0.62 + x * 3.4) + 0.16 * sin(z * 1.9)) * (0.65 + 0.35 * wear);
            output.Albedo = baseColor * (1 - saturate(rubber) * 0.62);
            output.Normal = UnpackScaleNormal(tex2D(_BumpMap, uv), 0.55);
            output.Smoothness = (1 - tex2D(_Roughness, uv).r) * 0.43 + max(white, yellow) * 0.045;
            output.Metallic = 0;
            output.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}

