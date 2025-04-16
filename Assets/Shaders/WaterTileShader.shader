Shader "Custom/WaterTileShader"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (0.3, 0.7, 1.0, 0.9)
        _RippleSpeed ("Ripple Speed", Range(0.1, 5.0)) = 0.5
        _RippleScale ("Ripple Scale", Range(0.1, 10.0)) = 2.0
        _RippleStrength ("Ripple Strength", Range(0.0, 0.2)) = 0.05
        _EdgeBlend ("Edge Blend", Range(0.0, 0.1)) = 0.02
        _UVScale ("UV Scale", Range(0.9, 1.1)) = 1.05
    }
    SubShader
    {
        Tags 
        { 
            "RenderType"="Transparent" 
            "Queue"="Transparent+1"
            "IgnoreProjector"="True"
            "PreviewType"="Plane"
        }
        
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Lighting Off
        
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
                float2 worldPos : TEXCOORD1;
                float4 color : COLOR;
                UNITY_FOG_COORDS(2)
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float _RippleSpeed;
            float _RippleScale;
            float _RippleStrength;
            float _EdgeBlend;
            float _UVScale;
            
            float2 unity_gradientNoise_dir(float2 p)
            {
                p = p % 289;
                float x = (34 * p.x + 1) * p.x % 289 + p.y;
                x = (34 * x + 1) * x % 289;
                x = frac(x / 41) * 2 - 1;
                return normalize(float2(x - floor(x + 0.5), abs(x) - 0.5));
            }

            float unity_gradientNoise(float2 p)
            {
                float2 ip = floor(p);
                float2 fp = frac(p);
                float d00 = dot(unity_gradientNoise_dir(ip), fp);
                float d01 = dot(unity_gradientNoise_dir(ip + float2(0, 1)), fp - float2(0, 1));
                float d10 = dot(unity_gradientNoise_dir(ip + float2(1, 0)), fp - float2(1, 0));
                float d11 = dot(unity_gradientNoise_dir(ip + float2(1, 1)), fp - float2(1, 1));
                fp = fp * fp * fp * (fp * (fp * 6 - 15) + 10);
                return lerp(lerp(d00, d01, fp.y), lerp(d10, d11, fp.y), fp.x) * 0.5 + 0.5;
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                
                // Apply texture scaling
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                
                // Scale UVs from center
                float2 centeredUV = o.uv - 0.5;
                o.uv = centeredUV * _UVScale + 0.5;
                
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xy;
                
                UNITY_TRANSFER_FOG(o,o.vertex);
                return o;
            }
            
            fixed4 frag (v2f i) : SV_Target
            {
                // Sample base texture
                fixed4 col = tex2D(_MainTex, i.uv) * _Color * i.color;
                
                // Edge blending
                float2 edgeDistance = abs(i.uv - 0.5) * 2;
                float edge = 1 - max(edgeDistance.x, edgeDistance.y);
                float edgeAlpha = smoothstep(0, _EdgeBlend, edge);
                
                // Ripple effect
                float2 rippleUV = i.worldPos * _RippleScale;
                float time = _Time.y * _RippleSpeed;
                
                float ripple1 = unity_gradientNoise(rippleUV + time);
                float ripple2 = unity_gradientNoise(rippleUV * 1.4 - time * 0.8);
                float ripple3 = unity_gradientNoise(rippleUV * 0.8 + time * 1.2);
                
                float ripple = (ripple1 * 0.5 + ripple2 * 0.3 + ripple3 * 0.2) * _RippleStrength;
                
                // Apply ripple to color
                col.rgb += ripple;
                col.rgb = saturate(col.rgb);
                
                // Apply edge blending to alpha
                col.a *= edgeAlpha;
                
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
} 