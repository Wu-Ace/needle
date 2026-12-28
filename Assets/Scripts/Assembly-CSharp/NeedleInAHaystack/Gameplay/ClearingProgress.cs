using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        const int KatanaUnlockPoints = 40000000;

        [Serializable] internal sealed class ClearingSettings
        {
            public int[] cumulativeThresholds = {650000, 2500000, 3900000, 11900000, 17200000, 28300000, KatanaUnlockPoints};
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
                    if (s?.cumulativeThresholds?.Length == 6)
                    {
                        var thresholds = s.cumulativeThresholds;
                        Array.Resize(ref thresholds, 7);
                        thresholds[6] = checked((int)Math.Max(KatanaUnlockPoints, (long)thresholds[5] + 11700000));
                        s.cumulativeThresholds = thresholds;
                    }
                    if (s == null || s.likesPerDraw < 1 || !(s.rentalMinutes > 0 && s.rentalMinutes <= 1440) ||
                        s.cumulativeThresholds?.Length != 7 || s.rarityPoints?.Length != 4 ||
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
        readonly HayTool[] progressionTools = {HayTool.Hands, HayTool.Bucket, HayTool.Shovel, HayTool.Blower, HayTool.Laser, HayTool.BaleLauncher, HayTool.GravityHarvester, HayTool.Katana};
#if UNITY_EDITOR
        int previewEquipmentTier = -1;
        int EquippedProgressionTier => EquipmentFieldTrial.GunSelected ? 0 : previewEquipmentTier >= 0 ? previewEquipmentTier : clearingTier;
#else
        int EquippedProgressionTier => clearingTier;
#endif
        float toolStrokeAt = -10f, toolStrokeInterval;
        internal int ShovelHitSequence { get; private set; }
        internal Vector3 ShovelContact { get; private set; }
        private float HarvestStrokePhase => toolStrokeInterval > 0 ? Mathf.Clamp01((Time.time-toolStrokeAt)/toolStrokeInterval) : 1f;
        private float clickStrokeAt = -10f, clickStrokeDuration = .2f;
        internal float ToolStrokePhase => clickStrokeAt > toolStrokeAt
            ? Mathf.Clamp01((Time.time - clickStrokeAt) / clickStrokeDuration) : HarvestStrokePhase;

        internal void ShowManualSwing(HayTool tool)
        {
            if (ToolStrokePhase < 1f || (tool != HayTool.Bucket && tool != HayTool.Shovel)) return;
            clickStrokeDuration = tool == HayTool.Shovel ? ShovelStrokeInterval : .245f;
            clickStrokeAt = Time.time;
        }
        internal float BlowerStarted;
        internal float BlowerUntil;
        internal Vector3 BlowerEnd;
        internal bool BlowerContact;
        internal ulong BlowerClient;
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
#if UNITY_EDITOR || NEEDLE_GIFT_PANEL
        internal bool TryPreviewWheelPrize(int id)
        {
            if (!ClearingFarm || IsVictory || IsPileResetting || Array.IndexOf(drawPool, id) < 0)
                return false;
            prizeQueue.Enqueue(id);
            return true;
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
        internal const float NormalHandGrabInterval = .25f;
        internal const float ShovelStrokeInterval = .18f;
        readonly Dictionary<ulong, double> nextFarmHandGrab = new Dictionary<ulong, double>();
        internal bool CanGrabFarmHay(ulong client) =>
            !nextFarmHandGrab.TryGetValue(client, out var next) || NetworkTimeNow >= next;
        internal void RecordFarmHandGrab(ulong client) { ConfirmHandWork(client);
            nextFarmHandGrab[client] = NetworkTimeNow + NormalHandGrabInterval; }
        bool nearDrawShop;
        readonly List<int> sweepPieces = new List<int>();
        internal bool ClearingFarm => IsSpawned && IsServer && !IsCompetitive && RecoveryMarketFixtures.ReadyShop &&
            RecoveryMarketFixtures.ReadyShop.gameObject.scene == gameObject.scene;
        readonly HashSet<string> wheelSenders = new HashSet<string>(StringComparer.Ordinal);
        long activeWheelRevision, wheelReadyUtcMs;
        static LocalGameSettings WheelSettings => LocalPauseSettingsService.Instance?.Settings;
        internal static bool WheelUsesLikes => WheelSettings?.wheelUsesLikes ?? true;
        internal static int WheelGoal => WheelUsesLikes ? (WheelSettings?.WheelLikes ?? 2000) : (WheelSettings?.wheelGifterGoal ?? LocalGameSettings.DefaultWheelGifterGoal);
        static long WheelRevision => (WheelSettings?.wheelRuleRevision ?? 0) != 0 ? WheelSettings.wheelRuleRevision : (WheelUsesLikes ? 2026112801L : -20L);
        bool spinUsedLikes;
        int spinGoal;
        internal string WheelNoticeText()
        {
            bool likes = RunningToWheel ? WheelUsesLikes : spinUsedLikes;
            int goal = RunningToWheel ? WheelGoal : spinGoal;
            return likes
                ? RecoveryAudienceEvents.Local($"{goal} likes unlocked your spin!", $"点赞满 {goal}，你获得了一次抽奖机会！", $"點讚滿 {goal}，你獲得了一次抽獎機會！", $"{goal} إعجابًا منحتك دورة!", $"{goal} לייקים זיכו אותך בסיבוב!")
                : RecoveryAudienceEvents.Local($"{goal} viewers sent gifts and unlocked your spin!", $"送礼人数满 {goal} 人，你获得了一次抽奖机会！", $"送禮人數滿 {goal} 人，你獲得了一次抽獎機會！", $"أرسل {goal} مشاهدًا هدايا فربحت دورة!", $"{goal} צופים שלחו מתנות וזיכו אותך בסיבוב!");
        }
        const float PlayerHarvestWidthScale = 3f;
        internal const int ChestLikeGoal = 300;
        internal int ChestLikeProgress => eggChestLikes;
        internal int WheelProgress => likeRemainder;
        internal int WheelCooldown => (int)Math.Min(120,Math.Max(0,(wheelReadyUtcMs-DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+999)/1000));
        void SyncWheelRule()
        {
            long revision=WheelRevision;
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
        internal string WheelLockText()
        {
            int seconds=WheelCooldown;
            if(seconds>0)return GameLocalization.Format("Wheel cooldown {0:00}:{1:00}", seconds/60, seconds%60);
            if(WheelUsesLikes)return GameLocalization.Format("Likes to unlock: {0} / {1}", likeRemainder, WheelGoal);
            return GameLocalization.Format("Gift senders: {0} / {1}", wheelSenders.Count, WheelGoal);
        }
        internal int LikeRemainder => likeRemainder;
        internal long DrawCredits => drawCredits;

        float wheelApproachSeconds;
        bool automaticWheelSpin;
        internal bool ShowWheelDashNotice => RunningToWheel || (automaticWheelSpin && Time.time - spinAt < RecoveryMarketFixtures.SpinSeconds);
        internal bool RunningToWheel => drawCredits > 0 && RecoveryMarketFixtures.Lever && Time.time-spinAt >= 2.35f;
        internal float LikeToastUntil { get; private set; }
        internal bool AddEquipmentLikes(int count)
        {
            if (!ClearingFarm || count < 1) return false;

            long chestLikes=(long)eggChestLikes+count;
            long earned=chestLikes/ChestLikeGoal;
            if(earned>0){
                int rewards = (int)Math.Min(earned, MaxVisibleChests);
                for (int i = 0; i < rewards && MakeRoomForOrdinaryChest(); i++)
                    waitingChests++;
                chestNoticeUntil=Time.unscaledTime+ChestNoticeSeconds;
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
            pausedBurst=energy=reserve=burstEnd=0;handWorkUntil=handWorkAt=0;meterNoticeLeft=0;meterGift=null;fullCarry=false;
            ResetFarmOpening();
            previousPileHay = -1;
            ClearHarvestTool();
            if (needleChest) Destroy(needleChest.gameObject);
            needleChest = null;
            farmHayCleared = save?.farmHayCleared ?? 0;
            lastSlingWork=double.NegativeInfinity; slingCharge=save?.slingCharge??0; slingUsed=save?.slingUsed??false;
            clearingPoints = Math.Max(0, save?.clearingPoints ?? 0);
            clearingTier = System.Array.IndexOf(progressionTools, HayTool.Katana);
            RestoreFarmNeedleChests(save);
            initialOrdinaryChestsPlaced = Mathf.Clamp(save?.initialOrdinaryChestsPlaced ?? 0, 0, InitialOrdinaryChestCount);
            nextInitialChestAttempt = 0f;
            bool timedLayout=save?.timedDigChests==true;
            naturalChests=timedLayout ? save.naturalChestCount : 0;
            waitingChests=timedLayout ? Math.Min(MaxVisibleChests, save.waitingLikeChests) : Mathf.Clamp((int)Math.Min(MaxVisibleChests,save?.waitingLikeChests??0)-(save?.naturalChestCount??0),0,6);
            visibleChestsToPlace=save?.visibleChestsInitialized==true ? (save.visibleChestsPending >= 3 ? 3 : 0) : 3;
            nextDigChest=Time.time+UnityEngine.Random.Range(10f,30f);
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
                    if (timedLayout || !TooCloseToChest(position))
                    {
                        var chest = PlaceBuriedChest(position, spot.result,
                            save.chestOriginsSaved ? spot.fromLikes : buriedChests.Count >= naturalChests,
                            spot.tiltedCorner, spot.uncovered, timedDig: spot.timedDig);
                        if (spot.awaitingDig)
                        {
                            chest.digPlacementFrame = Time.frameCount;
                            chest.model.gameObject.SetActive(true);
                        }
                    }
                }
            prizeQueue.Clear();
            nextPrizeReadyAt = DrawNoticeUntil = 0;
            LatestDraw = 0;
            drawCredits = Math.Max(0, save?.equipmentDrawCredits ?? 0);
            wheelApproachSeconds=0f;wheelHelp=false;spinAt=float.NegativeInfinity;
            if(save?.queuedDrawPrizes != null)
                foreach(int id in save.queuedDrawPrizes) {
                    if ((id == 1 || id == 3) && drawCredits < int.MaxValue) drawCredits++;
                    else if (Array.IndexOf(drawPool,id) >= 0) prizeQueue.Enqueue(id);
                }
            activeWheelRevision=WheelRevision;
            wheelReadyUtcMs=Math.Max(0,save?.wheelReadyUtcMs ?? 0);
            wheelSenders.Clear();likeRemainder=0;
            if(save!=null && save.wheelRuleSaved && save.wheelRuleRevision==activeWheelRevision){
                if(WheelUsesLikes)likeRemainder=Mathf.Clamp(save.equipmentLikeRemainder,0,WheelGoal-1);
                else if(save.wheelGiftSenders!=null)foreach(var id in save.wheelGiftSenders)
                    if(!string.IsNullOrWhiteSpace(id))wheelSenders.Add(id);
            }else drawCredits=0;
            grantSlot = Mathf.Clamp((save?.clearingSlotPlusOne ?? 0)-1,-1,6);
            grantedTier = Mathf.Clamp((save?.clearingGrantPlusOne ?? 0)-1,-1,progressionTools.Length-1);
            rental = 0;
        }
        const int MaxVisibleChests = 50;

        bool MakeRoomForOrdinaryChest()
        {
            if (waitingChests < MaxVisibleChests) return true;

            int oldestIndex = buriedChests.FindIndex(chest => !chest.opening);
            if (oldestIndex < 0) return false;

            var oldest = buriedChests[oldestIndex];
            buriedChests.RemoveAt(oldestIndex);
            if (!oldest.fromLikes) naturalChests--;
            waitingChests--;
            if (nearestChest == oldest) nearestChest = null;
            Destroy(oldest.model.gameObject);
            return true;
        }
        bool TooCloseToChest(Vector3 spot){
            foreach(var chest in buriedChests){
                var delta=chest.model.position-spot;
                if(delta.x*delta.x+delta.z*delta.z<25f)return true;
            }
            return false;
        }
        float nextDigChest;
        int lastChestDigFrame=-1;
        float MinChestSurface(Vector3 p){
            float low=ClearingSurface(p);
            for(int i=0;i<4;i++)low=Mathf.Min(low,ClearingSurface(p+new Vector3((i&1)==0?-.58f:.58f,0,(i&2)==0?-.5f:.5f)));
            return low;
        }
        void TrackDigChest(ulong client,Vector3 contact){
            if(!ClearingFarm || IsVictory || IsPileResetting || client!=NetworkManager.LocalClientId ||
                !TryGetConnectedPlayerServer(client,out var player) || !player.ViewCamera)return;
            Ray aim = player.ViewCamera.ViewportPointToRay(new Vector3(.5f, .5f));
            float depth = Vector3.Dot(contact - aim.origin, aim.direction);
            if (depth <= 0f) return;
            contact = aim.GetPoint(depth);
            foreach (var chest in buriedChests)
            {
                if (chest.digPlacementFrame < 0 || chest.digPlacementFrame == Time.frameCount ||
                    (chest.model.position + Vector3.up * .43f - contact).sqrMagnitude > 2.25f) continue;

                chest.digPlacementFrame = -1;
                chest.uncovered = true;
                chest.model.gameObject.SetActive(true);
                MarkRunDirty();
            }
            if (Time.time < nextDigChest ||
                lastChestDigFrame == Time.frameCount) return;
            lastChestDigFrame = Time.frameCount;
            nextDigChest = Time.time + .25f;
            Vector3 position = default;
            bool found = false;
            for (float distance = depth; distance >= .85f; distance -= .15f)
            {
                position = aim.GetPoint(distance) - Vector3.up * .43f;
                if (ChestConflictsWithBlindbox(position) || !TryFarmChestGround(position, out float floor) || position.y < floor) continue;
                bool clear = true;
                for (int x = -2; x <= 2 && clear; x++)
                for (int z = -2; z <= 2 && clear; z++)
                {
                    Vector3 column = position + new Vector3(x * .30f, 0f, z * .26f);
                    for (int y = 0; y <= 4 && clear; y++)
                        clear = !FarmChestHasCover(column, .02f + y * .21f);
                }
                if (!clear) continue;
                found = true;
                break;
            }
            if (!found) return;
            if (buriedChests.Exists(chest => (chest.model.position - position).sqrMagnitude < 1.5f))
                return;

            if (!MakeRoomForOrdinaryChest()) return;
            PlaceBuriedChest(position, RollChest(position), false, uncovered: true, timedDig: true);
            naturalChests++;
            waitingChests++;
            nextDigChest = Time.time + UnityEngine.Random.Range(10f, 30f);
            MarkRunDirty();
        }
        int naturalChests;
        const float ChestNoticeSeconds = 2f;
        float chestNoticeUntil;
        internal float ChestNoticeElapsed => Time.unscaledTime - (chestNoticeUntil - ChestNoticeSeconds);
        internal bool ShowChestNotice => Time.unscaledTime < chestNoticeUntil;
        long waitingChests;
        sealed class BuriedLikeChest {
            public Transform model;
            public bool fromLikes,tiltedCorner,uncovered,descending,timedDig;
            public bool opening;
            public int digPlacementFrame = -1;
            public float fallSpeed;
            public Vector3[] baseOffsets;
            public int result;
        }
        readonly List<BuriedLikeChest> buriedChests=new List<BuriedLikeChest>();
        BuriedLikeChest nearestChest;
        float nextChestScan;
        private bool TryBlindboxChestFootprint(out Bounds footprint)
        {
            footprint = default;
            if (!TryGetComponent<RecoveryBlindbox>(out var blindbox) ||
                !blindbox.TryChestExclusion(out footprint)) return false;

            // Use the full footprint even when a chest is initially above the model:
            // clearing hay can lower it later. Leave room for the chest and the lid.
            footprint.Expand(new Vector3(2f, 0f, 2f));
            return true;
        }

        private static bool InChestFootprint(Bounds footprint, Vector3 position)
        {
            position.y = footprint.center.y;
            return footprint.Contains(position);
        }

        private bool ChestConflictsWithBlindbox(Vector3 position)
        {
            return TryBlindboxChestFootprint(out var footprint) && InChestFootprint(footprint, position);
        }

        private Vector3 FindChestPositionOutsideBlindbox(Vector3 position, bool buried, Transform moving = null)
        {
            if (!TryBlindboxChestFootprint(out var footprint) || !InChestFootprint(footprint, position))
                return position;

            var heap = PhysicsHay;
            float depth = heap == null ? 0f : Mathf.Max(0f, heap.SurfaceHeight(position) - position.y);
            Vector3 nearest = position;
            float nearestDistance = float.PositiveInfinity;
            Vector3 covered = position;
            float coveredDistance = float.PositiveInfinity;
            for (int side = 0; side < 4; side++)
            {
                var edge = position;
                if (side == 0) edge.x = footprint.min.x - .05f;
                if (side == 1) edge.x = footprint.max.x + .05f;
                if (side == 2) edge.z = footprint.min.z - .05f;
                if (side == 3) edge.z = footprint.max.z + .05f;
                var outward = side < 2 ? Vector3.right : Vector3.forward;
                outward *= side % 2 == 0 ? -1f : 1f;
                var along = side < 2 ? Vector3.forward : Vector3.right;
                for (int row = 0; row < 6; row++)
                for (int step = -12; step <= 12; step++)
                {
                    var candidate = edge + 1.5f * (outward * row + along * step);
                    if (buriedChests.Exists(c => c.model && c.model != moving &&
                        (Vector3.ProjectOnPlane(c.model.position - candidate, Vector3.up)).sqrMagnitude < 2.25f) ||
                        farmNeedleChests.Exists(c => c.model && c.model != moving &&
                        (Vector3.ProjectOnPlane(c.model.position - candidate, Vector3.up)).sqrMagnitude < 2.25f))
                        continue;

                    float distance = (candidate - position).sqrMagnitude;
                    float floor = heap != null ? heap.GroundHeight(candidate) : position.y;
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = candidate;
                        nearest.y = buried ? floor : Mathf.Max(floor, ClearingSurface(candidate));
                    }

                    if (!buried || distance >= coveredDistance ||
                        !TryFarmChestColumn(candidate, out floor, out float surface)) continue;
                    candidate.y = Mathf.Max(floor, surface - Mathf.Max(1.15f, depth));
                    if (MinChestSurface(candidate) - candidate.y < 1.15f) continue;
                    covered = candidate;
                    coveredDistance = distance;
                }
            }
            if (!float.IsPositiveInfinity(coveredDistance)) return covered;
            if (!float.IsPositiveInfinity(nearestDistance)) return nearest;

            position.x = footprint.max.x + 1f;
            if (heap != null) position.y = buried ? heap.GroundHeight(position) : ClearingSurface(position);
            return position;
        }

        internal void MoveChestsOutsideBlindbox()
        {
            bool moved = false;
            foreach (var chest in buriedChests.Concat(farmNeedleChests))
            {
                if (!chest.model || chest.opening || !ChestConflictsWithBlindbox(chest.model.position)) continue;
                chest.model.position = FindChestPositionOutsideBlindbox(chest.model.position, !chest.uncovered, chest.model);
                chest.fallSpeed = 0f;
                moved = true;
            }
            if (needleChest && openingReplacementChest != needleChest && ChestConflictsWithBlindbox(needleChest.position))
                needleChest.position = FindChestPositionOutsideBlindbox(needleChest.position, buried: false);
            if (moved) MarkRunDirty();
        }

        BuriedLikeChest PlaceBuriedChest(Vector3 pos,int result,bool fromLikes,bool tiltedCorner=false,bool uncovered=false,bool airDrop=false,bool needleObjective=false,bool timedDig=false){
            pos = FindChestPositionOutsideBlindbox(pos, !uncovered && !airDrop);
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
                tiltedCorner = tiltedCorner, uncovered = uncovered, timedDig = timedDig, result = Mathf.Clamp(result, 0, 2) };
            (needleObjective ? farmNeedleChests : buriedChests).Add(chest);
            if (needleObjective || timedDig) model.gameObject.SetActive(uncovered);
            if (airDrop) StartCoroutine(LowerAirDrop(visual, chest));
            return chest;
        }
        System.Collections.IEnumerator LowerAirDrop(Transform visual,BuriedLikeChest chest){
            chest.descending=true;
            var canopy=RecoveryHayCourier.CreateCanopy(visual);
            var caption=new GameObject("Likes").AddComponent<TextMesh>();
            caption.transform.SetParent(visual,false);
            caption.transform.localPosition=Vector3.up*4f;
            caption.text="300 likes.";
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
            if (chest.descending || chest.opening) return;
            if (chest.timedDig && !chest.uncovered)
            {
                if (chest.digPlacementFrame >= 0 || !ChestLidExposed(chest)) return;
                chest.uncovered = true;
                chest.model.gameObject.SetActive(true);
                MarkRunDirty();
            }
            Vector3 pos=chest.model.position;
            float support=float.NegativeInfinity;
            foreach(var offset in chest.baseOffsets){
                var sample=pos+offset;
                float top = FarmChestSupport(sample);

                support=Mathf.Max(support,top-offset.y);
                if(support>=pos.y-.002f)break;
            }
            if(support>=pos.y-.002f){
                if(chest.fallSpeed>0f){chest.fallSpeed=0f;MarkRunDirty();}
                return;
            }

            chest.uncovered=true;
            float dt=Time.deltaTime;
            float gravity=Mathf.Abs(Physics.gravity.y);
            pos.y=Mathf.Max(support,pos.y-(chest.fallSpeed+.5f*gravity*dt)*dt);
            chest.fallSpeed+=gravity*dt;
            chest.model.position=pos;
            if(pos.y<=support){chest.fallSpeed=0f;MarkRunDirty();}
        }

        private float FarmChestSupport(Vector3 sample)
        {
            if (UsesPhysicsPile)
            {
                var heap = PhysicsHay;
                if (heap != null && heap.TryCellAt(sample, out int x, out int z))
                {
                    int cell = heap.CellIndex(x, z);
                    if (heap.openings.TryGetValue(cell, out var opening))
                    {
                        float groundHeight = heap.Origin.y + heap.GroundAt(cell);
                        float ceiling = groundHeight + (opening.floor + opening.gap) * heap.MetresPerUnit;
                        return sample.y < ceiling
                            ? groundHeight + heap.FloorDepth(cell)
                            : groundHeight + (heap.UnitsAt(cell) + opening.gap) * heap.MetresPerUnit;
                    }
                    return heap.SurfaceHeight(sample);
                }
                return TerrainSandService.TryGetTerrainHeight(sample, out float ground) ? ground : sample.y;
            }

            TryFarmChestGround(sample, out float floor);
            if (sample.y <= floor) return floor;
            var ray = new Ray(sample + Vector3.up * .015f, Vector3.down);
            return TryGetNearestDomeRayHit(ray, ray.origin.y - floor, out var hit)
                ? Mathf.Max(floor, hit.point.y)
                : floor;
        }
        int RollChest(Vector3 pos){
                    const float farHayChance=.40f;
                    float hayChance=farHayChance;
                    if(TryGetNeedleDebugWorldPosition(out var needle))
                        hayChance=Mathf.Lerp(.85f,farHayChance,Mathf.Clamp01(Vector3.Distance(pos+Vector3.up*.43f,needle)/(2*DomeRadius)));
            return UnityEngine.Random.value<hayChance?2:UnityEngine.Random.Range(0,2);
        }
        const int InitialOrdinaryChestCount = 35;
        int initialOrdinaryChestsPlaced;
        float nextInitialChestAttempt;

        void PlaceInitialOrdinaryChests()
        {
            if (initialOrdinaryChestsPlaced >= InitialOrdinaryChestCount || waitingChests >= MaxVisibleChests ||
                restoringRun || Phase != HayRunPhase.Searching || Time.time < nextInitialChestAttempt) return;

            nextInitialChestAttempt = Time.time + 1f;
            for (int attempt = 0; attempt < 80 && initialOrdinaryChestsPlaced < InitialOrdinaryChestCount &&
                waitingChests < MaxVisibleChests; attempt++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * DomeRadius;
                Vector3 position = DomeCenterWorld + new Vector3(offset.x, 0f, offset.y);
                if (ChestConflictsWithBlindbox(position) || !TryFarmChestColumn(position, out float floor, out _)) continue;
                float highestBase = MinChestSurface(position) - 1.1f;
                if (highestBase < floor) continue;
                position.y = UnityEngine.Random.Range(Mathf.Max(floor, highestBase - 1.5f), highestBase);
                if (buriedChests.Exists(c => (c.model.position - position).sqrMagnitude < 2.25f) ||
                    farmNeedleChests.Exists(c => (c.model.position - position).sqrMagnitude < 2.25f)) continue;

                PlaceBuriedChest(position, RollChest(position), false, timedDig: true);
                initialOrdinaryChestsPlaced++;
                naturalChests++;
                waitingChests++;
                MarkRunDirty();
            }
        }

        int visibleChestsToPlace;
        void PlaceVisibleChest(PhysicsPlayerController player){
            if(visibleChestsToPlace==0 || !player.AcceptGameplayInput)return;
            Vector3 pos;
            {
                var direction=Vector3.ProjectOnPlane(player.ServerViewRotation*Vector3.forward,Vector3.up);
                if(direction.sqrMagnitude<.001f)direction=player.transform.forward;
                direction.Normalize();
                pos=default;
                bool found=false;
                float reach=Vector3.Distance(player.transform.position,DomeCenterWorld)+DomeRadius;
                for(float distance=2.7f;distance<=reach && !found;distance+=.9f){
                    for(int lane=0;lane<3 && !found;lane++){
                        float angle=lane==0?0:lane==1?-12:12;
                        pos=player.transform.position+Quaternion.AngleAxis(angle,Vector3.up)*direction*distance;
                        if(!TryFarmChestColumn(pos, out float floor, out float top) || top - floor < 1.2f) continue;
                        float baseY=float.PositiveInfinity;
                        bool supported=true;
                        for(int k=0;k<4;k++){
                            var corner=Quaternion.Euler(13,25,15)*new Vector3((k&1)==0?-.58f:.58f,.86f,(k&2)==0?-.5f:.5f);
                            var sample=pos+corner;
                            if(!TryFarmChestColumn(sample, out float cornerFloor, out float cornerTop) || cornerTop - cornerFloor < 1f){supported=false;break;}
                            baseY=Mathf.Min(baseY,cornerTop-corner.y);
                        }
                        if(supported){pos.y=baseY+.12f;found=true;}
                    }
                }
                if(!found)return;
            }
            if (!MakeRoomForOrdinaryChest()) return;
            PlaceBuriedChest(pos,RollChest(pos),false,true);
            visibleChestsToPlace=0;naturalChests++;waitingChests++;MarkRunDirty();
        }
        internal const float FindInteractionRange = 3.5f;
        void TickLikeChest(PhysicsPlayerController player)
        {
            nearestChest = null;
            if (UsesPhysicsPile ? PhysicsHay == null : !UsesFarmTasks || networkCellRemaining.Count == 0) return;
            UpdateFarmNeedleChests();
            if (TickFixedFarmAutomation(player))
            {
                chestInputFrame = Time.frameCount;
                return;
            }
            PlaceVisibleChest(player);
            PlaceInitialOrdinaryChests();
            if(Time.time>=nextChestScan && buriedChests.Count<Math.Min(MaxVisibleChests,waitingChests)){
                nextChestScan=Time.time+.04f;
                Vector2 offset = UnityEngine.Random.insideUnitCircle * 3f;
                Vector3 landing = player.transform.position + player.transform.forward * 6f + new Vector3(offset.x,0,offset.y);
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
                if (chest.descending || chest.opening || distance >= nearest) return;
                bool exposed = chest.uncovered || (!objective && !chest.timedDig &&
                    !FarmChestHasCover(position, chest.tiltedCorner ? 1.08f : .91f));
                if (!exposed) return;
                nearest = distance;
                nearestChest = chest;
            }
            var keys=Keyboard.current;
            if(nearestChest==null || keys==null || !keys.eKey.wasPressedThisFrame)return;
            var opened = nearestChest;
            nearestChest = null;
            chestInputFrame = Time.frameCount;
            opened.opening = true;
            StartCoroutine(OpenBuriedChest(player, opened));
        }

        System.Collections.IEnumerator OpenBuriedChest(PhysicsPlayerController player, BuriedLikeChest chest)
        {
            Transform model = chest.model;
            Vector3 rewardPosition = model.position;
            if (!chest.uncovered)
                rewardPosition.y = Mathf.Max(rewardPosition.y, FarmChestSupport(rewardPosition));

            yield return AnimateChestOpening(model, rewardPosition);
            if (!model) yield break;

            if (farmNeedleChests.Remove(chest))
            {
                CollectFarmChestNeedle(chest);
                yield break;
            }
            if (!buriedChests.Remove(chest)) yield break;
            if (!chest.fromLikes) naturalChests--;
            waitingChests--;
            Destroy(model.gameObject);
            MarkRunDirty();
            if (player) StartCoroutine(ShortChest(player, rewardPosition, chest.result));
        }

        System.Collections.IEnumerator AnimateChestOpening(Transform model, Vector3 lightPosition)
        {
            const float shakeDuration = .32f;
            const float openingDuration = 2.03f;
            Quaternion restingRotation = model.localRotation;
            var glow = new GameObject("Chest opening glow").AddComponent<Light>();
            glow.transform.SetParent(model, true);
            glow.transform.position = lightPosition + Vector3.up * 1.1f;
            glow.type = LightType.Point;
            glow.color = new Color(1f, .72f, .28f);
            glow.shadows = LightShadows.None;
            var halo = new GameObject("Chest gold halo").AddComponent<SpriteRenderer>();
            halo.transform.SetParent(glow.transform, false);
            halo.sprite = GetChestHaloSprite();
            float openingStart = Time.unscaledTime;
            while (model && Time.unscaledTime - openingStart < openingDuration)
            {
                float elapsed = Time.unscaledTime - openingStart;
                float progress = elapsed / openingDuration;
                float shakeProgress = Mathf.Clamp01(elapsed / shakeDuration);
                float tilt = 15f * Mathf.Sin(shakeProgress * 4f * Mathf.PI);
                model.localRotation = restingRotation * Quaternion.AngleAxis(tilt, Vector3.forward);
                glow.range = Mathf.Lerp(1.4f, 5f, progress);
                glow.intensity = Mathf.Lerp(.8f, 7f, progress * progress);
                halo.transform.localScale = Vector3.one * Mathf.Lerp(.8f, 3.2f, progress);
                halo.color = new Color(1f, .73f, .27f, Mathf.Lerp(.18f, .86f, progress));
                var camera = Camera.main;
                if (camera) halo.transform.rotation = camera.transform.rotation;
                yield return null;
            }
            if (model) model.localRotation = restingRotation;
            if (glow) Destroy(glow.gameObject);
        }

        static Sprite chestHaloSprite;

        static Sprite GetChestHaloSprite()
        {
            if (chestHaloSprite) return chestHaloSprite;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var offset = new Vector2(x + .5f, y + .5f) / size * 2f - Vector2.one;
                float falloff = Mathf.Clamp01(1f - offset.sqrMagnitude);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * falloff * falloff * falloff));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            chestHaloSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
            return chestHaloSprite;
        }

        static Mesh chestStrawMesh;
        static Material flyingStrawMaterial;
        private ParticleSystem gravityStrawSpray;

        void ChestStrawBurst(Vector3 at,int count,float speed)
        {
            var effect = new GameObject("Chest straw spray");
            effect.transform.position = at + Vector3.up * .25f;
            EmitStrawBurst(CreateStrawSpray(effect), Vector3.zero, count, speed);
            Destroy(effect, 1.3f);
        }

        void GravityStrawBurst(Vector3 at, int count, float speed, Vector3? katanaStroke = null)
        {
            if (!gravityStrawSpray)
            {
                var effect = new GameObject("Gravity harvester straw spray");
                effect.transform.SetParent(transform, false);
                gravityStrawSpray = CreateStrawSpray(effect);
                var main = gravityStrawSpray.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
            }

            if (katanaStroke is Vector3 stroke)
                EmitKatanaStraw(gravityStrawSpray, at, count, speed, stroke);
            else
                EmitStrawBurst(gravityStrawSpray, at + Vector3.up * .25f, count, speed);
        }

        ParticleSystem CreateStrawSpray(GameObject effect)
        {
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
            if (!flyingStrawMaterial)
            {
                // Only airborne straw yields to the later prop pass. Keep solid hay and characters opaque.
                flyingStrawMaterial = new Material(RecoveryMarketFixtures.Finish("F9BF48"))
                {
                    name = "Flying straw",
                    renderQueue = 2990
                };
                flyingStrawMaterial.SetFloat("_SurfaceDepthWrite", 0f);
            }
            renderer.sharedMaterial = flyingStrawMaterial;
            system.Play();
            return system;
        }

        static void EmitStrawBurst(ParticleSystem system, Vector3 position, int count, float speed)
        {
            for(int i=0;i<count;i++){
                float angle=i*2.4f;
                var velocity=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*speed*(.35f+.65f*(i%9)/8f);
                velocity.y=2f+(i%7)*.55f;
                HayVisualBudget.Emit(system, new ParticleSystem.EmitParams{position=position,velocity=velocity,startSize=(i%3 == 0 ? .33f : i%3 == 1 ? .45f : 1.2f),rotation=i*37f},1);
            }
        }

        private const int ChestHayBurstCount = 7;
        private const int ChestHayPerBurst = 40000;
        internal const int OrdinaryChestHayReward = ChestHayBurstCount * ChestHayPerBurst;

        System.Collections.IEnumerator GrowChestHay(Vector3 at)
        {
            for(int i=0;i<ChestHayBurstCount;i++){
                if(!ClearingFarm || IsVictory || IsPileResetting) yield break;
                float angle=i*2.4f;
                Vector3 spot=at+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*Mathf.Sqrt(i)*.55f;
                spot.y=ClearingSurface(spot);
                int added=AddGiftGroundHayServer(spot,ChestHayPerBurst,ChestHayPerBurst,out _,bundleEdge:1.1f,heapSpread:.8f,looseAsPile:true);
                if(added>0) ChestStrawBurst(spot,24,1.6f);
                Debug.Log("[LikeChest] growth="+added);
                yield return new WaitForSeconds(.12f);
            }
        }
        void CreditStrand(int logical)
        {
            CreditPlayerClearing(Clearing.rarityPoints[(int)ResolveHayRarity(logical)]);
        }
        void CreditPlayerClearing(int points)
        {
            if (points <= 0 || !ClearingFarm) return;
            clearingPoints += points;
            MarkRunDirty();
        }
        void TickClearing()
        {
            if (harvestEquipped && (!ClearingFarm || IsPileResetting || IsVictory || rental != 0 || EquippedProgressionTier < 5 || Cursor.lockState != CursorLockMode.Locked)) ClearHarvestTool();
            if (!ClearingFarm || IsPileResetting)
            {
                previousPileHay = -1;
                return;
            }
            if (!wheelAudio) PrepareWheelAudio();
            SyncWheelRule();
            SyncClearedHay();
            if (!TryGetConnectedPlayerServer(NetworkManager.LocalClientId, out var player)) return;
            if (TickFarmNeedleReveal(player)) return;
            if (!FarmNeedleChestMode && !IsBonusSearchLevel && !ObjectiveIsHay && Phase==HayRunPhase.NeedleExposed && IsNeedleStoredByAnyPlayerServer(networkNeedleLogicalIndex.Value))
                FinishClearingNeedle();
            if (IsVictory) {
                if (!IsBonusSearchLevel && !ObjectiveIsHay && !leavingClearingResult) ShowClearingResult(player);
                return;
            }
            if (TickFarmOpening(player)) return;
            player.EscapeSolidHayServer(this);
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
                    int consumed = bag.RemoveAll(id => !IsNeedleLogical(id));
                    if (consumed == 0) continue;
                    state.SetStoredHay(i, bag.Count);
                    networkLooseHay.Value = Mathf.Max(0, networkLooseHay.Value - consumed);
                    networkPlayerTools[index] = state;
                }
            }
            TickHandEnergy(); int desiredTier=Bursting?System.Array.IndexOf(progressionTools,HayTool.Katana):0;
            HayTool desiredTool = progressionTools[desiredTier];
            if (desiredTool == HayTool.Katana && harvestEquipped) ClearHarvestTool();
            if (desiredTool != HayTool.Katana || Cursor.lockState != CursorLockMode.Locked ||
                Time.timeScale <= 0 || player.IsCollapsed || player.IsRagdollActive || rental != 0)
                katanaComboLength = 0f;
            if ((grantedTier != desiredTier || grantSlot<0 || state.GetSlot(grantSlot)!=desiredTool) && rental == 0)
            {
                int slot = grantSlot;
                if (slot < 0 || grantedTier < 0 || (state.GetSlot(slot) != progressionTools[grantedTier] && state.GetSlot(slot) != HayTool.Katana) || state.GetStoredHay(slot) != 0)
                    slot = FindFreeToolSlot(state);
                if (slot >= 0) {
                    state.SetSlot(slot, desiredTool);
                    state.SelectedSlot = (byte)slot;
                    networkPlayerTools[index] = state;
                    grantSlot = slot;
                    grantedTier = desiredTier;
                }
            }
            if (rental == 0 && grantSlot >= 0 && state.GetSlot(grantSlot) == desiredTool &&
                state.SelectedSlot != grantSlot)
            {
                state.SelectedSlot = (byte)grantSlot;
                networkPlayerTools[index] = state;
            }
            nearDrawShop = false;
            if (RecoveryMarketFixtures.Lever)
            {
                var stand = RecoveryMarketFixtures.DrawStand;
                stand.y = Mathf.Max(stand.y, ClearingSurface(stand));
                nearDrawShop = Vector3.Distance(player.transform.position, stand) <= 2.5f;
            }
            long available=WheelCooldown==0 || RunningToWheel ? 1 : 0;
            RecoveryMarketFixtures.UpdateMachine(available);
            RecoveryMarketFixtures.UpdatePrompt(nearDrawShop,available,rental,RunningToWheel);
            if (rental != 0 && !prizeActor) rental = 0;
            if (Time.timeScale <= 0 || player.IsCollapsed || (!RunningToWheel && Cursor.lockState != CursorLockMode.Locked)) return;
