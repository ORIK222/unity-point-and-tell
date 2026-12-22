Shader "Smugglers Cove/Water"
{
    Properties
    {
        _Deep ("Deep colour", Color) = (.02,.09,.11,1)
        _Clarity ("What is lost per metre", Vector) = (.75,.32,.26,0)
        [Normal] _Ripples ("Ripples", 2D) = "bump" {}
        _RippleScale ("Ripple size, large and small", Vector) = (9,2.7,0,0)
        _RippleStrength ("Ripple strength", Range(0,1)) = .35
        _Swell ("Swell height", Range(0,.3)) = .05
        _Mirroring ("Mirror distortion", Range(0,.2)) = .05
        _Foam ("Foam width in metres", Range(0,1)) = .28
        _Glitter ("Sun glitter", Range(0,30)) = 9
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Clarity, _Ripples_ST, _RippleScale;
                float _RippleStrength, _Swell, _Mirroring, _Foam, _Glitter;
            CBUFFER_END
            TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
            TEXTURE2D(_CoveMirror); SAMPLER(sampler_CoveMirror);

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 slope : TEXCOORD1; float fog : TEXCOORD2; };

            void Wave(float2 p, float2 dir, float len, float speed, inout float h, inout float2 slope)
            {
                float k = TWO_PI/len, a = dot(p,dir)*k+_Time.y*speed*k;
                h += sin(a)*_Swell*len/9;
                slope += dir*k*cos(a)*_Swell*len/9;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float h = 0; float2 s = 0;
                Wave(p.xz,normalize(float2(.4,1)),11,1.3,h,s);
                Wave(p.xz,normalize(float2(-.7,.8)),6.3,1.0,h,s);
                Wave(p.xz,normalize(float2(1,.2)),3.7,.8,h,s);
                float near = saturate(1-distance(p,_WorldSpaceCameraPos)/90);
                p.y += h*near;
                o.slope = s*near;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float2 Ripple(float2 uv) { return UnpackNormal(SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,uv)).xy; }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.positionWS.xz;
                float3 toEye = _WorldSpaceCameraPos-i.positionWS;
                float far = length(toEye);
                float3 V = toEye/far;
                float2 r = Ripple(p/_RippleScale.x+float2(.013,.021)*t)+Ripple(p/_RippleScale.x*1.37-float2(.017,.009)*t)
                    +.6*(Ripple(p/_RippleScale.y+float2(-.03,.05)*t)+Ripple(p/_RippleScale.y*1.31+float2(.045,-.02)*t))*saturate(1.3-far/40);
                // Far ripples are smaller than a pixel, what is left of them is a calmer surface.
                float calm = 1/(1+far*.018);
                float2 tilt = r*_RippleStrength*calm-i.slope;
                float3 N = normalize(float3(tilt.x,1,tilt.y));

                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float surface = LinearEyeDepth(i.positionCS.z,_ZBufferParams);
                float depth = LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams)-surface;
                float2 bent = screen+N.xz*.05*saturate(depth)*saturate(8/surface);
                float bentDepth = LinearEyeDepth(SampleSceneDepth(bent),_ZBufferParams)-surface;
                if (bentDepth < 0) { bent = screen; bentDepth = depth; }

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shade = lerp(.45,1,sun.shadowAttenuation);
                float3 through = exp(-_Clarity.rgb*bentDepth);
                float3 body = _Deep.rgb*(SampleSH(float3(0,1,0))+sun.color*.12*shade);
                float3 below = SampleSceneColor(bent)*through+body*(1-through);

                float2 m = float2(screen.x,screen.y)+N.xz*float2(_Mirroring,_Mirroring*1.6);
                float3 mirror = SAMPLE_TEXTURE2D(_CoveMirror,sampler_CoveMirror,saturate(m)).rgb;
                float fresnel = .02+.98*pow(1-saturate(dot(normalize(float3(N.x*.6,1,N.z*.6)),V)),5);
                float3 color = lerp(below,mirror,saturate(fresnel));

                float3 H = normalize(V+sun.direction);
                color += sun.color*sun.shadowAttenuation*_Glitter*pow(saturate(dot(N,H)),900)*saturate(fresnel*3+.1);

                float froth = Ripple(p*.9+float2(.03,-.02)*t).x+Ripple(p*.55-float2(.02,.03)*t).y;
                float edge = 1-saturate(depth/(_Foam*(1+.35*sin(t*.9+p.x*.6+p.y*.4))));
                float foam = smoothstep(.35,.9,edge+froth*.5)*step(.001,depth);
                color = lerp(color,(SampleSH(float3(0,1,0))+sun.color*sun.shadowAttenuation*.3)*.5,foam*.55);

                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
