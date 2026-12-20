// Short-lived WebRTC handshakes only. Each authenticated participant gets a
// separate mailbox. No session secret or peer address goes into a game frame.
export async function exchangeSignals(db,code,id,m,now){
  const q=(sql,...args)=>db.prepare(sql).bind(...args)
  const ack=Number.isSafeInteger(m.read)&&m.read>=0?m.read:0
  const queries=[q('DELETE FROM link_signals WHERE code=? AND recipient=? AND (serial<=? OR sent<?)',code,id,ack,now-25)]
  if(Array.isArray(m.out))for(const item of m.out.slice(0,12)){
    const {to,data,nonce}=item||{}
    if(typeof to!=='string'||!/^[a-f0-9]{24}$/.test(to)||to===id||typeof nonce!=='string'||nonce.length>48)continue
    if(!['hello','offer','answer','ice'].includes(data?.t)||typeof data.g!=='string'||data.g.length>64)continue
    const raw=JSON.stringify(data)
    if(raw.length>12000)continue
    queries.push(q(`INSERT OR IGNORE INTO link_signals (code,sender,recipient,nonce,sent,payload)
      SELECT a.code,a.id,b.id,?,?,? FROM seats a
      JOIN seats b ON b.code=a.code JOIN rounds r ON a.code=r.code
      WHERE a.code=? AND a.id=? AND b.id=? AND r.touched>?
      AND json_extract(r.state,'$.phase') IN ('draft','countdown','play')
      AND (SELECT count(*) FROM json_each(r.state,'$.players') AS player
           WHERE json_extract(player.value,'$.id') IN (a.id,b.id)
             AND json_extract(player.value,'$.direct')=1)=2
      AND (SELECT count(*) FROM link_signals WHERE code=a.code AND sender=a.id AND recipient=b.id AND sent>?)<20`,
      nonce,now,raw,code,id,to,now-20,now-25))
  }
  queries.push(q(`SELECT serial,sender,payload FROM link_signals WHERE code=? AND recipient=?
    AND serial>? AND sent>=? ORDER BY serial LIMIT 32`,code,id,ack,now-25))
  const result=await db.batch(queries)
  return {inbox:result.at(-1).results.map(row=>({n:row.serial,from:row.sender,data:JSON.parse(row.payload)}))}
}
