// SPDX-License-Identifier: GPL-3.0-or-later
import {AcApDocManager,acapSetCommandLineVisible} from '@mlightcad/cad-simple-viewer';
import {adjustedLeaders} from './short-leaders.js';
import {inspection} from './inspect.js';
let inspect=()=>{};
import {AcDbDatabaseConverterManager,AcDbFileType,AcDbViewport} from '@mlightcad/data-model';
import {AcDbLibreDwgConverter} from '@mlightcad/libredwg-converter';

const args = new URLSearchParams(location.search);
const root = 'https://input.dwgql.local/'+args.get('id')+'/';
const send = (type,fields={})=>window.chrome.webview.postMessage({type,...fields});
const cover=document.getElementById('cover');
const worker=location.origin+'/libredwg-parser-worker.js';
let manager, ready=false, savedLayout, lastFailures=0, xrefs=0, revision=0;
let canvasRgb=args.get('bg');
function applyCanvas(){
 // MLightCAD reapplies its model/paper defaults on every space change.
 if(/^[0-9a-f]{6}$/i.test(canvasRgb))manager.curView.backgroundColor=parseInt(canvasRgb,16);
}
const frame=()=>new Promise(resolve=>requestAnimationFrame(resolve));
const sendError=error=>send('failure',{message:String(error?.message||error).slice(0,160)});
if(args.has('png')){
 const im=new Image();
 im.alt='Saved drawing preview';
 im.onload=()=>cover.replaceChildren(im);
 im.src=root+'preview.png';
}
function status(message){send('status',{message})}
function info(){
 const db=manager.curDocument.database;
 const tabs=Array.from(db.objects.layout.newIterator(),l=>l.layoutName).filter(Boolean);
 return {xrefs,adjustedLeaders,empty:manager.curView.cadScene.activeLayout?.entityCount===0,layout:db.ctab,layouts:[...new Set(['Model',...tabs])],failures:manager.curView.entityGeometryFailureCount||0};
}
async function fit(smart){
 const v=manager.curView;
 if(smart) await v.zoomToSmartExtents(8000);
 else v.zoomToFitDrawing(8000);
}
async function changeLayout(name,notify=true){
 const request=++revision;
 const db=manager.curDocument.database;
 if(!info().layouts.includes(name))return;
 db.ctab=name;
 manager.setActiveLayout();
 manager.curView.ensureLayoutEntitiesLoaded(db.currentSpaceId,{forceIfEmpty:true});
 await frame();
 const ok=await manager.curView.waitUntilIdle(15000);
 if(request!==revision)return;
 if(name==='Model')await fit(true);else await fit(false);
 if(request!==revision)return;
 applyCanvas();
 await frame();
 const state=info();
 if(request!==revision)return;
 if(notify)send('layout',{...state,partial:!ok||state.failures>lastFailures});
 lastFailures=state.failures;
}
window.chrome.webview.addEventListener('message',async({data})=>{
 if(!ready)return;
 try{
  inspect(data.action);
  if(data.action==='fit')await fit(true);
  if(data.action==='all')await fit(false);
  if(data.action==='layout')await changeLayout(data.name);
  if(data.action==='background'){canvasRgb=data.name;applyCanvas()}
 }catch{send('warning',{message:'Could not apply this view. Try Model or Fit.'})}
});
addEventListener('keydown',e=>{
 if(e.target.tagName==='INPUT'||(e.key==='Escape'&&document.querySelector('#layers:not([hidden]),#picker:not([hidden]),#navigation:not([hidden])')))return;
 if(e.key==='Escape'||e.code==='Space'){e.preventDefault();e.stopImmediatePropagation();if(!e.repeat)send('close')}
 if(e.key==='Home'&&ready){e.preventDefault();fit(!e.shiftKey).catch(sendError)}
},true);
addEventListener('contextmenu',e=>e.preventDefault());
async function run(){
 const file=fetch(root+'input.dwg',{cache:'no-store'}).then(r=>{
  if(!r.ok)throw Error('Drawing unavailable. Reopen the file.');
  return r.arrayBuffer()
 });
 file.catch(()=>{});
 AcDbDatabaseConverterManager.instance.register(AcDbFileType.DWG,new AcDbLibreDwgConverter({
  convertByEntityType:false,useWorker:true,parserWorkerUrl:worker
 }));
 manager=AcApDocManager.createInstance({container:document.getElementById('view'),autoResize:true,
  baseUrl:root,simpleUi:false,notificationCenter:false,builtinOpenFileDialog:false,disableExport:true,
  openFileProgressShowBrand:false,busyIndicatorHost:document.getElementById('busy'),
  webworkerFileUrls:{dwgParser:worker,mtextRender:location.origin+'/mtext-renderer-worker.js'}});
 if(!manager)throw Error('WebGL viewer unavailable.');
 const scene=new Promise((resolve,reject)=>{
  manager.events.initialSceneReady.addEventListener(resolve);
  manager.events.openFailed.addEventListener(e=>reject(new Error('Cannot open this DWG ('+e.phase+').')));
  manager.events.documentRead.addEventListener(e=>{
   status('Drawing geometry…');
   const db=e.doc.database;
   const table=db.tables.blockTable;
   const sheet=table.getAt('*Paper_Space');
   for(const record of table.newIterator()){
    if(record.isXref||record.isOverlayReference)xrefs++;
   }
   const hasGeometry=(record,ignoreViewports=false)=>{
    if(!record)return false;
    for(const entity of record.newIterator()){
     if(entity.visible===false||entity.invisible===true)continue;
     if(ignoreViewports && entity instanceof AcDbViewport)continue;
     return true;
    }
    return false;
   };
   savedLayout=db.tilemode?'Model':(sheet && db.objects.layout.getBtrIdAt(sheet.objectId)?.layoutName);
   // Viewport-only sheets may contain no rendered geometry. Prefer Model when available.
   if((db.tilemode||!hasGeometry(sheet,true))&&hasGeometry(table.modelSpace)){
    db.tilemode=1;
    db.currentSpaceId=db.tables.blockTable.modelSpace.objectId;
   }
  });
 });
 scene.catch(()=>{});
 // Keep the saved view until the first non-empty progressive frame.
 const firstFrame=manager.curView.sceneRenderCount;
 const watch=setInterval(()=>{
  const view=manager.curView;
  if(view.sceneRenderCount>firstFrame && view.cadScene.activeLayout?.entityCount>0 &&
      view.getDrawingExtents() && !ready){
   clearInterval(watch);
   cover.hidden=true;
   status('Rendering · Some details are still loading…');
  }
 },160);
 status('Reading DWG…');
 const ok=await manager.openDocument('preview.dwg',await file,{mode:0,progressiveRendering:true,
  openViewMode:'extents',textLoading:'blocking',convertInvisibleLayers:false,convertAllLayouts:false});
 if(!ok)throw Error('LibreDWG could not read this drawing.');
 const event=await scene;
 clearInterval(watch);
 const v=manager.curView;
 const idle=await v.waitUntilIdle(12000);
 if(info().empty && info().layout!=='Model'){
  status('Empty layout - Loading model space...');
  await changeLayout('Model',false);
 }
 if(event.partialGeometry&&manager.curDocument.database.ctab==='Model')await fit(true);
 manager.hideBusyIndicator();
 v.setNavigationEnabled(true);
 acapSetCommandLineVisible(false);
 applyCanvas();
 await frame();await frame();
 const state=info();
 if(state.empty)throw Error('No visible drawing entities. Use the saved preview.');
 lastFailures=state.failures;
 ready=true;
 inspect=inspection(manager,send);
 cover.hidden=true;
 send('ready',{...state,savedLayout,partial:!!(v.sceneRenderFailureCount>0||event.partialGeometry||event.recoveredPartialContent||!idle||lastFailures)});
}
run().catch(sendError);
