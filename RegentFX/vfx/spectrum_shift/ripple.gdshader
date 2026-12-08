shader_type canvas_item;

// Invert the original animated UV ripple on the local mesh, including its phase on the game clock.
const vec2 stage_size = vec2(700.0, 620.0);

vec2 ripple_offset(vec2 uv, float clock_phase) {
    float wave = sin(uv.x * 10.0 + clock_phase) * cos(uv.y * 10.0 + clock_phase);
    return 0.005 * vec2(cos(wave * PI), sin(wave * PI));
}

void vertex() {
    vec2 source_uv = VERTEX / stage_size + 0.5;
    float phase = TIME * 3.82;
    vec2 displayed_uv = source_uv - ripple_offset(source_uv, phase);
    displayed_uv = source_uv - ripple_offset(displayed_uv, phase);
    VERTEX = (displayed_uv - 0.5) * stage_size;
}
