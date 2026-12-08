shader_type canvas_item;

instance uniform float spark_rotation = 0.0;
uniform vec2 impact_origin;

void vertex() {
    // The atlas coordinate marks vertices belonging to loose impact sparks.
    if (UV.x >= 2.0) {
        UV.x -= 2.0;
        float c = cos(spark_rotation);
        float s = sin(spark_rotation);
        VERTEX = impact_origin + mat2(vec2(c, s), vec2(-s, c)) * (VERTEX - impact_origin);
    }
}
