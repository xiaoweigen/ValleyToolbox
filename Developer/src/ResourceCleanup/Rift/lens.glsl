uniform sampler2D terrain;

vec3 sampleWorld(vec2 uv,float channelShift){
 vec2 coord=sourceUV(uv);
 // A camera-sized target has no offscreen margin. Reflect the last tiles instead of extending one texel.
 vec2 overshoot=max(abs(coord-.5)-.5,vec2(0));
 coord=1.-abs(mod(coord,2.)-1.);
 vec2 off=channelShift*vec2(.0014,-.00078);
 vec3 bg=texture(terrain,coord).rgb;
 if(channelShift>.01){
    bg.r=texture(terrain,coord+off).r;
    bg.b=texture(terrain,coord-off).b;
 }
 bg*=1.-.68*s(0.,.25,length(overshoot));
 return bg*bg*.73;
}
vec3 opening(vec2 screen){
 vec2 q=rot(-.224)*screen;
 float x=q.x,y=q.y;
 float r=length(screen);
 float tw=s(.04,1.25,t);
 float pinch=s(1.14,1.524,t);
 float tear=s(.19,.71,t);
 float lengthwise=.008+tear*.19+.21*s(.51,1.28,t)+.39*s(1.22,1.57,t);
 float seed=s(.31,.91,t);
 float falloff=gauss(r*(4.7-tw*2.8));
 float distortion=tw*falloff*bendFX;
 float deflection=mix(.011,.122,tw)*(1.-pinch*.94);
 float aperture=deflection*gauss(x*5.62);
 float delta=y+.006*sin(x*11.+.4)*tw*(1.-pinch);
 float v=abs(delta);
 // Pull the two banks of the landscape apart, then tension the horizon to a filament.
 float rim=abs(v-aperture);
 float stretch=sat(v/max(aperture,.001));
 vec2 uv=rot(.224)*(vec2(x,delta+clamp(delta/.006,-1.,1.)*(.135*gauss(r*4.9)*tw*(1.-pinch*.79))));
 float rad=length(uv);
 uv=rot(.85*distortion*(.68+.32*pinch))*uv;
 uv*=1.+(.41+pinch*1.3)*distortion;
 uv+=vec2(.06,-.026)*tw*clamp(delta/.006,-1.,1.)*gauss(r*2.3);
 uv-=vec2(.002,.025)*tw;
 float sr=s(.34,.51,t)*(1.-s(.56,.89,t));
 float hot=gauss((t-1.336)*7.);
 // Dim the sampled farm only. A moving pressure front precedes the luminous edge.
 float front=.038+.84*s(.0,1.54,t);
 float crest=gauss((r-front)*14.)*s(.04,.39,t)*(1.-pinch);
 vec2 radial=screen/max(.0005,r);
 uv+=radial*(.025*crest+.051*tw*gauss((r-.25)*6.)) * bendFX;
 uv=rot(.11*crest*bendFX)*uv;
 vec3 col=sampleWorld(uv,(.89+3.4*pinch)*distortion+sr*.18);
 float shade=s(.0,1.30,t)*(.64+.36*s(.10,.61,r));
 float gray=dot(col,vec3(.2126,.7152,.0722));
 col=mix(col,vec3(gray)*vec3(.44,.62,1.02),shade*.53);
 col*=1.-.84*shade;
 col*=1.-.23*crest;
 // An empty negative-space lens framed by narrow moving filaments.
 float hole=1.-s(aperture,aperture+.003,v);
 hole*=tw*gauss(x*3.4);
 col=mix(col,vec3(.00001,.00007,.00056),hole);
 float len=abs(x)/lengthwise;
 float outer=1.-s(.57,1.03,len);
 float edge=exp(-rim*(322.+370.*pinch));
 float trail=sin((abs(x)*29.-t*10.+1.4*sin(x*17.)))*.5+.5;
 vec3 ice=mix(vec3(.15,.46,.94),vec3(.9,1.1,1.3),trail);
 float ray=gauss(rim*1230.)*1.55+edge*.49+gauss(rim*65.)*.072;
 col+=ice*ray*seed*outer*(.73+hot+.27*trail);
 float hit=gauss((abs(x)-.67*lengthwise)*55.);
 col+=vec3(.32,.77,1.6)*hit*gauss(rim*170.)*(.7+trail)*seed;
 for(int i=0;i<5;i++){
   float h=float(i);
   float sheet=aperture*(1.13+.27*h)+.008*(1.+h)*sin(x*(8.+h)+h+t*(1.+h))*(1.-pinch);
   float strip=gauss((v-sheet)*320./(1.+h*.44))*gauss(len*(1.23+h*.21));
   float flows=pow(n(vec2(x*21.-sign(x)*t*(5.+h),4.1*h)),1.4);
   col+=ice*strip*(.4+.2*hot)*flows*tw*(1.-pinch);
 }
 float streak=gauss((v-.002)*980.)*outer*(.8+1.35*hot);
 col+=vec3(.55,.79,1.1)*pinch*streak;
 col+=vec3(.13,.37,.72)*gauss(v*51.)*gauss(x*2.)*pinch;
 return col;
}
vec3 tidal(vec2 p,float r,float a,float rad,float cut){
 float live=s(4.25,4.95,t);
 float cycle=orbitClock(t)+max(0.,motion-t)*(1.-s(7.72,8.39,t));
 float proximity=(r-rad)/(1.-rad);
 float curve=log(.052+max(0.,r-rad));
 float time=cycle-4.34;
 float spin=(1.72*time+.6*time*time)*speedFX;
 float winding=a-spin+curve*(1.19+1.07*cut)-.5/(r+.20);
 float turbulence=fb(vec2(6.*cos(winding),9.*r+3.*time));
 float ridge=sin(winding+.72*turbulence+.29*sin(3.*a-5.*time+curve));
 float smoke=fb(vec2(4.*r+4.26*time+2.4*turbulence,ridge*9.+.4*turbulence));
 float arc=gauss(ridge*3.7);
 float rim=s(rad*.98,rad+.043,r)*(1.-s(.43,1.11,r));
 vec3 plasma=mix(vec3(.05,.21,.52),vec3(.37,.77,1.08),smoke);
 vec3 result=arc*plasma*sq(smoke)*(.91+1.12*cut);
 // Individual ribbons in a tightening orbit. Different angular velocities expose shear.
 for(int i=0;i<8;i++){
    float k=float(i),h=rand1(k+1.23);
    float front=fract(cycle*(.98+h*.6)+h*7.81);
    float center=.05+.97*(1.-front);
    float head=gauss((proximity-center)*4.);
    float phi=winding+.42*k+2.*h+.37*time*h+.17*turbulence;
    float width=.012+.038*h;
    float v=sin(phi);
    float flare=s(.02,.24,front)*(1.-s(.81,1.,front));
    float bright=gauss(v/width)+.144*gauss(v/(width*4.));
    vec3 gold=mix(vec3(.21,.45,1.),vec3(1.1,.59,.24),step(.83,h));
    result+=gold*bright*head*flare*(.42+smoke);
 }
 // Eddies and short electric arcs illuminate the capture boundary in successive bursts.
 float close=max(.0,r-rad);
 float flow=7.7*time-curve*3.;
 float whirl=fb(vec2(13.*cos(a)+flow,13.*sin(a)+curve*5.+flow*.67));
 float sparks=sin(3.*a-flow+1.8*turbulence)*.5+.5;
 float d=close-.011-.037*sq(sparks+.17)-whirl*.016;
 float flare=pow(sat(sparks),3.)*pow(sat(whirl*1.18),2.);
 float corona=gauss(d*56.)*.62+gauss(d*244.)*2.8+gauss(d*16.)*.23;
 result+=vec3(.48,.72,1.11)*corona*flare*2.1;
 for(int j=0;j<3;j++){
    float w=float(j);
    float phase=time*1.76+w*.38;
    float march=fract(phase);
    float arc=sin(a+4.8*curve+4.4*phase+w*14.+5.*whirl);
    float spark=gauss((close-.53*(1.-march))*18.)*pow(abs(arc),18.)*pow(whirl*1.23,4.);
    result+=vec3(.35,.47,.83)*spark*1.1;
 }
 return result*rim*live;
}
