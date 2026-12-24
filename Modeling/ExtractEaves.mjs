// Only the pinned CC0 inputs. The ornament is a quantized Y-up GLB with two unindexed primitives.
import fs from 'node:fs';
import crypto from 'node:crypto';
const dir=process.argv[2] || '.checks';
const [glb,slate]=JSON.parse(fs.readFileSync('Modeling/EavesCC0.json','utf8')).map(m=>{
  const data=fs.readFileSync(dir+'/'+m.input);
  if(crypto.createHash('sha256').update(data).digest('hex')!==m.sha256) throw Error('Unexpected file '+m.input);
  return data;
});
const len=glb.readUInt32LE(12);
const model=JSON.parse(glb.subarray(20,20+len));
const base='NaRoomLab/Assets/NaRoom/';
for(const [index,name] of ['Onigawara','OniMask'].entries()){
  const node=model.nodes.find(n=>n.mesh===index);
  const a=model.accessors[model.meshes[index].primitives[0].attributes.POSITION];
  const view=model.bufferViews[a.bufferView];
  const rows=['# 3D Assets / CC0 1.0 / '+name];
  for(let i=0;i<a.count;i++){
    const start=28+len+view.byteOffset+a.byteOffset+i*view.byteStride;
    const v=node.translation.map((t,k)=>t+node.scale[k]*Math.max(-1,glb.readInt16LE(start+k*2)/32767));
    rows.push('v '+v.map(x=>x.toFixed(7)).join(' '));
  }
  for(let i=1;i<=a.count;i+=3)rows.push('f '+i+' '+(i+1)+' '+(i+2));
  fs.writeFileSync(base+'Editor/Modules/'+name+'.obj',rows.join('\n')+'\n');
}
fs.writeFileSync(base+'Palette/RoofSlates.jpg',slate);
