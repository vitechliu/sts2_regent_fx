// Six texels per foreground sword: two world-to-UV rows for blade, hilt and eye.
// The first hilt row also carries the form, the first eye row the reveal alpha.
uniform int sword_count = 0;
uniform highp sampler2D sword_maps : filter_nearest, repeat_disable;
uniform sampler2D sword_blade_mask : filter_linear, repeat_disable;
uniform sampler2D sword_hilt : filter_linear, repeat_disable;
uniform sampler2D sword_large_hilt : filter_linear, repeat_disable;
uniform sampler2D sword_eye : filter_linear, repeat_disable;
uniform sampler2D sword_large_eye : filter_linear, repeat_disable;
varying vec2 sword_world;

vec3 sword_coordinates(int sword, int column) {
    vec4 x = texelFetch(sword_maps, ivec2(column, sword), 0);
    vec4 y = texelFetch(sword_maps, ivec2(column + 1, sword), 0);
    vec3 p = vec3(sword_world, 1.0);
    return vec3(dot(x.xyz, p), dot(y.xyz, p), x.w);
}

float sword_sample(sampler2D source, vec2 uv) {
    if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) return 0.0;
    return texture(source, uv).a;
}

float neutron_sword_visibility() {
    float coverage = 0.0;
    for (int i = 0; i < sword_count; i++) {
        vec3 hilt = sword_coordinates(i, 2);
        bool large = hilt.z > 0.5;
        float hilt_alpha = large ? sword_sample(sword_large_hilt, hilt.xy) : sword_sample(sword_hilt, hilt.xy);
        float blade = sword_sample(sword_blade_mask, sword_coordinates(i, 0).xy);
        coverage = max(coverage, max(blade, clamp((hilt_alpha * 255.0 - 224.0) / 24.0, 0.0, 1.0)));
        vec3 eye = sword_coordinates(i, 4);
        if (eye.z > 0.0) {
            float alpha = large ? sword_sample(sword_large_eye, eye.xy) : sword_sample(sword_eye, eye.xy);
            coverage = max(coverage, eye.z * alpha);
        }
        if (coverage >= 1.0) break;
    }
    return 1.0 - coverage;
}
