in vec2 st;in vec3 energy;out vec4 outCol;
void main(){
 float power=exp(-4.35*st.y*st.y)*smoothstep(0.,.84,st.x)*(1.-smoothstep(.8,1.,st.x));
 outCol=vec4(energy*power,0.);
}
