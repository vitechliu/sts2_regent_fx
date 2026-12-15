shader_type canvas_item;
render_mode unshaded, blend_mix;
uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
uniform sampler2D actor_mask : repeat_disable, filter_linear;
uniform bool rear = false;
uniform vec3 mask_x;
uniform vec3 mask_y;
varying vec2 world_position;
void vertex() { world_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy; }
void fragment() {
    vec4 c = textureLod(screen_texture, SCREEN_UV, 0.0);
    if (c.a > 0.00001) c.rgb /= c.a;
    if (rear) {
        vec3 p = vec3(world_position, 1.0);
        vec2 uv = vec2(dot(mask_x, p), dot(mask_y, p));
        if (all(greaterThanEqual(uv, vec2(0.0))) && all(lessThanEqual(uv, vec2(1.0)))) c.a *= 1.0 - texture(actor_mask, uv).a;
    }
    COLOR *= c;
}
