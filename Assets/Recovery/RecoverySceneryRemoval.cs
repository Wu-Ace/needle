using UnityEngine;
using UnityEngine.SceneManagement;
using NeedleInAHaystack.Gameplay;

// Retire complete scenery roots so their fitted/safety colliders disappear too.
// Hay simulation and Stationary Crew Van are separate roots and stay intact.
public sealed class RecoverySceneryRemoval : MonoBehaviour
{
    public static bool IsRetired(string name)
    {
        return name == "Farm Building Set" || name == "Play Area Fence" ||
            name == "Low Poly Market Model" || name == "Hay Selling Baler" || name == "Pig Claw Machine" ||
            name == "Campfire Area" || name == "Giant gnome tribute statue" ||
            name == "Stylized signs (Move me)" || name == "Basketball Court" ||
            name == "Crew Wardrobe Locker" || name == "Crew Wardrobe Locker (1)" ||
            name == "Automation Purchase Displays" || name == "Full Game Purchase Displays" ||
            name == "Automation Shop Computer" || name == "Online Shop Computer" ||
            name == "Completion Leaderboard" || name == "Free Play Contract Board" ||
            name == "Free Play Needle Collection Board" || name == "Shed Loot A" || name == "Shed Loot B" ||
            name == "Main Menu Barn (Move Me)" || NeedleInAHaystack.FoliageContentPolicy.IsGroundBush(name) ||
            (name.StartsWith("Independent replacement ") && !name.Contains("Mountain"));
    }

    void Awake() { SceneManager.sceneLoaded += Loaded; Refresh(); }
    void OnDestroy() { SceneManager.sceneLoaded -= Loaded; }
    void Loaded(Scene scene, LoadSceneMode mode)
    {
        Refresh();
        var market = GameObject.Find("Tool Market");
        if (market && market.scene == scene && !RecoveryMarketFixtures.ReadyShop)
            StartCoroutine(InstallWhenSpawned(market.transform));
    }

    static System.Collections.IEnumerator InstallWhenSpawned(Transform market)
    {
        while (market && !RecoveryMarketFixtures.ReadyShop)
        {
            var director = HaystackDirector.ActiveLocalDirector;
            if (director && director.IsSpawned && director.gameObject.scene == market.gameObject.scene)
            {
                InstallMarketDisplays(market);
                yield break;
            }
            yield return null;
        }
    }

    static void InstallMarketDisplays(Transform market)
    {
        foreach (var station in market.GetComponentsInChildren<HayToolStationMarker>(true))
            if (station.IsPurchaseDisplay && !RecoveryMarketFixtures.Sells(station.Tool))
                station.gameObject.SetActive(false);
        foreach (var upgrade in market.GetComponentsInChildren<HayGloveUpgradeStationMarker>(true))
            if (!upgrade.IsToolUpgrade || !RecoveryMarketFixtures.Sells(upgrade.UpgradeTool))
                upgrade.gameObject.SetActive(false);
        var director=NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector;
        if(director && director.IsSpawned){
            if (!market.Find("Hayfield market placement"))
            {
                HayToolStationMarker template = null;
                bool hasFan = false;
                foreach (var station in market.GetComponentsInChildren<HayToolStationMarker>())
                {
                    if (!station.IsPurchaseDisplay || !station.InteractionCollider) continue;
                    if (station.Tool == HayTool.Fan) hasFan = true;
                    if (template == null || station.Tool == HayTool.Shovel) template = station;
                }
                if (!hasFan && template) HayToolStationMarker.CreateFanDisplay(market, template.InteractionCollider);
            }
            RecoveryMarketFixtures.PlaceByHay(market,director);
            RecoveryMarketFixtures.BuildShop(market);
        }
        var layout = market.Find("Hayfield market placement");
        if (!layout) return;
        foreach (var station in market.GetComponentsInChildren<NeedleInAHaystack.Gameplay.HayToolStationMarker>(true))
            if (station.IsPurchaseDisplay && station.isActiveAndEnabled && station.DisplayVisual) {
                MakeCounter(station.DisplayVisual, station.InteractionCollider, layout.rotation);
                if(director && director.IsSpawned)RecoveryMarketFixtures.Display(station.DisplayVisual.Find("Market counter"),station.Tool,director);
            }
        foreach (var upgrade in market.GetComponentsInChildren<NeedleInAHaystack.Gameplay.HayGloveUpgradeStationMarker>(true))
            if(upgrade.isActiveAndEnabled && upgrade.DisplayVisual){
                MakeCounter(upgrade.DisplayVisual, upgrade.InteractionCollider, layout.rotation);
                var counter=upgrade.DisplayVisual.Find("Market counter");
                if(director && director.IsSpawned && upgrade.IsToolUpgrade && !upgrade.IsBackpackUpgrade)
                    RecoveryMarketFixtures.Display(counter,upgrade.UpgradeTool,director);
                else RecoveryMarketFixtures.Upgrade(counter,upgrade.IsBackpackUpgrade);
            }
    }

    static void MakeCounter(Transform visual, Collider interaction, Quaternion rotation)
    {
        if (!visual || !interaction || !interaction.gameObject.activeInHierarchy || visual.Find("Market counter")) return;
        var bounds = interaction.bounds;
        // The authored display volume still handles targeting. Only the visible cabinet blocks movement.
        if (!(interaction is MeshCollider mesh && !mesh.convex))
            interaction.isTrigger = true;
        foreach (var oldCollider in visual.GetComponentsInChildren<Collider>(true))
            if (oldCollider != interaction && !oldCollider.isTrigger)
                oldCollider.enabled = false;
        foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>(true))
            if (!renderer.GetComponent<TMPro.TMP_Text>()) renderer.forceRenderingOff = true;

        var counter = GameObject.CreatePrimitive(PrimitiveType.Cube);
        counter.name = "Market counter";
        var collider = counter.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        counter.transform.SetPositionAndRotation(bounds.center, rotation);
        counter.transform.localScale = new Vector3(.52f, .32f, .52f);
        counter.transform.SetParent(visual, true);
        RecoveryMarketFixtures.DressCounter(counter.transform);
    }
    public static void Refresh()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.name == "Tool Market") InstallMarketDisplays(t);
            if (!IsRetired(t.name)) continue;
            Debug.Log("[SceneryRemoval] Disabled " + t.gameObject.scene.name + "/" + t.name +
                " renderers=" + t.GetComponentsInChildren<Renderer>(true).Length +
                " colliders=" + t.GetComponentsInChildren<Collider>(true).Length);
            t.gameObject.SetActive(false);
        }
    }
}
