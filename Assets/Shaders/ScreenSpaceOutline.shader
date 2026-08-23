// Screen-space outline (edge detection po dubini) za URP / Unity 6.
// Koristi se preko "Full Screen Pass Renderer Feature" u URP Rendereru.
// Daje crni "ink" rub oko silueta objekata -> cartoon / rubber-hose look.
Shader "Custom/ScreenSpaceOutline"
{
    Properties
    {
        [HDR] _OutlineColor ("Outline Color", Color) = (0.09, 0.08, 0.06, 1)
        _OutlineThickness ("Thickness (px)", Range(0.5, 4)) = 1.2
        _DepthSensitivity ("Depth Sensitivity", Range(0.02, 5)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "ScreenSpaceOutline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _OutlineColor;
            float _OutlineThickness;
            float _DepthSensitivity;

            // Dubina u linearnim (eye) jedinicama -> stabilan prag neovisan o kameri.
            float SampleEyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            half4 Frag (Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 sceneColor = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);

                float2 t = _BlitTexture_TexelSize.xy * _OutlineThickness;

                // Roberts cross na dubini -> jaki rub na siluetama / rubovima objekata.
                float d0 = SampleEyeDepth(uv + float2(-t.x, -t.y));
                float d1 = SampleEyeDepth(uv + float2( t.x,  t.y));
                float d2 = SampleEyeDepth(uv + float2(-t.x,  t.y));
                float d3 = SampleEyeDepth(uv + float2( t.x, -t.y));

                float edge = abs(d1 - d0) + abs(d3 - d2);
                float outline = saturate((edge - _DepthSensitivity) * 8.0);

                return lerp(sceneColor, _OutlineColor, outline);
            }
            ENDHLSL
        }
    }
}
