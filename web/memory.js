// SPDX-License-Identifier: GPL-3.0-or-later
import {AcDbLibreDwgConverter} from '@mlightcad/libredwg-converter';

// MessagePorts carry already-queued batches from a terminated worker. The
// watchdog handles a missing terminator without imposing a total render limit.
async function drain(port,consume){
 let timer;
 try{
  await new Promise((resolve,reject)=>{
   const reset=()=>{
    clearTimeout(timer);
    timer=setTimeout(()=>reject(Error('DWG batch timed out.')),30000);
   };
   reset();
   port.onmessageerror=()=>reject(Error('Could not read drawing batch.'));
   port.onmessage=({data})=>{
    if(data===null){resolve();return}
    try{consume(data);reset()}catch(error){reject(error)}
   };
  });
 }finally{
  clearTimeout(timer);
  port.close();
 }
}

export class MemoryDwgConverter extends AcDbLibreDwgConverter {
 constructor(config,resolveXrefs){
  super(config);
  this.resolveXrefs=resolveXrefs;
 }

 async parseWorker(bytes,timeout,child){
  const worker=new Worker(new URL('memory-worker.js',import.meta.url),{type:'module'});
  let timer;
  try{
   return await new Promise((resolve,reject)=>{
    timer=setTimeout(()=>reject(Error('DWG parsing timed out.')),this.getParserWorkerTimeout(bytes,timeout));
    worker.onerror=worker.onmessageerror=()=>reject(Error('DWG parser failed.'));
    worker.onmessage=({data})=>data.error?reject(Error(data.error)):resolve(data);
    // Both the primary file and references are single-use fetched buffers.
    worker.postMessage({bytes,child},bytes instanceof ArrayBuffer?[bytes]:[]);
   });
  }finally{
   clearTimeout(timer);
   worker.terminate();
  }
 }

 async parse(bytes,timeout){
  const result=await this.parseWorker(bytes,timeout,false);
  try{
   // Never overlap the main WASM decoder with a child decoder or run the
   // resolver recursively. The resolver controls traversal and file budgets.
   await this.resolveXrefs?.(result.model,async input=>
    (await this.parseWorker(input,Math.min(timeout??30000,30000),true)).model);
   return result;
  }catch(error){
   result.model.dwgqlBlocks?.close();
   result.model.dwgqlModel?.close();
   throw error;
  }
 }

 async processBlocks(model,db){
  const port=model.dwgqlBlocks;
  if(port){
   delete model.dwgqlBlocks;
   // All block shells already exist. Append symbol bodies before the parent
   // processes additional Xref definitions and then paper-space inserts.
   await drain(port,group=>{
    for(const {name,entities} of group){
     const record=db.tables.blockTable.getAt(name);
     if(!record)throw Error('Missing block record.');
     super.processEntitiesInBlock(entities,record);
    }
   });
  }
  return super.processBlocks(model,db);
 }

 async processEntities(model,db,minimumChunkSize,start,progress){
  const port=model.dwgqlModel;
  if(port){
   delete model.dwgqlModel;
   let done=0;
   const record=db.tables.blockTable.modelSpace;
   await drain(port,entities=>{
    // Same AcDbEntityConverter and batch append as the built-in model path.
    // Each message yields to the browser without an additional per-chunk wait.
    super.processEntitiesInBlock(entities,record);
    done+=entities.length;
    progress?.(start.value+(100-start.value)*done/model.dwgqlEntityCount,'ENTITY','IN-PROGRESS');
   });
   if(done!==model.dwgqlEntityCount)throw Error('Incomplete DWG model.');
  }
  // With streamed entities the model-space array is empty. The converter
  // still needs to link persistent reactors now that all entities exist.
  return super.processEntities(model,db,minimumChunkSize,start,progress);
 }
}
