// Meubels, auto's, planten en klein spul in gebakken maps.
// Gebakken licht zit per hoekpunt in de kleur van de mesh (rgb = indirect licht en lampen,
// a = hoeveel zon er komt). Dat kost geen lightmap en is goedkoop op een Intel UHD 630.
// _BakedVertex = 0 (map nog niet gebakken): valt terug op omgevingslicht.
Shader "FF/VertexLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Kleur", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Cutoff("Alfagrens", Range(0,1)) = 0.4
        _Smoothness("Gladheid", Range(0,1)) = 0.5
        _Metallic("Metaal", Range(0,1)) = 0
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal sterkte", Float) = 1
        _MetallicGlossMap("Masker (R metaal, G naden, A gladheid)", 2D) = "white" {}
        [HDR] _EmissionColor("Gloed", Color) = (0,0,0,0)
        _BakedVertex("Gebakken licht gebruiken", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Zijden", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _Cutoff;
            half _Smoothness;
            half _Metallic;
            half _BumpScale;
            half _BakedVertex;
            half _Cull;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);

            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V2F
            {
                float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; half3 n : TEXCOORD2;
                half4 gi : TEXCOORD3; half fog : TEXCOORD4;
            #ifdef _NORMALMAP
                half4 t : TEXCOORD5;
            #endif
            };

            V2F vert(A i)
            {
                V2F o = (V2F)0;
                o.ws = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.gi = _BakedVertex > 0.5 ? half4(i.c) : half4(SampleSH(o.n), 1);
                o.fog = ComputeFogFactor(o.pos.z);
            #ifdef _NORMALMAP
                o.t = half4(TransformObjectToWorldDir(i.t.xyz), i.t.w);
            #endif
                return o;
            }

            half4 frag(V2F i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
            #ifdef _ALPHATEST_ON
                clip(tex.a - _Cutoff);
            #endif
                half3 n = normalize(i.n);
            #ifdef _NORMALMAP
                half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 b = i.t.w * cross(n, i.t.xyz);
                n = normalize(nt.x * i.t.xyz + nt.y * b + nt.z * n);
            #endif
                half metal = _Metallic, smooth = _Smoothness, occ = 1;
            #ifdef _METALLICSPECGLOSSMAP
                half4 mask = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv);
                metal = mask.r; occ = lerp(1, mask.g, 0.8h); smooth = mask.a * _Smoothness;
            #endif
                half3 v = GetWorldSpaceNormalizeViewDir(i.ws);
                BRDFData brdf;
                half alpha = 1;
                InitializeBRDFData(tex.rgb, metal, half3(0, 0, 0), smooth, alpha, brdf);

                // Indirect licht: per hoekpunt gebakken + weerspiegeling uit de dichtstbijzijnde probe
                half3 r = reflect(-v, n);
                half fres = Pow4(1 - saturate(dot(n, v)));
                half3 env = GlossyEnvironmentReflection(r, i.ws, brdf.perceptualRoughness, 1.0h, GetNormalizedScreenSpaceUV(i.pos));
                half3 col = EnvironmentBRDF(brdf, i.gi.rgb, env, fres) * occ;

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, half4(1, 1, 1, 1));
                sun.shadowAttenuation *= saturate(i.gi.a);
                col += LightingPhysicallyBased(brdf, sun, n, v);

            #ifdef _ADDITIONAL_LIGHTS
                uint cnt = GetAdditionalLightsCount();
                for (uint k = 0u; k < cnt; k++)
                {
                    Light l = GetAdditionalLight(k, i.ws, half4(1, 1, 1, 1));
                    col += LightingPhysicallyBased(brdf, l, n, v);
                }
            #endif
                col += _EmissionColor.rgb;
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V2F vert(A i)
            {
                V2F o;
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                o.pos = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, TransformObjectToWorldNormal(i.n), _LightDirection)));
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }
            half4 frag(V2F i) : SV_Target
            {
            #ifdef _ALPHATEST_ON
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
            #endif
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 n : TEXCOORD1; };
            V2F vert(A i)
            {
                V2F o;
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.n = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }
            half4 frag(V2F i) : SV_Target
            {
            #ifdef _ALPHATEST_ON
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
            #endif
                return half4(normalize(i.n), 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V2F vert(A i) { V2F o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o; }
            half4 frag(V2F i) : SV_Target
            {
            #ifdef _ALPHATEST_ON
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
            #endif
                return i.pos.z;
            }
            ENDHLSL
        }

        // Nodig om dit licht te laten weerkaatsen en doorzichtig blad schaduw te laten geven bij het bakken.
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; };
            struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V2F vert(A i) { V2F o; o.pos = UnityMetaVertexPosition(i.pos.xyz, i.uv1, i.uv2); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o; }
            half4 frag(V2F i) : SV_Target
            {
                UnityMetaInput m = (UnityMetaInput)0;
                m.Albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                m.Emission = _EmissionColor.rgb;
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
