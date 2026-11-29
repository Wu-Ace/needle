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