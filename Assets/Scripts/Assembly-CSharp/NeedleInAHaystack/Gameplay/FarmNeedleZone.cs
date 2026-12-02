using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        internal bool TryGetFarmNeedleZone(out Vector3 center)
        {
            center = default;
            if (!FarmTasksActive || Phase != HayRunPhase.Searching || !NeedlePlaced)
                return false;
            var heap = PhysicsHay;
            if (heap != null && heap.TryGetMarker(NeedleLogicalIndex,out var marker)) {
                center = heap.MarkerPosition(in marker);
                return true;
            }
            if (!TryGetCargoPose(NeedleLogicalIndex,out var pose)) return false;
            center = pose.Root;
            return true;
        }

        const int FarmNeedleChestCount = 15;
        readonly System.Collections.Generic.List<BuriedLikeChest> farmNeedleChests = new();
        bool farmNeedleChestLayout;
        float nextNeedleChestPlacement;
        bool legacyExposedFarmNeedle;
        int farmChestNeedlesFound;
        readonly System.Collections.Generic.List<int> farmChestNeedleTypes = new();


        internal bool FarmAutomationUnlocked => FarmNeedleChestMode && (farmChestNeedlesFound >= 1 || RecoveryIsolation.FarmAutomationPreview);

        bool FarmNeedleChestMode => UsesFarmTasks && !IsFreePlay && !ObjectiveIsHay && !legacyExposedFarmNeedle;

        void RestoreFarmNeedleChests(NeedleRunSaveData save)
        {
            nextNeedleChestPlacement = 0;
            CloseFarmNeedleReveal();
            foreach (var chest in farmNeedleChests)
                if (chest.model) Destroy(chest.model.gameObject);
            farmNeedleChests.Clear();

            farmNeedleChestLayout = save?.farmNeedleChestLayout == true;
            RestoreFixedFarmAutomation(save);
            legacyExposedFarmNeedle = !farmNeedleChestLayout && save?.phase == (int)HayRunPhase.NeedleExposed;
            farmChestNeedlesFound = farmNeedleChestLayout
                ? Mathf.Clamp(save.farmChestNeedlesFound, 0, FarmNeedleChestCount) : 0;
            farmChestNeedleTypes.Clear();
            if (save?.farmChestNeedleTypes != null)
                for (int i = 0; i < Mathf.Min(farmChestNeedlesFound, save.farmChestNeedleTypes.Length); i++)
                    farmChestNeedleTypes.Add(save.farmChestNeedleTypes[i]);
            if (!FarmNeedleChestMode) return;

            if (save != null && Phase == HayRunPhase.Searching && NeedleLogicalIndex >= 0)
            {
                PhysicsHay?.RemoveMarker(NeedleLogicalIndex);
                networkNeedleLogicalIndex.Value = -1;
                networkNeedleCell.Value = -1;
                networkNeedleExposeAtRemaining.Value = 0;
                networkNeedleVisuallyRevealed.Value = false;
            }
            if (!farmNeedleChestLayout) return;
            if (save.farmNeedleChestSpots == null) { farmNeedleChestLayout = false; return; }
            foreach (var spot in save.farmNeedleChestSpots)
            {
                if (farmNeedleChests.Count + farmChestNeedlesFound >= FarmNeedleChestCount) break;
                PlaceBuriedChest(spot.position, 0, false, uncovered: spot.uncovered, needleObjective: true);
            }
            farmNeedleChestLayout = farmNeedleChests.Count + farmChestNeedlesFound == FarmNeedleChestCount;
        }

        void CaptureFarmNeedleChests(NeedleRunSaveData save)
        {
            if (!FarmNeedleChestMode) return;
            save.farmNeedleChestLayout = farmNeedleChestLayout || farmChestNeedlesFound > 0 || farmNeedleChests.Count > 0;
            save.farmChestNeedlesFound = farmChestNeedlesFound;
            save.farmChestNeedleTypes = farmChestNeedleTypes.ToArray();
            CaptureFixedFarmAutomation(save);
            save.farmNeedleChestSpots = farmNeedleChests.ConvertAll(chest => new NeedleRunSaveData.ChestSpot
            {
                position = chest.model.position,
                uncovered = chest.uncovered
            }).ToArray();
        }

        void UpdateFarmNeedleChests()
        {
            if (!FarmNeedleChestMode || restoringRun || Phase != HayRunPhase.Searching) return;
            if (!farmNeedleChestLayout && Time.time >= nextNeedleChestPlacement)
            {
                nextNeedleChestPlacement = Time.time + 3f;
                PlaceFarmNeedleChests(PhysicsHay);
            }
            foreach (var chest in farmNeedleChests)
            {
                if (!chest.uncovered)
                {
                    if (!ChestLidExposed(chest)) continue;
                    chest.uncovered = true;
                    chest.model.gameObject.SetActive(true);
                    MarkRunDirty();
                }
                SettleChest(chest);
            }
        }

        void PlaceFarmNeedleChests(HayHeightfield heap)
        {
            var random = new System.Random(LayoutSeed ^ 0x127AD531);
            var covered = new System.Collections.Generic.List<int>();

            var layeredPositions = new System.Collections.Generic.List<Vector3>();
            if (heap == null)
            {
                float spacing = Mathf.Max(.5f, DomeRadius / 24f);
                for (int z = -24; z <= 24; z++)
                {
                    for (int x = -24; x <= 24; x++)
                    {
                        var sample = DomeCenterWorld + new Vector3(x * spacing, 0f, z * spacing);
                        if (x * x + z * z > 24 * 24) continue;
                        bool hasHay = TryFarmChestColumn(sample, out float floor, out float top);
                        if (!hasHay && !TryFarmChestGround(sample, out floor)) continue;
                        layeredPositions.Add(new Vector3(sample.x, floor, sample.z));
                        if (hasHay && top - floor >= 1.2f) covered.Add(layeredPositions.Count - 1);
                    }
                }
            }
            else
            {
                int stride = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(heap.CellCount / 4096f)));
                for (int z = 0; z < heap.Width; z += stride)
                {
                    for (int x = 0; x < heap.Width; x += stride)
                    {
                        int cell = heap.CellIndex(x, z);
                        if (heap.IsBlocked(cell)) continue;
                        if (heap.UnitsAt(cell) * heap.MetresPerUnit < 1.2f) continue;
                        covered.Add(cell);
                    }
                }
            }
            if (heap == null && covered.Count == 0 && RemainingPileHay > 0 && domeRenderer == null) return;
            if (covered.Count < FarmNeedleChestCount - farmChestNeedlesFound - farmNeedleChests.Count) return;

            Vector3 PositionFor(int cell)
            {
                return heap == null ? layeredPositions[cell] : heap.CellCenter(cell % heap.Width, cell / heap.Width);
            }

            for (int index = farmNeedleChests.Count + farmChestNeedlesFound; index < FarmNeedleChestCount; index++)
            {
                var candidates = covered;
                if (candidates.Count == 0) break;
                int chosen = 0;
                float bestSpacing = -1;
                for (int attempt = 0; attempt < 32; attempt++)
                {
                    int sample = random.Next(candidates.Count);
                    int cell = candidates[sample];
                    var position = PositionFor(cell);
                    float spacing = float.PositiveInfinity;
                    foreach (var other in farmNeedleChests)
                    {
                        var offset = other.model.position - position;
                        spacing = Mathf.Min(spacing, offset.x * offset.x + offset.z * offset.z);
                    }
                    if (spacing <= bestSpacing) continue;
                    chosen = sample;
                    bestSpacing = spacing;
                }

                int selected = candidates[chosen];
                candidates[chosen] = candidates[candidates.Count - 1];
                candidates.RemoveAt(candidates.Count - 1);
                var spot = PositionFor(selected);
                float depth;
                float surface;
                if (heap != null)
                {
                    depth = heap.HayDepth(spot);
                    surface = heap.SurfaceHeight(spot);
                }
                else
                {
                    if (TryFarmChestColumn(spot, out float floor, out surface))
                        depth = Mathf.Max(0f, surface - floor);
                    else
                    {
                        surface = spot.y;
                        depth = 0f;
                    }
                }
                // Five chests in each depth band, spread across the pile.
                float fraction = .12f + (index % 3) * .25f + (float)random.NextDouble() * .15f;
                spot.y = surface - Mathf.Min(depth, Mathf.Max(1.15f, depth * fraction));
                spot.y = Mathf.Min(spot.y, MinChestSurface(spot) - 1.15f);
                bool buried = spot.y >= surface - depth;
                for (int k = 0; buried && k < 5; k++)
                {
                    var offset = k == 4 ? Vector3.zero : new Vector3((k & 1) == 0 ? -.58f : .58f, 0, (k & 2) == 0 ? -.5f : .5f);
                    buried = FarmChestHasCover(spot + offset * .9f, .8f) && FarmChestHasCover(spot + offset, 1.02f);
                }
                if (!buried) { index--; continue; }
                PlaceBuriedChest(spot, 0, false, needleObjective: true);
            }
            farmNeedleChestLayout = farmNeedleChests.Count + farmChestNeedlesFound == FarmNeedleChestCount;
            MarkRunDirty();
        }

        private AudioSource farmNeedleRevealAudio;

        void CollectFarmChestNeedle(BuriedLikeChest chest)
        {
            int findId = int.MaxValue - farmChestNeedlesFound;
            fieldGuide ??= new NeedleFieldGuide();
            int type = fieldGuide.ChooseFarmType(LayoutSeed, networkFreePlayResetCount.Value,
                farmChestNeedlesFound, FarmNeedleChestCount, out farmNeedleRevealIsNew);
            fieldGuide.Record(LayoutSeed, networkFreePlayResetCount.Value, false, findId, type);
            leaderboardNeedlesFound.Add(findId);
            while (farmChestNeedleTypes.Count < farmChestNeedlesFound)
                farmChestNeedleTypes.Add(FarmChestGalleryType(farmChestNeedleTypes.Count));
            farmChestNeedleTypes.Add(type);
            farmChestNeedlesFound++;
            farmNeedleRevealType = type;
            var revealClip = Resources.Load<AudioClip>("Audio/FarmNeedleChestReveal");
            if (revealClip != null)
            {
                if (farmNeedleRevealAudio == null)
                {
                    farmNeedleRevealAudio = gameObject.AddComponent<AudioSource>();
                    farmNeedleRevealAudio.playOnAwake = false;
                    farmNeedleRevealAudio.spatialBlend = 0f;
                }
                GameplaySfxPlayback.PlayOneShot(farmNeedleRevealAudio, revealClip, 1f);
            }
            if (farmChestNeedlesFound == 1 || System.Array.IndexOf(FixedFarmExpansionNeedles, farmChestNeedlesFound) >= 0) OpenFixedFarmUnlockNotice(farmChestNeedlesFound > 1);
            AdvanceFarmTask(8);
            ChestStrawBurst(chest.model.position, 12, 2f);
            Destroy(chest.model.gameObject);
            if (farmChestNeedlesFound >= FarmNeedleChestCount) FinishClearingNeedle();
            MarkRunDirty();
        }

        private int FarmChestGalleryType(int index)
        {
            if (index < farmChestNeedleTypes.Count)
            {
                int saved = farmChestNeedleTypes[index];
                if (saved >= 0 && saved < NeedleTypeCatalog.Count) return saved;
            }
            int findId = int.MaxValue - index;
            int existing = fieldGuide?.FindRecordedType(LayoutSeed, networkFreePlayResetCount.Value, false, findId) ?? -1;
            return existing >= 0 && existing < NeedleTypeCatalog.Count
                ? existing : CampaignNeedlePolicy.KindFor(LayoutSeed, findId);
        }
        private bool PlaceFarmNeedleAtBase(HayHeightfield heap, int id)
        {
            var random = new System.Random(LayoutSeed ^ id);
            int selected = -1, candidates = 0;
            for (int cell = 0; cell < heap.CellCount; cell++)
            {
                if (heap.IsBlocked(cell) || heap.UnitsAt(cell) < 2) continue;
                if (random.Next(++candidates) == 0) selected = cell;
            }
            if (selected < 0) return false;
            heap.SetMarker(id, selected, 0);
            return true;
        }
    }
}