out vec2 st;
out vec3 energy;
vec3 trajectory(float seed,float realTime){
 float tm=orbitClock(realTime);
 float u=rand1(seed+1.),v=rand1(seed+14.),w=rand1(seed+73.);
 float forceIn=s(4.41,5.16,tm);
 float drive=max(0.,tm-4.45)*forceIn;
 float life=fract(u+tm*(.19+.27*v)+.43*inhale(tm)+drive*(.53+.64*w));
 float x=pow(1.-life,1.62)*(1.-s(7.36,8.49,tm));
 float d=eventSize(tm);
 x=mix(x,(1.-life*life)*.94*(1.-s(7.36,8.49,tm)),.96*forceIn);
 float radius=d*(1.018+w*.12)+x*(.41+.92*v);
 float a=seed*2.399963+tm*(.17+.38*v)+(1.2+2.*w)*life*life+3.4*life*life*life+inhale(tm)*3.7;
 a+=forceIn*(1.62*life+5.78*life*life*life)+drive*(1.67+.65*v)*speedFX;
 float h=.23+.76*w;
 vec2 pt=vec2(cos(a),h*sin(a))*radius;
 float alpha=s(1.56,1.72,tm)*s(.00,.24,life)*(1.-s(.87,1.,life))*s(.45,1.54,tm)*(1.-s(8.19,8.53,tm));
 if(seed<510.) {
    float start=4.5+u*1.52;
    float z=pow(sat((tm-start)/(1.45+w*.97)),2.35);
    float ang=v*TAU+tm*.055+7.32*z*z+w*z+drive*2.57;
    pt=mix(.42+u*.7,d*.93,z)*vec2(cos(ang),.78*sin(ang));
    alpha=s(3.9,start,tm)*(1.-s(.93,1.,z))*1.4;
 }
 if(seed<300.){
    float dt=tm-(seed<190.?1.664:4.735)-.15*u;
    float j=pow(sat(dt/.9),.59);
    float a=v*TAU+.35*j;
    pt=(.13+j*(w*.93+.34))*vec2(cos(a),sin(a));
    alpha=s(-.025,.06,dt)*(1.-s(.03,.86,dt));
 }
 alpha*=s(d*.96,d+.014,length(pt));
 if(realTime>7.72){
   float k=envelope(realTime);
   float shear=(torque(realTime)+2.25*(realTime-tm))*(.89+.21*w);
   pt=k*rot(shear)*pt;
   alpha*=1.+.85*s(7.75,8.04,realTime);
 }
 return vec3(rot(slope(realTime))*pt-jitter(realTime),alpha);
}
void main(){
 float seed=float(gl_InstanceID)+.234;
 float strength=rand1(seed+133.7);
 float u=rand1(seed+42.);
 float f=rand1(seed+65.);
 float uSpeed=s(4.33,5.1,t)*(1.-s(8.21,8.54,t));
 int j=gl_VertexID/6,corner=gl_VertexID%6;
 float x=(corner==1||corner==2||corner==4)?1.:0.;
 float k=(float(j)+x)/10.;
 float y=(corner==0||corner==1||corner==3)?-1.:1.;
 float life=(.006+.029*u)*(1.+.76*uSpeed*pow(f,4.));
 // Shorten exposure near the focus so the last tail reaches the core before release.
 life*=1.-.79*s(8.23,8.39,t);
 float A=t-(1.-float(j)/10.)*life;
 float B=A+.1*life;
 vec3 prev=trajectory(seed,A),now=trajectory(seed,B);
 vec2 d=now.xy-prev.xy;
 vec2 norm=normalize(d+vec2(1.e-8));
 float size=(.00072+.00135*pow(strength,4.))*(seed<510.?1.43:1.);
 float bright=rand1(seed+13.);
 bool highlight=bright>.964;
 if(highlight)size*=1.73;
 vec2 pos=mix(prev.xy,now.xy,x)+vec2(-norm.y,norm.x)*size*y*(.45+.67*k);
 st=vec2(k,y);
 energy=mix(vec3(.37,.67,1.),vec3(1.,.67,.31),s(.47,.89,f))*(.34+2.69*pow(strength,6.))*mix(now.z,prev.z,.5)*(seed<510.?1.16:.8);
 energy*=mix(1.,.41,uSpeed);
 if(seed<300.)energy*=3.4;
 if(highlight)energy*=2.9;
 if(t>8.407||length(d)>.155||now.z<.001||prev.z<.001){gl_Position=vec4(2,2,2,1);return;}
 gl_Position=vec4(2.*pos*res.y/res,0.,1.);
}
