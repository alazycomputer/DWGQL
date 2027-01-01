// SPDX-License-Identifier: GPL-3.0-or-later
// Bind DWG model spaces to the original block definitions before conversion.
// INSERT still owns position, scale, rotation and any host-side clip filter.
const MiB=1024*1024;
const upper=s=>String(s).toUpperCase();
const symbols=['LTYPE','STYLE','DIMSTYLE','LAYER','BLOCK_RECORD'];
const isSpace=name=>/^\*?(?:model|paper)_space\d*$/i.test(name);
const isRef=b=>!!(b.flags&12)&&!b.name.includes('|');
const rows=(doc,table)=>doc.tables[table]?.entries||[];

// Only ever ask the host for a relative path. If the saved location is
// outside the project, try the same filename beside the drawing instead.
// The host independently rejects escaped paths, reparse points and devices.
function localPath(record,folder){
 const raw=(record.xrefPath||record.name+'.dwg').replaceAll('\\','/');
 if(/^\/\/|^[a-z]+:\/\//i.test(raw)||!/^.+\.dwg$/i.test(raw))return;
 const parts=raw.split('/');
 const file=parts.pop();
 if(!file||file.length<=4)return;
 let dir=folder.slice();
 if(/^(?:\/|[a-z]:\/)/i.test(raw))dir=folder;
 else for(const part of parts){
  if(part===''||part==='.')continue;
  if(part==='..'){
   if(!dir.length){dir=folder;break}
   dir.pop();
  }else dir.push(part);
 }
 if([...dir,file].some(s=>/[<>:"|?*\x00-\x1f]|[. ]$/.test(s)))return;
 return [...dir,file].join('/');
}

// Map imported table names to the host's saved Xref overrides, if any.
// Handle strings cannot collide with the hexadecimal handles of the host.
function bind(host,ref,child,id){
 const entries=rows(child,'BLOCK_RECORD');
 const space=entries.find(b=>/^\*?model_space$/i.test(b.name));
 if(!space?.entities)throw Error('Missing Xref model space.');
 const blocks=entries.filter(b=>!isSpace(b.name)&&!b.name.includes('|')&&!(b.flags&8));
 const overlays=new Set(entries.filter(b=>b.flags&8).map(b=>upper(b.name)));
 const names={},handles=new Map(),pending=[],nested=[];
 const prefix=ref.name+'|';
 const handle=h=>handles.get(h)||('X'+id+':'+h);
 for(const table of symbols){
  const target=rows(host,table);
  const existing=new Map(target.map(r=>[upper(r.name),r]));
  const map=names[table]=new Map();
  for(const item of table==='BLOCK_RECORD'?blocks:rows(child,table)){
   if(table==='LTYPE'&&/^(bylayer|byblock|continuous)$/i.test(item.name))continue;
   const name=prefix+item.name;
   const saved=existing.get(upper(name));
   map.set(upper(item.name),saved?.name||name);
   if(saved)handles.set(item.handle,saved.handle);
   if(saved&&table!=='BLOCK_RECORD')continue;
   const record={...item,name:saved?.name||name,handle:handle(item.handle),
    ownerHandle:target[0]?.ownerHandle};
   if(table==='BLOCK_RECORD'){
    record.layout='';
    if(isRef(item)){
     record.xrefPath=item.xrefPath||item.name+'.dwg';
     nested.push(saved||record);
    }
   }
   pending.push({table,target,record,saved});
  }
 }
 const lineType=s=>names.LTYPE.get(upper(s))||s;
 const blockName=s=>names.BLOCK_RECORD.get(upper(s))||prefix+s;
 function styleSymbol(table,value){
  if(!value||value==='.')return value;
  const key=typeof value==='number'?value.toString(16):value;
  const item=rows(child,table).find(r=>upper(r.handle)===upper(key));
  return names[table].get(upper(item?.name||value))||value;
 }
 function remap(entity,owner){
  entity.handle=handle(entity.handle);
  entity.ownerBlockRecordSoftId=owner;
  // Child extension dictionaries are not part of the imported geometry.
  // Never let their original ids pick up unrelated dictionaries in the host.
  for(const key of ['extensionDictionary','ownerDictionaryHardId','ownerDictionarySoftId',
   'arcHandle','imageDefHandle','blockRecordHandle','blockContentId','pointCloudDefHandle']){
   if(entity[key])entity[key]=handle(entity[key]);
  }
  entity.layer=names.LAYER.get(upper(entity.layer||'0'))||prefix+(entity.layer||'0');
  if(entity.lineType)entity.lineType=lineType(entity.lineType);
  if(entity.styleName){
   const styles=/^(DIMENSION|LEADER|TOLERANCE)$/.test(entity.type)?names.DIMSTYLE:names.STYLE;
   entity.styleName=styles.get(upper(entity.styleName))||entity.styleName;
  }
  if(entity.name&&/^(INSERT|DIMENSION|ACAD_TABLE)$/.test(entity.type))entity.name=blockName(entity.name);
  if(entity.attribs)for(const attr of entity.attribs)remap(attr,entity.handle);
 }
 function body(entities,owner){
  let n=0;
  for(const e of entities){
   // An overlay is visible in its direct parent only.
   if(e.type==='INSERT'&&overlays.has(upper(e.name)))continue;
   remap(e,owner);
   entities[n++]=e;
  }
  entities.length=n;
  return entities;
 }
 for(const {table,record} of pending){
  if(table==='BLOCK_RECORD')body(record.entities,record.handle);
  if(table==='LAYER')record.lineType=lineType(record.lineType);
  if(table==='DIMSTYLE'){
   record.DIMTXSTY=styleSymbol('STYLE',record.DIMTXSTY);
   for(const key of ['DIMBLK','DIMBLK1','DIMBLK2','DIMLDRBLK'])
    record[key]=styleSymbol('BLOCK_RECORD',record[key]);
  }
 }
 // Finish remapping before modifying the host, so a malformed attachment
 // cannot leave it with half a set of symbol definitions.
 ref.entities=body(space.entities,ref.handle);
 ref.basePoint=child.header?.INSBASE||ref.basePoint||space.basePoint;
 for(const {record,target,saved} of pending){
  if(saved)Object.assign(saved,record);
  else target.push(record);
 }
 return nested;
}

export async function resolveXrefs(model,root,parseChild,startFolder=[]){
 const result={loaded:0,missing:0,skipped:0};
 const active=new Set();
 let attempts=0,remaining=24*MiB,entities=250000;
 async function load(ref,folder){
  let key;
  try{
   const path=localPath(ref,folder);
   if(!path||attempts>=8||active.size>=3||active.has(upper(path))||remaining<=0||entities<=0){
    result.skipped++;return;
   }
   key=upper(path);
   active.add(key);
   const id=++attempts;
   const response=await fetch(root+'xref/'+encodeURIComponent(path),{cache:'no-store',redirect:'error'});
   if(!response.ok){result.missing++;return}
   const limit=Math.min(16*MiB,remaining);
   if(Number(response.headers.get('content-length'))>limit){
    await response.body?.cancel();result.skipped++;return;
   }
   const data=await response.arrayBuffer();
   if(!data.byteLength||data.byteLength>limit){result.skipped++;return}
   remaining-=data.byteLength;
   const child=await parseChild(data);
   for(const block of rows(child,'BLOCK_RECORD'))entities-=block.entities.length;
   if(entities<0){result.skipped++;return}
   const nested=bind(model,ref,child,id);
   result.loaded++;
   const dir=path.split('/').slice(0,-1);
   for(const next of nested)await load(next,dir);
  }catch{
   // Failure to open a dependency must not prevent previewing its parent.
   result.missing++;
  }finally{if(key)active.delete(key)}
 }
 for(const ref of rows(model,'BLOCK_RECORD').filter(isRef))await load(ref,startFolder);
 return result;
}
