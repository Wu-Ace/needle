using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class RecoveryLiveGiftAudioCheck : MonoBehaviour
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static RecoveryLiveGiftAudioCheck active;
    private readonly HashSet<string> resolved = new HashSet<string>();
    private readonly HashSet<string> playing = new HashSet<string>();
    private string output;
    private int rate;

    public static void Observe(AudioClip original, AudioClip replacement)
    {
        if (active && original && replacement)
            active.resolved.Add(original.name + " => " + replacement.name);
    }

    private IEnumerator Start()
    {
        output = Path.GetFullPath(Path.Combine(Application.dataPath, (Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "-cinematic-gift-audio") ? "../../../../Evidence/CinematicGiftAudio-20261123/Final" : "../../../../Evidence/LiveGiftAudio-20261122")));
        bool focused = Array.IndexOf(Environment.GetCommandLineArgs(), "-live-gift-audio-focused") >= 0;
        bool physical = Array.IndexOf(Environment.GetCommandLineArgs(), "-live-gift-audio-physics") >= 0;
        if (physical)
            output = Path.Combine(output, "Physical");
        else if (focused)
            output = Path.Combine(output, "Focused");
        else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-live-gift-audio-retest") >= 0)
            output = Path.Combine(output, "Retest");
        Directory.CreateDirectory(output);
        Application.runInBackground = true;
        var gifts = GetComponent<RecoveryGiftPanel>();
        var names = new List<string>(gifts.LiveAudioAuditNames);
        names.AddRange(new[] { RecoveryStrawAscension.GiftName, "HayEngraving", RecoveryMeteorLasso.GiftName });
        var args = Environment.GetCommandLineArgs();
        int selected = Array.IndexOf(args, "-live-gift-audio-only");
        if (selected >= 0 && selected + 1 == args.Length)
            selected = -1;
        if (selected >= 0)
        {
            var wanted = new HashSet<string>(args[selected + 1].Split(','));
            names.RemoveAll(name => !wanted.Contains(name));
        }
        // The sequential test needs a placed worker and a jailed player for the corresponding release effects.
        names.Remove("RemoveWorker");
        names.Remove("ReleaseJail");
        if (selected < 0 || args[selected + 1].Contains("RemoveWorker"))
            InsertAfter(names, "Helpers", "RemoveWorker");
        if (selected < 0 || args[selected + 1].Contains("ReleaseJail"))
            InsertAfter(names, "Jail", "ReleaseJail");

        float deadline = Time.realtimeSinceStartup + 150;
        while ((SceneManager.GetActiveScene().name != "Lobby" || !ShaderWarmupGate.IsReady)
               && Time.realtimeSinceStartup < deadline)
            yield return null;
        var session = FindFirstObjectByType<GameNetworkSession>();
        string saveName = physical ? "LiveGiftAudioPhysicsTest" : "LiveGiftAudioTest";
        if (!session || !RecoveryIsolation.PersistentDataPath.EndsWith(saveName, StringComparison.Ordinal))
        {
            Application.Quit(1);
            yield break;
        }
        using (var socket = new System.Net.Sockets.UdpClient(0))
            typeof(GameNetworkSession).GetField("directPort", PrivateInstance)?.SetValue(session,
                ((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        rate = AudioSettings.outputSampleRate;
        if (AudioSettings.speakerMode != AudioSpeakerMode.Stereo || !AudioRenderer.Start())
        {
            Debug.LogError("[GiftAudioAudit] Stereo mixer capture could not start.");
            Application.Quit(2);
            yield break;
        }

        active = this;
        yield return Capture("00-menu", 3, null, gifts);
        if (physical)
        {
            var hud = FindFirstObjectByType<ProductionCanvasHud>();
            typeof(ProductionCanvasHud).GetMethod("StartDefaultCampaignConfirmed", PrivateInstance)?.Invoke(hud, null);
        }
        else
            gifts.StartCoroutine("StartRun");
        deadline = Time.realtimeSinceStartup + 175;
        while ((!HaystackDirector.ActiveLocalDirector ||
                !FindFirstObjectByType<PhysicsPlayerController>()) && Time.realtimeSinceStartup < deadline)
        {
            DiscardFrame();
            yield return null;
        }
        if (!HaystackDirector.ActiveLocalDirector)
        {
            AudioRenderer.Stop();
            Application.Quit(3);
            yield break;
        }
        yield return Capture("00-field-baseline", physical ? 18 : 8, null, gifts);
        if (physical && HaystackDirector.ActiveLocalDirector.PhysicsHay == null)
        {
            Debug.LogError("[GiftAudioAudit] Physics pile unavailable.");
            AudioRenderer.Stop();
            Application.Quit(4);
            yield break;
        }
        for (int index = 0; index < names.Count; index++)
        {
            string name = names[index];
            if (name == "RapidSweep" || name == "HayCourier")
            {
                var pile = HaystackDirector.ActiveLocalDirector;
                var actor = FindFirstObjectByType<PhysicsPlayerController>();
                if (pile && actor)
                    actor.ServerCommandTeleport(pile.DomeCenterWorld + Vector3.back * (pile.DomeRadius + .5f) + Vector3.up, 0f);
                float ready = Time.realtimeSinceStartup + 3f;
                while (Time.realtimeSinceStartup < ready)
                {
                    DiscardFrame();
                    yield return null;
                }
            }
            if (name == "Yeet" || focused && name == "Airdrop")
                yield return PlacePlayerForYeet();
            float length = name == "Jail" ? 4 :
                name == "Airstrike" || name == "Tornado" || name == "ResetGameNow" ? 24 :
                name == "Airdrop" || name == "MeteorLasso" || name == "HotPotato" ? 17 : 10;
            if (focused)
            {
                if (name == "Jail") length = 13;
                if (name == "Airdrop") length = 30;
                if (name == "Tornado") length = 52;
            }
            yield return Capture($"{index + 1:D2}-{name}", length, name, gifts);
        }
        AudioRenderer.Stop();
        active = null;
        Application.Quit(0);
    }

    private static IEnumerator PlacePlayerForYeet()
    {
        var director = HaystackDirector.ActiveLocalDirector;
        var player = FindFirstObjectByType<PhysicsPlayerController>();
        if (!director || !player)
            yield break;
        var position = director.PileCenter(0) + Vector3.right * (director.DomeRadius + 10f);
        foreach (var terrain in Terrain.activeTerrains)
        {
            var local = position - terrain.transform.position;
            var size = terrain.terrainData.size;
            if (local.x < 0f || local.x >= size.x || local.z < 0f || local.z >= size.z)
                continue;
            position.y = terrain.SampleHeight(position) + terrain.transform.position.y + 1f;
            break;
        }
        player.ServerCommandTeleport(position, player.OwnerYaw);
        float until = Time.realtimeSinceStartup + 2f;
        while (Time.realtimeSinceStartup < until)
        {
            DiscardFrame();
            yield return null;
        }
    }

    private static void InsertAfter(List<string> names, string previous, string name)
    {
        int index = names.IndexOf(previous);
        names.Insert(index >= 0 ? index + 1 : names.Count, name);
    }

    private static void DiscardFrame()
    {
        int count = AudioRenderer.GetSampleCountForCaptureFrame() * 2;
        if (count <= 0)
            return;
        using var buffer = new NativeArray<float>(count, Allocator.Temp);
        AudioRenderer.Render(buffer);
    }

    private IEnumerator Capture(string file, float seconds, string gift, RecoveryGiftPanel gifts)
    {
        resolved.Clear();
        playing.Clear();
        bool accepted = gift == null || gifts.Trigger(gift, gift == "HayRain" ? "{\"amount\":1000}" : "{}");
        Debug.Log($"[GiftAudioAudit] Begin {file} accepted={accepted}");
        int frames = 0;
        int bad = 0;
        long samples = 0;
        int remaining = rate * 2 * (int)seconds;
        float deadline = Time.realtimeSinceStartup + seconds * 5 + 25;
        float nextSources = 0;
        using (var stream = File.Create(Path.Combine(output, file + ".wav")))
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(new byte[44]);
            var pcm = new byte[0];
            while (remaining > 0 && Time.realtimeSinceStartup < deadline)
            {
                int count = AudioRenderer.GetSampleCountForCaptureFrame() * 2;
                if (count > 0)
                {
                    using var buffer = new NativeArray<float>(count, Allocator.Temp);
                    if (AudioRenderer.Render(buffer))
                    {
                        frames++;
                        int length = Math.Min(remaining, count);
                        if (pcm.Length < length * 2)
                            pcm = new byte[length * 2];
                        for (int i = 0; i < length; i++)
                        {
                            short sample = (short)(Mathf.Clamp(buffer[i], -1f, 1f) * 32767f);
                            pcm[i * 2] = (byte)sample;
                            pcm[i * 2 + 1] = (byte)(sample >> 8);
                        }
                        writer.Write(pcm, 0, length * 2);
                        samples += length;
                        remaining -= length;
                    }
                    else
                        bad++;
                }
                if (Time.realtimeSinceStartup >= nextSources)
                {
                    nextSources = Time.realtimeSinceStartup + .2f;
                    foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                        if (source.isPlaying && source.clip)
                            playing.Add(source.clip.name);
                }
                yield return null;
            }
            if (samples == 0)
                Debug.LogError("[GiftAudioAudit] Empty capture: " + file);
            stream.Position = 0;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write((int)(36 + samples * 2));
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)2);
            writer.Write(rate);
            writer.Write(rate * 4);
            writer.Write((short)4);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write((int)(samples * 2));
        }
        var report = new List<string>
        {
            $"accepted={accepted}", $"state={gifts.LiveAudioAuditStatus}",
            $"capture_seconds={(double)samples / 2 / rate:F2}", $"frames={frames}", $"render_failures={bad}"
        };
        foreach (string entry in resolved)
            report.Add("resolve\t" + entry);
        foreach (string entry in playing)
            report.Add("playing\t" + entry);
        File.WriteAllLines(Path.Combine(output, file + ".txt"), report);
        Debug.Log($"[GiftAudioAudit] End {file} frames={frames} render_failures={bad}");
    }
}
