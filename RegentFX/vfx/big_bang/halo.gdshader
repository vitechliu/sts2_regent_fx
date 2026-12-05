shader_type canvas_item;

// The atlas is a set of radial alpha profiles, one scanline per authored frame.
// An offset of two UV units separates adjacent frames without an instance uniform.
void fragment() {
    float frame = floor((UV.x + 1.0) * 0.5);
    vec2 radial = vec2(UV.x - frame * 2.0, UV.y);
    float distance_uv = length(radial) + 0.5 * TEXTURE_PIXEL_SIZE.x;
    float alpha = texture(TEXTURE, vec2(distance_uv, (frame + 0.5) * TEXTURE_PIXEL_SIZE.y)).a;
    COLOR = vec4(1.0, 1.0, 1.0, alpha);
}

