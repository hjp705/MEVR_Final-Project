Shader "Farm Field/Ridge Surface"
{
    Properties { _Color ("Vegetation", Color) = (0.31,0.43,0.24,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface Surf Lambert
        #pragma target 3.0
        fixed4 _Color;
        struct Input { float3 worldPos; float3 worldNormal; };
        void Surf(Input input, inout SurfaceOutput output)
        {
            float3 p = input.worldPos;
            float broad = sin(dot(p, float3(0.083, 0.19, 0.054)) + 0.8 * sin(p.z * 0.14));
            float fine = sin(dot(p, float3(0.31, -0.24, 0.22))) * sin(dot(p, float3(0.22, 0.41, -0.35)));
            float rocks = smoothstep(0.25, 0.61, 1.0 - saturate(normalize(input.worldNormal).y) + 0.09 * broad);
            fixed3 grass = _Color.rgb * (0.83 + 0.16 * broad + 0.07 * fine);
            fixed3 exposed = fixed3(0.32, 0.30, 0.23) * (0.92 + 0.1 * fine);
            output.Albedo = lerp(grass, exposed, rocks);
            output.Alpha = 1;
        }
        ENDCG
    }
}
