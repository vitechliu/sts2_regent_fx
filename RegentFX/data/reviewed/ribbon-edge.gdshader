shader_type canvas_item;
render_mode unshaded;
void fragment(){COLOR.a*=smoothstep(0.0,.10,UV.x)*(1.0-smoothstep(.90,1.0,UV.x));}
