// SPDX-License-Identifier: GPL-3.0-only
// Run with Node 22+ to rebuild the station mesh and flat color atlas.
const fs=require('node:fs'), z=require('node:zlib');
const palette=['1a2531','344653','617789','acc1ca','e1e9e6','faf9ed','26689e','4294c6','74dffb','cffcff','ee9d37','ffd772','124461','236082','f6cd27','0d1a22'].map(h=>h.match(/../g).map(v=>parseInt(v,16)));
const sub=(a,b)=>a.map((v,i)=>v-b[i]);
const cross=([a,b,c],[x,y,z])=>[b*z-c*y,c*x-a*z,a*y-b*x];
const pos=[],uv=[],norm=[],idx=[],faces=[];
function face(points,c,decal){
  const [a,b,d]=points,n=cross(sub(b,a),sub(d,a)),l=Math.hypot(...n),first=pos.length/3;
  if(l<1e-9)throw Error('Empty face');
  const normal=n.map(v=>v/l);
  const texcoords=[];
  faces.push([points,normal,palette[c],texcoords]);
  for(let i=0;i<points.length;i++){
    pos.push(...points[i]); norm.push(...normal);
    const angle=i*2*Math.PI/points.length;
    const [u,v]=decal?decal[i].map(x=>.09+.82*Math.max(0,Math.min(1,x))):[.5+.1*Math.cos(angle),.5+.1*Math.sin(angle)];
    const texcoord=[(c%4+u)/4,(Math.floor(c/4)+v)/4];
    uv.push(...texcoord);
    texcoords.push(texcoord);
    if(i>=2)idx.push(first,first+i-1,first+i);
  }
}
// Eight-sided extrusions with chamfered corners and crisp bevels.
function box(x,y,z,w,h,d,c,k=0,b=0,transform=p=>p){
  const ring=(Y,inset)=>{
    const X=w/2-inset,Z=d/2-inset,K=Math.min(k,X*.8,Z*.8);
    const path=K?[[-X+K,-Z],[X-K,-Z],[X,-Z+K],[X,Z-K],[X-K,Z],[-X+K,Z],[-X,Z-K],[-X,-Z+K]]:[[-X,-Z],[X,-Z],[X,Z],[-X,Z]];
    return path.map(([u,v])=>transform([x+u,y+Y,z+v]));
  };
  const rings=b?[ring(-h/2,b),ring(-h/2+b,0),ring(h/2-b,0),ring(h/2,b)]:[ring(-h/2,0),ring(h/2,0)];
  face(rings[0],c);face([...rings.at(-1)].reverse(),c);
  for(let r=1;r<rings.length;r++){
    const lo=rings[r-1],hi=rings[r];
    for(let i=0;i<lo.length;i++){
      const j=(i+1)%lo.length;
      face([lo[i],hi[i],hi[j],lo[j]],c);
    }
  }
}
// Anchored deck and two broad recessed equipment bays
box(0,.045,0,1.66,.09,.94,0,.10,.012);
box(0,.103,0,1.6,.07,.89,2,.08,.012);
box(0,.32,-.05,1.42,.42,.64,1,.08);
for(const side of [-1,1]){
  const x=side*.55;
  box(x,.35,0,.48,.46,.80,4,.078,.024);
  box(x,.24,0,.49,.07,.81,6,.078);
  box(x,.409,.397,.304,.172,.025,0,.01);
  for(let i=0;i<4;i++)box(x,.35+i*.038,.417,.268,.015,.022,2);
  for(let i=0;i<4;i++)box(side*.794,.372,-.19+i*.12,.016,.14,.058,1);
  box(x,.173,.395,.18,.034,.02,10);
}
box(0,.36,.277,.52,.27,.025,0);
for(let i=0;i<2;i++){
  box(0,.30+i*.129,.30,.48,.11,.045,2,.014);
  box(0,.32+i*.129,.326,.19,.024,.025,0);
}
box(0,.575,0,1.72,.082,.96,0,.09,.015);
box(0,.65,0,1.74,.088,.97,4,.09,.015);
box(0,.646,.485,1.44,.045,.012,6);
box(0,.704,0,1.52,.026,.79,1,.06);
for(let i=0;i<3;i++)box(.59+i*.05,.649,.493,.024,.027,.008,9);
// Set the laser on its side and aim the barrel toward the monitor.
const tabletop=([x,y,z])=>[-.421+.983*x+.184*z,y,.087-.184*x+.983*z];
const laserFile = process.argv[2] || process.env.PROSPECTOR_LASER_GLB;
if(!laserFile) throw new Error("Pass the local MiningLaser.glb path to Station.cjs.");
require("./DockedLaser.cjs")(laserFile,tabletop,face);
// Canted display, ore waveform, back panel and console keys
box(.39,.9,-.22,.53,.38,.21,2,.04);
const tilt=([x,y,z])=>[x*.92+.39,1.029+y*.94+z*.341,-.114-y*.341+z*.94];
const screen=(x,y,z,w,h,d,c,b=0)=>box(x,y,z,w,h,d,c,b,b,tilt);
screen(0,0,0,.846,.559,.141,4,.021);
screen(0,0,.07,.759,.471,.032,0,.01);
screen(0,0,.09,.70,.411,.012,12);
screen(0,0,-.072,.69,.38,.018,6);
for(let i=0;i<6;i++)screen(0,-.124+i*.048,-.085,.44,.022,.014,0);
for(let i=0;i<5;i++)screen(-.1,-.156+i*.065,.097,.436,.005,.004,13);
[.035,.066,.101,.146,.124,.18,.215,.15,.093,.125,.05,.03].forEach((h,i)=>screen(-.298+i*.036,h/2-.155,.102,.022,h,.005,i===6?11:8));
for(let i=0;i<4;i++)screen(.236,.071-i*.064,.103,.13-i*.016,.021,.008,i?8:11);
screen(-.20,.146,.104,.235,.023,.01,9);
box(.315,.745,.24,.81,.063,.236,0,.036,.01);
for(let i=0;i<8;i++)for(let j=0;j<3;j++)box(.008+i*.068,.79,.178+j*.062,.056,.033,.046,j===0?7:3,.005,.004);
box(.614,.79,.24,.13,.033,.14,10,.023,.006);
for(const side of [-1,1])box(side*.809,.733,0,.059,.091,.67,6,.023,.009);
module.exports={faces};
function word(n,be=false){const b=Buffer.alloc(4);if(be)b.writeUInt32BE(n);else b.writeUInt32LE(n);return b}
function chunk(type,bytes){const data=Buffer.concat([Buffer.from(type),bytes]);return Buffer.concat([word(bytes.length,true),data,word(z.crc32(data),true)])}
function png(w,h,raw){return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([word(w,true),word(h,true),Buffer.from([8,2,0,0,0])])),chunk('IDAT',z.deflateSync(raw)),chunk('IEND',Buffer.alloc(0))])}
module.exports.png=png;
const raw=Buffer.alloc(256*769);
for(let y=0;y<256;y++)for(let x=0;x<256;x++){
  const tile=(y>>6)*4+(x>>6);
  const color=tile===15?palette[((x+y)>>3)%5===0?0:14]:palette[tile];
  raw.set(color,y*769+x*3+1);
}
module.exports.atlas=raw;
if(require.main===module){
const arrays=[pos,uv,norm,idx].map((a,i)=>Buffer.from((i===3?new Uint32Array(a):new Float32Array(a)).buffer));
arrays.push(png(256,256,raw));
let offset=0;
const bufferViews=arrays.map(b=>{const view={buffer:0,byteOffset:offset,byteLength:b.length};offset+=b.length;return view});
const accessors=['VEC3','VEC2','VEC3','SCALAR'].map((type,i)=>({bufferView:i,componentType:i===3?5125:5126,count:i===3?idx.length:pos.length/3,type}));
for(let k of ['min','max'])accessors[0][k]=[0,1,2].map(i=>Math[k](...pos.filter((_,j)=>j%3===i)));
const gltf={asset:{version:'2.0'},scene:0,scenes:[{nodes:[0]}],nodes:[{mesh:0}],meshes:[{primitives:[{attributes:{POSITION:0,NORMAL:2,TEXCOORD_0:1},indices:3,material:0}]}],materials:[{pbrMetallicRoughness:{baseColorTexture:{index:0},metallicFactor:0,roughnessFactor:.75}}],textures:[{source:0}],images:[{bufferView:4,mimeType:'image/png'}],accessors,bufferViews,buffers:[{byteLength:offset}]};
const pad=(b,c)=>Buffer.concat([b,Buffer.alloc((4-b.length%4)%4,c)]);
const js=pad(Buffer.from(JSON.stringify(gltf)),32),bin=pad(Buffer.concat(arrays),0);
fs.writeFileSync(__dirname+'/assets/MiningStation.glb',Buffer.concat([Buffer.from('glTF'),word(2),word(28+js.length+bin.length),word(js.length),Buffer.from('JSON'),js,word(bin.length),word(0x004e4942),bin]));
console.log(pos.length/3,idx.length,idx.length/3);
}
