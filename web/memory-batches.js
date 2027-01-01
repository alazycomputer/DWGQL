// SPDX-License-Identifier: GPL-3.0-or-later
// BLOCK_RECORD is the source used by AcDbLibreDwgConverter. The extra flat
// entity list is for DXF compatibility and otherwise keeps every layout alive.
// Queue serialized batches so the WASM worker can exit before DB conversion.
const batchSize=2048;

export function packDrawing(model,stream){
 model.entities=[];
 model.thumbnailImage=undefined; // The host already reads the saved preview.
 const ports=[];
 if(!stream)return ports; // Xref binding needs intact block bodies and handles.

 const blocks=model.tables.BLOCK_RECORD.entries;
 function channel(key){
  const {port1,port2}=new MessageChannel();
  model[key]=port2;
  ports.push(port2);
  return port1;
 }
 let symbols,group=[],count=0;
 function flush(){
  symbols.postMessage(group);
  group=[];
  count=0;
 }
 for(const block of blocks){
  const {name,entities}=block;
  if(!entities?.length||/^\*?paper_space/i.test(name))continue;
  if(/^\*model_space$/i.test(name)){
   // A single large model can dominate memory even on symbol-light drawings.
   if(entities.length<=batchSize)continue;
   const out=channel('dwgqlModel');
   model.dwgqlEntityCount=entities.length;
   for(let i=0;i<entities.length;i+=batchSize){
    out.postMessage(entities.slice(i,i+batchSize));
    entities.fill(null,i,i+batchSize);
   }
   out.postMessage(null);
   out.close();
   block.entities=[];
   continue;
  }
  symbols??=channel('dwgqlBlocks');
  // Also split a single oversized block (e.g. imported survey geometry).
  for(let i=0;i<entities.length;){
   const end=Math.min(entities.length,i+batchSize-count);
   group.push({name,entities:i===0&&end===entities.length?entities:entities.slice(i,end)});
   count+=end-i;
   i=end;
   if(count===batchSize)flush();
  }
  block.entities=[];
 }
 if(symbols){
  if(group.length)flush();
  symbols.postMessage(null);
  symbols.close();
 }
 return ports;
}
