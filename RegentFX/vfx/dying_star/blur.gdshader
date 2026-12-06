shader_type canvas_item;
varying vec2 local_position;
varying vec4 modulation;

void vertex() {
    local_position = VERTEX;
    modulation = COLOR;
}

void fragment() {
    // Convert a source-image pixel to atlas UV, including the current piece's scale.
    vec2 dx = dFdx(local_position);
    vec2 dy = dFdy(local_position);
    float determinant = dx.x * dy.y - dy.x * dx.y;
    vec2 step_x = (dy.y * dFdx(UV) - dx.y * dFdy(UV)) / determinant;
    vec2 step_y = (dx.x * dFdy(UV) - dy.x * dFdx(UV)) / determinant;
    vec4 result = texture(TEXTURE, UV) * 0.28951974;
    result += 0.081566623 * (texture(TEXTURE, UV + 1.4716353 * step_x) + texture(TEXTURE, UV - 1.4716353 * step_x) + texture(TEXTURE, UV + 1.4716353 * step_y) + texture(TEXTURE, UV - 1.4716353 * step_y));
    result += 0.056258645 * (texture(TEXTURE, UV + 3.4341296 * step_x) + texture(TEXTURE, UV - 3.4341296 * step_x) + texture(TEXTURE, UV + 3.4341296 * step_y) + texture(TEXTURE, UV - 3.4341296 * step_y));
    result += 0.028825089 * (texture(TEXTURE, UV + 5.3973634 * step_x) + texture(TEXTURE, UV - 5.3973634 * step_x) + texture(TEXTURE, UV + 5.3973634 * step_y) + texture(TEXTURE, UV - 5.3973634 * step_y));
    result += 0.010969710 * (texture(TEXTURE, UV + 7.3617206 * step_x) + texture(TEXTURE, UV - 7.3617206 * step_x) + texture(TEXTURE, UV + 7.3617206 * step_y) + texture(TEXTURE, UV - 7.3617206 * step_y));
    COLOR = result * modulation;
}
