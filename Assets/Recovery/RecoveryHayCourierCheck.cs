using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

internal sealed class RecoveryHayCourierCheck : MonoBehaviour
{
    private IEnumerator Start()
    {
        if (!RecoveryIsolation.PersistentDataPath.EndsWith("HayCourierTest"))
            yield break;
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/HayCourierMouse-20261120"));
        Directory.CreateDirectory(output);
        float deadline = Time.realtimeSinceStartup + 120f;
        ProductionCanvasHud hud = null;
        while (Time.realtimeSinceStartup < deadline)
        {
            hud = FindFirstObjectByType<ProductionCanvasHud>();
            if (hud && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Lobby" && ShaderWarmupGate.IsReady)
                break;
            yield return null;
        }
        if (!hud || Time.realtimeSinceStartup >= deadline)
        {
            Application.Quit(1);
            yield break;
        }
        yield return new WaitForSecondsRealtime(2f);
        typeof(ProductionCanvasHud).GetMethod("StartDefaultCampaignConfirmed", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        while ((!HaystackDirector.ActiveLocalDirector || !FindFirstObjectByType<PhysicsPlayerController>()) && Time.realtimeSinceStartup < deadline)
            yield return null;
        yield return new WaitForSecondsRealtime(8f);
        var pile = HaystackDirector.ActiveLocalDirector;
        var player = FindFirstObjectByType<PhysicsPlayerController>();
        if (!player || !player.ViewCamera || !pile || pile.PhysicsHay == null)
        {
            Application.Quit(1);
            yield break;
        }

        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-courier-model-preview") >= 0)
        {
            CaptureModels(player, pile);
            Application.Quit(0);
            yield break;
        }

        player.ServerCommandTeleport(pile.DomeCenterWorld + new Vector3(0f, 1f, pile.DomeRadius + 0.5f), 0f);
        yield return new WaitForSecondsRealtime(3f);
        var panel = FindFirstObjectByType<RecoveryGiftPanel>();
        player.SetMenuInputMode(false);
        Cursor.lockState = CursorLockMode.Locked;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();
        int beforeKey = panel.QueuedGiftCount;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl, Key.Digit6));
        InputSystem.Update();
        typeof(RecoveryGiftPanel).GetMethod("PollGiftHotkeys", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(panel, null);
        bool hotkey = panel.QueuedGiftCount > beforeKey;
        InputSystem.RemoveDevice(keyboard);
        bool queued = hotkey || panel.Trigger(RecoveryHayCourier.GiftName);
        yield return new WaitForSeconds(.30f);
        var courier = FindFirstObjectByType<RecoveryHayCourier>();
        if (!courier)
        {
            File.WriteAllText(Path.Combine(output, "runtime.txt"), "Queued=" + queued + "; Hotkey=" + hotkey + "; Spawned=false");
            Application.Quit(1);
            yield break;
        }

        long before = pile.PhysicsHay.TotalPieces;
        Vector3 point = courier.transform.position;
        Vector3 toward = courier.transform.forward;
        float yaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
        player.ServerCommandTeleport(point - toward * 1.9f + Vector3.up * .85f, yaw);
        yield return new WaitForSeconds(.2f);
        player.SetMenuInputMode(false);
        Cursor.lockState = CursorLockMode.Locked;
        bool inputReady = player.AcceptGameplayInput;
        int firstModel = courier.ModelIndex;
        float runSwing = courier.RunSwing;
        var camera = player.ViewCamera.transform;
        Quaternion view = camera.rotation;
        Vector3 cameraPosition = camera.position;
        camera.position = courier.transform.position - toward * 1.6f + Vector3.up * .78f;
        Physics.SyncTransforms();
        camera.rotation = Quaternion.LookRotation(courier.transform.position + Vector3.up * .68f - camera.position);
        var texture = new RenderTexture(960, 540, 24);
        var renderCamera = player.ViewCamera;
        renderCamera.targetTexture = texture;
        renderCamera.Render();
        var previousTexture = RenderTexture.active;
        RenderTexture.active = texture;
        var screenshot = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
        screenshot.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        File.WriteAllBytes(Path.Combine(output, "approach.png"), screenshot.EncodeToPNG());
        RenderTexture.active = previousTexture;
        renderCamera.targetTexture = null;
        Destroy(texture);
        Destroy(screenshot);
        var mouse = InputSystem.AddDevice<Mouse>();
        var hands = player.GetComponent<TwoHandGrabController>();
        var update = typeof(TwoHandGrabController).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        Click(mouse, hands, update, MouseButton.Left);
        bool hit = !courier.GetComponent<Collider>().enabled;
        camera.SetPositionAndRotation(cameraPosition, view);
        bool down = !courier.GetComponent<Collider>().enabled;
        float strike = RecoveryHayCourier.StrikePose(player, HandSide.Left);
        float otherHand = RecoveryHayCourier.StrikePose(player, HandSide.Right);
        Vector3 impactOrigin = courier.transform.position;
        yield return new WaitForSeconds(.20f);
        float knockback = Vector3.Dot(courier.transform.position - impactOrigin, toward);
        bool impactAudio = courier.GetComponent<AudioSource>() != null;
        yield return new WaitForSeconds(5.2f);
        long afterHit = pile.PhysicsHay.TotalPieces;

        bool queuedSecond = panel.Trigger(RecoveryHayCourier.GiftName);
        yield return new WaitForSeconds(.4f);
        var second = FindFirstObjectByType<RecoveryHayCourier>();
        bool secondSpawn = second && second.ModelIndex == 1;
        yield return new WaitForSeconds(5.1f);
        long afterDelivery = pile.PhysicsHay.TotalPieces;
        bool hasFarmSpawn = PlayerSpawnPoint.TryGetPose(0, pile.gameObject.scene, out var farmSpawn);
        if (hasFarmSpawn)
        {
            player.ServerCommandTeleport(farmSpawn.position, farmSpawn.rotation.eulerAngles.y);
            yield return new WaitForSeconds(.3f);
        }
        bool queuedThird = panel.Trigger(RecoveryHayCourier.GiftName);
        yield return new WaitForSeconds(.4f);
        bool thirdSpawn = System.Array.Exists(FindObjectsByType<RecoveryHayCourier>(FindObjectsSortMode.None),
            model => model.ModelIndex == 2);
        var third = System.Array.Find(FindObjectsByType<RecoveryHayCourier>(FindObjectsSortMode.None), model => model.ModelIndex == 2);
        bool rightHit = false;
        if (third)
        {
            var thirdForward = third.transform.forward;
            player.ServerCommandTeleport(third.transform.position - thirdForward * 2f + Vector3.up * .85f,
                Mathf.Atan2(thirdForward.x, thirdForward.z) * Mathf.Rad2Deg);
            yield return new WaitForSeconds(.15f);
            camera.position = third.transform.position - thirdForward * 1.9f + Vector3.up * .90f;
            camera.rotation = Quaternion.LookRotation(third.transform.position + Vector3.up * .80f - camera.position);
            player.SetMenuInputMode(false);
            Cursor.lockState = CursorLockMode.Locked;
            Click(mouse, hands, update, MouseButton.Right);
            rightHit = !third.GetComponent<Collider>().enabled && RecoveryHayCourier.StrikePose(player, HandSide.Right) > 0f;
        }
        InputSystem.RemoveDevice(mouse);
        bool passed = rightHit && firstModel == 0 && runSwing > 0.1f && queuedThird && thirdSpawn && queued && hit && down && strike > 0f && otherHand == 0f && knockback > .2f && impactAudio && before == afterHit &&
            queuedSecond && secondSpawn && afterDelivery > afterHit;
        File.WriteAllText(Path.Combine(output, "runtime.txt"),
            $"MVID={GetType().Assembly.ManifestModule.ModuleVersionId}\nHotkey={hotkey}; Left mouse={hit}; Right mouse={rightHit}; Down={down}; Strike={strike:F2}; Opposite hand={otherHand:F2}; Away={knockback:F2}m; Audio source={impactAudio}; Input={inputReady}; Cursor={Cursor.lockState}\nHay={before}->{afterHit}->{afterDelivery}\nFirst model={firstModel}; Run arm swing={runSwing:F1} degrees; Second model={secondSpawn}; Third model from farm spawn={thirdSpawn && hasFarmSpawn}\nPass={passed}");
        Application.Quit(passed ? 0 : 1);
    }

    static void Click(Mouse mouse, TwoHandGrabController hands, MethodInfo update, MouseButton button)
    {
        mouse.MakeCurrent();
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button));
        InputSystem.Update();
        update.Invoke(hands, null);
        InputSystem.QueueStateEvent(mouse, new MouseState());
        InputSystem.Update();
    }

    static void CaptureModels(PhysicsPlayerController player, HaystackDirector pile)
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
        string art = Path.Combine(root, "OriginalRecovery/ArtReplacement/HayCourierConcepts");
        using var reader = new BinaryReader(File.OpenRead(Path.Combine(art, "HayCouriers.mesh")));
        int count = reader.ReadInt32();
        if (count != 3) throw new InvalidDataException("Expected three courier models");

        var center = pile.DomeCenterWorld + Vector3.forward * (pile.DomeRadius + 2.8f);
        TerrainSandService.TryGetTerrainHeight(center, out center.y);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        for (int model = 0; model < count; model++)
        {
            var rig = new GameObject($"Courier preview {model + 1}");
            var point = center + Vector3.left * ((model - 1) * 1.9f);
            TerrainSandService.TryGetTerrainHeight(point, out point.y);
            rig.transform.SetPositionAndRotation(point, Quaternion.Euler(0f, (model - 1) * 14f, 0f));
            int parts = reader.ReadInt32();
            for (int part = 0; part < parts; part++)
            {
                var color = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                int length = reader.ReadInt32();
                var vertices = new Vector3[length];
                var indices = new int[length];
                for (int vertex = 0; vertex < length; vertex++)
                {
                    vertices[vertex] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    indices[vertex] = vertex;
                }
                var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = vertices, triangles = indices };
                mesh.RecalculateNormals();
                var item = new GameObject("Material batch");
                item.transform.SetParent(rig.transform, false);
                item.AddComponent<MeshFilter>().sharedMesh = mesh;
                var material = new Material(shader);
                material.SetColor("_BaseColor", color.gamma);
                item.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        var camera = player.ViewCamera;
        var texture = new RenderTexture(1600, 900, 24);
        camera.targetTexture = texture;
        camera.transform.position = center + new Vector3(0f, 1.62f, 5.3f);
        camera.transform.rotation = Quaternion.LookRotation(center + Vector3.up * 1.21f - camera.transform.position);
        camera.fieldOfView = 43f;
        camera.Render();
        RenderTexture.active = texture;
        var shot = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
        shot.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        var output = Path.Combine(art, "HayCouriers-InGame.png");
        File.WriteAllBytes(output, shot.EncodeToPNG());
        Debug.Log("[HayCourierModelPreview] Rendered " + count + " models from the game camera: " + output);
        camera.targetTexture = null;
        RenderTexture.active = null;
        Destroy(texture);
        Destroy(shot);
    }
}
