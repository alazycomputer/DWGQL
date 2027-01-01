// Test the generated standalone report with the benchmark workspace's Playwright.
const {chromium}=require('playwright-core');
const path=require('node:path');
const {pathToFileURL}=require('node:url');
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.DWGQL_BROWSER,channel:process.env.DWGQL_BROWSER?undefined:'chrome',headless:true,args:['--disable-background-networking']});
 try {
  const page=await browser.newPage({viewport:{width:1450,height:905},offline:true});
  const errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.goto(pathToFileURL(path.resolve(__dirname,'../../dist/DWGQL-comparison.html')).href);
  await page.screenshot({path:path.resolve(__dirname,'../out/report.png')});
  for(const hex of ['FFFFFF','FFFFF5','211E30','C8C8C8','000000']){
   await page.selectOption('#bg',hex);
   await page.waitForFunction(color=>[...document.querySelectorAll('.view img[src]')].every(img=>{
    if(!img.complete||!img.naturalWidth)return false;
    const ctx=document.createElement('canvas').getContext('2d');
    ctx.drawImage(img,0,0);const [r,g,b]=ctx.getImageData(0,0,1,1).data;
    return r*65536+g*256+b===parseInt(color,16);
   }),hex,{timeout:5000});
  }
  await page.selectOption('#bg','');
  const count=await page.locator('tbody tr').count();
  if(!count)throw Error('Missing results');
  for(let i=0;i<count;i++){
   await page.selectOption('#pick',String(i));
   await page.evaluate(async()=>{
    for(const tab of document.querySelectorAll('#tabs button')){
     tab.click();
     if(tab.getAttribute('aria-selected')!=='true')throw Error('Bad layout');
     for(const img of document.querySelectorAll('.view img[src]'))await img.decode();
    }
   });
   await page.evaluate(async index=>{
    const images=[...document.querySelectorAll('.view img')];
    if(!document.querySelectorAll('tbody tr')[index].classList.contains('active'))throw Error('Incorrect row');
    for(const img of images){
     if(img.hasAttribute('src')){
      await img.decode();
      if(!img.naturalWidth)throw Error('Broken picture');
     }else if(!img.nextElementSibling.textContent)throw Error('Missing status');
    }
   },i);
  }
  await page.locator('.view').first().hover();
  await page.mouse.wheel(0,-250);
  await page.waitForFunction(()=>document.querySelector('img').style.transform.includes('scale(1.3)'));
  await page.getByText('Reset views',{exact:true}).click();
  await page.locator('#next').click();
  if(await page.locator('#pick').inputValue()!=='0')throw Error('Wrap failed');
  await page.setViewportSize({width:390,height:844});
  if(await page.evaluate(()=>document.body.scrollWidth>innerWidth))throw Error('Narrow layout overflow');
  if(errors.length)throw Error(errors.join('\n'));
  console.log('PASS offline report, '+count+' rows, captures, selection, zoom, reset and mobile width');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
