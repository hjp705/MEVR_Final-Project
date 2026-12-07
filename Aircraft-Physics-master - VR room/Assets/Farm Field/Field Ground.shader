Shader "Farm Field/Ground"
{
    Properties { _Color ("Ground color", Color) = (0.45,0.52,0.25,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface Surf Lambert
        #pragma target 3.0
        fixed4 _Color;
        struct Input { float3 worldPos; };
        void Surf(Input input, inout SurfaceOutput output)
        {
            float2 p = input.worldPos.xz;
            float broad = sin(dot(p, float2(0.31, 0.22)) + 0.8 * sin(p.y * 0.13));
            float fine = sin(dot(p, float2(3.1, -4.7))) * sin(dot(p, float2(5.3, 2.1)));
            float detail = 1.0 - smoothstep(0.08, 0.65, length(fwidth(p)));
            output.Albedo = _Color.rgb * (0.92 + 0.055 * broad + 0.06 * fine * detail);
            output.Alpha = 1;
        }
        ENDCG
    }
}
