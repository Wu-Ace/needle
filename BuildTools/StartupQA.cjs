// Exercise a local QA build only. No Studio credentials or network service are needed.
const fs = require('node:fs')
const path = require('node:path')
const { spawn } = require('node:child_process')
const { once } = require('node:events')
const assert = require('node:assert/strict')
const { setTimeout: delay } = require('node:timers/promises')
const { WebSocketServer } = require('../Tools/TikTok/vendor/ws')

const player = path.resolve(process.argv[2] || '')
const mode = process.argv[3] || 'low'
const seconds = Number(process.argv[4] || 75)
const capture = process.argv.includes('--capture')
assert(['normal', 'low', 'reject', 'silent', 'late'].includes(mode))
assert(seconds > 0 && seconds <= 1800)
assert.equal(fs.readFileSync(path.join(player, 'Find That Needle!_Data/app.info'), 'utf8').split(/\r?\n/)[0], 'NeedleStartupTest20261226')
const root = fs.mkdtempSync(path.join(path.dirname(player), 'qa-' + mode + '-'))
const copy = path.join(root, 'Windows')
const log = path.join(root, 'player.log')
const result = {mode, seconds, status:'INCOMPLETE', auth:[], receipts:[]}
const read = () => fs.existsSync(log) ? fs.readFileSync(log, 'utf8') : ''
const save = () => fs.writeFileSync(path.join(root, 'result.json'), JSON.stringify(result, null, 2))
console.log(root)
save()

