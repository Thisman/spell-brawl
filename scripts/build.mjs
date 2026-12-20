import * as fs from 'node:fs/promises'
import path from 'node:path'
import {build} from 'esbuild'
import startRu from '../client/locales/start.ru.js'
import {loaderArt} from './loader-art.mjs'
const assets={}
const mime={'.html':'text/html;charset=utf-8','.css':'text/css;charset=utf-8','.svg':'image/svg+xml','.js':'text/javascript;charset=utf-8','.txt':'text/plain;charset=utf-8','.mp3':'audio/mpeg','.jpg':'image/jpeg','.png':'image/png','.webp':'image/webp','.woff2':'font/woff2'}
async function add(filename){
 const ext=path.extname(filename),bin=['.jpg','.png','.webp','.mp3','.woff2'].includes(ext)
 if(!mime[ext]||ext==='.js')return
 assets['/'+filename]=[mime[ext],await fs.readFile('client/'+filename,bin?'base64':'utf8'),bin]
}
for(const file of (await fs.readdir('client',{recursive:true})).sort())await add(file)
// The first document paints without waiting for a stylesheet or an image.
assets['/index.html'][1]=assets['/index.html'][1]
  .replace('<link rel="stylesheet" href="style.css">',()=>'<style>'+assets['/style.css'][1]+'</style>')
  .replace('<!-- loader-wizard -->',loaderArt())
  .replace('<!-- load.start -->',startRu['load.start'])
  .replace('<!-- load.retry -->',startRu['load.retry'])
// Keep the viewport check separate so a phone never has to start WebGL or download the game.
const js=await build({entryPoints:['client/start.js','client/main.js'],outdir:'client',outbase:'client',splitting:true,bundle:true,minify:true,write:false,format:'esm',target:'es2022',legalComments:'inline'})
for(const file of js.outputFiles)assets['/'+path.basename(file.path)]=[mime['.js'],file.text,false]
const files=JSON.stringify(assets)
await fs.mkdir('dist/server',{recursive:true})
await build({entryPoints:['worker/index.js'],bundle:true,minify:true,format:'esm',target:'es2022',outfile:'dist/server/index.js',plugins:[{
  name:'assets',setup(b){
    b.onResolve({filter:/^\.\/assets\.js$/},()=>({path:'assets',namespace:'assets'}))
    b.onLoad({filter:/.*/,namespace:'assets'},()=>({contents:'export const assets='+files}))
  }
}]})
await fs.cp('drizzle','dist/drizzle',{recursive:true})
// The hosting manifest is only present in the hosted checkout.
if (await fs.stat('.openai/hosting.json').catch(()=>false)) {
  await fs.mkdir('dist/.openai',{recursive:true})
  await fs.copyFile('.openai/hosting.json','dist/.openai/hosting.json')
}
console.log('Packed',Object.keys(assets).length,'assets, Worker bytes',(await fs.stat('dist/server/index.js')).size)
