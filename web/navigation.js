// SPDX-License-Identifier: GPL-3.0-or-later
import {AcGeBox2d} from '@mlightcad/geometry-engine';
import css from './navigation.css';

const commands=[
 ['ZOOM','Z','window'],['ZOOM EXTENTS','ZE','all'],['ZOOM PREVIOUS','ZP','previous'],
 ['ZOOM FIT','ZF','fit'],['ZOOM IN','ZI','in'],['ZOOM OUT','ZO','out'],
 ['PAN','P','pan'],['DIST','DI','measure'],['LAYER','LA','layers'],
 ['LAYISO','ISOLATE','isolate'],['LAYUNISO','RESTORE','restoreLayers'],
 ['LWDISPLAY','LW','weight'],['GRID','G','grid'],['CLEANSCREEN','CLEAN','clean'],
 ['MODEL','MODEL','model'],['NAVBAR','NAV','navbar']
];
const paths={
 pan:'M6 13V6a1.5 1.5 0 0 1 3 0v5-8a1.5 1.5 0 0 1 3 0v8-7a1.5 1.5 0 0 1 3 0v7-5a1.5 1.5 0 0 1 3 0v8l-3 6H7l-5-7q-1-3 2-2z',
 fit:'M2 8V2H8M14 2H20V8M20 14V20H14M8 20H2V14 M6 6H16V16H6Z',
 in:'M13 13L20 20M15 9A6.5 6.5 0 1 1 2 9A6.5 6.5 0 1 1 15 9M5 9H12M8.5 5.5V12.5',
 out:'M13 13L20 20M15 9A6.5 6.5 0 1 1 2 9A6.5 6.5 0 1 1 15 9M5 9H12',
 previous:'M2 3V10H9M3 9C11-5 27 10 16 19L11 20'
};
export function navigation(manager,send,dispatch,changeLayout){
 const v=manager.curView,db=manager.curDocument.database;
 const style=document.createElement('style');style.textContent=css;document.head.append(style);
 const ui=document.createElement('div');
 ui.id='draftUI';
 ui.innerHTML=`<canvas id="draftGrid" hidden></canvas>
  <div id="vp"><button title="Navigation bar" data-tool="navbar">[−]</button><button title="Show drawing layouts" id="vpLayout"></button><button title="Lineweight display" data-tool="weight">[2D Wireframe]</button></div>
  <nav aria-label="Navigation bar" id="navBar"></nav>
  <div id="commandBox"><div id="cmdList" hidden></div><button title="Hide command line (Ctrl+9)" data-tool="cmdline">×</button>
   <button title="Available commands" id="cmdPick">›_ ▴</button>
   <input id="cmdInput" aria-label="Preview command" placeholder="Type a command" autocomplete="off" spellcheck="false" maxlength="80"><button title="Run command" id="cmdRun">↵</button></div>`;
 document.body.append(ui);
 const $=id=>document.getElementById(id);
 const bar=$('navBar'),box=$('commandBox'),input=$('cmdInput'),menu=$('cmdList'),grid=$('draftGrid'),space=$('vpLayout');
 for(const [action,name] of [['pan','Pan'],['fit','Zoom fit'],['in','Zoom in'],['out','Zoom out'],['previous','Previous view']]){
  const b=document.createElement('button');b.dataset.tool=action;b.title=name;b.setAttribute('aria-label',name);
  b.innerHTML='<svg viewBox="0 0 22 22"><path d="'+paths[action]+'"/></svg>';bar.append(b);
 }
 const state={grid:false,navbar:true,cmdline:true};
 const history=new Map();
 let lastWheel=-Infinity,last='',raf=0,clean=false;
 function bounds(scale=1){
  const rect=new AcGeBox2d();
  for(const dir of [-1,1]){
   const q=(1+dir*scale)/2;
   rect.expandByPoint(v.screenToWorld({x:v.width*q,y:v.height*q}));
  }
  return rect;
 }
 function stack(){
  if(!history.has(db.ctab))history.set(db.ctab,[]);
  return history.get(db.ctab);
 }
 function remember(){
  if(!v.isPlanView()||!v.width||!v.height)return;
  const views=stack();
  views.push(bounds());
  if(views.length>16)views.shift();
 }
 document.addEventListener('wheel',e=>{
  if(!e.target.closest('#view'))return;
  if(performance.now()-lastWheel>260)remember();
  lastWheel=performance.now();
 },{capture:true,passive:true});
 document.addEventListener('pointerdown',e=>{
  if(e.button===1&&e.target.closest('#view'))remember();
 },true);
 function drawGrid(){
  raf=0;
  if(!state.grid)return;
  const w=grid.width=v.width,h=grid.height=v.height;
  if(!w||!h||!v.isPlanView())return;
  const o=v.worldToScreen({x:0,y:0}),u=v.worldToScreen({x:1,y:0});
  const dx=u.x-o.x,dy=u.y-o.y,unit=Math.hypot(dx,dy);
  if(!Number.isFinite(unit)||unit<=0)return;
  let step=unit*Math.pow(10,Math.floor(Math.log10(32/unit)));
  if(step<8)step*=5;else if(step<16)step*=2;
  if(!Number.isFinite(step)||step<8)return;
  const length=Math.ceil(Math.hypot(w,h)),ctx=grid.getContext('2d');
  const cx=w/2-o.x,cy=h/2-o.y;
  ctx.translate(w/2,h/2);ctx.rotate(Math.atan2(dy,dx));
  for(const [s,color] of [[step,'#8198b322'],[step*5,'#8198b33d']]){
   const x=-((cx*dx+cy*dy)/unit)%s,y=-((cy*dx-cx*dy)/unit)%s;
   ctx.strokeStyle=color;ctx.beginPath();
   for(let i=-Math.ceil(length/s);i<=Math.ceil(length/s);i++){
    ctx.moveTo(x+i*s,-length);ctx.lineTo(x+i*s,length);
    ctx.moveTo(-length,y+i*s);ctx.lineTo(length,y+i*s);
   }
   ctx.stroke();
  }
 }
 function refresh(){
  if(state.grid&&!raf)raf=requestAnimationFrame(drawGrid);
  const label=db.ctab==='Model'?(v.isPlanView()?'Top':'Custom View'):'Paper';
  if(space.textContent!=='['+label+']')space.textContent='['+label+']';
 }
 v.events.viewChanged.addEventListener(refresh);
 v.events.viewResize.addEventListener(refresh);
 function sync(){
  grid.hidden=!state.grid;bar.hidden=!state.navbar||clean;
  $('vp').hidden=clean;box.hidden=!state.cmdline||clean;
  $('vp').firstChild.textContent=state.navbar?'[−]':'[+]';
  document.body.classList.toggle('fullCanvas',box.hidden);
  send('navigation',state);refresh();
 }
 function navigate(action){
  if(Object.hasOwn(state,action)){state[action]=!state[action];sync();return}
  if(action==='quiet'||action==='normal'){clean=action==='quiet';sync();return}
  if(action==='layout'){requestAnimationFrame(refresh);return}
  if(action==='previous'){
   const box=stack().pop();
   if(box)v.zoomTo(box,1);else dispatch('fit');
  }
  if(['pan','window','in','out','fit','all'].includes(action))remember();
  if(action==='in'||action==='out')v.zoomTo(bounds(action==='in' ? .7 : 1/.7),1);
  if(action==='model')changeLayout('Model');
  if(action==='clean')send('clean');
 }
 function run(action){
  menu.hidden=true;input.blur();
  navigate(action);dispatch(action);
 }
 ui.addEventListener('click',e=>{
  const b=e.target.closest('[data-tool]');if(b)run(b.dataset.tool);
 });
 function list(rows){
  menu.replaceChildren();
  for(const [name,alias,action] of rows){
   const b=document.createElement('button');b.textContent=name+(alias===name?'':'  ('+alias+')');
   b.onmousedown=e=>e.preventDefault();
   b.onclick=()=>{input.value='';menu.hidden=true;action()};menu.append(b);
  }
  menu.hidden=!rows.length;
 }
 space.onclick=()=>{
  if(!state.cmdline)navigate('cmdline');
  const layouts=Array.from(db.objects.layout.newIterator(),r=>r.layoutName).filter(Boolean);
  list([...new Set(['Model',...layouts])].map(name=>[name,name,()=>changeLayout(name)]));
  input.focus();
 };
 function matches(){
  const q=input.value.toUpperCase().trim();
  return commands.filter(([name,key])=>name.startsWith(q)||key.startsWith(q));
 }
 function execute(row){
  if(!row){input.select();return}
  last=row[0];input.value='';run(row[2]);
 }
 function suggest(){
  list(matches().map(row=>[row[0],row[1],()=>execute(row)]));
 }
 $('cmdPick').onclick=()=>{input.focus();suggest()};
 $('cmdRun').onclick=()=>execute(matches()[0]);
 for(const b of ui.querySelectorAll('button'))b.onmousedown=e=>e.preventDefault();
 input.oninput=suggest;
 input.onblur=()=>{menu.hidden=true};
 input.onkeydown=e=>{
  e.stopPropagation();
  if(e.key==='Enter'){
   e.preventDefault();
   const q=input.value.trim().toUpperCase();
   execute(matches().find(([name,key])=>name===q||key===q)||(q?matches()[0]:null));
  }
  if(e.key==='Escape'){input.value='';input.blur()}
  if(e.key==='ArrowUp'&&last){input.value=last;suggest()}
 };
 addEventListener('keydown',e=>{
  if((e.ctrlKey&&e.code==='Digit9')||e.key==='F7'){
   e.preventDefault();e.stopImmediatePropagation();navigate(e.key==='F7'?'grid':'cmdline');
  }
 },true);
 sync();
 return navigate;
}
