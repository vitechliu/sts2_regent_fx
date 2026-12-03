shader_type canvas_item;
render_mode blend_mix;

uniform sampler2D eye_frames : source_color, filter_linear, repeat_disable;
uniform sampler2D eye_static : source_color, filter_linear, repeat_disable;
uniform sampler2D eye_static_advanced : source_color, filter_linear, repeat_disable;
uniform sampler2D eye_frames_advanced : source_color, filter_linear, repeat_disable;
uniform bool curved_rays = false;
uniform sampler2D aperture_frames : filter_linear, repeat_disable;
uniform sampler2D iris_idle : source_color, filter_linear, repeat_disable;
uniform sampler2D iris_attack : source_color, filter_linear, repeat_disable;
uniform sampler2D shared_light : filter_linear, repeat_disable;
uniform bool has_shared_light = false;
uniform float shared_light_strength : hint_range(0.0, 1.0) = 0.55;
uniform float open_amount : hint_range(0.0, 1.0) = 0.55;
uniform bool attacking = false;
uniform vec2 gaze_offset = vec2(0.0);
uniform vec2 light_spread = vec2(0.01855, 0.0371);
varying vec4 eye_modulate;

void vertex() {
    eye_modulate = COLOR;
}

vec2 frame_uv(vec2 uv, float frame) {
    // Half-texel inset prevents adjacent animation cells bleeding at the border.
    vec2 p = clamp(uv, vec2(0.5/120.0), vec2(1.0-0.5/120.0));
    return (p + vec2(mod(frame, 4.0), floor(frame/4.0))) / vec2(4.0, 6.0);
}

void fragment() {
    float frame = attacking ? 21.0 : clamp(open_amount, 0.0, 1.0) * 20.0;
    vec4 base = curved_rays ? texture(eye_static_advanced, UV) : texture(eye_static, UV);
    vec2 body_uv = (UV * vec2(1024.0,512.0) + vec2(0.0,256.0) - vec2(368.0,416.0)) / 256.0;
    if (all(greaterThanEqual(body_uv,vec2(0.0))) && all(lessThanEqual(body_uv,vec2(1.0)))) {
        vec2 a = frame_uv(body_uv, floor(frame));
        vec2 b = frame_uv(body_uv, ceil(frame));
        base = curved_rays ? mix(texture(eye_frames_advanced, a), texture(eye_frames_advanced, b), fract(frame))
            : mix(texture(eye_frames, a), texture(eye_frames, b), fract(frame));
        float aperture = mix(texture(aperture_frames, a).a, texture(aperture_frames, b).a, fract(frame));
        vec4 iris = attacking ? texture(iris_attack, body_uv-gaze_offset) : texture(iris_idle, body_uv-gaze_offset);
        base.rgb = mix(base.rgb, iris.rgb, iris.a * aperture);
    }
    if (has_shared_light && base.a > 0.0) {
        // A broad response on our whole surface, including the separate-color iris.
        // The actual native foreground beams remain completely unchanged outside it.
        vec3 light = vec3(0.0);
        float weights = 0.0;
        for (int y=-3; y<=3; y++) {
            for (int x=-3; x<=3; x++) {
                float weight = float(4-abs(x)) * float(4-abs(y));
                light += texture(shared_light, UV + vec2(float(x),float(y))*light_spread/3.0).rgb * weight;
                weights += weight;
            }
        }
        float response = sqrt(max(dot(base.rgb, vec3(0.2126,0.7152,0.0722)),0.0));
        // Preserve the native light color and timing with a weaker surface response.
        // Soft highlight rolloff retains copper detail instead of clipping to white.
        base.rgb += (vec3(1.0)-base.rgb) * (vec3(1.0)-exp(-max(light/weights,vec3(0.0))*response*shared_light_strength));
    }
    COLOR = base * eye_modulate;
}
