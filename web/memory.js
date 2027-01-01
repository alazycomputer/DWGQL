// SPDX-License-Identifier: GPL-3.0-or-later
import {AcDbLibreDwgConverter} from '@mlightcad/libredwg-converter';

// On large drawings avoid keeping a full structured clone of all raw blocks
// alive alongside the WASM decoder, MLightCAD entities and rendered objects.
export class MemoryDwgConverter extends AcDbLibreDwgConverter {
 async parse(data,timeout){
  if(data.byteLength<=16*1024*1024)return super.parse(data,timeout);
  const worker=new Worker(new URL('memory-worker.js',import.meta.url),{type:'module'});
  let timer;
  try{
   return await new Promise((resolve,reject)=>{
    timer=setTimeout(()=>reject(Error('DWG parsing timed out.')),this.getParserWorkerTimeout(data,timeout));
    worker.onerror=worker.onmessageerror=()=>reject(Error('Large drawing parser failed.'));
    worker.onmessage=({data})=>data.error?reject(Error(data.error)):resolve(data);
    // DWGQL consumes its fetched ArrayBuffer once. Transfer ownership instead
    // of retaining another 16–64 MiB in the renderer during block conversion.
    worker.postMessage(data,data instanceof ArrayBuffer?[data]:[]);
   });
  }finally{
   clearTimeout(timer);
   worker.terminate();
  }
 }

 async processBlocks(model,db){
  const port=model.dwgqlBlocks;
  if(port){
   delete model.dwgqlBlocks;
   // The parent converter has already registered all block records. Process
   // symbol bodies in source order before it appends paper-space inserts.
   try{
    await new Promise((resolve,reject)=>{
     port.onmessageerror=()=>reject(Error('Could not read drawing blocks.'));
     port.onmessage=({data})=>{
      if(data===null){resolve();return}
      try{
       for(const {name,entities} of data){
        const record=db.tables.blockTable.getAt(name);
        if(!record)throw Error('Missing block record.');
        super.processEntitiesInBlock(entities,record);
       }
      }catch(error){reject(error)}
     };
    });
   }finally{port.close()}
  }
  return super.processBlocks(model,db);
 }
}
