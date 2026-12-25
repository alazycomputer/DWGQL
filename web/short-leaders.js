// data-model 1.16.31 constructs a cubic spline for every splined leader.
// A two- or three-vertex leader cannot support degree three. One invalid
// leader would make the engine drop its entire containing block. Use the
// engine's degree-aware factory only for those short leaders, in memory.
import {AcDbLeader} from '@mlightcad/data-model';
import {AcGeSpline3d} from '@mlightcad/geometry-engine';
export let adjustedLeaders=0;
const shortLeaders=new WeakMap();
const prototype=AcDbLeader.prototype;
const spline=Object.getOwnPropertyDescriptor(prototype,'splineGeo');
if(spline?.configurable && spline.get){
 Object.defineProperty(prototype,'splineGeo',{...spline,get(){
  if(!this.isSplined||this.numVertices<2||this.numVertices>=4)return spline.get.call(this);
  if(!shortLeaders.has(this)){
   const curve=AcGeSpline3d.fromFitPoints(this.vertices,'Uniform',this.numVertices-1,false);
   shortLeaders.set(this,curve||undefined);
   adjustedLeaders++;
  }
  return shortLeaders.get(this);
 }});
}
