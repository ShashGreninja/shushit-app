import * as T from 'three'
// The lens: whole, taken apart, put back together, then entered through its iris to the sensor
export function aperture(canvas){
const renderer=new T.WebGLRenderer({canvas,alpha:true,antialias:true,powerPreference:'high-performance'})
const scene=new T.Scene(), camera=new T.PerspectiveCamera(43,1,.022,60), subject=new T.Group()
scene.add(subject)
const PI=Math.PI,tau=2*PI,{sin,cos}=Math,V=T.Vector3
let seed=42,random=()=> (seed=seed*16807%2147483647)/2147483647
function paint(n){let a=document.createElement('canvas');a.width=a.height=n;return a.getContext('2d')}
let ctx=paint(2048)
ctx.translate(1024,1024);ctx.scale(640,640)
const white='#d6deda',orange='#ff6b31'
function word(a,rad,size,str,col,track=1){
ctx.save();ctx.fillStyle=col;ctx.textAlign='center';ctx.textBaseline='middle'
ctx.font='600 '+size+'px Arial'
let w=[...str].map(k=>(ctx.measureText(k).width+.003)*track/rad)
ctx.rotate(a-w.reduce((x,y)=>x+y)/2)
;[...str].forEach((k,i)=>{ctx.rotate(w[i]/2);ctx.fillText(k,0,-rad);ctx.rotate(w[i]/2)})
ctx.restore()
}
ctx.scale(.001,.001)
for(let i=0;i<360;i++){
ctx.save();ctx.rotate(tau*i/360)
ctx.fillStyle=i%90===0?orange:i%10?'#929b95':white
ctx.fillRect(-2,-1326,i%10?3:6,i%10?19:47)
if(i%30===0){
ctx.font='bold 24px monospace';ctx.textAlign='center';ctx.fillText(('00'+i).slice(-3),0,-1240)
}
ctx.restore()
}
word(0,1420,62,'SHUSHIT',white,1.38)
word(.98,1420,35,'1 : 1.8     24 mm',white,1.5)
word(1.9,1420,42,'ASPHERICAL',white,1.38)
word(PI,1420,46,'ULTRA WIDE    4K',white,1.3)
word(4.16,1420,36,'Nº   002  461',white,1.32)
word(5.18,1420,54,'S   /   01',orange,1.3)
for(let x of [.51,1.43,2.48,3.78,4.72,5.77]){
ctx.save();ctx.rotate(x);ctx.fillStyle=white;ctx.fillRect(-3,-1453,5,62)
ctx.restore()
}
const tex=new T.CanvasTexture(ctx.canvas)
tex.anisotropy=8
let time={value:0}, flare={value:0}
const vertexShader=`varying vec3 N,W,P; void main(){
P=position;
W=(modelMatrix*vec4(position,1.)).xyz;
N=mat3(modelMatrix)*normal;
gl_Position=projectionMatrix*viewMatrix*vec4(W,1.);
}`
const fragmentShader=`
varying vec3 N,W,P;
uniform float mode,clock,flash,radius,strength;
uniform sampler2D art;
uniform vec3 color;
float hash(vec2 p){return fract(52.982*fract(dot(p,vec2(.06711,.005837))));}
float sd(float d,float size,float blur){ return 1.-smoothstep(size,size+blur,abs(d));}
float rect(vec2 p,vec2 size,float blur){return sd(p.x,size.x,blur)*sd(p.y,size.y,blur);}
vec2 turn(vec2 p,float a){return mat2(cos(a),sin(a),-sin(a),cos(a))*p;}
vec3 room(vec3 v,float soft){
 vec2 uv=turn(v.xy,.39+.12*sin(clock*.31));
 float border=smoothstep(-.3,.4,v.z);
 vec3 c=vec3(.014,.016,.022);
 c+=vec3(.82,.97,1.)*rect(uv-vec2(-.18,.65),vec2(.61,.118),soft)*border;
 c+=vec3(.6,.9,1.)*rect(uv-vec2(-.18,.47),vec2(.61,.016),soft)*border;
 c+=vec3(1.,.65,.36)*rect(uv-vec2(.89,-.1),vec2(.021,.59),soft);
 c+=vec3(.5,.8,.91)*rect(uv-vec2(-.89,-.22),vec2(.018,.35),soft);
 c+=vec3(.99,.92,.80)*rect(uv-vec2(.15,-.93),vec2(.63,.017),soft);
 c+=vec3(.13,.2,.23)*smoothstep(.07,1.,v.y);
 return c;
}
void main(){
 vec3 normal=normalize(N)*(gl_FrontFacing?1.:-1.);
 vec3 V=normalize(cameraPosition-W);
 float ndv=clamp(dot(normal,V),0.,1.);
 vec3 R=reflect(-V,normal);
 float a=atan(P.y,P.x);
 float r=length(P.xy);
 float noise=hash(gl_FragCoord.xy);
 float l=max(0.,dot(normal,normalize(vec3(-.45,.79,.51))));
 float f=pow(1.-ndv,3.);
 vec3 lit=room(R,.18);
 float brush=sin(r*2500.)*.008+sin(P.z*2180.)*.009;
 vec3 c=color*(.27+.88*l)+lit*(.23+.45*f)+f*.17;
 c+=room(R,.02)*.14;
 c+=brush+(noise-.5)*.028;
 if(mode==1.){
  vec4 ink=texture2D(art,P.xy/3.2+.5);
  c=mix(c,ink.rgb*(.78+.32*l),ink.a);
  c+=.025*cos(a*3.)+.02*sin(a*7.);
 }
 if(mode==2.){c=room(R,.075)*.62+color*(.38+l*.63)+.085*f;}
 if(mode==3.){c=color;}
 if(mode==4.){c*=.16;}
 if(mode==5.){
  float q=fract(a*168./6.28318);
  c*=.38+.62*smoothstep(0.,.22,q)*(1.-smoothstep(.77,.98,q));
  c+=vec3(.26,.3,.33)*sd(q-.23,.044,.029)*l;
 }
 if(mode==6.){
  c*=.37+.56*abs(normal.z);c+=color.r*.45;
  c+=.014*cos(a*3.+P.x*11.)+.003*sin(P.y*2333.);
 }
 if(mode==7.){
  float u=r/radius;
  vec2 p=P.xy/radius;
  vec2 q=turn(p,.37);
  vec3 film=.5+.5*cos(vec3(1.3,3.12,5.37)+u*u*4.6+ndv*2.4+radius*1.7);
  vec3 env=room(R,.022);
  float rim=smoothstep(.8,1.,u);
  vec3 c1=env*(.25+.7*f)*(.68+.67*film);
  float arc=sd(length(q+vec2(.11,.05))-.91,.007,.01);
  c1+=arc*vec3(.21,.74,.94)*smoothstep(.1,.74,q.x);
  c1+=vec3(.12,.41,.64)*exp(-pow(max(0.,length(q+vec2(.3,-.1))-.45)*5.,2.))*rim;
  c1+=vec3(.76,.22,.064)*sd(length(q+vec2(-.02,.05))-.804,.002,.018)*smoothstep(.5,.83,-q.x);
  c1+=film*(.049+f*.21)*(.74+.26*sin(7.*u*u));
  c1+=vec3(.5,.96,1.)*sd(u-.985,.002,.005);
  c1+=.088*vec3(.13,.53,.6)*smoothstep(-.5,.68,-q.y);
  gl_FragColor=vec4(c1*strength,1.);return;
 }
 if(mode==8.){
 vec2 p=turn(P.xy,-.69);
 vec2 cell=fract(p*92.)-.5;
 float px=mix(rect(cell,vec2(.34),.14),.63,smoothstep(.33,.99,fwidth(p.x)*92.));
 vec2 q=turn((floor(p*92.)+.5)/92.,-.21);
 vec3 base=.5+.5*cos(vec3(1.,2.,2.9)+q.x*3.+q.y*4.-.4*clock);
 float scan=.5+.5*cos(q.y*38.+clock*.75);
 c=.015+px*(base*vec3(.19,.24,.28)*.55+.07*lit+vec3(.015,.03,.03));
 float u=length(q);
 float ang=atan(q.y,q.x);
 float strands=.44+.15*sin(ang*47.+sin(u*20.))+.17*cos(ang*114.+sin(u*52.))+.23*hash(vec2(floor(ang*52.),floor(u*38.)));
 float cone=smoothstep(.085,.093,u)*(1.-smoothstep(.174,.205,u));
 vec3 ice=mix(vec3(.95,.35,.08),vec3(.12,.78,.86),smoothstep(.08,.137,u));
 float bell=1.-smoothstep(.175,.2,abs(q.y)+.79*q.x*q.x);
 vec3 eye=ice*cone*strands*1.63+vec3(.76,.8,.75)*smoothstep(.18,.21,u)*bell*(1.-smoothstep(.18,.5,u));
 eye+=vec3(1.,.96,.85)*rect(turn(q+vec2(.048,-.07),.28),vec2(.025,.011),.004);
 c+=flash*px*eye*(.78+.22*scan);
 c+=vec3(.48,.24,.12)*sd(q.y-.36*sin(clock*1.51),.001,.004)*flash;

 }
 gl_FragColor=vec4(max(c,vec3(0.)),1.);
}`
function mat(mode=0,color=[.084,.093,.096],radius=1,strength=1){
let glass=mode===7
return new T.ShaderMaterial({vertexShader,fragmentShader,uniforms:{art:{value:tex},mode:{value:mode},radius:{value:radius},strength:{value:strength},clock:time,flash:flare,color:{value:new V(...color)}},side:glass?T.FrontSide:T.DoubleSide,transparent:glass,depthWrite:!glass,blending:glass?T.AdditiveBlending:T.NormalBlending})
}
const steel=mat(2,[.28,.28,.26]),gun=mat(),dull=mat(4),etched=mat(1),teeth=mat(5),copper=mat(2,[.63,.25,.078]),iris=mat(6,[.083,.089,.09]),signal=mat(3,[1,.3,.08])
let layers=[]
function group(d){let g=new T.Group();subject.add(g);g.userData.delta=d;layers.push(g);return g}
function mesh(g,geo,m,x=0,y=0,z=0){let a=new T.Mesh(geo,m);g.add(a);a.position.set(x,y,z);return a}
function lathe(g,points,m){
let geo=new T.LatheGeometry(points.map(([r,z])=>new T.Vector2(r,z)),144)
geo.rotateX(PI/2)
return mesh(g,geo,m)
}
function ring(g,inner,outer,z,depth,m=gun,bevel=.007){
let b=Math.min(bevel,depth*.3,(outer-inner)*.32)
return lathe(g,[[inner,z-depth],[inner,z-b],[inner+b,z],[inner+2*b,z],[outer-2*b,z],[outer-b,z],[outer,z-b],[outer,z-depth],[inner,z-depth]],m)
}
function lens(g,r,z,h,s){
let geo=new T.SphereGeometry(1,144,36,0,tau,0,PI/2)
geo.rotateX(PI/2);geo.scale(r,r,h);geo.translate(0,0,z)
let a=mesh(g,geo,mat(7,undefined,r,s))
ring(g,r-.002,r+.046,z+.008,.084,steel)
return a
}

let face=group(2.9),band=group(2.43),inner=group(1.72),glass=group(.72),shutter=group(0),rear=group(-1.04),silicon=group(-2.28)
ring(face,1.168,1.53,.734,.128,etched,.014)
ring(face,1.518,1.56,.72,.148,steel)
ring(face,1.132,1.166,.733,.122,gun)
ring(face,1.139,1.145,.734,.065,steel)
ring(face,1.086,1.128,.694,.088,dull)
for(let i=0;i<4;i++){
let a=PI/4+i*PI/2,x=1.34*cos(a),y=1.34*sin(a)
mesh(face,new T.CircleGeometry(.048,36),dull,x,y,.735)
let screw=mesh(face,new T.SphereGeometry(.038,24,14),steel,x,y,.738)
screw.scale.z=.22
let notch=mesh(face,new T.BoxGeometry(.071,.009,.003),dull,x,y,.747)
notch.rotation.z=a*.717
}
mesh(face,new T.CircleGeometry(.029,32),signal,0,1.35,.738)
ring(band,1.11,1.565,.6,.121)
ring(band,1.123,1.577,.488,.302,teeth)
ring(band,1.11,1.573,.20,.06)
ring(band,1.11,1.563,.151,.025,copper)
ring(band,1.08,1.532,.132,.12,gun)
ring(inner,1.06,1.118,.662,.083)
let lenses=[lens(inner,1.063,.62,.24,1.18)]
for(let i=0;i<15;i++){ring(inner,1.022-i*.013,1.1,.59-i*.024,.024,i%3?dull:gun,.004)}
ring(inner,.84,1.111,.243,.194,gun)
ring(inner,.823,1.12,.078,.069,steel)
lenses.push(lens(glass,.823,.138,.221,.96))
ring(glass,.779,.886,.089,.184,dull)
for(let i=0;i<10;i++)ring(glass,.758-i*.017,.804,.055-i*.026,.03,i%4?gun:dull)
lenses.push(lens(glass,.619,-.16,.118,.79))
ring(shutter,.65,1.527,-.225,.176,gun)
ring(shutter,1.397,1.544,-.231,.064,steel)
ring(shutter,1.163,1.33,-.19,.064,teeth)
ring(shutter,.64,.73,-.208,.076,steel)
ring(shutter,.665,.672,-.206,.03,copper)
let blades=[]
for(let i=0;i<12;i++){
let g=new T.Group();shutter.add(g);g.rotation.z=tau*i/12
let sh=new T.Shape()
sh.moveTo(0,0);sh.quadraticCurveTo(.32,-.104,.72,-.092);sh.lineTo(.95,.65);sh.lineTo(.1,.64);sh.lineTo(-.044,.2);sh.lineTo(0,0)
let blade=mesh(g,new T.ExtrudeGeometry(sh,{depth:.006,bevelThickness:.002,bevelSize:.002,bevelSegments:2}),iris,0,0,-.387+i*.0092)
blades.push(blade)
for(let r of [1.09,.87]){
let a=(i+.5)*tau/12
mesh(shutter,new T.CylinderGeometry(.044,.044,.03,16),steel,r*sin(a),r*cos(a),-.217).rotation.x=PI/2
}
}
ring(rear,.68,1.41,-.48,.244,gun)
ring(rear,.66,1.43,-.595,.076,copper)
for(let j=0;j<8;j++)ring(rear,.654,1.36,-.716-j*.046,.042,j%2?gun:dull)
lenses.push(lens(rear,.655,-.589,.129,.53))
mesh(silicon,new T.BoxGeometry(2.33,1.72,.125),gun,0,0,-1.28)
mesh(silicon,new T.BoxGeometry(1.69,1.35,.046),steel,0,0,-1.19)
mesh(silicon,new T.BoxGeometry(1.65,1.31,.036),mat(8),0,0,-1.15)
for(let i=0;i<28;i++)for(let y of [-1,1])mesh(silicon,new T.BoxGeometry(.037,.115,.065),copper,(i-13.5)*.061,.754*y,-1.198)
for(let i=0;i<18;i++)for(let x of [-1,1])mesh(silicon,new T.BoxGeometry(.19,.046,.065),copper,x*.987,(i-8.5)*.076,-1.198)
let stars=[]
for(let i=0;i<510;i++)stars.push((random()-.5)*12,(random()-.5)*8,-random()*8+3)
let geo=new T.BufferGeometry()
geo.setAttribute('position',new T.Float32BufferAttribute(stars,3))
let dust=new T.Points(geo,new T.PointsMaterial({color:0x99b6bd,transparent:true,opacity:.34,size:.008,depthWrite:false}))
scene.add(dust)
let w,h,portrait
const spot=new T.Vector3()
const clamp=x=>Math.max(0,Math.min(x,1)),smooth=x=>x*x*(3-2*x),ease=(a,b,x)=>smooth(clamp((x-a)/(b-a)))
// While the page opens, the lens comes from the middle of the screen, where it is small and faces straight out: 0 is there, 1 is in its place
let vx=0,vy=0,clock=0,come=1,girth=0,offX=0,offY=0
function size(width,height,scale=1){
w=width;h=height;portrait=w<=h
renderer.setPixelRatio(Math.min(2,devicePixelRatio,Math.sqrt(2300000/(w*h)))*scale)
renderer.setSize(w,h,false)
camera.aspect=w/h
}
function pose(p){
let move=(a,b)=>ease(a,b,p),a=move(.02,.38),b=move(.38,.69),e=move(.57,.78),through=move(.71,.945),out=move(.83,.948)
let ratio=w/h,tx=portrait?0:.23-.031*a-.047*b-.152*e,ty=portrait?.193-.068*a-.125*e:0
let x=.15+(portrait?-.3:.15)*a-(portrait?-.15:.3)*b,y=-.52-.63*a+1.15*b,z=-.37-.32*a+.76*b
let extra=portrait?Math.max(0,h/w-1):0
let dist=3.7+4.77*a-5.25*b-1.49*e-2.61*through+(!portrait?Math.max(0,1.65-ratio)*(2.26+6.02*a-8.28*b)+(2.15*a*(1-b)):0)+(extra*(1.38+4.33*a-5.71*b))+(portrait?.45:0)*(1-e)
let start=1.3*h/(2*Math.tan(camera.fov*PI/360)*girth)
camera.position.z=come<1?.74+start*Math.pow((dist-.74)/start,come):dist
camera.setViewOffset(w,h,-(tx+(w>h?.055*Math.max(0,1-p/.14):0))*w*come-offX*(1-come),-ty*h*come-offY*(1-come),w,h)
let drift=1-e
subject.rotation.set(x+drift*(.024*sin(clock*.39)+vy*.063),y+drift*(.037*cos(clock*.34)+vx*.098),z+drift*.036*sin(clock*.36))
if(come<1)subject.rotation.set(subject.rotation.x*come,subject.rotation.y*come,subject.rotation.z*come)
if(portrait)subject.rotateOnWorldAxis(new T.Vector3(0,0,1),.84*a*(1-b))
for(let g of layers){g.position.z=g.userData.delta*a*(1-b);g.rotation.z=g.userData.delta*(.11*a+.33*b)}
let open=.078+.098*(1-a)+.451*move(.58,.71)-.62*move(.72,.788)+.804*move(.797,.901)
flare.value=move(.595,.69)
for(let blade of blades){blade.position.x=open;blade.rotation.z=.37-.43*open}
for(let l of lenses)l.material.uniforms.strength.value=(1-move(.551,.737))*1.13
dust.position.y=.13*sin(clock*.28);dust.rotation.z=.02*clock-.18*a
time.value=clock

let back=move(.892,.986)
let ending=p>=.891
canvas.style.opacity=String(ending?.62*back:1-move(.856,.891))
if(ending){
 
let k=Math.min(w,h)/h
camera.position.z=1.25+(.95+1.82*(1-back))/k
subject.rotation.set(.04+vy*.04,-.034+vx*.05,-.42-.49*back)
subject.position.set(0,0,0)
for(let g of layers)g.position.z=0
for(let l of lenses)l.material.uniforms.strength.value=.37
silicon.visible=false
}else silicon.visible=true
renderer.render(scene,camera)
}
// Quick glances with short stops, like an eye that has lost sight of something: where it looks (across, down) and for how long
const GLANCES=[[0,0,.5],[-.9,.1,.5],[-.6,-.45,.28],[.85,-.2,.62],[1,.3,.26],[.35,.4,.4],[-1,.25,.55],[-.2,-.5,.3],[.7,.05,.24],[.95,-.3,.5],[-.45,.35,.36],[0,0,.7]],FLICK=.15
const LOOP=GLANCES.reduce((sum,g)=>sum+g[2]+FLICK,0)
function glance(t){
let i=0;t%=LOOP
while(t>GLANCES[i][2]+FLICK){t-=GLANCES[i][2]+FLICK;i++}
let from=GLANCES[i],to=GLANCES[(i+1)%GLANCES.length],k=smooth(clamp((t-from[2])/FLICK))
return [from[0]+(to[0]-from[0])*k,from[1]+(to[1]-from[1])*k,clamp(1-t/.32)]
}
// y: how far down the page its middle is. r: how wide it looks from the middle. open: how far the lids are open
function watch({y,r,open}){
canvas.style.opacity='1'
camera.position.z=.73+1.56*h/(2*Math.tan(camera.fov*PI/360)*r)
camera.setViewOffset(w,h,0,h/2-y,w,h)
let [gx,gy,fresh]=glance(clock),far=portrait?.26:.5
subject.rotation.set(gy*.3+vy*.2,gx*.42+vx*.3,.2*sin(clock*.2))
subject.position.set(gx*far+vx*.14,-gy*.2-vy*.08,0)
for(let g of layers){g.position.z=0;g.rotation.z=0}
// It refocuses every time it stops
let wide=.15+.05*open-.09*smooth(fresh)
for(let blade of blades){blade.position.x=wide;blade.rotation.z=.37-.43*wide}
for(let l of lenses)l.material.uniforms.strength.value=1.13*(.3+.7*open)
dust.visible=false;flare.value=0;time.value=clock
renderer.render(scene,camera)
}
return {
size,
draw(p,time,x,y){clock=time;vx=x/2;vy=y/2;typeof p==='object'?watch(p):pose(p)},
/** Where a point on one of the seven parts is on the page, in pixels */
at(layer,x,y,z){spot.set(x,y,z);layers[layer].localToWorld(spot).project(camera);return [(spot.x+1)/2*w,(1-spot.y)/2*h]},
/** Where the lens is on its way in, how wide its ring of marks is at the start, and how far from the middle of the canvas it starts, in pixels */
arrive(k,r,x,y){come=k;girth=r;offX=x;offY=y},
dispose(){renderer.dispose();renderer.forceContextLoss()}
}
}
