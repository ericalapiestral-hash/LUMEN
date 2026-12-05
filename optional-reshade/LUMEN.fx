// Optional SDR color filter for supported single-player games only.
#include "ReShade.fxh"
uniform float Brightness < ui_type="slider"; ui_min=-0.3; ui_max=0.45; ui_step=0.01; > = 0.0;
uniform float Gamma < ui_type="slider"; ui_min=0.8; ui_max=1.45; ui_step=0.01; > = 1.0;
uniform float Contrast < ui_type="slider"; ui_min=-0.35; ui_max=0.35; ui_step=0.01; > = 0.0;
uniform float Shadows < ui_type="slider"; ui_min=0.0; ui_max=0.75; ui_step=0.01; > = 0.0;
uniform float Highlights < ui_type="slider"; ui_min=-0.35; ui_max=0.35; ui_step=0.01; > = 0.0;
uniform float Warmth < ui_type="slider"; ui_min=-0.3; ui_max=0.3; ui_step=0.01; > = 0.0;
uniform float Saturation < ui_type="slider"; ui_min=0.0; ui_max=2.0; ui_step=0.01; > = 1.0;
uniform float Exposure < ui_type="slider"; ui_min=-0.75; ui_max=0.75; ui_step=0.01; > = 0.0;
uniform float Vibrance < ui_type="slider"; ui_min=-1.0; ui_max=1.0; ui_step=0.01; > = 0.0;
uniform float Hue < ui_type="slider"; ui_min=-180.0; ui_max=180.0; ui_step=1.0; > = 0.0;
uniform float Sharpness < ui_type="slider"; ui_min=0.0; ui_max=0.6; ui_step=0.01; > = 0.0;
uniform float Red < ui_type="slider"; ui_min=-0.2; ui_max=0.2; ui_step=0.01; > = 0.0;
uniform float Green < ui_type="slider"; ui_min=-0.2; ui_max=0.2; ui_step=0.01; > = 0.0;
uniform float Blue < ui_type="slider"; ui_min=-0.2; ui_max=0.2; ui_step=0.01; > = 0.0;
float3 LumenTone(float3 y) {
 y=pow(saturate(y*exp2(Exposure)),1.0/Gamma);
 y+=Brightness*y*(1-y);
 y+=Shadows*y*(1-y)*(1-y);
 y+=Highlights*y*y*(1-y);
 y+=Contrast*y*(1-y)*(2*y-1);
 y+=(float3(Warmth,Warmth*0.15,-Warmth)+float3(Red,Green,Blue))*y*(1-y);
 float luma=dot(y,float3(0.2126,0.7152,0.0722));
 float chroma=max(y.r,max(y.g,y.b))-min(y.r,min(y.g,y.b));
 y=lerp(luma.xxx,y,Saturation*(1.0+Vibrance*(1.0-saturate(chroma))));
 // Hue rotation about the neutral RGB axis, preserving neutral grays.
 float theta=Hue*0.01745329252;
 float3 axis=float3(0.577350269,0.577350269,0.577350269);
 y=y*cos(theta)+cross(axis,y)*sin(theta)+axis*dot(axis,y)*(1.0-cos(theta));
 return saturate(y);
}
float4 LumenPS(float4 pos:SV_Position,float2 uv:TEXCOORD):SV_Target {
 float4 c=tex2D(ReShade::BackBuffer,uv);
 float2 px=ReShade::PixelSize;
 float3 neighbors=(tex2D(ReShade::BackBuffer,saturate(uv+float2(px.x,0))).rgb+tex2D(ReShade::BackBuffer,saturate(uv-float2(px.x,0))).rgb+tex2D(ReShade::BackBuffer,saturate(uv+float2(0,px.y))).rgb+tex2D(ReShade::BackBuffer,saturate(uv-float2(0,px.y))).rgb)*0.25;
 return float4(LumenTone(saturate(c.rgb+Sharpness*(c.rgb-neighbors))),c.a);
}
technique LUMEN_Color < ui_label="LUMEN Color Studio"; > { pass { VertexShader=PostProcessVS; PixelShader=LumenPS; } }
