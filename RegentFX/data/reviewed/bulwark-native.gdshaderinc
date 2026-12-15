uniform sampler2D uRimNoise1 : repeat_disable, filter_linear;
uniform sampler2D uRimNoise2 : repeat_enable, filter_linear;
uniform sampler2D uRimMask : repeat_disable, filter_linear;
uniform sampler2D uRimDistortion : repeat_enable, filter_linear;
uniform sampler2D uRimOutline : repeat_disable, filter_linear;
uniform sampler2D uWallDistortion : repeat_enable, filter_linear;
uniform sampler2D uWallCloud : repeat_enable, filter_linear;
uniform float uRimTime;
// WebGL 1 cannot repeat the original 100 x 100 NPOT texture. Bilinearly
// sample wrapped texel centers instead, preserving the original pixels.
vec4 rimRepeatNoise1(vec2 uv){
 vec2 p=fract(uv)*100.0-.5,b=floor(p),f=fract(p);
 vec4 a=texture(uRimNoise1,fract((b+vec2(.5,.5))/100.0));
 vec4 c=texture(uRimNoise1,fract((b+vec2(1.5,.5))/100.0));
 vec4 d=texture(uRimNoise1,fract((b+vec2(.5,1.5))/100.0));
 vec4 e=texture(uRimNoise1,fract((b+vec2(1.5,1.5))/100.0));
 return mix(mix(a,c,f.x),mix(d,e,f.x),f.y);
}
vec4 wallRepeatDistortion(vec2 uv){
 vec2 size=vec2(20.0,500.0),p=fract(uv)*size-.5,b=floor(p),f=fract(p);
 vec4 a=texture(uWallDistortion,fract((b+vec2(.5,.5))/size));
 vec4 c=texture(uWallDistortion,fract((b+vec2(1.5,.5))/size));
 vec4 d=texture(uWallDistortion,fract((b+vec2(.5,1.5))/size));
 vec4 e=texture(uWallDistortion,fract((b+vec2(1.5,1.5))/size));
 return mix(mix(a,c,f.x),mix(d,e,f.x),f.y);
}

const vec4 OuterColor = vec4(0.326466, 0.597738, 0.902398, 1);
const vec2 InnerColorStep = vec2(0.26, 0.75);
const float Noise2Strength = 1.0;
const vec2 Noise2Scaling = vec2(1.4, 1.4);
const vec2 Noise2Panning = vec2(-0.2, 0.9);

const float Noise1Strength = 1.0;
const vec2 Noise1Scaling = vec2(1, 1);
const vec2 Noise1Panning = vec2(1, 0.7);

const bool InvertNoiseMask = true;
const vec2 NoiseMaskScale = vec2(5, 1.4);
const vec2 NoiseMaskOffset = vec2(0, 0.235);

const vec2 Distortion2Scale = vec2(0.8, 0.5);
const vec2 Distortion2Panning = vec2(-0.2, 1.5);

const float Distortion2Strength = 0.01;
const vec2 Distortion1Scale = vec2(1.5, 1);
const vec2 Distortion1Panning = vec2(0.3, 1.8);

const float Distortion1Strength = 0.01;
const vec2 DistortionMaskScale = vec2(1, 2);
const vec2 DistortionMaskOffset = vec2(0, -1.145);

const vec4 InnerColor = vec4(0.13871, 0.524919, 0.50405, 1);
const vec2 OuterStep = vec2(0.1, 0.11);



