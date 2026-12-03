shader_type canvas_item;
render_mode unshaded;
#include "res://RegentFX/data/reviewed/neutron-sword.gdshaderinc"
uniform vec4 balls[3];
uniform vec4 ellipse_inverse[3];
uniform vec2 center;
uniform vec2 extent;
uniform float width_scale=1.0;
void vertex(){ sword_world=(MODEL_MATRIX*vec4(VERTEX,0.0,1.0)).xy; }
void fragment(){
    vec2 p=center+(UV-.5)*extent;
    float mask=1.0;
    for(int i=0;i<3;i++){
        float d=distance(p,balls[i].xy)-balls[i].z;
        mask*=smoothstep(-max(fwidth(d),.6),0.0,d);
        vec4 inv=ellipse_inverse[i];vec2 q=vec2(dot(inv.xy,p),dot(inv.zw,p));float r=length(q);
        vec2 normal=vec2(inv.x*q.x+inv.z*q.y,inv.y*q.x+inv.w*q.y)/max(r,.001);
        float edge=abs(r-1.0)/max(length(normal),.001);
        mask*=smoothstep(2.8*width_scale,3.6*width_scale,edge);
    }
    COLOR.a*=mask*neutron_sword_visibility();
}
