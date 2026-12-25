// SPDX-License-Identifier: GPL-3.0-or-later
import {AcGeBox2d} from '@mlightcad/geometry-engine';
// The document lives in this WebView only. No serialization or file writes.
export function inspection(manager,send){
 const db=manager.curDocument.database,v=manager.curView;
 const $=id=>document.getElementById(id);
 const panel=$('layers'),list=$('list'),search=$('filter'),picker=$('picker'),distance=$('distance');
 const items=new Map();
 let tool='',points=[],cursor=null,raf,drag=null,lastMove=0;
 const nav=$('navigation'),box=$('selection');
 function notify(){send('tools',{layers:tool==='layers',measure:tool==='measure',weight:!!db.lwdisplay,window:tool==='window',pan:tool==='pan'})}
 function toggle(name){
  tool=tool===name?'':name;
  panel.hidden=tool!=='layers';picker.hidden=tool!=='measure';
  nav.hidden=tool!=='window'&&tool!=='pan';nav.style.cursor=tool==='pan'?'grab':'crosshair';
  box.hidden=true;drag=null;
  points=[];cursor=null;cancelAnimationFrame(raf);
  if(!panel.hidden){load();search.focus()}
  if(!picker.hidden){picker.focus();paint()}
  notify();
 }
 function load(){
  if(!items.size){
   for(const record of db.tables.layerTable.newIterator()){
    items.set(record.name,{record,off:record.isOff,frozen:record.isFrozen});
   }
  }
  list.replaceChildren();
  const q=search.value.toLowerCase().trim();
  let count=0;
  for(const [name,item] of items){
   if(!name.toLowerCase().includes(q))continue;
   count++;
   const row=document.createElement('div'),swatch=document.createElement('i'),button=document.createElement('button'),zoom=document.createElement('button');
   button.type=zoom.type='button';
   const r=item.record;
   const color=r.color?.hexColor;
   if(color)swatch.style.background='#'+String(color).replace(/^#/,'');
   const on=!r.isOff&&!r.isFrozen;
   button.setAttribute('aria-pressed',String(on));button.title=(on?'Hide ':'Show ')+name+' · Shift-click to isolate';
   const label=document.createElement('span');label.textContent=name;
   button.append(swatch,label);
   button.onclick=e=>{
    if(e.shiftKey){
     for(const {record:other} of items.values()){
      if(other===r)other.isFrozen=false;
      if(other.isOff!==(other!==r)){
       other.isOff=other!==r;
       v.updateLayer(other,{isOff:other.isOff,isFrozen:other.isFrozen});
      }
     }
     load();return;
    }
    if(on)r.isOff=true;
    else {r.isFrozen=false;r.isOff=false}
    v.updateLayer(r,{isOff:r.isOff,isFrozen:r.isFrozen});
    load();
   };
   zoom.textContent='⌖';zoom.title='Zoom to '+name;zoom.disabled=!on;
   zoom.onclick=()=>{if(!v.zoomToFitLayer(name))send('warning',{message:'No visible extents for this layer.'})};
   row.append(button,zoom);list.append(row);
  }
  $('layerCount').textContent=count+' / '+items.size;
  if(!count)list.textContent='No matching layers';
 }
 search.oninput=load;
 document.addEventListener('pointermove',e=>{
  if(performance.now()-lastMove<85||panel.contains(e.target))return;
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
 $('restore').onclick=()=>{
  for(const {record:r,off,frozen} of items.values()){
   if(r.isFrozen===frozen&&r.isOff===off)continue;
   r.isFrozen=frozen;r.isOff=off;v.updateLayer(r,{isOff:off,isFrozen:frozen});
  }
  search.value='';load();
 };
 $('closePanel').onclick=()=>toggle('');
 const world=e=>{const r=picker.getBoundingClientRect();return v.screenToWorld({x:e.clientX-r.left,y:e.clientY-r.top})};
 picker.onpointermove=e=>{cursor=world(e)};
 picker.onpointerdown=e=>{
  if(e.button!==0)return;
  e.preventDefault();cursor=world(e);
  if(points.length===2)points=[];
  points.push(cursor);
 };
 function paint(){
  if(tool!=='measure')return;
  const start=points[0],end=points[1]||cursor;
  const path=$('ruler'),a=start&&v.worldToScreen(start),b=end&&v.worldToScreen(end);
  path.setAttribute('d',a&&b?'M'+a.x+' '+a.y+'L'+b.x+' '+b.y:'');
  [a,b].forEach((pt,i)=>{
   const dot=$('point'+i);dot.setAttribute('visibility',pt?'visible':'hidden');
   if(pt){dot.setAttribute('cx',pt.x);dot.setAttribute('cy',pt.y)}
  });
  if(start&&end){
   const dx=end.x-start.x,dy=end.y-start.y;
   distance.textContent='≈ '+Math.hypot(dx,dy).toFixed(3)+' du    ·    ΔX '+dx.toFixed(2)+'    ΔY '+dy.toFixed(2);
  }else distance.textContent='Distance   /   Pick first point';
  $('prompt').textContent=(points.length===2?'Click to restart':start?'Pick second point':'Drawing units · No snapping')+'    ·    Esc to exit';
  raf=requestAnimationFrame(paint);
 }
 addEventListener('keydown',e=>{
  if(e.ctrlKey&&e.code==='Digit0'){e.preventDefault();e.stopImmediatePropagation();send('clean');return}
  if(!tool)return;
  if(e.key==='Escape'){e.stopImmediatePropagation();e.preventDefault();toggle('')}
  else if(e.target===search)e.stopImmediatePropagation();
 },true);
 notify();
 return action=>{
  if(action==='weight'){db.lwdisplay=!db.lwdisplay;notify()}
  if(['measure','layers','pan','window'].includes(action))toggle(action);
  if(action==='dismiss'||action==='layout')toggle('');
 };
}
