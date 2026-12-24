// Extract only the static parts used by NaRoom. Inputs are the unmodified CC0 GLBs.
import fs from 'node:fs';
import crypto from 'node:crypto';
const root='NaRoomLab/Assets/NaRoom/';
const models=root+'Editor/Modules/';
const palette=root+'Palette/';
const hash=data=>crypto.createHash('sha256').update(data).digest('hex');
const input=process.argv[2]||'.checks';
const manifest=[];
function load(id,node=0){
  const data=fs.readFileSync(input+'/'+id+'.glb');
  const n=data.readUInt32LE(12), json=JSON.parse(data.subarray(20,20+n));
  const bin=data.subarray(28+n);
  if(!json.nodes.some(n=>n.extras?.license==='CC0-1.0' && n.extras?.source==='grab3d.com'))throw Error('unknown source '+id);
  if(!manifest.some(a=>a.asset===id))manifest.push({asset:id,author:'Grab3D',license:'CC0-1.0',source:'https://grab3d.com/models/buildings/'+id+'/',download:'https://grab3d.com/dl/'+id+'/'+id+'.glb',sha256:hash(data)});
  const prim=json.meshes[node].primitives[0];
  function accessor(index){
    const a=json.accessors[index], v=json.bufferViews[a.bufferView];
    const Ctor=({5126:Float32Array,5123:Uint16Array,5125:Uint32Array})[a.componentType], stride=({VEC3:3,VEC2:2,SCALAR:1})[a.type];
    if(v.byteStride && v.byteStride!==stride*Ctor.BYTES_PER_ELEMENT)throw Error('interleaved');
    const all=new Ctor(bin.buffer,bin.byteOffset+(v.byteOffset||0)+(a.byteOffset||0),stride*a.count);
    return Array.from({length:a.count},(_,k)=>Array.from(all.subarray(stride*k,stride*k+stride)));
  }
  const p=accessor(prim.attributes.POSITION),uv=accessor(prim.attributes.TEXCOORD_0),no=accessor(prim.attributes.NORMAL);
  const idx=accessor(prim.indices).flat(),tri=Array.from({length:idx.length/3},(_,j)=>idx.slice(3*j,3*j+3));
  function texture(name) {
    const mat=json.materials[prim.material].pbrMetallicRoughness;
    const image=json.images[json.textures[mat.baseColorTexture.index].source];
    const v=json.bufferViews[image.bufferView];
    if(image.mimeType!=='image/jpeg')throw Error('expected jpg');
    fs.writeFileSync(palette+name+'.jpg',bin.subarray(v.byteOffset,v.byteOffset+v.byteLength));
  }
  function obj(name,faces=tri,origin=[0,0,0]){
    // OBJ stays Y-up. Unity mirrors X on import. Its texture origin is lower left.
    const ids=[...new Set(faces.flat())],lut=new Map(ids.map((i,j)=>[i,j+1]));
    const lines=['# Grab3D '+id+' CC0-1.0'];
    const fmt=(x)=>Number(x.toFixed(7));
    for(const i of ids)lines.push('v '+p[i].map((x,k)=>fmt(x-origin[k])).join(' '));
    for(const i of ids)lines.push('vt '+fmt(uv[i][0])+' '+fmt(1-uv[i][1]));
    for(const i of ids)lines.push('vn '+no[i].map(fmt).join(' '));
    for(const t of faces)lines.push('f '+t.map(i=>[lut.get(i),lut.get(i),lut.get(i)].join('/')).join(' '));
    fs.writeFileSync(models+name+'.obj',lines.join('\n')+'\n');
    console.log(name,faces.length,'triangles');
  }
  function components(){
    const parent=p.map((_,i)=>i);
    const root=i=>parent[i]===i?i:parent[i]=root(parent[i]);
    const join=(i,j)=>parent[root(i)]=root(j);
    const weld=new Map();
    p.forEach((v,i)=>{const key=v.map(q=>q.toFixed(5)).join(' ');if(weld.has(key))join(weld.get(key),i);weld.set(key,i)});
    for(const [a,b,c] of tri){join(a,b);join(b,c);}
    const groups=new Map();
    for(const t of tri){const r=root(t[0]);if(!groups.has(r))groups.set(r,[]);groups.get(r).push(t);}
    return [...groups.values()].map(faces=>{
      const ids=faces.flat();
      const lo=[0,1,2].map(k=>Math.min(...ids.map(i=>p[i][k])));
      const hi=[0,1,2].map(k=>Math.max(...ids.map(i=>p[i][k])));
      return {faces,lo,hi};
    });
  }
  return {p,tri,components,obj,texture};
}

for(const [id,name] of [['ionic-column','Ionic'],['corinthian-column','Corinthian'],['tavern-window-arched','Voussoirs']]){
  const mesh=load(id);mesh.obj(name);mesh.texture(name);
}
const shoji=load('shoji-sliding-wall',3);
shoji.obj('Shoji');shoji.texture('Shoji');
const stair=load('staircase');
const post=stair.components().filter(c=>c.lo[0]>.47 && c.lo[2]>1.83);
if(post.length!==2)throw Error('stair mesh changed');
stair.obj('Newel',post.flatMap(c=>c.faces),[.5325,0,1.89]);stair.texture('Newel');
const rail=load('library-gallery-railing');
const spindle=rail.components().find(c=>c.faces.length===792 && c.lo[0]<-.42);
const pivot=spindle.lo.map((x,k)=>k===1?x:(x+spindle.hi[k])/2);
rail.obj('Baluster',spindle.faces,pivot);rail.texture('Baluster');
const wood=fs.readFileSync(input+'/OakVeneer.jpg');
if(wood.readUInt16BE(0)!==0xffd8)throw Error('not a JPEG');
fs.writeFileSync(palette+'OakVeneer.jpg',wood);
manifest.push({asset:'oak_veneer_01',provider:'Poly Haven',license:'CC0-1.0',source:'https://polyhaven.com/a/oak_veneer_01',download:'https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/oak_veneer_01/oak_veneer_01_diff_1k.jpg',sha256:hash(wood)});
fs.writeFileSync('Modeling/CC0.json',JSON.stringify(manifest,null,2)+'\n');
