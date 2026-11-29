// Editor-only helper for KaliToolIconBaker: draws view-space normals so edges can be inked.
Shader "Hidden/KaliIconNormals"
{
    SubShader
    {
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.n);
                if (n.z < 0) n = -n;
                return float4(n * 0.5 + 0.5, 1);
            }
            ENDCG
        }
    }
}
