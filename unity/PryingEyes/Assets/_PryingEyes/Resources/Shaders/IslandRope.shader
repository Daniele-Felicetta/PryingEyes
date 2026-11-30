Shader "PryingEyes/IslandRope"
{
    // The ropes of the flying island: the one that hangs from the jetty to the ground and the twelve of the men (Scripts/Deserto/DesertIslandBody.Rope.cs and .Men.cs).
    // A line as thin as a rope that is seen against the sky is never lit like a stone: the lit shader gives a line a normal that faces the eye, and when one looks towards the sun
    // that normal faces away from the light, so every rope came out black. So a rope has a colour of its own, a little darker at night (_DSNight, 0 by day and 1 at night: DesertSky
    // writes it), and the haze of the desert: the same low fog as DesertProp.shader, which is thick on the sand and thin high up, so that the top of a rope that hangs from 200 m is
    // clear and its lower end fades into the dust like everything on the ground.
    Properties
    {
        _Color ("Colore", Color) = (0.50, 0.37, 0.22, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }
        LOD 100

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex RopeVertex
            #pragma fragment RopeFragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            float _DSNight;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : COLOR;
                half fogFactor    : TEXCOORD0;
                float height      : TEXCOORD1;
            };

            // the fog stays low (the same function as DesertProp.shader and DesertSand.shader): the density falls with the height, and the fog exponent of URP is multiplied by the
            // mean of e^(-k*y) along the ray
            float HeightFog(float hp)
            {
                const float k = 0.015;
                float hc = max(_WorldSpaceCameraPos.y + 2.4, 0.0);
                hp = max(hp + 2.4, 0.0);
                float a = exp(-k * hc), b = exp(-k * hp);
                float dh = k * (hp - hc);
                return max(abs(dh) < 0.002 ? a : (a - b) / dh, 0.45);
            }

            Varyings RopeVertex(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vertexInput.positionCS;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                output.height = vertexInput.positionWS.y;
                return output;
            }

            half4 RopeFragment(Varyings input) : SV_Target
            {
                half3 c = _Color.rgb * input.color.rgb * (1.0 - 0.62 * saturate(_DSNight));
                c = MixFog(c, input.fogFactor * HeightFog(input.height));
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
