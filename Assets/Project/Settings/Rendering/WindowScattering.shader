Shader "PPH/WindowScattering"
{
 Properties { _Density ("Scattering", Range(0,0.2)) = 0.05 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-100" }
 Pass {
 Cull Front ZWrite Off ZTest Always Blend One One ColorMask RGB
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma target 3.5
 #pragma multi_compile_instancing
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float _Density;
 CBUFFER_END
 struct Input { float4 pos:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct Pix { float4 clip:SV_POSITION; float3 ws:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
 Pix Vert(Input v){
  Pix o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
  o.ws=TransformObjectToWorld(v.pos.xyz);o.clip=TransformWorldToHClip(o.ws);return o;
 }
 half4 Frag(Pix i):SV_Target{
  UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
  float2 uv=GetNormalizedScreenSpaceUV(i.clip);
  float3 eye=GetCameraPositionWS(), ray=normalize(i.ws-eye);
  float depth=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams)/max(.05,-mul((float3x3)UNITY_MATRIX_V,ray).z);
  float3 inv=rcp(ray+0.000001);
  float3 a=(float3(.4,.06,-3.1)-eye)*inv,b=(float3(5.48,3.1,3.45)-eye)*inv;
  float3 lo=min(a,b),hi=max(a,b);
  float start=max(0,max(lo.x,max(lo.y,lo.z)));
  float finish=min(depth,min(hi.x,min(hi.y,hi.z)));
  if(finish<=start)return 0;
  float stride=(finish-start)/32;
  float sum=0;
  float3 lightDir=normalize(float3(1,.32,-.74));
  [loop] for(int j=0;j<32;j++){
   float3 p=eye+ray*(start+(j+.5)*stride);
   float dist=5.5-p.x;
   float2 win=p.yz+dist*float2(.32,-.74);
   float edge=smoothstep(0,.19,min(.83-abs(win.x-1.91),2.78-abs(win.y+.28)));
   float slats=smoothstep(.12,.82,cos((win.x-1.36)*13.7));
   float weight=edge*(.055+.945*slats)*smoothstep(0,.8,p.x-.4)*exp2(-dist*.46);
   #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    weight*=MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
   #endif
   sum+=weight;
  }
  return half4(float3(1,.896,.72)*sum*stride*_Density*(.45+.55*saturate(dot(ray,lightDir))),0);
 }
 ENDHLSL
 }
 }
}