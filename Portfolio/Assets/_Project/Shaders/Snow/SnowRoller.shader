Shader "Portfolio/Snow/Roller"
{
    Properties { _Accent ("Accent", Color) = (.125,.588,.953,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Accent;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.local = position;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                float3 l = GetMainLight().direction;
                float3 r = reflect(-v,n);
                float y = abs(normalize(i.local).y);
                float groove = min(abs(y-.46),abs(y-.89));
                float glow = 1-smoothstep(.017,.029,groove);
                float band = 1-smoothstep(.042,.055,groove);
                float3 c = float3(.033,.048,.077) * (.44+1.6*saturate(dot(n,l)));
                c += smoothstep(.34,.63,r.y)*float3(.085,.12,.17);
                c += .38*pow(saturate(1-dot(n,v)),3);
                c += .65*pow(saturate(dot(r,l)),52);
                c = lerp(c,.008,band);
                c += _Accent.rgb * (glow*4 + .34*exp(-20*groove));
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
