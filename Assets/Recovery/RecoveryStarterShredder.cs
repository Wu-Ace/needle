using UnityEngine;
using NeedleInAHaystack.Gameplay;
public sealed class RecoveryStarterShredder : MonoBehaviour
{
    internal static HayInventoryWorldItem Seller { get; private set; }
    internal static bool Ready(HaystackDirector director)
    {
        return director &&
            RecoveryMarketFixtures.ReadyShop && RecoveryMarketFixtures.ReadyShop.gameObject.scene == director.gameObject.scene &&
            RecoveryLandscape.PreparedFarm && RecoveryLandscape.PreparedFarm.gameObject.scene == director.gameObject.scene &&
            RecoveryToonHands.PreparedHands && RecoveryToonHands.PreparedHands.gameObject.scene == director.gameObject.scene;
    }
}
