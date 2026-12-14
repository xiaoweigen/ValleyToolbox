#version 330 core
uniform vec2 res;
uniform float t,motion,shake,scaleFX,bendFX,speedFX,flipY;
uniform float riftStyle,riftCanvas;
vec2 sourceUV(vec2 v){return vec2(.5)+riftCanvas*vec2(v.x*res.y/res.x,flipY*v.y);}
const float PI=3.14159265359;
const float TAU=2.*PI;
float sat(float x){return clamp(x,0.,1.);}
float s(float a,float b,float x){return smoothstep(a,b,x);}
float sq(float a){return a*a;}
float gauss(float x){return exp(-x*x);}
mat2 rot(float a){float c=cos(a),sn=sin(a);return mat2(c,sn,-sn,c);}
float rand1(float p){
 vec3 p3=fract(vec3(p)*vec3(.1031,.1030,.0973));
 p3+=dot(p3,p3.yzx+33.33);
 return fract((p3.x+p3.y)*p3.z);
}
float blast(float tm,float a){float q=tm-a;return s(-.095,.008,q)*exp(-max(q,0.)*6.5);}
float inhale(float tm){return s(4.38,7.85,tm);}
float grow(float tm){return pow(s(.36,1.66,tm),1.65);}
float eventSize(float tm){
 float b=grow(tm)*(.18+.82*s(1.5,1.71,tm));
 return scaleFX*.196*b*(1.+.22*blast(tm,1.67)+.018*sin(tm*4.)+.045*blast(tm,3.4))*(1.-.54*inhale(tm))*(1.-s(7.45,8.52,tm));
}
// Final infall. Clock settles without resetting a particle to a new orbit.
float orbitClock(float tm){
 float x=clamp(tm-7.72,0.,.26);
 return min(tm,7.72)+x-x*x/.52;
}
float envelope(float tm){
 float u=sat((tm-7.72)/.67);
 return pow(max(0.,1.-u*u),1.48);
}
float torque(float tm){
 float u=sat((tm-7.72)/.67);
 return 2.54*u*u+1.1*u*u*u*u;
}
float release(float tm){return s(8.484,8.537,tm);}
float slope(float tm){return .218+.019*sin(.87*tm)-.024*inhale(tm);}
vec2 jitter(float tm){
 float amp=.029*blast(tm,1.67)+.010*blast(tm,3.4)+.018*blast(tm,4.72)+.014*blast(tm,8.55)+.0023*s(5.,8.34,tm)*(1.-s(8.48,8.76,tm));
 amp*=1.-s(7.95,8.37,tm)*(1.-release(tm));
 return shake*amp*vec2(sin(77.*tm+2.6*sin(27.*tm))+.4*cos(123.*tm),sin(90.*tm+3.*cos(35.*tm))+.35*sin(144.*tm));
}
