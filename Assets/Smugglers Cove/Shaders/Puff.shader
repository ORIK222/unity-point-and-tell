Shader "Smugglers Cove/Puff"
{
    Properties
    {
        _MainTex ("Shape", 2D) = "white" {}
        _Glow ("Own light", Float) = 0
        _Soft ("Fade near surfaces, in metres", Float) = .8
        [Enum(UnityEngine.Rendering.BlendMode)] _To ("Blend with", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha [_To]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            // Without this the first puff is a blue square while the editor compiles the shader.
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Glow, _Soft, _To;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float3 positionWS : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 shape = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                half4 color = shape*i.color;
                float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)),_ZBufferParams);
                color.a *= saturate((behind-i.positionCS.w)/_Soft);
                if (_Glow > 0) return half4(color.rgb*_Glow,color.a);
                Light sun = GetMainLight();
                float through = pow(saturate(dot(normalize(i.positionWS-_WorldSpaceCameraPos),sun.direction)),6);
                color.rgb *= SampleSH(float3(0,1,0))+sun.color*(.16+.5*through*(1-color.a*.6));
                return half4(MixFog(color.rgb,i.fog),color.a);
            }
            ENDHLSL
        }
    }
}
