using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        [Serializable] internal sealed class ClearingSettings
        {
            public int[] cumulativeThresholds = {250000, 1200000, 2900000, 6500000, 12000000, 28000000};
            public int likesPerDraw = 2000;
            public float rentalMinutes = 3;
            public int[] rarityPoints = {1, 5, 15, 50};
            internal static ClearingSettings Read()
            {
                var defaults = new ClearingSettings();
                string file = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ClearingSettings.json");
                try {
                    if (!File.Exists(file)) return defaults;
                    var s = JsonUtility.FromJson<ClearingSettings>(File.ReadAllText(file));
                    if (s?.cumulativeThresholds?.Length == 4) {
                        var old = s.cumulativeThresholds;
                        Array.Resize(ref old, 6);
                        old[4] = checked(old[3]+5500000); old[5] = checked(old[4]+16000000);
                        s.cumulativeThresholds = old;
                    }
                    if (s == null || s.likesPerDraw < 1 || !(s.rentalMinutes > 0 && s.rentalMinutes <= 1440) ||
                        s.cumulativeThresholds?.Length != 6 || s.rarityPoints?.Length != 4 ||
                        Array.Exists(s.rarityPoints, x => x < 1)) throw new FormatException();
                    int prev = 0;
                    foreach (int n in s.cumulativeThresholds) { if (n <= prev) throw new FormatException(); prev = n; }
                    s.likesPerDraw = 2000;
                    return s;
                } catch (Exception ex) { Debug.LogWarning("Invalid ClearingSettings.json: " + ex.Message); return defaults; }
            }
        }
        static ClearingSettings settings;
        internal static ClearingSettings Clearing => settings ?? (settings = ClearingSettings.Read());
        readonly HayTool[] progressionTools = {HayTool.Hands, HayTool.Bucket, HayTool.Shovel, HayTool.Blower, HayTool.Laser, HayTool.BaleLauncher, HayTool.GravityHarvester};
#if NEEDLE_GIFT_PANEL
        internal int PreviewEquipmentTier = -1;
        int EquippedProgressionTier => PreviewEquipmentTier >= 0 ? PreviewEquipmentTier : clearingTier;
#else
        int EquippedProgressionTier => clearingTier;
#endif
        int lastOfferedTier = -1;
        int unlockTier;
        float unlockAt, toolStrokeAt = -10f, toolStrokeInterval;
        internal int ShovelHitSequence { get; private set; }
        internal Vector3 ShovelContact { get; private set; }
        internal float ToolStrokePhase => toolStrokeInterval > 0 ? Mathf.Clamp01((Time.time-toolStrokeAt)/toolStrokeInterval) : 1f;
        static Texture2D unlockPlate;
        internal float LaserUntil;
        internal Vector3 LaserEnd;
        long clearingPoints, drawCredits, farmHayCleared;
        long previousPileHay = -1;
        bool pileCountChanged = true;
        int previousFallenHay;

        void SyncClearedHay()
        {
            int fallen = FallenChunkHay;
            if (!pileCountChanged && previousPileHay >= 0 && fallen == previousFallenHay) return;
            long remaining = RemainingPileHay;
            if (previousPileHay > remaining)
            {
                clearingPoints += previousPileHay - remaining;
                farmHayCleared += previousPileHay - remaining;
                MarkRunDirty();
            }
            previousPileHay = remaining;
            previousFallenHay = fallen;
            pileCountChanged = false;
        }
        int clearingTier, grantedTier = -1, grantSlot = -1, likeRemainder, rental;
        readonly Queue<int> prizeQueue = new Queue<int>();
        static readonly int[] drawPool = { 2, 4, 5 }; // Keep the original save IDs.
#if NEEDLE_GIFT_PANEL
        internal void PreviewWheelPrize(int id){
            if(IsServer && ClearingFarm && !IsVictory && !IsPileResetting && (id==2 || id==4 || id==5))
                prizeQueue.Enqueue(id);
        }
