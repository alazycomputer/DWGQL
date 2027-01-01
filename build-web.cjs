const fs=require('fs'),path=require('path'),esbuild=require('esbuild');
const out='Assets',base='node_modules/@mlightcad/';
for(const dir of [out,'LICENSES'])fs.mkdirSync(dir,{recursive:true});
function asset(src,name=path.basename(src)){fs.copyFileSync(src,path.join(out,name))}
asset('web/viewer.html');
asset('lib/fonts.json');
for(const f of ['libredwg-parser-worker.js','libredwg-web.wasm'])asset(base+'libredwg-converter/dist/'+f);
asset(base+'cad-simple-viewer/dist/mtext-renderer-worker.js');
esbuild.buildSync({entryPoints:['web/viewer.js'],bundle:true,minify:true,target:'chrome112',format:'esm',
 outfile:out+'/viewer.js',define:{'process.env.NODE_ENV':'"production"','import.meta.env.DEV':'false','import.meta.env.PROD':'true'},
 loader:{'.css':'text','.png':'dataurl','.svg':'dataurl'},legalComments:'eof'});
esbuild.buildSync({entryPoints:['web/memory-worker.js'],bundle:true,minify:true,target:'chrome112',
 format:'esm',outfile:out+'/memory-worker.js',legalComments:'eof',
 external:['node:module','node:fs','node:path','node:url']});
const patchXrefs=require('./web/xref-worker.cjs');
const patchViewportWorker=require('./web/viewport-worker.cjs');
for(const file of ['libredwg-parser-worker.js','memory-worker.js']){
 const target=path.join(out,file);
 fs.writeFileSync(target,patchXrefs(patchViewportWorker(fs.readFileSync(target,'utf8'))));
}
const notices=['DWGQL uses the following runtime packages. See package-lock.json for exact sources.'];
for(const [p,meta] of Object.entries(require('./package-lock.json').packages)){
 if(!p||meta.dev)continue;
 const name=p.slice('node_modules/'.length),license=fs.readdirSync(p).find(n=>/^licen[cs]e/i.test(n));
 notices.push(name+' '+meta.version+' · '+meta.license+' · '+meta.resolved);
 if(license)fs.copyFileSync(path.join(p,license),'LICENSES/'+name.replace('/','-')+'.txt');
 else if(meta.license!=='GPL-3.0')throw Error('Check license '+name);
}
fs.copyFileSync('lib/WebView2-LICENSE.txt','LICENSES/WebView2-LICENSE.txt');
fs.writeFileSync('LICENSES/NOTICE.txt',notices.join('\n')+'\nFont names from mlightcad/cad-data. No font files are bundled.\nWebView2 runtime and QuickLook are separate host components.\n');
