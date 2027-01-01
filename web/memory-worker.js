// SPDX-License-Identifier: GPL-3.0-or-later
import {parseLibreDwgFile} from '@mlightcad/libredwg-converter/node';
import {LibreDwg} from '@mlightcad/libredwg-web';
import {packDrawing} from './memory-batches.js';

// This dedicated worker never opens a block picker. Skip copying embedded
// block icons from WASM and hex-encoding them. Proxy graphics use a different
// API (dwg_entity_get_preview) and are needed for the actual drawing.
LibreDwg.prototype.dwg_entity_block_header_get_preview=()=>null;

self.onmessage=async ({data:{bytes,child}})=>{
 try{
  const {database:model,stats}=await parseLibreDwgFile(bytes);
  const ports=packDrawing(model,!child&&bytes.byteLength>=4*1024*1024);
  self.postMessage({model,data:stats},ports);
 }catch(error){
  self.postMessage({error:String(error?.message||error).slice(0,160)});
 }
};
