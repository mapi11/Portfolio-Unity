Shader "Portfolio/Snow/Surface"
{
    Properties
    {
        _Powder ("Powder", Color) = (.91,.965,1,1)
        _Packed ("Packed snow", Color) = (.28,.51,.73,1)
        [HideInInspector] _SnowArea ("Width, length, thickness, radius", Vector) = (9.6,6,.25,.66)
        [HideInInspector] _EdgeSoftness ("Edge falloff", Float) = .41
        [NoScaleOffset] _Field ("Signed height", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Field);
            SAMPLER(sampler_Field);
            CBUFFER_START(UnityPerMaterial)
                float4 _Field_TexelSize, _SnowArea;
                float _EdgeSoftness;
                float4 _Powder, _Packed, _Ball;
                float _DebugMode;
            CBUFFER_END

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 baseWS : TEXCOORD2;
                float edge : TEXCOORD3;
            };

            float hash(float2 p)
            {
                float3 v = frac(p.xyx * float3(.1031,.103,.0973));
                v += dot(v,v.yzx + 33.33);
                return frac((v.x+v.y)*v.z);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), t = frac(p);
                t = t*t*(3-2*t);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),t.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),t.x),t.y);
            }

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float2 p = position.xz;
                float2 d = abs(p) - (_SnowArea.xy*.5 - _SnowArea.w);
                float border = _SnowArea.w - length(max(d,0)) - min(0,max(d.x,d.y));
                float drift = noise(p*1.6)*.067 + noise(p*5)*.022 + noise(p*13)*.011;
                float roughness = (noise(p*1.25)-.5)*.133 + (noise(p*5)-.5)*.072 + (noise(p*13)-.5)*.042;
                border += min(roughness-.05, border*.5) - .012;
                float cover = smoothstep(0,_EdgeSoftness,border);
                drift += .06*noise(p*2.7)*(1-smoothstep(.18,.68,border));
                position.y = lerp(-.006,_SnowArea.z + drift, cover);
                o.baseWS = TransformObjectToWorld(position);
                position.y += SAMPLE_TEXTURE2D_LOD(_Field,sampler_Field,uv,0).r * cover;
                o.world = TransformObjectToWorld(position);
                o.pos = TransformWorldToHClip(o.world);
                o.uv = uv;
                o.edge = cover;
                return o;
            }

            float sampleHeight(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_Field,sampler_Field,uv,0).r;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(i.edge-.001);
                float2 delta = _Field_TexelSize.xy;
                float h = sampleHeight(i.uv);
                float2 g = float2(sampleHeight(i.uv+float2(delta.x,0))-sampleHeight(i.uv-float2(delta.x,0)),
                                  sampleHeight(i.uv+float2(0,delta.y))-sampleHeight(i.uv-float2(0,delta.y)));
                g /= (2 * delta * _SnowArea.xy);
                float3 b = normalize(cross(ddy(i.baseWS),ddx(i.baseWS)));
                if (b.y < 0) b = -b;
                float3 n = normalize(b - TransformObjectToWorldDir(float3(g.x,0,g.y),false)*b.y);
                float depth = saturate(-h/.175);
                if (_DebugMode == 1) return half4(.035 + float3(.04,.4,1)*depth + saturate(h*16)*float3(1,.46,.08),1);
                if (_DebugMode == 2) return half4(n*.5+.5,1);

                Light sun = GetMainLight();
                float3 l = sun.direction;
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                float diffuse = saturate(dot(n,l)*.78+.22);
                float3 light = float3(.30,.40,.58) + diffuse * float3(1.0,.95,.82);
                float3 albedo = lerp(_Powder.rgb,_Packed.rgb,pow(depth,.68)*.89);
                float2 p = i.world.xz;
                float grain = hash(floor(p*310));
                float3 color = albedo*light*(.926+.15*grain)*lerp(.5,1,smoothstep(0,.58,i.edge));
                color += .105*saturate(h*16);
                float sparkle = smoothstep(.977,1,hash(floor(p*74)));
                color += sparkle * pow(saturate(sin(hash(floor(p*74)+21)*80 + dot(v,float3(32,13,34)))),6)*3.1*(1-depth);

                // Soft contact and directional shadow of the rolling sphere.
                float2 offset = p-_Ball.xz;
                float2 shadow = offset + l.xz * (.37/max(.35,l.y));
                shadow -= l.xz * dot(shadow,l.xz)*.48;
                float ao = 1-smoothstep(.22,.62,length(offset));
                color *= 1-_Ball.w*max(.64*ao,.37*(1-smoothstep(.32,.54,length(shadow))));
                color += _Ball.w*ao*float3(.01,.11,.26);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
