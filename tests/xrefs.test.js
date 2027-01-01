// SPDX-License-Identifier: GPL-3.0-or-later
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {test} from 'node:test';
import patch from '../web/xref-worker.cjs';
import {resolveXrefs} from '../web/xrefs.js';

const root='https://input.dwgql.local/test/';
const block=(name,entities=[],extra={})=>({name,handle:name,entities,...extra});
const xref=(name,xrefPath,flags=68)=>block(name,[],{xrefPath,flags});
const drawing=(blocks=[],entities=[])=>({tables:{
 BLOCK_RECORD:{entries:[block('*Model_Space',entities),...blocks]},
 LAYER:{entries:[{name:'0',handle:'A'}]},
 LTYPE:{entries:[]},STYLE:{entries:[]},DIMSTYLE:{entries:[]}
}});

function server(t,files){
 const paths=[];
 t.mock.method(globalThis,'fetch',async(url,options)=>{
  assert.equal(options.redirect,'error');
  assert.ok(url.startsWith(root+'xref/'));
  const path=decodeURIComponent(url.slice((root+'xref/').length));
  paths.push(path);
  return files.has(path)?new Response(path):new Response(null,{status:404});
 });
 return {paths,parse:data=>structuredClone(files.get(new TextDecoder().decode(data)))};
}

test('an explicitly selected project root allows sibling references but not traversal beyond it',async t=>{
 const {paths,parse}=server(t,new Map());
 const host=drawing([xref('Plan','..\\Plans\\Plan.dwg'),xref('Outside','..\\..\\Other.dwg')]);
 await resolveXrefs(host,root,parse,['Sheets']);
 assert.deepEqual(paths,['Plans/Plan.dwg','Sheets/Other.dwg']);
});

test('the pinned parser exports Xref paths only for external blocks',()=>{
 const source=readFileSync(new URL('../node_modules/@mlightcad/libredwg-converter/dist/libredwg-parser-worker.js',import.meta.url),'utf8');
 const output=patch(source);
 assert.match(output,/xrefPath:\(\w+&12\)\?\w+\.dwg_dynapi_entity_data\(\w+,"xref_pname"\)/);
 assert.throws(()=>patch(output),/Review DWG Xref/);
 assert.throws(()=>patch(source+source),/Review DWG Xref/);
});

test('bind model geometry once, preserve host transforms and layer overrides, isolate handles',async t=>{
 const ref=xref('A','..\\Refs\\Plan 1.dwg');
 const insert={name:'A',type:'INSERT',handle:'10',insertionPoint:{x:30,y:50},rotation:1.5,xScale:2};
 const host=drawing([ref,block('Desk')],[insert,{...insert,handle:'11'}]);
 host.tables.LAYER.entries.push({name:'A|Walls',off:true,handle:'F'});
 const child=drawing([
  block('Desk',[{type:'LINE',handle:'10',layer:'WALLS'}]),
  block('*Paper_Space',[{type:'TEXT',handle:'AA'}])
 ],[{type:'INSERT',name:'Desk',handle:'11',layer:'0',attribs:[{handle:'12',layer:'0'}]}]);
 child.header={INSBASE:{x:2,y:3,z:4}};
 child.tables.LAYER.entries.push({name:'WALLS',handle:'B'});
 const {paths,parse}=server(t,new Map([['Refs/Plan 1.dwg',child]]));
 assert.deepEqual(await resolveXrefs(host,root,parse,['Sheets']),{loaded:1,missing:0,skipped:0});
 assert.deepEqual(paths,['Refs/Plan 1.dwg']);
 assert.deepEqual(ref.basePoint,child.header.INSBASE);
 const blocks=host.tables.BLOCK_RECORD.entries;
 assert.equal(blocks[0].entities[0].rotation,1.5);
 assert.equal(blocks[0].entities[1].xScale,2);
 assert.equal(blocks.length,4);
 assert.equal(ref.entities[0].name,'A|Desk');
 assert.equal(ref.entities[0].attribs[0].ownerBlockRecordSoftId,ref.entities[0].handle);
 assert.equal(blocks[3].entities[0].layer,'A|Walls');
 assert.notEqual(blocks[3].entities[0].handle,'10');
 assert.equal(host.tables.LAYER.entries.length,3);
 assert.equal(host.tables.LAYER.entries[1].off,true);
});

test('resolve relative attachments, suppress nested overlays and stop circular references',async t=>{
 const ref=xref('Sheet','x/Sheet.dwg',76);
 const host=drawing([ref,xref('Sheet|Plan','stale.dwg')]);
 const {paths,parse}=server(t,new Map([
  ['x/Sheet.dwg',drawing([xref('Plan','..\\Plan.dwg'),xref('Overlay','overlay.dwg',76)],
   [{type:'INSERT',name:'Plan',handle:'A'},{type:'INSERT',name:'Overlay',handle:'B'}])],
  ['Plan.dwg',drawing([xref('Sheet','X/SHEET.dwg')],[{type:'LINE',handle:'A'}])]
 ]));
 assert.deepEqual(await resolveXrefs(host,root,parse),{loaded:2,missing:0,skipped:1});
 assert.deepEqual(paths,['x/Sheet.dwg','Plan.dwg']);
 assert.equal(ref.entities.length,1);
 assert.equal(ref.entities[0].name,'Sheet|Plan');
 assert.equal(host.tables.BLOCK_RECORD.entries[2].entities[0].type,'LINE');
});

test('network, invalid and oversized paths never get handed to the parser',async t=>{
 const host=drawing(['\\\\remote\\x.dwg','https://example.org/x.dwg','x.exe','x:stream.dwg',
  '../old/location/one.dwg','C:\\old\\two.dwg'].map((path,i)=>xref('X'+i,path)));
 const paths=[];
 t.mock.method(globalThis,'fetch',async url=>{
  paths.push(url);
  return new Response('dwg',{headers:{'content-length':String(17*1024*1024)}});
 });
 let calls=0;
 assert.deepEqual(await resolveXrefs(host,root,()=>calls++),{loaded:0,missing:0,skipped:6});
 assert.equal(calls,0);
 assert.deepEqual(paths,[root+'xref/one.dwg',root+'xref/two.dwg']);
});

test('bound failed requests and keep the host usable after missing or malformed attachments',async t=>{
 const host=drawing(Array.from({length:10},(_,i)=>xref('Ref'+i)));
 const {paths,parse}=server(t,new Map([['Ref0.dwg',drawing([],[null])]]));
 const before=structuredClone(host);
 assert.deepEqual(await resolveXrefs(host,root,parse),{loaded:0,missing:8,skipped:2});
 assert.equal(paths.length,8);
 assert.deepEqual(host,before);
});
