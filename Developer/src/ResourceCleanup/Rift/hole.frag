out vec4 outCol;
uniform sampler2D noiseTex;
float n(vec2 p){return textureLod(noiseTex,(p+.5)/256.,0.).r;}
float fb(vec2 p){
 float v=0.,a=.52;
 mat2 turn=rot(.915);
 for(int j=0;j<5;j++){
  v+=a*n(p); p=turn*p*2.12+21.;a*=.48;
 }
 return v;
}
// LENS
vec3 neb(vec2 uv,float w){
 vec2 p=rot(.29)*uv;
 vec2 z=p*vec2(1.8,4.6);
 float wind=motion*.048;
 float a=fb(z+vec2(0.,wind));
 float b=fb(z*1.68+vec2(a*1.7,wind+.5*a));
 float c=fb(vec2(1.,1.6)*z*2.84+b*1.55-vec2(.3*wind,wind));
 float q=pow(sat(.47*a+.4*b+.32*c-.19),2.2);
 float L=(.07+.48*gauss((p.y-.1)*3.1))*q;
 vec3 col=vec3(.005,.011,.024)+vec3(.22,.47,.65)*L*(.57+.7*w);
 col+=vec3(.32,.41,.56)*pow(abs(b-.45),3.)*.45;
 return col;
}
// Inverse radius in units of the critical impact parameter. A ray intersects
// the disc plane once per half-orbit. Integrate the Schwarzschild orbit.
vec4 hit(vec2 p,float tilt){
 float b=length(p);
 vec2 axis=p/max(b,.0001);
 float phi=atan(tilt,-axis.y);
 float h=.095;
 float u=0.,prev=-sin(h)/max(b,.005),a=0.,r1=0.,r2=0.;
 float bending=0.;
 for(int i=0;i<74;i++){
   float next=2.*u-prev+h*h*(.577350269*u*u-u);
   if(a<=phi && a+h>phi){
      float at=mix(u,next,(phi-a)/h);
      if(at>.01)r1=1./at;
   }
   if(a<=phi+PI && a+h>phi+PI){
      float at=mix(u,next,(phi+PI-a)/h);
      if(at>.01)r2=1./at;
   }
   if(next<=0.){bending=a+h*u/(u-next)-PI;break;}
   if(next>2.59)break;
   prev=u;u=next;a+=h;
 }
 return vec4(r1,r2,phi,bending);
}
vec4 stream(float r,float az,float mu,float tight,float farSide){
 if(r<.56 || r>5.1)return vec4(0);
 r+=.57*(1.-s(.78,2.8,r));
 float k=log(r);
 float velocity=2.6/pow(r,1.47);
 float phase=az+velocity*(motion-.7+2.7*tight);
 // Advect density in shearing, quasi-Keplerian bands with an independent fine stream.
 vec2 e=vec2(cos(phase),sin(phase));
 float bend=.024*sin(az*4.+motion*2.+k*13.)+.013*sin(az*9.+k*36.+motion*4.);
 float rad=k+bend*.29;
 float cloud=fb(e*1.85+vec2(8.*k,1.9*k));
 float veins=fb(vec2(rad*62.+cloud*3.4,e.y*4.+cos(az)*3.+motion));
 float filaments=n(vec2(rad*153.+cloud*2.6+veins*1.4,e.x*6.+e.y+motion*.5));
 float bands=.23+.43*veins+.34*filaments;
 bands=pow(bands,3.25)*5.1;
 float doppler=.84+.42*mu+.12*sin(motion*2.4+az);
 float flicker=.79+.51*cos(5.*az+7.*motion+k*4.)+.24*cos(az*3.+motion*3.);
 float inside=s(1.2,1.36,r);
 float fade=1.-s(2.3,4.75-.3*tight,r);
 float density=(.33+1.15*cloud)*bands;
 float falloff=pow(1.45/max(1.45,r),3.);
 float temp=pow(1.43/r,1.3);
 vec3 tint=mix(vec3(.32,.42,.71),vec3(1.15,.48,.18),s(.27,.78,temp));
 tint=mix(tint,vec3(.82,.93,1.),s(.84,1.15,temp));
 float I=3.25*inside*density*falloff*fade*doppler*doppler*(.42+.66*flicker);
 I+=gauss((r-1.42)*14.)*.82*(.32+cloud)+.5*gauss((r-2.3)*32.)*cloud;
 float opacity=inside*fade*sat(1.-exp(-density*2.6*falloff));
 return vec4(tint*I,opacity)*(1.-.29*farSide);
}
void main(){
 vec2 p=(gl_FragCoord.xy-.5*res)/res.y+jitter(t);
 vec2 screen=p;
 if(t<1.59){outCol=vec4(opening(p),1.);return;}
 float zoom=1.+.17*blast(t,1.69)-.14*blast(t,3.4)+.135*blast(t,4.72)+.05*sin(t*3.5);
 p/=zoom;
 float r=length(p);
 float g=grow(t),cut=inhale(t),on=s(.28,.95,t)*(1.-s(8.34,8.54,t));
 float burst=blast(t,1.67),echo=blast(t,3.4),suck=blast(t,4.72);
 float kIn=envelope(t);
 float baseRad=eventSize(orbitClock(t));
 float rad=baseRad*kIn;
 float flash=blast(t,8.54)*release(t);
 vec2 q=rot(-slope(t))*p;
 float tilt=.126+.022*sin(1.21*t)-.11*cut;
 float angle=atan(q.y,q.x);
 float pathR=r/max(.0001,kIn);
 float pathA=angle-torque(t)*(1.1-.27*min(pathR,1.));
 float wave=0.,rift=0.;
 for(int i=0;i<4;i++){
    float age=t-(i==0?1.645:i==1?3.39:i==2?4.74:8.53);
    if(age<0.||age>1.4)continue;
    float radius=(i==3?.0:.196)+1.46*age/(1.+.62*age);
    if(i==2)radius=.206+.86*sq(1.-sat(age/.79));
    float d=(r-radius)/(.013+age*.022);
    float shock=exp(-age*(i==2?1.8:3.5))*(i==1?.34:i==2?.6:1.);
    wave+=(gauss(d)+.5*gauss(d*.23))*shock;
    rift+=sin(d*1.88)*gauss(d*.4)*shock;
 }
 float b=r/max(.00003,rad);
 vec4 orbit=vec4(0);
 if(rad>.0001&&b<7.)orbit=hit(q/rad,tilt);
 float phi=orbit.z;
 float az=atan(cos(phi),sin(phi)*q.x/max(r,.0001));
 float lens=orbit.w;
 vec2 uv=rot(.11*on/(b*b+.7)+.028*rift)*p*(1.-.11*rift);
 uv-=normalize(p+1e-6)*bendFX*sin(lens)*min(.38,rad*2.)*(1.-s(4.,6.9,b));
 float vortex=on*exp(-abs(b-1.)*.83);
 vec3 bg=neb(uv,on);
 float pull=s(4.39,5.34,t)*(1.-s(8.13,8.56,t));
 float traction=exp(-1.16*r);
 float twist=bendFX*traction*(.58+.46*sin(t*1.76)+pull*(2.1+3.38*(t-4.39)));
 vec2 field=rot(twist+rift*.27)*(uv*(1.-.47*pull+wave*.09));
 field+=.087*sin(4.*field.yx+vec2(motion,motion*1.62))*pull;
 vec3 view=sampleWorld(field,.95*pull+.6*wave);
 float show=(1.-s(5.55,7.49,t))*(.52+.48*s(.18,.56,r));
 // Keep texture detail in the environment, but let the disk light it from within.
 float umbra=s(1.57,1.93,t)*(1.-s(7.2,7.55,t));
 float luminance=dot(view,vec3(.2126,.7152,.0722));
 view=mix(view,vec3(luminance)*vec3(.53,.73,1.06),.34*umbra);
 view*=mix(1.,.54-.23*s(.13,.78,r),umbra);
 bg=mix(bg,view*(.44+.34*pull),show);
 vec3 color=bg*(1.-.3*on);
 if(on>0. && b<6.3){
   vec3 light=b<.998?vec3(.00036,.00048,.0013):bg*(.75+.15*cos(5.*lens));
   vec4 near=stream(orbit.x,az,cos(az),cut,0.);
   vec4 far=stream(orbit.y,az+PI,-cos(az),cut,1.);
   float suckDim=pow(1.-cut,2.5)+.002;
   float scale=(.45+g*.61+burst*.84+echo*.27+suck*.37);
   float lum=suckDim*scale;
   light=light*(1.-far.a)+far.rgb*lum*.66;
   light=light*(1.-near.a)+near.rgb*lum;
   float d=abs(b-1.001);
   float ring=gauss(d*max(18.,min(130.,rad*res.y*.75)))*3.9+gauss(d*23.)*.48+gauss(d*6.8)*.093;
   light+=vec3(.73,.84,1.)*ring*.8*(.73-.42*sin(angle*2.+t*2.))*lum;
   color=mix(color,light,on*(1.-s(4.4,6.2,b)));
 }
 // Fast luminous foreground streamers. Differential rotation is continuous in time.
 float ribbon=abs(q.y+(.188-.172*cut)*rad*(.95+.05*cos(q.x*5.5)));
 float z=q.x/(rad+.0002);
 float spiral=n(vec2(z*3.3+6.*motion,q.y*116.+motion*.9));
 color+=vec3(.92,.76,.55)*on*(.42+spiral)*gauss(ribbon/(.001+.007*rad))*gauss(z*.42)*(.36+1.44*cut);
 color+=vec3(.25,.49,.9)*vortex*.012*gauss((b-1.13)*1.2);
 // Part of the background curls into narrow blue gravitational caustics as the ring dies.
 float radQ=length(q*vec2(1.,1.04));
 if(on>0. && radQ>rad && kIn>.0001 && pathR<1.6){
    radQ/=kIn;
    float angle=pathA;
    float a=angle+1.66*log(radQ+.012)+2.2*cut+(.86*motion)/(.61+radQ);
    float m=sin(a+.27*sin(2.*angle+t*2.));
    float l=fb(vec2(radQ*11.+3.9*motion,m*5.9+radQ*4.));
    float gas=pow(l,3.2)*(.16+cut*1.58)*gauss(m*2.25);
    color+=vec3(.23,.42,.59)*gas*on*gauss(radQ*2.3)*s(baseRad,baseRad+.042,radQ);
 }
 color+=mix(vec3(.37,.71,1.),vec3(1.,.25,.028),.9*(1.-s(3.75,4.4,t)))*(wave*1.2+.05*abs(rift))*(.34+.87*fb(p*15.+t*.36));
 float seed=gauss((t-.58)*4.3)+flash*1.8;
 color+=vec3(.68,.84,1.)*seed*2.5*(gauss(r*36.)+.29*gauss(r*6.)+1.7*gauss(q.y*520.)*gauss(q.x*4.));
 color+=vec3(.62,.77,.94)*(.12*burst+.028*echo+.05*suck+.29*flash)*gauss(r*1.7);
 color*=mix(1.,.15,on*(1.-s(.84,1.,b))*(1.-s(.016,.16,color.r)));
 float impulse=blast(t,1.69)+.67*blast(t,3.4)+.94*blast(t,4.72)+.98*flash;
 float beams=pow(n(vec2(182.*sin(angle),182.*cos(angle))),6.);
 float streak=pow(n(vec2(124.*sin(angle)+4.*cos(angle),93.*cos(angle))),4.);
 float rays=(.61*streak+beams)*impulse*s(rad*.96,rad+.13,r);
 color+=mix(vec3(1.,.53,.21),vec3(.28,.65,1.),s(4.52,4.65,t))*rays*.7*(.82+.5*sin(22.*r-53.*t));
 color+=vec3(.33,.62,1.)*1.33*flash*gauss(q.y*85.)*gauss(q.x*1.52);
 color*=1.-.29*s(.39,1.,r);
 // Use the inverse flow to move the same eight bands and arcs towards the centre.
 if(kIn>.0001 && pathR<1.12)
    color+=tidal(p,pathR,pathA,baseRad,cut)*(1.+1.75*(1.-kIn));
 color*=1.-.82*s(7.82,8.39,t)*(1.-release(t))*s(.04,1.08,pathR);
 float flashEdge=gauss((r-(t-1.59)*2.63)*14.)*(1.-s(1.73,2.04,t));
 color+=vec3(.46,.76,1.)*flashEdge*.86;
 float dr=abs(r-rad);
 float pulseGlow=s(1.54,1.85,t)*(1.-s(7.68,8.42,t));
 float prominences=fb(vec2(7.*sin(angle)-t*2.2,9.*cos(angle)+dr*23.));
 float phiDir=1.-s(.03,.57,abs(sin(angle)));
 color+=vec3(1.12,.4,.12)*(1.-cut)*pulseGlow*gauss(dr*22.)*pow(prominences*1.45,6.)*s(rad,rad+.045,r);
 float slit=gauss(q.y*74.)*gauss(q.x*1.84)+gauss(q.y*399.)*gauss(q.x*1.33)*2.;
 color+=vec3(.41,.74,1.33)*slit*(.79*burst+.54*echo+.63*suck);
 if(t<2.01){
    float k=s(r-.24,r+.12,(t-1.588)*2.97);
    color=mix(opening(screen),color,k);
 }
 if(t>8.54){
   float k=(t-8.54);
   float radius=k*1.48;
   float bend=gauss((r-radius)*11.)*.11;
   vec3 land=sampleWorld(rot(bend)*(screen*(1.+bend)),bend*13.);
   float restore=(1.-s(radius-.22,radius+.04,r))*s(8.61,9.12,t);
   color=mix(color,land+vec3(.16,.48,.84)*bend,restore);
 }
 outCol=vec4(clamp(color,vec3(0.),vec3(42.)),1.);
}
