import {DatabaseSync} from 'node:sqlite'
import {readdirSync,readFileSync} from 'node:fs'
export function setup(){
 const db=new DatabaseSync(':memory:')
 for(const f of readdirSync('drizzle').sort())db.exec(readFileSync('drizzle/'+f,'utf8'))
 return {
  prepare(sql){
    return {bind(...params){
      return {run(){
        const stmt=db.prepare(sql)
        if(/^SELECT/i.test(sql))return {results:stmt.all(...params),meta:{changes:0}}
        return {results:[],meta:{changes:stmt.run(...params).changes}}
      }}
    }}
  },
  async batch(args){
    db.exec('BEGIN')
    try{const res=args.map(a=>a.run());db.exec('COMMIT');return res}
    catch(e){db.exec('ROLLBACK');throw e}
  },
  close(){db.close()}
 }
}
