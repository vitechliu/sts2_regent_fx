shader_type canvas_item;
render_mode unshaded, blend_mix;
uniform int layer=0;
uniform float effect_time=0.0;
uniform sampler2D inner_mask:filter_linear,repeat_disable;
uniform sampler2D noise_table:filter_nearest,repeat_disable;
varying vec4 tint;
void vertex(){tint=COLOR;}
float noise_value(ivec2 p,int period){return texelFetch(noise_table,ivec2(p.x&(period-1),p.y&127),0).r;}
float noise_at(vec2 p,int period){
 ivec2 k=ivec2(floor(p));vec2 f=smoothstep(vec2(0.0),vec2(1.0),fract(p));
 return mix(mix(noise_value(k,period),noise_value(k+ivec2(1,0),period),f.x),mix(noise_value(k+ivec2(0,1),period),noise_value(k+ivec2(1,1),period),f.x),f.y);
}
float cloud_mask(vec2 pixel){
 vec2 p=(pixel+vec2(.5))*2.0-vec2(160.0);float r=length(p),a=atan(p.y,p.x)/6.28318530718;
 float u=a*16.0-r*.08+effect_time*.51,v=r*.12-effect_time*1.3;
 float n=.68*noise_at(vec2(u,v),16)+.32*noise_at(vec2(u*2.0+effect_time*.15,v*2.0-effect_time*.07),32);
 return round((.4+.6*smoothstep(.2,.81,n))*255.0)/255.0;
}
void fragment(){
 vec4 c=texture(TEXTURE,UV);c.rgb=c.a>.00001?c.rgb/c.a:vec3(0.0);
 if(layer==0){
  // Same 160px polar mask, bilinearly enlarged after the cloud is composited.
  vec2 p=UV*160.0-.5,k=floor(p),f=fract(p);
  float mask=mix(mix(cloud_mask(k),cloud_mask(k+vec2(1,0)),f.x),mix(cloud_mask(k+vec2(0,1)),cloud_mask(k+vec2(1,1)),f.x),f.y);
  c.a*=mask;
 }else if(layer==1){c.a=texture(inner_mask,UV).a;}
 COLOR=tint*c;
}
