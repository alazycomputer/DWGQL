// SPDX-License-Identifier: GPL-3.0-or-later
import {parseLibreDwgFile} from '@mlightcad/libredwg-converter/node';

// Keep the intermediate symbol definitions serialized until the converter
// needs them. Unlike JSON, MessagePort preserves typed arrays and numbers.
// Model and paper space still go through MLightCAD's normal layout handling.
self.onmessage=async ({data})=>{
 try{
  const {database:model,stats}=await parseLibreDwgFile(data);
  const {port1,port2}=new MessageChannel();
  let group=[],count=0;
  function flush(){
   port1.postMessage(group);
   group=[];
   count=0;
  }
  for(const block of model.tables.BLOCK_RECORD.entries){
   if(!block.entities?.length||/^\*?(model|paper)_space/i.test(block.name))continue;
   group.push({name:block.name,entities:block.entities});
   count+=block.entities.length;
   block.entities=[];
   if(count>=4096)flush();
  }
  if(group.length)flush();
  port1.postMessage(null);
  port1.close();
  model.dwgqlBlocks=port2;
  self.postMessage({model,data:stats},[port2]);
 }catch(error){
  self.postMessage({error:String(error?.message||error).slice(0,160)});
 }
};
