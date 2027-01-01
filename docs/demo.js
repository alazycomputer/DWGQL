// Original schematic drawing for the website. One SVG unit represents 25 mm.
'use strict';
const $=id=>document.getElementById(id);
const plan=$('plan');
const vb=plan.parentElement;
const colors={White:'ffffff',Cream:'fffff5',Deep:'211e30',Grey:'c8c8c8','OLED Black':'000000',Drafting:'212830'};
Object.entries(colors).forEach(([name,hex])=>{
 const b=document.createElement('button');
 b.title=name;b.setAttribute('aria-label',name);b.style.background='#'+hex;
 b.onclick=()=>{
  vb.style.setProperty('--bg','#'+hex);vb.classList.toggle('light',parseInt(hex.slice(0,2),16)>120);
  $('tone').textContent=name;
  for(const other of $('swatches').children)other.setAttribute('aria-pressed',other===b);
 };
 $('swatches').append(b);
});
$('swatches').lastElementChild.click();
function repeat(n,f){return Array.from({length:n},(_,i)=>f(i)).join('')}
const path=(d,s='')=>'<path d="'+d+'" '+s+'/>';
const rect=(x,y,w,h,r=0)=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" rx="'+r+'"/>';
const circle=(x,y,r)=>'<circle cx="'+x+'" cy="'+y+'" r="'+r+'"/>';
const label=(x,y,t,size=10)=>'<text x="'+x+'" y="'+y+'" font-size="'+size+'">'+t+'</text>';
const use=(id,x,y,transform='')=>'<use href="#'+id+'" transform="translate('+x+' '+y+') '+transform+'"/>';
const group=(id,body)=>'<g id="'+id+'">'+body+'</g>';
const layer=(name,ink,body,width=1.15)=>'<g id="'+name+'" fill="none" stroke="var(--'+ink+')" stroke-width="'+width+'" style="color:var(--'+ink+')">'+body+'</g>';
const defs='<defs><pattern id="grid" width="20" height="20" patternUnits="userSpaceOnUse"><path d="M20 0H0V20" fill="none" stroke="var(--grid)" opacity=".23" stroke-width=".7"/></pattern>'+
'<pattern id="hatch" width="5" height="5" patternUnits="userSpaceOnUse"><path d="M0 5L5 0" stroke="var(--wall)" opacity=".7" stroke-width="1"/></pattern>'+
group('plant',circle(0,0,19)+circle(0,0,16)+repeat(12,i=>'<path d="M0 0Q-10 -8 0 -23Q7 -10 0 0" transform="rotate('+i*30+')"/>'))+
group('chair',rect(-10,-11,20,20,5)+path('M-11 0V7Q0 15 11 7V0'))+
group('bed',rect(0,0,80,87,2)+rect(2,2,76,82,3)+rect(6,6,31,15,3)+rect(43,6,31,15,3)+path('M2 25H78M2 30H78M60 84L78 68M63 84L78 71')+rect(-21,0,18,20)+rect(83,0,18,20)+circle(-12,10,5)+circle(92,10,5))+
group('door',path('M0 0V35H-2V0M0 35A35 35 0 0 0 35 0'))+
group('bath',rect(0,0,64,33,3)+rect(4,4,56,25,10)+circle(13,17,2))+
group('wc',rect(0,0,22,8,2)+rect(2,8,18,21,8)+rect(5,11,12,15,6))+
group('sofa',rect(0,0,108,37,6)+rect(6,0,96,7,2)+rect(1,7,7,28,3)+rect(100,7,7,28,3)+repeat(3,i=>rect(8+i*31,7,30,28,4)))+
'</defs>';
const walls=layer('Walls','wall','<g fill="url(#hatch)">'+
rect(90,66,224,9)+rect(355,66,335,9)+rect(90,75,9,295)+rect(681,75,9,295)+
rect(90,370,206,9)+rect(466,370,224,9)+rect(273,75,7,75)+rect(273,185,7,185)+
rect(99,194,122,7)+rect(256,194,17,7)+rect(511,75,7,75)+rect(511,185,7,185)+rect(518,194,163,7)+
rect(355,75,6,74)+rect(361,143,60,6)+rect(456,143,55,6)+rect(606,149,6,45)+
'</g>'+path('M296 372H466V377H296Z M380 372V377 M314 66H355M314 75H355')+
repeat(4,i=>'<g transform="translate('+(i%2?558:129)+' '+(i<2?66:370)+')"><rect width="95" height="9" fill="var(--bg)"/>'+path('M0 3H95M0 6H95M47 0V9')+'</g>'),1.6);
const doors=layer('Doors','door',use('door',314,75,'scale(1.17 1.17)')+use('door',273,150,'rotate(90)')+use('door',221,201)+use('door',518,150,'rotate(90) scale(1 -1)')+use('door',421,143,'scale(1 -1)')+path('M296 368H374M466 368H388M366 364L374 368L366 372M396 364L388 368L396 372'));
const fixtures=layer('Furniture','furn',
use('bed',139,77)+use('bed',562,77)+rect(101,223,23,124)+repeat(4,i=>rect(101,223+i*31,23,31)+path('M101 '+(223+i*31)+'l23 31'))+
rect(127,334,119,32)+use('chair',187,321,'rotate(180)')+rect(170,342,34,17)+rect(136,339,20,22)+
use('wc',374,77)+use('bath',442,77)+rect(365,116,36,23)+rect(371,120,24,14,5)+
rect(645,205,32,135)+rect(570,340,107,27)+repeat(4,i=>rect(645,205+34*i,32,33))+
rect(651,212,20,21,3)+circle(661,221,2)+repeat(4,i=>circle(654+13*(i%2),284+13*Math.floor(i/2),5))+
rect(548,231,40,91)+rect(552,235,32,83)+use('chair',534,262,'rotate(90)')+use('chair',534,291,'rotate(90)')+
use('sofa',308,254,'rotate(-90)')+use('sofa',313,292)+rect(360,225,71,39,5)+circle(380,242,9)+circle(400,248,6)+
rect(489,207,16,102)+rect(490,224,4,68)+rect(354,190,107,144,3)+use('chair',443,304,'rotate(-45) scale(1.6)')+
rect(286,79,19,61)+rect(617,170,62,20),1.05);
const gardens=layer('Landscape','green',use('plant',144,303,'scale(.75)')+use('plant',488,346,'scale(.8)')+use('plant',660,128,'scale(.6)')+
rect(281,385,227,41)+rect(284,388,221,35)+repeat(9,i=>use('plant',296+i*24,405,'scale(.68)'))+
use('plant',322,349,'scale(.63)')+use('plant',249,110,'scale(.7)'),.9);
const notes=layer('Labels','wall',label(185,184,'BEDROOM 01')+label(568,184,'BEDROOM 02')+label(331,121,'ENTRY',9)+label(430,131,'BATH',9)+label(182,270,'STUDIO')+label(390,207,'LIVING')+label(616,262,'KITCHEN',9)+label(396,362,'TERRACE',9));
function dimension(points,y,from){
 return points.map((x,i)=>path('M'+x+' '+from+'V'+(y-6)+' M'+(x-4)+' '+(y+4)+'l8 -8')+(i?label((x+points[i-1])/2,y-6,String((x-points[i-1])*25)):'' )).join('')+path('M'+points[0]+' '+y+'H'+points.at(-1));
}
const dims=layer('Dimensions','dim',dimension([90,276,358,514,690],49,65)+dimension([90,690],24,43)+
'<g transform="rotate(-90)">'+dimension([-379,-197,-66],67,89)+dimension([-379,-66],42,61)+'</g>'+
path('M90 384V453 M690 384V453 M90 445H690 M86 449l8 -8 M686 449l8 -8')+label(390,438,'15 000')+
circle(732,379,15)+path('M732 398V357M724 391L732 357L740 391L732 382Z')+label(732,349,'N',12),.85);
plan.innerHTML=defs+'<style>#plan text{fill:currentColor;stroke:none;text-anchor:middle;font-family:Consolas,monospace;letter-spacing:1px}</style>'+
'<rect width="780" height="480" fill="url(#grid)" id="graph"/>'+
group('paper',rect(17,14,746,452)+rect(22,19,736,442)+path('M22 414H758M470 414V461M651 414V461')+label(145,442,'GARDEN HOUSE   /   STUDY',14)+label(551,442,'DWGQL',16)+'<text x="704" y="442" id="sheet">A1</text>')+
'<defs><clipPath id="area"><rect x="24" y="20" width="732" height="392"/></clipPath></defs><g id="clip">'+group('drawing',walls+doors+fixtures+gardens+notes+dims)+'</g><path stroke="#ffbb44" stroke-width="2" fill="none" id="segment"/>';
$('paper').setAttribute('fill','none');$('paper').setAttribute('stroke','var(--wall)');$('paper').style.color='var(--wall)';
const layers=['Walls','Furniture','Doors','Landscape','Dimensions','Labels'];
for(const id of layers){
 const row=document.createElement('label'),box=document.createElement('input'),swatch=document.createElement('i');
 box.type='checkbox';box.checked=true;swatch.style.background=getComputedStyle($(id)).color;
 box.onchange=()=>$(id).style.display=box.checked?'':'none';
 row.append(box,swatch,id);$('checks').append(row);
}
$('reset').onclick=()=>document.querySelectorAll('#checks input:not(:checked)').forEach(box=>box.click());
let tab=0,pan=null,z=1,x=0,y=0,measuring=false,start=null;
const base=()=>[[1,0,0],[.87,49,19],[2.3,-475,-367]][tab];
function update(){
 const [factor,left,top]=base();
 $('drawing').setAttribute('transform','translate('+(left+x)+' '+(top+y)+') scale('+(factor*z)+')');
 $('scale').textContent=Math.round(z*100)+'%';
}
// This SVG sample demonstrates wall endpoints and midpoints only.
// Use the screen transform for a constant pointer radius at every zoom.
const wallPoints=[];
for(const wall of plan.querySelectorAll('#Walls > g[fill] > rect')){
 const x=wall.x.baseVal.value,y=wall.y.baseVal.value;
 const w=wall.width.baseVal.value,h=wall.height.baseVal.value;
 for(const [a,b] of [[0,0],[1,0],[1,1],[0,1],[.5,0],[.5,1],[0,.5],[1,.5]])
  wallPoints.push({x:x+a*w,y:y+b*h,kind:a===.5||b===.5?'Midpoint':'Endpoint'});
}
const mark=document.createElementNS('http://www.w3.org/2000/svg','path');
mark.id='snapMark';plan.append(mark);
function pick(e,p){
 let best=null,dist=e.pointerType==='touch'?14:9;
 const scale=plan.getScreenCTM().a;
 if(!e.shiftKey&&$('Walls').style.display!=='none'){
  const [factor,left,top]=base();
  for(const point of wallPoints){
   const q={x:left+x+point.x*factor*z,y:top+y+point.y*factor*z,kind:point.kind};
   if(tab&&(q.x<24||q.x>756||q.y<20||q.y>412))continue;
   const delta=Math.hypot(p.x-q.x,p.y-q.y)*scale;
   if(delta<dist){best=q;dist=delta}
  }
 }
 if(!best){mark.removeAttribute('d');return p}
 const r=6/scale;
 mark.setAttribute('d',best.kind==='Endpoint'?
  'M'+(best.x-r)+' '+(best.y-r)+'h'+2*r+'v'+2*r+'h'+(-2*r)+'Z':
  'M'+best.x+' '+(best.y-r)+'l'+r+' '+2*r+'h'+(-2*r)+'Z');
 return best;
}
function promptPoint(p){
 const tip=p.kind?p.kind+' · ':'';
 $('hint').textContent=tip+(start?'Select second point':'Select first point');
}
function measure(on){
 mark.removeAttribute('d');
 measuring=on;start=null;$('segment').setAttribute('d','');
 $('measure').setAttribute('aria-pressed',on);plan.classList.toggle('measure',on);
 $('hint').hidden=!on;$('hint').textContent='Select first point';
}
function fit(){x=y=0;z=1;measure(false);update()}
const tabs=document.querySelectorAll('.tabs button');
tabs.forEach((b,i)=>b.onclick=()=>{
 tab=i;tabs.forEach(t=>t.setAttribute('aria-pressed',t===b));
 $('graph').style.display=i?'none':'';
 $('paper').style.display=i?'':'none';$('sheet').textContent='A'+i;
 $('clip').setAttribute('clip-path',i?'url(#area)':'none');fit();
});
tabs[0].click();
$('fit').onclick=fit;
function panel(show){$('panel').hidden=!show;$('layers').setAttribute('aria-expanded',show);measure(false)}
$('layers').onclick=()=>panel($('panel').hidden);
$('close').onclick=()=>panel(false);
$('measure').onclick=()=>{const on=!measuring;panel(false);measure(on)};
function zoom(step,px=390,py=240){
 const [f,left,top]=base(),next=Math.max(.7,Math.min(9,z*step));
 x=px-left-(px-left-x)*next/z;y=py-top-(py-top-y)*next/z;
 z=next;measure(false);update();
}
$('plus').onclick=()=>zoom(1.3);$('minus').onclick=()=>zoom(1/1.3);
const pos=e=>new DOMPoint(e.clientX,e.clientY).matrixTransform(plan.getScreenCTM().inverse());
plan.onpointerdown=e=>{
 const p=measuring?pick(e,pos(e)):pos(e);
 if(measuring){
  if(!start){start=p;promptPoint(p);$('segment').setAttribute('d','');return}
  line(p);start=null;return;
 }
 plan.setPointerCapture(e.pointerId);pan={x:p.x-x,y:p.y-y};
};
function line(p){
 $('segment').setAttribute('d','M'+start.x+' '+start.y+'L'+p.x+' '+p.y);
 $('hint').textContent=(p.kind?p.kind+' · ':'')+'≈ '+Math.round(Math.hypot(start.x-p.x,start.y-p.y)*25/(z*base()[0]))+' mm';
}
plan.onpointermove=e=>{
 const p=pos(e);
 if(pan){x=p.x-pan.x;y=p.y-pan.y;update()}
 if(!measuring)return;
 const q=pick(e,p);
 if(start)line(q);
 else if(!$('segment').getAttribute('d'))promptPoint(q);
};
plan.onpointerleave=()=>mark.removeAttribute('d');
plan.onlostpointercapture=()=>pan=null;
plan.ondblclick=()=>{if(!measuring)fit()};
document.addEventListener('keydown',e=>{if(e.key==='Escape')panel(false)});

// Only this collection uses screenshots. The SVG above stays interactive.
const shots=Array.from(document.querySelectorAll('.views a'));
function showShot(link){
 for(const other of shots)other.removeAttribute('aria-current');
 link.setAttribute('aria-current','true');
 $('full').href=link.href;
 $('shot').alt=link.dataset.alt;
 $('shot').src=link.href;
 $('shot-title').textContent='0'+(shots.indexOf(link)+1)+' / 0'+shots.length+'   '+link.querySelector('strong').textContent;
 $('shot-description').replaceChildren(link.querySelector('span').cloneNode(true));
}
shots.forEach(link=>link.addEventListener('click',event=>{
 if(event.ctrlKey||event.metaKey||event.shiftKey||event.altKey)return;
 event.preventDefault();
 showShot(link);
}));
showShot(shots[0]);
