#version 300 es
precision highp float;
uniform vec2 res,ptr;
uniform float sec,progress;
uniform sampler2D map;
out vec4 frag;
#define S smoothstep
#define sat(x) clamp(x,0.,1.)
const float pi=3.14159265;
const mat2 rot=mat2(.8,.6,-.6,.8);
float sq(float a){return a*a;}
float hash(vec2 x){return fract(52.982*fract(dot(x,vec2(.06711,.005837))));}
float n(vec2 p){
  vec2 u=fract(p);u=u*u*(3.-2.*u);
  return textureLod(map,(floor(p)+u+.5)/512.,0.).x;
}
float fb(vec2 p){
  float a=.53*n(p);p=rot*p*2.07+4.;
  a+=.26*n(p);p=rot*p*2.1+5.;
  a+=.13*n(p);p=rot*p*2.2+21.;
  a+=.064*n(p);p=rot*p*2.16;
  return a+.032*n(p);
}
float ridged(vec2 p){
 float f=0.,a=.5;
 for(int i=0;i<6;i++){
   f+=a*(1.-abs(2.*n(p)-1.));p=rot*p*2.21-19.;a*=.5;
 }
 return f;
}
vec3 ice=vec3(.43,.71,.74),sun=vec3(1.,.86,.59);
float wave(vec2 uv){
 vec2 p=uv*vec2(1.,3.9);float a=.58;float f=0.;
 for(int i=0;i<5;i++){
  p+=vec2(n(p*.7),n(p*.5-6.))*.7;
  float v=n(p+vec2(.34,.56)*sec)+.67*n(p*.87-vec2(.28,.51)*sec);
  f+=a*pow(abs(v-.77),.79);
  p=rot*p*2.17+8.;a*=.47;
 }
 return f;
}
vec3 sea(vec2 q,vec2 screen,float R,float focus,float fly){
 // Camera-space ray to the wave field, with perspective-correct ray differentials.
 vec3 ray=normalize(vec3(screen.x,-screen.y,-1.16));
 float travel=.98/max(.0001,-ray.y);
 vec3 p=travel*ray; vec2 xz=p.xz+vec2(0.,-2.8*fly-.19*sec);
 float ds=clamp(travel*.001,.002,.1);
 float h=wave(xz),a=wave(xz+vec2(ds,0.)),b=wave(xz+vec2(0.,ds));
 vec3 norm=normalize(vec3(h-a,ds*6.,h-b));
 vec3 ref=reflect(ray,norm);
 float rough=1.-exp(-screen.y*4.);
 float churn=ref.y+ray.y;
 vec2 s=q+vec2((ref.x-ray.x)*.43,-churn*.21)*(.06+.94*rough);
 float trail=exp(-abs(s.x)/(R*.85));
 float rim=length(s)/R;
 float sky=pow(max(0.,norm.y+.06),10.);
 float sunpath=exp(-sq((rim-1.)*16.));
 vec3 base=vec3(.009,.033,.042)+vec3(.054,.118,.123)*sky*.44;
 base+=ice*(.025+.14*trail)*pow(max(0.,1.+churn*.76),3.)*(1.-rough*.56);
 base+=mix(sun,ice,.3)*(sunpath+.21*exp(-abs(rim-1.)*5.)+.27*trail)*(.35+.9*pow(sat(ref.y),2.))*S(-.26,.32,ref.y);
 base+=vec3(.73,.71,.58)*sq(trail)*pow(sat((churn+.05)*1.71),5.)*(.13+.83*h);
 base*=mix(.25,1.,S(-.43,.25,churn))*(1.-rough*.47);
 return mix(base,vec3(.14,.23,.24)+sun*.46*trail,exp(-screen.y*74.));
}
vec3 iris(vec2 q,float k,float pupil){
 float d=length(q);
 vec2 u=q/max(.001,d);
 float ang=atan(q.y,q.x);
 float v=fb(u*5.7);
 float ring=.555+.113*(v-.5)+.058*(fb(u*52.)-.52);
 float r=d+.027*(v-.5)*sin(12.*d)+.004*n(q*92.);
 float x=(r-pupil)/(1.-pupil);
 float shear=.045*fb(u*14.+d*4.)+.15*sin(5.3*x+v)+.008*sin(d*21.+v*15.);
 vec2 w=u+vec2(u.y,-u.x)*shear;
 float fibre=fb(w*114.+r*6.);
 float cord=ridged(w*40.+r*3.6);
 float tuft=fb(w*17.+r*4.);
 float thin=n(415.*w+r*7.);
 float ray=(.53*fibre+.34*cord+.17*thin);
 float knots=fb(q*vec2(11.,9.)+tuft*1.42);
 float edge=exp(-abs(r-ring)*37.);
 float ember=exp(-abs(r-pupil)*7.);
 float ringlets=pow(n(vec2(r*55.+2.*v,ang*3.)),4.)*S(.58,.94,d);
 float pattern=sat((ray-.43)*2.7+(tuft-.43)*.78+.23*edge+.25*(knots-.5)+ringlets*.25);
 vec3 base=mix(vec3(.015,.07,.076),vec3(.32,.67,.62),sat(1.17*pattern));
 base+=vec3(.98,.91,.71)*pow(pattern,3.5)*.73;
 base=mix(base,vec3(.98,.56,.19)*(.15+pattern*1.52),sat(edge*.37+ember*1.1+S(.58,.64,tuft)*.14));
 base+=.13*ice*edge+.06*sun*sq(thin);
 base*=.71+.55*knots;
 base*=.37+.63*S(pupil,pupil+.043,r);
 base*=1.-.95*S(.82,.997,d+.045*(tuft-.5));
 base+=.07*ice*exp(-abs(d-.974)*104.);
 base=mix(vec3(.002,.009,.011),base,S(pupil-.005,pupil+.009,r));
 return base;
}
void main(){
 vec2 uv=gl_FragCoord.xy/res;
 float aspect=res.x/res.y;
 vec2 ar=vec2(aspect,1.);
 float u=progress,time=sec;
 float wide=S(.81,1.27,aspect);
 float travel=S(.035,.7,u);
 float awaken=S(.09,.39,u);
 float dive=S(.465,.792,u);
 float end=S(.732,.952,u);
 vec2 mouse=ptr*vec2(1.,-1.);
 float R=mix(min(.265,.359*aspect),min(.395,.482*aspect),travel);
 float mz=1.+9.1*pow(dive,3.75);
 R=R*mz;
 vec2 origin=mix(vec2(mix(.5,.683,wide),mix(.612,.55,wide)),vec2(.5,.588),S(.15,.59,u));
 float horizon=mix(.293,.265,wide)-.238*travel-.96*dive;
 vec2 center=origin+.016*mouse*(1.-dive);
 vec2 screen=(uv-vec2(.5,horizon))*ar;
 vec2 q=(uv-center)*ar/R;
 float r=length(q);
 vec2 dir=q/max(r,.001);
 float d=abs(r-1.);
 float fog=fb((uv*ar-.6)*vec2(3.5,6.)+vec2(time*.023,0.)+ptr*.06);
 float storm=fb((uv*ar)*vec2(2.5,7.5)+.8*fog+vec2(time*.018,0.));
 float dusk=exp(-max(screen.y,0.)*6.);
 vec3 c=mix(vec3(.003,.013,.028),vec3(.105,.225,.239),storm)*(.6+dusk*2.);
 c+=ice*.056*fog;
 c+=mix(ice,sun,.45)*dusk*.33;
 float dust=n((uv*ar-mouse*.002)*700.);
 c+=vec3(.58,.78,.83)*S(.951,.999,dust)*.53*S(.4,.73,uv.y);
 float outer=exp(-d*2.);
 float solar=fb(dir*22.+.22*time+r*4.);
 float ash=fb(dir*5.-time*.05+r*1.25);
 float twirl=.22*ash+.48*solar+.30*fb(dir*173.+r);
 float blaze=exp(-d*(7.8-6.*twirl));
 vec3 haze=mix(ice*1.11,sun,S(.24,.97,ash));
 c+=haze*(.48*outer+.89*blaze)*(.24+.81*twirl+.36*storm);
 c+=haze*.13*sq(twirl)*exp(-d*.7);
 vec3 black=vec3(.006,.018,.021)+ice*sq(r)*(.03+.08*ash);
 vec2 eye=q-(mouse*.064+.025*vec2(sin(time*.42),cos(time*.62)))*(1.-dive);
 float pupil=.88-.56*awaken+.016*sin(time*1.4)+dive*.069;
 if(r<1.008){
   vec3 lumen=iris(eye,awaken,pupil);
   vec3 body=mix(black,lumen,S(.05,.64,awaken)*(1.-S(.935,1.,r)));
   vec2 spec=q-vec2(-.21,.26)+mouse*.06;
   float specular=.43*exp(-length(spec*vec2(.45,1.))*9.)+1.6*exp(-length(spec)*77.);
   float glint=exp(-abs(length(q+vec2(.07,-.09))-.67)*96.)*S(.25,.66,q.y)*.64;
   body+=ice*(specular+glint)*awaken*(1.-dive);
   c=mix(c,body,1.-S(.992,1.002,r));
 }
 float filament=.014*(fb(dir*60.+time*.1+r*7.)-.52);
 float diamond=length(q-vec2(-.757,.654));
 c+=mix(sun,vec3(.65,.92,1.),awaken)*((1.2+.78*twirl)*exp(-abs(r-1.+filament)*241.)+.5*exp(-d*39.)+.148*exp(-d*9.))*(1.-.7*awaken);
 c+=sun*(1.7*exp(-diamond*13.)+1.6*exp(-diamond*60.)+.48*exp(-diamond*3.))*(1.-awaken);
 c+=sun*.27*exp(-abs(q.y-.654)*260.)*exp(-abs(q.x+.757)*2.)*(1.-awaken);
 float smoke=fb((uv*ar+vec2(.012*time,0.)-ptr*.017)*vec2(4.,25.)+storm*vec2(.3,1.8));
 float mist=S(.26,.815,smoke)*(1.-S(.06,.55,screen.y))*(1.-dive);
 c=mix(c,vec3(.021,.085,.104)+haze*blaze*.734,mist*.82);
 c+=vec3(.094,.122,.127)*dusk;
 if(screen.y>0.&&screen.y<.32){
 for(int j=0;j<3;j++){
  float l=float(j);
  float offset=(uv.x-.5)*aspect-.027*mouse.x*(1.+l);
  float terrain=ridged(vec2(offset*(2.8+l)+l*5.73+u*.21,l+2.93));
  float ridge=(terrain*.31-.062)*S(.07,.77,abs(uv.x-center.x))* (1.-.29*l);
  c=mix(c,mix(vec3(.054,.102,.124),sun*.5,blaze*.65)+.005*l, (1.-S(ridge-.001,ridge+.001,screen.y))*(.41+l*.26));
 }
 }
 if(screen.y<=0.){
   c=sea((uv-vec2(center.x,2.*horizon-center.y))*ar,vec2(screen.x,-screen.y),R,awaken,travel*3.);
 }
 c*=1.-.81*wide*(1.-S(.03,.55,uv.x))*(1.-S(.11,.37,u));
 c*=1.-.52*(1.-wide)*(1.-S(.07,.39,uv.y));
 c*=1.-.46*(1.-S(.02,.24,uv.y));
 c*=1.-.45*S(.25,.76,length(uv-.5));
 c=c/(1.+.34*c);
 c=mix(c,vec3(.003,.009,.012),S(.71,.752,u));
 if(u>.605){
  float gate=S(.605,.68,u)*(1.-S(.865,.985,u));
  vec2 v=(uv-.5)*ar;
  float dist=length(v);
  float angle=atan(v.y,v.x)/6.283+1.;
  for(int k=0;k<4;k++){
    float j=float(k);
    vec2 polar=vec2(angle*(367.+j*161.),log(dist+.0001)*3.3-(u-.65)*(81.+j*10.)-time*.38+j*5.);
    vec2 cell=floor(polar);
    float seed=hash(cell);
    vec2 dif=fract(polar)-.5;
    dif.y*=1.5+7.*seed;
    float ray=max(.0,1.-length(dif)*2.15);
    c+=mix(ice,sun,seed)*ray*ray*gate*S(.02,.29,dist)*(.37+seed*.98)*step(.34,seed);
  }
  c+=gate*ice*.17*exp(-abs(dist-.37)*5.)*(.6+.4*fb(v*9.+time*.1));
 }
 if(end>0.){
  vec2 v=(uv-vec2(.5,.5))*ar;
  float l=length(v);
  float rad=(.245+.51*end)*mix(.58,1.,wide);
  float a=abs(l-rad);
  float halo=exp(-a*10.);
  vec2 vdir=v/max(.0001,l);
  float fire=fb(vdir*7.+l*1.7+sec*.046);
  float f=fb(vdir*89.+l*1.2+.15*sec);
  c+=end*mix(ice,sun,fire)*((.17*halo+1.2*exp(-a*540.)+.18*exp(-a*71.))*(.18+fire*.95)+.034*exp(-a*5.))*(.18+.84*f);
  c+=end*ice*pow(dust,36.)*.36;
 }
 c=pow(max(c,vec3(0.)),vec3(.92,.93,.93));
 c+=(hash(gl_FragCoord.xy)-.5)*.037;
 frag=vec4(c,1.);
}
