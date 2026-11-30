using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class RecoveryStreamerTPose : MonoBehaviour
{
    private static readonly string[] Arguments = Environment.GetCommandLineArgs();

    [RuntimeInitializeOnLoadMethod]
    public static void Install()
    {
        if (!Arguments.Contains("-streamer-tpose-preview")) return;
        var host = new GameObject("Streamer T-pose preview");
        DontDestroyOnLoad(host);
        host.AddComponent<RecoveryStreamerTPose>();
    }

    private IEnumerator Start()
    {
        bool capture = Arguments.Contains("-streamer-tpose-capture");
        float deadline = Time.realtimeSinceStartup + 150;
        if (capture)
        {
            RecoveryGiftPanel panel = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (SceneManager.GetActiveScene().name == "Lobby" && ShaderWarmupGate.IsReady)
                    panel = FindFirstObjectByType<RecoveryGiftPanel>();
                if (panel) break;
                yield return null;
            }
            var session = FindFirstObjectByType<GameNetworkSession>();
            if (!panel || !session) { Application.Quit(2); yield break; }
            using (var socket = new UdpClient(0))
                typeof(GameNetworkSession).GetField("directPort", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(session, ((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
            if (Arguments.Contains("-streamer-avatar-slot-check"))
            {
                var progress = CampaignProgressService.Instance;
                if (!progress || !progress.StartNewRun(0, 1, 1))
                { Application.Quit(5); yield break; }
                int first = progress.ActiveStreamerAvatar;
                int seed = 2;
                do
                {
                    if (seed > 64 || !progress.StartNewRun(1, seed++, 1))
                    { Application.Quit(6); yield break; }
                } while (progress.ActiveStreamerAvatar == first);
                int second = progress.ActiveStreamerAvatar;
                if (!progress.SelectSlot(0) || progress.ActiveStreamerAvatar != first ||
                    !progress.SelectSlot(1) || progress.ActiveStreamerAvatar != second)
                { Application.Quit(7); yield break; }
                Debug.Log($"[StreamerAvatar] Slot selection check passed: 0={first}, 1={second}; {RecoveryIsolation.PersistentDataPath}");
            }
            panel.StartCoroutine("StartRun");
        }

        while (true)
        {
            var player = FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None)
                .FirstOrDefault(p => p.IsOwner && p.ViewCamera);
            var pile = HaystackDirector.ActiveLocalDirector;
            if (!player || !pile)
            {
                if (capture && Time.realtimeSinceStartup >= deadline) { Application.Quit(3); yield break; }
                yield return new WaitForSecondsRealtime(.25f);
                continue;
            }
            yield return new WaitForSecondsRealtime(4);
            if (!player || !pile) continue;

            Vector3 facing = new Vector3(.757f, 0, .654f).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            float distance = pile.DomeRadius + 12;
            Vector3 midpoint = Ground(pile.DomeCenterWorld + facing * distance);
            int count = Spawn(midpoint, facing, right);
            Debug.Log($"Streamer T-pose: scene={SceneManager.GetActiveScene().name}, count={count}, position={midpoint}, distanceFromPlayer={Vector3.Distance(player.transform.position, midpoint):F1}");
            if (capture)
            {
                yield return new WaitForSecondsRealtime(2);
                yield return new WaitForEndOfFrame();
                Capture(player.ViewCamera, midpoint, facing, count);
                Application.Quit(count == 4 ? 0 : 4);
                yield break;
            }
            int scene = SceneManager.GetActiveScene().handle;
            yield return new WaitUntil(() => SceneManager.GetActiveScene().handle != scene);
        }
    }

    private static Vector3 Ground(Vector3 position)
    {
        var terrain = Physics.RaycastAll(position + Vector3.up * 60, Vector3.down, 120)
            .Where(hit => hit.collider is TerrainCollider).OrderBy(hit => hit.distance).ToArray();
        if (terrain.Length > 0) position.y = terrain[0].point.y;
        return position;
    }

    private static int Spawn(Vector3 center, Vector3 facing, Vector3 right)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var materials = new System.Collections.Generic.Dictionary<Color, Material>();
        var root = new GameObject("Streamer T-pose lineup A–D");
        SceneManager.MoveGameObjectToScene(root, SceneManager.GetActiveScene());
        using var input = new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath, "streamer-tpose.mesh")));
        int count = input.ReadInt32();
        for (int index = 0; index < count; index++)
        {
            var actor = new GameObject($"Streamer {(char)('A' + index)}");
            actor.transform.SetParent(root.transform, false);
            actor.transform.SetPositionAndRotation(
                Ground(center + right * ((count - 1) * .96f - index * 1.92f)) + Vector3.up * .035f,
                Quaternion.LookRotation(facing));
            int parts = input.ReadInt32();
            for (int part = 0; part < parts; part++)
            {
                var color = new Color(input.ReadSingle(), input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                int vertexCount = input.ReadInt32();
                int indexCount = input.ReadInt32();
                var vertices = new Vector3[vertexCount];
                var normals = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    vertices[i] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                    normals[i] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                }
                var triangles = new int[indexCount];
                for (int i = 0; i < indexCount; i++) triangles[i] = input.ReadInt32();
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32, vertices = vertices, normals = normals, triangles = triangles };
                if (!materials.TryGetValue(color, out var material))
                {
                    material = new Material(shader) { color = color };
                    if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .14f);
                    materials.Add(color, material);
                }
                var item = new GameObject($"Part {part + 1}");
                item.transform.SetParent(actor.transform, false);
                item.AddComponent<MeshFilter>().sharedMesh = mesh;
                item.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
        }
        return count;
    }

    private static void Capture(Camera source, Vector3 center, Vector3 facing, int count)
    {
        var camera = new GameObject("T-pose evidence camera").AddComponent<Camera>();
        camera.CopyFrom(source);
        camera.depth = 100;
        camera.cullingMask = -1;
        camera.targetTexture = null;
        camera.fieldOfView = 44;
        camera.transform.position = center + facing * 6.4f + Vector3.up * 2.45f;
        camera.transform.LookAt(center + Vector3.up * 1.34f);
        var target = RenderTexture.GetTemporary(1600, 900, 24);
        var prior = RenderTexture.active;
        var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../Evidence/StreamerTPose-ArtPreview"));
        Directory.CreateDirectory(folder);
        try
        {
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, "in-game.png"), image.EncodeToPNG());
            File.WriteAllText(Path.Combine(folder,"runtime.txt"), $"Scene={SceneManager.GetActiveScene().name}\nModels={count}\nSave={RecoveryIsolation.PersistentDataPath}\n");
        }
        finally
        {
            RenderTexture.active = prior;
            RenderTexture.ReleaseTemporary(target);
            Destroy(image);
            Destroy(camera.gameObject);
        }
    }
}



