// SPDX-License-Identifier: GPL-3.0-or-later
import assert from 'node:assert/strict';
import {test} from 'node:test';
import {AcDbHatch} from '@mlightcad/data-model';
import {adjustFills,originallyVisibleMask} from '../web/fills.js';

function preview({name='FRN_mAsK',base={name:'FRN'},layer={},hatch={},other=[]}={}){
 const mask={name,color:{isByColor:true,RGB:0xffffff},isOff:false,isFrozen:false,...layer};
 // Supply the properties normally read from an open MLightCAD database.
 const solid=Object.create(AcDbHatch.prototype);
 const fields={layer:name,color:{isByLayer:true},isSolidFill:true,isGradient:false,...hatch};
 for(const [key,value] of Object.entries(fields))Object.defineProperty(solid,key,{value});
 const layers=new Map([[base.name,base],[name,mask]]);
 const tables={
  layerTable:{newIterator:()=>layers.values(),getAt:key=>layers.get(key)},
  blockTable:{newIterator:()=>[{newIterator:()=>[solid]},{newIterator:()=>other}]}
 };
 const updates=[];
 const manager={curDocument:{database:{tables}},curView:{
  updateLayer:(layer,state)=>updates.push([layer.name,state])
 }};
 return {manager,mask,updates};
}

test('hide a white mask once and remember its original visibility for Restore',()=>{
 const {manager,mask,updates}=preview();
 assert.equal(adjustFills(manager),1);
 assert.equal(mask.isOff,true);
 assert.equal(originallyVisibleMask(mask),true);
 assert.equal(adjustFills(manager),0);
 assert.deepEqual(updates,[[mask.name,{isOff:true}]]);
});

test('leave ordinary fills, mixed-use layers, and original visibility alone',()=>{
 for(const options of [
  {name:'FRN_MASKING'}, {name:'FRN'}, {base:{name:'OTHER'}}, {base:{name:'FRN',isOff:true}},
  {layer:{isOff:true}}, {layer:{isFrozen:true}},
  {layer:{color:{isByColor:true,RGB:0xff0000}}}, {layer:{color:{isByColor:false,RGB:0xffffff}}},
  {hatch:{isSolidFill:false}}, {hatch:{isGradient:true}}, {hatch:{color:{isByLayer:false}}},
  {other:[{layer:'FRN_mAsK'}]}
 ]){
  const {manager,mask,updates}=preview(options);
  const before=mask.isOff;
  assert.equal(adjustFills(manager),0,JSON.stringify(options));
  assert.equal(mask.isOff,before);
  assert.equal(originallyVisibleMask(mask),false);
  assert.deepEqual(updates,[]);
 }
});
