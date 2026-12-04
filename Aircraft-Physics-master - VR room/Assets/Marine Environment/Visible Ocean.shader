Shader "Marine/Visible Ocean"
{
    Properties
    {
        _DeepColor ("Deep water", Color) = (0.055, 0.23, 0.34, 1)
        _SurfaceColor ("Wave highlights", Color) = (0.27, 0.53, 0.61, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _DeepColor;
            fixed4 _SurfaceColor;

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.world.xz;
                float phase = dot(p, float2(0.32, 0.49)) + 1.6 * sin(dot(p, float2(-0.13, 0.16)));
                float crossed = dot(p, float2(-0.21, 0.32)) + sin(dot(p, float2(0.15, 0.09)));
                float bands = (0.5 + 0.5 * sin(phase)) * (0.7 + 0.3 * sin(crossed));
                float fine = 0.5 + 0.5 * sin(dot(p, float2(0.93, -0.71)) + 2.1 * sin(crossed));
                float detail = 1.0 - smoothstep(0.7, 3.2, fwidth(phase));
                float fineDetail = 1.0 - smoothstep(0.5, 2.4, fwidth(p.x) + fwidth(p.y));
                float3 view = normalize(_WorldSpaceCameraPos - input.world);
                float grazing = 1.0 - saturate(view.y);
                float highlights = 0.10 + 0.18 * grazing + detail * (0.38 * bands + 0.12 * pow(bands, 5));
                highlights += 0.11 * fine * fineDetail;
                fixed4 color = lerp(_DeepColor, _SurfaceColor, saturate(highlights));
                UNITY_APPLY_FOG(input.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
}


