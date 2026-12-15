shader_type canvas_item;
render_mode unshaded, blend_mix;
uniform sampler2D screen_texture:hint_screen_texture,repeat_disable,filter_linear;
uniform float sigma=2.4;
void fragment(){
 vec4 c=vec4(0.0);float weights=0.0;
 for(int y=-4;y<=4;y++)for(int x=-4;x<=4;x++){
  vec2 d=vec2(float(x),float(y))*.75;float weight=exp(-dot(d,d)*.5);
  c+=textureLod(screen_texture,SCREEN_UV+d*sigma*SCREEN_PIXEL_SIZE,0.0)*weight;weights+=weight;
 }
 c/=weights;if(c.a>.00001)c.rgb/=c.a;
 COLOR*=c;
}
