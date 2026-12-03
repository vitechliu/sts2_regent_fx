shader_type canvas_item;
render_mode unshaded;
#include "res://RegentFX/data/reviewed/orb-coverage.gdshaderinc"
#include "res://RegentFX/data/reviewed/neutron-sword.gdshaderinc"
uniform sampler2D native_atlas : filter_linear, repeat_disable;
uniform vec2 core_origin; uniform vec4 core_inverse; uniform vec2 core_uv; uniform vec4 core_uv_axes;
uniform vec2 speck_origin; uniform vec4 speck_inverse; uniform vec2 speck_uv; uniform vec4 speck_uv_axes;
uniform float core_alpha; uniform float speck_alpha;
uniform vec4 tint : source_color = vec4(1.0);
vec4 part(vec2 p, vec2 origin, vec4 inv, vec2 uv, vec4 axes) {
    p-=origin; vec2 q=vec2(dot(inv.xy,p),dot(inv.zw,p));
    if(min(q.x,q.y)<0.0 || max(q.x,q.y)>1.0)return vec4(0.0);
    return texture(native_atlas, uv+axes.xy*q.x+axes.zw*q.y);
}
void vertex(){ sword_world=(MODEL_MATRIX*vec4(VERTEX,0.0,1.0)).xy; }
void fragment(){
    vec4 core=part(UV,core_origin,core_inverse,core_uv,core_uv_axes);
    vec4 speck=part(UV,speck_origin,speck_inverse,speck_uv,speck_uv_axes);
    vec3 rgb=mix(tint.rgb,core.rgb*vec3(0.317647,0.92549,1.0)*tint.rgb,core.a*core_alpha);
    rgb=mix(rgb,speck.rgb*tint.rgb,speck.a*speck_alpha);
    COLOR=vec4(rgb,tint.a*orb_coverage(length(UV-.5)-.5)*neutron_sword_visibility());
}
