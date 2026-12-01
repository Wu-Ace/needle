using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class RecoveryYeetCannonCheck : MonoBehaviour
{
    IEnumerator Start()
    {
        bool variants = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-yeet-variants") >= 0;
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/YeetCannon-20261120"));
        bool shots = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-yeet-shot-check") >= 0;
        bool checkDescent = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-yeet-descent-check") >= 0;
        bool checkAirborne = checkDescent || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-yeet-airborne-check") >= 0;
        bool checkBoundary = checkAirborne && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-yeet-boundary-check") >= 0;
        if (variants || shots) output = Path.Combine(output, variants ? "Variants" : "OriginalGrass");
        if (checkAirborne) output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/YeetNoTeleport-20261121"));
        if (checkBoundary) output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/YeetBoundary-20261121"));
        bool checkLoading = checkAirborne && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-yeet-loading-check") >= 0;
        if (checkLoading) output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/YeetLoading-20261121"));
        bool checkFieldCannon = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-field-cannon-removal-check") >= 0;
        if (checkFieldCannon) output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/FieldCannonRemoval-20261121"));
        if (checkDescent) output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/YeetDescent-20261122"));
        bool singleShot = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-yeet-single-count-check") >= 0;
        var outputArg = System.Array.Find(System.Environment.GetCommandLineArgs(),
            arg => arg.StartsWith("-yeet-output=", System.StringComparison.Ordinal));
        if (outputArg != null) output = outputArg.Substring("-yeet-output=".Length);
        Directory.CreateDirectory(output);
        string report = Path.Combine(output, "runtime.txt");
        File.WriteAllText(report, "Save=" + RecoveryIsolation.PersistentDataPath + "\n");
        float deadline = Time.realtimeSinceStartup + 240;
        while ((SceneManager.GetActiveScene().name != "Lobby" || !ShaderWarmupGate.IsReady) &&
               Time.realtimeSinceStartup < deadline) yield return null;
        var session = FindFirstObjectByType<GameNetworkSession>();
        if (!session) { Application.Quit(1); yield break; }
        using (var socket = new System.Net.Sockets.UdpClient(0))
            typeof(GameNetworkSession).GetField("directPort", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(session, ((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        var gifts = GetComponent<RecoveryGiftPanel>();
        bool checkPile = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gift-pile-clearance-check") >= 0;
        if (checkPile)
            typeof(ProductionCanvasHud).GetMethod("ContinueDefaultCampaign", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(FindFirstObjectByType<ProductionCanvasHud>(), null);
        else gifts.StartCoroutine("StartRun");
        while (!HaystackDirector.ActiveLocalDirector && Time.realtimeSinceStartup < deadline) yield return null;
        yield return new WaitForSecondsRealtime(45);
        if (checkPile)
        {
            var director = HaystackDirector.ActiveLocalDirector;
            var heap = director.PhysicsHay;
            if (heap == null) { Debug.LogError("[GiftClearance] Missing campaign hay field"); Application.Quit(1); yield break; }
            var player = Unity.Netcode.NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>();
            bool routedHarvest = gifts.Trigger(RecoveryHarvestGift.GiftName, "{}");
            float until = Time.realtimeSinceStartup + 8f;
            RecoveryHarvestGift harvest;
            while (!(harvest = FindFirstObjectByType<RecoveryHarvestGift>()) && Time.realtimeSinceStartup < until)
                yield return null;
            bool harvestClear = false;
            if (harvest && heap != null)
            {
                var feet = harvest.transform.position;
                var sample = feet - harvest.transform.right * 1.9f;
                heap.AddPieces(sample, .65f, Mathf.CeilToInt(2f * 40f / (64f * heap.MetresPerUnit)));
                yield return null;
                yield return null;
                float surface = heap.SurfaceHeight(sample);
                harvestClear = surface > feet.y + .5f && harvest.transform.position.y >= surface - .02f;
                Debug.Log($"[GiftClearance] Harvest start={feet.y:F2} surface={surface:F2} feet={harvest.transform.position.y:F2}");
            }
            Vector3 slope = director.DomeCenterWorld + Vector3.right * (director.DomeRadius * .65f);
            slope.y = heap.SurfaceHeight(slope) + 1f;
            player.ServerCommandTeleport(slope, player.OwnerYaw);
            yield return new WaitForSecondsRealtime(.4f);
            bool routedYeet = gifts.Trigger("Yeet", "{}");
            GameObject placed;
            until = Time.realtimeSinceStartup + 8f;
            while (!(placed = GameObject.Find("YEET cannon")) && Time.realtimeSinceStartup < until)
                yield return null;
            bool aligned = placed && Vector3.ProjectOnPlane(placed.transform.position - player.Body.position, Vector3.up).magnitude < .05f;
            bool above = placed && placed.transform.position.y > heap.SurfaceHeight(placed.transform.position);
            bool passed = routedHarvest && harvestClear && routedYeet && aligned && above;
            Debug.Log($"[GiftClearance] HarvestClear={harvestClear} YeetAligned={aligned} AboveGrass={above} Pass={passed}");
            Application.Quit(passed ? 0 : 1);
            yield break;
        }
        bool fieldCannonRemoved = !checkFieldCannon ||
            (HaystackDirector.ActiveLocalDirector &&
             !HaystackDirector.ActiveLocalDirector.AllowsTool(HayTool.Cannon) &&
             !FindFirstObjectByType<CannonPresentation>());
        if (checkFieldCannon) File.AppendAllText(report, $"FieldCannonRemoved={fieldCannonRemoved}\n");
        int boosts = 0;
        int groundLaunches = 0;
        bool intervalsPassed = true;
        bool motionPassed = !checkAirborne;
        string groundLaunch = null;
        bool boundaryRecoveryLogged = false;
        var target = Unity.Netcode.NetworkManager.Singleton?.LocalClient?.PlayerObject;
        var ragdoll = target ? target.GetComponent<CrewRagdoll>() : null;
        if (checkAirborne && !ragdoll)
        {
            File.AppendAllText(report, "Airborne check could not find the local player.\n");
            Application.Quit(1);
            yield break;
        }
        if (checkAirborne)
        {
            var director = HaystackDirector.ActiveLocalDirector;
            var player = target.GetComponent<PhysicsPlayerController>();
            var position = director.PileCenter(0) + Vector3.right * (director.DomeRadius + 10f);
            foreach (var terrain in Terrain.activeTerrains)
            {
                var local = position - terrain.transform.position;
                var size = terrain.terrainData.size;
                if (local.x < 0f || local.x >= size.x || local.z < 0f || local.z >= size.z) continue;
                position.y = terrain.SampleHeight(position) + terrain.transform.position.y + 1f;
                break;
            }
            // Set up the outdoor test before delivering any gift.
            player.ServerCommandTeleport(position, player.OwnerYaw);
            yield return new WaitForSecondsRealtime(2f);
        }
        float fireHeight = 0f;
        string result = null;
        Application.LogCallback observe = (message, stack, type) =>
        {
            if (message.StartsWith("[YEET] Apex boost interval="))
            {
                boosts++;
                string seconds = message.Split('=')[1].Split(' ')[0];
                string speed = message.Split('=')[2].Split(' ')[0];
                intervalsPassed &= float.TryParse(seconds, out float interval) && interval >= .18f &&
                    float.TryParse(speed, out float verticalSpeed) && verticalSpeed <= 0f;
                if (checkAirborne) fireHeight = ragdoll.HipsBody.position.y;
            }
            if (message.StartsWith("[YEET] Round peak")) result = message;
            if (message.StartsWith("[YEET] Ground launch displacement=")) { groundLaunch = message; groundLaunches++; }
            if (message.StartsWith("[YEET] Recovered at the play area boundary:")) boundaryRecoveryLogged = true;
        };
        Application.logMessageReceived += observe;
        bool routed = gifts.QueueCopies("Yeet", "{\"event_id\":\"yeet-check-1\"}", checkAirborne || singleShot ? 1 : 3);
        GameObject cannon = null;
        while (!cannon && Time.realtimeSinceStartup < deadline)
        {
            cannon = GameObject.Find("YEET cannon");
            yield return null;
        }
        bool spawned = cannon && cannon.GetComponentsInChildren<MeshRenderer>().Length == 6;
        if (spawned && !shots)
        {
            var camera = new GameObject("YEET inspection camera").AddComponent<Camera>();
            var gameCamera = Camera.main;
            if (gameCamera) camera.CopyFrom(gameCamera);
            camera.depth = 100;
            camera.transform.position = cannon.transform.position + cannon.transform.TransformDirection(new Vector3(5, 2, 3));
            camera.transform.LookAt(cannon.transform.position + Vector3.up * .5f);
            yield return new WaitForEndOfFrame();
            if (variants)
                yield return CaptureVariants(cannon, output);
            else
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "cannon.png"));
            yield return null;
            Destroy(camera.gameObject);
        }
        if (checkAirborne && spawned)
        {
            var player = target.GetComponent<PhysicsPlayerController>();
            var loadingPosition = player.Body.position;
            bool loadingPassed = !checkLoading;
            if (checkLoading)
            {
                yield return new WaitForSeconds(.48f);
                Vector3 feet = player.Body.position - cannon.transform.position;
                loadingPassed = player.Body.isKinematic && Vector3.ProjectOnPlane(feet, Vector3.up).magnitude < .35f;
                int gloves = 0;
                foreach (var renderer in player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (renderer.sharedMesh && renderer.sharedMesh.name == "Original replacement marmouille toon gloves" &&
                        renderer.forceRenderingOff) gloves++;
                loadingPassed &= gloves > 0;
                File.AppendAllText(report, $"LoadedPose={feet} HiddenGloveMeshes={gloves} LoadingPass={loadingPassed}\n");
                yield return CaptureLaunch(output, "loading.png");
            }
            while ((groundLaunch == null || !ragdoll.IsRagdolling ||
                   ragdoll.HipsBody.position.y - loadingPosition.y <= 2f) &&
                   Time.realtimeSinceStartup < deadline) yield return null;
            motionPassed = loadingPassed && groundLaunch != null &&
                float.TryParse(groundLaunch.Split('=')[1].Split(' ')[0], out float jump) && jump < .05f;
            File.AppendAllText(report, groundLaunch + "\n");
            for (int expected = 1; expected <= 2; expected++)
            {
                var hips = ragdoll.HipsBody;
                while (checkDescent && ragdoll.IsRagdolling && hips.linearVelocity.y > -2f &&
                       Time.realtimeSinceStartup < deadline) yield return null;
                float giftHeight = hips.position.y - loadingPosition.y;
                bool airborne = ragdoll.IsRagdolling && giftHeight > 2f && (!checkDescent || hips.linearVelocity.y <= -2f);
                float giftVerticalSpeed = hips.linearVelocity.y;
                routed &= gifts.Trigger("Yeet", $"{{\"event_id\":\"yeet-air-{expected}\"}}");
                while (boosts < expected && Time.realtimeSinceStartup < deadline) yield return null;
                yield return new WaitForSeconds(.16f);
                float rise = hips.position.y - fireHeight;
                motionPassed &= airborne && rise > 1.5f && hips.linearVelocity.y > 8f;
                File.AppendAllText(report, $"Shot={expected} GiftHeight={giftHeight:F2} GiftVerticalSpeed={giftVerticalSpeed:F2} Rise={rise:F2} UpSpeed={hips.linearVelocity.y:F2}\n");
                yield return CaptureLaunch(output, $"air-launch-{expected}.png");
            }
            if (checkBoundary)
            {
                var area = player.CaptureRespawnArea();
                bool placed = false;
                Vector3 expectedPosition = default;
                for (int i = 0; area.HasFence && i < 16; i++)
                {
                    float angle = i * Mathf.PI / 8f;
                    var outside = area.PointNearBoundary(angle, 0f) +
                        new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 6f;
                    if (!TerrainSandService.TryGetTerrainHeight(outside, out float height)) continue;
                    outside.y = height + 1.3f;
                    if (!player.TryFindYeetBoundaryRecoveryServer(outside, out expectedPosition)) continue;
                    placed = ragdoll.RebaseSimulation(outside, Vector3.zero);
                    if (placed) break;
                }
                yield return new WaitForSeconds(.3f);
                bool stayedOutsideDuringRagdoll = placed && player.IsCollapsed &&
                    !area.Contains(ragdoll.HipsBody.position, 0f);
                while (player.IsCollapsed && Time.realtimeSinceStartup < deadline) yield return null;
                var standing = player.Body.position;
                float edgeError = Vector3.ProjectOnPlane(standing - expectedPosition, Vector3.up).magnitude;
                bool recovered = stayedOutsideDuringRagdoll && boundaryRecoveryLogged && !player.IsCollapsed &&
                    area.Contains(standing, 0f) && edgeError < 6f;
                motionPassed &= recovered;
                File.AppendAllText(report, $"HasFence={area.HasFence} BoundaryPlaced={placed} StayedOutsideWhileCollapsed={stayedOutsideDuringRagdoll} EdgeError={edgeError:F2} Recovered={recovered}\n");
            }
        }
        else if (shots && spawned)
        {
            yield return new WaitForSeconds(.82f);
            yield return CaptureLaunch(output, "ground-launch.png");
            for (int expected = 1; expected <= 2; expected++)
            {
                while (boosts < expected && Time.realtimeSinceStartup < deadline) yield return null;
                yield return new WaitForSeconds(.12f);
                yield return CaptureLaunch(output, $"air-launch-{expected}.png");
            }
        }
        while (result == null && Time.realtimeSinceStartup < deadline) yield return null;
        if (result != null)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "round-peak.png"));
            yield return null;
        }
        Application.logMessageReceived -= observe;
        bool pass = fieldCannonRemoved && routed && spawned && boosts == (singleShot && !checkAirborne ? 0 : 2) && groundLaunches == 1 && intervalsPassed && motionPassed && result != null;
        File.AppendAllText(report, $"Routed={routed} Model={spawned} GroundLaunches={groundLaunches} Boosts={boosts} ApexTiming={intervalsPassed} Result={result} Pass={pass}\n");
        Application.Quit(pass ? 0 : 1);
    }

    static IEnumerator CaptureVariants(GameObject cannon, string output)
    {
        var original = cannon.GetComponentsInChildren<MeshRenderer>();
        foreach (var renderer in original) renderer.enabled = false;
        float previousScale = Time.timeScale;
        Time.timeScale = 0f;
        try
        {
            foreach (string name in new[] { "starburst", "oak-cask", "jade-rocket" })
            {
                var (meshes, materials) = RecoveryYeetCannon.ReadModel(
                    Path.Combine(Application.streamingAssetsPath, "YeetVariants", name + ".mesh"));
                var model = new GameObject(name);
                model.transform.SetParent(cannon.transform, false);
                for (int i = 0; i < meshes.Length; i++)
                {
                    var part = new GameObject(materials[i].name);
                    part.transform.SetParent(model.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                    part.AddComponent<MeshRenderer>().sharedMaterial = materials[i];
                }
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(output, name + ".png"));
                yield return null;
                model.SetActive(false);
                Destroy(model);
                foreach (var mesh in meshes) Destroy(mesh);
                foreach (var material in materials) Destroy(material);
            }
        }
        finally
        {
            Time.timeScale = previousScale;
            foreach (var renderer in original) if (renderer) renderer.enabled = true;
        }
    }

    static IEnumerator CaptureLaunch(string output, string filename)
    {
        yield return new WaitForEndOfFrame();
        if (GameObject.Find("YEET launch camera"))
            ScreenCapture.CaptureScreenshot(Path.Combine(output, filename));
        yield return null;
    }
}




