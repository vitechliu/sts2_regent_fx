shader_type canvas_item;
render_mode unshaded;
#include "res://RegentFX/data/reviewed/orb-coverage.gdshaderinc"
#include "res://RegentFX/data/reviewed/neutron-sword.gdshaderinc"
uniform vec4 balls[3]; // xy position, radius, front/rear sign
uniform vec3 ball_opacities;
uniform float front_layer;
uniform int own_ball;
varying vec2 point;
void vertex(){ point=VERTEX; sword_world=(MODEL_MATRIX*vec4(VERTEX,0.0,1.0)).xy; }
void fragment(){
    // UV.y is a layer ID or the cut across a seam. The complete sphere and its attachment
    // change the character layer together, including the half-pixel edge.
    float side=step(0.0,UV.y);
    vec4 owner=balls[own_ball];
    if(distance(point,owner.xy)<owner.z+1.0)side=owner.w;
    if(abs(side-front_layer)>.5)discard;
    float coverage=1.0;
    for(int i=0;i<3;i++)if(abs(balls[i].w-front_layer)<.5){
        float d=distance(point,balls[i].xy)-balls[i].z;
        coverage*=orb_underlay(orb_coverage(d),ball_opacities[i]);
    }
    COLOR.a*=coverage*smoothstep(0.0,.10,UV.x)*(1.0-smoothstep(.90,1.0,UV.x))*neutron_sword_visibility();
}
