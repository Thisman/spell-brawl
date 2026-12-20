import {exchangeSignals} from './signal.js'
import {create,apply,advance,view} from './room.js'
import ru from '../client/locales/network.ru.js'

// A seat secret never leaves its browser except in its own TLS requests.
// Everyone in a room sees only derived, opaque player IDs.
const alphabet='ABCDEFGHJKLMNPQRSTUVWXYZ23456789'
const codeOf=bytes=>Array.from(bytes.slice(0,5),b=>alphabet[b%32]).join('')
// Older clients display error directly. New clients translate the key locally.
export const error=(messageKey='error.request',expired=false)=>({error:ru[messageKey],messageKey,expired})
const expired=()=>error('error.roomClosed',true)
const actions=new Set(['create','join','sync','resume','leave','pick','start','lobby','team','settings','signal','direct'])
const number=(n,min,max,base=0)=>Number.isFinite(n)?Math.min(max,Math.max(min,n)):base
function clean(input,action=false){
  if(!input||typeof input!=='object')return null
  return {x:number(input.x,-1,1),z:number(input.z,-1,1),
    ax:number(input.ax,-1,1),az:number(input.az,-1,1),d:number(input.d,1,36,11),
    cast:action&&Number.isInteger(input.cast)?number(input.cast,-1,4,-1):-1,
    jump:action&&input.jump===true,seq:action?number(input.seq,0,Number.MAX_SAFE_INTEGER):0}
}
function packet(input,now){
  const events=Array.isArray(input.actions)?input.actions.slice(-10).map(i=>clean(i,true)).filter(Boolean):[]
  const candidate=input.move?.tap
  const tap=candidate&&cursorOf(candidate)>0&&candidate.cursor<cursorOf(input)
    ?{x:number(candidate.x,-1,1),z:number(candidate.z,-1,1),cursor:candidate.cursor}:null
  const n=Number.isSafeInteger(input.n)&&input.n>0?input.n:0
  return JSON.stringify({move:clean(input.move),tap,actions:events,n,at:now,cursor:cursorOf(input)})
}

const cursorOf=m=>Number.isSafeInteger(m.cursor)&&m.cursor>0?m.cursor:0
// Newer packets can overtake earlier ones. Never replace the most recent
// controls in storage, even if a stale request reaches a different worker.
const writeSeat=`UPDATE seats SET seen=MAX(?,seen),input=? WHERE code=? AND id=?
  AND (COALESCE(json_extract(input,'$.cursor'),0) < ? OR
       (?=0 AND COALESCE(json_extract(input,'$.cursor'),0)=0 AND seen<=?))`
const select='SELECT state,touched,rev FROM rounds WHERE code=?'
const roster='SELECT id,seen,input FROM seats WHERE code=?'
const ttl=120
const lastSeen=(r,id)=>r.players.find(p=>p.id===id&&!p.bot)

function response(r,id,now,rev,m,entering){
  const since=m.since||0
  const summary=view(r,id,now)
  const p=lastSeen(r,id)
  const data={id,rev,room:summary,ack:p?.seq||0}
  if(r.last){
    const rows=entering?[]:(r.history||[]).filter(row=>row[0]>since)
    if(m.protocol===2){
      data.eventRows=rows
      data.round=r.startAt
      if(r.phase==='play')data.acks=Object.fromEntries(r.players.filter(p=>!p.bot).map(p=>[p.id,p.seq]))
      data.cursor=p?.cursor||0
      data.age=Math.max(0,1000*(r.tickAt-(p?.packetAt||r.tickAt)))
      // Only public combat data goes to the predictive simulation. No seat
      // secrets, op IDs, other players' pending packets or room metadata.
      if(r.phase==='play'&&r.match){
        if(rev>since||entering)data.sim=r.match
      }else data.frame={...r.last,t:'state',events:[]}
    }else data.frame={...r.last,t:'state',events:rows.flatMap(row=>row[1])}
  }
  return data
}

