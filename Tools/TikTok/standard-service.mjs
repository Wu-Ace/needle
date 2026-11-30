import {createServer} from 'node:http';
import {createHash,createHmac,randomUUID,timingSafeEqual} from 'node:crypto';
import {readFileSync,writeFileSync,mkdirSync,renameSync,existsSync} from 'node:fs';
import {homedir} from 'node:os';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {spawn} from 'node:child_process';
import {WebSocketServer,WebSocket} from './vendor/ws/wrapper.mjs';

// Standard protocol service. Credentials never enter the game, command line or logs.
const args=process.argv.slice(2);
function arg(key,fallback=''){const p=args.find(x=>x.startsWith(key+'='));if(p)return p.slice(key.length+1);const i=args.indexOf(key);return i<0?fallback:args[i+1];}
const here=path.dirname(fileURLToPath(import.meta.url));
const gameId=arg('--game-id','7709460843868113685'),playId=arg('--play-id');
const apiBase=arg('--api-base','https://webcast.tiktok.com/webcast/game_revenue/interaction/open').replace(/\/$/,'');
const webhookPort=Number(arg('--webhook-port','3939'));
const dataDir=path.resolve(arg('--data-dir',path.join(process.env.LOCALAPPDATA||homedir(),'NeedleHaystack','TikTokStandard')));
const gameExe=path.resolve(arg('--game',path.join(here,'..','..','Builds','TikTok','NeedleHaystack.exe')));
if(!/^\d+$/.test(gameId)||!/^\d+$/.test(playId)||BigInt(playId)<=0n)throw Error('Provide --play-id with the numeric streamer ID.');
const apiUrl=new URL(apiBase);
const legacyMock=args.includes('--legacy-ttgame');
if(legacyMock && (apiUrl.protocol!=='http:' || apiUrl.hostname!=='127.0.0.1'))throw Error('Legacy ttgame requires a loopback HTTP API');
if(apiUrl.protocol!=='https:'&&!(apiUrl.protocol==='http:'&&['127.0.0.1','localhost'].includes(apiUrl.hostname)))throw Error('API must use HTTPS, or loopback HTTP for local testing.');
if(apiUrl.username||apiUrl.password||apiUrl.search||apiUrl.hash)throw Error('Invalid API base URL.');
if(!Number.isInteger(webhookPort)||webhookPort<0||webhookPort>65535)throw Error('Invalid webhook port.');
let secret=process.env.TIKTOK_APP_SECRET;
if(!secret){const config=arg('--credentials',path.join(homedir(),'.ttgame','config.json'));try{secret=JSON.parse(readFileSync(config,'utf8')).profiles?.[gameId]?.sk;}catch{}}
if(!secret)throw Error('Set TIKTOK_APP_SECRET or configure this game using ttgame. Do not put the secret in game assets.');
mkdirSync(dataDir,{recursive:true});
const ledgerPath=path.join(dataDir,'ledger-'+createHash('sha256').update(gameId+':'+playId).digest('hex').slice(0,24)+'.json');
const ledger=new Map(existsSync(ledgerPath)?JSON.parse(readFileSync(ledgerPath,'utf8')):[]);
// An interrupted previous execution has an unknown outcome: never replay its side effect.
for(const entry of ledger.values())if(entry.result===null){entry.result=false;entry.acked=false;}
const ledgerRetryWait = new Int32Array(new SharedArrayBuffer(4));
function persist() {
 const temporary = ledgerPath + '.tmp';
 writeFileSync(temporary,JSON.stringify([...ledger]));
 for(let attempt=0;;attempt++){
  try { renameSync(temporary,ledgerPath); return; }
  catch(error){
   if(attempt>=4 || !['EPERM','EBUSY','EACCES'].includes(error.code))throw error;
   Atomics.wait(ledgerRetryWait,0,0,8*(attempt+1));
  }
 }
}
const sha=b=>createHash('sha256').update(b).digest('hex');
const mac=s=>'v1='+createHmac('sha256',secret).update(s).digest('hex');
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
let platformSession,child,client,ready=false,closing=false,active=false,heartbeatTimer,pingTimer,authUsed=false,exitCode=0;
let apiCalls=0,lastError='',ackBusy=false,ackAccepted=0,commands=0;
const token=randomUUID(),sessionId='standard_'+randomUUID(),tokenCreated=Date.now();
function log(message){console.log('[TikTok standard] '+message);}
async function api(endpoint,body={},attempt=0){
 const raw=JSON.stringify(body),timestamp=Math.floor(Date.now()/1000),nonce=randomUUID(),pathname=apiUrl.pathname+'/'+endpoint;
 const signature=mac(['tiktok-game-interaction-openapi-v1','POST',pathname,timestamp,nonce,gameId,playId,sha(raw)].join('\n'));
 let response,result;
 try{apiCalls++;response=await fetch(apiBase+'/'+endpoint,{method:'POST',headers:{'content-type':'application/json','x-game-id':gameId,'x-play-id':playId,'x-tiktok-timestamp':String(timestamp),'x-tiktok-nonce':nonce,'x-tiktok-signature':signature},body:raw,signal:AbortSignal.timeout(5000)});result=await response.json();}
 catch{if(attempt<2){await sleep(500*2**attempt);return api(endpoint,body,attempt+1);}throw Error('API transport failed: '+endpoint);}
 if(result.err_no!==0){if([14000,14008].includes(result.err_no)&&attempt<2){await sleep(500*2**attempt);return api(endpoint,body,attempt+1);}throw Error('API rejected '+endpoint+' (HTTP '+response.status+', err_no '+result.err_no+')');}
 return result.data||{};
}
function scheduleHeartbeat(seconds){clearTimeout(heartbeatTimer);if(closing)return;heartbeatTimer=setTimeout(async()=>{try{const data=await api('heartbeat',{game_session_id:platformSession});if(data.game_status===2||data.status===2){await shutdown("platform ended session");return;}scheduleHeartbeat(data.next_heartbeat_in_sec||30);}catch(e){lastError=e.message;log(lastError);await shutdown('heartbeat failed');}},Math.max(1,Number(seconds)||30)*1000);}
async function flushAcks(){if(ackBusy||!active)return;ackBusy=true;try{for(const [id,e] of ledger){if(e.result===null||e.acked)continue;try{await api('event/ack',{game_session_id:e.session,message_id:e.platformId||id,result:e.result});e.acked=true;try{persist();}catch(error){e.acked=false;throw error;}ackAccepted++;log('ACK '+id+' result='+e.result);}catch(error){lastError=error.message;log(lastError);break;}}}finally{ackBusy=false;}}
function complete(id,result){const entry=ledger.get(id);if(!entry||entry.result!==null)return;entry.result=!!result;persist();void flushAcks();}
function send(obj){if(client?.readyState===WebSocket.OPEN)client.send(JSON.stringify(obj));}
const wsServer=new WebSocketServer({host:'127.0.0.1',port:0,maxPayload:262144});
await new Promise(r=>wsServer.once('listening',r));
wsServer.on('connection',socket=>{
 let authenticated=false,pong=true;
 const authTimer=setTimeout(()=>socket.close(1008,'AUTH timeout'),5000);
 socket.on('pong',()=>{pong=true;});
 socket.on('message',raw=>{let m;try{m=JSON.parse(raw);}catch{socket.close(1008,'Invalid JSON');return;}
  if(!authenticated){let code='';if(m.type!=='AUTH'||m.auth_token!==token||m.client_info?.game_id!==gameId)code='INVALID_TOKEN';else if(Date.now()-tokenCreated>120000)code='TOKEN_EXPIRED';else if(authUsed)code='TOKEN_USED';
   socket.send(JSON.stringify({type:'AUTH_RESULT',success:!code,error_code:code,version:'1.0.0',session_id:sessionId,server_time:Date.now()}));
   if(code){socket.close(1008,code);return;}clearTimeout(authTimer);authUsed=true;authenticated=true;client=socket;ready=true;log('Game authenticated');return;}
  if(m.type==='GAME_EVENT'&&m.payload?.event==='GAME_TRIGGER_ACK'&&m.payload.data?.play_id===playId){const ack=m.payload.data.ack_data;if(ack&&typeof ack.result==='boolean')complete(String(ack.interaction_id),ack.result);}
  if(m.type==='DISCONNECT')void shutdown('game exited');
 });
 const ping=setInterval(()=>{if(socket.readyState!==WebSocket.OPEN)return;if(!pong){socket.close(1008,'Heartbeat timeout');return;}pong=false;socket.ping();},30000);
 socket.on('close',()=>{clearTimeout(authTimer);clearInterval(ping);if(authenticated){ready=false;for(const [id,e] of ledger)if(e.result===null)complete(id,false);if(!closing)void shutdown('game disconnected');}});
 socket.on('error',()=>{});
});
function json(res,status,value){res.writeHead(status,{'content-type':'application/json','cache-control':'no-store'});res.end(JSON.stringify(value));}
function state(){return {gameId,playId,ready,closing,active,commands,ackAccepted,apiCalls,lastError,pending:[...ledger.values()].filter(e=>e.result===null).length,webhookUrl:'http://127.0.0.1:'+http.address().port+'/webhook'};}
const http=createServer(async(req,res)=>{
 if(req.method==='GET'&&req.url==='/health')return json(res,200,state());
 if(req.method!=='POST'||req.url!=='/webhook')return json(res,404,{error:'Not found'});
 try{
  const parts=[];let size=0;for await(const b of req){size+=b.length;if(size>1024*1024)return json(res,413,{error:'Body too large'});parts.push(b);}const raw=Buffer.concat(parts),id=String(req.headers['x-tiktok-event-id']||''),timestamp=Number(req.headers['x-tiktok-webhook-timestamp']);
  const expected=mac(['tiktok-game-interaction-webhook-v1',timestamp,id,sha(raw)].join('\n')),signature=String(req.headers['x-tiktok-webhook-signature']||'');
  if(!Number.isInteger(timestamp)||Math.abs(Date.now()/1000-timestamp)>300||signature.length!==expected.length||!timingSafeEqual(Buffer.from(signature),Buffer.from(expected)))return json(res,401,{error:'Invalid signature'});
  const event=JSON.parse(raw);
  if(!/^\d+$/.test(id)||event.event_id!==id||event.game_id!==gameId||event.play_id!==playId)return json(res,400,{error:'Invalid event identity'});
  if(event.event==='end'&&(!legacyMock&&event.game_session_id!==platformSession))return json(res,200,{accepted:true});
  if(event.event==='end'){json(res,200,{accepted:true});void shutdown('platform ended session');return;}
  if(event.event!=='command'||String(event.data?.message_id)!==id)return json(res,400,{error:'Invalid command event'});
  const previous=ledger.get(id);
  const incoming=event.data;
  const viewer=String(incoming.trigger_encrypted_id||'');
  const gift=typeof incoming.instruction==='string' ? incoming.instruction.trim() : '';
  const growth=previous && previous.highest>0 && incoming.count>previous.highest &&
    Number.isInteger(incoming.count) && incoming.count<=2147483647 &&
    previous.viewer===viewer && previous.gift===gift && !/^(more|audiencecomment|audiencelike)$/i.test(gift) &&
    (legacyMock || event.game_session_id===previous.session);
  if(previous && !growth){json(res,200,{accepted:true,duplicate:true});void flushAcks();return;}
  if(!active)return json(res,503,{error:'Session starting'});
  if(ledger.size>=16384)return json(res,503,{error:'Session command limit reached; restart session'});
  if(!legacyMock&&(typeof event.game_session_id!=='string'||!/^\d+$/.test(event.game_session_id)))return json(res,400,{error:'Invalid session'});
  const d=event.data;
  const name = typeof d.instruction === 'string' ? d.instruction.trim() : '';
  const isComment = /^(more|audiencecomment)$/i.test(name);
  const instruction = isComment ? 'AudienceComment' : name;
  // A standard keyword rule has no chat body. Preserve supplied text for the game's raw-chat filter.
  const comment = isComment && d.comment_text === undefined ? 'MORE' : d.comment_text;
  const maxCount = 2147483647;
  if(closing||!ready||(isComment && typeof comment !== 'string')||(!legacyMock&&event.game_session_id!==platformSession)||!Number.isInteger(d.count)||d.count<1||d.count>maxCount||typeof d.instruction!=='string'||d.instruction.length>128||Math.abs(Date.now()/1000-Number(event.ts_unix))>30){if(!previous){ledger.set(id,{session:event.game_session_id,result:null,acked:false});complete(id,false);}return json(res,200,{accepted:true});}
  const key=growth ? id+':'+d.count : id;
  const copies=growth ? d.count-previous.highest : d.count;
  const entry={session:legacyMock?undefined:event.game_session_id,result:null,acked:false,at:Date.now(),platformId:id,highest:d.count,gift,viewer};
  ledger.set(key,entry);
  if(growth)previous.highest=d.count;
  persist();commands++;
  send({type:'GAME_COMMAND',message_id:randomUUID(),timestamp:Date.now(),version:'1.0.0',payload:{command:'TRIGGER_EFFECT',data:{interaction_id:key,play_id:playId,instruction,comment_text:instruction === 'AudienceComment' && typeof comment === 'string' ? comment : undefined,count:copies,trigger_avatar_url:String(d.trigger_avatar_url||''),trigger_nick_name:String(d.trigger_nick_name||'Viewer'),trigger_encrypted_id:String(d.trigger_encrypted_id||'')}}});
  json(res,200,{accepted:true});
 }catch{if(!res.headersSent)json(res,400,{error:'Invalid request'});}
});
await new Promise((resolve,reject)=>{http.once('error',reject);http.listen(webhookPort,'127.0.0.1',resolve);});
const retryTimer=setInterval(()=>void flushAcks(),2000);
async function shutdown(reason){
 if(closing)return;closing=true;ready=false;clearTimeout(heartbeatTimer);clearInterval(retryTimer);log('Ending session: '+reason);
 send({type:'DISCONNECT',reason_code:100,reason,message:reason,timestamp:Date.now()});
 const end=Date.now()+2500;while([...ledger.values()].some(e=>e.result===null)&&Date.now()<end)await sleep(50);
 for(const [id,e] of ledger)if(e.result===null)complete(id,false);
 const deadline=Date.now()+15000;while(active&&[...ledger.values()].some(e=>!e.acked)&&Date.now()<deadline){await flushAcks();await sleep(100);}
 try{if(active)await api('end_game',{game_session_id:platformSession});}catch(e){lastError=e.message;exitCode=1;log(lastError);}active=false;
 if([...ledger.values()].some(e=>!e.acked)){exitCode=1;log('Some ACKs remain in the local outbox.');}
 persist();if(child&&!child.killed)child.kill();for(const s of wsServer.clients)s.terminate();await new Promise(r=>wsServer.close(r));http.closeAllConnections();await new Promise(r=>http.close(r));process.exitCode=exitCode;
}
process.on('SIGINT',()=>void shutdown('operator stopped service'));process.on('SIGTERM',()=>void shutdown('operator stopped service'));
try{
 const data=await api('start_game');platformSession=legacyMock?undefined:data.game_session_id;if(!legacyMock&&(typeof platformSession!=='string'||!/^\d+$/.test(platformSession)))throw Error('Missing platform session ID');active=true;await flushAcks();scheduleHeartbeat(data.heartbeat_interval_sec||data.next_heartbeat_in_sec||30);
 const gameArgs=['--ws-port='+wsServer.address().port,'--session-id='+sessionId,'--auth-token='+token,'--play-id='+playId,'--language='+arg('--language','en')];
 for(const name of ['scene','profile','diagnostics-dir'])if(arg('--'+name))gameArgs.push('--'+name+'='+arg('--'+name));
 if(args.includes('--recovered'))gameArgs.push('-ctr-no-steam');
 if(args.includes('--recovery-smoke')&&apiUrl.protocol==='http:')gameArgs.push('-logFile',path.join(dataDir,'player.log'),args.includes('--classic-smoke')?'-tiktok-recovery-classic-smoke':'-tiktok-recovery-smoke');
 const gameEnv={...process.env};delete gameEnv.TIKTOK_APP_SECRET;delete gameEnv.TIKTOK_APP_KEY;
 child=spawn(gameExe,gameArgs,{cwd:path.dirname(gameExe),stdio:'ignore',env:gameEnv});child.on('error',()=>void shutdown('game launch failed'));child.on('exit',()=>{if(!closing)void shutdown('game process exited');});
 writeFileSync(path.join(dataDir,'service-state.json'),JSON.stringify(state()));log('Webhook '+state().webhookUrl);log('Session started; waiting for game AUTH.');
}catch(e){lastError=e.message;exitCode=1;log(lastError);await shutdown('startup failed');}