#endif
        internal int WaitingPrizes => prizeQueue.Count;
        internal int LatestDraw { get; private set; }
        internal float DrawNoticeUntil { get; private set; }
        float nextPrizeReadyAt;
        RecoveryDrawPrize prizeActor;
        internal bool PrizePlaying => prizeActor || (prizeQueue.Count > 0 && Time.time < nextPrizeReadyAt);
        internal bool HasQueuedOrActivePrize => prizeActor || prizeQueue.Count>0;
        double nextSweep;
        internal const float NormalHandGrabInterval = .5f;
        internal const float ShovelStrokeInterval = .18f;
        readonly Dictionary<ulong, double> nextFarmHandGrab = new Dictionary<ulong, double>();
        internal bool CanGrabFarmHay(ulong client) =>
            !nextFarmHandGrab.TryGetValue(client, out var next) || NetworkTimeNow >= next;
        internal void RecordFarmHandGrab(ulong client) { EggGrab(client);
            nextFarmHandGrab[client] = NetworkTimeNow + NormalHandGrabInterval; }
        bool nearDrawShop;
        readonly List<int> sweepPieces = new List<int>();
        internal bool ClearingFarm => IsSpawned && IsServer && !IsCompetitive && RecoveryMarketFixtures.ReadyShop &&
            RecoveryMarketFixtures.ReadyShop.gameObject.scene == gameObject.scene;
        readonly HashSet<string> wheelSenders = new HashSet<string>(StringComparer.Ordinal);
        long activeWheelRevision, wheelReadyUtcMs;
        static LocalGameSettings WheelSettings => LocalPauseSettingsService.Instance?.Settings;
        internal static bool WheelUsesLikes => true;
        internal static int WheelGoal => 2000;
        const float PlayerHarvestWidthScale = 3f;
        internal const int ChestLikeGoal = 150;
        internal int ChestLikeProgress => eggChestLikes;
        internal int WheelProgress => likeRemainder;
        internal int WheelCooldown => (int)Math.Min(120,Math.Max(0,(wheelReadyUtcMs-DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+999)/1000));
        void SyncWheelRule()
        {
            long revision=2026112801L;
            if(activeWheelRevision==revision) return;
            activeWheelRevision=revision;
            drawCredits=0; likeRemainder=0; wheelSenders.Clear(); wheelHelp=false; LikeToastUntil=0;
            MarkRunDirty();
        }
        internal void RecordWheelGifter(string sender)
        {
            SyncWheelRule();
            if(WheelUsesLikes || string.IsNullOrWhiteSpace(sender) || !wheelSenders.Add(sender)) return;
            if(wheelSenders.Count>=WheelGoal){wheelSenders.Clear(); AwardWheelCredits(1);}
            MarkRunDirty();
        }
        void AwardWheelCredits(long earned)
        {
            if(earned<=0)return;
            drawCredits+=earned;LikeToastUntil=Time.unscaledTime+3;WheelMusic();
        }
        internal string WheelLockText(bool zh)
        {
            int seconds=WheelCooldown;
            if(seconds>0)return (zh?"转盘冷却中 ":"Wheel cooldown ")+$"{seconds/60:00}:{seconds%60:00}";
            if(WheelUsesLikes)return zh?$"点赞解锁：{likeRemainder} / {WheelGoal}":$"Likes to unlock: {likeRemainder} / {WheelGoal}";
            return zh?$"送礼观众：{wheelSenders.Count} / {WheelGoal} 人":$"Gift senders: {wheelSenders.Count} / {WheelGoal}";
        }
        internal int LikeRemainder => likeRemainder;
        internal long DrawCredits => drawCredits;

        internal bool RunningToWheel => drawCredits > 0 && RecoveryMarketFixtures.Lever && Time.time-spinAt >= 2.35f;
        internal float LikeToastUntil { get; private set; }
        internal bool AddEquipmentLikes(int count)
        {
            if (!ClearingFarm || count < 1) return false;

            long chestLikes=(long)eggChestLikes+count;
            long earned=chestLikes/ChestLikeGoal;
            if(earned>0){
                long extra=Math.Min(earned,MaxVisibleChests-waitingChests);
                waitingChests+=extra;
                naturalChests=Math.Min(naturalChests,(int)waitingChests);
                int refresh=(int)Math.Min(earned-extra,buriedChests.Count);
                for(int i=0;i<refresh;i++){
                    var oldest=buriedChests.Find(c=>c.fromLikes);
                    if(oldest==null)break;

                    buriedChests.Remove(oldest);
                    if(nearestChest==oldest)nearestChest=null;
                    Destroy(oldest.model.gameObject);

                }
                chestNoticeUntil=Time.unscaledTime+2;
                nextChestScan=0;
            }
            eggChestLikes=(int)(chestLikes%ChestLikeGoal);
            SyncWheelRule();
            if(WheelUsesLikes)
            {
                long total=(long)likeRemainder+count;
                AwardWheelCredits(total/WheelGoal);
                likeRemainder=(int)(total%WheelGoal);
            }


            

            MarkRunDirty();
            return true;
        }
        void RestoreClearing(NeedleRunSaveData save)
        {
            ResetFarmOpening();
            previousPileHay = -1;
            ClearHarvestTool();
            if (needleChest) Destroy(needleChest.gameObject);
            needleChest = null;
            farmHayCleared = save?.farmHayCleared ?? 0;
            clearingPoints = Math.Max(0, save?.clearingPoints ?? 0);
            clearingTier = Mathf.Clamp(save?.clearingUnlockedTier ?? 0,0,progressionTools.Length-1);
            ResetEggActivity();
            RestoreFarmNeedleChests(save);
            bool timedLayout=save?.timedDigChests==true;
            naturalChests=timedLayout ? save.naturalChestCount : 0;
            waitingChests=timedLayout ? save.waitingLikeChests : Mathf.Clamp((int)Math.Min(36,save?.waitingLikeChests??0)-(save?.naturalChestCount??0),0,6);
            visibleChestsToPlace=save?.visibleChestsInitialized==true ? Mathf.Clamp(save.visibleChestsPending,0,3) : 3;
            trackingChest=null;
            nextDigChest=Time.time+UnityEngine.Random.Range(10f,40f);
            chestNoticeUntil=0;
            eggChestLikes=Mathf.Clamp(save?.buriedChestLikeProgress ?? 0,0,ChestLikeGoal-1);
            foreach(var chest in buriedChests)if(chest.model)Destroy(chest.model.gameObject);
            buriedChests.Clear(); nearestChest=null; nextChestScan=0;
            if(save?.buriedChestSpots!=null)
                foreach(var spot in save.buriedChestSpots){
                    if(buriedChests.Count>=waitingChests || buriedChests.Count>=MaxVisibleChests)break;
                    if(!timedLayout && !spot.fromLikes)continue;
                    var position=spot.position;
                    if(!save.variedChestDepths && PhysicsHay!=null && PhysicsHay.HayDepth(position)>.86f)
                        position.y=Mathf.Min(position.y,ClearingSurface(position)-Mathf.Min(PhysicsHay.HayDepth(position),1.48f));
                    if(timedLayout || !TooCloseToChest(position))PlaceBuriedChest(position,spot.result,save.chestOriginsSaved ? spot.fromLikes : buriedChests.Count>=naturalChests,spot.tiltedCorner,spot.uncovered);
                }
            prizeQueue.Clear();
            nextPrizeReadyAt = DrawNoticeUntil = 0;
            LatestDraw = 0;
            drawCredits = Math.Max(0, save?.equipmentDrawCredits ?? 0);
            wheelHelp=false;spinAt=float.NegativeInfinity;
            if(save?.queuedDrawPrizes != null)
                foreach(int id in save.queuedDrawPrizes) {
                    if ((id == 1 || id == 3) && drawCredits < int.MaxValue) drawCredits++;
                    else if (Array.IndexOf(drawPool,id) >= 0) prizeQueue.Enqueue(id);
                }
            activeWheelRevision=2026112801L;
            wheelReadyUtcMs=Math.Max(0,save?.wheelReadyUtcMs ?? 0);
            wheelSenders.Clear();likeRemainder=0;
            if(save!=null && save.wheelRuleSaved && save.wheelRuleRevision==activeWheelRevision){
                if(WheelUsesLikes)likeRemainder=Mathf.Clamp(save.equipmentLikeRemainder,0,WheelGoal-1);
                else if(save.wheelGiftSenders!=null)foreach(var id in save.wheelGiftSenders)
                    if(!string.IsNullOrWhiteSpace(id))wheelSenders.Add(id);
            }else drawCredits=0;
            grantSlot = Mathf.Clamp((save?.clearingSlotPlusOne ?? 0)-1,-1,6);
            grantedTier = Mathf.Clamp((save?.clearingGrantPlusOne ?? 0)-1,-1,progressionTools.Length-1);
            lastOfferedTier = clearingTier;
            rental = 0;
        }
        const int MaxVisibleChests=36;
        bool TooCloseToChest(Vector3 spot){
            foreach(var chest in buriedChests){
                var delta=chest.model.position-spot;
                if(delta.x*delta.x+delta.z*delta.z<25f)return true;
            }
            return false;
        }
        float nextDigChest;
        BuriedLikeChest trackingChest;
        Vector3 trackedDirection, trackedContact;
        int lastChestDigFrame=-1;
        void UncoverTrackedChest(){
            trackingChest.uncovered=true;
            trackingChest=null;
            MarkRunDirty();
        }
        System.Collections.IEnumerator SlideChestToDigEdge(BuriedLikeChest chest,Vector3 edge){
            var model=chest.model;
            chest.sliding=true;
            Vector3 start=model.position;
            for(float elapsed=0;elapsed<.22f && model;elapsed+=Time.deltaTime){
                model.position=Vector3.Lerp(start,edge,Mathf.SmoothStep(0,1,elapsed/.22f));
                yield return null;
            }
            chest.sliding=false;
            if(model){model.position=edge;MarkRunDirty();}
        }
        float MinChestSurface(Vector3 p){
            float low=ClearingSurface(p);
            for(int i=0;i<4;i++)low=Mathf.Min(low,ClearingSurface(p+new Vector3((i&1)==0?-.58f:.58f,0,(i&2)==0?-.5f:.5f)));
            return low;
        }
        void TrackDigChest(ulong client,Vector3 contact){
            if(!ClearingFarm || IsVictory || IsPileResetting || PhysicsHay==null || client!=NetworkManager.LocalClientId ||
                !TryGetConnectedPlayerServer(client,out var player))return;
            var view=player.ServerViewRotation*Vector3.forward;
            var dir=Vector3.ProjectOnPlane(view,Vector3.up).normalized;
            if(trackingChest==null && (Time.time<nextDigChest || waitingChests>=MaxVisibleChests))return;
            if(lastChestDigFrame==Time.frameCount)return;
            lastChestDigFrame=Time.frameCount;
            var digOffset=contact-trackedContact;
            bool sameHoleFromAbove=view.y<-.7f && digOffset.y<=.4f &&
                Vector3.ProjectOnPlane(digOffset,Vector3.up).sqrMagnitude<2.25f*2.25f;
            if(trackingChest!=null && (sameHoleFromAbove ||
                (Vector3.Dot(dir,trackedDirection)>.82f && digOffset.sqrMagnitude<2.25f*2.25f))){
                var towardPlayer=Vector3.ProjectOnPlane(player.transform.position-contact,Vector3.up).normalized;
                var edge=contact+towardPlayer*.75f;
                float floor;
                edge.y=TerrainSandService.TryGetTerrainHeight(edge,out floor)?Mathf.Max(floor,contact.y-.42f):contact.y-.42f;
                var revealed=trackingChest;
                UncoverTrackedChest();
                StartCoroutine(SlideChestToDigEdge(revealed,edge));
                return;
            }
            for(int i=0;i<5;i++){
                var pos=contact+dir*(.35f+i*.32f);
                if(!PhysicsHay.TryCellAt(pos,out int x,out int z)||PhysicsHay.IsBlocked(z*PhysicsHay.Width+x))continue;
                float surface=ClearingSurface(pos);
                pos.y=Mathf.Min(MinChestSurface(pos)-1.04f,contact.y-.35f);
                pos.y=Mathf.Max(pos.y,surface-PhysicsHay.HayDepth(pos));
                if(pos.y<surface-PhysicsHay.HayDepth(pos) || buriedChests.Exists(c=>c!=trackingChest && (c.model.position-pos).sqrMagnitude<1.5f))continue;
                if(trackingChest==null){
                    PlaceBuriedChest(pos,RollChest(pos),false);
                    trackingChest=buriedChests[buriedChests.Count-1];naturalChests++;waitingChests++;
                    nextDigChest=Time.time+UnityEngine.Random.Range(10f,40f);
                }else{
                    trackingChest.model.position=pos;trackingChest.result=RollChest(pos);
                }
                trackedDirection=dir;trackedContact=contact;MarkRunDirty();break;
            }
        }
        int naturalChests;
        float chestNoticeUntil;
        long waitingChests;
        sealed class BuriedLikeChest {
            public Transform model;
            public bool fromLikes,tiltedCorner,uncovered,descending,sliding;
            public float fallSpeed;
            public Vector3[] baseOffsets;
            public int result;
        }
        readonly List<BuriedLikeChest> buriedChests=new List<BuriedLikeChest>();
        BuriedLikeChest nearestChest;
        float nextChestScan;
        void PlaceBuriedChest(Vector3 pos,int result,bool fromLikes,bool tiltedCorner=false,bool uncovered=false,bool airDrop=false,bool needleObjective=false){
            var model=new GameObject("Buried chest").transform;
            model.SetParent(transform,true);model.position=pos;
            Transform visual=model;
            if(airDrop){
                visual=new GameObject("Air drop").transform;
                visual.SetParent(model,false);
                var box=new GameObject("Chest mesh").transform;
                box.SetParent(visual,false);
                DressChest(box);
            }else DressChest(model);
            if(tiltedCorner)model.rotation=Quaternion.Euler(13,25,15);
            var mesh=model.GetComponentInChildren<MeshFilter>();
            var bounds=mesh.sharedMesh.bounds;
            var offsets=new Vector3[5];
            for(int i=0;i<offsets.Length;i++){
                var point=new Vector3(i==4?bounds.center.x:(i%2==0?bounds.min.x:bounds.max.x),
                    bounds.min.y,i==4?bounds.center.z:(i<2?bounds.min.z:bounds.max.z));
                offsets[i]=mesh.transform.TransformPoint(point)-pos;
            }
            var chest = new BuriedLikeChest { model = model, baseOffsets = offsets, fromLikes = fromLikes,
                tiltedCorner = tiltedCorner, uncovered = uncovered, result = Mathf.Clamp(result, 0, 2) };
            (needleObjective ? farmNeedleChests : buriedChests).Add(chest);
            if (needleObjective) model.gameObject.SetActive(uncovered);
            if (airDrop) StartCoroutine(LowerAirDrop(visual, chest));
        }
        System.Collections.IEnumerator LowerAirDrop(Transform visual,BuriedLikeChest chest){
            chest.descending=true;
            var canopy=RecoveryHayCourier.CreateCanopy(visual);
            var caption=new GameObject("Likes").AddComponent<TextMesh>();
            caption.transform.SetParent(visual,false);
            caption.transform.localPosition=Vector3.up*4f;
            caption.text="150 likes.";
            caption.anchor=TextAnchor.MiddleCenter;
            caption.fontSize=64;
            caption.characterSize=.09f;
            for(float t=0;t<2.5f && visual;t+=Time.deltaTime){
                visual.localPosition=Vector3.up*(9f*(1f-t/2.5f));
                if(Camera.main)caption.transform.rotation=Camera.main.transform.rotation;
                yield return null;
            }
            if(!visual)yield break;
            visual.localPosition=Vector3.zero;
            Destroy(canopy.gameObject);
            Destroy(caption.gameObject);
            chest.descending=false;
        }
        void SettleChest(BuriedLikeChest chest){
            if(chest.descending || chest.sliding)return;
            Vector3 pos=chest.model.position;
            float support=float.NegativeInfinity;
            foreach(var offset in chest.baseOffsets){
                var sample=pos+offset;
                float top=ClearingSurface(sample);
                if(!PhysicsHay.TryCellAt(sample,out _,out _) && TerrainSandService.TryGetTerrainHeight(sample,out float ground))top=ground;
                support=Mathf.Max(support,top-offset.y);
                if(support>=pos.y-.002f)break;
            }
            if(support>=pos.y-.002f){
                if(chest.fallSpeed>0f){chest.fallSpeed=0f;MarkRunDirty();}
                return;
            }
            if(chest==trackingChest)UncoverTrackedChest();
            chest.uncovered=true;
            float dt=Time.deltaTime;
            float gravity=Mathf.Abs(Physics.gravity.y);
            pos.y=Mathf.Max(support,pos.y-(chest.fallSpeed+.5f*gravity*dt)*dt);
            chest.fallSpeed+=gravity*dt;
            chest.model.position=pos;
            if(pos.y<=support){chest.fallSpeed=0f;MarkRunDirty();}
        }

        int RollChest(Vector3 pos){
                    float hayChance=.25f;
                    if(TryGetNeedleDebugWorldPosition(out var needle))
                        hayChance=Mathf.Lerp(.85f,.25f,Mathf.Clamp01(Vector3.Distance(pos+Vector3.up*.43f,needle)/(2*DomeRadius)));
            return UnityEngine.Random.value<hayChance?2:UnityEngine.Random.Range(0,2);
        }
        int visibleChestsToPlace;
        void PlaceVisibleChest(PhysicsPlayerController player){
            if(visibleChestsToPlace==0 || !player.AcceptGameplayInput || PhysicsHay==null || waitingChests>=MaxVisibleChests)return;
            bool first=visibleChestsToPlace==3;
            Vector3 pos;
            if(first){
                var direction=Vector3.ProjectOnPlane(player.ServerViewRotation*Vector3.forward,Vector3.up);
                if(direction.sqrMagnitude<.001f)direction=player.transform.forward;
                direction.Normalize();
                pos=default;
                bool found=false;
                float reach=Vector3.Distance(player.transform.position,DomeCenterWorld)+DomeRadius;
                for(float distance=1.8f;distance<=reach && !found;distance+=.6f){
                    for(int lane=0;lane<3 && !found;lane++){
                        float angle=lane==0?0:lane==1?-12:12;
                        pos=player.transform.position+Quaternion.AngleAxis(angle,Vector3.up)*direction*distance;
                        if(!PhysicsHay.TryCellAt(pos,out int x,out int z)||PhysicsHay.IsBlocked(z*PhysicsHay.Width+x)||PhysicsHay.HayDepth(pos)<1.2f)continue;
                        float baseY=float.PositiveInfinity;
                        bool supported=true;
                        for(int k=0;k<4;k++){
                            var corner=Quaternion.Euler(13,25,15)*new Vector3((k&1)==0?-.58f:.58f,.86f,(k&2)==0?-.5f:.5f);
                            var sample=pos+corner;
                            if(!PhysicsHay.TryCellAt(sample,out x,out z)||PhysicsHay.IsBlocked(z*PhysicsHay.Width+x)||PhysicsHay.HayDepth(sample)<1f){supported=false;break;}
                            baseY=Mathf.Min(baseY,ClearingSurface(sample)-corner.y);
                        }
                        if(supported){pos.y=baseY+.12f;found=true;}
                    }
                }
                if(!found)return;
            }else{
                var offset=UnityEngine.Random.insideUnitCircle*DomeRadius*.92f;
                pos=DomeCenterWorld+new Vector3(offset.x,0,offset.y);
                if(!PhysicsHay.TryCellAt(pos,out int x,out int z)||PhysicsHay.IsBlocked(z*PhysicsHay.Width+x)||PhysicsHay.HayDepth(pos)<.55f||TooCloseToChest(pos))return;
                pos.y=ClearingSurface(pos)-.34f;
            }
            PlaceBuriedChest(pos,RollChest(pos),false,first);
            visibleChestsToPlace--;naturalChests++;waitingChests++;MarkRunDirty();
        }
        internal const float FindInteractionRange = 3.5f;
        void TickLikeChest(PhysicsPlayerController player)
        {
            nearestChest = null;
            if (PhysicsHay == null) return;
            UpdateFarmNeedleChests();
            PlaceVisibleChest(player);
            if(Time.time>=nextChestScan && buriedChests.Count<Math.Min(MaxVisibleChests,waitingChests)){
                nextChestScan=Time.time+.04f;
                Vector2 offset = UnityEngine.Random.insideUnitCircle * 2f;
                Vector3 landing = player.transform.position + player.transform.forward * 4f + new Vector3(offset.x,0,offset.y);
                landing.y = ClearingSurface(landing);
                PlaceBuriedChest(landing,RollChest(landing),true,false,true,true);
            }

            foreach (var chest in buriedChests) SettleChest(chest);
            float nearest = FindInteractionRange * FindInteractionRange;
            if (player.AcceptGameplayInput && !player.IsCollapsed && Cursor.lockState == CursorLockMode.Locked)
            {
                foreach (var chest in buriedChests) ConsiderChest(chest, false);
                foreach (var chest in farmNeedleChests) ConsiderChest(chest, true);
            }

            void ConsiderChest(BuriedLikeChest chest, bool objective)
            {
                var position = chest.model.position;
                float distance = (player.transform.position - position).sqrMagnitude;
                if (chest.descending || distance >= nearest) return;
                bool exposed = chest.uncovered || (!objective &&
                    (!PhysicsHay.TryCellAt(position, out _, out _) ||
                     ClearingSurface(position) <= position.y + (chest.tiltedCorner ? 1.08f : .91f)));
                if (!exposed) return;
                nearest = distance;
                nearestChest = chest;
            }
            var keys=Keyboard.current;
            if(nearestChest==null || keys==null || !keys.eKey.wasPressedThisFrame)return;
            var opened=nearestChest;
            if(opened==trackingChest)trackingChest=null;
            nearestChest=null;chestInputFrame=Time.frameCount;
            if (farmNeedleChests.Remove(opened))
            {
                CollectFarmChestNeedle(opened);
                return;
            }
            var at=opened.model.position;if(!opened.uncovered && PhysicsHay.TryCellAt(at,out _,out _))at.y=Mathf.Max(at.y,ClearingSurface(at));
            if(!opened.fromLikes)naturalChests--;
            buriedChests.Remove(opened);waitingChests--;Destroy(opened.model.gameObject);
            MarkRunDirty();StartCoroutine(ShortChest(player,at,opened.result));
        }
        static Mesh chestStrawMesh;
        void ChestStrawBurst(Vector3 at,int count,float speed)
        {
            var effect=new GameObject("Chest straw spray");
            effect.transform.position=at+Vector3.up*.25f;
            var system=effect.AddComponent<ParticleSystem>();
            system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=system.main;
            main.loop=false;
            main.startLifetime=.85f;
            main.gravityModifier=.85f;
            var emission=system.emission;
            emission.enabled=false;
            var shape=system.shape;
            shape.enabled=false;
            var renderer=system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode=ParticleSystemRenderMode.Mesh;
            if(!chestStrawMesh) chestStrawMesh=RecoveryDroneSuction.BuildHandful();
            renderer.mesh=chestStrawMesh;
            renderer.sharedMaterial=RecoveryMarketFixtures.Finish("F9BF48");
            system.Play();
            for(int i=0;i<count;i++){
                float angle=i*2.4f;
                var velocity=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*speed*(.35f+.65f*(i%9)/8f);
                velocity.y=2f+(i%7)*.55f;
                system.Emit(new ParticleSystem.EmitParams{velocity=velocity,startSize=.33f+(i%3)*.12f,rotation=i*37f},1);
            }
            Destroy(effect,1.3f);
        }
        System.Collections.IEnumerator GrowChestHay(Vector3 at)
        {
            for(int i=0;i<7;i++){
                if(!ClearingFarm || IsVictory || IsPileResetting) yield break;
                float angle=i*2.4f;
                Vector3 spot=at+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*Mathf.Sqrt(i)*.55f;
                spot.y=ClearingSurface(spot);
                int added=AddGiftGroundHayServer(spot,800,800,out _,bundleEdge:1.1f,heapSpread:.8f,looseAsPile:true);
                if(added>0) ChestStrawBurst(spot,24,1.6f);
                Debug.Log("[LikeChest] growth="+added);
                yield return new WaitForSeconds(.12f);
            }
        }
        void CreditStrand(int logical)
        {
            // The pile delta already credits one point per removed strand.
            clearingPoints += Clearing.rarityPoints[(int)ResolveHayRarity(logical)] - 1;
        }
        void TickClearing()
        {
            if (harvestEquipped && (!ClearingFarm || IsPileResetting || IsVictory || rental != 0 || EquippedProgressionTier < 5 || Cursor.lockState != CursorLockMode.Locked)) ClearHarvestTool();
            if (!ClearingFarm || IsPileResetting)
            {
                previousPileHay = -1;
                return;
            }
            SyncWheelRule();
            SyncClearedHay();
            if (!TryGetConnectedPlayerServer(NetworkManager.LocalClientId, out var player)) return;
            if (!FarmNeedleChestMode && !IsBonusSearchLevel && !ObjectiveIsHay && Phase==HayRunPhase.NeedleExposed && IsNeedleStoredByAnyPlayerServer(networkNeedleLogicalIndex.Value))
                FinishClearingNeedle();
            if (IsVictory) {
                if (!IsBonusSearchLevel && !ObjectiveIsHay && !leavingClearingResult) ShowClearingResult(player);
                return;
            }
            if (TickFarmOpening(player)) return;
            player.EscapeSolidHayServer(this);
            EggControls(player);
            bool openingNeedleChest = nearNeedleChest = !FarmNeedleChestMode && TickNeedleChest(player);
            if (!openingNeedleChest) TickLikeChest(player);
            bool pickedNeedle = !FarmNeedleChestMode && !openingNeedleChest && UpdateClearingNeedle(player);
            ulong client = player.OwnerClientId;
            int index = FindPlayerToolStateIndex(client);
            if (index < 0) return;
            var state = networkPlayerTools[index];
            if (storedHayByClient.TryGetValue(client, out var bags))
            {
                for (int i = 0; i < bags.Length; i++)
                {
                    var bag = bags[i];
                    if (bag == null || bag.Count == 0) continue;
                    int consumed = bag.RemoveAll(id => {
                        if (IsNeedleLogical(id)) return false;
                        CreditStrand(id);
                        return true;
                    });
                    if (consumed == 0) continue;
                    state.SetStoredHay(i, bag.Count);
                    networkLooseHay.Value = Mathf.Max(0, networkLooseHay.Value - consumed);
                    networkPlayerTools[index] = state;
                }
            }
            while (clearingTier < progressionTools.Length - 1 && clearingPoints >= Clearing.cumulativeThresholds[clearingTier]) {
                clearingTier++;
                MarkRunDirty();
            }
            int desiredTier=EquippedProgressionTier;
            if ((grantedTier != desiredTier || grantSlot<0 || state.GetSlot(grantSlot)!=progressionTools[desiredTier]) && rental == 0)
            {
                int slot = grantSlot;
                if (slot < 0 || grantedTier < 0 || state.GetSlot(slot) != progressionTools[grantedTier] || state.GetStoredHay(slot) != 0)
                    slot = FindFreeToolSlot(state);
                if (slot >= 0) {
                    state.SetSlot(slot, progressionTools[desiredTier]);
                    state.SelectedSlot = (byte)slot;
                    networkPlayerTools[index] = state;
                    if (desiredTier > lastOfferedTier && desiredTier > 0) {
                        unlockTier = desiredTier;
                        unlockAt = Time.time;
                    }
                    grantSlot = slot;
                    grantedTier = desiredTier;
                    lastOfferedTier=clearingTier;
                }
            }
            if(grantedTier==clearingTier)lastOfferedTier=clearingTier;
            if (rental == 0 && grantSlot >= 0 && state.GetSlot(grantSlot) == progressionTools[desiredTier] && state.SelectedSlot != grantSlot)
            {
                state.SelectedSlot = (byte)grantSlot;
                networkPlayerTools[index] = state;
            }
            nearDrawShop = RecoveryMarketFixtures.Lever && Vector3.Distance(player.transform.position, RecoveryMarketFixtures.DrawStand) <= 2.5f;
            long available=WheelCooldown==0 || RunningToWheel ? 1 : 0;
            RecoveryMarketFixtures.UpdateMachine(available);
            RecoveryMarketFixtures.UpdatePrompt(nearDrawShop,available,rental,RunningToWheel);
            if (rental != 0 && !prizeActor) rental = 0;
            if (Cursor.lockState != CursorLockMode.Locked || Time.timeScale <= 0 || player.IsCollapsed) return;
#if UNITY_EDITOR
            if (Keyboard.current != null && Keyboard.current.yKey.wasPressedThisFrame) {
                AddEquipmentLikes(Clearing.likesPerDraw);
            }
#endif
            var keys=Keyboard.current;
            bool free=WheelCooldown==0 && Time.time-spinAt>=2.35f && !pickedNeedle;
            wheelHelp=free && nearDrawShop && !RunningToWheel;
            if(!pickedNeedle && nearDrawShop && (RunningToWheel || (wheelHelp && keys!=null && keys.eKey.wasPressedThisFrame))){
                if(RunningToWheel) drawCredits--;
                else wheelReadyUtcMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+120000;
                wheelHelp=false;spinAt=Time.time;WheelMusic();
                LatestDraw = RecoveryMarketFixtures.RandomPrize();
                if (!prizeActor && prizeQueue.Count == 0)
                    nextPrizeReadyAt = Time.time + RecoveryMarketFixtures.SpinSeconds;
                prizeQueue.Enqueue(LatestDraw);
                DrawNoticeUntil = Time.time + RecoveryMarketFixtures.NoticeSeconds;
                RecoveryMarketFixtures.StartSpin(LatestDraw);
                MarkRunDirty();
            }
            if (!prizeActor && prizeQueue.Count>0 && Time.time >= nextPrizeReadyAt && RecoveryGiftPanel.CanStartDrawPrize){
                rental=prizeQueue.Dequeue();
                if(rental==5){StartCoroutine(DropPrizeBale(player));nextPrizeReadyAt=Time.time+1f;}
                else prizeActor=RecoveryDrawPrize.Begin(this,player,rental);
                MarkRunDirty();
            }
            if (prizeActor) return;
            bool standard = grantSlot >= 0 && state.SelectedSlot == grantSlot && grantedTier >= 0 && state.GetSlot(grantSlot) == progressionTools[grantedTier];
            if (standard && grantedTier >= 5) {
                TickHarvestTool(player, progressionTools[grantedTier]);
                return;
            }
            var sweep = global::RecoveryRapidSweep.Powered;
            bool rapid = standard && grantedTier > 0 && sweep && sweep.Playing && sweep.gameObject == player.gameObject;
            if (!standard || NetworkTimeNow < nextSweep || (!rapid && (Mouse.current == null || !Mouse.current.leftButton.isPressed))) return;
            // Finish the visible swing before another shovel hit can restart it.
            if (progressionTools[grantedTier] == HayTool.Shovel && ToolStrokePhase < 1f) return;
            int tier = grantedTier;
            HayTool tool = progressionTools[tier];
            int power = tool switch { HayTool.Bucket => 560, HayTool.Shovel => 720, HayTool.Blower => 1440, HayTool.Hands => StandardFarmHandCut, _ => 6 << (tier + (tier > 0 ? 1 : 0)) };
            if (rapid) power *= 2;
            float radius = PlayerHarvestWidthScale * (tool == HayTool.Bucket ? 1.05f : .34f + .32f * tier);
            float reach = 3.8f + tier * tier * .75f;
            toolStrokeInterval = tool switch {
                HayTool.Hands => NormalHandGrabInterval,
                HayTool.Shovel => ShovelStrokeInterval,
                _ => .28f - .035f*tier
            };
            if (rapid) toolStrokeInterval *= .42f;
            toolStrokeAt = Time.time;
            nextSweep = NetworkTimeNow + toolStrokeInterval;
            var ray = new Ray(player.ServerEyePosition, player.ServerViewRotation * Vector3.forward);
            if (tool == HayTool.Hands && (!CanGrabFarmHay(client) || (player.ViewCamera &&
                TryRapidSweepContact(player.ViewCamera.ViewportPointToRay(new Vector3(.5f,.5f)), out _)))) return;
            if (tool == HayTool.Laser) {
                FireClearingLaser(player, ray, rapid ? sweep : null);
                return;
            }
            bool hit=TryResolveAimedStrand(ray,reach,out var contact,out _,ignoredRoot:player.transform,ignoreLooseHay:true,extendedToolRange:true);
            if(tool==HayTool.Blower){
                if(!hit)return;
                Vector3 start=contact.Root;
                Vector3 outward=Vector3.ProjectOnPlane(ray.direction,Vector3.up);
                outward=outward.sqrMagnitude<.01f ? player.transform.forward : outward.normalized;
                Vector3 end=start+ray.direction*1.4f;
                int blown=UsesPhysicsPile ? BlowSurfaceHayServer(start,ray.direction,client,power,radius,outward*10f+Vector3.up*5f)
                    : RemoveHayCapsuleServer(start,end,radius,client);
                if(blown>0){
                    TrackDigChest(client,start);
                    global::RecoveryFarmTools.Impact(start,outward,tool,blown);
                    if(rapid && sweep.GiftSender!=null)sweep.GiftSender.Removed+=blown;
                }
                return;
            }
            if(!hit)return;
            sweepPieces.Clear();
            RemoveAimedManualPatchServer(ray,contact,power,(.45f + tier * tier * .20f),radius,sweepPieces);
            foreach (int piece in sweepPieces) {
                if (IsNeedleLogical(piece)) {
                    var needle = new List<int>{piece};
                    if (grantSlot >= 0) StoreRemovedHayInSlotServer(client,index,grantSlot,needle,false);
                } else CreditStrand(piece);
            }
            if (sweepPieces.Count > 0) {
                TrackDigChest(client,contact.Midpoint);
                if (tool == HayTool.Hands) RecordFarmHandGrab(client);
                if (rapid) RapidToolImpact(sweep,player,contact.Midpoint,sweepPieces.Count);
                if (tool == HayTool.Shovel) {
                    ShovelContact = contact.Midpoint;
                    ShovelHitSequence++;
                } else global::RecoveryFarmTools.Impact(contact.Midpoint,ray.direction,tool,sweepPieces.Count);
                PlayHandHayPickupFeedbackRpc(client, contact.Midpoint, contact.Direction, .3f,.05f,0);
                MarkRunDirty();
            }
        }
        void FireClearingLaser(PhysicsPlayerController player, Ray ray, global::RecoveryRapidSweep sweep)
        {
            const float range = 32f;
            int budget = sweep ? 3600 : 1800;
            LaserUntil = Time.time + .16f;
            LaserEnd = ray.GetPoint(range);
            Vector3 contact;
            int burned;
            if (UsesPhysicsPile) {
                if (!TryRaycastUnobstructedPhysicsHay(ray, range, player.transform, true, true, out contact, out _)) return;
                LaserEnd = contact;
                if (!IsServer || !IsSpawned || IsVictory || IsPileResetting || saveRecoveryRequired || restoringRun) return;
                burned = BlastPhysicsHayServer(contact, contact + ray.direction * 1.25f, 2.6f * PlayerHarvestWidthScale, budget, loosen: false);
            } else {
                if (!TryResolveAimedStrand(ray, range, out var strand, out _, ignoredRoot: player.transform, ignoreLooseHay: true, extendedToolRange: true)) return;
                LaserEnd = strand.Midpoint;
                burned = BurnHarvestPatch(ray, budget, out contact, 2.6f * PlayerHarvestWidthScale);
            }
            if (burned <= 0) return;
            TrackDigChest(player.OwnerClientId,contact);
            LaserEnd = contact;
            if (sweep) RapidToolImpact(sweep, player, contact, burned);
            global::RecoveryFarmTools.Impact(contact, ray.direction, HayTool.Laser, burned);
            MarkRunDirty();
        }

        void RapidToolImpact(global::RecoveryRapidSweep sweep, PhysicsPlayerController player, Vector3 point,int removed)
        {
            if(sweep.GiftSender!=null) sweep.GiftSender.Removed+=removed;
            HayPullFeel.RapidSpray(player,point,Time.frameCount%2==0?1:-1);
        }
        internal bool UsesProgressionModel(PhysicsPlayerController player, HayTool tool)
        {
            return player && player.IsOwner && ClearingFarm && rental == 0 && grantedTier > 0 &&
                tool == progressionTools[grantedTier];
        }

        Transform needleChest;
        bool nearNeedleChest;

        bool NeedsNeedleChest()
        {
            if (!ClearingFarm || ObjectiveIsHay || IsBonusSearchLevel ||
                Phase != HayRunPhase.NeedleExposed || NeedleLogicalIndex < 0 ||
                IsNeedleStoredByAnyPlayerServer(NeedleLogicalIndex)) return false;
            foreach (var drop in networkToolDrops)
                if (drop.Tool == HayTool.Needle) return false;
            foreach (var pickup in promotedHayPiecePool)
                if (pickup && pickup.IsSpawned && pickup.IsNeedle) return false;
            return true;
        }

        bool TryLocateNeedleChest(out Vector3 position)
        {
            if (PhysicsHay != null && PhysicsHay.TryGetMarker(NeedleLogicalIndex, out var marker))
            {
                position = PhysicsHay.MarkerPosition(in marker);
                return true;
            }
            return physicsIdPositions.TryGetValue(NeedleLogicalIndex, out position);
        }

        bool TickNeedleChest(PhysicsPlayerController player)
        {
            if (!NeedsNeedleChest())
            {
                if (needleChest) Destroy(needleChest.gameObject);
                needleChest = null;
                return false;
            }
            if (!needleChest)
            {
                if (!TryLocateNeedleChest(out Vector3 position)) return false;
                position.y = ClearingSurface(position);
                needleChest = new GameObject("Needle treasure chest").transform;
                needleChest.SetParent(transform, true);
                needleChest.position = position;
                DressChest(needleChest);
            }
            bool nearby = player.AcceptGameplayInput && !player.IsCollapsed &&
                Cursor.lockState == CursorLockMode.Locked &&
                Vector3.Distance(player.transform.position, needleChest.position) <= FindInteractionRange;
            if (!nearby) return false;
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame &&
                ReplaceLostNeedleServer(NeedleLogicalIndex, 0, new Pose(needleChest.position + Vector3.up * .45f, Quaternion.identity)))
            {
                Destroy(needleChest.gameObject);
                needleChest = null;
                nextNeedleLocatorScan = 0f;
            }
            return true;
        }

        Component clearingNeedle;
        bool nearClearingNeedle;
        float nextNeedleLocatorScan;

        bool UpdateClearingNeedle(PhysicsPlayerController player)
        {
            if (Phase != HayRunPhase.NeedleExposed || ObjectiveIsHay)
            {
                ClearNeedleLocator();
                return false;
            }
            if (Time.unscaledTime >= nextNeedleLocatorScan)
            {
                nextNeedleLocatorScan = Time.unscaledTime + .18f;
                Component nearest = null;
                float best = float.PositiveInfinity;
                void Consider(Component item)
                {
                    float distance = (player.transform.position-item.transform.position).sqrMagnitude;
                    if (distance < best) { best=distance; nearest=item; }
                }
                foreach(var item in activeWorldTools)
                    if(item && item.IsSpawned && !item.IsHeld && item.Tool==HayTool.Needle) Consider(item);
                foreach(var piece in promotedHayPiecePool)
                    if(piece && piece.IsSpawned && piece.IsNeedle && piece.IsWorldPickup && !piece.IsHeld) Consider(piece);
                clearingNeedle=nearest;
            }
            if (!clearingNeedle) { ClearNeedleLocator(); return false; }
            nearClearingNeedle=player.AcceptGameplayInput && !player.IsCollapsed &&
                Vector3.Distance(player.transform.position,clearingNeedle.transform.position)<=FindInteractionRange;
            if(!nearClearingNeedle || Keyboard.current==null || !Keyboard.current.eKey.wasPressedThisFrame) return false;
            bool collected=clearingNeedle is HayInventoryWorldItem tool
                ? TryCollectWorldToolServer(player.OwnerClientId,tool,out _)
                : TryCollectNeedleServer(player.OwnerClientId,(HayPiecePickup)clearingNeedle,out _);
            if(collected) ClearNeedleLocator();
            return collected;
        }
        GameObject clearingResult;
        internal bool ShowingClearingResult => clearingResult && clearingResult.activeSelf;
        bool leavingClearingResult;
        Button pressedResultChoice;
        string resultLanguage;
        enum FarmMessage { Found, Next, Menu, Pickup, Unlocked }
        static readonly Dictionary<string,string[]> FarmMessages=new Dictionary<string,string[]> {
            {"en",new[]{"Needle found!","Find the next needle","Return to main menu","Pick up needle","Unlocked"}},
            {"zh-Hans",new[]{"找到针了！","再找下一根针","回到主菜单","拾取针","已解锁"}},
            {"zh-Hant",new[]{"找到針了！","再找下一根針","回到主選單","撿起針","已解鎖"}},
            {"ru",new[]{"Игла найдена!","Найти следующую иглу","В главное меню","Поднять иглу","Разблокировано"}},
            {"es",new[]{"¡Aguja encontrada!","Buscar la siguiente aguja","Volver al menú principal","Recoger la aguja","Desbloqueado"}},
            {"es-419",new[]{"¡Encontraste la aguja!","Buscar la siguiente aguja","Volver al menú principal","Recoger la aguja","Desbloqueado"}},
            {"pt-BR",new[]{"Você achou a agulha!","Procurar a próxima agulha","Voltar ao menu principal","Pegar a agulha","Desbloqueado"}},
            {"pt-PT",new[]{"Encontraste a agulha!","Procurar a próxima agulha","Voltar ao menu principal","Apanhar a agulha","Desbloqueado"}},
            {"de",new[]{"Nadel gefunden!","Nächste Nadel suchen","Zurück zum Hauptmenü","Nadel aufheben","Freigeschaltet"}},
            {"ja",new[]{"針を発見！","次の針を探す","メインメニューに戻る","針を拾う","装備解放"}},
            {"fr",new[]{"Aiguille trouvée !","Chercher la prochaine aiguille","Retour au menu principal","Ramasser l’aiguille","Débloqué"}},
            {"pl",new[]{"Znaleziono igłę!","Szukaj następnej igły","Wróć do menu głównego","Podnieś igłę","Odblokowano"}},
            {"ko",new[]{"바늘을 찾았어요!","다음 바늘 찾기","메인 메뉴로 돌아가기","바늘 줍기","장비 잠금 해제"}},
            {"tr",new[]{"İğne bulundu!","Sıradaki iğneyi ara","Ana menüye dön","İğneyi al","Kilit açıldı"}},
            {"uk",new[]{"Голку знайдено!","Шукати наступну голку","До головного меню","Підняти голку","Розблоковано"}},
            {"it",new[]{"Ago trovato!","Cerca il prossimo ago","Torna al menu principale","Raccogli l’ago","Sbloccato"}},
            {"th",new[]{"เจอเข็มแล้ว!","ค้นหาเข็มเล่มถัดไป","กลับไปเมนูหลัก","เก็บเข็ม","ปลดล็อกแล้ว"}},
            {"cs",new[]{"Jehla nalezena!","Hledat další jehlu","Zpět do hlavní nabídky","Zvednout jehlu","Odemčeno"}},
            {"hu",new[]{"Megvan a tű!","Következő tű keresése","Vissza a főmenübe","Tű felvétele","Feloldva"}},
            {"nl",new[]{"Naald gevonden!","Zoek de volgende naald","Terug naar het hoofdmenu","Naald oppakken","Ontgrendeld"}},
            {"vi",new[]{"Đã tìm thấy kim!","Tìm cây kim tiếp theo","Về menu chính","Nhặt kim","Đã mở khóa"}},
            {"da",new[]{"Nålen er fundet!","Find den næste nål","Tilbage til hovedmenuen","Saml nålen op","Låst op"}},
            {"no",new[]{"Nålen er funnet!","Finn neste nål","Tilbake til hovedmenyen","Plukk opp nålen","Låst opp"}},
            {"sv",new[]{"Nålen är hittad!","Leta efter nästa nål","Till huvudmenyn","Plocka upp nålen","Upplåst"}},
            {"fi",new[]{"Neula löytyi!","Etsi seuraava neula","Palaa päävalikkoon","Poimi neula","Avattu"}},
            {"ro",new[]{"Ai găsit acul!","Caută următorul ac","Înapoi la meniul principal","Ridică acul","Deblocat"}},
            {"bg",new[]{"Иглата е намерена!","Потърси следващата игла","Към главното меню","Вземи иглата","Отключено"}},
            {"el",new[]{"Βρέθηκε η βελόνα!","Βρες την επόμενη βελόνα","Επιστροφή στο κύριο μενού","Σήκωσε τη βελόνα","Ξεκλειδώθηκε"}},
            {"id",new[]{"Jarum ditemukan!","Cari jarum berikutnya","Kembali ke menu utama","Ambil jarum","Terbuka"}},
            {"ms",new[]{"Jarum ditemui!","Cari jarum seterusnya","Kembali ke menu utama","Ambil jarum","Dibuka"}},
            {"ar",new[]{"عُثر على الإبرة!","ابحث عن الإبرة التالية","العودة إلى القائمة الرئيسية","التقط الإبرة","تم فتح المعدّة"}},
            {"az",new[]{"İynə tapıldı!","Növbəti iynəni axtar","Əsas menyuya qayıt","İynəni götür","Kilid açıldı"}},
            {"my",new[]{"အပ်ကို တွေ့ပြီ။","နောက်ထပ်အပ်ကို ရှာမယ်","ပင်မမီနူးသို့ ပြန်သွားမယ်","အပ်ကို ကောက်ယူပါ","အသုံးပြုနိုင်ပါပြီ"}},
            {"he",new[]{"המחט נמצאה!","חיפוש המחט הבאה","חזרה לתפריט הראשי","להרים את המחט","הציוד נפתח"}},
            {"hr",new[]{"Igla je pronađena!","Potraži sljedeću iglu","Povratak na glavni izbornik","Podigni iglu","Otključano"}},
        };
        static string FarmText(FarmMessage message){
            string code=GameLocalization.CurrentCode;
            var row=FarmMessages.TryGetValue(code,out var localized)?localized:FarmMessages["en"];
            return GameLocalizationSupplement.ForDisplay(row[(int)message],code);
        }
        static Texture2D clearingResultArt;

        void FinishClearingNeedle()
        {
            RecoveryGiftLeaderboard.Snapshot(this);
            networkCompletedElapsedSeconds.Value=ElapsedSeconds;
            networkPhase.Value=HayRunPhase.Victory;
            ClearNeedleLocator();
            MarkRunDirty();
        }

        void ShowClearingResult(PhysicsPlayerController player)
        {
            if(clearingResult && resultLanguage!=GameLocalization.CurrentCode){
                clearingResult.SetActive(false);Destroy(clearingResult);clearingResult=null;pressedResultChoice=null;
            }
            if(clearingResult){
                var mouse=Mouse.current;
                if(mouse!=null && (mouse.leftButton.wasPressedThisFrame || mouse.leftButton.wasReleasedThisFrame)){
                    var point=mouse.position.ReadValue();
                    Button hovered=null;
                    foreach(var b in clearingResult.GetComponentsInChildren<Button>())
                        if(RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform,point))hovered=b;
                    if(mouse.leftButton.wasPressedThisFrame)pressedResultChoice=hovered;
                    if(mouse.leftButton.wasReleasedThisFrame){
                        var pressed=pressedResultChoice;
                        pressedResultChoice=null;
                        if(pressed && pressed==hovered)pressed.onClick.Invoke();
                    }
                }
                return;
            }
            player.SetMenuInputMode(true);
            clearingResult=new GameObject("Needle found result",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            clearingResult.transform.SetParent(transform,false);
            var canvas=clearingResult.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=32760;
            var scaler=clearingResult.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);
            scaler.matchWidthOrHeight=.5f;
            RectTransform Region(string name,float x,float y,float w,float h){
                var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(clearingResult.transform,false);
                r.anchorMin=new Vector2(x,y);r.anchorMax=new Vector2(x+w,y+h);
                r.offsetMin=r.offsetMax=Vector2.zero;
                return r;
            }
            if(!clearingResultArt){
                var path=Path.Combine(Application.streamingAssetsPath,"WorkshopHud","needle-treasury.png");
                if(File.Exists(path)){
                    clearingResultArt=new Texture2D(2,2,TextureFormat.RGB24,false);
                    clearingResultArt.LoadImage(File.ReadAllBytes(path),true);
                }
            }
            var backdrop=Region("Winter hayfield",0,0,1,1).gameObject.AddComponent<RawImage>();
            backdrop.texture=clearingResultArt;
            if(!clearingResultArt)backdrop.color=new Color(.025f,.15f,.17f);
            resultLanguage=GameLocalization.CurrentCode;
            var menuView=UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>();
            var menuLabel=menuView?.SettingsButtonTemplate("main_journal")?.GetComponentInChildren<TMPro.TMP_Text>(true);
            if(!menuLabel)menuLabel=menuView?.SettingsButtonTemplate("settings")?.GetComponentInChildren<TMPro.TMP_Text>(true);
            RecoveryGiftLeaderboard.BuildResultUi(this, clearingResult.transform, menuLabel);
            void Caption(RectTransform r,string value,int size,Color tint){
                var t=new GameObject("Caption",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI)).GetComponent<TMPro.TextMeshProUGUI>();
                t.rectTransform.SetParent(r,false);t.rectTransform.anchorMin=Vector2.zero;t.rectTransform.anchorMax=Vector2.one;
                t.rectTransform.offsetMin=new Vector2(8,2);t.rectTransform.offsetMax=new Vector2(-8,-2);
                if(menuLabel){t.font=menuLabel.font;t.fontSharedMaterial=menuLabel.fontSharedMaterial;t.fontStyle=menuLabel.fontStyle;}
                t.fontSize=size;t.enableAutoSizing=true;t.fontSizeMin=12;t.fontSizeMax=size;
                t.alignment=TMPro.TextAlignmentOptions.Center;t.color=tint;t.raycastTarget=false;t.text=value;
            }
            void Choice(string name,string label,float y,Color fill,Color ink,UnityEngine.Events.UnityAction action){
                var r=Region(name,.32f,y,.36f,.09f);
                var bg=r.gameObject.AddComponent<Image>();bg.color=fill;
                var button=r.gameObject.AddComponent<Button>();button.targetGraphic=bg;button.onClick.AddListener(action);
                if(name=="Next needle" && fieldGuide != null && fieldGuide.Count>=NeedleTypeCatalog.Count)button.interactable=false;
                Caption(r,label,30,ink);
            }
            Caption(Region("Victory title",.2f,.85f,.6f,.12f),FarmText(FarmMessage.Found),66,new Color(1,.94f,.76f));
            bool narrowResult = Screen.width < Screen.height * 1.35f;
            var preview=Region("Rotating needle",.28f,narrowResult ? .51f : .405f,.44f,narrowResult ? .33f : .46f).gameObject.AddComponent<RawImage>();
            preview.raycastTarget=false;
            preview.gameObject.AddComponent<RotatingResultNeedle>().Show(preview,fieldGuide != null ? fieldGuide.LatestType : 0);
            if (fieldGuide != null && fieldGuide.LatestType >= 0) {
                int type = fieldGuide.LatestType;
                Caption(Region("Needle name",.25f,narrowResult ? .465f : .32f,.5f,.06f), NeedleTypeCatalog.Name(type),32,Color.white);
                Caption(Region("Collection progress",.3f,narrowResult ? .43f : .27f,.4f,.05f), fieldGuide.Count + "/" + NeedleTypeCatalog.Count,24,new Color(1,.86f,.54f));
            }
            Choice("Next needle",FarmText(FarmMessage.Next),.155f,new Color(1,.77f,.32f),new Color(.16f,.13f,.08f),()=>{
                if(!IsVictory || leavingClearingResult || (fieldGuide != null && fieldGuide.Count>=NeedleTypeCatalog.Count))return;
                networkLayoutSeed.Value=UnityEngine.Random.Range(1,int.MaxValue);
                previousPileHay=-1;
                ResetAfterNeedleSoldServer();
                RecoveryGiftLeaderboard.BeginRound(this);
                player.ResetToSpawnServer("next needle");
                player.SetMenuInputMode(false);
                Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
                clearingResult.SetActive(false);Destroy(clearingResult);clearingResult=null;
            });
            Choice("Main menu",FarmText(FarmMessage.Menu),.045f,new Color(.08f,.27f,.30f),Color.white,()=>{
                if(leavingClearingResult)return;
                leavingClearingResult=true;
                ExitCompletedSessionLocal();
            });
        }
        static Material needleLineMaterial;
        static Material NeedleHighlightMaterial()
        {
            if(!needleLineMaterial){
                var shader=Shader.Find("Hidden/Internal-Colored");
                needleLineMaterial=new Material(shader ? shader : Shader.Find("Sprites/Default"));
                needleLineMaterial.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Overlay;
                if(needleLineMaterial.HasProperty("_ZTest"))
                    needleLineMaterial.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.Always);
                if(needleLineMaterial.HasProperty("_ZWrite"))needleLineMaterial.SetInt("_ZWrite",0);
            }
            return needleLineMaterial;
        }
        void ClearNeedleLocator()
        {
            clearingNeedle=null; nearClearingNeedle=false;
        }
        static Texture2D workshopIcons;
        static bool triedWorkshopIcons;
        static Texture2D WorkshopIcons() {
            if(triedWorkshopIcons) return workshopIcons;
            triedWorkshopIcons=true;
            string plateFile=Path.Combine(Application.streamingAssetsPath,"WorkshopHud","unlock.png");
            if(File.Exists(plateFile)){
                unlockPlate=new Texture2D(2,2,TextureFormat.RGBA32,false);
                unlockPlate.LoadImage(File.ReadAllBytes(plateFile),true);
            }
            string file=Path.Combine(Application.streamingAssetsPath,"WorkshopHud","equipment.png");
            if(File.Exists(file)) {
                var atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(atlas.LoadImage(File.ReadAllBytes(file),true)) workshopIcons=atlas;
                else UnityEngine.Object.Destroy(atlas);
            }
            return workshopIcons;
        }

        internal float ClearingSurface(Vector3 at) => PhysicsHay != null ? PhysicsHay.SurfaceHeight(at) : at.y;
        internal long ClearingScore => clearingPoints;
        internal int ActiveRental => rental;
        // Short equipment captions for the narrow milestone rail, in progression order.
        static readonly Dictionary<string,string[]> RailNames=new Dictionary<string,string[]> {
            {"en",new[]{"Hands","Bucket","Shovel","Blower","Laser"}},
            {"zh-Hans",new[]{"徒手","水桶","铁铲","吹叶机","激光工具"}},
            {"zh-Hant",new[]{"徒手","水桶","鐵鏟","吹葉機","雷射工具"}},
            {"ru",new[]{"Руки","Ведро","Лопата","Воздуходувка","Лазер"}},
            {"es",new[]{"Manos","Cubo","Pala","Soplador","Láser"}},
            {"es-419",new[]{"Manos","Balde","Pala","Soplador","Láser"}},
            {"pt-BR",new[]{"Mãos","Balde","Pá","Soprador","Laser"}},
            {"pt-PT",new[]{"Mãos","Balde","Pá","Soprador","Laser"}},
            {"de",new[]{"Hände","Eimer","Schaufel","Laubbläser","Laser"}},
            {"ja",new[]{"素手","バケツ","シャベル","ブロワー","レーザー"}},
            {"fr",new[]{"Mains","Seau","Pelle","Souffleur","Laser"}},
            {"pl",new[]{"Ręce","Wiadro","Łopata","Dmuchawa","Laser"}},
            {"ko",new[]{"맨손","양동이","삽","송풍기","레이저"}},
            {"tr",new[]{"Çıplak el","Kova","Kürek","Üfleyici","Lazer"}},
            {"uk",new[]{"Руки","Відро","Лопата","Повітродувка","Лазер"}},
            {"it",new[]{"Mani","Secchio","Pala","Soffiatore","Laser"}},
            {"th",new[]{"มือเปล่า","ถังน้ำ","พลั่ว","เครื่องเป่าใบไม้","เลเซอร์"}},
            {"cs",new[]{"Ruce","Kbelík","Lopata","Fukar","Laser"}},
            {"hu",new[]{"Puszta kéz","Vödör","Lapát","Lombfúvó","Lézer"}},
            {"nl",new[]{"Handen","Emmer","Schep","Bladblazer","Laser"}},
            {"vi",new[]{"Tay không","Xô","Xẻng","Máy thổi lá","Laser"}},
            {"da",new[]{"Hænder","Spand","Skovl","Løvblæser","Laser"}},
            {"no",new[]{"Hender","Bøtte","Spade","Løvblåser","Laser"}},
            {"sv",new[]{"Händer","Hink","Spade","Lövblås","Laser"}},
            {"fi",new[]{"Kädet","Ämpäri","Lapio","Lehtipuhallin","Laser"}},
            {"ro",new[]{"Mâini","Găleată","Lopată","Suflantă","Laser"}},
            {"bg",new[]{"Ръце","Кофа","Лопата","Духалка","Лазер"}},
            {"el",new[]{"Χέρια","Κουβάς","Φτυάρι","Φυσητήρας","Λέιζερ"}},
            {"id",new[]{"Tangan","Ember","Sekop","Peniup daun","Laser"}},
            {"ms",new[]{"Tangan","Baldi","Penyodok","Peniup daun","Laser"}},
            {"ar",new[]{"اليدان","دلو","مجرفة","منفاخ أوراق","ليزر"}},
            {"az",new[]{"Əllər","Vedrə","Kürək","Yarpaq üfürən","Lazer"}},
            {"my",new[]{"လက်ဗလာ","ရေပုံး","ဂေါ်ပြား","ရွက်မှုတ်စက်","လေဆာ"}},
            {"he",new[]{"ידיים","דלי","את חפירה","מפוח עלים","לייזר"}},
            {"hr",new[]{"Ruke","Kanta","Lopata","Puhalo","Laser"}}
        };
        static readonly Dictionary<string,Font> RailFonts=new Dictionary<string,Font>();
        static Font RailFont(string code) => code=="en" ? GUI.skin.font : FarmFont(code);
        static Font FarmFont(string code) {
            string family=code switch {
                "zh-Hans"=>"Microsoft YaHei", "zh-Hant"=>"Microsoft JhengHei",
                "ja"=>"Yu Gothic UI", "ko"=>"Malgun Gothic", "th"=>"Leelawadee UI",
                "en"=>"Segoe UI", _=>GameLocalizationSupplement.OsFontName(code) ?? "Segoe UI"
            };

            if(!RailFonts.TryGetValue(family,out var font))
                RailFonts[family]=font=Font.CreateDynamicFontFromOSFont(family,24);
            return font;
        }
        static string ToolCaption(string[] names,int tier,string code) =>
            tier < 5 ? names[tier] : tier == 5 ? (code=="zh-Hans"?"旋风收草机":code=="zh-Hant"?"旋風收草機":"Cyclone Collector") :
            (code=="zh-Hans"?"黑洞收割器":code=="zh-Hant"?"黑洞收割器":"Gravity Harvester");
        void OnGUI()
        {
            if(ProductionCanvasHud.CoveringFarm) return;
            if (!ClearingFarm || IsVictory) return;
            if (DrawFarmOpening() || Event.current.type != EventType.Repaint) return;
            float scale = Mathf.Min(Screen.height / 850f, Screen.width / 1510f);
            var saved = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            EggWheelHud();
            PrizeWheelHud(scale);
            if (FarmNeedleChestMode)
            {
                bool zh = GameLocalization.CurrentCode.StartsWith("zh");
                var progress = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 19 };
                GUI.Label(new Rect(Screen.width / scale * .5f - 110, 45, 220, 30),
                    $"{(zh ? "针" : "Needles")}  {farmChestNeedlesFound} / {FarmNeedleChestCount}", progress);
            }
            if(Time.unscaledTime<chestNoticeUntil)GUI.Box(new Rect(Screen.width/scale*.5f-110,Screen.height/scale*.19f,220,34),"点赞达标 · 宝箱已刷新");
            GUI.Label(new Rect(20,Screen.height-110,450,28), "Eggs: "+eggCount+" / 3    [R] Spin");
            if(Time.time<activityNoticeEnd) GUI.Label(new Rect(20,Screen.height-80,450,28),activityNotice);
            if(!wheelHelp && Time.time-spinAt>2.35f && (nearestChest!=null || nearNeedleChest)){
                float left = Screen.width / scale * .5f - 68;
                float y = Screen.height / scale * .74f;
                Plate(new Rect(left,y,136,32),new Color32(123,145,100,255),10);
                Plate(new Rect(left+2,y+2,132,28),new Color32(255,244,205,255),8);
                Plate(new Rect(left+6,y+5,24,22),new Color32(25,71,40,255),6);
                var chestLabel = new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter, fontSize=15, fontStyle=FontStyle.Bold };
                chestLabel.normal.textColor=new Color32(255,244,205,255);
                GUI.Label(new Rect(left+6,y+4,24,24),"E",chestLabel);
                chestLabel.normal.textColor=new Color32(25,71,40,255);
                GUI.Label(new Rect(left+31,y,99,32),GameLocalization.CurrentCode.StartsWith("zh")?"打开宝箱":"Open chest",chestLabel);
            }
            float x=Screen.width/scale-223, top=Screen.height/scale*.16f;
            const float gap=91;
            float bottom=top+(progressionTools.Length-1)*gap, rail=x+19;
            Color ink=new Color32(25,71,40,255), gold=new Color32(243,165,34,255);
            GUI.color=RecoveryStrawAscension.HudTint;
            void Plate(Rect rect,Color tint,float radius) {
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint * RecoveryStrawAscension.HudTint,Vector4.zero,Vector4.one*radius);
            }
            Plate(new Rect(x,top-36,214,bottom-top+73),new Color32(123,145,100,255),14);
            Plate(new Rect(x+3,top-33,208,bottom-top+67),new Color32(255,244,205,255),12);
            foreach(float cornerX in new[]{x+12,x+202})
                foreach(float cornerY in new[]{top-26,bottom+25})
                    Plate(new Rect(cornerX-3,cornerY-3,6,6),gold,3);
            int last=progressionTools.Length-1, pointsTier=clearingTier;
            int start=pointsTier==0?0:Clearing.cumulativeThresholds[pointsTier-1];
            float fraction=pointsTier==last?0:Mathf.Clamp01((float)(clearingPoints-start)/(Clearing.cumulativeThresholds[pointsTier]-start));
            float marker=bottom-gap*(pointsTier+fraction);
            Plate(new Rect(rail,top,3,bottom-top),ink,1);
            if(bottom>marker) Plate(new Rect(rail-1,marker,5,bottom-marker),gold,2);
            string code=GameLocalization.CurrentCode;
            var captions=RailNames.TryGetValue(code,out var localized)?localized:RailNames["en"];
            var label=new GUIStyle(GUI.skin.label){font=RailFont(code),fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip,wordWrap=false,padding=new RectOffset()};
            label.normal.textColor=ink;
            for(int i=0;i<=last;i++){
                float row=bottom-i*gap;
                if(i==grantedTier) Plate(new Rect(rail+8,row-35,178,70),new Color32(255,225,144,255),12);
                Plate(new Rect(rail,row,10,2),ink,0);
                var atlas=WorkshopIcons();
                if(atlas && i<5) {
                    const float size=66f;
                    GUI.DrawTextureWithTexCoords(new Rect(x+63-size/2,row-size/2,size,size),atlas,new Rect((i%3)/3f,i<3?.5f:0f,1f/3f,.5f));
                }
                if(i>=5) GUI.DrawTexture(new Rect(x+34,row-29,58,58),HarvestIcon(i));
                string score=(i==0?0:Clearing.cumulativeThresholds[i-1]).ToString("N0",GameLocalization.Culture);
                label.fontSize=23;
                while(label.fontSize>13 && label.CalcSize(new GUIContent(score)).x>110) label.fontSize--;
                GUI.Label(new Rect(x+98,row-24,111,28),score,label);
                string name=GameLocalizationSupplement.ForDisplay(ToolCaption(captions,i,code),code);
                label.fontSize=18;
                while(label.fontSize>11 && label.CalcSize(new GUIContent(name)).x>110) label.fontSize--;
                GUI.Label(new Rect(x+98,row,111,32),name,label);
            }
            string current=clearingPoints.ToString("N0",GameLocalization.Culture);
            label.fontSize=16;label.alignment=TextAnchor.MiddleCenter;label.normal.textColor=Color.white;
            float width=label.CalcSize(new GUIContent(current)).x+18;
            Plate(new Rect(rail-width-12,marker-12,width,24),ink,10);
            for(int k=0;k<10;k++) Plate(new Rect(rail-14+k,marker-10+k,2,20-2*k),ink,0);
            GUI.Label(new Rect(rail-width-12,marker-12,width,24),current,label);
            float age = Time.time-unlockAt;
            if (unlockTier>0 && age>=0 && age<2.2f && unlockPlate) {
                float fade = Mathf.Clamp01((2.2f-age)/.32f);
                GUI.color = new Color(1,1,1,fade * RecoveryStrawAscension.HudOpacity);
                const float popupWidth=360f, popupHeight=110f;
                float left=(Screen.width/scale-popupWidth)*.5f;
                float y=(Screen.height/scale-popupHeight)*.5f-18f*(1-Mathf.SmoothStep(0,1,age/.17f));
                GUI.DrawTexture(new Rect(left,y,popupWidth,popupHeight),unlockPlate,ScaleMode.ScaleToFit);
                var icons=WorkshopIcons();
                if(icons && unlockTier<5) GUI.DrawTextureWithTexCoords(new Rect(left+54,y+21,70,70),icons,new Rect((unlockTier%3)/3f,unlockTier<3?.5f:0f,1f/3f,.5f));
                if(unlockTier>=5) GUI.DrawTexture(new Rect(left+54,y+21,70,70),HarvestIcon(unlockTier));
                label.fontSize=16; label.normal.textColor=new Color32(255,218,124,255);
                GUI.Label(new Rect(left+118,y+22,186,25),FarmText(FarmMessage.Unlocked),label);
                label.fontSize=27;label.normal.textColor=Color.white;
                string name=GameLocalizationSupplement.ForDisplay(ToolCaption(captions,unlockTier,code),code);
                while(label.fontSize>13 && label.CalcSize(new GUIContent(name)).x>180)label.fontSize--;
                GUI.Label(new Rect(left+118,y+43,186,42),name,label);
            }
            GUI.color = Color.white; GUI.matrix = saved;
        }
    }
}
namespace NeedleInAHaystack.Gameplay
{
    internal sealed class RotatingResultNeedle : UnityEngine.MonoBehaviour
    {
        UnityEngine.GameObject stage;
        UnityEngine.Transform pivot;
        UnityEngine.RenderTexture target;
        UnityEngine.Camera lens;
        System.Action<float> posePresenter;
        float opened;
        public void Show(UnityEngine.UI.RawImage image,int type)
        {
            NeedleRarityVisual.ResolveTypeVisual(type,out var mesh,out var materials);
            if(!mesh){image.enabled=false;return;}
            stage=new UnityEngine.GameObject("Result needle studio");
            stage.transform.position=new UnityEngine.Vector3(0,10000,0);
            lens=stage.AddComponent<UnityEngine.Camera>();
            lens.orthographic=true;lens.orthographicSize=1.2f;lens.farClipPlane=8;
            lens.clearFlags=UnityEngine.CameraClearFlags.SolidColor;lens.backgroundColor=UnityEngine.Color.clear;
            lens.cullingMask=1<<30;
            target=new UnityEngine.RenderTexture(1024,512,24);lens.targetTexture=target;image.texture=target;
            var fitter=image.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fitter.aspectMode=UnityEngine.UI.AspectRatioFitter.AspectMode.HeightControlsWidth;fitter.aspectRatio=2;
            pivot=new UnityEngine.GameObject("Turntable").transform;pivot.SetParent(stage.transform,false);
            pivot.localPosition=UnityEngine.Vector3.forward*4;
            var model=new UnityEngine.GameObject("Collected model");model.layer=30;model.transform.SetParent(pivot,false);
            model.AddComponent<UnityEngine.MeshFilter>().sharedMesh=mesh;
            model.AddComponent<UnityEngine.MeshRenderer>().sharedMaterials=materials;
            var size=mesh.bounds.size;
            var axis=size.y>=size.x && size.y>=size.z ? UnityEngine.Vector3.up : size.x>=size.z ? UnityEngine.Vector3.right : UnityEngine.Vector3.forward;
            model.transform.localRotation=UnityEngine.Quaternion.FromToRotation(axis,new UnityEngine.Vector3(.34f,1,0).normalized);
            float scale=2f/UnityEngine.Mathf.Max(.001f,size.magnitude);
            model.transform.localScale=UnityEngine.Vector3.one*scale;
            model.transform.localPosition=-(model.transform.localRotation*mesh.bounds.center)*scale;
            var light=stage.AddComponent<UnityEngine.Light>();light.type=UnityEngine.LightType.Point;light.range=8;light.intensity=3;light.cullingMask=1<<30;
            opened=UnityEngine.Time.unscaledTime;
            posePresenter=global::NativeMolePlayer.TreasuryPresenter(stage.transform);
        }
        void Update(){if(pivot)pivot.localRotation=UnityEngine.Quaternion.Euler(0,UnityEngine.Time.unscaledTime*30f,0);posePresenter?.Invoke(UnityEngine.Time.unscaledTime-opened);}
        void OnDestroy(){if(lens)lens.targetTexture=null;if(stage)Destroy(stage);if(target){target.Release();Destroy(target);}}
    }
}
