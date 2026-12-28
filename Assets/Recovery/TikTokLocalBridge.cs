using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
namespace RecoveryTikTok
{
 public sealed class TikTokLocalBridge:MonoBehaviour
 {
  [Serializable] class Message {public string type,version="1.0.0",auth_token,session_id,reason,message,error_code;public int reason_code;public long timestamp;public bool success;public Info client_info;public Payload payload;}
  [Serializable] class Info {public string game_id="7709460843868113685";}
  [Serializable] class Payload {public string command,@event;public Data data;}
  [Serializable] class Data {public string interaction_id,play_id,instruction,trigger_avatar_url,trigger_nick_name,trigger_encrypted_id,comment_text;public int count;public Ack ack_data;}
  [Serializable] class Ack {public string interaction_id;public bool result;public long ack_timestamp;}
  sealed class Result {public bool Completed,Success;public int Accepted; public string Route,Viewer;}
  volatile ClientWebSocket socket;
  CancellationTokenSource cancel;
  readonly ConcurrentQueue<Message> incoming=new ConcurrentQueue<Message>();
  readonly Message sessionEnded=new Message();
  readonly Queue<Message> outgoing=new Queue<Message>();
  readonly Dictionary<string,Result> results=new Dictionary<string,Result>();
  const int ReceiptLimit = 4096;
  readonly Queue<string> receiptOrder = new Queue<string>();
  SessionReceiptArchive archive;
  bool GetReceipt(string id, out Result receipt)
  {
   if(results.TryGetValue(id,out receipt))return true;
   try {
    receipt=new Result();
    if(archive != null && archive.TryGet(id,out receipt.Success,out receipt.Accepted,out receipt.Route,out receipt.Viewer))receipt.Completed=true;
    if(results.Count >= ReceiptLimit){
     string oldest=receiptOrder.Peek();
     var record=results[oldest];
     if(!record.Completed)throw new InvalidOperationException("Receipt still pending");
     if(archive==null)archive=new SessionReceiptArchive();
     archive.Add(oldest,record.Success,record.Accepted,record.Route,record.Viewer);
     receiptOrder.Dequeue();
     results.Remove(oldest);
    }
    results.Add(id,receipt);
    receiptOrder.Enqueue(id);
    return true;
   } catch(Exception error){
    Debug.LogException(error);
    status="Gift receipt storage unavailable. Restart the session.";
    BeginClose(false);
    return false;
   }
  }
  Task sending;bool closing,quitting,quitAllowed;
  RecoveryGiftPanel panel;
  string play,status="";
  public bool Authenticated {get;private set;}
  internal static bool LiveAuthenticated {get;private set;}
  public int Acknowledged {get;private set;}
  public string Status=>status;
  public string LastInteraction {get;private set;}
  public bool LastResult {get;private set;}
  public string LastErrorCode {get;private set;}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Install()
  {
   if(Arg("--ws-port")==null)return;
   var g=new GameObject("TikTok local session");DontDestroyOnLoad(g);g.AddComponent<TikTokLocalBridge>();
  }
  static string Arg(string key){var a=Environment.GetCommandLineArgs();for(int i=0;i<a.Length;i++){if(a[i].StartsWith(key+"=",StringComparison.Ordinal))return a[i].Substring(key.Length+1);if(a[i]==key&&i+1<a.Length)return a[i+1];}return null;}
  void Awake()
  {
   Application.wantsToQuit+=WantsToQuit;Application.runInBackground=true;
   int port;if(!int.TryParse(Arg("--ws-port"),out port)||port<1||port>65535||string.IsNullOrEmpty(Arg("--auth-token"))||string.IsNullOrEmpty(Arg("--play-id"))||string.IsNullOrEmpty(Arg("--language"))){status="Invalid TikTok launch parameters. Restart from TikTok LIVE Studio.";return;}
   play=Arg("--play-id");
   cancel=new CancellationTokenSource();
   var token=cancel.Token;
   var auth=new Message{type="AUTH",auth_token=Arg("--auth-token"),session_id=Arg("--session-id"),client_info=new Info()};
   // The main thread can stall during scene loading. Keep the handshake independent of frames.
   _ = Task.Run(()=>RunSession(port,auth,token),token);
  }
  async Task RunSession(int port,Message auth,CancellationToken lifetime)
  {
   string phase="connect";
   try
   {
    using(var start=CancellationTokenSource.CreateLinkedTokenSource(lifetime))
    {
     start.CancelAfter(4000);
     socket=await Connect(new Uri("ws://127.0.0.1:"+port),start.Token);
     phase="send";
     auth.timestamp=Now();
     var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(auth));
     await socket.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,start.Token);
    }
    phase="auth";
    var buffer=new byte[8192];
    using(var response=CancellationTokenSource.CreateLinkedTokenSource(lifetime))
    {
     response.CancelAfter(5000);
     while(true)
     {
      var reply=await ReceiveMessage(buffer,response.Token);
      if(reply==null || reply.type=="DISCONNECT")return;
      if(reply.type!="AUTH_RESULT")continue;
      incoming.Enqueue(reply);
      if(!reply.success)
      {
       // Finish both halves of the handshake even while the main thread loads a scene.
       response.CancelAfter(1500);
       await socket.CloseAsync(WebSocketCloseStatus.NormalClosure,"Session ended",response.Token);
       return;
      }
      break;
     }
    }
    phase="receive";
    while(socket.State==WebSocketState.Open || socket.State==WebSocketState.CloseSent)
    {
     while(incoming.Count>=256)await Task.Delay(10,lifetime);
     var message=await ReceiveMessage(buffer,lifetime);
     if(message==null)break;
     if(message.type!="AUTH_RESULT")incoming.Enqueue(message);
    }
   }
   catch(Exception error)
   {
    if(!lifetime.IsCancellationRequested)
    {
     sessionEnded.reason=phase;
     sessionEnded.message=error.GetType().Name;
     socket?.Abort();
    }
   }
   finally
   {
    socket?.Dispose();
    if(!lifetime.IsCancellationRequested)incoming.Enqueue(sessionEnded);
   }
  }
  // The service consumes each token once. Only retry before the first AUTH send.
  static async Task<ClientWebSocket> Connect(Uri address,CancellationToken token)
  {
   for(int attempt=0;;attempt++)
   {
    token.ThrowIfCancellationRequested();
    var candidate=new ClientWebSocket();
    candidate.Options.KeepAliveInterval=TimeSpan.FromSeconds(15);
    try
    {
     await candidate.ConnectAsync(address,token);
     return candidate;
    }
    catch(Exception e) when(e is WebSocketException || e is IOException || e is System.Net.Sockets.SocketException)
    {
     candidate.Dispose();
     await Task.Delay(Math.Min(500,100*(attempt+1)),token);
    }
    catch { candidate.Dispose(); throw; }
   }
  }
  static long Now()=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
  async Task Send(Message m){if(socket==null||socket.State!=WebSocketState.Open)return;var b=Encoding.UTF8.GetBytes(JsonUtility.ToJson(m));await socket.SendAsync(new ArraySegment<byte>(b),WebSocketMessageType.Text,true,cancel.Token);}
  async Task<Message> ReceiveMessage(byte[] buffer,CancellationToken token)
  {
   using var stream=new MemoryStream();
   while(true)
   {
    var r=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),token);
    if(r.MessageType==WebSocketMessageType.Close)
    {
     if(socket.State==WebSocketState.CloseReceived)
      await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"",token);
     return null;
    }
    if(r.MessageType!=WebSocketMessageType.Text)throw new IOException("Expected text");
    if(stream.Length+r.Count>262144)throw new IOException("Message limit");
    stream.Write(buffer,0,r.Count);
    if(!r.EndOfMessage)continue;
    try
    {
     var message=JsonUtility.FromJson<Message>(Encoding.UTF8.GetString(stream.GetBuffer(),0,(int)stream.Length));
     if(message!=null)return message;
    }
    catch(ArgumentException) { /* Ignore malformed JSON without ending the live session. */ }
    stream.SetLength(0);
   }
  }
  void Update()
  {
   int limit=0;
   double deadline = Time.realtimeSinceStartupAsDouble + 0.002;
   while(limit++<32 && Time.realtimeSinceStartupAsDouble < deadline && incoming.TryDequeue(out var m)){
    if(ReferenceEquals(m,sessionEnded)){
     if(!closing && m.reason!=null)Debug.LogWarning("[TikTok] Session ended during "+m.reason+": "+m.message);
     End();continue;
    }
    if(closing)continue;
    if(m.type=="AUTH_RESULT"){
     Authenticated=m.success;
     LiveAuthenticated=m.success&&!RecoveryIsolation.ReviewRun&&!NeedleInAHaystack.LiveStartupPolicy.SmokeTest;
     LastErrorCode=m.error_code;
     status=m.success?"":"TikTok authentication failed ("+m.error_code+"). Restart from TikTok LIVE Studio.";
     Debug.Log("[TikTok] AUTH_RESULT success="+m.success);
     continue;
    }
    if(m.type=="DISCONNECT"){BeginClose(false);continue;}
    if(!Authenticated||closing||m.type!="GAME_COMMAND"||m.payload==null||m.payload.command!="TRIGGER_EFFECT"||m.payload.data==null)continue;
    var d=m.payload.data;if(string.IsNullOrEmpty(d.interaction_id)||d.interaction_id.Length>160)continue;
    if(d.play_id!=play){AckFor(d.interaction_id,false);continue;}
    if(!GetReceipt(d.interaction_id,out var result))continue;
    Routes.TryGetValue(d.instruction??"",out var route);
    string viewer=d.trigger_encrypted_id??string.Empty;
    if(result.Completed){
     if(result.Accepted==0){AckFor(d.interaction_id,result.Success);continue;}
     if(route!=result.Route || viewer!=result.Viewer || d.count<1){AckFor(d.interaction_id,false);continue;}
     if(d.count<=result.Accepted){AckFor(d.interaction_id,true);continue;}
    }
    int copies=d.count-result.Accepted;
    Action<bool> complete=ok=>{
     if(ok || result.Accepted==0){result.Completed=true;result.Success=ok;}
     AckFor(d.interaction_id,ok);
    };
    if (!panel) panel = FindFirstObjectByType<RecoveryGiftPanel>();
    var pile=NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector;
    if (panel && (string.Equals(d.instruction, "AudienceLike", StringComparison.OrdinalIgnoreCase) ||
                  RecoveryAudienceEvents.IsCommentCommand(d.instruction)))
    {
        complete(panel.ReceiveAudience(play, d.interaction_id, d.instruction, d.count, d.comment_text,
            d.trigger_nick_name, AllowedAvatar(d.trigger_avatar_url)));
        continue;
    }
    if(!panel||!pile||!pile.IsServer||pile.IsVictory||d.count<1||
       route==null){complete(false);continue;}
    try
    {
        var sender=new Newtonsoft.Json.Linq.JObject
        {
            ["id"]=d.trigger_encrypted_id,
            ["name"]=d.trigger_nick_name,
            ["avatar_url"]=AllowedAvatar(d.trigger_avatar_url)
        };
        var payload=new Newtonsoft.Json.Linq.JObject
        {
            ["event_id"]=result.Accepted==0 ? d.interaction_id : new string('~',161)+d.count.ToString(System.Globalization.CultureInfo.InvariantCulture)+"/"+d.interaction_id,
            ["count"]=copies,
            ["sender"]=sender
        };
        LiveHitchAnalytics.Mark("gift_received", "viewer", route, copies);
        bool accepted=panel.QueueCopies(route,payload.ToString(Newtonsoft.Json.Formatting.None),copies,
            liveGift: !RecoveryIsolation.ReviewRun, liveBatchId: d.interaction_id, liveBatchTotal: d.count);
        bool first=result.Accepted==0;
        if(accepted){result.Accepted=d.count;result.Route=route;result.Viewer=viewer;}
        if(accepted && first) pile.RecordWheelGifter(string.IsNullOrWhiteSpace(d.trigger_encrypted_id) ?
            (string.IsNullOrWhiteSpace(d.trigger_nick_name) ? null : "name:"+d.trigger_nick_name) : "id:"+d.trigger_encrypted_id);
        complete(accepted);
    }
    catch(Exception error){Debug.LogException(error);complete(false);}
   }
   if(sending!=null&&sending.IsCompleted){if(sending.IsFaulted)End();sending=null;}
   if(!closing&&sending==null&&outgoing.Count>0&&socket!=null&&socket.State==WebSocketState.Open)sending=SendPending();
  }
  async Task SendPending()
  {
   double deadline = Time.realtimeSinceStartupAsDouble + 0.001;
   for (int sent = 0; sent < 32 && outgoing.Count > 0 && !closing; sent++)
   {
    await Send(outgoing.Dequeue());
    if (Time.realtimeSinceStartupAsDouble >= deadline) break;
   }
  }
  static readonly Dictionary<string,string> Routes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
  {
      ["StrawSahur"]="StrawSahur",
      ["RapidSweep"]="RapidSweep",
      ["HayCourier"]="HayCourier",
      ["BeeSwarm"]="BeeSwarm",
      ["HayBlower"]="HayBlower",
      ["HayVacuum"]="HayVacuum",
      ["HarvestFlamethrower"]="HarvestFlamethrower",
      ["StreamerClones"]="StreamerClones",
      ["HayEngraving"]="HayEngraving",
      ["StrawAscension"]="StrawAscension",
      // The catalog also registers Starship for this effect.
      ["OrbitalStrike"]=RecoveryMeteorLasso.GiftName,
      [RecoveryMeteorLasso.GiftName]=RecoveryMeteorLasso.GiftName,
      ["HotPotato"]="HotPotato", ["gift_hot_potato"]="HotPotato",
      ["Yeet"]="Yeet", ["gift_yeet"]="Yeet",
      ["HayRover"]="HayRover", ["gift_hay_rover"]="HayRover",
      ["Jail"]="Jail", ["gift_jail"]="Jail",
      ["Airdrop"]="Airdrop", ["gift_airdrop"]="Airdrop",
      ["TralaleroTralala"]="TralaleroTralala",
      ["HayRain"]="HayRain", ["gift_hay_rain"]="HayRain",
      ["Tornado"]="Tornado", ["gift_tornado"]="Tornado",
      ["Airstrike"]="Airstrike", ["gift_airstrike"]="Airstrike"
  };
  static TikTokLocalBridge()
  {
      foreach (var key in new List<string>(Routes.Values))
      {
          if (key == "PigParade") continue;
          var name = RecoveryGiftCatalog.CommandName(key);
          if (name != null) Routes[name] = key;
      }
  }
  static string AllowedAvatar(string value)
  {
      if (!Uri.TryCreate(value,UriKind.Absolute,out var uri)||uri.Scheme!=Uri.UriSchemeHttps) return "";
      return uri.Host.EndsWith(".tiktokcdn.com",StringComparison.OrdinalIgnoreCase)||
             uri.Host.EndsWith(".tiktokcdn-us.com",StringComparison.OrdinalIgnoreCase) ? uri.AbsoluteUri : "";
  }
  void AckFor(string id,bool result){Acknowledged++;LastInteraction=id;LastResult=result;outgoing.Enqueue(new Message{type="GAME_EVENT",timestamp=Now(),payload=new Payload{@event="GAME_TRIGGER_ACK",data=new Data{play_id=play,ack_data=new Ack{interaction_id=id,result=result,ack_timestamp=Now()}}}});}
  void End(){LiveAuthenticated=false;Authenticated=false;if(string.IsNullOrEmpty(status))status="TikTok session ended. Restart the game from TikTok LIVE Studio.";}
  async void BeginClose(bool normalExit)
  {
   LiveAuthenticated=false;
   if(closing)return;closing=true;End();
   // A stalled Studio connection must not keep the player alive during shutdown.
   using var closeDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(4));
   using var abortOnTimeout = closeDeadline.Token.Register(() => socket?.Abort());
   try{
    if(sending!=null)await sending;
    while(outgoing.Count>0&&socket.State==WebSocketState.Open)await Send(outgoing.Dequeue());
    if(normalExit&&socket!=null&&socket.State==WebSocketState.Open)await Send(new Message{type="DISCONNECT",reason_code=101,reason="GAME_EXIT",message="Game closed",timestamp=Now()});
    if(socket!=null&&socket.State==WebSocketState.Open)await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"Session ended",closeDeadline.Token);
   }catch(Exception){}
   if(quitting){quitAllowed=true;Application.Quit();}
  }
  bool WantsToQuit(){if(quitAllowed||socket==null||socket.State!=WebSocketState.Open)return true;quitting=true;BeginClose(true);return false;}
  void OnGUI(){
        using var sahurUi = SahurImpactFeedback.OffsetGui();if(!string.IsNullOrEmpty(status))GUI.Box(new Rect(20,20,600,55),status);}
  void OnDestroy(){LiveAuthenticated=false;archive?.Dispose();Application.wantsToQuit-=WantsToQuit;cancel?.Cancel();socket?.Abort();socket?.Dispose();cancel?.Dispose();}
 }
}