#if UNITY_EDITOR
            if (Keyboard.current != null && Keyboard.current.yKey.wasPressedThisFrame) {
                AddEquipmentLikes(Clearing.likesPerDraw);
            }
#endif
            var keys=Keyboard.current;
            bool free=WheelCooldown==0 && Time.time-spinAt>=2.35f && !pickedNeedle;
            wheelHelp=free && nearDrawShop && !RunningToWheel;
            bool autoReady = RunningToWheel && nearDrawShop && player.ArrivedAtWheel;
            if (!RunningToWheel) wheelApproachSeconds = 0f;
            else if (!pickedNeedle && !autoReady)
            {
                wheelApproachSeconds += Time.deltaTime;
                if (wheelApproachSeconds >= 5f)
                {
                    var stand = RecoveryMarketFixtures.DrawStand;
                    stand.y = Mathf.Max(stand.y, ClearingSurface(stand)) + .12f;
                    player.ServerCommandTeleport(stand, RecoveryMarketFixtures.Lever.parent.eulerAngles.y);
                    autoReady = player.IsOwner && Vector3.Distance(player.GetComponent<Rigidbody>().position, stand) < .1f;
                }
            }
            if(!pickedNeedle && (autoReady || (wheelHelp && keys!=null && keys.eKey.wasPressedThisFrame))){
                wheelApproachSeconds = 0f;
                automaticWheelSpin = RunningToWheel;
                spinUsedLikes = WheelUsesLikes;
                spinGoal = WheelGoal;
                if(automaticWheelSpin) drawCredits--;
                else wheelReadyUtcMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+120000;
                wheelHelp=false;spinAt=Time.time;
                LatestDraw = RecoveryMarketFixtures.RandomPrize();
                if (!prizeActor && prizeQueue.Count == 0)
                    nextPrizeReadyAt = Time.time + RecoveryMarketFixtures.SpinSeconds;
                prizeQueue.Enqueue(LatestDraw);
                DrawNoticeUntil = Time.time + RecoveryMarketFixtures.NoticeSeconds;
                RecoveryMarketFixtures.StartSpin(LatestDraw);
                WheelMusic();
                MarkRunDirty();
            }
            if (Cursor.lockState != CursorLockMode.Locked) return;
            if (!prizeActor && prizeQueue.Count>0 && Time.time >= nextPrizeReadyAt && RecoveryGiftPanel.CanStartDrawPrize){
                rental=prizeQueue.Dequeue();
                prizeActor=RecoveryDrawPrize.Begin(this,player,rental);
                MarkRunDirty();
            }
            if (prizeActor) return;
            // The launcher owns player tool input until the landing review ends.
            if (RecoveryMeteorLasso.Active || RecoverySling.Controls(player) || RecoveryViewerGiftActor.IsTankDriver(player)) {
                LaserUntil=BlowerUntil=0f;
                BlowerContact=false;
                return;
            }

            if (desiredTool == HayTool.Katana && grantSlot >= 0 && state.SelectedSlot == grantSlot &&
                state.GetSlot(grantSlot) == HayTool.Katana)
            {
                TickKatana(player);
                return;
            }
            bool standard = grantSlot >= 0 && state.SelectedSlot == grantSlot && grantedTier >= 0 && state.GetSlot(grantSlot) == progressionTools[grantedTier];
            if (standard && progressionTools[grantedTier] is HayTool.BaleLauncher or HayTool.GravityHarvester) {
                TickHarvestTool(player, progressionTools[grantedTier]);
                return;
            }
            var sweep = global::RecoveryRapidSweep.Powered;
            bool rapid = standard && grantedTier > 0 && sweep && sweep.Playing && sweep.gameObject == player.gameObject;
            if (!standard || NetworkTimeNow < nextSweep || (!rapid && !(LocalGameSettings.AutoHayClearing && (progressionTools[grantedTier] is HayTool.Hands or HayTool.Bucket or HayTool.Shovel or HayTool.Blower)) && (Mouse.current == null || !Mouse.current.leftButton.isPressed))) return;
            // Finish the visible swing before another shovel hit can restart it.
            if (progressionTools[grantedTier] == HayTool.Shovel && HarvestStrokePhase < 1f) return;
            int tier = grantedTier;
            HayTool tool = progressionTools[tier];
            int power = tool switch { HayTool.Bucket => StandardFarmBucketCut, HayTool.Shovel => 720, HayTool.Blower => 2160, HayTool.Hands => StandardFarmHandCut, _ => 6 << (tier + (tier > 0 ? 1 : 0)) };
            if (rapid) power *= 2;
            float radius = tool switch {
                HayTool.Blower => 1.7f * PlayerHarvestWidthScale,
                HayTool.Bucket => FarmBucketDigRadius,
                HayTool.Shovel or HayTool.Laser => .98f * PlayerHarvestWidthScale,
                _ => PlayerHarvestWidthScale * (.34f + .32f * tier)
            };
            float reach = 3.8f + tier * tier * .75f;
            float interval = tool switch {
                HayTool.Hands => NormalHandGrabInterval,
                HayTool.Blower => .10f,
                HayTool.Shovel => ShovelStrokeInterval,
                _ => .28f - .035f*tier
            };
            if (rapid) interval *= .42f;
            bool closeTool = !rapid && (tool == HayTool.Bucket || tool == HayTool.Shovel);
            if (!closeTool)
            {
                toolStrokeInterval = interval;
            toolStrokeAt = Time.time;
                nextSweep = NetworkTimeNow + interval;
            }
            bool lockPileFacing = rapid && sweep.LocksPileFacing;
            var ray = lockPileFacing ? sweep.PileAim(player.ServerEyePosition)
                : new Ray(player.ServerEyePosition, player.ServerViewRotation * Vector3.forward);
            if (tool == HayTool.Hands && TryStrikeSnake(player, tool, ray)) return;
            if (tool == HayTool.Hands && (!CanGrabFarmHay(client) || (player.ViewCamera &&
                TryRapidSweepContact(lockPileFacing ? ray : player.ViewCamera.ViewportPointToRay(new Vector3(.5f,.5f)), out _)))) return;
            if (tool == HayTool.Laser) {
                reach = 32f;
                power = rapid ? 3600 : 1800;
                LaserUntil = Time.time + .16f;
                LaserEnd = ray.GetPoint(reach);
            }
            const float closeReach = 2.6f;
            bool hit = TryResolveAimedStrand(ray, closeTool ? closeReach : reach, out var contact, out float distance,
                requireDirectHit: closeTool, ignoredRoot: player.transform, ignoreLooseHay: true, extendedToolRange: !closeTool);
            if (closeTool)
            {
                if (!hit || distance > closeReach)
                {
                    nextSweep = NetworkTimeNow + .05f;
                    return;
                }
                toolStrokeInterval = interval;
                toolStrokeAt = Time.time;
                nextSweep = NetworkTimeNow + interval;
            }
            if(tool==HayTool.Blower){
                if (BlowerClient != client || Time.time >= BlowerUntil)
                    BlowerStarted = Time.time;
                BlowerClient = client;
                BlowerUntil = Time.time + interval + .045f;
                BlowerEnd = hit ? contact.Midpoint : ray.GetPoint(reach);
                BlowerContact = hit;
                if(!hit)return;
                Vector3 start=contact.Root;
                Vector3 outward=Vector3.ProjectOnPlane(ray.direction,Vector3.up);
                outward=outward.sqrMagnitude<.01f ? player.transform.forward : outward.normalized;
                Vector3 end=start+ray.direction*1.4f;
                int blown=UsesPhysicsPile ? BlowSurfaceHayServer(start,ray.direction,client,power,radius,outward*10f+Vector3.up*5f)
                    : RemoveHayCapsuleServer(start,end,radius,client);
                if(blown>0){
                    if (!rapid) RecoveryHayCountHud.RecordPlayerRemoval(this, blown);
                    if (!rapid) RecordSlingWork(blown);
                    DigOddity.TryShow(start, player.ViewCamera, tool: tool);
                    CreditPlayerClearing(blown);
                    TrackDigChest(client,start);

                    if(rapid && sweep.GiftSender!=null)sweep.GiftSender.Removed+=blown;
                }
                return;
            }
            if(!hit)return;
            if (tool == HayTool.Laser) {
                LaserEnd = contact.Midpoint;
                if (!IsServer || !IsSpawned || IsVictory || IsPileResetting || saveRecoveryRequired || restoringRun) return;
            }
            if(tool == HayTool.Hands){
                Vector3 point=contact.Midpoint;
                int removed=DigFarmCommonHay(ray,contact,tool,power);
                if(removed>0){
                    RecoveryHayCountHud.RecordPlayerRemoval(this, removed);
                    if (!rapid) RecordSlingWork(removed);
                    DigOddity.TryShow(point, player.ViewCamera);
                    CreditPlayerClearing(removed);
                    TrackDigChest(client,point);
                    RecordFarmHandGrab(client);
                    global::RecoveryFarmTools.Impact(point,ray.direction,tool,removed);
                    PlayHandHayPickupFeedbackRpc(client,point,contact.Direction,.3f,.05f,0);
                    MarkRunDirty();
                }
                return;
            }
            sweepPieces.Clear();
            float digDepth = tool switch
            {
                HayTool.Bucket or HayTool.Shovel or HayTool.Laser => FarmCutDepth,
                _ => .45f + tier * tier * .20f
            };
            RemoveAimedManualPatchServer(ray,contact,power,digDepth,radius,sweepPieces);
            foreach (int piece in sweepPieces) {
                if (IsNeedleLogical(piece)) {
                    var needle = new List<int>{piece};
                    if (grantSlot >= 0) StoreRemovedHayInSlotServer(client,index,grantSlot,needle,false);
                } else CreditStrand(piece);
            }
            if (sweepPieces.Count > 0) {
                if (!rapid) RecoveryHayCountHud.RecordPlayerRemoval(this, sweepPieces.Count);
                    if (!rapid) RecordSlingWork(sweepPieces.Count);
                DigOddity.TryShow(contact.Midpoint, player.ViewCamera, tool: tool);
                TrackDigChest(client,contact.Midpoint);
                if (rapid) RapidToolImpact(sweep,player,contact.Midpoint,sweepPieces.Count);
                if (tool == HayTool.Shovel) {
                    ShovelContact = contact.Midpoint;
                    ShovelHitSequence++;
                } else global::RecoveryFarmTools.Impact(contact.Midpoint,ray.direction,tool == HayTool.Bucket ? HayTool.Hands : tool,sweepPieces.Count);
                if (tool != HayTool.Laser)
                    PlayHandHayPickupFeedbackRpc(client, contact.Midpoint, contact.Direction, .3f,.05f,0);
                MarkRunDirty();
            }
        }
        private const float FarmCutDepth = 1.7f;
        private const float FarmBucketDigRadius = 1.5f;
        private const float FarmHandCutRadius = .84f;

        private int DigFarmCommonHay(Ray ray, HayStrandPose hit, HayTool tool, int budget)
        {
            streamerScratch.Clear();
            RemoveAimedManualPatchServer(ray, hit, budget, FarmCutDepth,
                tool == HayTool.Bucket ? FarmBucketDigRadius : FarmHandCutRadius, streamerScratch);
            int common = 0;
            foreach (int id in streamerScratch)
                if (!IsNeedleLogical(id) && !IsRareLogical(id)) common++;
            DropStreamerSpecialsServer(streamerScratch);
            return common;
        }

        void RapidToolImpact(global::RecoveryRapidSweep sweep, PhysicsPlayerController player, Vector3 point,int removed)
        {
            if(sweep.GiftSender!=null) sweep.GiftSender.Removed+=removed;
            HayPullFeel.RapidSpray(player,point,Time.frameCount%2==0?1:-1,sweep.ComboTier);
        }
        internal bool CyclonePrizeActive => ClearingFarm && rental != 0 && grantedTier == 5;

        internal bool UsesProgressionModel(PhysicsPlayerController player, HayTool tool)
        {
            return player && player.IsOwner && ClearingFarm && rental == 0 &&
                (tool == HayTool.Katana || (grantedTier > 0 && tool == progressionTools[grantedTier]));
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
                position = FindChestPositionOutsideBlindbox(position, buried: false);
                needleChest = new GameObject("Needle treasure chest").transform;
                needleChest.SetParent(transform, true);
                needleChest.position = position;
                DressChest(needleChest);
            }
            bool nearby = player.AcceptGameplayInput && !player.IsCollapsed &&
                Cursor.lockState == CursorLockMode.Locked &&
                Vector3.Distance(player.transform.position, needleChest.position) <= FindInteractionRange;
            if (!nearby) return false;
            if (openingReplacementChest != needleChest && Keyboard.current != null &&
                Keyboard.current.eKey.wasPressedThisFrame)
            {
                openingReplacementChest = needleChest;
                StartCoroutine(OpenReplacementNeedleChest(needleChest, NeedleLogicalIndex));
            }
            return true;
        }

        Transform openingReplacementChest;

        System.Collections.IEnumerator OpenReplacementNeedleChest(Transform model, int needleIndex)
        {
            yield return AnimateChestOpening(model, model.position);
            if (!model || needleChest != model) yield break;
            openingReplacementChest = null;
            if (!NeedsNeedleChest() || NeedleLogicalIndex != needleIndex ||
                !ReplaceLostNeedleServer(needleIndex, 0, new Pose(model.position + Vector3.up * .45f, Quaternion.identity)))
                yield break;

            Destroy(model.gameObject);
            needleChest = null;
            nextNeedleLocatorScan = 0f;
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
        enum FarmMessage { Found, Next, Menu, Pickup, Unlocked, NewNeedle, RepeatNeedle }
        static readonly Dictionary<string,string[]> FarmMessages=new Dictionary<string,string[]> {
            {"en",new[]{"Needle found!","Find the next needle","Return to main menu","Pick up needle","Unlocked","Newly unlocked","Already collected, quantity +1"}},
            {"zh-Hans",new[]{"找到针了！","再找下一根针","回到主菜单","拾取针","已解锁","新解锁","已收集过，数量加1"}},
            {"zh-Hant",new[]{"找到針了！","再找下一根針","回到主選單","撿起針","已解鎖","新解鎖","已收集過，數量加1"}},
            {"ru",new[]{"Игла найдена!","Найти следующую иглу","В главное меню","Поднять иглу","Разблокировано","Новая игла","Уже в коллекции, количество +1"}},
            {"es",new[]{"¡Aguja encontrada!","Buscar la siguiente aguja","Volver al menú principal","Recoger la aguja","Desbloqueado","Nueva aguja desbloqueada","Ya en la colección, cantidad +1"}},
            {"es-419",new[]{"¡Encontraste la aguja!","Buscar la siguiente aguja","Volver al menú principal","Recoger la aguja","Desbloqueado","Nueva aguja desbloqueada","Ya en la colección, cantidad +1"}},
            {"pt-BR",new[]{"Você achou a agulha!","Procurar a próxima agulha","Voltar ao menu principal","Pegar a agulha","Desbloqueado","Nova agulha desbloqueada","Já na coleção, quantidade +1"}},
            {"pt-PT",new[]{"Encontraste a agulha!","Procurar a próxima agulha","Voltar ao menu principal","Apanhar a agulha","Desbloqueado","Nova agulha desbloqueada","Já na coleção, quantidade +1"}},
            {"de",new[]{"Nadel gefunden!","Nächste Nadel suchen","Zurück zum Hauptmenü","Nadel aufheben","Freigeschaltet","Neu freigeschaltet","Bereits gesammelt, Anzahl +1"}},
            {"ja",new[]{"針を発見！","次の針を探す","メインメニューに戻る","針を拾う","装備解放","新しく解放！","収集済み、所持数＋1"}},
            {"fr",new[]{"Aiguille trouvée !","Chercher la prochaine aiguille","Retour au menu principal","Ramasser l’aiguille","Débloqué","Nouvelle aiguille débloquée","Déjà en collection, quantité +1"}},
            {"pl",new[]{"Znaleziono igłę!","Szukaj następnej igły","Wróć do menu głównego","Podnieś igłę","Odblokowano","Odblokowano nową igłę","Już w kolekcji, liczba +1"}},
            {"ko",new[]{"바늘을 찾았어요!","다음 바늘 찾기","메인 메뉴로 돌아가기","바늘 줍기","장비 잠금 해제","새로 잠금 해제","이미 수집한 바늘, 수량 +1"}},
            {"tr",new[]{"İğne bulundu!","Sıradaki iğneyi ara","Ana menüye dön","İğneyi al","Kilit açıldı","Yeni iğne açıldı","Zaten koleksiyonda, adet +1"}},
            {"uk",new[]{"Голку знайдено!","Шукати наступну голку","До головного меню","Підняти голку","Розблоковано","Нову голку відкрито","Уже в колекції, кількість +1"}},
            {"it",new[]{"Ago trovato!","Cerca il prossimo ago","Torna al menu principale","Raccogli l’ago","Sbloccato","Nuovo ago sbloccato","Già in collezione, quantità +1"}},
            {"th",new[]{"เจอเข็มแล้ว!","ค้นหาเข็มเล่มถัดไป","กลับไปเมนูหลัก","เก็บเข็ม","ปลดล็อกแล้ว","ปลดล็อกเข็มใหม่","เก็บแล้ว จำนวน +1"}},
            {"cs",new[]{"Jehla nalezena!","Hledat další jehlu","Zpět do hlavní nabídky","Zvednout jehlu","Odemčeno","Nově odemčeno","Již ve sbírce, počet +1"}},
            {"hu",new[]{"Megvan a tű!","Következő tű keresése","Vissza a főmenübe","Tű felvétele","Feloldva","Új tű feloldva","Már a gyűjteményben, mennyiség +1"}},
            {"nl",new[]{"Naald gevonden!","Zoek de volgende naald","Terug naar het hoofdmenu","Naald oppakken","Ontgrendeld","Nieuwe naald ontgrendeld","Al verzameld, aantal +1"}},
            {"vi",new[]{"Đã tìm thấy kim!","Tìm cây kim tiếp theo","Về menu chính","Nhặt kim","Đã mở khóa","Đã mở khóa kim mới","Đã sưu tầm, số lượng +1"}},
            {"da",new[]{"Nålen er fundet!","Find den næste nål","Tilbage til hovedmenuen","Saml nålen op","Låst op","Ny nål låst op","Allerede samlet, antal +1"}},
            {"no",new[]{"Nålen er funnet!","Finn neste nål","Tilbake til hovedmenyen","Plukk opp nålen","Låst opp","Ny nål låst opp","Allerede samlet, antall +1"}},
            {"sv",new[]{"Nålen är hittad!","Leta efter nästa nål","Till huvudmenyn","Plocka upp nålen","Upplåst","Ny nål upplåst","Redan insamlad, antal +1"}},
            {"fi",new[]{"Neula löytyi!","Etsi seuraava neula","Palaa päävalikkoon","Poimi neula","Avattu","Uusi neula avattu","Jo kokoelmassa, määrä +1"}},
            {"ro",new[]{"Ai găsit acul!","Caută următorul ac","Înapoi la meniul principal","Ridică acul","Deblocat","Ac nou deblocat","Deja în colecție, cantitate +1"}},
            {"bg",new[]{"Иглата е намерена!","Потърси следващата игла","Към главното меню","Вземи иглата","Отключено","Отключена е нова игла","Вече е в колекцията, брой +1"}},
            {"el",new[]{"Βρέθηκε η βελόνα!","Βρες την επόμενη βελόνα","Επιστροφή στο κύριο μενού","Σήκωσε τη βελόνα","Ξεκλειδώθηκε","Ξεκλειδώθηκε νέα βελόνα","Ήδη στη συλλογή, ποσότητα +1"}},
            {"id",new[]{"Jarum ditemukan!","Cari jarum berikutnya","Kembali ke menu utama","Ambil jarum","Terbuka","Jarum baru terbuka","Sudah dikoleksi, jumlah +1"}},
            {"ms",new[]{"Jarum ditemui!","Cari jarum seterusnya","Kembali ke menu utama","Ambil jarum","Dibuka","Jarum baharu dibuka","Sudah dikumpul, jumlah +1"}},
            {"ar",new[]{"عُثر على الإبرة!","ابحث عن الإبرة التالية","العودة إلى القائمة الرئيسية","التقط الإبرة","تم فتح المعدّة","فُتحت إبرة جديدة","موجودة في المجموعة، زادت الكمية بمقدار ١"}},
            {"az",new[]{"İynə tapıldı!","Növbəti iynəni axtar","Əsas menyuya qayıt","İynəni götür","Kilid açıldı","Yeni iynə açıldı","Artıq kolleksiyadadır, say +1"}},
            {"my",new[]{"အပ်ကို တွေ့ပြီ။","နောက်ထပ်အပ်ကို ရှာမယ်","ပင်မမီနူးသို့ ပြန်သွားမယ်","အပ်ကို ကောက်ယူပါ","အသုံးပြုနိုင်ပါပြီ","အပ်အသစ် ရရှိပြီ","စုဆောင်းပြီးသား၊ အရေအတွက် +1"}},
            {"he",new[]{"המחט נמצאה!","חיפוש המחט הבאה","חזרה לתפריט הראשי","להרים את המחט","הציוד נפתח","נפתחה מחט חדשה","כבר באוסף, הכמות גדלה באחת"}},
            {"hr",new[]{"Igla je pronađena!","Potraži sljedeću iglu","Povratak na glavni izbornik","Podigni iglu","Otključano","Otključana nova igla","Već u zbirci, količina +1"}},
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

        private GameObject farmNeedleReveal;
        private readonly Queue<(int Type, bool IsNew)> pendingFarmNeedleReveals = new();
        internal bool ShowingFarmNeedleReveal => farmNeedleRevealType >= 0 || pendingFarmNeedleReveals.Count > 0;
        private Button farmNeedleRevealContinue;
        private PhysicsPlayerController farmNeedleRevealPlayer;
        private bool farmNeedleRevealIsNew;
        private int farmNeedleRevealType = -1;
        private bool farmNeedleRevealPressed;

        private bool TickFarmNeedleReveal(PhysicsPlayerController player)
        {
            if (farmNeedleRevealType < 0)
            {
                if (pendingFarmNeedleReveals.Count == 0) return false;
                (farmNeedleRevealType, farmNeedleRevealIsNew) = pendingFarmNeedleReveals.Dequeue();
                ShowFarmNeedleReveal(player);
                return true;
            }
            if (!farmNeedleReveal) ShowFarmNeedleReveal(player);
            if (Keyboard.current?.enterKey.wasPressedThisFrame == true)
            {
                CloseFarmNeedleReveal();
                return true;
            }
            var mouse = Mouse.current;
            if (mouse != null && farmNeedleRevealContinue)
            {
                bool over = RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)farmNeedleRevealContinue.transform, mouse.position.ReadValue());
                if (mouse.leftButton.wasPressedThisFrame) farmNeedleRevealPressed = over;
                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    if (farmNeedleRevealPressed && over) CloseFarmNeedleReveal();
                    farmNeedleRevealPressed = false;
                }
            }
            return true;
        }

        private void ShowFarmNeedleReveal(PhysicsPlayerController player)
        {
            farmNeedleRevealPlayer = player;
            player.SetMenuInputMode(true);
            farmNeedleReveal = new GameObject("Farm needle found", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            farmNeedleReveal.transform.SetParent(transform, false);
            var canvas = farmNeedleReveal.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32759;
            var scaler = farmNeedleReveal.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;

            RectTransform Region(string name, float left, float bottom, float right, float top)
            {
                var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                rect.SetParent(farmNeedleReveal.transform, false);
                rect.anchorMin = new Vector2(left, bottom);
                rect.anchorMax = new Vector2(right, top);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                return rect;
            }

            var menuView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>();
            var template = menuView?.SettingsButtonTemplate("main_journal")?.GetComponentInChildren<TMPro.TMP_Text>(true);
            void Caption(RectTransform region, string text, int size, Color color)
            {
                var caption = new GameObject("Caption", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI))
                    .GetComponent<TMPro.TextMeshProUGUI>();
                var rect = caption.rectTransform;
                rect.SetParent(region, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(10, 3);
                rect.offsetMax = new Vector2(-10, -3);
                if (template)
                {
                    caption.font = template.font;
                    caption.fontSharedMaterial = template.fontSharedMaterial;
                }
                caption.text = text;
                caption.fontSize = size;
                caption.enableAutoSizing = true;
                caption.fontSizeMin = 12;
                caption.fontSizeMax = size;
                caption.color = color;
                caption.alignment = TMPro.TextAlignmentOptions.Center;
                caption.raycastTarget = false;
            }

            Region("Translucent farm backdrop", 0, 0, 1, 1).gameObject.AddComponent<Image>().color =
                new Color(.04f, .11f, .1f, .66f);
            var paper = new Color(1, .94f, .76f);
            if (farmNeedleRevealIsNew)
            {
                var ribbon = Region("Unlock ribbon", .17f, .765f, .83f, .935f).gameObject.AddComponent<RawImage>();
                ribbon.texture = Resources.Load<Texture2D>("ui/needle-unlock-ribbon");
                ribbon.raycastTarget = false;
            }
            Caption(Region("Found title", .2f, .79f, .8f, .91f), FarmText(farmNeedleRevealIsNew ? FarmMessage.NewNeedle : FarmMessage.RepeatNeedle), 58, paper);
            var needle = Region("Rotating needle", .26f, .32f, .74f, .79f).gameObject.AddComponent<RawImage>();
            needle.raycastTarget = false;
            needle.gameObject.AddComponent<RotatingResultNeedle>().Show(needle, farmNeedleRevealType);
            Caption(Region("Needle name", .24f, .27f, .76f, .34f),
                NeedleTypeCatalog.Name(farmNeedleRevealType), 32, Color.white);
            Caption(Region("Farm needle progress", .3f, .21f, .7f, .27f),
                $"{farmChestNeedlesFound} / {FarmNeedleChestCount}", 25, paper);

            var buttonRegion = Region("Continue searching", .34f, .09f, .66f, .175f);
            var fill = buttonRegion.gameObject.AddComponent<Image>();
            fill.color = new Color(1f, .77f, .32f);
            farmNeedleRevealContinue = buttonRegion.gameObject.AddComponent<Button>();
            farmNeedleRevealContinue.targetGraphic = fill;
            var continueButton = farmNeedleRevealContinue;
            continueButton.onClick.AddListener(() =>
            {
                if (farmNeedleRevealContinue == continueButton) CloseFarmNeedleReveal();
            });
            string label = GameLocalization.Text(IsVictory ? "View results" : "Continue searching");
            Caption(buttonRegion, GameLocalizationSupplement.ForDisplay(label, GameLocalization.CurrentCode),
                30, new Color(.16f, .13f, .08f));
        }

        private void CloseFarmNeedleReveal()
        {
            farmNeedleRevealType = -1;
            farmNeedleRevealPressed = false;
            farmNeedleRevealContinue = null;
            if (farmNeedleReveal)
            {
                farmNeedleReveal.SetActive(false);
                Destroy(farmNeedleReveal);
            }
            farmNeedleReveal = null;
            if (pendingFarmNeedleReveals.Count > 0) return;
            if (farmNeedleRevealPlayer) farmNeedleRevealPlayer.SetMenuInputMode(false);
            farmNeedleRevealPlayer = null;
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
                bool fullRound = FarmNeedleChestMode && farmChestNeedlesFound >= FarmNeedleChestCount;
                bool compact = fullRound && Screen.width < Screen.height * 1.35f;
                var r=Region(name,.32f,fullRound ? (name=="Next needle" ? (compact ? .083f : .105f) : .013f) : y,.36f,fullRound ? (compact ? .063f : .08f) : .09f);
                if(fullRound && name=="Next needle") label=GameLocalization.CurrentCode.StartsWith("zh") ? "再来一局" : GameLocalization.CurrentCode=="en" ? "Play again" : label;
                var bg=r.gameObject.AddComponent<Image>();bg.color=fill;
                var button=r.gameObject.AddComponent<Button>();button.targetGraphic=bg;button.onClick.AddListener(action);
                if(name=="Next needle" && fieldGuide != null && fieldGuide.Count>=NeedleTypeCatalog.Count)button.interactable=false;
                Caption(r,label,30,ink);
            }
            if (FarmNeedleChestMode && farmChestNeedlesFound >= FarmNeedleChestCount)
            {
                bool narrow = Screen.width < Screen.height * 1.35f;
                var title = GameLocalization.Format("All {0} needles found", FarmNeedleChestCount);
                Caption(Region("Victory title", .15f, .86f, .7f, .11f),
                    GameLocalizationSupplement.ForDisplay(title, GameLocalization.CurrentCode), 59, new Color(1,.94f,.76f));
                float galleryLeft = narrow ? .07f : .276f;
                float galleryWidth = narrow ? .86f : .448f;
                float galleryTop = .85f;
                float galleryHeight = narrow ? .365f : .55f;
                float cellWidth = galleryWidth / 5f;
                float cellHeight = galleryHeight / Mathf.CeilToInt(FarmNeedleChestCount / 5f);
                for (int index = 0; index < FarmNeedleChestCount; index++)
                {
                    int type = FarmChestGalleryType(index);
                    float x = galleryLeft + index % 5 * cellWidth;
                    float top = galleryTop - index / 5 * cellHeight;
                    float y = top - cellHeight;
                    var card = Region("Collected needle " + (index + 1), x + .002f, y + .004f,
                        cellWidth - .004f, cellHeight - .008f).gameObject.AddComponent<Image>();
                    card.color = new Color(.045f, .135f, .15f, .9f);
                    card.raycastTarget = false;
                    var portraitFrame = Region("Portrait frame " + (index + 1), x + cellWidth * .07f,
                        y + cellHeight * .28f, cellWidth * .86f, cellHeight * .68f);
                    var portrait = new GameObject("Needle portrait " + (index + 1), typeof(RectTransform),
                        typeof(RawImage)).GetComponent<RawImage>();
                    portrait.rectTransform.SetParent(portraitFrame, false);
                    portrait.raycastTarget = false;
                    portrait.gameObject.AddComponent<RotatingResultNeedle>().Show(portrait, type, index);
                    Caption(Region("Needle name " + (index + 1), x + .001f, y + cellHeight * .045f,
                        cellWidth - .002f, cellHeight * .235f), NeedleTypeCatalog.Name(type), narrow ? 15 : 17,
                        new Color(1f, .94f, .76f));
                }
                if (TryGetComponent<RecoveryBlindbox>(out var box) && box.CompleteRound(out var model, out int owned, out int total))
                {
                    bool zh = GameLocalization.CurrentCode.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
                    float y = narrow ? .165f : .209f;
                    float h = narrow ? .065f : .078f;
                    var strip = Region("Round blindbox", .045f,y,.91f,h).gameObject.AddComponent<Image>();
                    strip.color = new Color(.035f,.16f,.14f,.98f);
                    strip.raycastTarget = false;
                    var portrait = Region("Round blindbox portrait",.055f,y,.075f,h).gameObject.AddComponent<RawImage>();
                    portrait.raycastTarget = false;
                    var fitter = portrait.gameObject.AddComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
                    fitter.aspectRatio = 1;
                    box.ShowResultPortrait(portrait);
                    Caption(Region("Round model name",.13f,y,.31f,h),(zh ? "本局盲盒 · " : "Round blind box · ") + box.RewardName(model,zh),22,Color.white);
                    Caption(Region("Unlocked models",.44f,y,.23f,h),(zh ? "累计已解锁 " : "Unlocked ") + owned + "/" + total,19,Color.white);
                    int left = total-owned;
                    Caption(Region("Remaining models",.67f,y,.28f,h), left == 0 ? (zh ? "模型已全部解锁" : "All models unlocked") :
                        (zh ? $"还有 {left} 个待解锁" : $"{left} left to unlock"),24,new Color(1,.83f,.38f));
                }
            }
            else
            {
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
            if (GameLocalization.CurrentCode.StartsWith("zh",StringComparison.OrdinalIgnoreCase))
            {
                if (!resultCjkFont) resultCjkFont = Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Microsoft JhengHei","Noto Sans CJK SC","PingFang SC"},32);
                if (resultCjkFont) foreach (var caption in clearingResult.GetComponentsInChildren<TMPro.TMP_Text>(true))
                {
                    var node = new GameObject("Localized label",typeof(RectTransform));
                    var rect = (RectTransform)node.transform;
                    rect.SetParent(caption.transform,false);
                    rect.anchorMin=Vector2.zero; rect.anchorMax=Vector2.one; rect.offsetMin=rect.offsetMax=Vector2.zero;
                    var label=node.AddComponent<UnityEngine.UI.Text>();
                    label.font=resultCjkFont; label.text=caption.text; label.color=caption.color;
                    label.alignment=TextAnchor.MiddleCenter; label.raycastTarget=false;
                    label.resizeTextForBestFit=true; label.resizeTextMinSize=10;
                    label.fontSize=label.resizeTextMaxSize=Mathf.Max(12,Mathf.RoundToInt(caption.fontSizeMax));
                    label.fontStyle=FontStyle.Bold; caption.enabled=false;
                }
            }
        }
        static Font resultCjkFont;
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
            workshopIcons = Resources.Load<Texture2D>("WorkshopHud/equipment");
            if (workshopIcons) return workshopIcons;
            string file=Path.Combine(Application.streamingAssetsPath,"WorkshopHud","equipment.png");
            if(File.Exists(file)) {
                var atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(atlas.LoadImage(File.ReadAllBytes(file),true)) workshopIcons=atlas;
                else UnityEngine.Object.Destroy(atlas);
            }
            return workshopIcons;
        }

        internal float OdditySupport(Vector3 at)
        {
            if (PhysicsHay != null) return PhysicsHay.OdditySupport(at);
            if (TryFarmChestColumn(at, out _, out float surface)) return surface;
            return TryFarmChestGround(at, out float floor) ? floor : DomeCenterWorld.y;
        }

        internal float ClearingSurface(Vector3 at)
        {
            if (PhysicsHay != null) return PhysicsHay.SurfaceHeight(at);
            return TryFarmChestColumn(at, out _, out float surface) ? surface : at.y;
        }

        private bool TryFarmChestColumn(Vector3 position, out float floor, out float surface)
        {
            floor = position.y;
            surface = floor;
            var heap = PhysicsHay;
            if (heap != null)
            {
                if (!heap.TryCellAt(position, out int x, out int z) || heap.IsBlocked(z * heap.Width + x))
                    return false;
                surface = heap.SurfaceHeight(position);
                floor = surface - heap.HayDepth(position);
                return true;
            }
            if (UsesPhysicsPile || !UsesFarmTasks || !TryFarmChestGround(position, out floor))
                return false;
            Vector3 origin = new Vector3(position.x, Mathf.Max(floor, DomeCenterWorld.y) + domeHeight + 2f, position.z);
            if (!TryGetNearestDomeRayHit(new Ray(origin, Vector3.down), origin.y - floor, out var hit))
                return false;
            surface = hit.point.y;
            return surface > floor;
        }

        private bool TryFarmChestGround(Vector3 position, out float floor)
        {
            if (TerrainSandService.TryGetTerrainHeight(position, out floor)) return true;
            floor = DomeCenterWorld.y;
            return rendererLayout.PileCount > 0;
        }

        private bool ChestLidExposed(BuriedLikeChest chest)
        {
            // The crate is 0.86 m tall. A cleared lid corner can be reached from a side tunnel.
            foreach (var offset in chest.baseOffsets)
                if (!FarmChestHasCover(chest.model.position + offset * .9f, .8f)) return true;
            return false;
        }

        private bool FarmChestHasCover(Vector3 position, float clearance)
        {
            return UsesPhysicsPile
                ? PhysicsHay != null && PhysicsHay.InHay(position + Vector3.up * clearance)
                : IsAnyHayOccupancyAtWorldPoint(position + Vector3.up * clearance);
        }
        internal long ClearingScore => clearingPoints;
        internal int ActiveRental => rental;
        // Short equipment captions for the narrow milestone rail, in progression order.
        static readonly Dictionary<string,string[]> RailNames=new Dictionary<string,string[]> {
            {"en",new[]{"Hands","Bucket","Shovel","Blower","Laser", "Cyclone Collector", "Gravity Harvester", "Katana"}},
            {"zh-Hans",new[]{"徒手","水桶","铁铲","吹叶机","激光工具", "旋风收草机", "黑洞收割器", "武士刀"}},
            {"zh-Hant",new[]{"徒手","水桶","鐵鏟","吹葉機","雷射工具", "旋風收草機", "黑洞收割器", "武士刀"}},
            {"ru",new[]{"Руки","Ведро","Лопата","Воздуходувка","Лазер", "Циклонный сборщик", "Гравитационный комбайн", "Катана"}},
            {"es",new[]{"Manos","Cubo","Pala","Soplador","Láser", "Recolector ciclónico", "Cosechadora gravitatoria", "Katana"}},
            {"es-419",new[]{"Manos","Balde","Pala","Soplador","Láser", "Recolector ciclónico", "Cosechadora gravitatoria", "Katana"}},
            {"pt-BR",new[]{"Mãos","Balde","Pá","Soprador","Laser", "Coletor ciclônico", "Colheitadeira gravitacional", "Katana"}},
            {"pt-PT",new[]{"Mãos","Balde","Pá","Soprador","Laser", "Coletor ciclónico", "Ceifeira gravitacional", "Katana"}},
            {"de",new[]{"Hände","Eimer","Schaufel","Laubbläser","Laser", "Zyklonsammler", "Gravitationsernter", "Katana"}},
            {"ja",new[]{"素手","バケツ","シャベル","ブロワー","レーザー", "旋風回収機", "重力収穫機", "日本刀"}},
            {"fr",new[]{"Mains","Seau","Pelle","Souffleur","Laser", "Collecteur cyclonique", "Moissonneuse gravitationnelle", "Katana"}},
            {"pl",new[]{"Ręce","Wiadro","Łopata","Dmuchawa","Laser", "Zbieracz cyklonowy", "Kombajn grawitacyjny", "Katana"}},
            {"ko",new[]{"맨손","양동이","삽","송풍기","레이저", "회오리 수집기", "중력 수확기", "일본도"}},
            {"tr",new[]{"Çıplak el","Kova","Kürek","Üfleyici","Lazer", "Siklon Toplayıcı", "Yerçekimi Hasatçısı", "Katana"}},
            {"uk",new[]{"Руки","Відро","Лопата","Повітродувка","Лазер", "Циклонний збирач", "Гравітаційний комбайн", "Катана"}},
            {"it",new[]{"Mani","Secchio","Pala","Soffiatore","Laser", "Raccoglitore ciclonico", "Mietitrice gravitazionale", "Katana"}},
            {"th",new[]{"มือเปล่า","ถังน้ำ","พลั่ว","เครื่องเป่าใบไม้","เลเซอร์", "เครื่องเก็บหญ้าพายุหมุน", "เครื่องเก็บเกี่ยวแรงโน้มถ่วง", "ดาบคาตานะ"}},
            {"cs",new[]{"Ruce","Kbelík","Lopata","Fukar","Laser", "Cyklónový sběrač", "Gravitační kombajn", "Katana"}},
            {"hu",new[]{"Puszta kéz","Vödör","Lapát","Lombfúvó","Lézer", "Ciklongyűjtő", "Gravitációs betakarító", "Katana"}},
            {"nl",new[]{"Handen","Emmer","Schep","Bladblazer","Laser", "Cycloonverzamelaar", "Zwaartekrachtoogster", "Katana"}},
            {"vi",new[]{"Tay không","Xô","Xẻng","Máy thổi lá","Laser", "Máy gom lốc xoáy", "Máy gặt trọng lực", "Kiếm katana"}},
            {"da",new[]{"Hænder","Spand","Skovl","Løvblæser","Laser", "Cyklonopsamler", "Tyngdekrafthøster", "Katana"}},
            {"no",new[]{"Hender","Bøtte","Spade","Løvblåser","Laser", "Syklonoppsamler", "Gravitasjonshøster", "Katana"}},
            {"sv",new[]{"Händer","Hink","Spade","Lövblås","Laser", "Cyklonuppsamlare", "Gravitationsskördare", "Katana"}},
            {"fi",new[]{"Kädet","Ämpäri","Lapio","Lehtipuhallin","Laser", "Syklonikerääjä", "Painovoimakorjuri", "Katana"}},
            {"ro",new[]{"Mâini","Găleată","Lopată","Suflantă","Laser", "Colector ciclonic", "Recoltator gravitațional", "Katana"}},
            {"bg",new[]{"Ръце","Кофа","Лопата","Духалка","Лазер", "Циклонен събирач", "Гравитационен комбайн", "Катана"}},
            {"el",new[]{"Χέρια","Κουβάς","Φτυάρι","Φυσητήρας","Λέιζερ", "Κυκλωνικός συλλέκτης", "Θεριστής βαρύτητας", "Κατάνα"}},
            {"id",new[]{"Tangan","Ember","Sekop","Peniup daun","Laser", "Pengumpul Siklon", "Pemanen Gravitasi", "Katana"}},
            {"ms",new[]{"Tangan","Baldi","Penyodok","Peniup daun","Laser", "Pengumpul Siklon", "Penuai Graviti", "Katana"}},
            {"ar",new[]{"اليدان","دلو","مجرفة","منفاخ أوراق","ليزر", "جامع الأعاصير", "حصادة الجاذبية", "كاتانا"}},
            {"az",new[]{"Əllər","Vedrə","Kürək","Yarpaq üfürən","Lazer", "Siklon toplayıcısı", "Cazibə biçəni", "Katana"}},
            {"my",new[]{"လက်ဗလာ","ရေပုံး","ဂေါ်ပြား","ရွက်မှုတ်စက်","လေဆာ", "လေဝဲကောက်စက်", "ဆွဲငင်အားရိတ်စက်", "ကာတာနာဓား"}},
            {"he",new[]{"ידיים","דלי","את חפירה","מפוח עלים","לייזר", "אוסף ציקלוני", "קוצר כבידה", "קטאנה"}},
            {"hr",new[]{"Ruke","Kanta","Lopata","Puhalo","Laser", "Ciklonski sakupljač", "Gravitacijska žetelica", "Katana"}}
        };
        static readonly Dictionary<string,Font> RailFonts=new Dictionary<string,Font>();
        static Font RailFont(string code) => code=="en" ? GUI.skin.font : FarmFont(code);
        internal static Font FarmFont(string code) {
            string family=code switch {
                "zh-Hans"=>"Microsoft YaHei", "zh-Hant"=>"Microsoft JhengHei",
                "ja"=>"Yu Gothic UI", "ko"=>"Malgun Gothic", "th"=>"Leelawadee UI",
                "en"=>"Segoe UI", _=>GameLocalizationSupplement.OsFontName(code) ?? "Segoe UI"
            };

            if(!RailFonts.TryGetValue(family,out var font))
                RailFonts[family]=font=Font.CreateDynamicFontFromOSFont(family,24);
            return font;
        }
