using System.Collections;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

public sealed class RecoveryCollectibleHayRain : MonoBehaviour
{
    const int SummitGrowthMultiplier = 20;
    const float PreviousGrowthSeconds = (12f - .3f) / 3f;
    readonly System.Random random = new System.Random();
    internal int SummitTarget { get; private set; }
    internal int SummitPieces { get; private set; }
    internal float GrowthElapsed { get; private set; }

    internal void CancelGrowth()
    {
        StopAllCoroutines();
        enabled = false;
    }

    public static RecoveryCollectibleHayRain Begin(HaystackDirector pile, float duration, RecoveryViewerGifts.Sender sender=null)
    {
        var rain = pile.GetComponent<RecoveryCollectibleHayRain>();
        if (rain && rain.enabled) return rain;
        if (!rain) rain = pile.gameObject.AddComponent<RecoveryCollectibleHayRain>();
        rain.enabled = true;
        rain.StartCoroutine(rain.GrowSummit(pile, duration, sender));
        return rain;
    }

    IEnumerator GrowSummit(HaystackDirector pile, float duration, RecoveryViewerGifts.Sender sender=null)
    {
        SummitPieces = 0;
        GrowthElapsed = 0f;
        var heap = pile.PhysicsHay;

        float budgetRadius = Mathf.Clamp(pile.DomeRadius * .19f, 2.5f, 4.5f);
        float radius = Mathf.Max(1f, pile.DomeRadius);
        float volume = (2f / 3f) * Mathf.PI * radius * radius * Mathf.Max(.5f, pile.DomeHeight);
        float piecesPerCubicMetre = heap?.PiecesPerCubicMetre ?? pile.TotalHayPieces / volume;
        int previousBatch = Mathf.CeilToInt(piecesPerCubicMetre * Mathf.PI * budgetRadius * budgetRadius * 3f) * SummitGrowthMultiplier;
        SummitTarget = Mathf.RoundToInt(previousBatch * (duration / PreviousGrowthSeconds));
        int waves = Mathf.CeilToInt(duration * 17f);
        float growthWindow = duration * .84f;
        float growthInterval = growthWindow / waves;
        float started = Time.unscaledTime;
        yield return null;
        int completedWave = 0;
        while (completedWave < waves && pile.CanDepositHayRain && ReferenceEquals(heap, pile.PhysicsHay))
        {
            float elapsed = Time.unscaledTime - started;
            int dueWave = elapsed >= growthWindow ? waves : Mathf.Min(waves - 1, Mathf.FloorToInt(elapsed / growthInterval));
            if (dueWave > completedWave)
            {
                float fraction=dueWave/(float)waves;
                int increment=(dueWave==waves?SummitTarget:Mathf.RoundToInt(SummitTarget*fraction*(.20f+.80f*fraction)))-SummitPieces;
                SummitPieces += RecoveryYeetCannon.Deposit(pile, sender, () => pile.GrowHayRainPileServer(increment, random));
                if(sender != null) sender.Added = SummitPieces;
                completedWave = dueWave;
            }
            if (completedWave < waves) yield return null;
        }
        GrowthElapsed = Time.unscaledTime - started;
        Debug.Log($"[CollectibleHayRain] summit={SummitPieces}");
        enabled = false;
    }
}
