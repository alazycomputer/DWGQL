// SPDX-License-Identifier: GPL-3.0-or-later
import {AcGeBox2d} from '@mlightcad/geometry-engine';
import {originallyVisibleMask} from './fills.js';
// The document lives in this WebView only. No serialization or file writes.
export function inspection(manager,send){
 const db=manager.curDocument.database,v=manager.curView;
 const $=id=>document.getElementById(id);
 const panel=$('layers'),list=$('list'),search=$('filter'),picker=$('picker'),distance=$('distance');
 const items=new Map();
 let tool='',points=[],cursor=null,raf,drag=null,lastMove=0;
 const nav=$('navigation'),box=$('selection');
 const rowTemplate=$('layerRow').content.firstElementChild;
 const filterButtons=panel.querySelectorAll('[data-filter]');
 const isolateButton=$('isolate');
 let isolation=false,filter='all';
 // Cache the original state before any layer command, including ribbon commands
 // issued before the palette opens. Rows are created only when first displayed.
 for(const r of db.tables.layerTable.newIterator()){
  items.set(r.name,{record:r,off:r.isOff&&!originallyVisibleMask(r),frozen:r.isFrozen});
 }
 send('layerInfo',{count:items.size});
 function notify(){send('tools',{layers:tool==='layers',measure:tool==='measure',weight:!!db.lwdisplay,window:tool==='window',pan:tool==='pan',isolate:isolation})}
 function toggle(name){
  tool=tool===name?'':name;
  panel.hidden=tool!=='layers';picker.hidden=tool!=='measure';
  if(panel.hidden)isolation=false;
  nav.hidden=tool!=='window'&&tool!=='pan';nav.style.cursor=tool==='pan'?'grab':'crosshair';
  box.hidden=true;drag=null;
  points=[];cursor=null;cancelAnimationFrame(raf);raf=0;
  if(!panel.hidden){load();search.focus()}
  if(!picker.hidden){picker.focus();paint()}
  notify();
 }
 function visibility(r,off,frozen){
  if(r.isOff===off&&r.isFrozen===frozen)return;
  r.isOff=off;r.isFrozen=frozen;
  v.updateLayer(r,{isOff:off,isFrozen:frozen});
 }
 function changeLayers(mode,target){
  for(const {record:r,off,frozen} of items.values()){
   if(mode==='restore')visibility(r,off,frozen);
   else if(mode==='allOn'||r===target)visibility(r,false,false);
   else visibility(r,true,r.isFrozen);
  }
  isolation=false;
  if(mode==='restore'){search.value='';filter='all'}
  if(!panel.hidden)load();
  notify();
 }
 function makeRow(r){
  const row=rowTemplate.cloneNode(true);
  const [button,zoom]=row.querySelectorAll('button');
  const color=r.color?.hexColor;
  if(color)row.querySelector('i').style.backgroundColor='#'+String(color).replace(/^#/,'');
  row.querySelector('span').textContent=r.name;
  button.onclick=e=>{
   if(e.shiftKey||isolation){changeLayers('solo',r);return}
   visibility(r,!r.isOff&&!r.isFrozen,false);
   load();
  };
  zoom.title='Zoom to '+r.name;
  zoom.setAttribute('aria-label',zoom.title);
  zoom.onclick=()=>{if(!v.zoomToFitLayer(r.name))send('warning',{message:'No visible extents for this layer.'})};
  return {row,button,zoom};
 }
 function load(){
  const q=search.value.toLowerCase().trim();
  const active=document.activeElement;
  const scroll=list.scrollTop;
  const rows=document.createDocumentFragment();
  let count=0;
  filterButtons.forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.filter===filter)));
  isolateButton.setAttribute('aria-pressed',String(isolation));
  isolateButton.querySelector('span').textContent=isolation?'Pick layer':'Isolate';
  for(const [name,item] of items){
   const r=item.record,on=!r.isOff&&!r.isFrozen;
   if(!name.toLowerCase().includes(q)||(filter!=='all'&&on!==(filter==='on')))continue;
   count++;
   const {row,button,zoom}=item.controls??=makeRow(r);
   row.classList.toggle('off',!on);
   row.classList.toggle('frozen',r.isFrozen);
   button.setAttribute('aria-pressed',String(on));
   button.title=isolation?'Isolate '+name:(on?'Hide ':r.isFrozen?'Thaw and show ':'Show ')+name+' · Shift-click to isolate';
   zoom.disabled=!on;
   rows.append(row);
  }
  $('layerCount').textContent=count+' / '+items.size;
  if(!count){
   const message=document.createElement('p');
   message.textContent='No matching layers';
   rows.append(message);
  }
  list.replaceChildren(rows);
  list.scrollTop=scroll;
  if(list.contains(active))active.focus({preventScroll:true});
 }
 search.oninput=()=>{list.scrollTop=0;load()};
 filterButtons.forEach(b=>b.onclick=()=>{filter=b.dataset.filter;list.scrollTop=0;load()});
 isolateButton.onclick=()=>{isolation=!isolation;load();notify()};
 $('restore').onclick=()=>changeLayers('restore');
 $('showAll').onclick=()=>changeLayers('allOn');
 $('hideAll').onclick=()=>changeLayers('allOff');
 $('closePanel').onclick=()=>toggle('');
 document.addEventListener('pointermove',e=>{
  if(performance.now()-lastMove<85||panel.contains(e.target)||e.target.closest?.('#draftUI'))return;
  lastMove=performance.now();
  const p=v.screenToWorld({x:e.clientX,y:e.clientY});
  send('xy',{value:'X '+p.x.toFixed(2)+'   Y '+p.y.toFixed(2)});
 },{passive:true});
 nav.onpointerdown=e=>{
  if(e.button!==0)return;
  if(e.isTrusted)nav.setPointerCapture(e.pointerId);
  drag={x:e.clientX,y:e.clientY};
  if(tool==='pan')nav.style.cursor='grabbing';
 };
 nav.onpointermove=e=>{
  if(!drag)return;
  const p={x:e.clientX,y:e.clientY};
  if(tool==='pan'){
   const old=v.screenToWorld(drag),next=v.screenToWorld(p),c=v.center;
   c.x+=old.x-next.x;c.y+=old.y-next.y;
   v.center=c;v.isDirty=true;drag=p;
  }else{
   box.hidden=false;
   Object.assign(box.style,{left:Math.min(drag.x,p.x)+'px',top:Math.min(drag.y,p.y)+'px',width:Math.abs(drag.x-p.x)+'px',height:Math.abs(drag.y-p.y)+'px'});
  }
 };
 nav.onpointercancel=()=>toggle('');
 nav.onpointerup=e=>{
  if(!drag)return;
  if(tool==='pan'){drag=null;nav.style.cursor='grab';return}
  const p={x:e.clientX,y:e.clientY};
  if(Math.abs(drag.x-p.x)>4&&Math.abs(drag.y-p.y)>4){
   const rect=new AcGeBox2d();
   rect.expandByPoint(v.screenToWorld(drag));rect.expandByPoint(v.screenToWorld(p));
   v.zoomTo(rect,1.02);
  }
  toggle('');
 };
 const value=document.createElement('strong'),offsets=document.createElement('span');
 distance.replaceChildren(value,offsets);
 const world=e=>{const r=picker.getBoundingClientRect();return v.screenToWorld({x:e.clientX-r.left,y:e.clientY-r.top})};
 picker.onpointermove=e=>{if(points.length<2){cursor=world(e);schedulePaint()}};
 picker.onpointerdown=e=>{
  if(e.button!==0)return;
  e.preventDefault();cursor=world(e);
  if(points.length===2)points=[];
  points.push(cursor);
  schedulePaint();
 };
 // Update the HUD only on movement, viewport resize or display commands.
 function schedulePaint(){
  if(tool!=='measure'||raf)return;
  raf=requestAnimationFrame(()=>{raf=0;paint()});
 }
 v.events.viewResize.addEventListener(schedulePaint);
 v.events.viewChanged.addEventListener(schedulePaint);
 function paint(){
  if(tool!=='measure')return;
  const start=points[0],end=points[1]||cursor;
  const a=start&&v.worldToScreen(start),b=end&&v.worldToScreen(end);
  $('ruler').setAttribute('d',a&&b?'M'+a.x+' '+a.y+'L'+b.x+' '+b.y:'');
  $('axis').setAttribute('d',a&&b?'M'+a.x+' '+a.y+'H'+b.x+'V'+b.y:'');
  [a,b].forEach((pt,i)=>{
   const dot=$('point'+i);dot.setAttribute('visibility',pt?'visible':'hidden');
   if(pt){dot.setAttribute('cx',pt.x);dot.setAttribute('cy',pt.y)}
  });
  if(start&&end){
   const dx=end.x-start.x,dy=end.y-start.y;
   value.textContent='≈ '+Math.hypot(dx,dy).toFixed(3)+' du';
   offsets.textContent='ΔX '+dx.toFixed(2)+'   ΔY '+dy.toFixed(2);
  }else{
   value.textContent='Distance';
   offsets.textContent='Pick first point';
  }
  $('prompt').textContent=(points.length===2?'Click to restart':start?'Pick second point':'Drawing units · No snapping')+'    ·    Esc to exit';
 }
 addEventListener('keydown',e=>{
  if(e.ctrlKey&&e.code==='Digit0'){e.preventDefault();e.stopImmediatePropagation();send('clean');return}
  if(!tool||e.target.closest?.('#draftUI'))return;
  if(e.key==='Escape'){e.stopImmediatePropagation();e.preventDefault();toggle('')}
  else if(panel.contains(e.target))e.stopImmediatePropagation();
 },true);
 notify();
 return action=>{
  if(action==='restoreLayers')changeLayers('restore');
  if(action==='isolate'){
   isolation=panel.hidden||!isolation;
   if(panel.hidden)toggle('layers');
   else {load();notify()}
  }
  if(action==='weight'){db.lwdisplay=!db.lwdisplay;notify()}
  if(['measure','layers','pan','window'].includes(action))toggle(action);
  if(action==='dismiss'||action==='layout'||action==='model')toggle('');
 };
}
