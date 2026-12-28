const fs=require('node:fs'), p=require('node:path'), {spawn}=require('node:child_process')
const {WebSocketServer}=require('./TikTok/vendor/ws')
const delay=ms=>new Promise(r=>setTimeout(r,ms))
const cases=[
 ['single',[['a',1]],1],
 ['multi',[['b',3]],3],
 ['combo',[['c',1],['c',3],['c',3],['c',2]],3],
 ['split',[['d',1],['e',3],['f',6]],10]
]
async function run(){
 const exe=p.resolve(process.argv[2]||'')
 if(!fs.statSync(exe).isFile())throw Error('Provide the Windows player exe')
 if(!fs.existsSync(p.join(p.dirname(exe),'Find That Needle!_Data','Managed','Assembly-CSharp.dll')))throw Error('Select the unpacked Find That Needle player')
 const root=fs.mkdtempSync(p.join(p.resolve(__dirname,'../../..'),'NeedleQA-'))
 console.log(root)
 const dir=p.join(root,'copy','Windows'), log=p.join(root,'player.log')
 const report={mode:'Local TT simulation only',exe,gift:'PigParade',status:'INCOMPLETE',rows:[]}
 const save=()=>fs.writeFileSync(p.join(root,'report.json'),JSON.stringify(report,null,2))
 save()
 fs.cpSync(p.dirname(exe),dir,{recursive:true,filter:f=>!['PlayerSaves','ClearingPlaytestSave'].includes(p.basename(f))})
 fs.mkdirSync(p.join(dir,'PlayerSaves'))
 const server=new WebSocketServer({host:'127.0.0.1',port:0})
 await new Promise((ok,no)=>server.once('listening',ok).once('error',no))
 let socket,problem,child
 const acks=[]
 server.on('connection',s=>{
  s.on('error',e=>problem=e)
  s.on('message',buf=>{
   const m=JSON.parse(buf)
   if(m.type==='AUTH'){socket=s;s.send(JSON.stringify({type:'AUTH_RESULT',success:true}))}
   if(m.payload?.event==='GAME_TRIGGER_ACK')acks.push(m.payload.data.ack_data)
  })
 })
 const read=()=>fs.existsSync(log)?fs.readFileSync(log,'utf8'):''
 const refresh=()=>{
  const lines=[...read().matchAll(/\[ViewerGifts\] Spawn PigParade sender=(\S+) quota=/g)]
  const finished=[...read().matchAll(/\[ViewerGifts\] Finished PigParade sender=(\S+) hay=/g)]
  for(const r of report.rows){
   r.actual=lines.filter(m=>m[1]===r.viewer).length
   r.finished=finished.filter(m=>m[1]===r.viewer).length
  }
  return lines.length
 }
 async function until(test,seconds){
  const end=Date.now()+seconds*1000
  while(!test()){
   if(problem||child.exitCode!==null||Date.now()>end)throw problem||Error('Timeout or player exited. Inspect player.log')
   await delay(400)
  }
 }
 try{
  child=spawn(p.join(dir,p.basename(exe)),['-tiktok-recovery-smoke','-screen-fullscreen','0','-screen-width','640','-screen-height','360','-logFile',log,'--ws-port',String(server.address().port),'--auth-token','local','--play-id','qa','--session-id','qa','--language','en'],{cwd:dir,stdio:'ignore'})
  child.on('error',e=>problem=e)
  await until(()=>socket,90)
  await until(()=>read().includes('Network scene load completed: NeedleInAHaystack'),120); await delay(3000)
  for(const [viewer,events,expected] of cases){
   const row={viewer,events,expected,actual:0,receipts:[]}
   report.rows.push(row);save()
   for(const [interaction_id,count] of events){
    const data={interaction_id,count,play_id:'qa',instruction:'TralaleroTralala',trigger_encrypted_id:viewer,trigger_nick_name:viewer}
    socket.send(JSON.stringify({type:'GAME_COMMAND',payload:{command:'TRIGGER_EFFECT',data}}))
    await until(()=>acks.length,15)
    const ack=acks.shift()
    row.receipts.push(ack);save()
    if(ack.interaction_id!==interaction_id||!ack.result)throw Error('Unexpected receipt '+JSON.stringify(ack))
   }
   for(let i=1;i<=expected;i++){
    await until(()=>{refresh();return row.actual>=i},180)
    save();console.log(viewer,i,'/',expected)
   }
   console.log(viewer,expected,row.actual);save()
  }
  await until(()=>{refresh();return report.rows.every(r=>r.finished>=r.expected)},180)
  await delay(15000)
  const total=refresh()
  if(acks.length||total!==cases.reduce((n,c)=>n+c[2],0)||report.rows.some(r=>r.actual!==r.expected||r.finished!==r.expected))throw Error('Count mismatch')
  report.status='PASS'
 }catch(e){report.error=String(e);report.status='FAILED';process.exitCode=1}
 finally{
  child?.kill()
  for(const s of server.clients)s.terminate()
  server.close()
  refresh();save();console.log(report)
 }
}
run().catch(e=>{console.error(e);process.exitCode=1})