vec4 nativeSwordOutline(vec2 native_uv) {
 vec4 nativeResult=vec4(0.0);
// ColorParameter:18
	vec4 n_out18p0 = OuterColor;


// Vector2Parameter:21
	vec2 n_out21p0 = InnerColorStep;


// VectorDecompose:22
	float n_out22p0 = n_out21p0.x;
	float n_out22p1 = n_out21p0.y;


// FloatParameter:72
	float n_out72p0 = Noise2Strength;


// Vector2Parameter:85
	vec2 n_out85p0 = Noise2Scaling;


// native_uvFunc:86
	vec2 n_in86p2 = vec2(0.00000, 0.00000);
	vec2 n_out86p0 = (native_uv - n_in86p2) * n_out85p0 + n_in86p2;


// Vector2Parameter:48
	vec2 n_out48p0 = Noise2Panning;


// Input:50
	float n_out50p0 = uRimTime;


// VectorOp:49
	vec2 n_out49p0 = n_out48p0 * vec2(n_out50p0);


// native_uvFunc:52
	vec2 n_in52p1 = vec2(1.00000, 1.00000);
	vec2 n_out52p0 = n_out49p0 * n_in52p1 + n_out86p0;


	vec4 n_out51p0;
// Texture2D:51
	n_out51p0 = texture(uRimNoise2, n_out52p0);
	float n_out51p3 = n_out51p0.b;


// FloatOp:73
	float n_out73p0 = n_out72p0 * n_out51p3;


// FloatParameter:67
	float n_out67p0 = Noise1Strength;


// Vector2Parameter:84
	vec2 n_out84p0 = Noise1Scaling;


// native_uvFunc:83
	vec2 n_in83p2 = vec2(0.00000, 0.00000);
	vec2 n_out83p0 = (native_uv - n_in83p2) * n_out84p0 + n_in83p2;


// Vector2Parameter:43
	vec2 n_out43p0 = Noise1Panning;


// Input:46
	float n_out46p0 = uRimTime;


// VectorOp:45
	vec2 n_out45p0 = n_out43p0 * vec2(n_out46p0);


// native_uvFunc:37
	vec2 n_in37p1 = vec2(1.00000, 1.00000);
	vec2 n_out37p0 = n_out45p0 * n_in37p1 + n_out83p0;


	vec4 n_out42p0;
// Texture2D:42
	n_out42p0 = rimRepeatNoise1(n_out37p0);
	float n_out42p3 = n_out42p0.b;


// FloatOp:71
	float n_out71p0 = n_out67p0 * n_out42p3;


// FloatOp:69
	float n_out69p0 = n_out73p0 * n_out71p0;


// BooleanParameter:60
	bool n_out60p0 = InvertNoiseMask;


// Vector2Parameter:81
	vec2 n_out81p0 = NoiseMaskScale;


// native_uvFunc:82
	vec2 n_in82p2 = vec2(0.00000, 0.04000);
	vec2 n_out82p0 = (native_uv - n_in82p2) * n_out81p0 + n_in82p2;


// Vector2Parameter:57
	vec2 n_out57p0 = NoiseMaskOffset;


// native_uvFunc:56
	vec2 n_in56p1 = vec2(1.00000, 1.00000);
	vec2 n_out56p0 = n_out57p0 * n_in56p1 + n_out82p0;


	vec4 n_out55p0;
// Texture2D:55
	n_out55p0 = texture(uRimMask, n_out56p0);
	float n_out55p3 = n_out55p0.b;


// FloatFunc:66
	float n_out66p0 = 1.0 - n_out55p3;


	float n_out65p0;
// Switch:65
	n_out65p0 = mix(n_out55p3, n_out66p0, float(n_out60p0));


// FloatOp:68
	float n_out68p0 = n_out69p0 + n_out65p0;


// Input:14
	vec2 n_out14p0 = native_uv;


// Vector2Parameter:74
	vec2 n_out74p0 = Distortion2Scale;


// native_uvFunc:75
	vec2 n_in75p2 = vec2(0.00000, 0.00000);
	vec2 n_out75p0 = (native_uv - n_in75p2) * n_out74p0 + n_in75p2;


// Vector2Parameter:35
	vec2 n_out35p0 = Distortion2Panning;


// Input:17
	float n_out17p0 = uRimTime;


// VectorOp:36
	vec2 n_out36p0 = n_out35p0 * vec2(n_out17p0);


// native_uvFunc:44
	vec2 n_in44p1 = vec2(1.00000, 1.00000);
	vec2 n_out44p0 = n_out36p0 * n_in44p1 + n_out75p0;


	vec4 n_out34p0;
// Texture2D:34
	n_out34p0 = texture(uRimDistortion, n_out44p0);


// FloatParameter:38
	float n_out38p0 = Distortion2Strength;


// VectorOp:39
	vec2 n_out39p0 = vec2(n_out34p0.xy) * vec2(n_out38p0);


// Vector2Parameter:77
	vec2 n_out77p0 = Distortion1Scale;


// native_uvFunc:78
	vec2 n_in78p2 = vec2(0.00000, 0.00000);
	vec2 n_out78p0 = (native_uv - n_in78p2) * n_out77p0 + n_in78p2;


// Vector2Parameter:10
	vec2 n_out10p0 = Distortion1Panning;


// VectorOp:9
	vec2 n_out9p0 = vec2(n_out17p0) * n_out10p0;


// native_uvFunc:4
	vec2 n_in4p1 = vec2(1.00000, 1.00000);
	vec2 n_out4p0 = n_out9p0 * n_in4p1 + n_out78p0;


	vec4 n_out12p0;
// Texture2D:12
	n_out12p0 = texture(uRimDistortion, n_out4p0);


// FloatParameter:5
	float n_out5p0 = Distortion1Strength;


// VectorOp:16
	vec2 n_out16p0 = vec2(n_out12p0.xy) * vec2(n_out5p0);


// VectorOp:40
	vec3 n_out40p0 = vec3(n_out39p0, 0.0) + vec3(n_out16p0, 0.0);


// Vector2Parameter:80
	vec2 n_out80p0 = DistortionMaskScale;


// native_uvFunc:79
	vec2 n_in79p2 = vec2(0.00000, 0.00000);
	vec2 n_out79p0 = (native_uv - n_in79p2) * n_out80p0 + n_in79p2;


// Vector2Parameter:32
	vec2 n_out32p0 = DistortionMaskOffset;


// native_uvFunc:31
	vec2 n_in31p1 = vec2(1.00000, 1.00000);
	vec2 n_out31p0 = n_out32p0 * n_in31p1 + n_out79p0;


	vec4 n_out29p0;
// Texture2D:29
	n_out29p0 = texture(uRimMask, n_out31p0);


// VectorOp:30
	vec3 n_out30p0 = n_out40p0 * vec3(n_out29p0.xyz);


// VectorOp:15
	vec2 n_out15p0 = n_out14p0 + vec2(n_out30p0.xy);


// native_uvFunc:13
	vec2 n_in13p1 = vec2(1.00000, 1.00000);
	vec2 n_in13p2 = vec2(0.00000, 0.00000);
	vec2 n_out13p0 = n_in13p2 * n_in13p1 + n_out15p0;


	vec4 n_out3p0;
// Texture2D:3
	n_out3p0 = texture(uRimOutline, n_out13p0);
	float n_out3p3 = n_out3p0.b;


// FloatOp:70
	float n_out70p0 = n_out68p0 * n_out3p3;


// SmoothStep:20
	vec3 n_out20p0 = smoothstep(vec3(n_out22p0), vec3(n_out22p1), vec3(n_out70p0));


// ColorParameter:23
	vec4 n_out23p0 = InnerColor;


// VectorOp:24
	vec3 n_out24p0 = n_out20p0 * vec3(n_out23p0.xyz);


// VectorOp:19
	vec3 n_out19p0 = vec3(n_out18p0.xyz) + n_out24p0;


// Vector2Parameter:25
	vec2 n_out25p0 = OuterStep;


// VectorDecompose:26
	float n_out26p0 = n_out25p0.x;
	float n_out26p1 = n_out25p0.y;


// SmoothStep:27
	float n_out27p0 = smoothstep(n_out26p0, n_out26p1, n_out70p0);


// Output:0
	nativeResult.rgb = n_out19p0;
	nativeResult.a = n_out27p0;


return nativeResult;
}
