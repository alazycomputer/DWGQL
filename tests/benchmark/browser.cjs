const {chromium}=require('playwright-core'),fs=require('fs'),path=require('path');
const [input,output]=process.argv.slice(2);
(async()=>{
let browser; const failures=new Set(), start=performance.now(); let logs=0;
try{
 browser=await chromium.launch({executablePath:process.env.DWGQL_BROWSER,channel:process.env.DWGQL_BROWSER?undefined:'chrome',headless:true,args:['--disable-background-networking','--enable-precise-memory-info','--enable-unsafe-swiftshader','--disable-dev-shm-usage']});
 const ctx=await browser.newContext({viewport:output.endsWith('.tabs')?{width:1500,height:940}:{width:1600,height:1000},serviceWorkers:'block'});
 const page=await ctx.newPage();
 page.on('pageerror',e=>{if(logs++<15)console.error(e.stack?.slice(0,550))});
 page.on('console',m=>{if(['warning','error','log'].includes(m.type())&&logs++<20)console.error(m.text().slice(0,220))});
 const fonts=JSON.parse(fs.readFileSync('Assets/fonts.json','utf8').replace(/^\uFEFF/,''));
 const files=new Map();
 for(const f of fonts){
 let name=f.file;
 const file=path.join(process.env.DWGQL_FONTS||path.join(process.env.WINDIR||'.','Fonts'),name.replace(/\.woff$/,'.ttf'));
 if(/^[\w@ .-]+$/.test(name)&&fs.existsSync(file)){f.file=path.basename(file);files.set(f.file.toLowerCase(),file)}
 }
 const manifest=fonts.filter(f=>files.has(f.file.toLowerCase()));
 await ctx.route('**/*',async r=>{
 try{
 const url=new URL(r.request().url()),p=decodeURIComponent(url.pathname),name=path.basename(p);
 if(!['https://input.dwgql.local','https://viewer.dwgql.local'].includes(url.origin))return r.abort();
 if(url.host==='viewer.dwgql.local'&&p==='/viewer.js'&&process.env.DWGQL_PROBE)return await r.fulfill({path:process.env.DWGQL_PROBE,contentType:'application/javascript'});
 if(url.host==='viewer.dwgql.local'&&/^\/[a-z0-9.-]+$/.test(p)&&fs.existsSync('Assets/'+name))return await r.fulfill({path:'Assets/'+name});
 const headers={'access-control-allow-origin':'https://viewer.dwgql.local'};
 if(p==='/run/input.dwg')return await r.fulfill({path:input,headers});
 if(p==='/run/fonts/fonts.json')return await r.fulfill({json:manifest,headers});
 if(p.startsWith('/run/fonts/')&&files.has(name.toLowerCase()))return await r.fulfill({path:files.get(name.toLowerCase()),headers});
 failures.add(p);return await r.fulfill({status:404,body:''});
 }catch(e){console.error(e.message.slice(0,120))}
 });
 await page.addInitScript(()=>{window.msg=[];window.chrome.webview={postMessage(m){window.msg.push({...m,ms:Math.round(performance.now())})},addEventListener(_,f){window.call=data=>f({data})}}});
 await page.goto('https://viewer.dwgql.local/viewer.html?id=run&bg=212830');
 const setup=performance.now()-start;
 await page.waitForFunction(()=>window.msg.some(x=>['ready','failure'].includes(x.type)),null,{timeout:160000});
 const result=await page.evaluate(()=>({msgs:window.msg,body:document.body.innerText.slice(-160)}));
 const total=performance.now()-start;
 await page.waitForTimeout(240);
 if(output.endsWith('.tabs')){
  const initial=result.msgs.find(m=>m.type==='ready');
  if(!initial)throw Error('Initial render failed');
  const sha256=require('node:crypto').createHash('sha256').update(fs.readFileSync(input)).digest('hex').toUpperCase();
  const views=[],save=()=>fs.writeFileSync(output,JSON.stringify({sha256,views}));
  for(const layout of initial.layouts){
   if(layout===initial.layout){views.push({layout});save();continue}
   const response=await page.evaluate(async name=>{
    const pos=window.msg.length;
    await window.call({action:'layout',name});
    return window.msg.slice(pos).find(m=>m.type==='layout'&&m.layout===name);
   },layout);
   await page.waitForTimeout(180);
   if(!response)views.push({layout,error:'Layout did not open'});
   else views.push({layout,blank:response.empty,partial:response.partial,
    png:(await page.screenshot({timeout:18000})).toString('base64')});
   save();
  }
 }else await page.screenshot({path:output,timeout:18000});
 console.log(JSON.stringify({...result,setup,total,missing:[...failures].slice(0,12)}))
} catch(e){console.error(String(e.stack).slice(0,900));process.exitCode=1}
finally{if(browser)await browser.close()}
})();