#if UNITY_EDITOR
        internal bool CanPickPreviewEquipment =>
            IsServer && FarmTasksActive && ClearingFarm && !IsPileResetting && !IsVictory &&
            rental == 0 && farmOpeningState != FarmOpeningState.Playing;

        internal int PreviewEquipmentChoiceCount => progressionTools.Length + 1;
        internal int PreviewEquipmentChoice => previewEquipmentTier + 1;

        internal string PreviewEquipmentName(int choice, string code)
        {
            if (choice == 0) return code.StartsWith("zh") ? "跟随进度" : "Follow progress";
            var captions = RailNames.TryGetValue(code, out var localized) ? localized : RailNames["en"];
            return GameLocalizationSupplement.ForDisplay(captions[choice - 1], code);
        }

        internal void SelectPreviewEquipment(int choice)
        {
            if (!CanPickPreviewEquipment || choice < 0 || choice >= PreviewEquipmentChoiceCount) return;
            EquipmentFieldTrial.SelectFarmWeapon();
            if (choice > 0 && progressionTools[choice - 1] == HayTool.Katana)
            {
                previewEquipmentTier = -1;
                StartBurst();
                return;
            }
            previewEquipmentTier = choice - 1;
        }
#endif
        const float EquipmentRailWidth = 223f;
        const float EquipmentRowGap = 91f;
        float EquipmentRowY(int tier, float scale) => Screen.height * .16f + (progressionTools.Length - 1 - tier) * EquipmentRowGap * scale;
        static float ClearingHudScale => Mathf.Min(Screen.height / 850f, Screen.width / 1510f);
        private int eggChestLikes;
        private GUIStyle likeChestLabel;

        private static string FarmActivityText(string text) =>
            GameLocalizationSupplement.ForDisplay(text, GameLocalization.CurrentCode);

        private void DrawLikeChestProgress()
        {
            if (RecoveryGiftPanel.SideHudHidden) return;
            likeChestLabel ??= new GUIStyle(GUI.skin.label);
            likeChestLabel.font = RailFont(GameLocalization.CurrentCode);
            GUI.Label(new Rect(20, Screen.height - 136, 360, 24),
                FarmActivityText(GameLocalization.Format("Like chest: {0} / {1}", eggChestLikes, 200)),
                likeChestLabel);
        }

        Vector3 FarmTarget(PhysicsPlayerController p){
            var pos=Vector3.MoveTowards(p.transform.position,DomeCenterWorld,2.5f);
            var delta=Vector3.ProjectOnPlane(pos-DomeCenterWorld,Vector3.up);
            pos=DomeCenterWorld+Vector3.ClampMagnitude(delta,DomeRadius*.83f);
            pos.y=ClearingSurface(pos);return pos;
        }
        static Transform FarmPart(Transform parent,string label,PrimitiveType shape,Vector3 pos,Vector3 scale,string tint){
            var g=GameObject.CreatePrimitive(shape);g.name=label;g.GetComponent<Collider>().enabled=false;
            g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=scale;
            g.GetComponent<Renderer>().sharedMaterial=RecoveryMarketFixtures.Finish(tint);return g.transform;
        }
        static Transform Block(Transform p,string name,float x,float y,float z,float w,float h,float d,string color){
            return FarmPart(p,name,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(w,h,d),color);
        }

        static Texture2D meterBlade, meterMole, meterBurstBlade;
        void OnGUI()
        {
            if(ProductionCanvasHud.CoveringFarm || ShowingFarmNeedleReveal) return;
            if (!ClearingFarm || IsVictory) return;
            if (DrawFarmOpening() || Event.current.type != EventType.Repaint) return;
            float scale = ClearingHudScale;
            var saved = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            DrawLikeChestProgress();
            PrizeWheelHud(scale);
            if (!RecoveryGiftPanel.SideHudHidden)
            {
                DrawFixedFarmAutomation(scale);
            }
            if(!wheelHelp && Time.time-spinAt>2.35f && (nearestChest!=null || nearNeedleChest)){
                float left = Screen.width / scale * .5f - 68;
                float y = Screen.height / scale * .74f;
                Plate(new Rect(left,y,136,32),new Color32(123,145,100,255),10);
                Plate(new Rect(left+2,y+2,132,28),new Color32(255,244,205,255),8);
                Plate(new Rect(left+6,y+5,24,22),new Color32(25,71,40,255),6);
                var chestLabel = new GUIStyle(GUI.skin.label) { font=RailFont(GameLocalization.CurrentCode), wordWrap=true, alignment=TextAnchor.MiddleCenter, fontSize=15, fontStyle=FontStyle.Bold };
                chestLabel.normal.textColor=new Color32(255,244,205,255);
                GUI.Label(new Rect(left+6,y+4,24,24),"E",chestLabel);
                chestLabel.normal.textColor=new Color32(25,71,40,255);
                GUI.Label(new Rect(left+31,y,99,32),GameLocalizationSupplement.ForDisplay(GameLocalization.Text("Open chest"), GameLocalization.CurrentCode), chestLabel);
            }
            void Plate(Rect rect,Color tint,float radius) {
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint * RecoveryStrawAscension.HudTint,Vector4.zero,Vector4.one*radius);
            }
            if(ProductionCanvasHud.FarmMeterVisible && !RecoveryGiftPanel.SideHudHidden && !IsPileResetting){
                float cx=Screen.width/scale-74, top=Screen.height/scale*.20f;
                bool burstMeter = Bursting;
                if (burstMeter) {
                    // Offset the shared anchor so the badges, track and fill stay together.
                    float phase = (KatanaBurstSeconds - Mathf.Clamp(burstEnd - Time.time, 0f, KatanaBurstSeconds)) * Mathf.PI * 2f;
                    cx += 1.6f * Mathf.Sin(phase * 8f);
                    top += .8f * Mathf.Sin(phase * 11f);
                }
                const float span=298, badge=56, w=29;
                float y=top+badge*.5f, h=span-badge;
                float f=GiftPausedKatana?Mathf.Clamp01(pausedBurst/KatanaBurstSeconds):burstMeter?Mathf.Clamp01((burstEnd-Time.time)/KatanaBurstSeconds):Mathf.Clamp01(energy/1000f);
                Plate(new Rect(cx-w*.5f-3,y-3,w+6,h+6),new Color32(62,43,25,255),4);
                Plate(new Rect(cx-w*.5f-1,y-1,w+2,h+2),new Color32(244,215,143,255),2);
                Plate(new Rect(cx-w*.5f,y,w,h),new Color32(65,77,43,255),0);
                float at=y+h*(1-f);
                if(f>0)Plate(new Rect(cx-w*.5f,at,w,h*f),burstMeter?new Color32(145,222,252,255):new Color32(249,201,85,255),0);
                for(int n=1;n<5;n++)Plate(new Rect(cx-w*.5f,y+h*n/5f,w,1),new Color32(83,61,37,105),0);
                Plate(new Rect(cx-4,at-4,8,8),burstMeter?new Color32(233,253,255,255):new Color32(255,246,190,255),4);
                if(!meterBlade)meterBlade=Resources.Load<Texture2D>("SamuraiHud/katana");
                if(!meterMole)meterMole=Resources.Load<Texture2D>("SamuraiHud/mole");
                if(burstMeter && !meterBurstBlade)meterBurstBlade=Resources.Load<Texture2D>("SamuraiHud/katana-burst");
                var bladeBadge=burstMeter && meterBurstBlade?meterBurstBlade:meterBlade;
                if(bladeBadge)GUI.DrawTexture(new Rect(cx-badge/2,top-badge/2,badge,badge),bladeBadge);
                if(meterMole)GUI.DrawTexture(new Rect(cx-badge/2,top+span-badge/2,badge,badge),meterMole);
                if(meterNoticeLeft>0 && meterGift!=null){
                    if(meterNoticeFrame!=Time.frameCount){meterNoticeFrame=Time.frameCount;meterNoticeLeft-=Time.unscaledDeltaTime;}
                    string code=GameLocalization.CurrentCode;
                    bool zh=code.StartsWith("zh");
                    string title=RecoveryGiftCatalog.LocalizedName(meterGift)??meterGift;
                    string msg=meterAdded+meterStored<=0?(zh?"能量已满":"Energy full"):
                        (meterAdded>0?(zh?"充能 +":"Energy +")+meterAdded.ToString("0.##"):"")+
                        (meterAdded>0 && meterStored>0?"   ":"")+
                        (meterStored>0?(zh?"下轮储备 +":"Reserve +")+meterStored.ToString("0.##"):"");
                    var style=new GUIStyle(GUI.skin.label){font=RailFont(code),fontSize=23,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
                    style.normal.textColor=new Color32(255,245,209,255);
                    var amountStyle=new GUIStyle(style){fontSize=32};
                    amountStyle.normal.textColor=new Color32(255,216,104,255);
                    float width=Mathf.Max(162,Mathf.Max(amountStyle.CalcSize(new GUIContent(msg)).x,style.CalcSize(new GUIContent(title)).x)+32);
                    var box=new Rect(cx-badge/2-width-12,top+span/2-42,width,84);
                    Plate(box,new Color32(231,184,91,255),10);
                    Plate(new Rect(box.x+2,box.y+2,width-4,80),new Color32(49,37,24,248),8);
                    GUI.Label(new Rect(box.x,box.y+4,width,32),title,style);
                    GUI.Label(new Rect(box.x,box.y+34,width,44),msg,amountStyle);
                }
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
        public void Show(UnityEngine.UI.RawImage image,int type,int galleryIndex = -1)
        {
            NeedleRarityVisual.ResolveTypeVisual(type,out var mesh,out var materials);
            if(!mesh){image.enabled=false;return;}
            stage=new UnityEngine.GameObject("Result needle studio");
            bool gallery = galleryIndex >= 0;
            stage.transform.position=new UnityEngine.Vector3(gallery ? (galleryIndex + 1) * 16f : 0,10000,0);
            lens=stage.AddComponent<UnityEngine.Camera>();
            lens.orthographic=true;lens.orthographicSize=1.2f;lens.farClipPlane=8;
            lens.clearFlags=UnityEngine.CameraClearFlags.SolidColor;lens.backgroundColor=UnityEngine.Color.clear;
            lens.cullingMask=1<<30;
            target=new UnityEngine.RenderTexture(gallery ? 256 : 1024,gallery ? 256 : 512,24);lens.targetTexture=target;image.texture=target;
            var fitter=image.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fitter.aspectMode=gallery ? UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent :
                UnityEngine.UI.AspectRatioFitter.AspectMode.HeightControlsWidth;
            fitter.aspectRatio=gallery ? 1f : 2f;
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
            if (gallery)
            {
                pivot.localRotation = UnityEngine.Quaternion.Euler(0f, 25f, 0f);
                StartCoroutine(CaptureGalleryPortrait(light));
            }
            else posePresenter=global::NativeMolePlayer.TreasuryPresenter(stage.transform);
        }

        private System.Collections.IEnumerator CaptureGalleryPortrait(UnityEngine.Light light)
        {
            yield return new UnityEngine.WaitForEndOfFrame();
            if (lens) lens.enabled = false;
            if (light) light.enabled = false;
            pivot = null;
        }
        void Update(){if(pivot)pivot.localRotation=UnityEngine.Quaternion.Euler(0,UnityEngine.Time.unscaledTime*30f,0);posePresenter?.Invoke(UnityEngine.Time.unscaledTime-opened);}
        void OnDestroy(){if(lens)lens.targetTexture=null;if(stage)Destroy(stage);if(target){target.Release();Destroy(target);}}
    }
}
