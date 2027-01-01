// SPDX-License-Identifier: GPL-3.0-or-later
import {AcDbHatch} from '@mlightcad/data-model';

// The Layers panel takes its restore snapshot when first opened.
const hiddenMasks=new WeakSet();
export const originallyVisibleMask=layer=>hiddenMasks.has(layer);

// Some symbol libraries put white knockouts in front of nested linework
// when rendered without the original draw order. Turn off only dedicated
// mask layers in the preview. Keep geometry so Layers can show it again.
export function adjustFills(manager){
 const {layerTable,blockTable}=manager.curDocument.database.tables;
 const masks=new Map();
 for(const layer of layerTable.newIterator()){
  if(layer.isOff||layer.isFrozen)continue;
  const match=/^(.+)[ _.\-]MASK$/i.exec(layer.name);
  if(!match||!layer.color?.isByColor||layer.color.RGB!==0xffffff)continue;
  const base=layerTable.getAt(match[1]);
  if(base&&!base.isOff&&!base.isFrozen)masks.set(layer.name,{layer,used:false});
 }
 if(!masks.size)return 0;
 // Inspect block definitions too. Any other geometry on a candidate layer
 // rules out hiding the layer, including patterned or explicitly colored fills.
 for(const record of blockTable.newIterator()){
  for(const e of record.newIterator()){
   const entry=masks.get(e.layer);
   if(!entry)continue;
   if(e instanceof AcDbHatch&&e.color.isByLayer&&e.isSolidFill&&!e.isGradient)entry.used=true;
   else{
    masks.delete(e.layer);
    if(!masks.size)return 0;
   }
  }
 }
 let count=0;
 for(const {layer,used} of masks.values()){
  if(!used)continue;
  hiddenMasks.add(layer);
  layer.isOff=true;
  manager.curView.updateLayer(layer,{isOff:true});
  count++;
 }
 return count;
}
