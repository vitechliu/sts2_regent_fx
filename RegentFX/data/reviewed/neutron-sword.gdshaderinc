// Only material surfaces: filled native blade outline, opaque native hilt,
// unlit eye alpha. Never light/shine/particle/trail coverage; no padded hull.
uniform bool sword_enabled = false;
uniform vec3 sword_uv[6];
uniform sampler2D sword_blade_mask : filter_linear, repeat_disable;
uniform sampler2D sword_hilt_texture : filter_linear, repeat_disable;
uniform sampler2D sword_eye_texture : filter_linear, repeat_disable;
uniform float sword_eye_alpha = 0.0;
varying vec2 sword_world;
vec2 sword_coordinates(int part) {
    vec3 p=vec3(sword_world,1.0);
    return vec2(dot(sword_uv[part*2],p),dot(sword_uv[part*2+1],p));
}
float sword_sample(sampler2D source,vec2 uv) {
    if(any(lessThan(uv,vec2(0.0)))||any(greaterThan(uv,vec2(1.0))))return 0.0;
    return texture(source,uv).a;
}
float neutron_sword_visibility() {
    if(!sword_enabled)return 1.0;
    float blade=sword_sample(sword_blade_mask,sword_coordinates(0));
    float hilt=clamp((sword_sample(sword_hilt_texture,sword_coordinates(1))*255.0-224.0)/24.0,0.0,1.0);
    float eye=sword_eye_alpha*sword_sample(sword_eye_texture,sword_coordinates(2));
    return 1.0-max(blade,max(hilt,eye));
}
