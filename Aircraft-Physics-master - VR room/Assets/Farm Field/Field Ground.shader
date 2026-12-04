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
            float rows = 0.94 + 0.06 * sin(p.x * 1.45 + sin(p.y * 0.07) * 0.18);
            float mottling = 0.91 + 0.055 * sin(p.x * 0.39 + p.y * 0.18)
                                   + 0.035 * sin(p.x * 2.4 - p.y * 1.8);
            output.Albedo = _Color.rgb * rows * mottling;
            output.Alpha = 1;
        }
        ENDCG
    }
}
