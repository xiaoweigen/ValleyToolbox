out vec4 color;
uniform sampler2D foldTerrain;
uniform vec2 foldSize,foldOffset;
uniform float foldLow;
float fpHash(vec2 p){
    vec3 h=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
    h+=dot(h,h.yzx+33.33);
    return fract((h.x+h.y)*h.z);
}
float foldedRidge(float u){
    float k=u*19.0;
    float j=floor(k), f=fract(k);
    float torn=mix(rand1(j+41.0),rand1(j+42.0),f)-.5;
    return .035*sin(7.5*u+.2)+.026*sin(18.0*u+1.1)+.054*torn;
}
float foldStar(vec2 v){
    vec2 id=floor(v), f=fract(v)-.5;
    vec2 center=vec2(fpHash(id),fpHash(id+vec2(39.4,21.2)))-.5;
    f-=.65*center;
    float star=step(.91,fpHash(id+vec2(22.2,71.4)));
    return star*(1.-smoothstep(.018,.065,length(f)))*(.28+.72*fpHash(id+vec2(7.,93.)));
}
void main(){
    vec2 raw=(gl_FragCoord.xy-foldOffset)/foldSize;
    if(t<=.065 || t>=1.70){color=vec4(texture(foldTerrain,raw).rgb,1.);return;}
    vec2 uv=vec2(raw.x,.5+flipY*(raw.y-.5));
    float aspect=foldSize.x/foldSize.y;
    float spine=.065+.87*uv.x+foldedRidge(uv.x);
    float y=uv.y-spine;
    float front=mix(-.18,1.23,s(.07,.85,t));
    float reveal=s(-.027,.085,front-uv.x);
    float wake=s(-.041,.083,front-uv.x);
    float closing=s(1.02,1.58,t);
    float shell=(1.-closing)*s(.075,.34,t);
    float contraction=s(1.10,1.53,t);
    float lateralSeal=1.-s(.36-.36*contraction,.53-.32*contraction,abs(uv.x-.48))*contraction;
    float contour=.63+.27*sin(uv.x*8.0-2.2)+.10*sin(uv.x*33.3+2.);
    float flare=.92+.08*cos(uv.x*75.+.9);
    float swell=.87+.18*exp(-sq((t-.77)/.20))+.13*exp(-sq((t-1.07)/.10))*sin(15.*uv.x+.3);
    float a=reveal*shell*(.024+.129*max(.2,contour))*flare*swell*lateralSeal;
    float upper=a*(.57+.12*sin(uv.x*23.+1.));
    float lower=a*(.43+.10*sin(uv.x*27.5-1.));
    float rim=y>=0.?upper:lower;
    float side=y>=0.?1.:-1.;
    float edge=abs(y)-rim;
    float geom=wake*shell;

    // Displace the sampled land itself: two stepped lips shear past one another.
    float lip=exp(-max(edge,0.)*12.5);
    float buckle=exp(-abs(y)*7.1);
    float pull=geom*(.019*buckle+.050*lip);
    float tangent=geom*lip*(.032+.009*sin(uv.x*30.0+2.4));
    vec2 deshift=vec2(side*(pull*.63-tangent)/aspect,-side*(pull+tangent*.40)*flipY);
    float drawBack=s(.83,1.48,t);
    float bow=geom*buckle*.021*drawBack*cos(uv.x*8.6);
    deshift+=vec2(bow/aspect,-side*bow*flipY);
    float stepBand=step(.65,fract(uv.x*17.));
    deshift.x+=side*geom*lip*.010*(stepBand-.33);
    // A brief pressure kick runs ahead of the fault; it acts on real ground pixels.
    float shock=exp(-sq((front-uv.x+.026)/.052))*exp(-sq(y/.152))*s(.14,.22,t)*(1.-s(.73,.9,t));
    deshift+=shock*vec2(-.022/aspect,side*.028*flipY);
    vec3 land=texture(foldTerrain,clamp(raw+deshift,vec2(.001),vec2(.999))).rgb;
    float stress=exp(-sq((abs(y)-.108)/.034))*shock;
    land=mix(land,land*vec3(.68,.76,.90)+vec3(.12,.105,.079),stress*.67);
    float shade=geom*(.08+.18*buckle);
    land=mix(land,land*vec3(.64,.72,.89),shade);

    float hole=reveal*(1.-smoothstep(-.002,.002,edge))*s(.003,.019,a);
    float depth=clamp(.5+.5*y/max(.004,rim),0.,1.);
    float curve=sin(uv.x*8.+depth*2.6+.3)+.27*sin(uv.x*22.-depth*4.+.9);
    float stream=exp(-9.4*abs(depth-.23-.10*curve))+.44*exp(-16.*abs(depth-.73-.09*curve));
    float centerDark=exp(-7.1*abs(depth-.52));
    float helix=uv.x*6.8-t*4.2+depth*3.4;
    float filament=0.;
    for(int j=0;j<3;j++){
        float k=float(j);
        float z=.16+.33*k+.11*cos(helix+k*.62)+.022*sin(helix*4.4+k*2.);
        float streak=exp(-30.*abs(depth-z))+.38*exp(-8.5*abs(depth-z));
        filament+=streak*sq(.5+.5*sin(uv.x*13.5+4.6*k-t*2.));
    }
    vec3 abyss=vec3(.0035,.006,.014)+vec3(.036,.069,.110)*stream*(.70+.30*cos(uv.x*22.-t*3.));
    abyss+=vec3(.043,.083,.127)*filament*(.63+.37*sin(uv.x*9.-t*6.+depth));
    abyss*=1.-.52*centerDark;
    vec2 farGrid=vec2(uv.x*aspect*105.+t*1.65,depth*21.+sin(uv.x*6.));
    abyss+=vec3(.31,.42,.56)*foldStar(farGrid)*(.74-.27*foldLow);
    float fragment=foldStar(vec2(uv.x*aspect*55.+depth*4.,depth*6.+t*2.4));
    abyss+=fragment*vec3(.32,.25,.17)*(1.-centerDark*.63)*.48;

    float fine=max(1./foldSize.y,.00065);
    float rough=.38+.62*pow(.5+.5*cos(267.*uv.x+1.7*sin(33.*uv.x)),3.);
    float brightTip=exp(-sq((front-uv.x-.025)/.076));
    float rimGlow=exp(-abs(edge)/(.008+.011*max(.15,contour)))*reveal*shell*s(.004,.021,a);
    float brightEdge=exp(-abs(edge)/(.0016+fine))*reveal*shell*s(.004,.021,a);
    float thread=.42+.58*(.5+.5*sin(uv.x*17.5+side*1.25));
    vec3 steel=mix(vec3(.21,.39,.67),vec3(.52,.66,.77),thread);
    vec3 warm=vec3(.55,.33,.16);
    steel=mix(steel,warm,.27*sq(sq(sin(uv.x*12.6+side*.95))));
    vec3 result=mix(land,abyss,hole);
    // A few broken terrain slivers retain their original colors as they fold into depth.
    for(int j=0;j<6;j++){
        float k=float(j),u0=.11+.145*k+.030*sin(k*19.);
        float phase=s(.31+.044*k,.91+.041*k,t);
        float fade=s(.13+.055*k,.31+.055*k,t)*(1.-s(1.06+.017*k,1.43,t));
        float sig=j%2==0?1.:-1.;
        float shift=(uv.x-u0)*aspect;
        float yy=sig*(y-a*(.40-.35*phase));
        vec2 tile=rot(.34*sig+phase*.82)*vec2(shift,yy);
        float l=.027+.016*rand1(k+31.);
        float b=.009+.010*rand1(k+42.);
        float mask=1.-s(.86,1.,abs(tile.x/l)+abs(tile.y/b+.19*(tile.x/l)));
        vec2 sampleP=vec2(u0+tile.x/aspect,raw.y+flipY*sig*(a*.83+.028)+tile.y*.49*flipY);
        vec3 plate=texture(foldTerrain,clamp(sampleP,.002,.998)).rgb*vec3(.44,.53,.67);
        result=mix(result,plate+steel*.17,mask*hole*fade*(1.-.52*phase));
    }
    result+=steel*(rimGlow*.44+brightEdge*(.44+.49*rough))*(.78+.41*brightTip);
    // Hairline forks remain attached to the lip rather than becoming floating streamers.
    for(int i=0;i<4;i++){
        float x0=.17+.192*float(i);
        float dx=uv.x-x0;
        float forkSide=i%2==0?1.:-1.;
        float travel=forkSide*dx;
        float localTip=s(0.,.026,front-x0);
        float lengthK=.079+.012*float(i%3);
        float branchY=forkSide*(a*.50+travel*(.52+.16*float(i%2))+.011*sin(travel*70.));
        float branch=exp(-abs(y-branchY)/(.0013+fine))*s(0.,.012,travel)*(1.-s(lengthK*.64,lengthK,travel));
        result+=steel*branch*localTip*shell*.31;
    }
    float needle=exp(-sq((front-uv.x)/.032))*exp(-abs(y)/.0085)*shell*.40;
    float snap=s(1.47,1.54,t)*(1.-s(1.55,1.66,t));
    float pinch=exp(-sq((uv.x-.49)/.094))*exp(-abs(y)/.006);
    result+=steel*needle+vec3(.36,.48,.67)*snap*pinch*.28;
    color=vec4(clamp(result,0.,1.),1.);
}