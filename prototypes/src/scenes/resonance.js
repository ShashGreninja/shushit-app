import * as T from 'three'
import raw from './face.obj'
// The microphone: a face breaks apart, turns into a ring of sound and settles as a microphone
export function resonance(canvas){
const MODEL=raw.split('\n').filter(x=>x.startsWith('v ')||x.startsWith('f ')).join('\n')
const renderer=new T.WebGLRenderer({canvas,antialias:true,alpha:false}),cam=new T.Camera(),scene=new T.Scene()
let seed=1237
const random=()=> (seed=seed*16807%2147483647)/2147483647, V=(...a)=>new T.Vector3(...a),tau=2*Math.PI,{sin,cos,PI}=Math
let pts=[],faces=[]
for(let row of MODEL.split('\n')){
let [key,...ar]=row.trim().split(/\s+/)
if(key==='v'){let [x,y,z]=ar.map(Number)
pts.push(V(x*.109,(y+.49)*.106,(z-3.65)*.12))}
if(key==='f')faces.push(ar.map(i=>parseInt(i)-1))
}
// Loop subdivision maintains smooth transitions along lips, eyelids and bridge.
for(let k=0;k<3;k++){
let adj=pts.map(()=>new Set()),edge=new Map(),next=[],out=pts.map(v=>v.clone())
function mid(a,b,c){
adj[a].add(b);adj[b].add(a)
let key=Math.min(a,b)*65536+Math.max(a,b)
let h=edge.get(key)
if(!h){h={a,b,c,ix:out.length};edge.set(key,h);out.push(pts[a].clone().lerp(pts[b],.5))}
else{h.d=c;out[h.ix].multiplyScalar(.75).addScaledVector(pts[h.c],.125).addScaledVector(pts[c],.125)}
return h.ix
}
for(let [a,b,c] of faces){let i=mid(a,b,c),j=mid(b,c,a),l=mid(c,a,b);next.push([a,i,l],[b,j,i],[c,l,j],[i,j,l])}
let boundary=pts.map(()=>[])
for(let {a,b,d} of edge.values())if(d===undefined){boundary[a].push(b);boundary[b].push(a)}
adj.forEach((set,i)=>{
if(boundary[i].length===2)set=boundary[i]
let n=set.size||set.length,w=n===2?.125:n===3?.1875:.375/n
out[i].multiplyScalar(1-w*n);set.forEach(j=>out[i].addScaledVector(pts[j],w))})
pts=out;faces=next
}
let norm=pts.map(()=>V())
for(let [a,b,c] of faces){let n=pts[b].clone().sub(pts[a]).cross(pts[c].clone().sub(pts[a])).normalize()
for(let i of [a,b,c])norm[i].add(n)}
norm.forEach(v=>v.normalize())
const attr={position:[],normal:[],center:[],param:[],mic:[],micData:[]}
let rows=faces.length/2
let nf=0
for(let i=128;i<300;i++)if(rows%i===0){nf=i;break}
if(!nf)nf=449
let cells=Math.ceil(rows/nf)
console.log('mesh',nf,cells,faces.length)
function lathe(u,v){
let r=.452,h
if(v>.76){let a=(v-.76)/.24*PI*.5;r*=cos(a);h=.424+.452*sin(a)}
else if(v>.415){h=-.3+(v-.415)/.345*.724}
else if(v>.34){let a=(v-.34)/.075*PI*.5;h=-.3-.147*cos(a);r=.275+.177*sin(a)}
else{h=-1.8+v/.34*1.353;r=.275-.027*Math.min(1,Math.max(0,-.52-h))}
let a=u*tau
return [sin(a)*r,h,cos(a)*r]
}
for(let i=0;i<faces.length;i++){
let f=faces[i],m=V(),rn=[random(),random(),random()]
for(let v of f)m.add(pts[v]);m.multiplyScalar(1/3)
let k=i>>1,u=k%nf,v=Math.floor(k/nf)
for(let j=0;j<3;j++){
let a=f[j]
attr.position.push(...pts[a].toArray());attr.normal.push(...norm[a].toArray())
attr.center.push(...m.toArray());attr.param.push(...rn)
let q=i%2?[1,3,2][j]:[0,1,2][j],lon=(u+(q%2))/nf,lat=(v+(q>>1))/cells
attr.mic.push(...lathe(lon,lat));attr.micData.push(lon,lat,random()*.03)
}
}
const uniforms={time:{value:0},p:{value:0},aspect:{value:1},mobile:{value:0},pointer:{value:new T.Vector2()},dpi:{value:1}}
const fn=`
uniform float time,p,aspect,mobile,dpi;
uniform vec2 pointer;
float hash(vec2 v){return fract(52.982*fract(dot(v,vec2(.06711056,.00583715))));}
mat2 rot(float a){return mat2(cos(a),sin(a),-sin(a),cos(a));}
float sm(float a,float b,float x){return smoothstep(a,b,x);}
float finish(){return sm(.61,.90,p);}
vec2 anchor(){
return mix(vec2(aspect*.43,.008),vec2(0.,.337),mobile);
}
float sizeF(){return mix(1.,min(.552,aspect*1.1),mobile);}
vec3 face(vec3 a,bool pt){
a.xz=rot(.705-.78*sm(.015,.36,p)+.3*sm(.36,.6,p)+.036*sin(time*.8)+pointer.x*.14)*a.xz;
a.yz=rot(.086+pointer.y*.12+.16*sm(.04,.33,p))*a.yz;
a.xy=rot(-.11+.33*sm(.02,.46,p))*a.xy;
if(pt){a.x+=.023;a.xy*=sizeF()*(.842+.26*sm(.01,.39,p));a.xy+=anchor();}
return a;
}

vec3 toMic(vec3 a,bool pt){
if(pt&&mobile>0.&&a.y<-.85){
float ratio=sm(.85,1.8,-a.y);
a.y=-.85+(a.y+.85)*.172;
a.xz*=1.-pow(ratio,46.);
}
a.xz=rot(.32-.32*finish()+.02*sin(time)+pointer.x*.24)*a.xz;
a.yz=rot(-.12-.12*cos(time*.6)+pointer.y*.18)*a.yz;
a.xy=rot(.22+.51*(1.-finish()))*a.xy;
if(pt){a.xy*=mix(1.1,min(.509,aspect*1.08),mobile)*(1.11-.11*sm(.82,1.,p));a.xy+=anchor()+mix(vec2(.03,-.06),vec2(.009,.052),mobile);}
return a;
}
vec4 clip(vec3 a){return vec4(a.x/aspect,a.y,-a.z*.1,1.);}
`
function material(v,f,opt={}){
return new T.ShaderMaterial({uniforms,vertexShader:fn+v,fragmentShader:fn+f,...opt})}
function make(geo,mat,order,ctor=T.Mesh){
let obj=new ctor(geo,mat);obj.frustumCulled=false;obj.renderOrder=order;scene.add(obj)
}
make(new T.PlaneGeometry(2,2),material(`varying vec2 v;void main(){v=position.xy;gl_Position=vec4(position.xy,.98,1.);}`,`
varying vec2 v;
void main(){
vec2 w=vec2(v.x*aspect,v.y),a=w-anchor();
float f=finish();
float d=length(a-vec2(.022,.032)*sizeF())/sizeF();
vec3 ink=vec3(.04,.036,.035)+vec3(.192,.027,.011)*exp(-d*d*.52);

float halo=.752+.034*sin(time*.42)+.18*sm(.18,.47,p)-.28*f;
float inside=1.-sm(halo-.002,halo+.002,d);
float edge=pow(max(0.,1.-abs(d-halo)*5.),3.);
vec3 red=mix(vec3(.93,.10,.046),vec3(1.,.47,.15),clamp(.39+.65*a.y/sizeF()+edge*.21,0.,1.));
vec3 bone=vec3(.937,.907,.853)-.072*d*.35;
vec3 bg=mix(ink,bone,f);
bg=mix(bg,red,inside);

bg+=edge*vec3(.074,.018,.0);
float iris=sm(.235,.47,p)*(1.-sm(.56,.79,p));
float az=atan(a.y,a.x);
float noise=sin(az*227.+3.*d+.61*cos(az*72.+time)+sin(d*24.));
vec3 gaze=vec3(.021,.013,.01)+pow(max(0.,1.-abs(d-.355)*1.85),2.)*vec3(1.,.157,.036)*sm(.31,.356,d)*(.76+.24*noise);
gaze+=pow(max(0.,1.-abs(d-.348)*68.),4.)*vec3(1.,.61,.23);
bg=mix(bg,gaze,iris);

float grain=(hash(gl_FragCoord.xy)-.5)*.043;
gl_FragColor=vec4(bg+grain,1.);
}`,{depthWrite:false}),-5)
const geo=new T.BufferGeometry()
for(let [key,data] of Object.entries(attr))geo.setAttribute(key,new T.Float32BufferAttribute(data,3))
const vary=`varying vec3 N,L,C,D;varying vec4 B;`
make(geo,material(vary+`
attribute vec3 param,center,mic,micData;
void main(){
float band=floor((center.y+.21*center.x)*32.);
float rand=hash(vec2(band,2.1));
float opening=sm(.01,.27,p);
float cut=sm(.389,.91,center.y+.11*center.x)*.97+sm(.51,.91,abs(center.x));
float initial=max(0.,min(1.,cut*1.60+param.z*.89-1.19));
float melt=sm(.14,.23,p)*.145+sm(.23,.48,p)*.85;
float flight=sm(.0,.49,melt-.37+.37*param.y+cut*.15);
float arrival=sm(.51+.18*param.x,.76+.14*param.x,p);
float chaos=max(initial*(1.-opening*.41),flight);
vec3 a=face(position,true);
a.xy+=vec2((.001+.061*opening)*sin(band*4.)*(.22+cut),.0)*sizeF();
a.xy+=sizeF()*.053*opening*vec2(1.5*cos(band+time*.2),sin(band*6.));
float angle=param.x*6.283+10.*p+3.9*param.z+.24*time;

float b=.37+pow(param.y,1.48)*.50+.08*sin(angle*5.+time*.7+param.y*6.)*param.y+.44*pow(param.z,3.);

vec3 torus=vec3(b*cos(angle),b*sin(angle),param.z-.5);
torus.xy*=sizeF();torus.xy+=anchor();
vec3 tri=position-center;
tri.xy=rot(5.*p+param.y*9.)*tri.xy;
tri.yz=rot(13.*p+param.z*9.)*tri.yz;
tri.xy*=vec2(.99+.86*param.y,.17+.20*param.y);tri.xy=rot(angle+1.35)*tri.xy;torus+=tri;
torus.y+=sizeF()*.054*sin(angle*3.+param.y*1.1+time*.28)*sm(.28,.53,p);
torus.z+=.6*sin(angle+param.y);
a=mix(a,torus,chaos);
L=mix(a,toMic(mic,true),arrival);
N=face(normal,false);D=mic;C=position;
B=vec4(chaos,arrival,param.y,micData.x);
gl_Position=clip(L);
}`,vary+`
void main(){
vec3 fnorm=normalize(cross(dFdx(L),dFdy(L)));
vec3 n=normalize(mix(normalize(N),fnorm,.14+B.x*.82));
vec3 key=normalize(vec3(-.68,.74,.34));
float shade=pow(clamp(.5+.5*dot(n,key),0.,1.),1.94);
float rim=pow(1.-abs(n.z),4.);
float noise=hash(gl_FragCoord.xy)-.5;
vec3 col=mix(vec3(.04,.021,.018),vec3(1.06,.995,.865),shade);
col+=vec3(.84,.15,.04)*pow(max(0.,dot(n,normalize(vec3(.72,.54,-.44)))),3.)+.16*rim;
col+=.18*pow(max(0.,dot(n,normalize(vec3(-.42,.57,.71)))),44.);
col*=1.-.76*sm(.5,.91,C.y+abs(C.x)*.33);

float xeye=(abs(C.x)-.343)*7.12;
float yeye=C.y-.327-.013*xeye;
float eyelid=abs(yeye)*24.+xeye*xeye;
float iris=1.-sm(.089,.116,length(vec2(abs(C.x)-.343,yeye*1.35)));
col*=1.-.64*iris*(1.-sm(.021,.043,-yeye));
col=mix(col,vec3(.035,.021,.014),1.-sm(.7,1.1,eyelid));
float shadow=1.-sm(.1,.15,length(vec2(abs(C.x)-.343,yeye*1.48)));
col*=1.-shadow*.32;
float lip=length(vec2(C.x/.244,(C.y+.40)*10.));
col*=.81+.19*sm(.53,1.,lip);
col=mix(col,vec3(.094,.043,.027),B.x*.42);
col+=B.x*sm(.57,1.,B.z)*vec3(1.,.175,.07);
if(B.y>0.){
vec3 n2=normalize(vec3(D.x,max(D.y-.424,0.)+min(D.y+.3,0.),D.z));
float y=D.y;
float u=atan(D.x,D.z),v=y;
float key2=dot(toMic(n2,false),key)*.46+.54;
float strip=pow(abs(cos(u+1.2)),18.)*.48+pow(abs(cos(u-.95)),55.)*.32;

float m=strip+key2*.43;
m+=.4*pow(abs(cos(u+1.26)),95.);
m+=.33*pow(abs(cos(u-.93)),143.);
m+=.29*pow(abs(cos(u+.5)),41.)*max(0.,.97-y*1.2); 
vec3 steel=mix(vec3(.034,.039,.04),vec3(.89,.812,.716),m);
vec3 micCol=steel*.52;
if(y>-.30){
float lat=asin(clamp((y-.424)/.452,0.,1.));
float z=min(y,.424)+.452*lat;
vec2 uv=vec2(B.w*91.,z*36.);
vec2 grid=fract(uv)-.5;
float g=length(grid);
float hole=1.-sm(.295,.37,g);
float bevel=pow(max(.0,1.-abs(g-.397)*8.),2.);
micCol=steel*(.47+.47*bevel);
micCol=mix(micCol,vec3(.017,.009,.007)+vec3(.88,.067,.02)*pow(max(0.,cos(u*2.)),7.)*exp(-abs(y-.19)*3.2),hole);
if(abs(sin(u*2.))<.15||abs(y-.13)<.026||y>.851){
micCol=steel*.74;
if(abs(sin(u*2.))>.131 &&abs(sin(u*2.))<.15)micCol+=.29;
}
}
if(abs(y+.33)<.028||abs(y+.46)<.021)micCol=steel*1.54;
if(abs(y+.38)<.011)micCol=vec3(.97,.167,.041);
if(y<-.48&&y>-.6)micCol*=.43+.33*sin(y*312.);

float brand=length(vec2(u*.26,y+.745));
if(y<-.61&&y>-.908){
if(brand<.066)micCol=steel*.77;
if(brand<.055)micCol=vec3(.018,.012,.012);
if(brand<.031)micCol=vec3(1.,.15,.022);
}

col=mix(col,micCol,B.y);
}
gl_FragColor=vec4(col+noise*.082,1.);
}`,{side:T.DoubleSide}),1)
const waveGeo=new T.BufferGeometry()
let arcs=[]
for(let j=0;j<84;j++){
let off=random()
for(let k=0;k<210;k++)
arcs.push(k/210,j/83,off,(k+1)/210,j/83,off)
}
waveGeo.setAttribute('position',new T.Float32BufferAttribute(arcs,3))
make(waveGeo,material(`
varying vec3 a;
void main(){
float u=position.x,k=position.y,h=position.z;
vec3 pin=face(vec3(0.,-.398,.242),true);
float t=1.6*time+18.*p;
float wave=.65*sin(11.*u-1.8*t)+.35*sin(18.*u-t+3.*k);
float amp=.095+.079*sin(8.*u-.54*t)+.052*cos(14.*u+.71*t+3.1*k);
float d=sin(7.*u+4.*k-t);
vec3 loc=pin+vec3(-3.8*u,sin(3.3*u+.7)*-.085*u+(.34*wave+.7*d)*amp*sm(.0,.14,u)+.017*(h-.5),.037+u*.12);
loc.y-=.23*sm(.08,.48,u);
loc.xy=mix(pin.xy,loc.xy,sizeF()*mix(1.,.73,mobile));
loc.z+=.077;
loc.y+=.097*sm(.13,.27,p)*sin(u*28.+k*3.-time*3.);
float th=6.283*u+time*.18+12.*p;
float r=.358+.43*k*k+.002*h+.064*d*k+.19*u;
vec3 whirl=vec3(anchor()+sizeF()*r*vec2(cos(th),sin(th)),.24*cos(4.*k));
whirl.xy+=sizeF()*vec2(.087*k*cos(th*4.+t*.3),.059*k*sin(th*3.+t*.42));
float q=sm(.213,.427,p);
vec3 point=mix(loc,whirl,q);
gl_Position=clip(point);
a=vec3(h,mix(sm(.0,.028,u)*(1.-sm(.76,.99,u)),sin(u*3.14159),q),k);
}`,`varying vec3 a;
void main(){
float lit=sm(.89,1.,a.x);
vec3 color=mix(vec3(1.,.117,.035),vec3(1.,.755,.554),lit);
gl_FragColor=vec4(color,(.145+.15*lit)*a.y*(1.-sm(.58,.799,p)));
}`,{transparent:true,depthWrite:false}),4,T.LineSegments)
let flow=new T.BufferGeometry(),points=[]
for(let k=0;k<13000;k++)points.push(random(),random(),random())
flow.setAttribute('position',new T.Float32BufferAttribute(points,3))
make(flow,material(`varying vec3 a;
void main(){
float k=position.x,h=position.y,b=position.z;
float u=fract(k+time*.07+p*.63);
float th=6.283*u+4.*p+4.*sin(h);
float r=.36+pow(h,1.97)*.95+.12*b*sin(h*22.+u*6.283+.5*time);
float dust=sm(.14,.52,p);
r=mix(.47+.73*h,r,dust);
vec2 xy=r*vec2(cos(th),sin(th));
xy+=vec2(.18*pow(h,2.)*cos(h*6.+th*7.+time*.43),.34*pow(h,2.)*sin(th*4.+h*5.+.42*time));
vec3 loc=vec3(anchor()+sizeF()*xy,b*.43-.085);
gl_Position=clip(loc);
gl_PointSize=dpi*(.84+pow(b,9.)*2.17);
a=vec3(b,(.62+dust*.38)*(1.-sm(.61,.869,p)),k);
}`,`varying vec3 a;
void main(){
float falloff=1.-sm(.26,.54,distance(gl_PointCoord,vec2(.5)));
vec3 color=mix(vec3(.86,.12,.038),vec3(.98,.88,.73),sm(.28,.49,a.z));
gl_FragColor=vec4(color,a.y*.76*falloff);
}`,{transparent:true,depthWrite:false}),3,T.Points)


return {
size(w,h,scale=1){
const d=Math.min(devicePixelRatio||1,2,1800/Math.max(w,h))*scale
renderer.setSize(w*d,h*d,false);uniforms.aspect.value=w/h;uniforms.mobile.value=w<=h?1:0;uniforms.dpi.value=d},
draw(p,time,x,y){
uniforms.time.value=time;uniforms.p.value=p;uniforms.pointer.value.set(x/2,-y/2)
renderer.render(scene,cam)},
dispose(){renderer.dispose();renderer.forceContextLoss()}
}
}
