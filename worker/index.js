import {exchange} from './api.js'
import {shareMeta} from './share.js'
import {assets} from './assets.js'

const headers={'Cache-Control':'no-store','X-Content-Type-Options':'nosniff'}
function json(data,status=200){return Response.json(data,{headers,status})}
export default {
  async fetch(req,env){
    const u=new URL(req.url)
    if(u.pathname==='/api'){
      if(req.method!=='POST'||!req.headers.get('content-type')?.startsWith('application/json'))return json({error:'Ожидается JSON'},405)
      const origin=req.headers.get('sec-fetch-site')
      if(origin==='cross-site')return json({error:'Недопустимый источник'},403)
      if(Number(req.headers.get('content-length'))>65536)return json({error:'Слишком большой запрос'},413)
      let message
      try{
        const raw=await req.text()
        if(raw.length>65536)return json({error:'Слишком большой запрос'},413)
        message=JSON.parse(raw)
        if(raw.length>8192&&message?.t!=='signal')return json({error:'Слишком большой запрос'},413)
      }catch{return json({error:'Ошибка запроса'},400)}
      if(message?.t==='ping')return json({online:!!env.DB})
      try{return json(await exchange(env.DB,message))}
      catch(e){console.error('Arena storage:',e.message?.slice(0,180));return json({retry:true},503)}
    }
    const path=u.pathname==='/'?'/index.html':u.pathname
    if(!Object.hasOwn(assets,path)||!['GET','HEAD'].includes(req.method))return new Response('Not found',{status:404})
    const [type,body,encoded]=assets[path]
    let buf=body
    if(path==='/index.html'&&req.method==='GET')buf=body.replace('<!-- share-meta -->',()=>shareMeta(u))
    if(encoded&&req.method!=='HEAD'){
      const raw=atob(body);buf=new Uint8Array(raw.length)
      for(let i=0;i<raw.length;i++)buf[i]=raw.charCodeAt(i)
    }
    return new Response(req.method==='HEAD'?null:buf,{headers:{
      'content-type':type,'cache-control':encoded?'public, max-age=86400':'no-cache',
      'referrer-policy':'no-referrer','x-content-type-options':'nosniff'
    }})
  }
}
