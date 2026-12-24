import sea from './sea.glsl'
// The eclipse: it turns out to be an eye, and the page goes in through the pupil
export function tide(cv,fg){
const ctx=fg&&fg.getContext('2d')
const gl=cv.getContext('webgl2',{alpha:false,antialias:false,powerPreference:'high-performance'})
if(!gl)throw Error('no WebGL 2')
const program=gl.createProgram()
function compile(kind,src){
 const sh=gl.createShader(kind);gl.shaderSource(sh,src);gl.compileShader(sh)
 if(!gl.getShaderParameter(sh,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(sh))
 gl.attachShader(program,sh)
}
compile(gl.VERTEX_SHADER,`#version 300 es
void main(){gl_Position=vec4(gl_VertexID==1?3.:-1.,gl_VertexID==2?3.:-1.,0.,1.);}`)
compile(gl.FRAGMENT_SHADER,sea.trim())
gl.linkProgram(program)
if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(program))
gl.useProgram(program)
const uniform=n=>gl.getUniformLocation(program,n)
let seed=34895,rand=()=>(seed=seed*16807%2147483647)/2147483647
gl.bindTexture(gl.TEXTURE_2D,gl.createTexture())
gl.texImage2D(gl.TEXTURE_2D,0,gl.R8,512,512,0,gl.RED,gl.UNSIGNED_BYTE,Uint8Array.from({length:512*512},()=>256*rand()))
gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR)
let x=0,y=0,t=0,u=0,innerWidth=1,innerHeight=1
let sat=x=>Math.min(1,Math.max(0,x)),S=(a,b,x)=>{let v=sat((x-a)/(b-a));return v*v*(3-2*v)}
let flock=Array.from({length:69},(_,j)=>{
 let lane=rand()-.5
 return {dx:lane,dy:(rand()-.5)*(.04+.16*Math.abs(lane)),z:.29+rand()**4,flap:rand()*6.28,sw:rand()-.5}
})
function renderFlock(){
 let w=innerWidth,h=innerHeight
 ctx.clearRect(0,0,w,h)
 if(u>.53)return
 ctx.fillStyle='#000609'
 let wide=S(.81,1.27,w/h),approach=S(0,.5,u)
 for(let b of flock){
  let phase=t*(2.76+b.sw)+b.flap
  let f=Math.sin(phase)*.64,s=b.z*(1+approach*2.5)*Math.min(w,h)*.009
  let pos=(b.dx+.5+t*.016+approach*.6)%1-.5
  let X=(.5+.133*wide)*w+(pos*(.59+.32*wide)+.024*x*b.z)*Math.min(h,w)*(1+approach*2.3)
  let Y=(.47+.059*wide+b.dy+.037*Math.sin(7*pos)+.071*pos+b.sw*.03+Math.sin(phase*.51)*.004+.021*y*b.z-.24*approach*b.z+.023*approach)*h
  ctx.save();ctx.translate(X,Y);ctx.rotate(.22*Math.cos(phase*.54)+b.sw*.36);ctx.scale(s,s)
  ctx.globalAlpha=(1-S(.24,.466,u))*(1-S(.4,.5,Math.abs(pos)))*Math.min(.98,b.z+.48)
  for(let i of [-1,1]){
    ctx.save();ctx.scale(i,1);let v=f*.47-.14
    ctx.beginPath();ctx.moveTo(-.05,.03)
    ctx.bezierCurveTo(.24,v-.085,.44,v-.08,.57,v-.03)
    ctx.bezierCurveTo(.71,v+.09, .83,f+.02,1,f)
    ctx.bezierCurveTo(.76,f+.129,.53,v+.10,.46,v+.103)
    ctx.quadraticCurveTo(.31,v+.116,.04,.128)
    ctx.lineTo(-.078,.17);ctx.closePath();ctx.fill();ctx.restore()
  }ctx.restore()
 }
}
return {
size(w,h,scale=1){
 innerWidth=w;innerHeight=h
 const d=Math.min(1.65,devicePixelRatio||1,Math.sqrt(1760000/(w*h)))*scale
 cv.width=Math.ceil(w*d);cv.height=Math.ceil(h*d);gl.viewport(0,0,cv.width,cv.height)
 gl.uniform2f(uniform('res'),cv.width,cv.height)
 if(fg){fg.width=w*2;fg.height=h*2;ctx.setTransform(2,0,0,2,0,0)}
},
draw(p,time,px,py){
 u=p;t=time;x=px;y=py
 gl.uniform2f(uniform('ptr'),x,y);gl.uniform1f(uniform('sec'),t);gl.uniform1f(uniform('progress'),u);gl.drawArrays(gl.TRIANGLES,0,3)
 if(fg)renderFlock()
},
dispose(){const lose=gl.getExtension('WEBGL_lose_context');if(lose)lose.loseContext()}
}
}
