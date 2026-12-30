// Dùng riêng trong Editor bởi ShadeBaker. Tọa độ clip tự tính để hàng 0 của texture luôn ứng với v = 0.
Shader "Hidden/Game/ShadeBake"
{
    CGINCLUDE
    #include "UnityCG.cginc"

    float4 ToClip(float2 uv, float depth)
    {
        float2 clip = uv * 2 - 1;
        #if UNITY_UV_STARTS_AT_TOP
            clip.y = -clip.y;
        #endif
        return float4(clip, depth, 1);
    }

    float3 _BakeCenter, _BakeRight, _BakeUp, _BakeForward;
    float _BakeHalfSize;

    float3 ToLight(float3 position)
    {
        float3 offset = position - _BakeCenter;
        return float3(float2(dot(offset, _BakeRight), dot(offset, _BakeUp)) / _BakeHalfSize * 0.5 + 0.5, dot(offset, _BakeForward));
    }
    ENDCG

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        // 0: khoảng cách gần nguồn sáng nhất của vật chắn.
        Pass
        {
            BlendOp Min
            Blend One One

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            sampler2D _ClipMap;
            float _UseClip;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float depth : TEXCOORD1; };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                float3 light = ToLight(mul(unity_ObjectToWorld, float4(input.vertex.xyz, 1)).xyz);
                output.position = ToClip(light.xy, 0.5);
                output.uv = input.texcoord.xy;
                output.depth = light.z;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                if (_UseClip > 0.5) clip(tex2D(_ClipMap, input.uv).a - 0.5);
                return input.depth;
            }
            ENDCG
        }

        // 1: vị trí hoặc pháp tuyến của mặt trên cùng, nhìn từ trên xuống.
        Pass
        {
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 _SurfaceRect;
            float _OutputNormal;
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.world = mul(unity_ObjectToWorld, float4(input.vertex.xyz, 1)).xyz;
                output.normal = UnityObjectToWorldNormal(input.normal);
                float height = saturate((output.world.y + 200) / 400);
                #if !defined(UNITY_REVERSED_Z)
                    height = 1 - height;
                #endif
                output.position = ToClip((output.world.xz - _SurfaceRect.xy) * _SurfaceRect.zw, height);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(_OutputNormal > 0.5 ? normalize(input.normal) : input.world, 1);
            }
            ENDCG
        }

        // 2: cộng dồn tỉ lệ nhìn thấy nguồn sáng của từng điểm.
        Pass
        {
            Blend One One

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            sampler2D_float _PointPositions, _PointNormals, _DepthMap;
            float4 _DepthMap_TexelSize;
            float _DepthBias, _NormalOffset, _UseCosine;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings output;
                output.uv = float2((id << 1) & 2, id & 2);
                output.position = ToClip(output.uv, 0.5);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float4 position = tex2Dlod(_PointPositions, float4(input.uv, 0, 0));
                float3 normal = tex2Dlod(_PointNormals, float4(input.uv, 0, 0)).xyz;
                float3 light = ToLight(position.xyz + normal * _NormalOffset);
                float visible = 0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float blocker = tex2Dlod(_DepthMap, float4(light.xy + float2(x, y) * _DepthMap_TexelSize.xy, 0, 0)).r;
                        visible += blocker >= light.z - _DepthBias ? 1.0 / 9.0 : 0;
                    }
                }
                float weight = position.w * (_UseCosine > 0.5 ? saturate(dot(normal, -_BakeForward)) : 1);
                return float4(visible * weight, weight, 0, 0);
            }
            ENDCG
        }
    }
}
