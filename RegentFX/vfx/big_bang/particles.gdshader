shader_type canvas_item;

// The mesh stores a stable trajectory ID in UV.x. All vertices on a shard share it.
instance uniform float spread_radians = 0.0;
instance uniform float cast_seed = 0.0;
instance uniform vec2 origin = vec2(500.0, 460.0);

void vertex() {
    float sample_value = fract(sin((UV.x + 1.0) * 12.9898 + cast_seed) * 43758.5453);
    float angle = (2.0 * sample_value - 1.0) * spread_radians;
    float s = sin(angle);
    float c = cos(angle);
    vec2 offset = VERTEX - origin;
    VERTEX = origin + vec2(c * offset.x - s * offset.y, s * offset.x + c * offset.y);
}

