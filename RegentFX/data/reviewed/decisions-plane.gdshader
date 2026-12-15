shader_type canvas_item;
render_mode unshaded, blend_mix;
uniform bool front_layer=false;
uniform float opacity=1.0;
void fragment(){
 vec4 c=texture(TEXTURE,UV);
 // Transparent SubViewport RGB is premultiplied. The split uses blend_mix,
 // so recover straight RGB before applying each half's coverage exactly once.
 c.rgb=c.a>0.00001?c.rgb/c.a:vec3(0.0);
 float w=smoothstep(.45,.55,UV.y),f=c.a*w;
 c.a=front_layer?f:(f>=1.0?0.0:(c.a-f)/(1.0-f));
 COLOR=vec4(c.rgb,c.a*opacity);
}
