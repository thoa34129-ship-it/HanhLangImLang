Shader "HanhLang/SettingsBrightness"
{
    Properties { _MainTex ("Image", 2D) = "white" {} _Exposure ("Exposure", Range(-0.35, 1)) = 0 }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Shade
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Exposure;

            fixed4 Shade(v2f_img input) : SV_Target
            {
                fixed4 image = tex2D(_MainTex, input.uv);
                image.rgb = pow(max(image.rgb, 0), exp2(-_Exposure));
                return image;
            }
            ENDCG
        }
    }
    Fallback Off
}
