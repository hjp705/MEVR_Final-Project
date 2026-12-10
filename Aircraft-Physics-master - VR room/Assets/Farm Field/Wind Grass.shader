Shader "Farm Field/Wind Grass"
{
    Properties { _Wind ("Wind amplitude", Float) = 0.36 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            struct Input
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                fixed3 color : COLOR;
                UNITY_FOG_COORDS(0)
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float _Wind;
            Varyings Vert(Input input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 world = mul(unity_ObjectToWorld, input.vertex).xyz;
                float wave = 0.56 * sin(_Time.y * 2.3 - world.x * 0.22 - world.z * 0.14);
                wave += 0.26 * sin(_Time.y * 3.1 - world.z * 0.6 + world.x * 0.13);
                input.vertex.xz += float2(0.91, 0.43) * input.color.a * input.color.a * _Wind * (0.42 + wave);
                output.position = UnityObjectToClipPos(input.vertex);
                output.color = input.color.rgb * (0.87 + 0.05 * wave);
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }
            fixed4 Frag(Varyings input) : SV_Target
            {
                fixed4 color = fixed4(input.color, 1);
                UNITY_APPLY_FOG(input.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
}
