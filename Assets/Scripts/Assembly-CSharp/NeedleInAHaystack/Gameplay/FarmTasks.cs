using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        private readonly HashSet<int> tutorialBucketHay = new HashSet<int>();
        private double nextFarmTaskCheck;
        // Stage one uses the two negative values of the replicated progress counter for partial input.
        public int FarmLessonInputs => networkMilestoneProgress.Value == -1 ? 1 : networkMilestoneProgress.Value == -2 ? 2 : 0;

        internal void ObserveFarmControls(bool moved, bool sprinted)
        {
            if (!IsServer || !FarmTasksActive || FarmTaskStage != 1) return;
            int previous = FarmLessonInputs;
            int next = previous | (moved ? 1 : 0) | (sprinted ? 2 : 0);
            if (next == previous) return;
            if (next == 3) AdvanceFarmTask(2);
            else
            {
                networkMilestoneProgress.Value = -next;
                MarkRunDirty();
            }
        }

        private Vector3 StarterShredderPoint(Pose spawn, out Vector3 direction)
        {
            direction = Quaternion.AngleAxis(-22f, Vector3.up) * Vector3.ProjectOnPlane(spawn.position - DomeCenterWorld, Vector3.up).normalized;
            return DomeCenterWorld + direction * ((UsesPhysicsPile ? PhysicsFootprintRadius : DomeRadius) + ShredderPlacementVisualFactory.PlacementFootprintRadius + 1.5f);
        }

        private HayInventoryWorldItem FindFarmSellerNear(Vector3 point)
        {
            HayInventoryWorldItem closest = null;
            float best = 64f;
            foreach (var item in HayInventoryWorldItem.ActiveInstances)
            {
                if (!item || !item.IsSpawned || item.Tool != HayTool.Shredder || !item.ToolActive || item.gameObject.scene != gameObject.scene) continue;
                float distance = (item.transform.position - point).sqrMagnitude;
                if (distance < best) { closest = item; best = distance; }
            }
            return closest;
        }

        internal HayInventoryWorldItem FindFarmSellerReplica()
        {
            return PlayerSpawnPoint.TryGetPose(0, gameObject.scene, out var spawn) ? FindFarmSellerNear(StarterShredderPoint(spawn, out _)) : null;
        }

        internal bool AtFarmSeller(PhysicsPlayerController player, bool server)
        {
            if (ClearingFarm) return false;
            var seller = RecoveryStarterShredder.Seller;
            if (!FarmTasksActive || !player || !seller || !seller.IsSpawned || seller.gameObject.scene != gameObject.scene ||
                (!server && !player.ViewCamera)) return false;
            Vector3 eye = server ? player.ServerEyePosition : player.transform.position + Vector3.up;
            Vector3 offset = seller.transform.position + Vector3.up - eye;
            return Mathf.Abs(offset.y) <= 3f && offset.x * offset.x + offset.z * offset.z <= 16f;
        }

        internal bool TryFarmSaleOwner(PhysicsPlayerController player)
        {
            if (!AtFarmSeller(player, false)) return false;
            // A zero direction marks the proximity action on the existing interaction RPC.
            RequestPrimaryInteractionRpc(Vector3.zero, Vector3.zero);
            return true;
        }

        private void SellAtFarmSellerServer(ulong client, PhysicsPlayerController customer, HayInventoryWorldItem seller)
        {
            var station = seller.GetComponentInChildren<HayBalerStationMarker>();
            if (!station) return;
            var hands = customer.GetComponent<HandheldItemController>();
            if (hands)
            {
                SellHeldFarmHay(client, station, hands, HandSide.Left);
                SellHeldFarmHay(client, station, hands, HandSide.Right);
            }
            int index = FindPlayerToolStateIndex(client);
            if (index < 0) return;
            var state = networkPlayerTools[index];
            var slots = EnsureStoredHaySlots(client);
            bool changed = false;
            for (int slot = 0; slot < slots.Length; slot++)
            {
                if (state.GetSlot(slot) != HayTool.Bucket || state.IsSlotUnloading(slot)) continue;
                if (!TrySellFarmBucket(client, station, slots[slot])) continue;
                state.SetStoredHay(slot, slots[slot].Count);
                changed = true;
            }
            if (changed)
            {
                networkPlayerTools[index] = state;
                MarkRunDirty();
            }
        }

        private bool TrySellFarmBucket(ulong client, HayBalerStationMarker station, List<int> stored)
        {
            if (stored == null || stored.Count == 0) return false;
            var sale = stored.FindAll(id => !IsNeedleLogical(id));
            if (sale.Count == 0) return false;
            if (!TryGetCargoPose(sale[0], out var pose))
                pose = new HayStrandPose(sale[0], -1, station.PayoutWorldPosition, Vector3.up, .22f, .018f, Color.yellow);
            if (!TrySpawnHayBaleServer(pose, sale, station.PayoutWorldPosition, Quaternion.identity, false, false, out var bale, .2f, true)) return false;
            bale.SetLastHandlerServer(client);
            TrackBucketHay(HayTool.Bucket, sale);
            if (!CompleteHayDepositServer(station, bale))
            {
                DiscardPromotedHayPieceServer(bale);
                return false;
            }
            stored.RemoveAll(id => !IsNeedleLogical(id));
            return true;
        }

        private void SellHeldFarmHay(ulong client, HayBalerStationMarker station, HandheldItemController hands, HandSide side)
        {
            if (!(hands.GetHeldItem(side) is HayPiecePickup hay) || hay.IsNeedle || !promotedHayPiecePool.Contains(hay)) return;
            if (!hay.TryVoluntaryDropServer(hands, side, out _)) return;
            hay.SetLastHandlerServer(client);
            CompleteHayDepositServer(station, hay);
        }

        private bool UsesFarmTasks => gameObject.scene.name == "NeedleInAHaystack" &&
            !IsCompetitive && !IsImpossible && !IsBonusSearchLevel && !IsRoyaleMatch && !IsNeedleStack;

        public bool FarmTasksActive => IsSpawned && UsesFarmTasks;
        public int FarmTaskStage => Mathf.Clamp(networkMilestoneProgress.Value, 1, 8);
        public int MarketPrice(HayTool tool) =>
            tool == HayTool.Bucket && FarmTasksActive && FarmTaskStage == 4 ? 1 :
            HaystackBalance.GetToolPrice(tool, TargetPlayerCount);

        private void AdvanceFarmTask(int next)
        {
            if (!IsServer || !FarmTasksActive || FarmTaskStage >= next) return;
            networkMilestoneProgress.Value = next;
            MarkRunDirty();
        }

        private bool checkedLegacyFarmSeller;
        private void RemoveLegacyFarmSeller()
        {
            if (checkedLegacyFarmSeller || !IsServer || restoringRun || saveRecoveryRequired ||
                !PlayerSpawnPoint.TryGetPose(0, gameObject.scene, out var spawn)) return;
            var point = StarterShredderPoint(spawn, out var outward);
            var rotation = Quaternion.LookRotation(-outward,Vector3.up);
            for (int index = 0; index < networkToolDrops.Count; index++)
            {
                var drop = networkToolDrops[index];
                if (drop.Tool != HayTool.Shredder || !drop.Active || drop.ShelfParked || drop.MachineState != 1 ||
                    Vector3.ProjectOnPlane(drop.Position-point,Vector3.up).sqrMagnitude > .0025f ||
                    Quaternion.Angle(drop.Rotation,rotation) > 1f) continue;
                var item = FindFarmSellerNear(point);
                if (!item || item.DropId != drop.DropId) return;
                RetireRecycledDropServer(drop.DropId);
                RuntimeNetworkSpawner.DespawnServer(item.NetworkObject);
                MarkRunDirty();
                break;
            }
            checkedLegacyFarmSeller = true;
        }
        private void TickFarmTasks()
        {
            RemoveLegacyFarmSeller();
            int step = FarmTaskStage;
            if (step > 2 || NetworkTimeNow < nextFarmTaskCheck) return;
            nextFarmTaskCheck = NetworkTimeNow + .20;
            foreach (ulong client in NetworkManager.ConnectedClientsIds)
            {
                if (!TryGetConnectedPlayerServer(client, out var player)) continue;
                var hands = player.GetComponent<HandheldItemController>();
                if (hands && (hands.GetHeldItem(HandSide.Left) is HayPiecePickup l && !l.IsNeedle ||
                              hands.GetHeldItem(HandSide.Right) is HayPiecePickup r && !r.IsNeedle)) AdvanceFarmTask(4);
            }
        }

        internal void ObserveDirectFarmSale(HayTool tool)
        {
            if (FarmTaskStage == 2 || FarmTaskStage == 3) AdvanceFarmTask(4);
            else if (tool == HayTool.Bucket && (FarmTaskStage == 5 || FarmTaskStage == 6)) AdvanceFarmTask(7);
        }

        private void TrackBucketHay(HayTool tool, List<int> hay)
        {
            if (!FarmTasksActive || tool != HayTool.Bucket || FarmTaskStage < 5 || FarmTaskStage > 6 || hay == null) return;
            foreach (int id in hay)
                if (id >= 0 && !IsNeedleLogical(id)) tutorialBucketHay.Add(id);
            if (tutorialBucketHay.Count > 0) AdvanceFarmTask(7);
        }

        private void FarmSale(ulong handler, List<int> sold, int credited)
        {
            if (!FarmTasksActive || credited <= 0) return;
            if (FarmTaskStage <= 3 && handler != ulong.MaxValue) AdvanceFarmTask(4);
            if (FarmTaskStage == 6 && sold != null && tutorialBucketHay.Overlaps(sold))
            {
                tutorialBucketHay.Clear();
                AdvanceFarmTask(7);
            }
        }

        private void RestoreFarmTasks(NeedleRunSaveData save)
        {
            checkedLegacyFarmSeller = false;
            tutorialBucketHay.Clear();
            if (save?.farmBucketHay != null) tutorialBucketHay.UnionWith(save.farmBucketHay);
            int step = save?.farmTaskStage ?? 0;
            if (step == 0 && save != null)
            {
                bool ownsBucket = save.toolDrops != null && save.toolDrops.Exists(x => x != null && x.tool == (int)HayTool.Bucket);
                if (!ownsBucket && save.playerInventories != null)
                    ownsBucket = save.playerInventories.Exists(x => x != null && (x.slot0 == (int)HayTool.Bucket || x.slot1 == (int)HayTool.Bucket ||
                        x.slot2 == (int)HayTool.Bucket || x.slot3 == (int)HayTool.Bucket || x.slot4 == (int)HayTool.Bucket || x.slot5 == (int)HayTool.Bucket || x.slot6 == (int)HayTool.Bucket));
                step = save.phase == (int)HayRunPhase.Victory ? 8 : ownsBucket ? 5 : save.processedHay > 0 ? 4 : 1;
            }
            if (step == 3) step = 4;
            if (step == 6) step = 7;
            int partial = save?.farmLessonInputs ?? 0;
            networkMilestoneProgress.Value = step == 1 && (partial == 1 || partial == 2) ? -partial : Mathf.Clamp(step, 1, 8);
            nextFarmTaskCheck = 0;
        }
    }
}