export async function exchange(db,m,now=Date.now()/1000){
  if(!m||!actions.has(m.t)||typeof m.key!=='string'||!/^([a-f0-9]{64})$/.test(m.key))return error('error.credentials',true)
  const digest=new Uint8Array(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(m.key)))
  const id=Array.from(digest.slice(0,12),b=>b.toString(16).padStart(2,'0')).join('')
  const make=m.t==='create',join=m.t==='join',opening=make||join||m.t==='resume'
  const code=make?codeOf(digest.slice(12)):String(m.code||'').trim().toUpperCase()
  if(!/^[A-Z2-9]{5}$/.test(code))return error('error.roomCode',m.t==='resume')
  if(m.t==='signal')return exchangeSignals(db,code,id,m,now)
  const q=(sql,...args)=>db.prepare(sql).bind(...args)
  const update=packet(m,now)
  if(make){
    // Expired rows are inaccessible immediately and reclaimed on subsequent creates.
    await q('DELETE FROM link_signals WHERE sent<?',now-25).run()
    await q('DELETE FROM rounds WHERE code IN (SELECT code FROM rounds WHERE touched < ? LIMIT 100)',now-ttl).run()
    const r=create(code,now)
    try{apply(r,id,{...m,t:'join'},now)}catch(e){return error(e.messageKey)}
    const res=await db.batch([
      q('INSERT OR IGNORE INTO rounds(code,rev,touched,state) VALUES(?,1,?,?)',code,now,JSON.stringify(r)),
      q('INSERT OR IGNORE INTO seats(code,id,seen,input) SELECT ?,?,?,? WHERE changes()=1',code,id,now,update)
    ])
    if(res[0].meta.changes)return response(r,id,now,1,m,true)
  }
  // Serialize only successful checkpoints. Multiple regions may read the same
  // revision, but only one can commit it. The others return the winning frame.
  for(let turn=0;turn<7;turn++){
    const cursor=cursorOf(m)
    const [,row,list]=await db.batch([
      q(writeSeat,now,update,code,id,cursor,cursor,now),
      q(select,code),q(roster,code)
    ])
    const record=row.results[0]
    if(!record||record.touched<now-ttl)return join?error('error.roomMissing'):expired()
    const {rev,touched}=record
    const r=JSON.parse(record.state)
    const p=lastSeen(r,id)
    if(!p&&!join){
      if(make)return error('error.createRoom')
      if(m.t==='leave')return {left:true}
      return expired()
    }
    const current=Math.max(now,touched)
    const period={play:.046,draft:.36,countdown:.15,lobby:.55,results:.65}[r.phase]||.3
    // A movement-only poll can share the latest frame. If another worker
    // just won the checkpoint race, give a new cast/jump one more chance
    // to run on the next available tick instead of waiting a whole poll.
    const peers=list.results.map(x=>({id:x.id,seen:x.seen,...JSON.parse(x.input)}))
    const recent=()=>peers.filter(row=>current-row.seen<.5&&row.cursor>(lastSeen(r,row.id)?.cursor??Infinity))
    const actionDue=r.phase==='play'&&m.protocol===2&&current-r.tickAt>=1/30&&
      (m.priority===true||recent().some(row=>row.actions.some(e=>e.seq>lastSeen(r,row.id).seq)))
    if(m.t==='sync'&&(turn>1||(!actionDue&&(current-touched<period||turn>0)))){
      const answer=response(r,id,current,rev,m,false)
      // A newer command can be available even when another region has just
      // committed the world. Relay it now without another HTTP request.
      if(m.relay&&r.phase==='play'){
        answer.relay=recent().filter(row=>row.id!==id&&row.n&&row.move).map(row=>[
          row.id,{...row.move,n:row.n,round:r.startAt,actions:row.actions.slice(-5)}
        ])
      }
      return answer
    }
    if(p&&!peers.some(x=>x.id===id))peers.push({id,seen:now,...JSON.parse(update)})
    const actionId=typeof m.op==='string'?m.op.slice(0,50):''
    if(!opening&&m.t!=='sync'&&actionId&&p?.lastAction===actionId)return response(r,id,current,rev,m,false)
    const prev=r.phase
    advance(r,peers,current)
    if(!lastSeen(r,id)&&!join)return expired()
    if((join&&!p)||(!opening&&m.t!=='sync')){
      try{apply(r,id,m,current)}catch(e){return error(e.messageKey)}
      if(lastSeen(r,id)&&actionId)lastSeen(r,id).lastAction=actionId
    }
    if(!r.players.some(x=>!x.bot)){
      const done=await q('DELETE FROM rounds WHERE code=? AND rev=?',code,rev).run()
      if(done.meta.changes)return {left:true}
      continue
    }
    if(!r.last||prev==='lobby')r.history=[]
    if(r.last?.events?.length){
      r.history=[...(r.history||[]).slice(-9),[rev+1,r.last.events.slice(-80)]]
      r.last.events=[]
    }
    const writes=[q('UPDATE rounds SET state=?,touched=?,rev=rev+1 WHERE code=? AND rev=?',JSON.stringify(r),current,code,rev)]
    if((join&&!p)||p&&!list.results.some(x=>x.id===id)){
      writes.push(q('INSERT OR IGNORE INTO seats(code,id,seen,input) SELECT ?,?,?,? WHERE changes()=1',code,id,current,update))
    }
    if(list.results.some(x=>!lastSeen(r,x.id))){
      const ids=r.players.filter(p=>!p.bot).map(p=>p.id)
      writes.push(q('DELETE FROM seats WHERE code=? AND id NOT IN ('+ids.map(()=>'?').join(',')+') AND EXISTS (SELECT 1 FROM rounds WHERE code=? AND rev=? AND touched=?)',code,...ids,code,rev+1,current))
    }
    const saved=await db.batch(writes)
    if(!saved[0].meta.changes)continue
    if(m.t==='leave')return {left:true}
    return response(r,id,current,rev+1,m,opening)
  }
  return {retry:true}
}
