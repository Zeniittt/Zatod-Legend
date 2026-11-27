Shader "Zatod/Atlas Puppet"
{
    Properties
    {
        [PerRendererData] _MainTex ("Part atlas", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _NativeBuff ("Native buff shader", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _NativeBuff;
            CBUFFER_END
            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS=TransformObjectToHClip(input.positionOS);
                output.uv=input.uv;output.color=input.color*_Color;
                return output;
            }
            half4 Fragment(Varyings input) : SV_Target
            {
                half4 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,input.uv)*input.color;
                int mode=(int)_NativeBuff;
                if(mode==1) { color*=half4(.8,1,.8,1);color.b+=color.a*.2; }
                else if(mode==2) { color.rgb*=.8;color.r+=.08*color.a;color.g+=.2*color.a; }
                else if(mode==3) { half gray=(color.r+color.g+color.b)/3;color=half4(gray*.9,gray*1.2,gray*.8,color.a*(gray+.1)); }
                else if(mode==4) { half gray=.6*(color.r+color.g+color.b)/3;color=half4(gray,gray,gray,color.a); }
                else if(mode==5) { half gray=1.5*(color.r+color.g+color.b)/3;color=half4(gray*.8,gray*1.2,gray*1.5,color.a); }
                else if(mode==6) { half gray=(color.r+color.g+color.b)/1.8;color=half4(gray,gray*.75,gray*.1,color.a); }
                else if(mode==7) color=0;
                else if(mode==8) { color.r=color.r*1.4+.08*color.a;color.g+=.2*color.a; }
                else if(mode==9) color.a*=.7;
                else if(mode==10) { color.r*=.5;color.g*=.8;color.b+=color.a*.2; }
                return color;
            }
            ENDHLSL
        }
    }
}
