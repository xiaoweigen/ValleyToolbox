out vec4 color;
uniform sampler2D scene,terrain;
uniform vec2 outputSize,offset;
void main(){
 vec2 rawUV=(gl_FragCoord.xy-offset)/outputSize;
 vec2 uv=.5+(rawUV-.5)/riftCanvas;
 float aperture=1.;
 if(riftCanvas<.99){
   aperture=1.-s(.69,1.,length((uv-.5)*2.));
   if(aperture<=.001){color=vec4(texture(terrain,rawUV).rgb,1.);return;}
 }
 uv.y=.5+flipY*(uv.y-.5);
 vec2 p=uv-.5;
 float impact=blast(t,1.678)+.54*blast(t,3.4)+.71*blast(t,4.725)+blast(t,8.55)*release(t);
 vec3 hdr=textureLod(scene,uv,0.).rgb;
 float warp=impact*.014*sat(length(p)*1.72);
 hdr.r=textureLod(scene,uv-p*warp,0.).r;
 hdr.b=textureLod(scene,uv+p*warp,0.).b;
 if(impact>.008){
   vec3 blur=vec3(0);
   for(int j=0;j<9;j++)blur+=textureLod(scene,uv-p*(float(j)*warp*.88),0.).rgb;
   hdr=mix(hdr,blur/9.,impact*.9);
 }
 vec3 bloom=vec3(0);
 for(int i=1;i<9;i++){
   float level=float(i);
   vec2 k=exp2(level)*.46/res;
   vec3 blur=textureLod(scene,uv+k,level).rgb+textureLod(scene,uv-k,level).rgb
            +textureLod(scene,uv+vec2(k.x,-k.y),level).rgb+textureLod(scene,uv+vec2(-k.x,k.y),level).rgb;
   bloom+=.25*blur*mix(.041,.066,s(2.,8.,level));
 }
 vec2 q=(uv-.5)*res/res.y+jitter(t);
 float shadow=(1.-s(.83,1.04,length(q)/max(.0002,eventSize(t))))*s(.015,.04,eventSize(t));
 hdr+=bloom*vec3(.87,.93,1.08)*mix(.78,.009,shadow);
 hdr=mix(hdr,hdr*vec3(.42,.49,.73),shadow*(1.-s(.012,.15,hdr.r)));
 hdr*=.81;
 float windup=gauss((t-1.567)*24.)+.92*gauss((t-4.622)*20.)+.88*gauss((t-8.41)*12.);
 hdr*=1.-.91*windup;
 // The singularity retains the accumulated light while the periphery goes dark.
 if(t>7.9 && t<8.55){
   float k=envelope(t);
   float hot=s(8.09,8.38,t)*(1.-release(t));
   float r=length(q);
   float size=.0044+.011*k+.005*s(8.45,8.5,t);
   float bead=gauss(r/size)*6.4+.66*gauss(r/(size*2.4));
   float halo=.12*gauss(r/.050)+.020*gauss(r/.122);
   hdr+=hot*(vec3(1.,.89,.68)*bead+vec3(.39,.64,1.16)*halo);
 }
 float detonate=gauss((t-1.679)*27.)+.45*gauss((t-4.748)*26.)+.8*gauss((t-8.53)*29.)*s(8.486,8.53,t);
 hdr+=vec3(1.,.88,.78)*detonate*(.51+1.88*gauss(length(q)*2.5));
 // Resonance retains the original strong release; only the periphery darkens before it.
 float rr=length(q);
 if(riftStyle>.5 && riftStyle<1.5)
   hdr=mix(hdr,vec3(.001,.002,.005),.50*s(8.06,8.34,t)*(1.-s(8.40,8.50,t))*s(.07,.44,rr));
 // Void sweeps the map inward, holds a dark core, then restores from the outside inward.
 float voidBlend=0.,back=0.;
 if(riftStyle>1.5 && t>4.7){
   vec3 empty=vec3(.002,.004,.009)+vec3(.002,.005,.012)*exp(-rr*rr*5.);
   float drawIn=s(4.7,7.08,t);
   float border=mix(1.14,0.,drawIn);
   float edge=.026*sin(3.*atan(q.y,q.x)+t*1.3)*sin(PI*drawIn);
   voidBlend=max(s(border-.09,border+.13,rr+edge),s(6.40,7.10,t))*s(4.7,5.22,t);
   if(t<8.10){
      float u=s(5.90,7.84,t);
      float radius=mix(.099,.061,u)*scaleFX;
      float a=atan(q.y,q.x);
      vec2 disk=rot(-.23)*q;
      float arc=gauss((length(disk*vec2(.72,4.25))-radius)*135.);
      arc*=s(radius*.91,radius*1.2,abs(disk.x))*s(radius*.92,radius*1.07,rr);
      empty=mix(empty,vec3(.001,.002,.004),1.-s(radius-.002,radius+.001,rr));
      empty+=vec3(.10,.26,.56)*(gauss((rr-radius)*480.)+.25*gauss((rr-radius)*90.))
                *(.58+.29*cos(2.*a+t*.56))*s(5.9,6.82,t);
      empty+=vec3(.12,.27,.48)*arc*.68*s(5.9,6.82,t);
   }else{
      float d=t-8.10;
      float a=atan(q.y,q.x);
      float front=.02+2.10*d+.014*sin(3.*a-d*5.)+.009*sin(7.*a+d*5.);
      empty+=vec3(.23,.47,.95)*(gauss((rr-front)/( .010+.027*d))+.30*gauss((rr-front)/(.042+.033*d)))*(1.-s(.27,.84,d))*(.72+.23*sin(a*2.));
      empty+=vec3(1.,.84,.66)*gauss(rr/(.038+.14*min(.25,d)))*exp(-d*12.);
      float backU=s(.85,1.49,d);
      back=max(s(mix(1.16,-.09,backU)-.09,mix(1.16,-.09,backU)+.09,rr),s(1.33,1.49,d));
   }
   hdr=mix(hdr,empty,voidBlend);
 }
 vec3 c=clamp((hdr*(2.51*hdr+.03))/(hdr*(2.43*hdr+.59)+.14),0.,1.);
 c=pow(c,vec3(1./2.2));
 float weight=s(.0,.57,t)*(1.-s(8.82,9.58,t));
 if(riftStyle>1.5 && t>4.7)weight=mix(weight,1.-back,voidBlend);
 color=vec4(mix(texture(terrain,rawUV).rgb,c,weight*aperture),1.);
}
