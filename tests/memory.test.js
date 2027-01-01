// SPDX-License-Identifier: GPL-3.0-or-later
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {MemoryDwgConverter} from '../web/memory.js';
import {packDrawing} from '../web/memory-batches.js';

function block(name,count){
 const entities=Array.from({length:count},(_,i)=>({
  type:'LINE',layer:'0',handle:(i+100).toString(16),
  startPoint:{x:i,y:0,z:0},endPoint:{x:i,y:1,z:0}
 }));
 return {name,entities};
}
function drawing(...entries){
 return {tables:{BLOCK_RECORD:{entries}},entities:entries.flatMap(b=>b.entities),objects:{}};
}

test('stream model and oversized symbols in source order, keep layout bodies intact',async()=>{
 const original=drawing(block('*Model_Space',4300),block('*Paper_Space0',3),
  block('A',128),block('B',4200));
 const transfer=packDrawing(original,true);
 const model=structuredClone(original,{transfer});
 const entries=model.tables.BLOCK_RECORD.entries;
 assert.equal(transfer.length,2);
 assert.deepEqual(entries.map(b=>b.entities.length),[0,3,0,0]);
 assert.equal(model.entities.length,0);
 const output=new Map();
 function destination(name){
  const xs=[];
  output.set(name,xs);
  return {appendEntity(entities){
   assert.ok(entities.length<=2048);
   for(const entity of entities)xs.push(entity.startPoint.x);
  }};
 }
 const symbols=new Map(['A','B'].map(name=>[name,destination(name)]));
 const db={tables:{blockTable:{getAt:name=>symbols.get(name),modelSpace:destination('model')}}};
 const converter=new MemoryDwgConverter();
 await converter.processBlocks(model,db);
 const progress=[];
 await converter.processEntities(model,db,10,{value:25},n=>{progress.push(n)});
 for(const [name,n] of [['A',128],['B',4200],['model',4300]]){
  assert.deepEqual(output.get(name),Array.from({length:n},(_,i)=>i));
 }
 assert.equal(progress.at(-1),100);
 assert.equal(progress.length,3);
});

test('child files keep intact model and block data for Xref resolution',()=>{
 const model=drawing(block('*Model_Space',2050),block('A',2100));
 assert.deepEqual(packDrawing(model,false),[]);
 assert.deepEqual(model.tables.BLOCK_RECORD.entries.map(b=>b.entities.length),[2050,2100]);
 assert.equal(model.entities.length,0);
});

test('transfers file buffers and closes each parser before decoding the next file',async t=>{
 const events=[];
 const original=globalThis.Worker;
 t.after(()=>{if(original)globalThis.Worker=original;else delete globalThis.Worker});
 globalThis.Worker=class {
  postMessage(input,transfer){
   const {child,bytes}=structuredClone(input,{transfer});
   events.push(child?'child':'main');
   this.onmessage({data:{model:{length:bytes.byteLength}}});
  }
  terminate(){events.push('stop')}
 };
 const main=new ArrayBuffer(12),child=new ArrayBuffer(9);
 const converter=new MemoryDwgConverter({},async (model,parseChild)=>{
  assert.equal(model.length,12);
  assert.equal(main.byteLength,0);
  assert.equal((await parseChild(child)).length,9);
 });
 await converter.parse(main);
 assert.equal(child.byteLength,0);
 assert.deepEqual(events,['main','stop','child','stop']);
});

test('a stalled worker is terminated on timeout',async t=>{
 const original=globalThis.Worker;
 t.after(()=>{if(original)globalThis.Worker=original;else delete globalThis.Worker});
 let stopped=false;
 globalThis.Worker=class {
  postMessage(){}
  terminate(){stopped=true}
 };
 await assert.rejects(new MemoryDwgConverter().parse(new ArrayBuffer(8),5),/timed out/);
 assert.ok(stopped);
});
