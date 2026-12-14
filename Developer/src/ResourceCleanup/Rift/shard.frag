in vec3 pos;
in vec3 original;
in float strength;
flat in vec4 params;
out vec4 outCol;
uniform sampler2D noiseTex;
uniform sampler2D terrain;
float N(vec2 p){return textureLod(noiseTex,p/256.,0.).r;}
float ridges(vec2 p){
 float accum=0.,w=.54;
 for(int i=0;i<5;i++){
   accum+=w*abs(2.*N(p)-1.);
   p=rot(.77)*p*2.19;w*=.53;
 }
 return accum;
}
void main(){
 vec2 u=(gl_FragCoord.xy-.5*res)/res.y+jitter(t);
 float r=length(u);
 if(r<eventSize(t)*.995 && t>1.48)discard;
 vec3 norm=cross(dFdx(pos),dFdy(pos));
 vec3 normal=norm/max(length(norm),1e-13);
 vec2 v=original.xy;
 float time=params.z;
 float hot=s(-.032,.125,time);
 float noise=ridges(v*10.);
 float h=ridges(v*54.+noise*.84);
 vec3 litDir=normalize(vec3(-pos.xy, .2-pos.z));
 float lit=.26+.74*sat(dot(normal,normalize(vec3(-.5,.72,.38))));
 float under=sat(dot(normal,litDir));
 vec3 basalt=mix(vec3(.005,.01,.021),vec3(.074,.116,.15),sq(sat(h*.95+noise*.6-.28)));
 basalt*=lit*(.68+.7*params.x)*(1.-.69*hot);
 float seam=abs(strength);
 float fw=clamp(fwidth(strength),.001,.3);
 float edge=1.-s(.0,fw*1.65+.012,seam);
 vec2 mapUV=sourceUV(original.xy);
 vec3 vista=texture(terrain,mapUV).rgb;
 vista*=vista*vec3(.47,.57,.70);
 float vanish=1.-s(.7,.99,params.w);
 float ion=s(4.46,7.5,t);
 float litface=sat(abs(normal.z));
 float face=step(.0,strength);
 vec3 col=basalt*.26+mix(vec3(.009,.019,.034),vista,.86)*face*(.42+litface);
 vec3 edgecolor=mix(vec3(.41,.76,1.),vec3(.98,.56,.19),params.y);
 float flash=blast(t,1.714)+.52*blast(t,3.4)+.55*blast(t,4.72);
 col+=edgecolor*(under*under*.11+.005+edge*(.19+2.2*flash+.26*ion))*(.34+.81*params.x);
 col+=vec3(.84,.94,1.3)*pow(litface,73.)*hot*.16;
 col+=vec3(.4,.63,.93)*pow(1.-litface,6.)*hot*.15;
 outCol=vec4(clamp(col*vanish,vec3(0.),vec3(32.)),1.);
}
