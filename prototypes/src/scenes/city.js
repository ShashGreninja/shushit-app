import * as T from 'three'
import {mergeGeometries} from 'three/addons/utils/BufferGeometryUtils.js'
// The city: from a street at night, up past the searchlight, to a map pin made of buildings
export function city(canvas){
const renderer=new T.WebGLRenderer({canvas,alpha:false,powerPreference:'high-performance'})
const cam=new T.PerspectiveCamera(56,1,.13,970), scene=new T.Scene()
const {PI:pi,cos,sin,sqrt,abs,max,min,hypot}=Math,tau=2*pi
let seed=528
const rand=()=> (seed=seed*16807%2147483647)/2147483647
const v=(...args)=>new T.Vector3(...args)
const un={tm:{value:0},search:{value:1},stage:{value:0},pick:{value:v(0,0,5)},top:{value:v(0,24,5)},eye:{value:v()},rs:{value:new T.Vector2()}}
let common=`
uniform float tm,stage,search;
uniform vec3 pick,top,eye;
uniform vec2 rs;
const float PI=3.14159265;
float sat(float x){return clamp(x,0.,1.);}
float sq(float x){return x*x;}
float hash(vec2 p){
 vec3 p3=fract(vec3(p.xyx)*vec3(.1031,.103,.0973));
 p3+=dot(p3,p3.yzx+33.33);
 return fract((p3.x+p3.y)*p3.z);
}
float noise(vec2 p){
 vec2 u=fract(p); u=u*u*(3.-2.*u);vec2 b=floor(p);
 return mix(mix(hash(b),hash(b+vec2(1.,0)),u.x),mix(hash(b+vec2(0,1)),hash(b+1.),u.x),u.y);
}
float city(vec2 p){return min(length(p)-77.,max(.79*abs(p.x)+.616*p.y-77.,46.-p.y));}
float dia(vec2 p){return max(abs(p.x),abs(p.y));}
vec3 gold=vec3(1.,.54,.164);
vec3 warm=vec3(1.,.81,.52);
vec3 hot=vec3(1.,.262,.05);
vec3 ice=vec3(.44,.73,.91);
float wide(){return smoothstep(.22,.8,stage);}
vec3 fog(vec3 rgb,vec3 p){
 vec3 d=p-eye;
 float dist=length(d); d/=dist;
 vec3 L=normalize(top-eye);
 float glow=pow(max(0.,dot(d,L)),16.);
 vec3 air=mix(vec3(.14,.225,.285),vec3(.238,.368,.442),smoothstep(0.,55.,p.y));
 air+=vec3(.44,.235,.068)*glow*search;
 float depth=1.-exp(-.012*dist*(1.-wide()*.987));
 rgb=mix(rgb,air,depth);
 float ray=length(cross(d,top-eye));
 float visible=smoothstep(0.,.9,dot(d,top-eye))*smoothstep(length(top-eye)-1.,length(top-eye),dist);
 rgb+=search*gold*(.46/(ray*.4+.5)+.024*exp(-abs(d.y-L.y)*190.))*visible*(1.-wide());
 vec3 ax=top-pick;
 float dx=dot(ax,d),ay=dot(eye-pick,d);
 float u=clamp(dot(eye-pick-d*ay,ax-d*dx)/max(.00001,dot(ax,ax)-dx*dx),.0,1.);
 float t=clamp(dx*u-ay,0.,dist);
 vec3 nn=eye+d*t;
 float y=(nn.y-pick.y)/ax.y;
 vec3 q=nn-pick-y*ax;
 float radius=5.2-3.75*y;
 float a=length(q)/max(radius,.01);
 float w=(1.-smoothstep(.98,1.04,a))*smoothstep(-.03,.02,y)*(1.-smoothstep(.998,1.01,y));
 float beam=pow(max(0.,1.-a*a),.55)*w;
 float plumes=.76+.14*sin(atan(q.z,q.x)*53.+tm)+.32*noise(nn.xz*.45+vec2(tm*.25,0.));
 rgb+=search*mix(gold,warm,y)*((.5+.7*y)*(1.-.45*smoothstep(.16,.33,stage))*beam*plumes+.108*w)/(radius*.18+.38)*(1.-wide());
 return rgb;
}`
const shader=(vertexShader,fragmentShader,props={})=>new T.ShaderMaterial({uniforms:un,vertexShader:common+vertexShader,fragmentShader:common+fragmentShader,...props})
const add=(geo,mat,parent=scene)=>{let m=new T.Mesh(geo,mat);parent.add(m);return m}
const vp=`varying vec3 p;`
const vert=vp+`void main(){p=(modelMatrix*vec4(position,1.)).xyz;gl_Position=projectionMatrix*viewMatrix*vec4(p,1.);}`
const sky=add(new T.SphereGeometry(690,32,22),shader(vert,vp+`
void main(){
 vec3 d=normalize(p-eye);
 float air=pow(1.-max(0.,d.y),3.);
 vec2 c=d.xz/(max(.03,d.y)+.18);
 float f=noise(c*1.4+tm*.008)+.48*noise(c*4.)+.23*noise(c*9.)+.08*noise(c*32.);
 vec3 col=vec3(.038,.085,.13)+vec3(.255,.361,.39)*air+vec3(.1,.113,.11)*(f-.8);
 gl_FragColor=vec4(mix(fog(col,p*.17+eye*.83),vec3(.011,.021,.036),wide()),1.);
}`,{side:T.BackSide}))
const road=add(new T.PlaneGeometry(1500,1500).rotateX(-pi/2),shader(vert,vp+`
float lanes(vec2 uv, float axis){
 float id=floor(uv.x/7.6+.5);
 float lane=uv.x-id*7.6;
 float center=1.-step(.5,abs(id));
 lane/=1.+center*1.26;
 float f=abs(lane);
 float strips=(1.-smoothstep(.009,.035,abs(f-.855)))+.7*(1.-smoothstep(.003,.018,abs(f-.025)));
 strips+=.7*(1.-smoothstep(.005,.019,abs(f-.426)))*step(.54,fract(uv.y*.58));
 float head=sign(lane);
 float cars=hash(vec2(id,head*axis));
 float laneCars=fract(uv.y*.064+tm*.28*head+cars*3.);
 float car=(1.-smoothstep(.014,.14,abs(laneCars-.5)))*(1.-smoothstep(.03,.14,abs(f-.46)));
 float bulbs=abs(fract(uv.y*.395)-.5);
 float lights=exp(-24.*bulbs-29.*abs(f-1.))+.04*exp(-4.*bulbs-6.*abs(f-1.));
 return strips*.27+car*1.08+lights*2.2;
}
void main(){
 vec2 uv=p.xz;
 float rim=city(uv);
 float far=wide();
 float spread=1.+far*2.;
 float wet=noise(uv*vec2(2.,26.))*.55+.29*noise(uv*vec2(.62,104.))+.16*noise(uv*vec2(.6,3.));
 vec3 n=normalize(p-eye);
 float j=abs(uv.x+.14*cos(uv.y*8.)+sin(uv.y*98.)*.17+(wet-.49)*1.8);
 vec3 col=vec3(.026,.059,.078)+ice*(.24*wet+.14)*exp(-j*.86)*(1.-far);
 float spot=length(uv-pick.xz);
 col+=gold*exp(-j*.8)*(wet*1.17+.07)*(1.-far);
 col+=search*warm*(1.-smoothstep(1.7,5.62,spot))*(.43+wet);
 float bodyX=abs(uv.x-.24-.05*(wet-.5)*sin(uv.y*13.));
 float bodyZ=uv.y-35.5;
 float shadow=bodyX+max(0.,abs(bodyZ-1.53)-1.55)*.61;
 col*=1.-.86*(1.-smoothstep(.12,.33,shadow));
 col+=vec3(1.,.066,.012)*(.25+wet*.56)*exp(-abs(bodyZ-3.2)*1.67)*exp(-bodyX*1.82);
 float k=lanes(uv,1.)+lanes(uv.yx,2.);
 col+=mix(warm,gold,far)*k;
 col+=vec3(.46,.28,.12)*smoothstep(.55,.77,wet)*exp(-abs(j-2.1)*1.2);
 col+=vec3(.4,.09,.03)*exp(-abs(j-1.3)*4.)*wet;
 float ring=abs(length(uv)-16.3);
 col+=gold*(1.-smoothstep(.0,.35,ring))*1.72;
 col+=gold*(1.-smoothstep(.3,1.3,abs(rim+1.5)))*.76;
 vec3 outer=vec3(.026,.053,.077)*(.49+noise(uv*.02))+.022*ice*noise(uv*.077);
 outer+=ice*.12*(1.-smoothstep(.0,.36,abs(mod(rim,6.)-3.)))*exp(-max(0.,rim)/36.);
 outer+=gold*.17*exp(-abs(rim)*.078);
 col=mix(col,outer,smoothstep(-.08,.1,rim));
 col+=gold*1.8*(1.-smoothstep(.06,.46,abs(rim)));
 gl_FragColor=vec4(fog(col,p),1.);
}`))
const fac=`varying vec3 p,n,uvs; flat varying float id;`
const material=shader(fac+`
attribute vec4 meta;
void main(){
 p=position;n=normal;uvs=meta.xyz;id=meta.w;
 gl_Position=projectionMatrix*viewMatrix*vec4(p,1.);
}`,fac+`
void main(){
 float h=fract(id*7.452);
 vec3 col=vec3(.025,.047,.069)*(.4+h*.55+max(0.,n.z)*.62+max(0.,n.y));
 float side=abs(n.x);
 vec2 uv=vec2(mix(uvs.x,uvs.z,side),uvs.y);
 vec2 rep=uv*vec2(3.15+floor(3.*h),1.78+floor(2.7*fract(id*32.)));
 vec2 cell=floor(rep);
 vec2 local=fract(rep);
 vec2 edge=min(local,1.-local);
 float seed=hash(cell+id);
 float strip=hash(vec2(cell.y,id));
 float floorLit=step(.92,strip)*step(.5,h);
 float lit=max(step(.72+.19*h,seed),floorLit);
 float brightness=lit*(.3+1.4*hash(cell+id*56.))*mix(.49,1.,smoothstep(.1,4.,p.y));
 float light=smoothstep(.12,.19,edge.x)*smoothstep(.14,.245,edge.y);
 float fresh=hash(vec2(strip,id));
 vec3 tint=mix(mix(gold,warm,fresh),ice,step(.83,fresh));
 vec3 inside=tint*brightness*(.09+.87*light);
 inside*=.72+.3*step(.11,fract(rep.x*2.))-.3*step(.67,local.y);
 float aa=smoothstep(.45,2.,length(fwidth(rep)));
 col+=mix(inside,tint*.115,aa);
 col+=vec3(.04,.067,.093)*(step(.47,edge.x)+.67*step(.43,edge.y));
 if(abs(n.y)>.5){
   col=vec3(.064,.114,.138)*(.54+noise(p.xz*3.)*.6);
   col+=ice*.085*step(.78,fract(uvs.z*2.));
   col+=gold*step(.88,hash(floor(uvs.xz*2.)+id))*.38;
 }
 float lamp=exp(-length(p.xz-pick.xz)*.168);
 col+=search*gold*lamp*(.49+.25*sin(uv.x*28.))*max(0.,dot(n,normalize(top-p)));
 if(id<0.) col=-id*(id< -1.?hot:warm)*(.68+.3*sin(tm*3.+p.y));
 gl_FragColor=vec4(fog(col,p),1.);
}`)
const boxes=[]
function box(x,y,z,w,h,d,id=rand()*892){
 let g=new T.BoxGeometry(w,h,d)
 let data=[]
 let a=g.attributes.position
 for(let i=0;i<a.count;i++)data.push(a.getX(i)+w/2,a.getY(i)+h/2,a.getZ(i)+d/2,id)
 g.setAttribute("meta",new T.Float32BufferAttribute(data,4))
 g.translate(x,y+h/2,z);boxes.push(g)
}
for(let i=-11;i<=11;i++)for(let j=-11;j<=17;j++){
 let x=i*7.6+3.8,z=j*7.6+3.8
 let d=hypot(x,z)
 if(d<18.41||min(d-77,max(.79*abs(x)+.616*z-77,46-z))>-3.82)continue
 if(abs(x)<5)x+=Math.sign(x)*.83
 if(abs(z)<5)z+=Math.sign(z)*.83
 let w=abs(x)<6?3.57:5.58, l=abs(z)<6?3.57:5.58
 let h=(3+rand()**2*21)*(d>64?.59:1)
 if(abs(x)<6&&z>0)h=7+rand()*9
 if(x>13&&x<22&&z<1)h=25+rand()*14
 if(x<-18&&x>-26&&z<5)h=24+rand()*12
 box(x,0,z,w+.23,.27,l+.23)
 box(x,.27,z,w,h,l)
 let y=h+.27
 if(rand()<.45){
   let hh=.48+rand()*h*.32
   box(x,y,z,w*.84,hh,l*.84);y+=hh
 }
 for(let k=0;k<3;k++)box(x+(rand()-.5)*w*.55,y,z+(rand()-.5)*l*.55,w*(.12+rand()*.21),.18+rand()*.65,l*.17)
 if(rand()<.42){
   let ht=1+rand()*3
   box(x,y,z,.074,ht,.074);box(x,y+ht,z,.16,.16,.16,-2)
 }
 if(rand()<.22)box(x,y-.26,z,w*.99,.105,l*1.004,-.88)
}
for(let i=0;i<12;i++)for(let j of [-1,1]){
 let z=21+i*3.65,x=j*2.52
 box(x,.03,z,.042,2.45,.042);box(x-j*.25,2.48,z,.54,.047,.06);box(x-j*.5,2.44,z,.28,.049,.132,-.99)
}
add(mergeGeometries(boxes),material);boxes.length=0

const probe=new T.Group()
scene.add(probe)
const shell=shader(vert,vp+`
void main(){
 vec3 n=normalize(cross(dFdx(p),dFdy(p)));
 vec3 d=normalize(eye-p);
 float f=1.-abs(dot(n,d));
 vec3 col=vec3(.04,.055,.076)+ice*.47*sq(f)+gold*.41*abs(n.y);
 gl_FragColor=vec4(fog(col,p)*.67,1.);
}`)
const emit=shader(vert,vp+`void main(){gl_FragColor=vec4(warm*2.65,1.);}`)
const orange=shader(vert,vp+`void main(){gl_FragColor=vec4(hot*2.,1.);}`)
for(let [r,h,d,m] of [[2,0,.59,shell],[3.83,.64,.75,shell],[2.46,1.06,.64,shell],[1.51,-.31,.21,emit],[2.05,.108,.17,emit],[3.87,.57,.047,orange],[1.22,1.47,.66,shell],[.96,1.8,.2,emit]]){
 add(new T.CylinderGeometry(r,r,d,72),m,probe).position.y=h
}
let fins=[]
for(let i=0;i<72;i++){
 let a=i*tau/72
 fins.push(new T.BoxGeometry(.16,.98,.57).translate(0,.62,3.7).rotateY(a))
}
add(mergeGeometries(fins),shell,probe)
let cage=[]
for(let i=0;i<72;i++){
 let a=i*tau/72
 cage.push(new T.BoxGeometry(.15,i%6?.12:.34,i%6?1.25:2.63).translate(0,.14,15.8).rotateY(a))
}
add(mergeGeometries(cage),emit)
const ring=add(new T.TorusGeometry(5,.087,8,116).rotateX(-pi/2),emit)
const lights=[]
for(let i=0;i<360;i++){
 let a=i*tau/360
 let r=16.9
 lights.push(new T.BoxGeometry(.16,.18,.16).translate(0,.33,r).rotateY(a))
}
add(mergeGeometries(lights),orange)
const rainGeom=new T.BufferGeometry(),pos=[]
for(let i=0;i<2900;i++)pos.push(rand()*31-15.5,rand()*28,rand()*68-11)
rainGeom.setAttribute('position',new T.Float32BufferAttribute(pos,3))
const rain=new T.Points(rainGeom,shader(`
varying float op;
void main(){
 vec3 p=position;
 p.y=mod(p.y-tm*(4.+2.*hash(position.xz)),28.);
 p.x+=sin(tm+position.y)*.44;
 vec4 d=viewMatrix*vec4(p,1.);
 gl_Position=projectionMatrix*d;
 float size=1.1*rs.y/540.;
 gl_PointSize=clamp(size*34./-d.z,1.,24.);
 op=(.12+.58*exp(-length(p.xz-pick.xz)*.14))*(1.-smoothstep(.13,.37,stage));
}`,`varying float op;void main(){
 vec2 q=gl_PointCoord-.5;
 q.x-=q.y*.15;
 gl_FragColor=vec4(mix(ice,warm,op),op*exp(-q.x*q.x*130.-q.y*q.y*12.));
}`,{transparent:true,blending:T.AdditiveBlending,depthWrite:false}))
scene.add(rain)
const target=(multi=false)=>new T.WebGLRenderTarget(1,1,{type:renderer.extensions.has('EXT_color_buffer_float')?T.HalfFloatType:T.UnsignedByteType,samples:multi?min(4,renderer.capabilities.maxSamples):0})
let a=target(true),b=target(),c=target()
const figure=new T.Group()
scene.add(figure)
figure.position.set(.24,0,35.5)
const shade=shader(vert,vp+`
void main(){
 vec3 n=normalize(cross(dFdx(p),dFdy(p)));
 float f=1.-abs(dot(normalize(p-eye),n));
 vec3 col=vec3(.013,.016,.019)+gold*sq(sq(f))*.77;
 gl_FragColor=vec4(col,1.);
}`)
const red=shader(vert,vp+`
void main(){
 vec3 n=normalize(cross(dFdx(p),dFdy(p)));
 vec3 d=p-vec3(.24,2.07,35.5);
 float r=length(d.xz);
 float a=fract(atan(d.z,d.x)*5./PI);
 float v=.36+.67*max(0.,dot(n,normalize(vec3(-.62,1.,-.2))));
 vec3 col=vec3(1.,.134,.046)*v+.08*gold*sin(a*PI)+gold*.54*step(.702,r);
 col*=.7+.3*smoothstep(0.,.08,min(a,1.-a));
 gl_FragColor=vec4(col,1.);
}`,{side:T.DoubleSide})
const piece=(geo,x,y,z,mat=shade)=>{let m=add(geo,mat,figure);m.position.set(x,y,z);return m}
piece(new T.CylinderGeometry(.185,.257,.78,9),0,.964,0).scale.z=.62
piece(new T.SphereGeometry(.2,12,10),0,1.326,0).scale.set(1.09,.62,.65)
piece(new T.SphereGeometry(.134,12,10),0,1.525,0).scale.y=1.238
for(let j of [-1,1]){
 piece(new T.CylinderGeometry(.086,.047,.63,10),j*.101,.332,0).rotation.z=j*.048
 piece(new T.SphereGeometry(.062,8,8),j*.113,.048,-.042).scale.set(1,.75,1.9)
 piece(new T.CylinderGeometry(.082,.048,.494,10),j*.205,1.135,-.024).rotation.x=j*.22
}
piece(new T.CylinderGeometry(.007,.007,.87,8),.175,1.56,-.15)
let canopy=new T.SphereGeometry(1,10,6,0,tau,0,1.32)
piece(canopy,0,1.657,0,red).scale.set(.735,.35,.735)
piece(new T.CylinderGeometry(.012,.012,.1,6),0,2.04,0)



let plane=new T.Mesh(new T.PlaneGeometry(2,2)), ortho=new T.OrthographicCamera(-1,1,1,-1,0,2)
const post=code=>new T.ShaderMaterial({depthTest:false,depthWrite:false,uniforms:{...un,tex:{},bloom:{value:b.texture},haze:{value:c.texture},w:{}},vertexShader:`varying vec2 st;void main(){st=uv;gl_Position=vec4(position.xy,0.,1.);}`,fragmentShader:common+`varying vec2 st;uniform sampler2D tex,bloom,haze; uniform float w;`+code})
const soften=post(`void main(){
 vec3 sum=vec3(0.);
 for(int i=-2;i<=2;i++)for(int j=-2;j<=2;j++){
 vec2 k=vec2(i,j);
 vec3 val=texture2D(tex,st+k*w/rs).rgb;
 sum+=exp(-dot(k,k)*.42)*max(vec3(0.),min(val,vec3(2.5))-(w<5.?.36:.0));
 }
 gl_FragColor=vec4(sum/7.,1.);
}`)
const grade=post(`
void main(){
 vec2 q=st-.5;
 float vig=dot(q,q);
 vec2 d=q*vig*.005;
 vec3 base=texture2D(tex,st).rgb;
 base.r=texture2D(tex,st+d).r;
 base.b=texture2D(tex,st-d).b;
 vec3 col=base+.47*texture2D(bloom,st).rgb+texture2D(haze,st).rgb*1.19;
 col=vec3(1.)-exp(-1.34*pow(max(col,vec3(.0)),vec3(1.05)));
 col*=1.-vig*.99;
 col+=.044*(hash(gl_FragCoord.xy+floor(tm*16.))-.5);
 gl_FragColor=vec4(col,1.);
}`)
function pass(mat,input,out,rad){
 mat.uniforms.tex.value=input.texture;mat.uniforms.w.value=rad
 plane.material=mat;renderer.setRenderTarget(out);renderer.render(plane,ortho)
}
let W,H,isPhone
const lerp=(a,b,t)=>a+(b-a)*t
function ease(a,b,x){
 let u=max(0,min(1,(x-a)/(b-a)));return u*u*(3-2*u)
}
return {
size(w,h,scale=1){
 cam.aspect=w/h;cam.updateProjectionMatrix()
 isPhone=w/h<.91
 let d=min(devicePixelRatio||1,2,sqrt(1640000/(w*h)))*scale
 W=Math.round(d*w);H=Math.round(d*h);un.rs.value.set(W,H)
 renderer.setSize(W,H,false);a.setSize(W,H);b.setSize(Math.ceil(W/4),Math.ceil(H/4));c.setSize(Math.ceil(W/14),Math.ceil(H/14))
},
draw(s,time,mx,my,alone){
 const px=mx/2,py=my/2
 un.tm.value=time;un.stage.value=s;un.search.value=alone?0:1;probe.visible=ring.visible=!alone
 let move=ease(.0,.39,s),climb=ease(.20,.83,s),lift=ease(.37,.91,s),reveal=ease(.63,.95,s),far=ease(.15,.96,s)
 let depth=isPhone?max(314,177/cam.aspect):max(246,206/cam.aspect)
 let aa=.29*sin(time*.58)+time*.14
 un.pick.value.set((3.8*sin(aa)+1.55*sin(5*s))*(1-reveal),0,(5*cos(aa)+3*move-3*climb)*(1-reveal))
 un.top.value.set(1+1.2*sin(time*.42),21+1.3*sin(time*.76),.5)
 ring.position.copy(un.pick.value);ring.position.y=.15
 probe.position.copy(un.top.value)
 probe.rotation.y=time*.32+4*s
 let phone=isPhone?1:0
 let yaw=sin(pi*ease(.31,.85,s))*1.386
 let dist=49-38*move+28*ease(.5,.68,s)-35*lift
 let offset=.21*(1-.95*phone)
 let shift=offset*(1-ease(.14,.3,s)) -offset*ease(.19,.39,s)*(1-ease(.54,.72,s))+offset*ease(.74,.96,s)
 cam.setViewOffset(W,H,-W*shift,H*(isPhone?-.135:.026),W,H)
 let vx=sin(yaw)*dist, vz=cos(yaw)*dist+18*reveal
 cam.position.set(vx+1.-move+px*.44,2.56+5.35*move+39*climb+(depth-47)*lift+py*.41,vz)
 cam.up.set(0,1,-.1*reveal)
 cam.lookAt(0,8+4*move-12*climb+py*.5,-4+26*reveal)
 cam.rotateZ(.048+.085*sin(2*pi*s)-.048*reveal)
 un.eye.value.copy(cam.position)
 sky.position.copy(cam.position)
 renderer.setRenderTarget(a);renderer.render(scene,cam)
 pass(soften,a,b,2.73);pass(soften,b,c,11.5);pass(grade,a,null,0)
},
dispose(){renderer.dispose();renderer.forceContextLoss()}
}
}