async function run() {
  const dataFolder=path.join(player,'Find That Needle!_Data')
  for(const file of ['RuntimeInitializeOnLoads.json','ScriptingAssemblies.json']) {
    assert(!fs.readFileSync(path.join(dataFolder,file),'utf8').includes('Unity.Services.Vivox'),file+' registers unused Vivox')
  }
  assert(!fs.existsSync(path.join(dataFolder,'Managed','Unity.Services.Vivox.dll')))
  result.vivoxAbsent=true
  fs.cpSync(player, copy, {recursive:true, filter:p => !['PlayerSaves','ClearingPlaytestSave'].includes(path.basename(p))})
  const saveDir = path.join(copy, 'ClearingPlaytestSave')
  fs.mkdirSync(saveDir)
  assert(fs.existsSync(path.join(copy, 'ClearingSettings.json')))
  const settings = path.join(saveDir,'local-settings.json')
  fs.writeFileSync(settings, JSON.stringify({schemaVersion:7, resolutionWidth:960, resolutionHeight:540, windowMode:3,
    languageChosen:true, languageCode:'en', masterVolume:0, qualityPreset:1, shadowsEnabled:true,
    textureQuality:0, targetFrameRate:120, vSyncCount:1}))
  let server, child, socket, failure, started, port
  const until = async (fn, limit) => {
    const end = Date.now() + limit
    for (;;) {
      if (failure) throw failure
      if (child.exitCode !== null || child.signalCode) throw Error('Player exit: ' + child.exitCode)
      if (fn()) return
      if (Date.now() > end) throw Error('Timeout: ' + fn.toString())
      await delay(100)
    }
  }
  async function open() {
    server = new WebSocketServer({host:'127.0.0.1',port:port || 0})
    await once(server,'listening')
    port=server.address().port
    server.on('connection', s => {
      s.on('error',e=>{ if(mode !== 'silent') failure=e })
      s.on('close',()=>{ result.closedMs=Date.now()-started })
      s.on('message',b=>{
        try {
          const m=JSON.parse(b)
          if(m.type==='AUTH') {
            assert.equal(m.session_id,'qa')
            assert.equal(m.auth_token,'local-only')
            socket=s
            result.auth.push(Date.now()-started)
            if(mode!=='silent') s.send(JSON.stringify({type:'AUTH_RESULT',success:mode!=='reject',error_code:mode==='reject'?'INVALID_TOKEN':''}))
            save()
          }
          if(m.payload?.event==='GAME_TRIGGER_ACK') result.receipts.push(m.payload.data.ack_data)
        } catch(e) { failure=e }
      })
    })
  }
  try {
    await open()
    if(mode==='late') await new Promise(resolve=>server.close(resolve))
    const args=['-tiktok-recovery-smoke','-screen-fullscreen','0','-screen-width','960','-screen-height','540','-logFile',log]
    for(const [key,value] of Object.entries({'ws-port':String(port),'auth-token':'local-only','play-id':'qa','session-id':'qa',language:'en'})){
      if(mode==='late')args.push('--'+key,value)
      else args.push('--'+key+'='+value)
    }
    if(mode==='low')args.push('-needle-low-vram')
    if(capture)args.push('-needle-terrain-check')
    if(['reject','silent'].includes(mode))args.push('-batchmode','-nographics')
    started=Date.now()
    child=spawn(path.join(copy,'Find That Needle!.exe'),args,{cwd:copy,stdio:'ignore',windowsHide:!capture})
    child.on('error',e=>failure=e)
    if(mode==='late') {
      await until(()=>read().includes('[Startup] live=True'),30000)
      await delay(750)
      await open()
    }
    await until(()=>socket,30000)
    console.log('AUTH ms',result.auth)
    if(mode==='reject' || mode==='silent') {
      await until(()=>result.closedMs && (mode==='reject'?read().includes('AUTH_RESULT success=False'):read().includes('Session ended during auth')),30000)
      await delay(1200)
      assert(!read().includes('AUTH_RESULT success=True'))
      if(mode==='silent')assert(result.closedMs-result.auth[0]>=4500 && result.closedMs-result.auth[0]<10000)
      assert.equal(result.auth.length,1)
    } else {
      await until(()=>read().includes('[TikTok] AUTH_RESULT success=True'),45000)
      await until(()=>read().includes('Network scene load completed: NeedleInAHaystack'),120000)
      result.farmMs=Date.now()-started
      await delay(3000)
      for (const [id,play,expected] of [['wrong','other',false],['once','qa',true],['once','qa',true]]) {
        const data={interaction_id:id,count:1,play_id:play,instruction:'Battle Tank',trigger_encrypted_id:'qa',trigger_nick_name:'qa'}
        const n=result.receipts.length
        socket.send(JSON.stringify({type:'GAME_COMMAND',payload:{command:'TRIGGER_EFFECT',data}}))
        await until(()=>result.receipts.length>n,15000)
        assert.equal(result.receipts[n].interaction_id,id)
        assert.equal(result.receipts[n].result,expected)
      }
      save()
      console.log('Farm ms',result.farmMs,'ACK',result.receipts.map(r=>r.result))
      await until(()=> Date.now()-started >= result.farmMs+seconds*1000, (seconds+5)*1000)
      const raw=read()
      result.spawns=(raw.match(/\[ViewerGifts\] Spawn PigParade sender=qa\b/g)||[]).length
      result.windows=[...raw.matchAll(/\[Live QA\] seconds=([\d.]+) frames=(\d+) worstMs=([\d.]+) cap=(-?\d+) vSync=(\d+) mip=(\d+) shadows=(\w+)/g)]
        .map(([,duration,count,worst,cap,sync,mip,shadows])=>({fps:+(count/duration).toFixed(2),worst:+worst,cap:+cap,sync:+sync,mip:+mip,shadows}))
      result.aliveMs=Date.now()-started
      if(result.windows.length) {
        result.worstMs=Math.max(...result.windows.map(w=>w.worst))
        result.windowsOver50=result.windows.filter(w=>w.worst>50).length
      }
      result.errors=raw.split(/\r?\n/).filter(l=>/Exception:|DllNotFound|Fatal error|Crash!!!|Could not load library/.test(l)).slice(0,15)
      assert.equal(result.errors.length,0)
      assert.equal(result.auth.length,1)
      assert.equal(result.receipts.length,3)
      assert.equal(result.spawns,1)
      assert.equal(socket.readyState,1)
      if(mode==='normal'||mode==='low'){
        result.terrain=[...raw.matchAll(/\[Landscape QA\] scene=(\S+) ownedCopy=(\w+) size=(\d+) layers=(\d+) rows=(\d+) bytes=(\d+)/g)]
          .map(([,scene,copy,size,layers,rows,bytes])=>({scene,copy:copy==='True',size:+size,layers:+layers,rows:+rows,bytes:+bytes}))
        result.farmTerrain=raw.split(/\r?\n/).find(line=>line.includes('[Landscape QA] farm ready'))
        assert(result.terrain.some(t=>t.scene==='NeedleInAHaystack'),'No farm terrain paint')
        assert(result.terrain.every(t=>t.rows>0 && t.size%t.rows===0 && t.bytes===4*t.size*t.layers*t.rows && t.bytes<=(mode==='low'?524288:2097152)))
        assert(result.farmTerrain?.includes('heightPreserved=True colliderMatches=True'),'Farm heightmap or collider mismatch')
        if(mode==='low')assert(result.terrain.every(t=>t.size<=512))
        if(capture)fs.copyFileSync(path.join(copy,'Find That Needle!_Data','farm-terrain.png'),path.join(root,'farm-terrain.png'))
        assert(raw.includes('Direct3D 11.0'))
        assert(raw.includes('threads=MultiThreaded') && !raw.includes('kGfxThreadingModeClientWorkerJobs'))
        assert(raw.includes('version='+fs.readFileSync(path.join(copy,'VERSION.txt'),'utf8').trim()+' '))
        if(seconds>=20)assert(result.windows.length>0)
        assert(result.windows.every(w=>w.cap===60 && w.sync===0))
        if(mode==='low') {
          assert(raw.includes('Low memory mode: using on-demand shaders'))
          assert(result.windows.every(w=>w.mip>=1 && w.shadows==='Disable'))
        }
        const preferences=JSON.parse(fs.readFileSync(settings,'utf8'))
        assert.equal(preferences.targetFrameRate,120)
        assert.equal(preferences.textureQuality,0)
      }
    }
    result.within5s=result.auth[0]<=5000
    result.status=result.within5s?'PASS':'SLOW_AUTH'
    if(!result.within5s)process.exitCode=1
  } catch(e) { result.status='FAILED'; result.error=String(e.stack); process.exitCode=1 }
  finally {
    if(child && child.exitCode===null)child.kill()
    if(server){ for(const c of server.clients)c.terminate(); server.close() }
    save()
    console.log(result.status,result.error||'')
  }
}
run().catch(e=>{console.error(e);process.exitCode=1})
