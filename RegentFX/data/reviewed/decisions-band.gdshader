shader_type canvas_item;
render_mode unshaded, blend_mix;
uniform int style = 0;
uniform float effect_time = 0.0;
varying vec2 point;
varying vec4 tint;
void vertex(){point=VERTEX-vec2(160.0);tint=COLOR;}
float hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
float noise(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.0-2.0*f);return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);}
void fragment(){
 float edge=abs(UV.x*2.0-1.0);
 float alpha=1.0-smoothstep(style==1?.617:.465,1.0,edge);
 if(style==3){alpha=1.0-smoothstep(1.0-fwidth(edge),1.0,edge);}
 vec3 rgb=tint.rgb;
 if(style==5){
  alpha=1.0;
  float y=clamp((point.y+125.0)/250.0,0.0,1.0);
  rgb=y<.32?mix(vec3(.282,.082,.765),vec3(.361,.145,.925),y/.32):y<.6?mix(vec3(.361,.145,.925),vec3(.141,.408,.941),(y-.32)/.28):mix(vec3(.141,.408,.941),vec3(.149,.769,.925),(y-.6)/.4);

 }
 if(style==1){rgb=vec3(1.0);}

 COLOR=vec4(rgb,tint.a*alpha);
}
