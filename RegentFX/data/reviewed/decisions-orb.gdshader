shader_type canvas_item;
render_mode unshaded, blend_mix;
uniform int part=0;
uniform bool selected=false;
uniform float weak=0.0;
uniform float pulse=0.0;
uniform float extent=2.15;
varying vec4 tint;
void vertex(){tint=COLOR;}
// Same two-circle Canvas gradients and source-over stack as golden-orb.js.
float radial(vec2 p,vec2 c0,float r0,vec2 c1,float r1){
 vec2 q=p-c0,d=c1-c0;float dr=r1-r0;
 float a=dot(d,d)-dr*dr,b=-2.0*(dot(q,d)+r0*dr),c=dot(q,q)-r0*r0;
 return clamp((-b-sqrt(max(0.0,b*b-4.0*a*c)))/(2.0*a),0.0,1.0);
}
vec4 ramp(vec4 a,vec4 b,float t){
 float v=clamp(t,0.0,1.0),alpha=mix(a.a,b.a,v);
 return vec4(mix(a.rgb*a.a,b.rgb*b.a,v)/max(alpha,.00001),alpha);
}
vec4 over(vec4 under,vec4 top){
 float a=top.a+under.a*(1.0-top.a);
 return vec4((top.rgb*top.a+under.rgb*under.a*(1.0-top.a))/max(a,.00001),a);
}
vec4 rgba(float r,float g,float b,float a){return vec4(r/255.0,g/255.0,b/255.0,a);}
void fragment(){
 vec2 p=(UV-.5)*2.0;vec4 color=vec4(0.0);
 if(part==0){
  p*=extent;float d=length(p),strength=1.0+1.65*weak+1.2*pulse;
  float t=clamp((d-.65)/(extent-.65),0.0,1.0);
  vec4 a=rgba(255.,216.,0.,min(.9,.38*strength)),b=rgba(255.,217.,0.,.21*strength),c=rgba(255.,201.,0.,.065*strength),e=rgba(255.,191.,0.,0.);
  color=t<.24?ramp(a,b,t/.24):t<.54?ramp(b,c,(t-.24)/.30):ramp(c,e,(t-.54)/.46);
  if(selected){
   t=clamp((d-.45)/(1.7+.28*weak+.15*pulse-.45),0.0,1.0);
   a=rgba(255.,255.,239.,min(.7,.08+.42*weak+.2*pulse));b=rgba(255.,247.,183.,.03+.22*weak+.1*pulse);c=rgba(255.,224.,85.,0.);
   color=over(color,t<.4?ramp(a,b,t/.4):ramp(b,c,(t-.4)/.6));
  }
  t=clamp((d-.88)/.21,0.0,1.0);
  a=rgba(255.,226.,0.,.85);b=rgba(255.,220.,0.,.2);c=rgba(255.,220.,0.,0.);
  color=over(color,t<.55?ramp(a,b,t/.55):ramp(b,c,(t-.55)/.45));
 }
 if(part==1){
  float t=radial(p,vec2(-.29,-.31),.08,vec2(-.12,-.13),1.24);
  vec4 a=rgba(255.,247.,96.,1.),b=rgba(255.,244.,45.,1.),c=rgba(255.,235.,8.,1.),d=rgba(255.,219.,0.,1.),e=rgba(244.,200.,0.,1.);
  color=t<.3?ramp(a,b,t/.3):t<.68?ramp(b,c,(t-.3)/.38):t<.89?ramp(c,d,(t-.68)/.21):ramp(d,e,(t-.89)/.11);
  // Match golden-orb.js's broad mid-gold shoulder below the emissive layers.
  vec2 local=p-vec2(.67,.69);
  float cs=cos(-.48),sn=sin(-.48);
  vec2 pocket=vec2(local.x*cs+local.y*sn,-local.x*sn+local.y*cs)/vec2(1.34,.94);
  t=clamp(length(pocket),0.0,1.0);
  // Interpolate the same 17 Canvas stops, with the same illumination envelope.
  float step0=floor(t*16.0)/16.0,step1=min(1.0,step0+.0625);
  float falloff=mix(1.0-smoothstep(0.0,1.0,step0),1.0-smoothstep(0.0,1.0,step1),fract(t*16.0));
  float shade=.46*(1.0-.78*(selected?weak:0.0))*(1.0-.92*pulse);
  color=over(color,rgba(218.,161.,18.,shade*falloff));
  t=clamp(length(p-vec2(-.28,-.38))/.77,0.0,1.0);
  color=over(color,ramp(rgba(255.,250.,99.,.18),rgba(255.,245.,60.,0.),t));
  if(selected||pulse>0.0){
   t=radial(p,vec2(-.12,-.16),.05,vec2(0.0),1.03);
   a=rgba(255.,255.,242.,min(.97,.12+.78*weak+.64*pulse));b=rgba(255.,254.,203.,min(.88,.06+.52*weak+.55*pulse));c=rgba(255.,243.,80.,.08*weak+.22*pulse);
   color=over(color,t<.58?ramp(a,b,t/.58):ramp(b,c,(t-.58)/.42));
   t=clamp(length(p-vec2(-.10,-.13))/(.32+.48*weak+.1*pulse),0.0,1.0);
   a=rgba(255.,255.,250.,min(.99,.18+.8*weak+.5*pulse));b=rgba(255.,255.,244.,min(.98,.12+.8*weak+.45*pulse));c=rgba(255.,255.,222.,min(.85,.06+.5*weak+.4*pulse));d=rgba(255.,255.,211.,0.);
   color=over(color,t<.28?ramp(a,b,t/.28):t<.64?ramp(b,c,(t-.28)/.36):ramp(c,d,(t-.64)/.36));
  }
  color.a*=1.0-smoothstep(1.0-fwidth(length(p)),1.0,length(p));
 }
 if(part==2){
  float t=clamp(length(p),0.0,1.0);
  vec4 a=rgba(150.,243.,255.,.35),b=rgba(94.,214.,255.,.13),c=rgba(94.,214.,255.,0.);
  color=t<.4?ramp(a,b,t/.4):ramp(b,c,(t-.4)/.6);
 }
 if(part==3){
  COLOR=texture(TEXTURE,UV)*tint;
 }else{COLOR=color*tint;}
}
