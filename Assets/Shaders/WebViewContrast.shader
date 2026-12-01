// ======================================================
// WebViewContrast.shader
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-12-01
// ======================================================

Shader "Custom/WebViewContrast"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Contrast ("Contrast", Range(0, 2)) = 1.1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Opaque"
        }

        Pass
        {
            Name "WebViewContrast"

            ZWrite Off
            Cull Off

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Contrast;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            /// <summary>
            /// 頂点情報を変換する
            /// </summary>
            Varyings Vert(Attributes input)
            {
                Varyings output;

                output.positionHCS =
                    TransformObjectToHClip(input.positionOS.xyz);

                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;

                return output;
            }

            /// <summary>
            /// 固定コントラストで描画する
            /// </summary>
            half4 Frag(Varyings input) : SV_Target
            {
                // WebViewのテクスチャを取得
                half4 color = SAMPLE_TEXTURE2D(
                    _MainTex,
                    sampler_MainTex,
                    input.uv
                ) * input.color;

                // Materialに設定された固定値でコントラストを調整
                color.rgb =
                    (color.rgb - 0.5h) * _Contrast + 0.5h;

                // 色の範囲を制限して不透明で描画
                return half4(saturate(color.rgb), 1.0h);
            }

            ENDHLSL
        }
    }
}