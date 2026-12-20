import {createServer} from 'node:http'
import {setup} from './db.mjs'
import worker from '../dist/server/index.js'
const env={DB:setup()}
const arg=key=>process.argv[process.argv.indexOf(key)+1]
const port=process.argv.includes('--port')?Number(arg('--port')):4173
createServer(async(req,res)=>{
  try{
    const body=[];for await(const s of req)body.push(s)
    const url=new URL(req.url,'http://'+req.headers.host)
    const r=await worker.fetch(new Request(url,{method:req.method,headers:req.headers,body:body.length?Buffer.concat(body):undefined}),env)
    res.writeHead(r.status,Object.fromEntries(r.headers));res.end(Buffer.from(await r.arrayBuffer()))
  }catch(e){console.error(e.message);res.writeHead(500);res.end()}
}).listen(port,'0.0.0.0')
