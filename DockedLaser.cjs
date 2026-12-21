// SPDX-License-Identifier: GPL-3.0-only
const fs = require('node:fs');
function addMiningLaser(file, tabletop, face) {
    const buffer=fs.readFileSync(file);
    const length=buffer.readUInt32LE(12);
    const gltf=JSON.parse(buffer.toString('utf8',20,20+length));
    function readAccessor(index,dimensions){
        const accessor=gltf.accessors[index], view=gltf.bufferViews[accessor.bufferView];
        const readers={5123:['readUInt16LE',2],5125:['readUInt32LE',4],5126:['readFloatLE',4]};
        const [read,width]=readers[accessor.componentType];
        const start=28+length+(view.byteOffset||0)+(accessor.byteOffset||0);
        const stride=view.byteStride||width*dimensions;
        return Array.from({length:accessor.count},(_,i)=>Array.from({length:dimensions},(_,j)=>buffer[read](start+i*stride+j*width)));
    }
    const primitive=gltf.meshes[0].primitives[0];
    const points=readAccessor(primitive.attributes.POSITION,3);
    const indices=readAccessor(primitive.indices,1).flat();
    const parents=points.map((_,i)=>i);
    function root(i) {
        while(i!==parents[i]){parents[i]=parents[parents[i]];i=parents[i];}
        return i;
    }
    const lookup=new Map();
    points.forEach((v,i)=>{
        const key=v.map(x=>Math.round(x*100000)).join(':');
        if(lookup.has(key)) parents[i]=root(lookup.get(key));
        else lookup.set(key,i);
    });
    for(let i=0;i<indices.length;i+=3){
        const [a,b,c]=indices.slice(i,i+3).map(root);
        parents[b]=a;parents[c]=a;
    }
    const components=new Map();
    points.forEach((v,i)=>{
        const id=root(i);
        if(!components.has(id)) components.set(id,[]);
        components.get(id).push(v);
    });
    const bounds=new Map([...components].map(([id,list])=>[id,Array.from({length:3},(_,j)=>[Math.min(...list.map(v=>v[j])),Math.max(...list.map(v=>v[j]))])]));

    function finish(id) {
        const [[minX,maxX],[minY,maxY],[minZ,maxZ]]=bounds.get(id);
        if(minZ>.51 && maxZ<.59 && minY>.038) return 'hazard';
        if(minY>.032 && maxZ<.265 && maxZ>.14) return 3;
        if(maxX>.16 || maxZ<.045) return 1;
        if(minZ>.13 && maxZ<.22 && (minX>.079 || maxX<-.094)) return 'hazard';
        if(maxZ-minZ<.065 && maxY-minY<.042) return 0;
        if(minZ>.12 && maxZ<.24 && minY<-.13) return 2;
        return 4;
    }

    // Split faces at the barrel collars for a clean paint boundary.
    function clip(vertices,z,side) {
        const result=[];
        for(let i=0;i<vertices.length;i++){
            const a=vertices[i], b=vertices[(i+1)%vertices.length];
            const da=(a[2]-z)*side, db=(b[2]-z)*side;
            if(da>=0) result.push(a);
            if(da*db<0) result.push(a.map((x,j)=>x+da/(da-db)*(b[j]-x)));
        }
        return result;
    }
    const scale=.88;
    const side=Math.min(...points.map(v=>v[0]));
    const deckHeight=.717;
    const place=([x,y,z])=>tabletop([(z-.28)*scale,deckHeight+(x-side)*scale,-(y+.06)*scale]);
    function surface(vertices,color) {
        for(let i=1;i<vertices.length-1;i++){
            const a=vertices[0], b=vertices[i], c=vertices[i+1];
            const [u,v,w]=b.map((x,j)=>x-a[j]);
            const [x,y,z]=c.map((x,j)=>x-a[j]);
            if(Math.hypot(v*z-w*y,w*x-u*z,u*y-v*x)>1e-8) face([a,b,c].map(place),color);
        }
    }
    for(let i=0;i<indices.length;i+=3){
        const [a,b,c]=indices.slice(i,i+3);
        const vertices=[points[a],points[c],points[b]];
        const [u,v]=vertices.slice(1).map(p=>p.map((x,j)=>x-vertices[0][j]));
        const n=[v[1]*u[2]-v[2]*u[1],v[2]*u[0]-v[0]*u[2],v[0]*u[1]-v[1]*u[0]];
        const magnitude=Math.hypot(...n);
        if(magnitude<1e-10) continue;
        const id=root(a);
        const [,,[start,end]]=bounds.get(id);
        if(start<0 && end>.65){
            let remaining=vertices;
            for(const [seam,color] of [[.213,4],[.272,0],[.615,4]]){
                surface(clip(remaining,seam,-1),color);
                remaining=clip(remaining,seam,1);
            }
            surface(remaining,0);
            continue;
        }
        const style=finish(id);
        const [[,maxX],[minY,maxY],[minZ,maxZ]]=bounds.get(id);
        const mapped=vertices.map(place);
        if(style==='hazard'){
            const tex=vertices.map(([x,y,z])=>[
                (z-minZ)/(maxZ-minZ),
                maxX<.093 && minZ>.5 ? (x+.047)/.079 : (y-minY)/(maxY-minY)
            ]);
            face(mapped,15,tex);
        }else{
            face(mapped,style);
        }
    }
}

module.exports=addMiningLaser;
