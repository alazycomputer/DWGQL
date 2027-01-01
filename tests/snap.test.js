// SPDX-License-Identifier: GPL-3.0-or-later
import assert from 'node:assert/strict';
import {test} from 'node:test';
import {AcDbOsnapMode as mode} from '@mlightcad/data-model';
import {centerTicks,measurePoint} from '../web/snap.js';

// Simulate paper space with a quarter turn, a displaced origin and zoom.
function viewport(scale=4){
 const calls=[];
 return {
  width:400,height:300,calls,isPlanView:()=>true,
  worldToScreen:({x,y})=>({x:200+y*scale,y:100+x*scale}),
  screenToWorld:({x,y})=>({x:(y-100)/scale,y:(x-200)/scale}),
  osnapResolver:{
   acquiredCenterMarks:[],
   resolve(options){calls.push(options);return this.point},
   clearAcquiredCenters(){this.acquiredCenterMarks=[]}
  }
 };
}
test('Distance uses the active space and a pixel aperture for every snap type',()=>{
 const first={x:0,y:0};
 for(const type of [mode.EndPoint,mode.MidPoint,mode.Center,mode.Quadrant,mode.Intersection,mode.Nearest]){
  const v=viewport();
  v.osnapResolver.point={type,x:10,y:12};
  const point=measurePoint(v,{x:252,y:140},first,true);
  assert.deepEqual(v.calls,[{cursorWcs:{x:10,y:13},lastPoint:first,hitRadiusPx:10}]);
  assert.equal(Math.hypot(point.x-first.x,point.y-first.y),Math.hypot(10,12));
  assert.ok(point.snap&&point.marker);
 }
});
test('zoom updates the aperture and distant candidates never move a click',()=>{
 const v=viewport(100);
 v.osnapResolver.point={type:mode.EndPoint,x:1,y:1};
 const screen={x:314,y:200};
 assert.deepEqual(measurePoint(v,screen,null,true),{x:1,y:1.14});
 assert.equal(measurePoint(v,{...screen,touch:true},null,true).snap,'Endpoint');
});
test('free mode and non-plan views skip geometry lookup',()=>{
 const v=viewport(),screen={x:220,y:120};
 assert.deepEqual(measurePoint(v,screen,null,false),{x:5,y:5});
 v.isPlanView=()=>false;
 assert.deepEqual(measurePoint(v,screen,null,true),{x:5,y:5});
 assert.equal(v.calls.length,0);
});
test('failed picks, missing geometry and invalid coordinates preserve raw input',()=>{
 const v=viewport(),screen={x:204,y:116};
 for(const point of [undefined,{x:NaN,y:0,type:mode.Center},{x:4,y:1,type:999}]){
  v.osnapResolver.point=point;
  assert.deepEqual(measurePoint(v,screen,null,true),{x:4,y:1});
 }
 v.osnapResolver.resolve=()=>{throw Error('unsupported')};
 v.osnapResolver.acquiredCenterMarks=[{x:4,y:1}];
 assert.deepEqual(measurePoint(v,screen,null,true),{x:4,y:1});
 assert.equal(centerTicks(v),'');
});
test('acquired centers are projected with the view and hidden on acquisition',()=>{
 const v=viewport();
 v.osnapResolver.acquiredCenterMarks=[{x:4,y:1},{x:400,y:1}];
 assert.equal(centerTicks(v),'M199 116h10M204 111v10');
 assert.equal(centerTicks(v,{snap:'Center',x:4,y:1}),'');
});
