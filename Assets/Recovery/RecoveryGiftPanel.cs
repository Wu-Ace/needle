using System.Linq;
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Threading.Tasks;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class RecoveryGiftPanel : MonoBehaviour
{
    object mod, dispatcher, server;
    IList originalToasts;
    FieldInfo toastText;
    static readonly Dictionary<string,string[]> GiftWarnings=new()
    {
        {"zh-Hans",new[]{"空袭来袭！","炸弹烫手！快扔出去！","蜂群来了！快跑！"}},
        {"zh-Hant",new[]{"空襲來了！","炸彈燙手！快丟出去！","蜂群來了！快跑！"}},
        {"ja",new[]{"空襲が来る！","爆弾だ！投げて！","ハチだ！逃げて！"}},
        {"ko",new[]{"공습 경보!","폭탄이다! 던져!","벌 떼다! 도망쳐!"}},
        {"fr",new[]{"Raid aérien en approche !","Une bombe ! Lance-la !","Des abeilles ! Cours !"}},
        {"de",new[]{"Luftangriff im Anflug!","Eine Bombe! Wirf sie weg!","Bienen! Lauf!"}},
        {"es",new[]{"¡Ataque aéreo en camino!","¡Una bomba! ¡Lánzala!","¡Abejas! ¡Corre!"}},
        {"es-419",new[]{"¡Se acerca un ataque aéreo!","¡Una bomba! ¡Lánzala!","¡Abejas! ¡Corre!"}},
        {"pt-BR",new[]{"Ataque aéreo a caminho!","Uma bomba! Jogue longe!","Abelhas! Corra!"}},
        {"pt-PT",new[]{"Ataque aéreo a caminho!","Uma bomba! Atira-a!","Abelhas! Corre!"}},
        {"ru",new[]{"Воздушная атака!","Бомба! Бросай!","Пчёлы! Беги!"}},
        {"uk",new[]{"Повітряна атака!","Бомба! Кидай!","Бджоли! Тікай!"}},
        {"pl",new[]{"Nadchodzi nalot!","Bomba! Rzuć ją!","Pszczoły! Uciekaj!"}},
        {"tr",new[]{"Hava saldırısı geliyor!","Bomba! Fırlat!","Arılar! Kaç!"}},
        {"it",new[]{"Attacco aereo in arrivo!","Una bomba! Lanciala!","Api! Scappa!"}},
        {"th",new[]{"ระวังการโจมตีทางอากาศ!","ระเบิด! โยนทิ้งเร็ว!","ฝูงผึ้ง! วิ่งเร็ว!"}},
        {"cs",new[]{"Blíží se nálet!","Bomba! Odhoď ji!","Včely! Utíkej!"}},
        {"hu",new[]{"Légitámadás közeleg!","Bomba! Dobd el!","Méhek! Fuss!"}},
        {"nl",new[]{"Luchtaanval op komst!","Een bom! Gooi hem weg!","Bijen! Rennen!"}},
        {"vi",new[]{"Sắp có không kích!","Bom! Ném đi!","Ong! Chạy mau!"}},
        {"da",new[]{"Luftangreb på vej!","En bombe! Kast den!","Bier! Løb!"}},
        {"no",new[]{"Flyangrep på vei!","En bombe! Kast den!","Bier! Løp!"}},
        {"sv",new[]{"Flyganfall på väg!","En bomb! Kasta den!","Bin! Spring!"}},
        {"fi",new[]{"Ilmaisku tulossa!","Pommi! Heitä se!","Mehiläisiä! Juokse!"}},
        {"ro",new[]{"Vine un atac aerian!","O bombă! Arunc-o!","Albine! Fugi!"}},
        {"bg",new[]{"Идва въздушен удар!","Бомба! Хвърли я!","Пчели! Бягай!"}},
        {"el",new[]{"Έρχεται αεροπορική επιδρομή!","Βόμβα! Πέτα την!","Μέλισσες! Τρέξε!"}},
        {"id",new[]{"Serangan udara mendekat!","Bom! Lemparkan!","Lebah! Lari!"}},
        {"ms",new[]{"Serangan udara menghampiri!","Bom! Baling!","Lebah! Lari!"}},
        {"ar",new[]{"غارة جوية قادمة!","قنبلة! ارمها!","نحل! اهرب!"}},
        {"az",new[]{"Hava hücumu yaxınlaşır!","Bomba! Tulla!","Arılar! Qaç!"}},
        {"my",new[]{"လေကြောင်းတိုက်ခိုက်မှု လာနေပြီ!","ဗုံး! လွှင့်ပစ်လိုက်!","ပျားတွေ! ပြေး!"}},
        {"he",new[]{"תקיפה אווירית מתקרבת!","פצצה! לזרוק מהר!","דבורים! לברוח!"}},
        {"hr",new[]{"Stiže zračni napad!","Bomba! Baci je!","Pčele! Bježi!"}}
    };
    
    readonly Dictionary<string,Func<string,string>> routes=new Dictionary<string,Func<string,string>>();
    sealed class GiftRequest
    {
        public string Name, Payload;

        public HaystackDirector Pile;
        public int PileGeneration;
        public long Priority;
        public float QueuedAt;
        public string LiveBatchId;
        public long Arrival; public float RetryAt;
        public float ComboClosesAt;
        public bool Started;
        public Transform Actor;
        public bool AwaitingActor;
        public float BindDeadline;
        public RecoveryStreamerClones SquadOwner;
        public bool ActiveActor => SquadOwner ? SquadOwner.ActiveCount > 0 : Actor;
        public int Remaining = 1;
        public GiftRequest TakeCopies(int count)
        {
            Remaining -= count;
            var copy = (GiftRequest)MemberwiseClone();
            copy.Remaining = count;
            copy.Sender = new RecoveryViewerGifts.Sender { Id=Sender.Id, Name=Sender.Name, Avatar=Sender.Avatar, Event=Sender.Event,
                CountsForLeaderboard=Sender.CountsForLeaderboard };
            return copy;
        }
        public bool BelongsTo(HaystackDirector pile) => pile && Pile == pile && PileGeneration == pile.GiftPileGeneration;
        public RecoveryViewerGifts.Sender Sender;
        public Func<string,string> Handler;

    }

    long queuedCopies, nextArrival, queuedSmallCopies;
    readonly Dictionary<long, LinkedListNode<GiftRequest>> lastInsertedByPriority = new();
    void InsertPending(GiftRequest request)
    {
        if (IsSmallParallelGift(request)) queuedSmallCopies += request.Remaining;
        if (lastInsertedByPriority.TryGetValue(request.Priority, out var hint) &&
            hint.List == giftQueue && hint.Value.Arrival < request.Arrival &&
            (hint.Next == null || hint.Next.Value.Priority < request.Priority))
        {
            lastInsertedByPriority[request.Priority] = giftQueue.AddAfter(hint, request);
            return;
        }
        var node = giftQueue.Last;
        while (node != null && (node.Value.Priority < request.Priority ||
            (node.Value.Priority == request.Priority && node.Value.Arrival >= request.Arrival)))
            node = node.Previous;
        lastInsertedByPriority[request.Priority] = node == null
            ? giftQueue.AddFirst(request) : giftQueue.AddAfter(node, request);
    }

    void RemovePending(LinkedListNode<GiftRequest> node)
    {
        if (IsSmallParallelGift(node.Value)) queuedSmallCopies -= node.Value.Remaining;
        if (lastInsertedByPriority.TryGetValue(node.Value.Priority, out var hint) && hint == node)
            lastInsertedByPriority.Remove(node.Value.Priority);
        giftQueue.Remove(node);
    }

    void PromoteLiveBatch(string batchId, HaystackDirector pile, long totalPrice)
    {
        if (batchId == null) return;
        // Walk the original nodes once. Reinserted nodes already have the new priority.
        for (var node = giftQueue.First; node != null;)
        {
            var next = node.Next;
            var gift = node.Value;
            if (gift.LiveBatchId == batchId && gift.BelongsTo(pile) && totalPrice > gift.Priority)
            {
                RemovePending(node);
                gift.Priority = totalPrice;
                InsertPending(gift);
            }
            node = next;
        }
    }

    readonly LinkedList<GiftRequest> giftQueue = new LinkedList<GiftRequest>();
    sealed class RunningGift { public GiftRequest Request; public string Name; public Task<string> Task; public RecoveryViewerGifts.Sender Sender; }
    RecoveryViewerGifts viewers;
    RecoveryStrawAscension ascension;
    RecoveryHaystackDrop haystackDrop;
    readonly List<RunningGift> runningGifts = new List<RunningGift>();
    static RecoveryGiftPanel instance;
    internal static void DrawFilmSender(RecoveryViewerGifts viewers,string film)
    {
        if(instance) instance.audience.DrawAudienceCards(viewers,null,film);
    }
    private bool recordingMode;
    internal static bool SideHudHidden => RecoverySling.Active || (instance && instance.recordingMode);
    GiftRequest currentGift;
    GiftRequest awaitingGameplay;
    GiftRequest fallingDrop;
    readonly Dictionary<GiftRequest,SahurStrike> pendingStrikes = new Dictionary<GiftRequest,SahurStrike>();
    SahurStrike sahur;
    readonly List<GiftRequest> simultaneous = new List<GiftRequest>(7);

    static int ActiveLimit(string name) => name switch
    {
        RecoveryHayVacuum.GiftName or "BeeSwarm" => 1,
        "StrawSahur" => 3,
        "HotPotato" or "HayCourier" or RecoveryHayBlower.GiftName => int.MaxValue,
        "Airdrop" or "StreamerClones" => 1,
        _ => 0
    };

    bool CanStartType(string name)
    {
        if (name is ("HotPotato" or "BeeSwarm") && simultaneous.Exists(g => g.Name == name && g.AwaitingActor)) return false;
        int limit = ActiveLimit(name);
        if (limit == int.MaxValue) return true;
        if (limit == 0) return CanStartExclusive(name);
        int active = 0;
        foreach (var gift in simultaneous)
            if (gift.Name == name && ++active >= limit) return false;
        return true;
    }

    bool CanStartExclusive(string name)
    {
        if (simultaneous.Count == 0) return true;
        // Couriers follow their own paths and deliver independently of the airstrike shot.
        return name == "Airstrike" && simultaneous.TrueForAll(gift =>
            gift.Name == RecoveryHayCourier.GiftName && gift.Started && gift.ActiveActor);
    }

    internal static void BindGiftSwarm(Transform swarm) => BindNativeActor("BeeSwarm", swarm);
    internal static RecoveryViewerGifts.Sender BindPotato(Transform bomb) => BindNativeActor("HotPotato", bomb);

    static RecoveryViewerGifts.Sender BindNativeActor(string name, Transform actor)
    {
        if (!instance || !actor || (OriginalGift != name && !(OriginalGift == null && RecoveryAirdropTrail.Dispatching))) return null;
        var request = instance.simultaneous.Find(g => g.Name == name && g.AwaitingActor &&
            g.Pile && g.Pile.gameObject.scene == actor.gameObject.scene &&
            (OriginalGift == null || g.Sender == OriginalSender));
        if (request == null) return OriginalSender;
        request.Actor = actor;
        request.Started = true;
        request.AwaitingActor = false;
        request.BindDeadline = 0;
        Debug.Log($"[NativeGift] spawned {name} viewer={request.Sender.Id} event={request.Sender.Event} actor={actor.GetInstanceID()}");
        return request.Sender;
    }

    internal static void FinishNativeActor(Transform actor, string outcome)
    {
        if (!instance) return;
        var request = instance.simultaneous.Find(g => g.Actor == actor);
        if (request == null) return;
        Debug.Log($"[NativeGift] {outcome} {request.Name} viewer={request.Sender.Id} event={request.Sender.Event} actor={actor.GetInstanceID()}");
        instance.simultaneous.Remove(request);
    }
    const float GiftStartInterval = 0.35f;
    const float BusyGiftStartInterval = 0.2f;
    bool fastSmallGifts;
    float lastGiftStart = float.NegativeInfinity;
    float nextGiftStart;

    static bool IsSmallParallelGift(GiftRequest gift) =>
        gift.Priority >= 0 && gift.Name is ("StrawSahur" or "HotPotato" or "HayCourier" or RecoveryHayBlower.GiftName or RecoveryHayVacuum.GiftName);

    void UpdateSmallGiftPace()
    {
        if (queuedSmallCopies >= 10) fastSmallGifts = true;
        else if (queuedSmallCopies <= 4) fastSmallGifts = false;
    }
    float nextCommentCourierAttempt;
    Transform effectRoot;
    internal static bool CanStartDrawPrize => !instance || (!instance.GiftPlaying && (instance.giftQueue.First == null || instance.giftQueue.First.Value.Priority < 0));
    bool GiftPlaying => simultaneous.Count != 0 || ExclusiveGiftPlaying;
    bool ExclusiveGiftPlaying => currentGift != null && currentGift.Pile && currentGift.BelongsTo(HaystackDirector.ActiveLocalDirector) &&
        (runningGifts.Count > 0 || sahur || haystackDrop || rapidPlaying || effectRoot || hayVacuum || activeRain || (activeRainGrowth && activeRainGrowth.enabled) ||
         viewers.UsesNoticeTimer(currentGift.Name) || viewers.HasRunningActors || viewers.PendingEntities > 0 || RecoveryMeteorLasso.Active ||
         ascension.Playing || ascension.HasPending || RecoveryEngravingMark.CameraBusy || RecoveryPigSightlines.Active ||
         TornadoAgent.ActiveServerTornado || TornadoAgent.ActiveTornado || AirstrikeRemoteFindItem.AnyActive ||
         AirstrikeGiftCamera.HasActiveShot || RecoveryYeetCannon.NatureVisibilityCamera ||
         (currentGift.Name=="Airdrop" && currentGift.Sender.Model) ||
         RecoveryLicensedCage.Remaining > 0 || CageAdDisplay.Departing);
    RecoveryHayWaterfall activeRain;
    RecoveryCollectibleHayRain activeRainGrowth;
    bool rapidPlaying;
    public int QueuedGiftCount => (int)Math.Min(int.MaxValue, queuedCopies);
    static bool IsCameraGift(string name) =>
        name is "Airstrike" or "HayEngraving" or "Tornado" or RecoveryMeteorLasso.GiftName or RecoveryStrawAscension.GiftName;
    internal IReadOnlyList<string> LiveAudioAuditNames => Names;
    internal string LiveAudioAuditStatus => status;
    MethodInfo tick, drawGui, queue;
    string status="Loading original gift engine";
    bool open;
    internal static bool GridOpen => instance && instance.open && instance.giftGrid && instance.giftGrid.activeInHierarchy;
    internal static bool PanelAvailable
    {
        get
        {
#if UNITY_EDITOR || NEEDLE_GIFT_PANEL
            return true;
#else
            return false;
#endif
        }
    }
    bool editingSender;
    Vector2 scroll;
    string body="{\"viewer_id\":\"local-test\",\"viewer_name\":\"Tester\"}";
    // Display order and names follow the Feishu gift list. Dispatch and hotkeys also support legacy gifts.
    internal static readonly (string Key, string Label)[] PanelGifts =
    {
        ("StrawSahur", RecoveryGiftCatalog.CommandName("StrawSahur") + " · 1 coin"),
        ("RapidSweep", RecoveryGiftCatalog.CommandName("RapidSweep") + " · 10 coins"),
        ("HotPotato", RecoveryGiftCatalog.CommandName("HotPotato") + " · 10 coins"),
        ("HayCourier", RecoveryGiftCatalog.CommandName("HayCourier") + " · 1 coin"),
        ("BeeSwarm", RecoveryGiftCatalog.CommandName("BeeSwarm") + " · 20 coins"),
        ("HayBlower", RecoveryGiftCatalog.CommandName("HayBlower") + " · 30 coins"),
        ("HayVacuum", RecoveryGiftCatalog.CommandName("HayVacuum") + " · 30 coins"),
        ("Yeet", RecoveryGiftCatalog.CommandName("Yeet") + " · 100 coins"),
        ("HayRover", RecoveryGiftCatalog.CommandName("HayRover") + " · 100 coins"),
        ("Jail", RecoveryGiftCatalog.CommandName("Jail") + " · 199 coins"),
        ("Airdrop", RecoveryGiftCatalog.CommandName("Airdrop") + " · 299 coins"),
        ("HarvestFlamethrower", RecoveryGiftCatalog.CommandName("HarvestFlamethrower") + " · 299 coins"),
        ("TralaleroTralala", RecoveryGiftCatalog.CommandName("TralaleroTralala") + " · 399 coins"),
        ("StreamerClones", RecoveryGiftCatalog.CommandName("StreamerClones") + " · 399 coins"),
        ("HayRain", RecoveryGiftCatalog.CommandName("HayRain") + " · 500 coins"),
        ("HayEngraving", RecoveryGiftCatalog.CommandName("HayEngraving") + " · 500 coins"),
        ("Tornado", RecoveryGiftCatalog.CommandName("Tornado") + " · 1000 coins"),
        ("StrawAscension", RecoveryGiftCatalog.CommandName("StrawAscension") + " · 1000 coins · +1000 energy"),
        ("Airstrike", RecoveryGiftCatalog.CommandName("Airstrike") + " · 3000 coins"),
        ("MeteorLasso", RecoveryGiftCatalog.CommandName("MeteorLasso") + " · 3000 coins"),
    };
    static readonly string[] Names = PanelGifts.Select(gift => gift.Key).ToArray();
    private readonly RecoveryAudienceEvents audience = new RecoveryAudienceEvents();

    internal bool ReceiveAudience(string play, string id, string instruction, int count, string comment, string sender, string avatar) =>
        audience.Receive(play, id, instruction, count, comment, sender, avatar);

    private bool AudienceReady(string name)
    {
        var pile = HaystackDirector.ActiveLocalDirector;
        var player = Player();
        if (!pile || !pile.IsServer || pile.IsVictory || pile.IsPileResetting || !player || !player.ViewCamera)
            return false;
        if (name == RecoveryHayCourier.GiftName) return !pile.HasQueuedOrActivePrize;
        return giftQueue.Count == 0 && !GiftPlaying && !pile.HasQueuedOrActivePrize;
    }
    RecoveryHayVacuum hayVacuum;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install(){if(FindFirstObjectByType<RecoveryGiftPanel>()==null){var go=new GameObject("Recovered original gift panel");DontDestroyOnLoad(go);RecoveryArt.Install(go);go.AddComponent<RecoveryGiftPanel>();}}
    void Start()
    {
        instance=this;
        StartCoroutine(PrepareGiftAssets());
        gameObject.AddComponent<RecoveryHayCountHud>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-live-gift-audio-audit")>=0)gameObject.AddComponent<RecoveryLiveGiftAudioCheck>();
        viewers=gameObject.AddComponent<RecoveryViewerGifts>();
        if (RecoveryIsolation.ReviewRun) gameObject.AddComponent<RecoveryFarmReview>();
        ascension=gameObject.AddComponent<RecoveryStrawAscension>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-meteor-lasso-test")>=0)gameObject.AddComponent<RecoveryMeteorLassoCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-straw-ascension-test")>=0)gameObject.AddComponent<RecoveryStrawAscensionCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-streamer-clones-test")>=0)gameObject.AddComponent<RecoveryStreamerClonesCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-hay-courier-test")>=0)gameObject.AddComponent<RecoveryHayCourierCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-rapid-sweep-test")>=0)gameObject.AddComponent<RecoveryRapidSweepCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-haystack-drop-test")>=0)gameObject.AddComponent<RecoveryHaystackDropCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-engraving-game-acceptance")>=0 && Array.IndexOf(Environment.GetCommandLineArgs(),"-engraving-test")<0)gameObject.AddComponent<RecoveryEngravingGameAcceptance>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-engraving-session-preview")>=0)gameObject.AddComponent<RecoveryEngravingSessionPreview>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-engraving-test")>=0)gameObject.AddComponent<RecoveryHayEngravingCheck>();
        else if(Array.IndexOf(Environment.GetCommandLineArgs(),"-hole-flow-test")>=0)gameObject.AddComponent<RecoveryHoleFlowCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-hay-waterfall-test")>=0)gameObject.AddComponent<RecoveryHayWaterfallCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-licensed-cage-test")>=0)gameObject.AddComponent<RecoveryCageCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-worker-ground-test")>=0)gameObject.AddComponent<RecoveryWorkerCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-viewer-gifts-test")>=0)gameObject.AddComponent<RecoveryViewerGiftsCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-yeet-cannon-test")>=0)gameObject.AddComponent<RecoveryYeetCannonCheck>();
        gameObject.AddComponent<RecoverySceneryRemoval>();
        gameObject.AddComponent<RecoveryStarterShredder>();
        gameObject.AddComponent<RecoveryControlSigns>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-control-signs-test")>=0)gameObject.AddComponent<RecoveryControlSignsCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-gift-hotkey-test")>=0)gameObject.AddComponent<RecoveryGiftHotkeyCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-gift-queue-test")>=0)gameObject.AddComponent<RecoveryGiftQueueCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-terrain-continuity-test")>=0)gameObject.AddComponent<RecoveryTerrainCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-scenery-removal-test")>=0 || Array.IndexOf(Environment.GetCommandLineArgs(),"-equipment-market-test")>=0)gameObject.AddComponent<RecoverySceneryRemovalCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tornado-respawn-test")>=0)gameObject.AddComponent<RecoveryTornadoRespawnCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-airstrike-test")>=0)gameObject.AddComponent<RecoveryAirstrikeCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-structure-scale-test")>=0)gameObject.AddComponent<RecoveryStructureCheck>(); if(Array.IndexOf(Environment.GetCommandLineArgs(),"-local-return-test")>=0||Array.IndexOf(Environment.GetCommandLineArgs(),"-winter-preview-test")>=0)gameObject.AddComponent<RecoveryLocalReturnCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-campaign-menu-test")>=0)gameObject.AddComponent<RecoveryCampaignMenuCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-singleplayer-cleanup-test")>=0)gameObject.AddComponent<RecoverySinglePlayerCheck>();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-hud-redesign-test")>=0)gameObject.AddComponent<RecoveryHudCheck>();
        try
        {
            var host=Assembly.Load("EmbeddedServer");
            server=Activator.CreateInstance(host.GetType("A.d",true));
            dispatcher=Activator.CreateInstance(host.GetType("A.D",true));
            queue=dispatcher.GetType().GetMethod("ProcessQueue");
            var type=Assembly.Load("EmbeddedServer.Mod").GetType("A.A",true);
            mod=Activator.CreateInstance(type);
            var initialize=type.GetMethod("Initialize");
            var contextType=initialize.GetParameters()[0].ParameterType;
            var context=Activator.CreateInstance(contextType,new object[]{server,dispatcher,new Action<string>(s=>Debug.Log("[OriginalGift] "+s)),this});
            initialize.Invoke(mod,new[]{context});
            var toastType=type.GetNestedType("U",BindingFlags.Public|BindingFlags.NonPublic);
            if(toastType!=null){
                const BindingFlags fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
                toastText=toastType.GetFields(fields).FirstOrDefault(f=>f.FieldType==typeof(string));
                originalToasts=type.GetFields(fields).FirstOrDefault(f=>f.FieldType==typeof(List<>).MakeGenericType(toastType))?.GetValue(mod) as IList;
            }

            tick=type.GetMethod("Tick");drawGui=type.GetMethod("DrawGui");
            foreach(var field in type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public))
            {
                if(!(field.GetValue(mod) is Dictionary<string,Func<string,string>> commands))continue;
                foreach(var entry in commands)
                {
                    var closure=entry.Value.Target;if(closure==null)continue;
                    foreach(var f in closure.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public))
                        if (f.GetValue(closure) is Func<string,string> handler && handler.Method.Name.StartsWith("Handle"))
                        {
                            string name = handler.Method.Name.Substring(6);
                            if (Array.IndexOf(Names, name) < 0)
                            {
                                f.SetValue(closure, (Func<string,string>)(_ => throw new InvalidOperationException("Retired gift: " + name)));
                                continue;
                            }
                            // Keep the original dispatcher's main-thread handoff for playback.
                            // External commands use a separate closure which only admits the event.
                            var clone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(closure,null);
                            f.SetValue(clone,(Func<string,string>)(payload=>RunOriginal(name,payload,handler)));
                            routes[name]=(Func<string,string>)Delegate.CreateDelegate(typeof(Func<string,string>),clone,entry.Value.Method);
                            f.SetValue(closure,(Func<string,string>)(payload=>QueueExternalGift(name,payload)));
                            if(name=="Airdrop") externalAirdrop=entry.Value;
                        }
                }
            }
            Debug.Log("[RecoveryGift] Bound original command routes: "+routes.Count);
            status="Original gift DLL initialized; F8 panel";
        }
        catch(Exception e){status="Gift initialization: "+Unwrap(e).Message;Debug.LogException(Unwrap(e));}
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-recovery-smoke")>=0) StartCoroutine(Smoke());
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-hot-potato-combo-record") >= 0) StartCoroutine(CaptureHotPotatoCombos());
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-bee-combo-record") >= 0) StartCoroutine(RecordHotPotatoCombos(true));
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tiktok-recovery-smoke")>=0) StartCoroutine(StartTikTokSmokeRun());
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tiktok-recovery-classic-smoke")>=0) StartCoroutine(StartRun());
    }
    static Exception Unwrap(Exception e)=> e is TargetInvocationException && e.InnerException!=null ? e.InnerException:e;
    private PhysicsPlayerController cloneRosterPlayer;
    HaystackDirector rainArtFarm;
    IEnumerator PrepareGiftAssets()
    {
        yield return null;
        StartCoroutine(RecoveryAirdropTrail.PreparePlane());
        StartCoroutine(RecoveryGiftSound.PrepareBurstSounds());
        RecoveryMeteorLasso.PrepareIntro(transform);
        RecoveryHaystackDrop.PrepareGeometry();
        yield return null;
        HayRainIntro.PrepareStills();
        HayRainIntro.PrepareMovie(transform);
        yield return null;
        GiftCastArt.PrepareSahur();
        yield return null;
        if (RecoveryArt.Ready)
        {
            RecoveryGiftSound.Clip("sahur-knocks");
            yield return null;
            RecoveryGiftSound.Clip("courier-impact");
        }
    }

    void WarmRainArt(){
        var farm=HaystackDirector.ActiveLocalDirector;
        if(!farm || farm==rainArtFarm || !farm.IsSpawned || farm.PhysicsHay==null)return;
        rainArtFarm=farm;
        RecoveryGiftSound.Clip("hay-rain");
        RiftMouth.Prepare(farm);

    }    void Update()
    {
        if (Application.isFocused && Keyboard.current is { } keyboard &&
            keyboard.f2Key.wasPressedThisFrame && !keyboard.altKey.isPressed &&
            !keyboard.ctrlKey.isPressed && !keyboard.shiftKey.isPressed &&
            !ProductionCanvasHud.CoveringFarm && !ControllerTextEntry.IsOpen &&
            HaystackDirector.ActiveLocalDirector is { FarmTasksActive: true, IsVictory: false })
        {
            recordingMode = !recordingMode;
            if (recordingMode && open) SetOpen(false);
        }

        if (LocalPauseSettingsService.Instance?.IsPauseMenuOpen == true) return;
        WarmRainArt();
        if (PanelAvailable) PollGiftHotkeys();
        if (open && giftGrid && !Player()) SetOpen(false);

        for(int i=runningGifts.Count-1;i>=0;i--)
        {
            var running=runningGifts[i];
            if(!running.Task.IsCompleted)continue;

            try {
                status=running.Task.Result;
                bool success=false;
                string resultMessage=null;
                try {
                    var response=Newtonsoft.Json.Linq.JObject.Parse(status);
                    success=(bool?)response["success"]==true;
                    resultMessage=(string)response["message"];
                }catch{}
                if (success && running.Request.AwaitingActor) running.Request.BindDeadline = Time.time + 10f;
                if(success && running.Name=="RemoveWorker")viewers.ShowWorkerDeparture(resultMessage);
                if(!success && !running.Request.Started) RetryUnstarted(running.Request);
            }
            catch(Exception e){status=Unwrap(e).Message;if(!running.Request.Started)RetryUnstarted(running.Request);Debug.LogException(Unwrap(e));}
            LiveHitchAnalytics.Mark("gift_handler_completed", "game", running.Name);
            runningGifts.RemoveAt(i);
        }
        if (eagerCloneTest && HaystackDirector.ActiveLocalDirector)
        {
            if (!cloneRosterPlayer)
            {
                var localPlayer = Player();
                if (localPlayer && localPlayer.ViewCamera)
                {
                    cloneRosterPlayer = localPlayer;
                    var clones = localPlayer.GetComponent<RecoveryStreamerClones>() ??
                        localPlayer.gameObject.AddComponent<RecoveryStreamerClones>();
                    clones.StartCoroutine(clones.PrepareRoster(localPlayer));
                }
            }
        }
        else cloneRosterPlayer = null;
        audience.Dispatch(this, AudienceReady);
        preparingKatanaGift = false;
        StartNextGift();
        var katanaPile = HaystackDirector.ActiveLocalDirector;
        if (katanaPile && !preparingKatanaGift) {
            if (KatanaBlockingEffect) katanaPile.PauseKatanaForGift();
            else katanaPile.ResumeKatanaAfterGift();
        }
        if (PanelAvailable &&
            Keyboard.current?.f8Key.wasPressedThisFrame == true) SetOpen(!open);
        if(mod==null||tick==null)return;
        try{RecoveryAirdropTrail.Dispatching=true;try{queue.Invoke(dispatcher,null);tick.Invoke(mod,null);}finally{RecoveryAirdropTrail.Dispatching=false;}RecoveryLicensedCage.Refresh(mod);RecoveryWorkerGrounding.Refresh(mod);}catch(Exception e){status=Unwrap(e).Message;Debug.LogException(Unwrap(e));tick=null;}
    }
    public static bool ReservesNumberKeys => PanelAvailable;
    public static bool IsReservedBinding(string path)
    {
        if(!ReservesNumberKeys || string.IsNullOrEmpty(path))return false;
        path=path.ToLowerInvariant();
        if(!path.StartsWith("<keyboard>/"))return false;
        string key=path.Substring(11);
        return (key.Length==1 && char.IsDigit(key[0])) || (key.StartsWith("numpad") && key.Length==7 && char.IsDigit(key[6]));
    }
    static string HotkeyLabel(int index) => (index>=20?"Ctrl+":index>=10?"Shift+":"")+((index%10+1)%10);
    void PollGiftHotkeys()
    {
        var keyboard=Keyboard.current;
        if(keyboard==null || !Application.isFocused || editingSender || (!open && Cursor.lockState!=CursorLockMode.Locked) || !Player() || !HaystackDirector.ActiveLocalDirector || ControllerTextEntry.IsOpen)return;
        var selected=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
        if(selected && (selected.GetComponent<UnityEngine.UI.InputField>() || selected.GetComponent<TMPro.TMP_InputField>()))return;
        if(keyboard.altKey.isPressed || keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed)return;
        bool shift=keyboard.shiftKey.isPressed, ctrl=keyboard.ctrlKey.isPressed;
        if(shift && ctrl)return;
        if (!shift && !ctrl && keyboard.f11Key.wasPressedThisFrame)
        {
            PreviewAudienceEffects();
            return;
        }
        if (!shift && !ctrl && keyboard.pKey.wasPressedThisFrame)
        {
            TriggerRandomViewerGift();
            return;
        }
        for(int slot=0;slot<10;slot++)
        {
            Key digit=slot==9?Key.Digit0:(Key)((int)Key.Digit1+slot);
            Key pad=slot==9?Key.Numpad0:(Key)((int)Key.Numpad1+slot);
            if(!keyboard[digit].wasPressedThisFrame && !keyboard[pad].wasPressedThisFrame)continue;
            int index=slot+(ctrl?20:shift?10:0);
            string gift = index < Names.Length ? Names[index] : null;
            if(gift!=null && Trigger(gift))
            {
                Debug.Log("[RecoveryGiftHotkey] "+HotkeyLabel(index)+" -> "+gift);
            }
        }
    }
    private void PreviewAudienceEffects()
    {
        var farm = HaystackDirector.ActiveLocalDirector;
        if (!farm || !farm.FarmTasksActive || !farm.IsServer || farm.IsVictory || farm.IsPileResetting ||
            FindFirstObjectByType<RecoveryTikTok.TikTokLocalBridge>()) return;
        const string session = "local-preview";
        ReceiveAudience(session, Guid.NewGuid().ToString("N"), "AudienceLike", HaystackDirector.Clearing.likesPerDraw, null, "Preview viewer", null);
        for (int i = 0; i < 5; i++)
            ReceiveAudience(session, Guid.NewGuid().ToString("N"), "AudienceComment", 1, RecoveryAudienceEvents.CommentKeyword, "Preview viewer", null);
        if (open) SetOpen(false);
    }

    static readonly string[] SimulatedViewerNames =
    {
        "HaystackHero", "MintyMochi", "SnowyOwl", "NeedleNinja",
        "CozyFarmer", "PixelPeach", "CloudKitten", "SunnySprout"
    };

    bool TriggerRandomViewerGift()
    {
        int viewer = UnityEngine.Random.Range(0, SimulatedViewerNames.Length);
        string gift = PanelGifts[UnityEngine.Random.Range(0, PanelGifts.Length)].Key;
        string viewerName = SimulatedViewerNames[viewer];
        var payload = new Newtonsoft.Json.Linq.JObject
        {
            ["viewer_id"] = "sim-viewer-" + viewer,
            ["viewer_name"] = viewerName
        };
        if (!Trigger(gift, payload.ToString(Newtonsoft.Json.Formatting.None))) return false;

        Debug.Log($"[RecoveryGiftSimulation] {viewerName} -> {RecoveryGiftCatalog.CommandName(gift)} ({gift})");
        return true;
    }

    internal static bool HasLocalPlayer() => Player() != null;
    static PhysicsPlayerController Player(){var manager=NetworkManager.Singleton;var client=manager?manager.LocalClient:null;var obj=client?.PlayerObject;return obj?obj.GetComponent<PhysicsPlayerController>():null;}
    GameObject giftGrid;
    string giftGridLanguage;
    Button pressedGiftButton;
    readonly List<RaycastResult> giftHits = new List<RaycastResult>();

    int gridClickFrame = -1;
    void LateUpdate()
    {
        if (open && giftGrid) ReadGiftPointer();
        LiveHitchAnalytics.Snapshot(QueuedGiftCount, viewers ? viewers.ActiveActors : 0);
    }

    void ReadGiftPointer()
    {
        var mouse = Mouse.current;
        var events = EventSystem.current;
        // Process a missed release after the UI module has handled this frame.
        if (mouse == null || !events || gridClickFrame == Time.frameCount)
        {
            pressedGiftButton = null;
            return;
        }
        bool down = mouse.leftButton.wasPressedThisFrame;
        bool up = mouse.leftButton.wasReleasedThisFrame;
        if (!down && !up) return;
        var pointer = new PointerEventData(events) { position = mouse.position.ReadValue() };
        giftHits.Clear();
        giftGrid.GetComponent<GraphicRaycaster>().Raycast(pointer, giftHits);
        var target = giftHits.Count == 0 ? null : giftHits[0].gameObject.GetComponentInParent<Button>();
        if (down) pressedGiftButton = target;
        if (up)
        {
            var pressed = pressedGiftButton;
            pressedGiftButton = null;
            if (pressed && pressed == target && pressed.IsInteractable())
                ExecuteEvents.Execute(pressed.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }
    }
    static readonly int[] GiftComboChoices = { 1,10,50,100 };
    static readonly int[] ThreeTierComboChoices = { 1,10,50 };

    static int[] ComboChoices(string name) => name switch
    {
        "BeeSwarm" => BeeComboChoices,
        "HotPotato" or RecoveryRapidSweep.GiftName => ThreeTierComboChoices,
        _ => GiftComboChoices
    };
    static readonly int[] BeeComboChoices = { 1, 10, RecoveryBeeCombo.HiveComboCount };

    void BuildGiftGrid()
    {
        if (giftGrid) { giftGrid.SetActive(false); Destroy(giftGrid); }
        giftGridLanguage = GameLocalization.CurrentCode;
        giftGrid = new GameObject("Gift selection", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        giftGrid.transform.SetParent(transform, false);
        var canvas = giftGrid.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = giftGrid.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280,720);
        scaler.matchWidthOrHeight = .5f;
        var view = FindFirstObjectByType<ProductionCanvasView>();
        var font = view ? view.MainMenuFont : null;

        RectTransform Box(Transform parent, string name, float left, float bottom, float right, float top, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = item.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left,bottom);
            rect.anchorMax = new Vector2(right,top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            item.GetComponent<Image>().color = color;
            return rect;
        }
        TMP_Text Caption(RectTransform box, string text, bool alignLeft = false)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(box, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(12,1);
            label.rectTransform.offsetMax = new Vector2(-12,-1);
            if (font) label.font = font;
            label.text = text;
            label.alignment = alignLeft ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = alignLeft ? 26 : 21;
            label.raycastTarget = false;
            return label;
        }
        Button Click(RectTransform box, UnityEngine.Events.UnityAction action)
        {
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box.GetComponent<Image>();
            button.onClick.AddListener(() => {
                if (!open || gridClickFrame == Time.frameCount) return;
                gridClickFrame = Time.frameCount;
                action();
            });
            return button;
        }

        var shade = Box(giftGrid.transform, "Shade", 0,0,1,1, new Color(0,0,0,.58f));
        var card = Box(shade, "Gifts", .13f,.07f,.87f,.93f, new Color(.13f,.15f,.17f,.99f));
        var header = Box(card, "Heading", .025f,.895f,.52f,.98f, Color.clear);
        string PanelText(string text) => GameLocalizationSupplement.ForDisplay(text, giftGridLanguage);
        var heading = Caption(header, PanelText(GameLocalization.Text("Gifts")), true);
        var likes = Box(card, "AddLikes", .53f,.906f,.80f,.973f, new Color(.19f,.39f,.25f));
        int likesPerDraw = HaystackDirector.Clearing.likesPerDraw;
        Caption(likes, PanelText(GameLocalization.Format("+{0} likes", likesPerDraw)));
        Click(likes, () => {
            var farm = HaystackDirector.ActiveLocalDirector;
            if (farm && farm.FarmTasksActive && !farm.IsVictory && farm.AddEquipmentLikes(likesPerDraw))
                SetOpen(false);
        });
        var close = Box(card, "Close", .82f,.906f,.977f,.973f, new Color(.29f,.32f,.34f));
        Caption(close, "×   F8");
        Click(close, () => SetOpen(false));
#if UNITY_EDITOR || NEEDLE_GIFT_PANEL
        var testPile = HaystackDirector.ActiveLocalDirector;
        if (testPile && testPile.CanSetTestPileHay)
        {
            header.anchorMax = new Vector2(.24f, header.anchorMax.y);
            AddPilePreset(300_000_000, "300M", .245f);
            AddPilePreset(10_000, "10K", .385f);

            void AddPilePreset(int target, string label, float left)
            {
                var button = Box(card, "SetHay_" + target, left,.906f,left+.135f,.973f,
                    new Color(.24f,.29f,.32f));
                Caption(button, label);
                Click(button, () => heading.text = SetPilePreset(testPile, target));
            }
        }
#endif
        float giftWidth = 1f;
        float giftTop = .885f;
        float giftRowStep = .085f;
#if UNITY_EDITOR || NEEDLE_GIFT_PANEL
        var wheelFarm = HaystackDirector.ActiveLocalDirector;
        if (wheelFarm && wheelFarm.FarmTasksActive && !wheelFarm.IsVictory)
        {
            if (RecoverySling.FeatureEnabled)
            {
                var slingButton=Box(card,"PreviewSlingshot",.025f,.815f,.245f,.883f,new Color(.19f,.39f,.25f));
                Caption(slingButton, SlingPreviewLabel());
                Click(slingButton,()=>{if(wheelFarm && wheelFarm==HaystackDirector.ActiveLocalDirector && wheelFarm.PreviewSling())SetOpen(false);});
            }
            AddWheelGift("Train", 2, .25f);
            AddWheelGift("Bomb", 4, .495f);
            AddWheelGift("Giant hay bale", 5, .74f);
            giftTop = .803f;
            giftRowStep = .077f;

            void AddWheelGift(string name, int prize, float left)
            {
                var button = Box(card, "WheelGift_" + name, left,.815f,left+.237f,.883f,
                    new Color(.19f,.39f,.25f));
                Caption(button, PanelText(GameLocalization.Text(name)));
                Click(button, () =>
                {
                    if (wheelFarm && wheelFarm == HaystackDirector.ActiveLocalDirector &&
                        wheelFarm.TryPreviewWheelPrize(prize))
                        SetOpen(false);
                });
            }
        }
#endif
#if UNITY_EDITOR
        var weaponFarm = HaystackDirector.ActiveLocalDirector;
        if (weaponFarm && weaponFarm.IsServer && !weaponFarm.IsVictory)
        {
            float top = giftTop;
            Caption(Box(card, "TestWeaponHeading", .025f, top-.063f, .135f, top, Color.clear), "试武器", true);
            for (int i = 0; i < EquipmentFieldTrial.Names.Length; i++)
            {
                int slot = i;
                float left = .14f + i * .14f;
                var button = Box(card, "TestWeapon_" + i, left, top-.063f, left+.135f, top, new Color(.19f,.39f,.25f));
                Caption(button, EquipmentFieldTrial.Names[i]);
                Click(button, () => { EquipmentFieldTrial.SelectFromGiftPanel(slot); SetOpen(false); });
            }
            giftTop -= .073f;
            giftRowStep *= .90f;
        }
        var equipmentFarm = HaystackDirector.ActiveLocalDirector;
        if (equipmentFarm && equipmentFarm.FarmTasksActive)
        {
            giftWidth = .72f;
            var equipment = Box(card, "Equipment", .729f,.047f,.977f,giftTop, new Color(.18f,.21f,.23f));
            if (equipmentFarm.CanUseFixedFarmGiftPreview)
            {
                var automation = Box(equipment, "AutomationUnlock", .04f,.88f,.96f,.99f, new Color(.19f,.39f,.25f));
                Caption(automation, equipmentFarm.FixedFarmGiftPreviewLabel(giftGridLanguage));
                Click(automation, () => {
                    if (equipmentFarm == HaystackDirector.ActiveLocalDirector &&
                        equipmentFarm.TryUnlockNextFixedFarmPreview())
                        SetOpen(false);
                }).interactable = equipmentFarm.CanUnlockNextFixedFarmPreview;
            }
            else
            {
                Caption(Box(equipment, "Equipment heading", .04f,.88f,.96f,.99f, Color.clear),
                    PanelText(GameLocalization.Text("Equipment")), true);
            }
            var buttons = new Button[equipmentFarm.PreviewEquipmentChoiceCount];
            var normal = new Color(.24f,.29f,.32f);
            var selected = new Color(.19f,.42f,.28f);
            for (int i = 0; i < buttons.Length; i++)
            {
                int choice = (i + 1) % buttons.Length;
                float step = .84f / buttons.Length;
                float top = .87f - i * step;
                var row = Box(equipment, "EquipmentButton_" + choice, .06f,top-step+.013f,.94f,top, normal);
                Caption(row, equipmentFarm.PreviewEquipmentName(choice, giftGridLanguage));
                buttons[choice] = Click(row, () => {
                    if (!equipmentFarm || equipmentFarm != HaystackDirector.ActiveLocalDirector) return;
                    equipmentFarm.SelectPreviewEquipment(choice);
                    RefreshEquipment();
                });
            }

            void RefreshEquipment()
            {
                foreach (var button in buttons)
                    button.interactable = equipmentFarm.CanPickPreviewEquipment;
                for (int i = 0; i < buttons.Length; i++)
                    buttons[i].targetGraphic.color = i == equipmentFarm.PreviewEquipmentChoice ? selected : normal;
            }
            RefreshEquipment();
        }
#endif
        for (int i = 0; i < PanelGifts.Length; i++)
        {
            var gift = PanelGifts[i];
            float left = .025f + (i % 2) * .480f * giftWidth;
            float top = giftTop - i / 2 * giftRowStep;
            var row = Box(card, "GiftButton_" + gift.Key, left, top - .073f, left + .470f * giftWidth, top, new Color(.24f,.29f,.32f));
            string name = RecoveryGiftCatalog.LocalizedName(gift.Key) ?? gift.Key;
            var price = gift.Label.Substring(gift.Label.IndexOf(" · ", StringComparison.Ordinal));
            if (gift.Key is "StrawSahur" or "HotPotato" or "BeeSwarm" or RecoveryRapidSweep.GiftName)
            {
                row.name = "GiftRow_" + gift.Key;
                Caption(Box(row,"Gift name",0,0,.46f,1,Color.clear),
                    GameLocalizationSupplement.ForDisplay(name,giftGridLanguage),true);
                var comboChoices = ComboChoices(gift.Key);
                for (int j = 0; j < comboChoices.Length; j++)
                {
                    int copies = comboChoices[j];
                    float x = .46f + j*.132f;
                    var choice = Box(row,copies == 1 ? $"GiftButton_{gift.Key}" : gift.Key == "StrawSahur" ? $"SahurComboButton_{copies}" : $"{gift.Key}ComboButton_{copies}",
                        x,.13f,x+.120f,.87f,new Color(.18f,.39f,.30f));
                    var caption = Caption(choice,$"×{copies}");
                    caption.rectTransform.offsetMin = new Vector2(2,1);
                    caption.rectTransform.offsetMax = new Vector2(-2,-1);
                    Click(choice,() =>
                    {
                        if (!QueueCopies(gift.Key,body,copies)) heading.text = status;
                    });
                }
                continue;
            }
            if (gift.Key == RecoveryHayCourier.GiftName)
            {
                var title = Box(row, "CourierTitle", 0f, 0f, .48f, 1f, Color.clear);
                Caption(title, GameLocalizationSupplement.ForDisplay(name, giftGridLanguage));
                for (int index = 0; index < CourierPreviewCounts.Length; index++)
                {
                    int count = CourierPreviewCounts[index];
                    float offset = .48f + index * .1275f;
                    var choice = Box(row, "CourierCombo" + count, offset, .12f, offset + .121f, .88f, new Color(.18f,.39f,.30f));
                    var caption = Caption(choice, $"×{count}");
                    caption.rectTransform.offsetMin = Vector2.one;
                    caption.rectTransform.offsetMax = -Vector2.one;
                    caption.fontSizeMin = 10f;
                    Click(choice, () => { if (!PreviewCourierCombo(count)) heading.text = status; });
                }
                continue;
            }
            Caption(row, GameLocalizationSupplement.ForDisplay(name + price, giftGridLanguage));
            Click(row, () => {
                if (!Trigger(gift.Key)) heading.text = status;
            });
        }
    }
    static string SlingPreviewLabel()=>SlingArt.L(0);
    void SetOpen(bool value)
    {
        if (!PanelAvailable) return;
        if (value != open) LiveHitchAnalytics.Mark(value ? "gift_panel_open" : "gift_panel_close", "host");
        var pause = LocalPauseSettingsService.Instance;
        if (value && Player() && pause != null && pause.IsPauseMenuOpen)
            pause.SetPauseMenuOpen(false);
        if (PanelAvailable && RecoveryIsolation.PlayerRelease)
        {
#if UNITY_EDITOR
            if (value) BuildGiftGrid();
#else
            if (value && (!giftGrid || giftGridLanguage != GameLocalization.CurrentCode)) BuildGiftGrid();
#endif
            if (giftGrid) giftGrid.SetActive(value);
            pressedGiftButton = null;
            var countHud = GetComponent<RecoveryHayCountHud>();
            if (countHud) countHud.enabled = !value;
        }
        open=value;
        editingSender=false;
        bool menuInput=value || (pause != null && pause.IsPauseMenuOpen);
        Player()?.SetMenuInputMode(menuInput);
        Cursor.lockState=menuInput?CursorLockMode.None:CursorLockMode.Locked;
        Cursor.visible=menuInput;
    }
    private static readonly int[] CourierPreviewCounts = { 1, 10, 50, 100 };

    private bool PreviewCourierCombo(int count) => QueueCopies(RecoveryHayCourier.GiftName, body, count);

    void QueueGift(string name) { GUI.FocusControl(null);editingSender=false;Trigger(name); }
    public bool Trigger(string name)
    {
        if(name!="HayRain")return Trigger(name,body);
        try {var json=Newtonsoft.Json.Linq.JObject.Parse(body);if((string)json["amount"]=="1000")json["amount"]="50000";return Trigger(name,json.ToString(Newtonsoft.Json.Formatting.None));}
        catch {status="Invalid gift JSON";return false;}
    }
    public static string OriginalGift {get;private set;}
    public static RecoveryViewerGifts.Sender OriginalSender {get;private set;}
    string RunBlackHole(string payload)
    {
        const BindingFlags methods = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var type = mod.GetType();
        var parse = type.GetMethod("ParseHayAmount", methods);
        var enqueue = type.GetMethod("EnqueueHay", methods);
        long requested = (long)parse.Invoke(null, new object[] { payload, 0L });
        long clearAmount = requested == 0 ? 5000L : Math.Max(1L, requested / 3);
        var style = Enum.Parse(enqueue.GetParameters()[0].ParameterType, "a");
        return (string)enqueue.Invoke(mod, new object[] { style, clearAmount });
    }

    string RunOriginal(string name,string payload,Func<string,string> handler)
    {
        Newtonsoft.Json.Linq.JObject json;
        try { json=Newtonsoft.Json.Linq.JObject.Parse(string.IsNullOrWhiteSpace(payload)?"{}":payload); }
        catch(Newtonsoft.Json.JsonException) { json=new Newtonsoft.Json.Linq.JObject(); }
        var parsedSender=RecoveryViewerGifts.Sender.Parse(json);
        var owner = currentGift;
        if (name is "HotPotato" or "BeeSwarm") owner = simultaneous.Find(gift => gift.Name == name && !gift.Actor && gift.AwaitingActor && gift.Sender.Event == parsedSender.Event);
        var sender = owner != null && owner.Name == name && owner.Sender.Event == parsedSender.Event ? owner.Sender : parsedSender;
        OriginalGift=name;
        OriginalSender=sender;
        viewers.RememberFilmSender(name,sender);
        try
        {
            bool tracksHay=name is "BlackHole" or "WhiteHole" or "HayRain";
            var queue=tracksHay ? NativeHayQueue() : null;
            var previous=tracksHay ? NativeHayTarget(name,queue) : null;
            long previousGoal=NativeHayGoal(previous);
            if(name=="HayRain")
            {
                activeRain = RecoveryHayWaterfall.Play(payload);
                sender.Model = activeRain ? activeRain.transform : null;
            }
            if (name == "ReleaseJail" && RecoveryLicensedCage.Remaining > 0 && RecoveryLicensedCage.AdAvailable)
                return "The door opens when the jail timer finishes.";
            string result = name == "Yeet" ? RecoveryYeetCannon.Queue() : name == "BlackHole" ? RunBlackHole(payload) : handler(payload);
            if(owner != null && owner.Name == name) owner.Started = !(name is "HotPotato" or "BeeSwarm") || owner.Actor;
            if(tracksHay)
            {
                var target=NativeHayTarget(name,queue);
                long start=ReferenceEquals(previous,target) ? previousGoal : 0;
                long end=NativeHayGoal(target);
                if(target!=null)StartCoroutine(BindNativeHay(name,sender,queue,target,start,end));
            }
            RecoveryWorkerGrounding.Refresh(mod);
            RecoveryLicensedCage.Refresh(mod);
            viewers.Present(name,sender,RecoveryViewerGifts.AttributionSeconds(name),sender.Model);
            return result;
        }
        catch when(name=="HayRain" && sender.Model)
        {
            viewers.Present(name,sender,10,sender.Model);
            throw;
        }
        finally { OriginalSender=null; OriginalGift=null; }
    }
    const BindingFlags NativeFields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    IList NativeHayQueue()
    {
        var field=Array.Find(mod.GetType().GetFields(NativeFields),f=>f.FieldType.IsGenericType &&
            typeof(IList).IsAssignableFrom(f.FieldType) && f.FieldType.GetGenericArguments()[0].Name=="X");
        return field?.GetValue(mod) as IList;
    }
    object NativeHayTarget(string name,IList pending)
    {
        if(pending!=null && pending.Count>0)return pending[pending.Count-1];
        return NativeHaySlot(name)?.GetValue(mod);
    }
    FieldInfo NativeHaySlot(string name)
    {
        var type=name=="BlackHole"?"c":"D";
        return Array.Find(mod.GetType().GetFields(NativeFields),f=>f.FieldType.Name==type);
    }
    static FieldInfo NativeLong(object job,string name)=>job==null?null:
        Array.Find(job.GetType().GetFields(NativeFields),f=>f.Name==name && f.FieldType==typeof(long));
    static long NativeHayGoal(object job)=>(long?)NativeLong(job,"A")?.GetValue(job) ?? 0;
    IEnumerator RunRapidSweep(PhysicsPlayerController player, HaystackDirector pile, GiftRequest request)
    {
        var sender = request.Sender;
        bool applied = false;
        rapidPlaying = true;
        int generation = pile.GiftPileGeneration;
        try
        {
            const float graceSeconds = 5f;
            sender.RapidDeadline = Time.time + graceSeconds;

            while (player && player.ViewCamera && pile && pile == HaystackDirector.ActiveLocalDirector &&
                pile.GiftPileGeneration == generation && !pile.IsPileResetting && !pile.IsVictory)
            {
                if (player.IsRagdollActive || player.IsOnRescueRope) { yield return null; continue; }
                if (pile.FarmTasksActive && !pile.TryRapidSweepContact(player.ViewCamera.ViewportPointToRay(new Vector3(.5f,.5f)),out _))
                {
                    Vector3 from = player.transform.position;
                    Vector3 inward = Vector3.ProjectOnPlane(pile.DomeCenterWorld - from,Vector3.up).normalized;
                    float remaining = Vector3.ProjectOnPlane(pile.DomeCenterWorld - from,Vector3.up).magnitude - pile.DomeRadius * .93f;
                    if (remaining > .18f)
                    {
                        Vector3 next = from + inward * Mathf.Min(remaining, Mathf.Max(20f,remaining*3f)*Time.deltaTime);
                        if (TerrainSandService.TryGetTerrainHeight(next,out float ground)) next.y = ground + .12f;
                        player.ServerCommandTeleport(next, Mathf.Atan2(inward.x,inward.z)*Mathf.Rad2Deg);
                        yield return null;
                        continue;
                    }
                }
                if (pile.FarmTasksActive || pile.TryRapidSweepContact(player.ViewCamera.ViewportPointToRay(new Vector3(.5f, .5f)), out _))
                {
                    sender.RapidDeadline = 0f;
                    var sweep = player.GetComponent<RecoveryRapidSweep>() ?? player.gameObject.AddComponent<RecoveryRapidSweep>();
                    sweep.GiftSender = sender;
                    sweep.Begin(player, pile, request.Remaining);
                    applied = true;
                    viewers.Present(RecoveryRapidSweep.GiftName, sender, sweep.ActiveDuration, null, sweep.ComboTier > 0 ? $"Rapid Sweep ×{request.Remaining}" : null);
                    while (sweep && sweep.Playing && pile && pile.GiftPileGeneration == generation) yield return null;
                    yield break;
                }
                if (Time.time >= sender.RapidDeadline) yield break;
                yield return null;
            }
        }
        finally
        {
            sender.RapidDeadline = 0f;
            viewers.Dismiss(RecoveryRapidSweep.GiftName, sender);
            rapidPlaying = false;
            if (!applied) RetryUnstarted(request);
        }
    }

    IEnumerator BindNativeHay(string name,RecoveryViewerGifts.Sender sender,IList pending,object job,long start,long end)
    {
        if(pending!=null && pending.Contains(job))
        {
            sender.Waiting=true;
            var pile=HaystackDirector.ActiveLocalDirector;
            while(pile && pile==HaystackDirector.ActiveLocalDirector && pending.Contains(job))yield return null;
            sender.Waiting=false;
            if(!pile || pile!=HaystackDirector.ActiveLocalDirector)yield break;
            job=NativeHayTarget(name,null);
        }
        var done=NativeLong(job,"a");
        if(done==null)yield break;
        var field=Array.Find(job.GetType().GetFields(NativeFields),f=>f.FieldType.Name=="I");
        var show=field?.GetValue(job);
        string expected=name=="BlackHole"?"j":name=="WhiteHole"?"m":"N";
        if(show?.GetType().Name!=expected)yield break;
        if(name!="HayRain")sender.Model=RecoveryHoleSphere.AnchorFor(show);
        sender.JobProgress=()=>Math.Max(0,Math.Min(end,(long)done.GetValue(job))-start);
        if (end > start && sender.CountsForLeaderboard)
        {
            // A cancelled job may never reach its goal. Read its last delta before retiring it.
            var slot = NativeHaySlot(name);
            sender.TrackLeaderboardMeasurement(name != "BlackHole", sender.JobProgress, end - start,
                () => mod != null && ReferenceEquals(slot?.GetValue(mod), job));
        }
    }
    Func<string,string> externalAirdrop;
    string QueueExternalGift(string name,string payload)
    {
        if (!Trigger(name, payload)) throw new InvalidOperationException(status);
        return status;
    }

    internal Task<string> TestExternalAirdrop(string payload)
    {
        var route = externalAirdrop;
        return Task.Run(() => route(payload));
    }
    public bool Trigger(string name,string payload) => QueueCopies(name,payload,1);
    internal bool QueueCopies(string name,string payload,int copies,bool audienceReward=false,bool liveGift=false,
        string liveBatchId=null,int liveBatchTotal=0)
    {
        
        if (string.Equals(name,"HayEngraving",StringComparison.OrdinalIgnoreCase)) name="HayEngraving";
        if (Array.IndexOf(Names, name) < 0) { status = "Unknown or retired gift: " + name; return false; }
        if (name == "TralaleroTralala") name = "PigParade";
        Func<string,string> handler=null;
        if(name!="HayEngraving" && name!="StrawSahur" && name!=RecoveryStrawAscension.GiftName && name!=RecoveryMeteorLasso.GiftName && name!="ResetGameNow"&&name!="ShrinkStreamer"&&name!="HaystackDrop"&&name!=RecoveryRapidSweep.GiftName&&name!=RecoveryHayCourier.GiftName&&name!=RecoveryStreamerClones.GiftName&&name!=RecoveryHayVacuum.GiftName&&name!=RecoveryHayBlower.GiftName&&name!=RecoveryHarvestGift.GiftName&&!RecoveryViewerGifts.IsEntity(name)&&(mod==null||!routes.TryGetValue(name,out handler)))
        {status="Gift route unavailable: "+name;return false;}
        var activePile = HaystackDirector.ActiveLocalDirector;
        if (!activePile || !activePile.IsServer || activePile.IsVictory)
        {
            status = "Gift requires an active host pile";
            return false;
        }
        if (copies < 1)
        {
            status = "Invalid gift count";
            return false;
        }
        try
        {
            var json=Newtonsoft.Json.Linq.JObject.Parse(payload);
            var sender=RecoveryViewerGifts.Sender.Parse(json);
            sender.CountsForLeaderboard = liveGift && !audienceReward && !string.IsNullOrEmpty(sender.Event);
            if(viewers==null||!viewers.Accept(sender)){status="Duplicate gift event";return false;}
            if (copies > 1)
            {
                json["count"] = 1;
                payload = json.ToString(Newtonsoft.Json.Formatting.None);
            }
            float now = Time.time;
            int unitPrice = RecoveryAudienceEvents.UnitPrice(name); if(!audienceReward)activePile.SamuraiGift(name,copies);
            long totalPrice = (long)unitPrice * Math.Max(copies, liveBatchTotal);
            if (liveBatchTotal > copies) PromoteLiveBatch(liveBatchId, activePile, totalPrice);
            bool collectsCombo = (name == "StrawSahur" || name == "HotPotato" || name == "BeeSwarm" || name == RecoveryHayCourier.GiftName || name == RecoveryRapidSweep.GiftName) && liveGift && !audienceReward &&
                !string.IsNullOrWhiteSpace(sender.Id);
            if (collectsCombo)
            {
                LinkedListNode<GiftRequest> comboNode = null;
                for (var node = giftQueue.First; node != null; node = node.Next)
                {
                    var gift = node.Value;
                    if (gift.Name == name && gift.ComboClosesAt > now && gift.BelongsTo(activePile) &&
                        gift.Sender.Id == sender.Id && copies <= int.MaxValue - gift.Remaining &&
                        (comboNode == null || gift.Arrival > comboNode.Value.Arrival))
                        comboNode = node;
                }
                if (comboNode != null)
                {
                    var openCombo = comboNode.Value;
                    RemovePending(comboNode);
                    openCombo.Remaining += copies;
                    openCombo.Priority = Math.Max(openCombo.Priority, Math.Max(totalPrice, (long)unitPrice * openCombo.Remaining));
                    openCombo.ComboClosesAt = now + 1.5f;
                    InsertPending(openCombo);
                    queuedCopies += copies;
                    status = "Queued: " + name + " (" + QueuedGiftCount + ")";
                    LiveHitchAnalytics.Mark("gift_queued", liveGift || audienceReward ? "viewer" : "host", name, copies);
                    return true;
                }
            }
            InsertPending(new GiftRequest{ComboClosesAt=collectsCombo ? now + 1.5f : 0f, Priority=audienceReward ? -1L : totalPrice, QueuedAt=now, LiveBatchId=liveBatchId, Arrival=nextArrival++, Name=name, Payload=payload, Remaining=copies,
                Handler=handler, Sender=sender, Pile=activePile, PileGeneration=activePile.GiftPileGeneration});
            queuedCopies += copies;
        }
        catch {status="Invalid gift JSON";return false;}
        status="Queued: "+name+" ("+QueuedGiftCount+")";
        LiveHitchAnalytics.Mark("gift_queued", liveGift || audienceReward ? "viewer" : "host", name, copies);
        return true;
    }
    static bool IsCommentCourier(GiftRequest request) =>
        request.Name == RecoveryHayCourier.GiftName &&
        request.Sender.Event?.StartsWith("audience-comment:", StringComparison.Ordinal) == true;

    bool preparingKatanaGift;
    static bool InterruptsKatana(GiftRequest g) => g != null && g.Name != RecoveryHayCourier.GiftName && g.Name != "HotPotato" && g.Name != RecoveryHayBlower.GiftName;
    bool KatanaBlockingEffect => simultaneous.Exists(InterruptsKatana) || (InterruptsKatana(currentGift) && ExclusiveGiftPlaying) || InterruptsKatana(awaitingGameplay) || InterruptsKatana(fallingDrop);
    void StartNextGift()
    {
        if (approachingWorkPile) return;
        if (LocalPauseSettingsService.Instance?.IsPauseMenuOpen == true) return;
        var pile = HaystackDirector.ActiveLocalDirector;
        for (int i = simultaneous.Count - 1; i >= 0; i--)
        {
            var gift = simultaneous[i];
            if (gift.AwaitingActor && gift.BindDeadline > 0 && Time.time >= gift.BindDeadline)
            {
                Debug.LogError($"[NativeGift] receipt without spawn {gift.Name} event={gift.Sender.Event}");
                simultaneous.RemoveAt(i);
                continue;
            }
            if (!pendingStrikes.ContainsKey(gift) && (!gift.BelongsTo(pile) || (!gift.AwaitingActor && !gift.ActiveActor))) simultaneous.RemoveAt(i);
        }
        if (pendingStrikes.Count > 0) foreach (var pendingSahur in simultaneous.FindAll(gift => pendingStrikes.TryGetValue(gift, out var strike) && (!strike || !strike.CanHit)))
        {
            simultaneous.Remove(pendingSahur);
            var interrupted = pendingStrikes[pendingSahur];
            if (interrupted) Destroy(interrupted.gameObject);
            InsertPending(pendingSahur);
            queuedCopies += pendingSahur.Remaining;
            pendingStrikes.Remove(pendingSahur);
        }
        if (fallingDrop != null)
        {
            if (haystackDrop && pile && !CampaignVanHub.ResettingGiftWorld && !pile.IsVictory && !pile.IsPileResetting && fallingDrop.BelongsTo(pile)) return;
            if (haystackDrop) haystackDrop.DismissOverlay();
            InsertPending(fallingDrop);
            queuedCopies++;
            fallingDrop = null;
        }
        if (awaitingGameplay != null)
        {
            // A seed reset on the same farm can finish behind the film. The original
            // request owns the screen until its handoff; a lost scene must be retried.
            if (pile && !pile.IsVictory && awaitingGameplay.Pile == pile && effectRoot) return;
            InsertPending(awaitingGameplay);
            queuedCopies++;
            awaitingGameplay = null;
            currentGift = null;
            effectRoot = null;
        }
        if (!pile || !pile.IsServer || pile.IsVictory || CampaignVanHub.ResettingGiftWorld || giftQueue.Count == 0 ||
            pile.PrizePlaying || pile.IsPileResetting || ProductionCanvasHud.CoveringFarm) return;
        if (Time.time < nextGiftStart) return;
        var player=Player();
        if (!player || !player.ViewCamera || player.IsOnRescueRope) return;
        bool exclusivePlaying = ExclusiveGiftPlaying;
        bool canJoinYeet = currentGift?.Name == "Yeet" && currentGift.BelongsTo(pile) &&
            RecoveryYeetCannon.IsFlying(player);
        if (exclusivePlaying && !canJoinYeet) return;
        UpdateSmallGiftPace();
        if (RecoveryBeeCombo.Playing || RecoveryHotPotatoCombo.Flying) { nextGiftStart = Time.time + .1f; return; }
        var readyNode=giftQueue.First;
        while (readyNode != null)
        {
            var candidate = readyNode.Value;
            bool ready = Mathf.Max(candidate.RetryAt, candidate.ComboClosesAt) <= Time.time;
            if (candidate.Name == "HotPotato" && candidate.Remaining >= 50 && simultaneous.Exists(gift => gift.Name == "HotPotato" && gift.Remaining >= 50)) ready = false;
            if (ready && ActiveLimit(candidate.Name) == 0 && !CanStartExclusive(candidate.Name) &&
                !exclusivePlaying && !player.IsRagdollActive)
            {
                nextGiftStart = Time.time + .1f;
                return;
            }
            bool joinsYeetFlight = candidate.Name == "Yeet" && canJoinYeet;
            bool sahurComboBusy = candidate.Name == "StrawSahur" && simultaneous.Any(
                gift => gift.Name == candidate.Name && (gift.Remaining > 1 || candidate.Remaining >= 10));
            if (ready && !sahurComboBusy && CanStartType(candidate.Name) &&
                (candidate.Name != "BeeSwarm" || !RecoveryYeetCannon.IsFlying(player)) &&
                (joinsYeetFlight || !exclusivePlaying &&
                    (!player.IsRagdollActive || (candidate.Name == RecoveryHayBlower.GiftName && RecoveryHayBlower.CameraTarget))) &&
                (!IsCommentCourier(candidate) || Time.time >= nextCommentCourierAttempt)) break;
            readyNode = readyNode.Next;
        }
        if (readyNode == null) { nextGiftStart = Time.time + .1f; return; }
        var request = readyNode.Value;
        float interval = fastSmallGifts && IsSmallParallelGift(request) ? BusyGiftStartInterval : GiftStartInterval;
        if (Time.time < lastGiftStart + interval) return;
        // Let the character finish a visual update as the mole before dispatch.
        if (InterruptsKatana(request)) {
            if (pile.PauseKatanaForGift()) {
                if (request.Name is "HayRain" or "Airstrike" or "HayEngraving" or "Jail" or "MeteorLasso" or "StrawAscension" or "PigParade" or "Tornado") pile.BeginMoleReveal();
                preparingKatanaGift = true;
                return;
            }
            if (pile.WaitingForMoleReveal) { preparingKatanaGift = true; return; }
        }
        int groupSize = 1;
        if (request.Name == "Yeet")
            groupSize = request.Remaining;
        else if (request.Name == RecoveryRapidSweep.GiftName && request.Remaining >= 10)
            groupSize = Math.Min(request.Remaining, 50);
        else if (request.Name == RecoveryHayCourier.GiftName && request.Priority >= 0 && request.Remaining >= 10)
            groupSize = request.Remaining;
        else if (request.Name == "BeeSwarm")
            groupSize = request.Remaining >= RecoveryBeeCombo.HiveComboCount ? RecoveryBeeCombo.HiveComboCount : request.Remaining >= 10 ? 10 : 1;
        else if (request.Name == "HotPotato") groupSize = RecoveryHotPotatoCombo.Tier(Math.Min(request.Remaining, 50));
        else if (request.Name == "StrawSahur")
        {
            if (request.Remaining >= 100) groupSize = 100;
            else if (request.Remaining >= 50) groupSize = 50;
            else if (request.Remaining >= 10) groupSize = 10;
        }
        // Keep the full batch's priority when dispatching its individual effects.
        if (request.Remaining > groupSize)
        {
            if (IsSmallParallelGift(request)) queuedSmallCopies -= groupSize;
            request = request.TakeCopies(groupSize);
        }
        else RemovePending(readyNode);
        request.Started=false;
        request.Pile = pile;
        request.PileGeneration = pile.GiftPileGeneration;
        request.Sender.BindLeaderboard(pile, viewers);
        viewers.RememberFilmSender(request.Name,request.Sender);
        queuedCopies -= request.Remaining;
        LiveHitchAnalytics.Mark("gift_dispatch", "game", request.Name, request.Remaining);
        LiveHitchAnalytics.Snapshot(QueuedGiftCount, viewers ? viewers.ActiveActors : 0);
        lastGiftStart = Time.time;
        nextGiftStart = lastGiftStart + BusyGiftStartInterval;
        if (fastSmallGifts && IsSmallParallelGift(request)) UpdateSmallGiftPace();
        if (ActiveLimit(request.Name) > 0)
        {
            currentGift = null;
            request.Actor = null;
            request.AwaitingActor = false;
        request.BindDeadline = 0;
            simultaneous.Add(request);
        }
        else currentGift = request;
        effectRoot=null;
        Debug.Log($"[GiftQueue] Starting {request.Name} at {Time.time} priority={request.Priority} copies={request.Remaining} waitMs={(Time.time - request.QueuedAt) * 1000f:F0}");
        if (request.Name == "BeeSwarm" && request.Remaining >= 10)
        {
            var combo = new GameObject("Bee Swarm combo").AddComponent<RecoveryBeeCombo>();
            request.Actor = combo.transform;
            request.Started = true;
            viewers.Present(request.Name, request.Sender, 8f, player.transform, comboCount: request.Remaining);
            combo.Begin(pile, player, request.Sender, request.Remaining);
        }
        else if (request.Name == "HotPotato" && request.Remaining >= 10)
        {
            var combo = new GameObject("Hot Potato combo").AddComponent<RecoveryHotPotatoCombo>();
            request.Actor = combo.transform;
            request.Started = true;
            float duration = request.Remaining == 50 ? RecoveryHotPotatoCombo.PursuitDuration : 6f;
            viewers.Present(request.Name, request.Sender, duration, combo.transform, comboCount: request.Remaining);
            combo.Begin(pile, player, request.Sender, request.Remaining);
        }
        else if (request.Name is RecoveryHayVacuum.GiftName or RecoveryHarvestGift.GiftName or "HayRover") StartCoroutine(ApproachWorkPile(player, request));
        else if(request.Name==RecoveryRapidSweep.GiftName) StartCoroutine(RunRapidSweep(player,pile,request));
        else if(request.Name=="HayRain"){
            var intro=new GameObject("Hay Rain cinematic").AddComponent<HayRainIntro>();
            effectRoot=intro.transform;
            awaitingGameplay = request;
            intro.Begin(pile, request.Payload, () => pile && pile == HaystackDirector.ActiveLocalDirector && !pile.IsVictory &&
                !CampaignVanHub.ResettingGiftWorld && !pile.IsPileResetting && Player() && Player().ViewCamera, ()=>{
                if(awaitingGameplay != request || !intro || effectRoot != intro.transform) return;
                request.PileGeneration = pile.GiftPileGeneration;
                awaitingGameplay = null;
                TryDispatchGift(request,Player());
            });
        }
        else TryDispatchGift(request,player);
    }

    void RetryUnstarted(GiftRequest request)
    {
        simultaneous.Remove(request);
        request.AwaitingActor = false;
        request.BindDeadline = 0;
        request.RetryAt=Time.time+1f;
        Debug.Log("[GiftQueue] Retrying "+request.Name+" event="+request.Sender.Event);
        InsertPending(request);
        queuedCopies += request.Remaining;
    }

    void TryDispatchGift(GiftRequest request, PhysicsPlayerController player)
    {
        try
        {
            DispatchGift(request, player);
        }
        catch (Exception error)
        {
            if (!request.Started && !pendingStrikes.ContainsKey(request) && fallingDrop!=request) RetryUnstarted(request);
            status = "Gift dispatch error: " + request.Name;
            Debug.LogException(Unwrap(error));
        }
    }

    static readonly bool eagerCloneTest = Array.IndexOf(Environment.GetCommandLineArgs(), "-streamer-clones-test") >= 0;

    bool approachingWorkPile;

    IEnumerator ApproachWorkPile(PhysicsPlayerController player, GiftRequest request)
    {
        approachingWorkPile = true;
        bool arrived = false;
        try
        {
            yield return MoveToWorkPile(player, request.Pile,
                () => request.BelongsTo(HaystackDirector.ActiveLocalDirector), () => arrived = true);
        }
        finally { approachingWorkPile = false; }
        if (arrived) TryDispatchGift(request, player);
        else RetryUnstarted(request);
    }

    internal static IEnumerator MoveToWorkPile(PhysicsPlayerController player, HaystackDirector pile,
        Func<bool> active, Action onArrival, bool targetRemainingHay = false)
    {
        if (!player || !pile || !active()) yield break;
        bool moved = false;
        bool arrived = false;
        try
        {
            if (!pile.TryGetNearestHayPileServer(player.transform.position, out var center, out var radius))
            {
                center = pile.DomeCenterWorld;
                radius = pile.DomeRadius;
            }
            float stoppingDistance = radius * .93f;
            if (targetRemainingHay && pile.PhysicsHay is {} heap)
            {
                Vector3 feet = player.transform.position;
                float best = float.PositiveInfinity;
                for (int z = 0; z < heap.Width; z += 2)
                    for (int x = 0; x < heap.Width; x += 2)
                    {
                        Vector3 point = heap.Origin + new Vector3((x + .5f) * HayHeightfield.CellSize, 0f, (z + .5f) * HayHeightfield.CellSize);
                        float dx = point.x - feet.x, dz = point.z - feet.z;
                        float d2 = dx * dx + dz * dz;
                        if (d2 >= best || heap.HayDepth(point) <= .05f) continue;
                        best = d2;
                        center = point;
                    }
                if (!float.IsPositiveInfinity(best)) stoppingDistance = .9f;
            }
            var tick = new WaitForFixedUpdate();
            float elapsed = 0f;
            while (player && player.ViewCamera && active()
                && pile && !pile.IsVictory && !pile.IsPileResetting && !player.IsRagdollActive && !player.IsOnRescueRope)
            {
                Vector3 inward = Vector3.ProjectOnPlane(center - player.transform.position, Vector3.up);
                float remaining = inward.magnitude - stoppingDistance;
                if (remaining <= .2f) { arrived = true; break; }
                if (elapsed >= 6f) break;
                float speed = Mathf.Min(remaining / Time.fixedDeltaTime, Mathf.Clamp(remaining * 3f, 8f, 45f));
                var velocity = inward.normalized * speed;
                velocity.y = player.ServerObservedVelocity.y;
                player.FaceAscensionPortrait(inward);
                player.ServerCommandVelocity(velocity);
                moved = true;
                yield return tick;
                elapsed += Time.fixedDeltaTime;
            }
        }
        finally
        {
            if (moved && player && !player.IsRagdollActive && !player.IsOnRescueRope)
                player.ServerCommandVelocity(Vector3.up * player.ServerObservedVelocity.y);
        }
        if (arrived) onArrival?.Invoke();
    }

    void DispatchGift(GiftRequest request, PhysicsPlayerController player)
    {

        if (request.Name == "Yeet")
        {
            status = RecoveryYeetCannon.QueueBatch(request.Sender, request.Remaining);
            request.Started = true;
            viewers.Present(request.Name, request.Sender, RecoveryViewerGifts.AttributionSeconds(request.Name), null);
            return;
        }
        if (request.Name == "Tornado")
        {
            var director = FindObjectsByType<TornadoDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(d => d.gameObject.scene == request.Pile.gameObject.scene);
            if (!director || !director.LaunchStreamerTornadoServer())
            {
                RetryUnstarted(request);
                return;
            }
            var storm = TornadoAgent.ActiveServerTornado;
            var json = Newtonsoft.Json.Linq.JObject.Parse(request.Payload);
            int duration = int.TryParse((string)json["seconds"], out int requested) ? Mathf.Clamp(requested, 1, 120) : 45;
            storm.TrackGiftPlayer(duration);
            storm.gameObject.AddComponent<StormFlash>();
            request.Started = true;
            request.Sender.Model = storm.transform;
            viewers.Present(request.Name, request.Sender, duration, storm.transform);
            return;
        }
        if (request.Name == "HayEngraving")
        {
            RecoveryHayEngraving.Enqueue(request.Sender.Name,viewers,request.Sender,()=>RetryUnstarted(request));
            return;
        }
        if (request.Name == RecoveryStrawAscension.GiftName)
        {
            ascension.Enqueue(viewers, request.Sender, request.Pile, player,()=>RetryUnstarted(request));
            return;
        }
        if (request.Name == RecoveryMeteorLasso.GiftName)
        {
            var pile = HaystackDirector.ActiveLocalDirector;
            if (!pile.IsServer || pile.IsVictory || pile.IsPileResetting || !player.ViewCamera)
            { RetryUnstarted(request); return; }
            var shot = player.gameObject.AddComponent<RecoveryMeteorLasso>();
            shot.GiftSender=request.Sender;
            RecoveryGiftSound.Play("meteor-air", player.transform.position, volume: .68f);
            shot.Begin(player, pile);
            request.Started=true;
            viewers.Present(request.Name, request.Sender, RecoveryMeteorLasso.Duration, shot.Meteor);
            status = "Playing: Starship";
            return;
        }
        if (request.Name=="HayRover" && RecoveryViewerGiftActor.DrivenRover) { InsertPending(request); queuedCopies++; return; }
        if (request.Name == RecoveryHayVacuum.GiftName)
        {
            if (hayVacuum) { InsertPending(request); queuedCopies++; return; }

            hayVacuum = RecoveryHayVacuum.Spawn(player, HaystackDirector.ActiveLocalDirector);
            status = hayVacuum ? "Playing: Hay Vacuum" : "Hay Vacuum unavailable";
            if (hayVacuum) request.Actor = hayVacuum.transform;
            if (hayVacuum)
            {
                request.Started=true;
                hayVacuum.GiftSender = request.Sender;
                RecoveryGiftSound.Play("vacuum", hayVacuum.transform.position, hayVacuum.transform, .48f);
                viewers.Present(request.Name, request.Sender, RecoveryHayVacuum.Duration, hayVacuum.transform);
            }
            else
                RetryUnstarted(request);
            return;
        }
        status="Playing: "+request.Name;
        if(request.Name==RecoveryHayBlower.GiftName)
        {
            if (RecoveryHayBlower.TrySpawn(player, HaystackDirector.ActiveLocalDirector, out var blowerAnchor))
            {
                request.Started=true;
                Debug.Log("[RecoveryGiftConcurrent] Started HayBlower");
                request.Actor = blowerAnchor;
                var blower = blowerAnchor.GetComponent<RecoveryHayBlower>();
                blower.GiftSender=request.Sender;
                viewers.Present(request.Name, request.Sender, RecoveryHayBlower.SprayDuration + RecoveryGiftSpawnSmoke.LeadTime, blower.BadgeAnchor);
            }
            else
                RetryUnstarted(request);
            return;
        }
        if (request.Name == "Airdrop")
        {
            StartCoroutine(RecoveryAirdropTrail.EnsureFlyby(HaystackDirector.ActiveLocalDirector, viewers, request.Sender, () => RetryUnstarted(request), plane => { request.Actor = plane; request.Started = true; }));
            return;
        }
        if(request.Name=="HayRain")
        {
            var pile = HaystackDirector.ActiveLocalDirector;
            if (pile.CanDepositHayRain)
            {
                var rain=RecoveryHayWaterfall.Play(request.Payload);
                if (rain)
                {
                    request.Started=true;
                    var rainSound = RecoveryGiftSound.Play("hay-rain", player.transform.position, rain.transform, .45f);
                    if (HayRainIntro.Matching && rainSound) rain.StartCoroutine(HayRainIntro.FadeInRain(rainSound));
                    activeRain = rain;
                    activeRainGrowth = RecoveryCollectibleHayRain.Begin(pile, rain.Duration, request.Sender);
                    viewers.Present(request.Name, request.Sender, rain.Duration, rain.transform, lift:pile.DomeHeight);
                    return;
                }
            }
        }

        if(request.Name=="ResetGameNow")
        {
            var van=FindFirstObjectByType<CampaignVanHub>();
            if(!van || !van.TryStartGiftPileReset(viewers, request.Sender))
            {
                InsertPending(request); queuedCopies++;
                return;
            }
        }
        else if(request.Name=="StrawSahur")
        {
            var strike=new GameObject("Straw Sahur strike").AddComponent<SahurStrike>();
            sahur = strike;
            pendingStrikes.Add(request, strike);
            strike.OnHit = () => { pendingStrikes.Remove(request); Debug.Log($"[GiftApplied] Sahur x{request.Remaining} event={request.Sender.Event}"); };
            strike.Begin(player, request.Remaining);
            request.Actor=strike.transform;
            request.Started=true;
            viewers.Present(request.Name,request.Sender,Mathf.Max(2, strike.Duration),strike.SenderAnchor,comboCount:request.Remaining);
        }
        else if(request.Name=="HaystackDrop")
        {
            if (!player.ViewCamera) { RetryUnstarted(request); return; }
            if (haystackDrop) haystackDrop.DismissOverlay();
            haystackDrop = new GameObject("Gift haystack drop").AddComponent<RecoveryHaystackDrop>();
            haystackDrop.GiftSender=request.Sender;
            RecoveryGiftSound.Play("haystack-air", player.transform.position);
            fallingDrop = request;
            var flight = haystackDrop;
            flight.Applied = () => { if (haystackDrop == flight) fallingDrop = null; Debug.Log("[GiftApplied] Drop "+request.Sender.Event+" hay="+flight.DepositedHay); };
            haystackDrop.Begin(player, HaystackDirector.ActiveLocalDirector);
            request.Started=true;
            viewers.Present(request.Name, request.Sender, 3, haystackDrop.transform);
        }
        else if(request.Name==RecoveryHayCourier.GiftName)
        {
            var courier = RecoveryHayCourier.Spawn(player, request.Pile,
                request.Priority >= 0 || IsCommentCourier(request), request.Remaining);
            if(!courier)
            {
                // Existing couriers reserve their routes. Retry when a route opens.
                if (RecoveryHayCourier.HasActiveCouriers)
                {
                    RetryUnstarted(request);
                    if (IsCommentCourier(request)) nextCommentCourierAttempt = Time.time + 0.5f;
                    return;
                }
                audience.ReportCourier(request.Sender.Event, false);
                status="Hay Courier could not find an open route to the pile";
                RetryUnstarted(request);
                return;
            }
            audience.ReportCourier(request.Sender.Event, true);
            courier.GiftSender=request.Sender;
            request.Actor=courier.transform;
            request.Started=true;
            viewers.Present(request.Name, request.Sender, RecoveryHayCourier.DeliveryTime + 5f, courier.HeadAnchor,
                request.Remaining >= 10 ? $"Hay Courier ×{request.Remaining}" : null);
        }
        else if(request.Name==RecoveryStreamerClones.GiftName)
        {
            if(!player.ViewCamera) { RetryUnstarted(request); return; }
            var clones=player.GetComponent<RecoveryStreamerClones>() ?? player.gameObject.AddComponent<RecoveryStreamerClones>();
            if (!clones.RosterReady && !clones.PreparingRoster && cloneRosterPlayer != player)
            {
                cloneRosterPlayer = player;
                clones.StartCoroutine(clones.PrepareRoster(player));
            }
            if (clones.PreparingRoster || clones.ActiveCount > 0)
            {
                RetryUnstarted(request);
                return;
            }
            var leader=clones.Spawn(player,HaystackDirector.ActiveLocalDirector,request.Sender);
            if(!leader)
            {
                RetryUnstarted(request);
                return;
            }
            request.SquadOwner=clones;
            request.Actor=leader;
            request.Started=true;
            RecoveryGiftSound.Play("clone-work", player.transform.position, player.transform, .48f);
            viewers.Present(request.Name,request.Sender,RecoveryStreamerClones.Duration,leader);
        }
        else if(request.Name==RecoveryHarvestGift.GiftName)
        {

            var effect=RecoveryHarvestGift.Play(player,HaystackDirector.ActiveLocalDirector);
            if (!effect)
            {
                RetryUnstarted(request);
                return;
            }
            effect.GetComponent<RecoveryHarvestGift>().GiftSender=request.Sender;
            effectRoot=effect.transform;
            request.Started=true;
            RecoveryGiftSound.Play("flame", effect.transform.position, effect.transform, .55f);
            viewers.Present(request.Name,request.Sender,RecoveryHarvestGift.Duration,effect.transform);
        }
        else if(request.Name=="ShrinkStreamer")
        {
            var shrink=player.GetComponent<RecoveryStreamerShrink>() ?? player.gameObject.AddComponent<RecoveryStreamerShrink>();
            shrink.Begin();
            request.Started=true;
            viewers.Present(request.Name,request.Sender,8,player.transform);
        }
        else if(RecoveryViewerGifts.IsEntity(request.Name))
        {
            if(!viewers.HasRoomFor(request.Name)){RetryUnstarted(request);return;}

            viewers.Spawn(request.Name,request.Sender,HaystackDirector.ActiveLocalDirector);
        }
        else
        {
            request.AwaitingActor = request.Name is "HotPotato" or "BeeSwarm";
            var task = Task.Run(() => request.Handler(request.Payload));
            runningGifts.Add(new RunningGift{Request=request,Name=request.Name,Sender=request.Sender,Task=task});
        }
        Debug.Log("[RecoveryGiftConcurrent] Started "+request.Name);
    }
#if UNITY_EDITOR || NEEDLE_GIFT_PANEL
    string SetPilePreset(HaystackDirector pile, int target)
    {
        if (!pile || pile != HaystackDirector.ActiveLocalDirector || !pile.CanSetTestPileHay)
            return status = "Pile unavailable";
        return status = $"{pile.SetTestPileHay(target):N0}";
    }
#endif

    void OnGUI()
    {
        // Sender attribution is drawn separately. Skip the legacy overlay during the sweep.
        if (RecoveryMeteorLasso.Active && !open) return;
        if (RecoveryMeteorLasso.CoversHud || RecoveryStrawAscension.CoversHud || RecoveryHayEngraving.CoversHud || AirstrikeIntro.CoversHud || (TornadoGiftFilm.CoversHud || SharkPaperRelay.CoversHud)) return;
        using var spotlightFade = new RecoveryStrawAscension.HudFadeScope(GUI.color);
        using var sahurUi = SahurImpactFeedback.OffsetGui();
        if (open && giftGrid) return;
        if(originalToasts!=null && toastText!=null && originalToasts.Count>0 &&
            GiftWarnings.TryGetValue(GameLocalization.CurrentCode,out var warnings)){
            foreach(var toast in originalToasts){
                string source=toastText.GetValue(toast) as string;
                int warning=source=="AIRSTRIKE INBOUND!"?0:
                    source!=null && source.StartsWith("HOT POTATO!",StringComparison.Ordinal) && source.EndsWith("THROW IT!",StringComparison.Ordinal)?1:
                    source!=null && source.StartsWith("BEES!",StringComparison.Ordinal) && source.EndsWith("RUN!",StringComparison.Ordinal)?2:-1;
                if(warning>=0) toastText.SetValue(toast,GameLocalizationSupplement.ForDisplay(warnings[warning],GameLocalization.CurrentCode));
            }
        }
        if(mod!=null&&drawGui!=null)try{drawGui.Invoke(mod,null);}catch{}
        var farm = HaystackDirector.ActiveLocalDirector;
        if (farm && farm.FarmTasksActive && !farm.IsVictory)
        {
            var player = Player();
            if (player && player.ViewCamera && player.ViewCamera.isActiveAndEnabled)
            {
                int priorDepth = GUI.depth;
                GUI.depth = -100;
                audience.DrawHud(viewers);
                GUI.depth = -110;
                GUI.depth = priorDepth;
            }
        }
        if(!PanelAvailable || !open)return;
        float panelRight = Screen.width - 10;
        GUILayout.BeginArea(new Rect(Mathf.Max(10, panelRight - 380), 10, 380, Screen.height - 20), GUI.skin.box);
        if(GUILayout.Button(RecoveryGiftPreviewLabels.Get(0)))SetOpen(false);
        GUILayout.Label(RecoveryGiftPreviewLabels.Get(1));
#if UNITY_EDITOR
        if (farm && farm.IsServer && !farm.IsVictory)
        {
            GUILayout.Label("试玩武器");
            int slot = GUILayout.SelectionGrid(-1, EquipmentFieldTrial.Names, 3);
            if (slot >= 0) { EquipmentFieldTrial.SelectFromGiftPanel(slot); SetOpen(false); }
        }
#endif
#if UNITY_EDITOR || NEEDLE_GIFT_PANEL
        if (farm && farm.CanSetTestPileHay)
        {
            int preset = GUILayout.SelectionGrid(-1, new[] { "Set hay to 300M", "Set hay to 10K" }, 2);
            if (preset >= 0) SetPilePreset(farm, preset == 0 ? 300_000_000 : 10_000);
        }
#endif
#if UNITY_EDITOR || NEEDLE_GIFT_PANEL
        if(farm && farm.FarmTasksActive && !farm.IsVictory){
            GUILayout.Label("测试转盘奖品 / Wheel prizes");
            if(RecoverySling.FeatureEnabled && GUILayout.Button(SlingPreviewLabel()) && farm.PreviewSling())SetOpen(false);
            int prize = GUILayout.SelectionGrid(-1,new[]{"火车 / Train","炸弹 / Bomb","巨大草捆 / Bale"},3);
            if (prize >= 0 && farm.TryPreviewWheelPrize(prize == 0 ? 2 : prize == 1 ? 4 : 5))
                SetOpen(false);
        }
#endif
#if UNITY_EDITOR
        if (farm && farm.CanUseFixedFarmGiftPreview)
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && farm.CanUnlockNextFixedFarmPreview;
            if (GUILayout.Button(farm.FixedFarmGiftPreviewLabel(GameLocalization.CurrentCode)) && farm.TryUnlockNextFixedFarmPreview())
                SetOpen(false);
            GUI.enabled = previousEnabled;
        }
        if (farm && farm.CanPickPreviewEquipment)
        {
            string code = GameLocalization.CurrentCode;
            var choices = new string[farm.PreviewEquipmentChoiceCount];
            for (int i = 0; i < choices.Length; i++) choices[i] = farm.PreviewEquipmentName(i, code);
            GUILayout.Label(code.StartsWith("zh") ? "装备" : "Equipment");
            int choice = GUILayout.SelectionGrid(farm.PreviewEquipmentChoice, choices, 2);
            if (choice != farm.PreviewEquipmentChoice) farm.SelectPreviewEquipment(choice);
        }
#endif
        GUILayout.Label("Scene: "+SceneManager.GetActiveScene().name);
        GUILayout.Label("Pending interactions: "+QueuedGiftCount);
        GUILayout.Label(status,GUILayout.Height(65));
        if (GUILayout.Button(RecoveryGiftPreviewLabels.Get(2))) TriggerRandomViewerGift();
        if (farm && farm.FarmTasksActive && !farm.IsVictory && !FindFirstObjectByType<RecoveryTikTok.TikTokLocalBridge>())
        {
            if (GUILayout.Button("Preview: likes + comments [F11]")) PreviewAudienceEffects();
            int likesPerDraw = HaystackDirector.Clearing.likesPerDraw;
            if (GUILayout.Button($"Preview: add {likesPerDraw} likes"))
            {
                ReceiveAudience("local-preview", Guid.NewGuid().ToString("N"), "AudienceLike", likesPerDraw, null, "Preview viewer", null);
                SetOpen(false);
            }
            if (GUILayout.Button($"Preview: send a {RecoveryAudienceEvents.CommentKeyword} comment"))
            {
                ReceiveAudience("local-preview", Guid.NewGuid().ToString("N"), "AudienceComment", 1, RecoveryAudienceEvents.CommentKeyword, "Preview viewer", null);
                SetOpen(false);
            }
        }
        if(GUILayout.Button(RecoveryGiftPreviewLabels.Get(3)))StartCoroutine(StartRun());
        GUI.SetNextControlName("GiftSenderPayload");
        body=GUILayout.TextArea(body,GUILayout.Height(65));
        editingSender=GUI.GetNameOfFocusedControl()=="GiftSenderPayload";
        scroll = GUILayout.BeginScrollView(scroll);
        foreach (var gift in PanelGifts)
        {
            int index = Array.IndexOf(Names, gift.Key);
            string giftLabel = (RecoveryGiftCatalog.LocalizedName(gift.Key) ?? gift.Key) + gift.Label.Substring(gift.Label.IndexOf(" · ", StringComparison.Ordinal));
            giftLabel = GameLocalizationSupplement.ForDisplay(giftLabel, GameLocalization.CurrentCode);
            string label = index >= 0 ? "[" + HotkeyLabel(index) + "] " + giftLabel : giftLabel;
            if (gift.Key is "StrawSahur" or "HotPotato" or "BeeSwarm" or RecoveryRapidSweep.GiftName)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(label,GUILayout.ExpandWidth(true));
                foreach (int copies in ComboChoices(gift.Key))
                    if (GUILayout.Button($"×{copies}",GUILayout.Width(46),GUILayout.Height(28)))
                    {
                        GUI.FocusControl(null);
                        editingSender = false;
                        QueueCopies(gift.Key,body,copies);
                    }
                GUILayout.EndHorizontal();
                continue;
            }
            if (gift.Key == RecoveryHayCourier.GiftName)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(giftLabel);
                foreach (int count in CourierPreviewCounts)
                    if (GUILayout.Button($"×{count}", GUILayout.Height(28))) PreviewCourierCombo(count);
                GUILayout.EndHorizontal();
                continue;
            }
            if (GUILayout.Button(label, GUILayout.Height(28))) QueueGift(gift.Key);
        }
        GUILayout.EndScrollView();GUILayout.EndArea();
    }
    IEnumerator StartTikTokSmokeRun()
    {
        var deadline = Time.realtimeSinceStartup + 90;
        // The HUD exists in Bootstrap. Starting a host there loses its player on the trip to Lobby.
        while (SceneManager.GetActiveScene().name != "Lobby" || !ShaderWarmupGate.IsReady ||
               (LiveStartupPolicy.LiveLaunch && FindFirstObjectByType<RecoveryTikTok.TikTokLocalBridge>()?.Authenticated != true))
        {
            if (Time.realtimeSinceStartup >= deadline) yield break;
            yield return null;
        }
        var hud = FindFirstObjectByType<ProductionCanvasHud>();
        if (hud)
            typeof(ProductionCanvasHud).GetMethod("StartDefaultCampaignConfirmed", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(hud, null);
    }

    IEnumerator StartRun() => StartTestRun(false);

#if UNITY_EDITOR
    public IEnumerator StartPhysicsTestRun() => StartTestRun(true);
#endif

    IEnumerator StartTestRun(bool physicsPile)
    {
        float deadline=Time.realtimeSinceStartup+90;
        while(CampaignProgressService.Instance==null && Time.realtimeSinceStartup<deadline)yield return null;
        var progress=CampaignProgressService.Instance;
        if(progress==null||!progress.StartTransientSmokeRun(0)){status="Could not create transient campaign";yield break;}
        var args = Environment.GetCommandLineArgs();
        int avatarArg = Array.IndexOf(args, "-pig-test-avatar");
        if (avatarArg >= 0 && avatarArg + 1 < args.Length &&
            Array.IndexOf(args, "-pig-sight-test") >= 0 &&
            RecoveryViewerGiftAcceptancePaths.IsIsolated(RecoveryIsolation.PersistentDataPath) &&
            int.TryParse(args[avatarArg + 1], out int avatar) && avatar >= 1 && avatar <= 8)
        {
            var activeSlot = typeof(CampaignProgressService).GetProperty("ActiveSlot", BindingFlags.Instance | BindingFlags.NonPublic);
            if (activeSlot?.GetValue(progress) is CampaignSaveData save) save.streamerAvatar = avatar;
        }
        if (physicsPile || (Array.IndexOf(Environment.GetCommandLineArgs(), "-pig-on-heap") >= 0 &&
            RecoveryViewerGiftAcceptancePaths.IsIsolated(RecoveryIsolation.PersistentDataPath)))
        {
            var activeSlot = typeof(CampaignProgressService).GetProperty("ActiveSlot", BindingFlags.Instance | BindingFlags.NonPublic);
            if (activeSlot?.GetValue(progress) is CampaignSaveData save) save.physicsHaystack = true;
        }
        var network=FindFirstObjectByType<GameNetworkSession>();
        if(network!=null && Array.IndexOf(Environment.GetCommandLineArgs(),"-recovery-menu-test")>=0)
        {
            var hud=FindFirstObjectByType<ProductionCanvasHud>();
            var hostMenu=typeof(ProductionCanvasHud).GetMethod("HostSessionAsync",BindingFlags.NonPublic|BindingFlags.Instance);
            var task=(Task)hostMenu.Invoke(hud,new object[]{"Local recovery test",2});
            while(!task.IsCompleted)yield return null;
            if(task.IsFaulted){status=task.Exception.ToString();yield break;}
            status="Normal menu local-host route completed";SetOpen(false);yield break;
        }
        if(network && Array.IndexOf(Environment.GetCommandLineArgs(),"-shrink-test")>=0)
            using(var socket=new System.Net.Sockets.UdpClient(0))
                typeof(GameNetworkSession).GetField("directPort",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        if(network==null||(!network.IsListening&&!network.StartLocalHost())){status="Host failed: "+network?.LastError;yield break;}
        while((CampaignSessionDirector.Instance==null||!CampaignSessionDirector.Instance.CanHostStart)&&Time.realtimeSinceStartup<deadline)yield return null;
        var session=CampaignSessionDirector.Instance;
        if(session==null||!session.TryStartUnlockedLevel(0)){status="Level start: "+session?.LastTransitionError;yield break;}
        status="Original level loading";SetOpen(false);
    }
    IEnumerator RecordHotPotatoCombos(bool bees = false)
    {
        yield return new WaitForSecondsRealtime(4);
        yield return StartRun();
        float until = Time.realtimeSinceStartup + 95f;
        while ((!Player() || !HaystackDirector.ActiveLocalDirector || ProductionCanvasHud.CoveringFarm) && Time.realtimeSinceStartup < until)
            yield return null;
        yield return new WaitForSecondsRealtime(5);
        foreach (int copies in (bees ? new[] { 10, RecoveryBeeCombo.HiveComboCount } : new[] { 10, 50, 100 }))
        {
            string payload = new Newtonsoft.Json.Linq.JObject { ["nickname"] = "Combo Preview", ["eventId"] = "hot-potato-preview-" + copies }.ToString();
            bool ok = QueueCopies(bees ? "BeeSwarm" : "HotPotato", payload, copies);
            Debug.Log($"[HotPotatoRecording] start x{copies} accepted={ok}");
            float deadline = Time.realtimeSinceStartup + 20;
            while (GiftPlaying || QueuedGiftCount != 0)
            {
                if (Time.realtimeSinceStartup >= deadline) break;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(2.5f);
        }
        Debug.Log("[HotPotatoRecording] finished");
        Application.Quit();
    }

    IEnumerator CaptureHotPotatoCombos()
    {
        yield return new WaitForSecondsRealtime(4);
        yield return StartRun();
        float until = Time.realtimeSinceStartup + 95f;
        while ((!Player() || !HaystackDirector.ActiveLocalDirector || ProductionCanvasHud.CoveringFarm) && Time.realtimeSinceStartup < until)
            yield return null;
        var player = Player();
        var pile = HaystackDirector.ActiveLocalDirector;
        if (!player || !pile) { Application.Quit(1); yield break; }
        yield return new WaitForSecondsRealtime(3);
        var args = Environment.GetCommandLineArgs();
        int lethalCheck = Array.IndexOf(args, "-hot-potato-lethal-check");
        if (lethalCheck >= 0 && lethalCheck + 1 < args.Length && int.TryParse(args[lethalCheck + 1], out int checkCopies))
        {
            Vector3 nearHay = pile.DomeCenterWorld + Vector3.back * (pile.DomeRadius + 2f);
            Vector3 ground = PotatoWarning.Ground(nearHay);
            player.ServerCommandTeleport(ground + Vector3.up * 1.2f, 0f);
            yield return new WaitForSecondsRealtime(1f);
            var vitals = player.GetComponent<PlayerVitals>();
            int startHealth = vitals ? vitals.Health : 0;
            bool accepted = QueueCopies("HotPotato", body, checkCopies);
            float end = Time.realtimeSinceStartup + Mathf.Max(30f, RecoveryHotPotatoCombo.PursuitDuration + 5f);
            bool dead = false;
            int lowestHealth = startHealth;
            while ((GiftPlaying || QueuedGiftCount != 0) && Time.realtimeSinceStartup < end)
            {
                if (vitals)
                {
                    dead |= vitals.IsDead;
                    lowestHealth = Mathf.Min(lowestHealth, vitals.Health);
                }
                yield return null;
            }
            Debug.Log($"[HotPotatoLethalCheck] x{checkCopies} accepted={accepted} healthBefore={startHealth} lowestHealth={lowestHealth} dead={dead}");
            Application.Quit(accepted && startHealth > 0 && dead ? 0 : 1);
            yield break;
        }
        string capture = Path.Combine(Path.GetDirectoryName(Application.dataPath), "../frames");
        SetOpen(true);
        if (!giftGrid) BuildGiftGrid();
        giftGrid.SetActive(true);
        Directory.CreateDirectory(capture);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(capture, "panel.png"));
        var single = giftGrid.GetComponentsInChildren<Button>(true)
            .FirstOrDefault(button => button.name == "GiftButton_HotPotato");
        int queuedBefore = QueuedGiftCount;
        if (single) single.onClick.Invoke();
        Debug.Log($"[HotPotatoRecording] panel x1 accepted={QueuedGiftCount - queuedBefore == 1}");
        SetOpen(false);
        giftGrid.SetActive(false);
        yield return new WaitForSecondsRealtime(4.5f);
        foreach (int copies in new[] { 10, 50, 100 })
        {
            float yaw = copies == 10 ? 0f : copies == 50 ? 115f : 240f;
            Vector3 outward = Quaternion.Euler(0, yaw, 0) * Vector3.back;
            Vector3 spot = PotatoWarning.Ground(pile.DomeCenterWorld + outward * Mathf.Max(3f, pile.DomeRadius - 2f));
            player.ServerCommandTeleport(spot + Vector3.up * 1.2f, yaw);
            yield return new WaitForSecondsRealtime(1.5f);
            var view = new GameObject("Combo recording overview").AddComponent<Camera>();
            view.CopyFrom(player.ViewCamera);
            view.depth = player.ViewCamera.depth + 3;
            view.cullingMask &= ~LayerMask.GetMask("OwnerViewmodel");
            view.fieldOfView = 62;
            player.SetYeetShotBodyVisible(true);
            string folder = Path.Combine(capture, copies.ToString());
            Directory.CreateDirectory(folder);
            Time.captureFramerate = 30;
            var frameEnd = new WaitForEndOfFrame();
            int count = copies == 10 ? 190 : copies == 50 ? Mathf.CeilToInt((RecoveryHotPotatoCombo.PursuitDuration + 1.6f) * 30f) : 345;
            var keyboard = copies == 50 ? InputSystem.AddDevice<Keyboard>() : null;
            for (int frame = 0; frame < count; frame++)
            {
                if (frame == 18)
                {
                    SetOpen(true);
                    var choice = giftGrid.GetComponentsInChildren<Button>(true)
                        .FirstOrDefault(button => button.name == $"HotPotatoComboButton_{copies}");
                    int before = QueuedGiftCount;
                    if (choice) choice.onClick.Invoke();
                    Debug.Log($"[HotPotatoRecording] panel x{copies} accepted={QueuedGiftCount - before == copies}");
                    SetOpen(false);
                }
                if (keyboard != null)
                {
                    if (frame == 50) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                    if (frame == 102) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    if (frame == 151) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                }
                var focus = Vector3.Lerp(spot, player.transform.position, copies == 50 ? .65f : .15f) - outward * 1.5f;
                var offset = outward * 12f + Vector3.up * 11f;
                view.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
                yield return frameEnd;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{frame:D4}.png"));
                yield return null;
            }
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            Time.captureFramerate = 0;
            Destroy(view.gameObject);
            player.SetYeetShotBodyVisible(false);
            yield return new WaitForSecondsRealtime(.4f);
        }
        Debug.Log("[HotPotatoRecording] finished");
        yield return new WaitForSecondsRealtime(1);
        Application.Quit();
    }

    IEnumerator Smoke()
    {
        var output=Array.IndexOf(Environment.GetCommandLineArgs(),"-shrink-test")>=0?Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/StreamerShrink")):Array.IndexOf(Environment.GetCommandLineArgs(),"-hot-potato-test")>=0?Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/ViewerGifts-20261119/HotPotatoTest")):Array.IndexOf(Environment.GetCommandLineArgs(),"-replacement-art-test")>=0?RecoveryArt.EvidencePath:Path.GetFullPath(Path.Combine(Application.dataPath,"../../../Evidence/Runtime"));Directory.CreateDirectory(output);
        bool artTest=Array.IndexOf(Environment.GetCommandLineArgs(),"-replacement-art-test")>=0;
        yield return new WaitForSecondsRealtime(20);
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"lobby.png"));
        File.WriteAllText(Path.Combine(output,"state.txt"),"Scene="+SceneManager.GetActiveScene().name+"\r\nSave="+RecoveryIsolation.PersistentDataPath+"\r\nGift="+status+"\r\n");
        yield return StartRun();
        yield return new WaitForSecondsRealtime(35);
        File.AppendAllText(Path.Combine(output,"state.txt"),"SceneAfterStart="+SceneManager.GetActiveScene().name+"\r\nPlayer="+(Player()!=null)+"\r\nDirector="+(HaystackDirector.ActiveLocalDirector!=null)+"\r\nStatus="+status+"\r\n");
        var player=Player(); var director=HaystackDirector.ActiveLocalDirector;
        if(player==null||director==null){File.AppendAllText(Path.Combine(output,"state.txt"),"FAIL original player/director unavailable\r\n");Application.Quit(1);yield break;}
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-shrink-test")>=0)
        {
            Vector3 original=player.transform.localScale;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-bee-duration-check")>=0)
            {
                SetOpen(true);
                QueueGift("BeeSwarm");
                float deadline=Time.realtimeSinceStartup+10;
                BeeSwarmControllerBase swarm=null;
                while(!swarm && Time.realtimeSinceStartup<deadline){yield return null;swarm=FindFirstObjectByType<BeeSwarmControllerBase>();}
                if(!swarm){Application.Quit(1);yield break;}
                float distance=Vector3.Distance(swarm.transform.position,player.transform.TransformPoint(Vector3.up*1.1f));
                double start=NetworkManager.Singleton.ServerTime.Time;
                var hands=player.GetComponentInChildren<FirstPersonArmsRig>(true)?.ViewmodelRenderer?.GetComponent<RecoveryToonFingerPose>();
                bool swollen=false;
                while(swarm && NetworkManager.Singleton.ServerTime.Time-start<5)
                {
                    yield return null;
                    if(!swollen && hands && hands.auditHands.Count==2 && hands.auditHands.TrueForAll(h=>h.wrist.localScale.x>=7.99f*h.restScale.x))
                    {
                        swollen=true;
                        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-bee-mouse-check")>=0)
                        {
                            var mouse=InputSystem.AddDevice<Mouse>();
                            bool ok=true;
                            foreach(bool left in new[]{true,false})
                            {
                                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(left?MouseButton.Left:MouseButton.Right));
                                yield return new WaitForSeconds(.4f);
                                float held=hands.rig.ActionBlend(left);
                                InputSystem.QueueStateEvent(mouse,new MouseState());
                                yield return new WaitForSeconds(.4f);
                                float released=hands.rig.ActionBlend(left);
                                Debug.Log("[BeeMouse] left="+left+" held="+held+" released="+released);
                                ok &= held>.95f && released<.05f;
                            }
                            InputSystem.RemoveDevice(mouse);
                            Application.Quit(ok?0:1);yield break;
                        }
                        RecoveryToonHandCheck.CaptureView(Path.Combine(output,"bee-gift-eightfold.png"));
                    }
                }
                double elapsed=NetworkManager.Singleton.ServerTime.Time-start;
                Debug.Log("[BeeDuration] distance="+distance+" seconds="+elapsed);
                Application.Quit(swollen && !swarm && distance<.5f && elapsed>2.75 && elapsed<3.25 ? 0:1);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sting-model-check")>=0)
            {
                var hand=player.GetComponentInChildren<RecoveryToonFingerPose>(true);
                if(!hand){Application.Quit(1);yield break;}
                RecoveryToonHandCheck.CaptureView(Path.Combine(output,"sting-before.png"));
                hand.Sting();
                yield return new WaitForSeconds(.35f);
                bool active=hand.GetComponent<SkinnedMeshRenderer>().GetBlendShapeWeight(0)>99;
                RecoveryToonHandCheck.CaptureView(Path.Combine(output,"sting-after.png"));
                yield return new WaitForSeconds(3f);
                Application.Quit(active && hand.GetComponent<SkinnedMeshRenderer>().GetBlendShapeWeight(0)==0?0:1);
                yield break;
            }
            var camera=player.ViewCamera; float originalFov=camera.fieldOfView; bool accepted=Trigger("ShrinkStreamer"), intermediate=false;
            float until=Time.realtimeSinceStartup+3;
            while(Time.realtimeSinceStartup<until)
            {
                yield return null;
                float ratio=player.transform.localScale.y/original.y;
                intermediate |= ratio>.205f && ratio<.995f;
                if(ratio<=.200001f)break;
            }
            bool exact=Vector3.Distance(player.transform.localScale,original*.2f)<.001f;
            Debug.Log("[ShrinkCamera] before="+originalFov+" small="+camera.fieldOfView); bool zoom=Mathf.Abs(Mathf.Tan(originalFov*.5f*Mathf.Deg2Rad)/Mathf.Tan(camera.fieldOfView*.5f*Mathf.Deg2Rad)-2.375f)<.01f; float holdStart=Time.time;
            yield return null;
            RecoveryToonHandCheck.CaptureView(Path.Combine(output,"small-hands.png"));
            while(Time.time-holdStart<2.9f)
            {
                exact &= Vector3.Distance(player.transform.localScale,original*.2f)<.001f;
                yield return null;
            }
            yield return new WaitForSeconds(.85f);
            Debug.Log("[ShrinkCamera] restored="+camera.fieldOfView+" held="+exact+" scale="+player.transform.localScale); exact &= zoom && Mathf.Abs(camera.fieldOfView-originalFov)<.01f && Vector3.Distance(player.transform.localScale,original)<.001f;
            Debug.Log("[ShrinkTest] accepted="+accepted+" intermediate="+intermediate+" target="+exact);
            Application.Quit(accepted && intermediate && exact ? 0 : 1);
            yield break;
        }
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-hot-potato-test")>=0)
        {
            Trigger("HotPotato");
            float until=Time.realtimeSinceStartup+30;
            BombFindItem bomb=null;
            while(!bomb && Time.realtimeSinceStartup<until)
            {
                yield return null;
                foreach(var item in FindObjectsByType<BombFindItem>(FindObjectsSortMode.None))
                    if(item.IsLit){bomb=item;break;}
            }
            yield return new WaitForSecondsRealtime(0.25f);
            float width=0;
            if(bomb && bomb.transform.Find("Visual") is Transform visual)
                foreach(var mesh in visual.GetComponentsInChildren<MeshRenderer>())
                    if(mesh.enabled)width=Mathf.Max(width,mesh.bounds.size.x,mesh.bounds.size.z);
            Debug.Log("[HotPotatoTest] measured lit bomb width="+width);
            Transform tip=null;
            if(bomb)
                foreach(var node in bomb.GetComponentsInChildren<Transform>())
                    if(node.name=="Fuse VFX Anchor" && node.parent.name=="Object_3")tip=node;
            Debug.Log("[HotPotatoTest] rope tip attached="+(tip!=null));
            if (tip && Camera.main && bomb.transform.Find("Visual") is Transform bombVisual)
            {
                var body = bombVisual.GetComponentsInChildren<MeshRenderer>()
                    .OrderByDescending(renderer => renderer.bounds.size.sqrMagnitude).First();
                var bombCenter = body.bounds.center;
                var direction = tip.position - bombCenter;
                var camera = Camera.main.transform;
                var target = -camera.right;
                var rotation = Quaternion.FromToRotation(direction, target);
                bombVisual.SetPositionAndRotation(bombCenter + rotation * (bombVisual.position - bombCenter),
                    rotation * bombVisual.rotation);
                bombVisual.position = camera.position + (bombVisual.position - camera.position) * 0.45f;
                bombVisual.localScale *= 0.45f;
                if (tip.Find("Fuse Flame") is Transform emitter)
                    emitter.rotation = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
                var rope = tip.parent.GetComponent<MeshRenderer>();
                Debug.Log($"[HotPotatoTest] rope enabled={rope.enabled}, tipScreen={Camera.main.WorldToScreenPoint(tip.position)}, bodyScreen={Camera.main.WorldToScreenPoint(bombCenter)}, tipDistance={direction.magnitude}");
                yield return new WaitForEndOfFrame();
            }
            var flame = tip ? tip.Find("Fuse Flame")?.GetComponent<ParticleSystem>() : null;
            bool flameVisible = flame && flame.isPlaying && flame.particleCount > 0;
            var smoke = tip ? tip.Find("Fuse Smoke")?.GetComponent<ParticleSystem>() : null;
            bool smokeAttached = smoke && smoke.transform.localPosition == Vector3.zero
                && smoke.main.simulationSpace == ParticleSystemSimulationSpace.Local
                && smoke.isPlaying && smoke.particleCount > 0;
            Debug.Log("[HotPotatoTest] flame particles="+(flame ? flame.particleCount : 0));
            Debug.Log("[HotPotatoTest] smoke attached="+smokeAttached+", particles="+(smoke ? smoke.particleCount : 0));
            var capture = ScreenCapture.CaptureScreenshotAsTexture();
            if (capture)
            {
                File.WriteAllBytes(Path.Combine(output, "fuse-flame.png"), capture.EncodeToPNG());
                Destroy(capture);
            }
            yield return new WaitForSecondsRealtime(1);
            Application.Quit(width>=2.9f && tip && flameVisible && smokeAttached?0:1);
            yield break;
        }
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-replacement-art-test")>=0)yield return RecoveryArt.CheckGrass(player,director);
        bool lever=false; // Keep validation independent of the departure lever.
        File.AppendAllText(Path.Combine(output,"state.txt"),"LeverRequested="+lever+"\r\nBoundRoutes="+routes.Count+"\r\n");
        yield return new WaitForSecondsRealtime(4);
        player=Player();director=HaystackDirector.ActiveLocalDirector;
        if(player==null||director==null){File.AppendAllText(Path.Combine(output,"state.txt"),"FAIL scene changed before validation\r\n");Application.Quit(1);yield break;}
        Vector3 center=director.DomeCenterWorld;
                float viewRadius=director.DomeRadius;
        var domeField=typeof(HaystackDirector).GetField("domeCollider",BindingFlags.Instance|BindingFlags.NonPublic);
        if(domeField?.GetValue(director) is Collider domeCollider) viewRadius=Mathf.Max(viewRadius,domeCollider.bounds.extents.z);
        File.AppendAllText(Path.Combine(output,"state.txt"),"DomeRadius="+director.DomeRadius+"; ViewRadius="+viewRadius+"; Height="+director.DomeHeight+"\r\n");
        Vector3 spot=artTest?center+Vector3.right*(viewRadius*1.12f):center+Vector3.back*(viewRadius*3.5f);
        if(Terrain.activeTerrain!=null) spot.y=Terrain.activeTerrain.SampleHeight(spot)+Terrain.activeTerrain.transform.position.y+.8f; else spot.y=center.y+1;
        if(artTest&&Physics.Raycast(spot+Vector3.up*80,Vector3.down,out var groundHit,160,~0,QueryTriggerInteraction.Ignore))spot.y=groundHit.point.y+.8f;
        player.ServerCommandTeleport(spot,artTest?-90:0);
        yield return new WaitForSecondsRealtime(3);
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"original-run.png"));
        yield return new WaitForSecondsRealtime(2);
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-recovery-input")>=0) yield return CheckEngineInput(output);
        SetOpen(true);
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"panel.png"));
        yield return new WaitForSecondsRealtime(2);
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-recovery-effects")>=0)
        {
            File.WriteAllText(Path.Combine(output,"gift-route-results.txt"),"Actual registered original command route checks\r\n");
            foreach(var name in Names)
            {
                if(name!="ReleaseJail" && name!="ResetGameNow") Trigger("FirstAid");
                if(name=="WhiteHole"||name=="HayRain"||name=="CaveIn"||name=="Airdrop"||name=="HayDeluge")
                {
                    string savedBody=body;body="{\"amount\":\"5000\"}";Trigger("RemoveHay");body=savedBody;
                    yield return new WaitForSecondsRealtime(2);
                }
                long hayBefore=director.RemainingPileHay;
                QueueGift(name);
                float commandDeadline=Time.realtimeSinceStartup+10;
                while((runningGifts.Count>0 || giftQueue.Count>0)&&Time.realtimeSinceStartup<commandDeadline)yield return null;
                if(name=="HayDeluge")yield return new WaitForSecondsRealtime(6);
                bool ok=runningGifts.Count==0 && giftQueue.Count==0;
                try {ok=ok&&(bool?)Newtonsoft.Json.Linq.JObject.Parse(status)["success"]==true;}catch{ok=false;}
                if(name=="HayDeluge"){long after=director.RemainingPileHay;File.WriteAllText(Path.Combine(output,"haydeluge-check.txt"),(ok&&after>hayBefore?"PASS ":"FAIL ")+"HayDeluge before="+hayBefore+"; after="+after+"; delta="+(after-hayBefore)+"; response="+status+"\r\n");}
                File.AppendAllText(Path.Combine(output,"gift-route-results.txt"),(ok?"OK ":"FAIL ")+name+": "+status+"\r\n");
                yield return new WaitForSecondsRealtime(name=="HotPotato"?3.5f:2);
                if(name=="Tornado"||name=="Jail"||name=="BlackHole"||name=="SkyLaser") ScreenCapture.CaptureScreenshot(Path.Combine(output,name+".png"));
            }
            yield return new WaitForSecondsRealtime(25);
        }
        Application.Quit(0);
    }
    IEnumerator CheckEngineInput(string output)
    {
        string file=Path.Combine(output,"input-check.txt");
        var player=Player();
        if(player==null||Keyboard.current==null||Mouse.current==null){File.WriteAllText(file,"FAIL missing player or input devices");yield break;}
        var previousBackground=InputSystem.settings.backgroundBehavior;
        string inputFixture="Focused="+Application.isFocused+"; keyboardEnabledBefore="+Keyboard.current.enabled+"; background="+previousBackground+"\r\n";
        // A hidden automated player needs active InputActions just like a focused window.
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.EnableDevice(Keyboard.current);InputSystem.EnableDevice(Mouse.current);
        yield return null;
        SetOpen(false);
        LocalPauseSettingsService.Instance?.SetPauseMenuOpen(false);
        player.SetTransitionInputMode(false); player.SetMenuInputMode(false); player.SetFilmCharacterControlLocal(true);
        float ready=Time.realtimeSinceStartup+15;
        while(!player.AcceptGameplayInput&&Time.realtimeSinceStartup<ready)yield return null;
        File.WriteAllText(file,inputFixture+"Ready="+player.AcceptGameplayInput+"; cursor="+Cursor.lockState+"; owner="+player.IsOwner+"; grounded="+player.IsGrounded+"; externallyDriven="+player.IsExternallyDriven+"; position="+player.transform.position+"\r\n");
        Vector3 before=player.transform.position;
        float until=Time.realtimeSinceStartup+1.2f;
        while(Time.realtimeSinceStartup<until){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.S));yield return null;}
        InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
        yield return new WaitForSecondsRealtime(.3f);
        float distance=Vector3.Distance(before,player.transform.position);
        float yaw=player.transform.eulerAngles.y;
        until=Time.realtimeSinceStartup+.5f;
        while(Time.realtimeSinceStartup<until){InputSystem.QueueDeltaStateEvent(Mouse.current.delta,new Vector2(3,0));yield return null;}
        InputSystem.QueueDeltaStateEvent(Mouse.current.delta,Vector2.zero);
        yield return null;
        float turn=Mathf.Abs(Mathf.DeltaAngle(yaw,player.transform.eulerAngles.y));
        float startY=player.transform.position.y,maxY=startY;
        until=Time.realtimeSinceStartup+.2f;
        while(Time.realtimeSinceStartup<until){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.Space));maxY=Mathf.Max(maxY,player.transform.position.y);yield return null;}
        InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
        until=Time.realtimeSinceStartup+1;
        while(Time.realtimeSinceStartup<until){maxY=Mathf.Max(maxY,player.transform.position.y);yield return null;}
        File.AppendAllText(file,"Engine InputSystem events, not Windows native input\r\n"+(distance>.05f?"PASS ":"FAIL ")+"backward movement: "+distance+"m\r\n"+(turn>.2f?"PASS ":"FAIL ")+"mouse yaw: "+turn+"deg\r\n"+(maxY-startY>.03f?"PASS ":"FAIL ")+"jump rise: "+(maxY-startY)+"m\r\n");
        InputSystem.settings.backgroundBehavior=previousBackground;
    }
    void OnDestroy(){if(instance==this){RecoveryHaystackDrop.ReleaseGeometry();HayRainIntro.ReleaseStills();}if(mod!=null)try{mod.GetType().GetMethod("Shutdown")?.Invoke(mod,null);}catch{} if(server is IDisposable d)d.Dispose();}
}























