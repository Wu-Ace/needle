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
  ClientWebSocket socket;CancellationTokenSource cancel;
  readonly ConcurrentQueue<string> incoming=new ConcurrentQueue<string>();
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
  Task sending;bool closing,quitting,quitAllowed;float authDeadline;
  RecoveryGiftPanel panel;
  string play,status="";
  public bool Authenticated {get;private set;}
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
  async void Start()
  {
   Application.wantsToQuit+=WantsToQuit;Application.runInBackground=true;
   int port;if(!int.TryParse(Arg("--ws-port"),out port)||port<1||port>65535||string.IsNullOrEmpty(Arg("--auth-token"))||string.IsNullOrEmpty(Arg("--play-id"))||string.IsNullOrEmpty(Arg("--language"))){status="Invalid TikTok launch parameters. Restart from TikTok LIVE Studio.";return;}
   play=Arg("--play-id");
   cancel=new CancellationTokenSource();socket=new ClientWebSocket();socket.Options.KeepAliveInterval=TimeSpan.FromSeconds(15);
   try{
    using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token)){timeout.CancelAfter(4000);await socket.ConnectAsync(new Uri("ws://127.0.0.1:"+port),timeout.Token);}
    await Send(new Message{type="AUTH",auth_token=Arg("--auth-token"),session_id=Arg("--session-id"),timestamp=Now(),client_info=new Info()});
    authDeadline=Time.realtimeSinceStartup+5;
    await Receive();
   }catch(Exception error){if(!closing)Debug.LogWarning("[TikTok] Receive ended: "+error.Message);incoming.Enqueue("END");}
  }
  static long Now()=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
  async Task Send(Message m){if(socket==null||socket.State!=WebSocketState.Open)return;var b=Encoding.UTF8.GetBytes(JsonUtility.ToJson(m));await socket.SendAsync(new ArraySegment<byte>(b),WebSocketMessageType.Text,true,cancel.Token);}
  async Task Receive()
  {
   var buffer=new byte[8192];
   while(socket.State==WebSocketState.Open||socket.State==WebSocketState.CloseSent){
    while(incoming.Count>=256)await Task.Delay(10,cancel.Token);
    using(var stream=new MemoryStream()){
    WebSocketReceiveResult r;do{
     r=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),cancel.Token);
     if(r.MessageType==WebSocketMessageType.Close){if(socket.State==WebSocketState.CloseReceived)await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"",CancellationToken.None);incoming.Enqueue("END");return;}
     if(r.MessageType!=WebSocketMessageType.Text)throw new IOException("Expected text");
     stream.Write(buffer,0,r.Count);if(stream.Length>262144)throw new IOException("Message limit");
    }while(!r.EndOfMessage);
    incoming.Enqueue(Encoding.UTF8.GetString(stream.ToArray()));
   }}incoming.Enqueue("END");
  }
  void Update()
  {
   if(authDeadline>0&&!Authenticated&&Time.realtimeSinceStartup>authDeadline){authDeadline=0;BeginClose(false);}
   string json;int limit=0;
   double deadline = Time.realtimeSinceStartupAsDouble + 0.002;
   while(limit++<32 && Time.realtimeSinceStartupAsDouble < deadline && incoming.TryDequeue(out json)){
    if(json=="END"){End();continue;}
    Message m;try{m=JsonUtility.FromJson<Message>(json);}catch{continue;}if(m==null)continue;
    if(m.type=="AUTH_RESULT"){authDeadline=0;Authenticated=m.success;LastErrorCode=m.error_code;status=m.success?"":"TikTok authentication failed ("+m.error_code+"). Restart from TikTok LIVE Studio.";if(!m.success)BeginClose(false);continue;}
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
      ["MeteorLasso"]="MeteorLasso",
      ["StrawAscension"]="StrawAscension",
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
  void End(){Authenticated=false;authDeadline=0;if(string.IsNullOrEmpty(status))status="TikTok session ended. Restart the game from TikTok LIVE Studio.";}
  async void BeginClose(bool normalExit)
  {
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
  void OnDestroy(){archive?.Dispose();Application.wantsToQuit-=WantsToQuit;cancel?.Cancel();socket?.Abort();socket?.Dispose();cancel?.Dispose();}
 }
}




