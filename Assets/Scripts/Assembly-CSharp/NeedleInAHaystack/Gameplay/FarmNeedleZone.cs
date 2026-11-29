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
    }
}