public sealed class RecoveryStreamerShrink : MonoBehaviour
{
    Vector3 initialScale;
    Camera view;
    float initialFov;
    public static float ActiveZoom { get; private set; } = 1f;
    void OnDisable() { ActiveZoom=1f; }
    float initialNearClip;
    float elapsed;
    bool started;

    public void Begin()
    {
        if(started)return;
        enabled=true;
        elapsed=0;
        started=true;
        initialScale=transform.localScale;
        view=GetComponent<PhysicsPlayerController>().ViewCamera;
        if(view)
        {
            initialFov=view.fieldOfView;
            initialNearClip=view.nearClipPlane;
        }
    }


    void Update()
    {
        if(!started)return;
        const float duration=.45f;
        elapsed+=Time.deltaTime;
        const float holdSeconds=3f;
        float restoreTime=elapsed-duration-holdSeconds;
        float scale=restoreTime<=0f ? Mathf.SmoothStep(1f,.2f,elapsed/duration)
                                    : Mathf.SmoothStep(.2f,1f,restoreTime/duration);
        transform.localScale=initialScale*scale;
        if(view)
        {
            float progress=Mathf.InverseLerp(1f,.2f,scale);
            float magnification=Mathf.Lerp(1f,2.375f,progress);
            ActiveZoom=magnification;
            view.fieldOfView=2f*Mathf.Rad2Deg*Mathf.Atan(Mathf.Tan(initialFov*.5f*Mathf.Deg2Rad)/magnification);
            view.nearClipPlane=initialNearClip*scale;
        }
        if(restoreTime>=duration)
        {
            transform.localScale=initialScale;
            if(view)
            {
                view.fieldOfView=initialFov;
                view.nearClipPlane=initialNearClip;
            }
            started=false;
            enabled=false;
        }
    }
}









