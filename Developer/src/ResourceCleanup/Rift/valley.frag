out vec4 landscape;
uniform sampler2D noiseTex;
float n(vec2 p){return textureLod(noiseTex,(p+.5)/256.,0.).r;}
float fb(vec2 p){
 float v=0.,a=.53;
 for(int j=0;j<6;j++){v+=a*n(p);p=rot(.721)*p*2.15+51.;a*=.49;}
 return v;
}
float H(vec2 x){vec3 q=fract(x.xyx*vec3(.1031,.223,.0973));q+=dot(q,q.zxy+33.3);return fract((q.x+q.y)*q.z);}
float peak(float x,float band){
 float v=0.,amp=.58;
 for(int i=0;i<7;i++){
  v+=amp*(.9-1.55*abs(n(vec2(x,31.+band*37.))-.48));
  x=x*2.18+5.;amp*=.49;
 }
 return v;
}
float wood(vec2 u,float scale,float key){
 vec2 q=u/scale;
 float cell=floor(q.x);
 float sr=H(vec2(key,cell));
 float x=fract(q.x)-.5;
 float off=x-.1*(sr-.5);
 float a=q.y/(1.1+sr*2.92);
 float side=abs(off);
 float needles=sin(a*68.+sin(a*16.)*2.+sr*3.+side*5.);
 float w=(.4-a*.39)*(.76+.23*needles+.28*H(floor(q*vec2(75.,165.))));
 return (1.-s(w-.026,w+.026,side))*(1.-s(.97,1.,a));
}
vec3 sky(vec2 q){
 float high=s(-.07,.63,q.y);
 vec3 c=mix(vec3(.06,.234,.335),vec3(.0025,.0055,.023),sqrt(high));
 c+=vec3(.56,.158,.069)*gauss((q.y+.046)*9.)*gauss(1.65*q.x);
 c+=vec3(.09,.063,.18)*gauss((q.y-.09+.075*q.x)*7.);
 vec2 mp=q-vec2(.398,.261);
 float rad=length(mp);
 c+=vec3(.26,.48,.65)*(.7*gauss(rad*19.)+.28*gauss(rad*6.));
 float cres=(1.-s(.037,.0388,rad))*s(.036,.039,length(mp-vec2(.013,.009)));
 c+=vec3(2.4,2.99,3.7)*cres;
 vec2 dust=q*111.;
 vec2 id=floor(dust);
 float h=H(id);
 vec2 dv=fract(dust)-.15-.7*vec2(H(id+23.),H(id-9.));
 float stars=pow(h,22.)*(.59+.36*sin(h*134.+3.*t))*(gauss(length(dv)*14.)+.15*gauss(length(dv)*4.));
 c+=vec3(.97,1.35,1.7)*stars*s(.03,.26,q.y);
 float e=q.y-.48*q.x;
 float mist=fb(vec2(4.*q.x+.011*t,6.*e));
 c+=vec3(.032,.083,.113)*pow(1.27*mist,3.)*gauss((e-.16)*6.);
 float fog=fb(q*vec2(4.,16.)+vec2(.02*t,2.)+mist*.6);
 float ac=s(.43,.8,fog)*s(.09,.32,q.y);
 c=mix(c,c*.34+vec3(.018,.024,.061),ac);
 c+=vec3(.014,.038,.045)*gauss((fog-.54)*25.)*high;
 return c;
}
float house(vec2 p, out float window,out float roof){
 float g=abs(p.x);
 float tri=.034-.47*abs(p.x-.011);
 roof=(1.-s(tri,tri+.0013,p.y))*s(.016,.017,p.y)*(1.-s(.041,.042,abs(p.x-.011)));
 float wall=(1.-s(.023,.024,p.y))*(1.-s(.027,.028,g));
 float chimney=(1.-s(.003,.004,abs(p.x+.014)))*(1.-s(.032,.033,p.y));
 window=(1.-s(.0025,.003,abs(abs(p.x)-.014)))*(1.-s(.0035,.004,abs(p.y-.009)));
 window+=float(abs(p.x-.002)<.003&&p.y<.012);
 return max(max(roof,wall),chimney)*step(0.,p.y);
}
vec3 ridge(vec2 q){
 vec3 col=sky(q);
 float x=q.x,y=q.y;
 for(int i=0;i<4;i++){
   float k=float(i);
   float edge=pow(abs(x),1.52);
   float m=peak(x*(4.2+k)+k*17.,k);
   float height=-.108+(.32-k*.056)*m+.36*edge-.037*k+.092*gauss((x+.31)*8.)*(1.-s(0.,2.,k));
   height-=.032*gauss(x*7.);
   float diff=height-y;
   float woods=0.;
   if(i>=2){
     float base=-.114+edge*.48-.055*k+.173*peak(x*3.+k*13.,k);
     height=mix(height,base,.63);
     diff=height-y;
     if(diff>-.09 && diff<.003)woods=wood(vec2(x,-diff),.0032*(k-1.),k*271.);
   }
   if(diff<-.09)continue;
   float slope=(peak((x-.007)*(4.2+k)+k*17.,k)-m);
   float grooves=fb(vec2((x-y*.63)*39.,y*7.+k*15.));
   float lit=sat(.3+slope*7.+grooves*.43);
   vec3 rock=mix(vec3(.061,.093,.16),vec3(.008,.018,.034),sat(k*.34));
   rock*=.54+.47*lit;
   if(i<2)rock+=vec3(.23,.272,.324)*s(.38,.63,grooves-diff*2.9+lit*.12)*s(.008,.17,height);
   rock+=vec3(.035,.094,.125)*gauss((y+.089)*11.)*(1.-k*.24);
   col=mix(col,rock,max(woods,s(-.0014,.001,diff)));
 }
 float hill=-.109+.062*gauss((x+.52)*6.)+.021*(n(vec2(x*5.,81.))-.5);
 float tree=(y>hill && y<hill+.072)?wood(vec2(x,y-hill),.015,356.):0.;
 col=mix(col,vec3(.004,.011,.019),max(tree,s(-.001,.001,hill-y)));
 float h=0.,l=0.;
 vec2 d=q-vec2(-.424,-.074);
 float f=house(d,l,h);
 col=mix(col,vec3(.018,.013,.023)+vec3(.032,.031,.032)*h,f);
 col+=vec3(4.9,1.47,.23)*l*f;
 col+=vec3(.277,.058,.009)*gauss(length(d-vec2(0,.009)) * 34.);
 for(int i=0;i<15;i++){
   float xx=(rand1(711.+float(i))-.5)*1.45;
   vec2 a=q-vec2(xx,-.102+.044*gauss((xx+.5)*6.)+.015*rand1(220.+float(i)));
   float z=length(a);
   col+=vec3(.92,.36,.072)*(gauss(z*490.)+.09*gauss(z*93.));
 }
 return col;
}
void main(){
 vec2 p=(gl_FragCoord.xy-.5*res)/res.y*1.15;
 float x=p.x;
 float ground=-.123;
 float ly=ground-p.y;
 vec2 v=p;
 float ripples=0.;
 if(ly>0.){
   ripples=fb(vec2(p.x*24.,(p.y-.045*t)*310.))-.51;
   v.y=ground+ly*.77+ripples*min(ly*.91,.107);
   v.x+=ripples*.035;
 }
 vec3 col=ridge(v);
 if(ly>0.){col=col*vec3(.39,.54,.66)*(.76+.65*ripples)+vec3(.004,.013,.023);
  col+=vec3(.06,.125,.15)*s(.25,.44,ripples)*gauss(x*2.7);
 }
 for(int i=0;i<2;i++){
    float k=float(i);
    float shore=-.604-.106*k+.54*pow(abs(x),1.8)+.123*peak(x*4.,13.+k)+.043*(n(vec2(x*9.,89.+k*13.))-.5)+x*.076;
    float rise=s(.45+.14*k,.74+.17*k,abs(x));
    float ht=.008+rise*(.093+.045*k);
    float tree=wood(vec2(x,p.y-shore),.069+.06*k,593.+k*233.+.379)*rise*s(.4,.68,abs(x));
    vec3 tint=mix(vec3(.004,.012,.023),vec3(.001,.004,.01),k);
    col=mix(col,tint,max(tree,s(-.001,.001,shore-p.y)));
 }
 col*=1.-.49*s(.42,1.06,length(p));
 landscape=vec4(col,1.);
}
