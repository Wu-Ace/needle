using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        private readonly List<uint> fixedFarmMachineIds = new();
        private readonly List<GameObject> fixedFarmGhosts = new();
        private Transform fixedFarmBeltSeams;
        private int fixedFarmBeltSeamCount;
        private FixedFarmPart[] fixedFarmPlan;
        private Material fixedFarmGhostWhite;
        private BuriedLikeChest fixedFarmPreviewCrate;
        private bool fixedFarmPreviewUnlocked;
        private bool fixedFarmPreviewExpansionUnlocked;
        private bool fixedFarmUnlockNotice;
        private bool fixedFarmNoticeExpansion;
        private static readonly int[] FixedFarmExpansionNeedles = { 3, 5, 8, 11 };
        private int expansionCount;
        private bool FullyExpanded => expansionCount >= FixedFarmExpansionNeedles.Length;
        private bool ExpansionAvailable => !FullyExpanded &&
            (farmChestNeedlesFound >= FixedFarmExpansionNeedles[expansionCount] || fixedFarmPreviewExpansionUnlocked);
        private long fixedFarmAutomationCleared;
        private float fixedFarmNextScan;
        private bool fixedFarmInstallNear;
        private GUIStyle fixedFarmTitleStyle;
        private GUIStyle fixedFarmBodyStyle;

        private readonly struct FixedFarmPart
        {
            public readonly HayTool Tool;
            public readonly Pose Pose;
            public readonly float Length;

            public FixedFarmPart(HayTool tool, Vector3 position, Quaternion rotation, float length = 0f)
            {
                Tool = tool;
                Pose = new Pose(position, rotation);
                Length = length;
            }
        }

        internal bool IsFixedFarmMachine(uint id) => fixedFarmMachineIds.Contains(id);

        private void RestoreFixedFarmAutomation(NeedleRunSaveData save)
        {
            if (fixedFarmBeltSeams) Destroy(fixedFarmBeltSeams.gameObject);
            fixedFarmBeltSeams = null;
            fixedFarmBeltSeamCount = 0;
            ClearFixedFarmGhosts();
            if (fixedFarmPreviewCrate?.model) Destroy(fixedFarmPreviewCrate.model.gameObject);
            fixedFarmPreviewCrate = null;
            fixedFarmPreviewUnlocked = save?.fixedFarmPreviewUnlocked == true;
            fixedFarmPreviewExpansionUnlocked = save?.fixedFarmPreviewExpansionUnlocked == true;
            fixedFarmUnlockNotice = false;
            fixedFarmNextScan = 0f;
            fixedFarmMachineIds.Clear();
            if (save?.fixedFarmAutomationIds != null) fixedFarmMachineIds.AddRange(save.fixedFarmAutomationIds);
            expansionCount = Mathf.Clamp(Mathf.Max(save?.fixedFarmExpansionCount ?? 0,
                save?.fixedFarmAutomationExpanded == true ? 1 : 0), 0, FixedFarmExpansionNeedles.Length);
            if (expansionCount > 0 && save.fixedFarmExpansionCount == 0) fixedFarmPreviewExpansionUnlocked = false;
            if (save?.fixedFarmAutomationPlan is { Length: > 0 } savedPlan)
            {
                fixedFarmPlan = new FixedFarmPart[savedPlan.Length];
                for (int i = 0; i < savedPlan.Length; i++)
                {
                    var part = savedPlan[i];
                    fixedFarmPlan[i] = new FixedFarmPart(part.tool, part.position, part.rotation, part.length);
                }
            }
            fixedFarmAutomationCleared = save?.fixedFarmAutomationCleared ?? 0;
        }

        private void CaptureFixedFarmAutomation(NeedleRunSaveData save)
        {
            save.fixedFarmAutomationIds = fixedFarmMachineIds.ToArray();
            save.fixedFarmAutomationExpanded = expansionCount > 0;
            save.fixedFarmExpansionCount = expansionCount;
            save.fixedFarmAutomationCleared = fixedFarmAutomationCleared;
            save.fixedFarmPreviewUnlocked = fixedFarmPreviewUnlocked;
            save.fixedFarmPreviewExpansionUnlocked = fixedFarmPreviewExpansionUnlocked;
            if (fixedFarmPlan != null)
            {
                save.fixedFarmAutomationPlan = new NeedleRunSaveData.FixedFarmPartSave[fixedFarmPlan.Length];
                for (int i = 0; i < fixedFarmPlan.Length; i++)
                {
                    var part = fixedFarmPlan[i];
                    save.fixedFarmAutomationPlan[i] = new NeedleRunSaveData.FixedFarmPartSave
                    {
                        tool = part.Tool, position = part.Pose.position, rotation = part.Pose.rotation, length = part.Length
                    };
                }
            }
            else save.fixedFarmAutomationPlan = null;
        }

        private void OpenFixedFarmUnlockNotice(bool expansion)
        {
            fixedFarmUnlockNotice = true;
            fixedFarmNoticeExpansion = expansion;
            fixedFarmNextScan = 0f;
        }

        internal bool CanUseFixedFarmGiftPreview => RecoveryIsolation.FarmAutomationPreview &&
            IsServer && IsSpawned && FarmNeedleChestMode && Phase == HayRunPhase.Searching &&
            !restoringRun && !IsPileResetting;

        internal bool CanUnlockNextFixedFarmPreview => CanUseFixedFarmGiftPreview &&
            (fixedFarmMachineIds.Count == 0 ? !fixedFarmPreviewUnlocked && farmChestNeedlesFound < 1 :
                !FullyExpanded && !ExpansionAvailable);

        internal string FixedFarmGiftPreviewLabel(string code)
        {
            string PreviewText(string source) => GameLocalizationSupplement.ForDisplay(
                GameLocalizationSupplement.ImportedText(source, code), code);
            if (FullyExpanded) return PreviewText("All installed");
            if (!CanUnlockNextFixedFarmPreview) return PreviewText("Install unlocked set");
            return PreviewText("Unlock next automation set");
        }

        internal bool TryUnlockNextFixedFarmPreview()
        {
            if (!CanUnlockNextFixedFarmPreview) return false;
            UnlockFixedFarmPreview(fixedFarmMachineIds.Count != 0);
            return true;
        }

        private void UnlockFixedFarmPreview(bool expansion)
        {
            if (fixedFarmPreviewCrate?.model) Destroy(fixedFarmPreviewCrate.model.gameObject);
            fixedFarmPreviewCrate = null;
            if (expansion) fixedFarmPreviewExpansionUnlocked = true;
            else fixedFarmPreviewUnlocked = true;
            OpenFixedFarmUnlockNotice(expansion);
            MarkRunDirty();
        }
        private bool TickFixedFarmAutomation(PhysicsPlayerController player)
        {
            if (!FarmNeedleChestMode || !IsServer || restoringRun || Phase != HayRunPhase.Searching) return false;
            RefreshFixedFarmBeltSeams();
            var keyboard = Keyboard.current;
            bool interact = player.AcceptGameplayInput && keyboard?.eKey.wasPressedThisFrame == true;
            bool preview = RecoveryIsolation.FarmAutomationPreview;
            bool starter = fixedFarmMachineIds.Count == 0;
            bool needsPreviewCrate = preview && (starter ? !fixedFarmPreviewUnlocked :
                !FullyExpanded && !ExpansionAvailable);
            if (needsPreviewCrate && !fixedFarmUnlockNotice)
            {
                if (fixedFarmPreviewCrate == null)
                {
                    Vector3 point = player.transform.position + player.transform.forward * 2.2f;
                    if (TryFarmChestGround(point, out float floor))
                    {
                        point.y = floor;
                        fixedFarmPreviewCrate = PlaceBuriedChest(point, 0, false, uncovered: true);
                        buriedChests.Remove(fixedFarmPreviewCrate);
                    }
                }
                if (interact && fixedFarmPreviewCrate?.model &&
                    (player.transform.position - fixedFarmPreviewCrate.model.position).sqrMagnitude < 12.25f)
                {
                    UnlockFixedFarmPreview(!starter);
                    return true;
                }
            }

            bool eligible = starter ? farmChestNeedlesFound >= 1 || fixedFarmPreviewUnlocked :
                ExpansionAvailable;
            if (eligible && Time.unscaledTime >= fixedFarmNextScan)
            {
                fixedFarmNextScan = Time.unscaledTime + (fixedFarmPlan == null ? 2f : .3f);
                if (fixedFarmPlan == null)
                {
                    fixedFarmPlan = starter ? FindFixedFarmStarter(player) : FindFixedFarmExpansion(player);
                    if (fixedFarmPlan != null) MarkRunDirty();
                }
                if (fixedFarmPlan != null && fixedFarmGhosts.Count == 0) BuildFixedFarmGhosts();
            }

            if (fixedFarmUnlockNotice)
            {
                if (GiftCoversAutomationGuide || RecoveryYeetCannon.IsFlying(player)) return false;
                if (interact || (player.AcceptGameplayInput && keyboard?.enterKey.wasPressedThisFrame == true))
                {
                    fixedFarmUnlockNotice = false;
                    return true;
                }
                return false;
            }

            fixedFarmInstallNear = fixedFarmPlan != null &&
                HorizontalDistance(player.transform.position, fixedFarmPlan[0].Pose.position) < 4.5f;
            if (!fixedFarmInstallNear || !interact) return false;
            if (InstallFixedFarmPlan())
            {
                if (!starter)
                {
                    expansionCount++;
                    fixedFarmPreviewExpansionUnlocked = false;
                }
                MarkRunDirty();
            }
            return true;
        }

        private FixedFarmPart[] FindFixedFarmStarter(PhysicsPlayerController player)
        {
            var heap = PhysicsHay;
            if (heap == null) return null;
            for (int turn = 0; turn < 16; turn++)
            {
                int step = (turn + 1) / 2 * (turn % 2 == 0 ? -1 : 1);
                Vector3 outward = Quaternion.AngleAxis(step * 22.5f, Vector3.up) * Vector3.forward;
                for (float distance = DomeRadius + 12f; distance > 4f; distance -= .25f)
                {
                    Vector3 edge = DomeCenterWorld + outward * distance;
                    if (!TryFarmChestGround(edge, out float floor) || heap.SurfaceHeight(edge) < floor + 1.1f) continue;
                    edge.y = floor;
                    var claw = edge + outward * 2.3f;
                    var junction = claw + outward * 3.55f;
                    var belt = junction + outward * 4.9f;
                    var press = belt + outward * 4.4f + Vector3.up * .04f;
                    Quaternion flow = Quaternion.LookRotation(outward);
                    var plan = new[]
                    {
                        new FixedFarmPart(HayTool.Clutcher, claw, Quaternion.LookRotation(-outward)),
                        new FixedFarmPart(HayTool.ConveyorTJunction, junction, Quaternion.LookRotation(Vector3.Cross(outward, Vector3.up))),
                        new FixedFarmPart(HayTool.Conveyor, belt, flow),
                        new FixedFarmPart(HayTool.BalePress, press, flow),
                        new FixedFarmPart(HayTool.Conveyor, press + outward * 4.4f - Vector3.up * .08f, flow)
                    };
                    if (FixedFarmPlanBlock(plan, player, checkHay: false) < 0) return plan;
                    break;
                }
            }
            return null;
        }

        private FixedFarmPart[] FindFixedFarmExpansion(PhysicsPlayerController player)
        {
            HayInventoryWorldItem first = null;
            HayInventoryWorldItem junction = null;
            foreach (var item in activeWorldTools)
            {
                if (!item || !item.ToolActive || !IsFixedFarmMachine(item.DropId)) continue;
                if (item.DropId == fixedFarmMachineIds[0]) first = item;
                if (item.Tool == HayTool.ConveyorTJunction) junction = item;
            }
            FixedFarmPart[] best = null;
            int bestScore = int.MinValue;
            if (expansionCount == 0 && first && junction &&
                ConveyorSocket(junction, 2, out var inlet, out var outward) && !ConveyorSocketOccupied(junction, 2))
                ScoreFixedFarmBranch(player, first, junction, inlet, outward, ref best, ref bestScore);
            return best ?? FindPerimeterBranch(player);
        }

        private FixedFarmPart[] FindPerimeterBranch(PhysicsPlayerController player)
        {
            const int sectors = 32;
            var plans = new List<(int score, FixedFarmPart[] parts, HayInventoryWorldItem receiver)>();
            var center = DomeCenterWorld;
            for (int sector = 0; sector < sectors; sector++)
            {
                Vector3 radial = Quaternion.AngleAxis(sector * (360f / sectors), Vector3.up) * Vector3.forward;
                Vector3 claw = default;
                bool found = false;
                for (float distance = DomeRadius + 12f; distance >= 2f; distance -= .75f)
                {
                    var sample = center + radial * distance;
                    if (!TryFarmChestColumn(sample, out float floor, out float top) || top <= floor + .05f) continue;
                    claw = sample + radial * 2.3f;
                    found = TryFarmChestGround(claw, out claw.y);
                    break;
                }
                if (!found) continue;
                Quaternion facing = Quaternion.LookRotation(-radial);
                int yieldScore = FixedFarmClawScore(claw, facing);
                Vector3 start = claw + radial * 1.95f + Vector3.up * .44f;
                foreach (var receiver in activeWorldTools)
                {
                    if (!receiver || !receiver.ToolActive || receiver.Tool != HayTool.Conveyor) continue;
                    int index = fixedFarmMachineIds.IndexOf(receiver.DropId);
                    if (index != 2 && index < 6) continue;
                    Vector3 middle = receiver.ConveyorSurface(.5f);
                    Vector3 side = Vector3.Cross(Vector3.up, receiver.ConveyorTangent(.5f)).normalized;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        Vector3 entry = middle + side * (sign * .62f);
                        Vector3 approach = entry + side * (sign * 2f);
                        for (int turn = -1; turn <= 1; turn++)
                        {
                            var route = new List<FixedFarmPart> { new FixedFarmPart(HayTool.Clutcher, claw, facing) };
                            Vector3 last = start;
                            bool valid = true;
                            if (turn != 0)
                            {
                                Vector3 endRadius = Vector3.ProjectOnPlane(approach - center, Vector3.up);
                                float angle = Vector3.SignedAngle(radial, endRadius, Vector3.up);
                                if (angle * turn < 0f) angle += turn * 360f;
                                if (Mathf.Abs(angle) > 210f) continue;
                                float radius = Mathf.Max(HorizontalDistance(start, center), endRadius.magnitude);
                                int steps = Mathf.CeilToInt(Mathf.Abs(angle) / 15f);
                                for (int n = 1; valid && n < steps; n++)
                                {
                                    Vector3 waypoint = center + Quaternion.AngleAxis(angle * n / steps, Vector3.up) * radial * radius;
                                    if (!TryFarmChestGround(waypoint, out float ground)) { valid = false; break; }
                                    waypoint.y = ground + .44f;
                                    valid = AppendFarmBelts(route, ref last, waypoint);
                                }
                            }
                            if (!valid || !AppendFarmBelts(route, ref last, approach) ||
                                !AppendFarmBelts(route, ref last, entry)) continue;
                            plans.Add((yieldScore - route.Count, route.ToArray(), receiver));
                        }
                    }
                }
            }
            plans.Sort((a, b) => b.score.CompareTo(a.score));
            FixedFarmPart[] clearable = null;
            foreach (var candidate in plans)
            {
                if (FixedFarmPlanBlock(candidate.parts, player, receiver: candidate.receiver) < 0) return candidate.parts;
                if (clearable == null && FixedFarmPlanBlock(candidate.parts, player, false, candidate.receiver) < 0)
                    clearable = candidate.parts;
            }
            return clearable;
        }

        private static bool AppendFarmBelts(List<FixedFarmPart> route, ref Vector3 last, Vector3 end)
        {
            Vector3 origin = last;
            int segments = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(origin, end) / ConveyorLengthPolicy.Maximum));
            for (int i = 1; i <= segments; i++)
            {
                Vector3 next = Vector3.Lerp(origin, end, (float)i / segments);
                if (!ConveyorLengthPolicy.TryPose(last, next, out var pose, out float length)) return false;
                if (route.Count > 1 && Vector3.Dot(route[route.Count - 1].Pose.rotation * Vector3.forward,
                    pose.rotation * Vector3.forward) < -.1f) return false;
                route.Add(new FixedFarmPart(HayTool.Conveyor, pose.position, pose.rotation, length));
                last = next;
            }
            return true;
        }
        private void ScoreFixedFarmBranch(PhysicsPlayerController player, HayInventoryWorldItem first,
            HayInventoryWorldItem junction, Vector3 inlet, Vector3 outward, ref FixedFarmPart[] best, ref int bestScore)
        {
            for (float length = 3f; length <= ConveyorLengthPolicy.Maximum; length += .5f)
            {
                Vector3 start = inlet + outward * length;
                if (!ConveyorLengthPolicy.TryPose(start, inlet, out var belt, out float beltLength)) continue;
                for (int turn = -3; turn <= 3; turn++)
                {
                    Vector3 look = Quaternion.AngleAxis(turn * 18f, Vector3.up) * first.transform.forward;
                    Vector3 claw = start - outward * .35f + look * 1.95f;
                    if (!TryFarmChestGround(claw, out float floor)) continue;
                    claw.y = floor;
                    Quaternion rotation = Quaternion.LookRotation(look);
                    int score = FixedFarmClawScore(claw, rotation);
                    if (score <= bestScore) continue;
                    var candidate = new[]
                    {
                        new FixedFarmPart(HayTool.Clutcher, claw, rotation),
                        new FixedFarmPart(HayTool.Conveyor, belt.position, belt.rotation, beltLength)
                    };
                    if (FixedFarmPlanBlock(candidate, player, false, junction) >= 0) continue;
                    // Prefer open belt paths, while allowing installation through hay.
                    if (FixedFarmPlanBlock(candidate, player, receiver: junction) >= 0) score -= 10000;
                    if (score <= bestScore) continue;
                    best = candidate;
                    bestScore = score;
                }
            }
            }

        private int FixedFarmClawScore(Vector3 position, Quaternion rotation)
        {
            if (PhysicsHay == null) return 0;
            int score = 0;
            for (int depth = 2; depth <= 5; depth++)
                for (int lateral = -2; lateral <= 2; lateral++)
                {
                    Vector3 sample = position + rotation * new Vector3(lateral * .55f, 0f, depth);
                    score += Mathf.Clamp(Mathf.RoundToInt((PhysicsHay.SurfaceHeight(sample) - position.y) * 3f), 0, 12);
                }
            return score;
        }

        private bool FixedFarmHayFreeLine(Vector3 start, Vector3 end, float halfWidth)
        {
            if (PhysicsHay == null) return false;
            int samples = Mathf.Max(1, Mathf.CeilToInt(HorizontalDistance(start, end) * 3f));
            Vector3 side = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(end - start, Vector3.up).normalized) * halfWidth;
            for (int i = 0; i <= samples; i++)
            {
                Vector3 point = Vector3.Lerp(start, end, (float)i / samples);
                if (PhysicsHay.SurfaceHeight(point) > point.y + .55f ||
                    PhysicsHay.SurfaceHeight(point + side) > point.y + .55f ||
                    PhysicsHay.SurfaceHeight(point - side) > point.y + .55f) return false;
            }
            return true;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b) =>
            Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

        private int FixedFarmPlanBlock(FixedFarmPart[] plan, PhysicsPlayerController player, bool checkHay = true,
            HayInventoryWorldItem receiver = null)
        {
            for (int i = 0; i < plan.Length; i++)
            {
                var part = plan[i];
                var pose = part.Pose;
                Vector3 size = part.Tool == HayTool.Conveyor
                    ? new Vector3(1.25f, .6f, ConveyorLengthPolicy.Normalize(part.Length))
                    : AutomationBalance.PlacementSize(part.Tool);
                size = Vector3.Max(size, new Vector3(1.25f, .6f, 1.25f));
                Vector3 flow = pose.rotation * Vector3.forward;
                float half = Mathf.Max(0, size.z * .5f - .25f);
                if (checkHay && !FixedFarmHayFreeLine(pose.position - flow * half, pose.position + flow * half, size.x * .45f))
                    return i;
                Vector3 extent = new Vector3(size.x * .4f, Mathf.Max(.25f, size.y * .4f), Mathf.Max(.35f, half));
                int count = Physics.OverlapBoxNonAlloc(pose.position + Vector3.up * (extent.y + .2f),
                    extent, factoryIntakeHits, pose.rotation, -1, QueryTriggerInteraction.Ignore);
                for (int hit = 0; hit < count; hit++)
                {
                    var collider = factoryIntakeHits[hit];
                    if (receiver && i == plan.Length - 1 && collider && collider.transform.IsChildOf(receiver.transform))
                        continue;
                    if (!collider || collider is TerrainCollider || collider.transform.IsChildOf(player.transform) ||
                        collider.bounds.max.y <= pose.position.y + .25f || IsInsignificantPlacementHay(collider))
                        continue;
                    return i;
                }
            }
            return -1;
        }


        private bool InstallFixedFarmPlan()
        {
            if (fixedFarmPlan == null || networkToolDrops.Count + fixedFarmPlan.Length >= 3000) return false;
            var placed = new List<HayInventoryWorldItem>(fixedFarmPlan.Length);
            foreach (var part in fixedFarmPlan)
            {
                uint id = AllocateToolDropIdServer();
                var item = SpawnWorldToolServer(part.Tool, id, part.Pose, 0, active: true,
                    conveyorLength: part.Length);
                if (!item)
                {
                    foreach (var created in placed)
                        created.NetworkObject.Despawn();
                    return false;
                }
                placed.Add(item);
            }

            foreach (var item in placed)
            {
                fixedFarmMachineIds.Add(item.DropId);
                networkToolDrops.Add(new HayToolDropState(item.DropId, item.Tool, item.transform.position,
                    item.transform.rotation, 0, active: true, shelfParked: false, 0u, 0));
            }
            Physics.SyncTransforms();
            ClearFixedFarmGhosts();
            return true;
        }

        private void RefreshFixedFarmBeltSeams()
        {
            int count = fixedFarmMachineIds.Count;
            if (count < 5 || fixedFarmBeltSeamCount == count) return;
            var machines = new HayInventoryWorldItem[count];
            foreach (var item in activeWorldTools)
            {
                if (!item || !item.IsSpawned || !item.ToolActive) continue;
                int index = fixedFarmMachineIds.IndexOf(item.DropId);
                if (index >= 0) machines[index] = item;
            }
            foreach (var machine in machines)
                if (!machine) return;

            if (fixedFarmBeltSeams) Destroy(fixedFarmBeltSeams.gameObject);
            fixedFarmBeltSeams = new GameObject("Fixed farm conveyor joins").transform;
            fixedFarmBeltSeams.SetParent(transform, false);
            fixedFarmBeltSeamCount = count;

            AddFixedClawChute(machines[0], machines[1], 0);
            AddFixedBeltSeam(machines[1], 1, machines[2], 0);
            AddFixedBeltSeam(machines[2], 1, machines[3], 0);
            AddFixedBeltSeam(machines[3], 1, machines[4], 0);
            if (count < 7) return;
            AddFixedClawChute(machines[5], machines[6], 0);
            AddFixedBeltSeam(machines[6], 1, machines[1], 2);
            for (int i = 7; i + 1 < count; i++)
                if (machines[i].Tool == HayTool.Clutcher)
                    AddFixedClawChute(machines[i], machines[i + 1], 0);
                else if (machines[i + 1].Tool == HayTool.Conveyor)
                    AddFixedBeltSeam(machines[i], 1, machines[i + 1], 0);
        }

        private void AddFixedBeltSeam(HayInventoryWorldItem source, int output,
            HayInventoryWorldItem destination, int input)
        {
            if (!ConveyorSocket(source, output, out var from, out var flow) ||
                !ConveyorSocket(destination, input, out var to, out var outward)) return;
            if (Vector3.ProjectOnPlane(from - to, Vector3.up).sqrMagnitude > .25f ||
                Vector3.Dot(flow, -outward) < .85f) return;

            // The sockets drive gameplay. The model stops short of some machine housings.
            float entryOverlap = destination.Tool == HayTool.BalePress ? .55f : .32f;
            float exitOverlap = source.Tool == HayTool.BalePress ? .55f : .32f;
            AddFixedBeltVisual(from - flow * exitOverlap, to - outward * entryOverlap, .52f);
        }

        private void AddFixedClawChute(HayInventoryWorldItem claw, HayInventoryWorldItem receiver, int input)
        {
            if (!ConveyorSocket(receiver, input, out var intake, out var outward)) return;
            Vector3 outlet = ClutcherPolicy.Outlet(claw.transform);
            Vector3 flow = -outward;
            if (Vector3.ProjectOnPlane(outlet - intake, Vector3.up).sqrMagnitude > 1.21f) return;
            Vector3 entry = intake + flow * .46f;
            AddFixedBeltVisual(outlet + claw.transform.forward * .24f, entry, .42f);
        }

        private void AddFixedBeltVisual(Vector3 start, Vector3 end, float halfWidth)
        {
            Vector3 delta = end - start;
            float length = delta.magnitude;
            if (length < .08f) return;
            Quaternion rotation = Quaternion.LookRotation(delta, Vector3.up);
            Vector3 up = rotation * Vector3.up;
            Vector3 right = rotation * Vector3.right;
            Vector3 center = (start + end) * .5f - up * .025f;
            // Slight underlap hides seams without adding a second collider to the transfer surface.
            AddFixedBeltPiece("Join belt", center - up * .04f, rotation,
                new Vector3(halfWidth * 2f, .08f, length), ConveyorBeltVisualFactory.CornerBeltMaterial);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 rail = center + right * (halfWidth * side);
                AddFixedBeltPiece("Join frame", rail - up * .13f, rotation,
                    new Vector3(.07f, .22f, length), ConveyorBeltVisualFactory.CornerFrameMaterial);
                AddFixedBeltPiece("Join rail", rail + up * .02f, rotation,
                    new Vector3(.075f, .06f, length), ConveyorBeltVisualFactory.CornerRailMaterial);
            }
        }

        private void AddFixedBeltPiece(string name, Vector3 position, Quaternion rotation, Vector3 size, Material material)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = name;
            piece.transform.SetPositionAndRotation(position, rotation);
            piece.transform.localScale = size;
            piece.transform.SetParent(fixedFarmBeltSeams, true);
            var collider = piece.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
        private void BuildFixedFarmGhosts()
        {
            if (!fixedFarmGhostWhite)
            {
                var shader = Shader.Find("Sprites/Default");
                fixedFarmGhostWhite = new Material(shader) { color = new Color(1f, 1f, 1f, .42f) };
            }
            foreach (var part in fixedFarmPlan)
            {
                var position = part.Pose.position;
                var rotation = part.Pose.rotation;
                GameObject ghost;
                if (part.Tool == HayTool.Conveyor)
                {
                    var root = new GameObject("Farm conveyor preview");
                    root.transform.SetPositionAndRotation(position, rotation);
                    ghost = root;
                    FlexibleConveyorCurve.Build(root.transform, ConveyorLengthPolicy.Normalize(part.Length),
                        Vector3.forward, Vector3.forward, ghost: true, valid: true).transform.SetParent(root.transform, true);
                }
                else
                {
                    string resource = AutomationBalance.Resource(part.Tool);
                    var model = string.IsNullOrEmpty(resource) ? null : RecoveryArt.LoadModel(resource);
                    ghost = model ? Instantiate(model) : AutomationExpansionVisuals.Supports(part.Tool)
                        ? AutomationExpansionVisuals.Create(part.Tool) : GameObject.CreatePrimitive(PrimitiveType.Cube);
                    AutomationBalance.ScalePlacedModel(part.Tool, ghost.transform);
                    MachineRemakes.Dress(part.Tool, ghost, placed: false);
                    ghost.transform.SetPositionAndRotation(position, rotation);
                }
                SceneManager.MoveGameObjectToScene(ghost, gameObject.scene);
                ghost.transform.SetParent(transform, true);
                foreach (var collider in ghost.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var behaviour in ghost.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                foreach (var renderer in ghost.GetComponentsInChildren<Renderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++) materials[i] = fixedFarmGhostWhite;
                    renderer.sharedMaterials = materials;
                }
                fixedFarmGhosts.Add(ghost);
            }
        }

        private void ClearFixedFarmGhosts()
        {
            foreach (var ghost in fixedFarmGhosts)
                if (ghost) Destroy(ghost);
            fixedFarmGhosts.Clear();
            fixedFarmPlan = null;
            fixedFarmInstallNear = false;
        }

        private static bool GiftCoversAutomationGuide =>
            RecoveryYeetCannon.NatureVisibilityCamera || HayRainIntro.CoversHud ||
            AirstrikeIntro.CoversHud || TornadoGiftFilm.CoversHud || SharkPaperRelay.CoversHud ||
            RecoveryMeteorLasso.Active || RecoveryHayEngraving.CoversHud || RecoveryStrawAscension.CoversHud;

        private void DrawFixedFarmAutomation(float scale)
        {
            if (!FarmNeedleChestMode || Cursor.lockState != CursorLockMode.Locked || GiftCoversAutomationGuide) return;
            bool pending = fixedFarmMachineIds.Count == 0
                ? farmChestNeedlesFound >= 1 || fixedFarmPreviewUnlocked
                : ExpansionAvailable;
            if (!pending && !fixedFarmUnlockNotice && fixedFarmMachineIds.Count == 0 && !fixedFarmPreviewCrate?.model) return;
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            var ink = new Color32(31, 63, 45, 255);
            var paper = new Color32(255, 244, 205, 255);
            fixedFarmTitleStyle ??= FixedFarmStyle(21, FontStyle.Bold, ink);
            fixedFarmBodyStyle ??= FixedFarmStyle(16, FontStyle.Normal, ink);
            fixedFarmTitleStyle.font = fixedFarmBodyStyle.font = RailFont(GameLocalization.CurrentCode);

            if (fixedFarmUnlockNotice)
            {
                var safe = Screen.safeArea;
                float panelWidth = Mathf.Min(440f, safe.width / scale - 24f);
                var rect = new Rect(safe.xMin / scale + 12f,
                    (Screen.height - safe.yMin) / scale - 148f, panelWidth, 132f);
                if (fixedFarmPlan != null)
                    DrawFixedFarmMarker(fixedFarmPlan[0].Pose.position + Vector3.up * 2.4f, width, height,
                        fixedFarmInstallNear, new Vector2(rect.center.x, rect.y - 34f));
                FixedFarmPanel(rect, ink, paper);
                GUI.Label(new Rect(rect.x + 12, rect.y + 10, rect.width - 24, 32), fixedFarmNoticeExpansion
                    ? (FixedFarmText("Automation branch unlocked"))
                    : (FixedFarmText("Farm automation unlocked")), fixedFarmTitleStyle);
                GUI.Label(new Rect(rect.x + 20, rect.y + 44, rect.width - 40, 54),
                    fixedFarmPlan == null
                        ? (FixedFarmText("Looking for a clear site. The arrow will appear when one is found."))
                        : (FixedFarmText("Follow the arrow to the white outlines. Press E to install. The machines start automatically.")),
                    fixedFarmBodyStyle);
                GUI.Label(new Rect(rect.x + 12, rect.y + 99, rect.width - 24, 25), FixedFarmText("E / Enter  Continue"), fixedFarmBodyStyle);
                return;
            }

            if (fixedFarmPlan != null)
                DrawFixedFarmMarker(fixedFarmPlan[0].Pose.position + Vector3.up * 2.4f, width, height, fixedFarmInstallNear);
            else if (fixedFarmPreviewCrate?.model)
                DrawFixedFarmMarker(fixedFarmPreviewCrate.model.position + Vector3.up * 1.4f, width, height, false);

            string text;
            if (fixedFarmInstallNear)
                text = FixedFarmText("E  Install automation");
            else if (fixedFarmPlan != null)
                text = FixedFarmText("Follow the arrow to the installation site");
            else if (pending)
                text = FixedFarmText("Equipment unlocked. Waiting for a clear site.");
            else if (fixedFarmPreviewCrate?.model)
                text = FixedFarmText("Approach the equipment chest and press E");
            else
                text = FixedFarmClearedLabel();

            if (fixedFarmMachineIds.Count != 0 && (pending || fixedFarmPreviewCrate?.model))
            {
                var total = new Rect(width * .5f - 185f, height - 140f, 370f, 31f);
                FixedFarmPanel(total, ink, paper);
                GUI.Label(total, FixedFarmClearedLabel(), fixedFarmBodyStyle);
            }
            var status = new Rect(width * .5f - 227f, height - 100f, 454f, 41f);
            FixedFarmPanel(status, ink, paper);
            GUI.Label(status, text, fixedFarmTitleStyle);
            if (!pending && fixedFarmMachineIds.Count != 0 && !fixedFarmPreviewCrate?.model)
            {
                string reason = FixedFarmWaitReason();
                if (!string.IsNullOrEmpty(reason))
                {
                    var detail = new Rect(status.x, status.yMax + 3f, status.width, 28f);
                    FixedFarmPanel(detail, ink, paper);
                    GUI.Label(detail, reason, fixedFarmBodyStyle);
                }
            }
        }

        private string FixedFarmWaitReason()
        {
            bool clawFound = false;
            bool allClawsResting = true;
            bool feedingPaused = false;
            foreach (var item in activeWorldTools)
            {
                if (!item || !IsFixedFarmMachine(item.DropId)) continue;
                if (item.Tool != HayTool.Clutcher) continue;
                clawFound = true;
                allClawsResting &= clutcherResting.Contains(item.DropId);
                feedingPaused |= item.Automation.Phase == 4;
            }
            if (feedingPaused) return FixedFarmText("Waiting for the belt to clear");
            if (clawFound && allClawsResting) return FixedFarmText("No hay within reach");
            return string.Empty;
        }
        private string FixedFarmClearedLabel() => GameLocalizationSupplement.ForDisplay(
            GameLocalization.Format("Hay cleared automatically: {0:N0}", fixedFarmAutomationCleared),
            GameLocalization.CurrentCode);

        private static string FixedFarmText(string source) =>
            GameLocalizationSupplement.ForDisplay(GameLocalization.Text(source), GameLocalization.CurrentCode);
        private void DrawFixedFarmMarker(Vector3 point, float width, float height, bool near, Vector2? popupAnchor = null)
        {
            Camera camera = Camera.main;
            if (!camera) return;
            Vector3 screen = camera.WorldToViewportPoint(point);
            Vector2 offset = new Vector2(screen.x - .5f, .5f - screen.y);
            if (screen.z < 0f) offset = -offset;
            if (screen.z < 0f && Mathf.Abs(offset.x) < .05f) offset = Vector2.right;
            bool onScreen = screen.z > 0 && Mathf.Abs(offset.x) < .43f && Mathf.Abs(offset.y) < .34f;
            Vector2 anchor = popupAnchor ?? (onScreen
                ? new Vector2(screen.x * width, (1f - screen.y) * height)
                : new Vector2(width * (.5f + Mathf.Clamp(offset.normalized.x * .43f, -.43f, .43f)),
                    height * (.45f + Mathf.Clamp(offset.normalized.y * .28f, -.28f, .28f))));
            
            // GUI coordinates grow downwards.
            float angle = !popupAnchor.HasValue && (onScreen || near) ? 90f :
                Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            int previousDepth = GUI.depth;
            GUI.depth = -120; // Above the live gift HUD.
            float pulse = .5f - .5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = previousMatrix * Matrix4x4.TRS(anchor, Quaternion.identity, Vector3.one * (1f + .35f * pulse));
            Color flash = Color.Lerp(Color.white, new Color32(255, 209, 70, 255), pulse);
            FixedFarmPanel(new Rect(-24f, -24f, 48f, 48f), flash, new Color32(31, 63, 45, 240));
            var arrowMatrix = GUI.matrix * Matrix4x4.Rotate(Quaternion.Euler(0, 0, angle));
            GUI.matrix = arrowMatrix;
            var arrowColor = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(-15f, -2.5f, 28f, 5f), Texture2D.whiteTexture);
            for (int side = -1; side <= 1; side += 2)
            {
                GUI.matrix = arrowMatrix * Matrix4x4.TRS(Vector3.right * 13f, Quaternion.Euler(0, 0, side * 45f), Vector3.one);
                GUI.DrawTexture(new Rect(-15f, -2.5f, 16f, 5f), Texture2D.whiteTexture);
            }
            GUI.color = arrowColor;
            GUI.matrix = previousMatrix;
            GUI.depth = previousDepth;
        }

        private static GUIStyle FixedFarmStyle(int size, FontStyle font, Color color)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = font, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            style.normal.textColor = color;
            return style;
        }

        private static void FixedFarmPanel(Rect rect, Color border, Color fill)
        {
            var previous = GUI.color;
            GUI.color = border;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
