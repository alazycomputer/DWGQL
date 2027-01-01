// SPDX-License-Identifier: GPL-3.0-or-later
import {AcDbOsnapMode as mode} from '@mlightcad/data-model';

// The view already indexes visible entities, transformed block children and
// paper viewports. Reuse its resolver rather than indexing the drawing again.
const symbols=new Map([
 [mode.EndPoint,['Endpoint','M-6 -6H6V6H-6Z']],
 [mode.MidPoint,['Midpoint','M0 -7L7 5H-7Z']],
 [mode.Center,['Center','M-7 0a7 7 0 1 0 14 0a7 7 0 1 0 -14 0']],
 [mode.Quadrant,['Quadrant','M0 -8L8 0L0 8L-8 0Z']],
 [mode.Intersection,['Intersection','M-6 -6L6 6M6 -6L-6 6']],
 [mode.Nearest,['Nearest','M-6 -6H6L-6 6H6Z']]
]);

export function measurePoint(view,screen,lastPoint,enabled){
 const raw=view.screenToWorld(screen);
 if(!enabled||!view.isPlanView())return raw;
 const radius=screen.touch?18:10;
 try{
  const point=view.osnapResolver.resolve({cursorWcs:raw,lastPoint,hitRadiusPx:radius});
  if(!point||!Number.isFinite(point.x)||!Number.isFinite(point.y))return raw;
  const symbol=symbols.get(point.type);
  if(!symbol)return raw;
  // Check in CSS pixels even if the active viewport is rotated or scaled.
  const p=view.worldToScreen(point);
  if(Math.hypot(p.x-screen.x,p.y-screen.y)<=radius){
   return {x:point.x,y:point.y,snap:symbol[0],marker:symbol[1]};
  }
 }catch{
  // A malformed or unsupported entity must not disable free measurements.
  view.osnapResolver.clearAcquiredCenters();
 }
 return raw;
}

export function centerTicks(view,point){
 let d='';
 for(const c of view.osnapResolver.acquiredCenterMarks){
  const {x,y}=view.worldToScreen(c);
  if(!(x>=0&&x<=view.width&&y>=0&&y<=view.height))continue;
  if(point?.snap==='Center'&&point.x===c.x&&point.y===c.y)continue;
  d+='M'+(x-5)+' '+y+'h10M'+x+' '+(y-5)+'v10';
 }
 return d;
}
