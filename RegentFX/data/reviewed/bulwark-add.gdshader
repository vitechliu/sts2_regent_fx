shader_type canvas_item;
render_mode unshaded, blend_add;
#include "res://RegentFX/data/reviewed/bulwark-native.gdshaderinc"
uniform sampler2D hilt_atlas : filter_linear, repeat_disable;
uniform sampler2D blade_surface : filter_linear, repeat_disable;
uniform sampler2D blade_hull : filter_linear, repeat_disable;
uniform sampler2D ui_mask : filter_linear, repeat_disable;
uniform vec3 ui_map_x=vec3(0.0);
uniform vec3 ui_map_y=vec3(0.0);
uniform int mode=0;
uniform float opacity=1.0;
uniform float growth=1.0;
uniform float hilt_alpha=1.0;
uniform float rim_side=0.0;
uniform float blade_crop=1.0;
uniform vec4 tint=vec4(1.0);
uniform vec4 tile=vec4(0.0,0.0,1.0,1.0);
uniform vec4 socket=vec4(0.0);
uniform bool use_socket=false;
uniform vec3 blade_map[8];
uniform vec3 hilt_map[8];
uniform vec4 hilt_tiles[4];
uniform vec4 socket_tiles[4];
varying vec2 local_position;
uniform vec3 lane_edges;
varying vec3 stencil_uv;
varying float vertex_alpha;
void vertex(){local_position=VERTEX;stencil_uv=COLOR.rgb;vertex_alpha=COLOR.a;}
float hull(vec2 uv){return texture(blade_hull,vec2(uv.x,uv.y*blade_crop)).a;}
bool blocked(float cutoff){
 int id=int(round(stencil_uv.b*10.0))-1;
 if(id<0)return false;
 if(id>=4){
  id-=4;
  float x=local_position.x;
  int lane=x<lane_edges.x?0:(x<lane_edges.y?1:(x<lane_edges.z?3:2));
  if(lane!=id)return true;
 }
 vec3 p=vec3(local_position,1.0);
 int j=id*2;
 if(stencil_uv.r>.5){
  vec2 uv=vec2(dot(blade_map[j],p),dot(blade_map[j+1],p));
  if(uv.x>=0.0&&uv.x<=1.0&&uv.y>=1.0-growth&&uv.y<=1.0){
   if(texture(blade_surface,vec2(uv.x,uv.y*blade_crop)).a*hull(uv)>cutoff)return true;
  }
 }
 if(stencil_uv.g>.5){
  vec2 uv=vec2(dot(hilt_map[j],p),dot(hilt_map[j+1],p));
  if(uv.x>=0.0&&uv.x<=1.0&&uv.y>=0.0&&uv.y<=1.0&&texture(hilt_atlas,hilt_tiles[id].xy+uv*hilt_tiles[id].zw).a*hilt_alpha>cutoff)return true;
 }
 return false;
}
vec2 outlineUV(vec2 uv){
 vec2 field=vec2(uv.x*3.2,.16+rim_side*.23);
 float n=rimRepeatNoise1(field*Noise1Scaling+uRimTime*Noise1Panning).b*texture(uRimNoise2,field*Noise2Scaling+uRimTime*Noise2Panning).b;
 float width=mix(.45,1.3,smoothstep(.08,.52,n));float across=.4+(uv.y-.4)/width;
 return vec2(mix(rim_side<.5?.235:.765,rim_side<.5?.300:.700,across),.12+.42*uv.x);
}
vec3 pigment(vec2 uv){
 vec2 p=uv*vec2(1.8,1.2);
 vec2 warp=vec2(texture(uRimDistortion,p*.8+uRimTime*vec2(.06,.02)).r,texture(uRimDistortion,p*.8+vec2(.41,.73)+uRimTime*vec2(-.03,.04)).r)-.5;
 float a=rimRepeatNoise1(p+uRimTime*vec2(.10,.035)+warp*.025).b;
 float b=texture(uWallCloud,mat2(vec2(.94,.34),vec2(-.34,.94))*p*.72+uRimTime*vec2(-.065,.045)).b;
 float field=.72*a+.28*b;float v=.55*smoothstep(.39,.445,field)+.45*smoothstep(.61,.66,field);
 return mix(vec3(.035,.16,.32),vec3(.14,.49,.78),v);
}
void fragment(){
 vec4 c=vec4(1.0);
 if(mode==0){c=texture(hilt_atlas,tile.xy+UV*tile.zw);}
 else if(mode==1){
  c=texture(blade_surface,vec2(UV.x,UV.y*blade_crop));c.a*=hull(UV);
  c.a*=smoothstep(1.0-growth-.004,1.0-growth+.004,UV.y);
  if(use_socket)c.a*=texture(hilt_atlas,socket.xy+UV*socket.zw).a;
 }
 else if(mode==2){if(blocked(.003))discard;c=vec4(.10,.52,.95,.24);}
 else if(mode==3){if(blocked(.003))discard;c=vec4(pigment(UV),.48);}
 else if(mode==4){if(blocked(.75))discard;float f=1.0-abs(UV.y*2.0-1.0);c=vec4(0.0,.79,1.0,.54*f*f*nativeSwordOutline(outlineUV(vec2(UV.x,.5))).a);}
 else if(mode==5){if(blocked(.75))discard;c=nativeSwordOutline(outlineUV(UV));float e=clamp((c.g-OuterColor.g)/InnerColor.g,0.0,1.0);c=vec4(vec3(mix(.86,1.0,e)),smoothstep(.02,.55,c.a));}
 else if(mode==6){c=texture(TEXTURE,UV);c=vec4(0.0,0.0,0.0,c.r*c.a);}
 else if(mode==7){if(blocked(.75))discard;c=texture(TEXTURE,UV);}
 else if(mode==8){if(blocked(.75))discard;c=texture(TEXTURE,UV);c.rgb=mix(vec3(.12,.31,.63),vec3(.60,.84,1.0),c.r);}
 else if(mode==9||mode==11){if(blocked(.75))discard;c=texture(TEXTURE,UV);c=vec4(1.0,1.0,1.0,c.r);}
 else if(mode==10||mode==12){
  // Same guard cutoff as build-bulwark-workbench-fire.py: local Y < 178,
  // inside a crop whose top is -32. Keep the native flame connected to steel.
  if(mode==12&&UV.y*306.0-32.0>=178.0)discard;
  c=texture(TEXTURE,UV);if(c.r>=c.b)c.rgb=vec3(c.b,mix(c.g,c.r,.35),c.r);
 }
 else c=texture(TEXTURE,UV);
 c*=tint;c.a*=opacity*vertex_alpha;
 if(mode!=6){vec3 p=vec3(local_position,1.0);vec2 ui=vec2(dot(ui_map_x,p),dot(ui_map_y,p));if(ui.x>0.0&&ui.x<1.0&&ui.y>0.0&&ui.y<1.0)c.a*=1.0-texture(ui_mask,ui).a;}
 if(c.a<.003)discard;COLOR=c;
}
