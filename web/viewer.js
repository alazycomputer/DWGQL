// SPDX-License-Identifier: GPL-3.0-or-later
import {AcApDocManager,acapSetCommandLineVisible} from '@mlightcad/cad-simple-viewer';
import {adjustedLeaders} from './short-leaders.js';
import {adjustFills} from './fills.js';
import {inspection} from './inspect.js';
import {navigation} from './navigation.js';
let inspect=()=>{},navigate=()=>{};
import {AcDbDatabaseConverterManager,AcDbFileType,AcDbViewport} from '@mlightcad/data-model';
import {resolveXrefs} from './xrefs.js';
import {MemoryDwgConverter} from './memory.js';

const args = new URLSearchParams(location.search);
const root = 'https://input.dwgql.local/'+args.get('id')+'/';
const send = (type,fields={})=>window.chrome.webview.postMessage({type,...fields});
const cover=document.getElementById('cover');
const worker=location.origin+'/libredwg-parser-worker.js';
let manager, ready=false, savedLayout, lastFailures=0, xrefs=0, loadedRefs=0, revision=0;
const framed=new Set();
let fitting;
let canvasRgb=args.get('bg');
function applyCanvas(){
 // MLightCAD reapplies its model/paper defaults on every space change.
 if(/^[0-9a-f]{6}$/i.test(canvasRgb)){
  manager.curView.backgroundColor=parseInt(canvasRgb,16);
  document.body.style.backgroundColor='#'+canvasRgb;
 }
}
const frame=()=>new Promise(resolve=>requestAnimationFrame(resolve));
const sendError=error=>send('failure',{message:String(error?.message||error).slice(0,160)});
const viewWarning=()=>send('warning',{message:'Could not apply this view. Try Model or Fit.'});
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
 return {xrefs,loadedRefs,adjustedLeaders,empty:manager.curView.cadScene.activeLayout?.entityCount===0,layout:db.ctab,layouts:[...new Set(['Model',...tabs])],failures:manager.curView.entityGeometryFailureCount||0};
}
async function fit(smart){
 const v=manager.curView;
 // Smart extents may yield between batches. Finish on the original camera
 // before another layout takes over, including a toolbar or keyboard fit.
 const request=revision;
 while(fitting)await fitting.catch(()=>{});
 if(request!==revision)return;
 const current=smart?v.zoomToSmartExtents(8000):
  new Promise(done=>v.zoomToFitDrawing(8000,undefined,done));
 fitting=current;
 try{await current}finally{if(fitting===current)fitting=null}
}
async function changeLayout(name,notify=true){
 const db=manager.curDocument.database;
 if(!info().layouts.includes(name))return;
 const request=++revision;
 while(fitting)await fitting.catch(()=>{});
 if(request!==revision)return;
 const v=manager.curView;
 db.ctab=name;
 manager.setActiveLayout();
 v.ensureLayoutEntitiesLoaded(db.currentSpaceId,{forceIfEmpty:true});
 navigate('layout');
 applyCanvas();
 await frame();
 if(request!==revision)return;
 // Each layout owns its own camera. Frame once, then preserve the user's
 // last pan and zoom when comparing sheets or returning to model space.
 const revisit=framed.has(db.currentSpaceId);
 const ok=(revisit&&!v.isProcessingEntities)||await v.waitUntilIdle(15000);
 if(request!==revision)return;
 if(!revisit)await fit(name==='Model');
 if(request!==revision)return;
 await frame();
 if(request!==revision)return;
 const state=info();
 if(ok&&!state.empty)framed.add(db.currentSpaceId);
 if(notify)send('layout',{...state,partial:!ok||state.failures>lastFailures});
 lastFailures=state.failures;
}
window.chrome.webview.addEventListener('message',async({data})=>{
 if(!ready)return;
 try{
  inspect(data.action);
  if(data.action!=='layout')navigate(data.action);
  if(data.action==='fit')await fit(true);
  if(data.action==='all')await fit(false);
  if(data.action==='layout')await changeLayout(data.name);
  if(data.action==='background'){canvasRgb=data.name;applyCanvas()}
 }catch{viewWarning()}
});
addEventListener('keydown',e=>{
 if(e.target.isContentEditable||e.target.closest?.('input,textarea,select,#layers')||
   (e.code==='Space'&&e.target.closest?.('button,[role="button"]'))||
   (e.key==='Escape'&&document.querySelector('#layers:not([hidden]),#picker:not([hidden]),#navigation:not([hidden])')))return;
 if(e.key==='Escape'||e.code==='Space'){e.preventDefault();e.stopImmediatePropagation();if(!e.repeat)send('close')}
 if(e.key==='Home'&&ready){e.preventDefault();fit(!e.shiftKey).catch(viewWarning)}
},true);
addEventListener('contextmenu',e=>e.preventDefault());
async function run(){
 const file=fetch(root+'input.dwg',{cache:'no-store'}).then(r=>{
  if(!r.ok)throw Error('Drawing unavailable. Reopen the file.');
  return r.arrayBuffer()
 });
 file.catch(()=>{});
 AcDbDatabaseConverterManager.instance.register(AcDbFileType.DWG,new MemoryDwgConverter({
  convertByEntityType:false,useWorker:true,parserWorkerUrl:worker
 },async (model,parseChild)=>{
  if(!model.tables.BLOCK_RECORD.entries.some(b=>b.flags&12))return;
  status('Loading local DWG references…');
  const result=await resolveXrefs(model,root,parseChild,(args.get('folder')||'').split('/').filter(Boolean));
  loadedRefs=result.loaded;
  xrefs=loadedRefs+result.missing+result.skipped;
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
 let event;
 try{
  const bytes=await file;
  // In the pinned viewer a progressive paint redraws the entire growing scene.
  // Keep first paint and camera input immediate, but redraw less often while
  // opening large models. Each preview runs in its own WebView document.
  const viewClass=manager.curView.constructor;
  if(bytes.byteLength>16*1024*1024 && viewClass.PROGRESSIVE_OPEN_PAINT_INTERVAL_MS===2500){
   viewClass.PROGRESSIVE_OPEN_PAINT_INTERVAL_MS=6500;
   if(viewClass.PROGRESSIVE_OPEN_YIELD_BUDGET_MS===32)viewClass.PROGRESSIVE_OPEN_YIELD_BUDGET_MS=64;
  }
  const ok=await manager.openDocument('preview.dwg',bytes,{mode:0,progressiveRendering:true,
   openViewMode:'extents',textLoading:'blocking',convertInvisibleLayers:false,convertAllLayouts:false});
  if(!ok)throw Error('LibreDWG could not read this drawing.');
  event=await scene;
 }finally{clearInterval(watch)}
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
 const hiddenMasks=adjustFills(manager);
 await frame();await frame();
 const state=info();
 if(state.empty)throw Error('No visible drawing entities. Use the saved preview.');
 if(idle)framed.add(manager.curDocument.database.currentSpaceId);
 lastFailures=state.failures;
 ready=true;
 inspect=inspection(manager,send);
 navigate=navigation(manager,send,action=>{
  inspect(action);
  if(action==='fit'||action==='all')fit(action==='fit').catch(viewWarning);
 },name=>{
  inspect('layout');
  return changeLayout(name).catch(viewWarning);
 });
 cover.hidden=true;
 send('ready',{...state,hiddenMasks,savedLayout,partial:!!(v.sceneRenderFailureCount>0||event.partialGeometry||event.recoveredPartialContent||!idle||lastFailures)});
}
run().catch(sendError);
