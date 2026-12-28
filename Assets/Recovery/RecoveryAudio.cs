using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class RecoveryAudio
{
    private static readonly Dictionary<string, AudioClip> Replacements =
        new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<AudioClip> Owned = new HashSet<AudioClip>();
    private static readonly HashSet<string> Logged = new HashSet<string>(StringComparer.Ordinal);
    private static AssetBundle liveAudio;
    private static AudioClip silence;

    internal static void RegisterGenerated(AudioClip clip) => Owned.Add(clip);

    public static void Install()
    {
        string path = Path.Combine(RecoveryArt.RuntimeFolder, "live-audio");
        if (File.Exists(path))
            liveAudio = AssetBundle.LoadFromFile(path);
        if (!liveAudio)
            Debug.LogWarning("[LiveAudio] Bundle unavailable; using local synthesized sounds.");
    }

    public static AudioClip MenuTrack()
    {
        if (!RecoveryArt.Ready)
            return null;
        var track = LoadReplacement("menu music");
        Owned.Add(track);
        return track;
    }

    public static AudioClip Resolve(AudioClip clip)
    {
        if (!clip || !RecoveryArt.Ready || Owned.Contains(clip) || IsGenerated(clip.name))
        {
            RecoveryLiveGiftAudioCheck.Observe(clip, clip);
            return clip;
        }

        if (!Replacements.TryGetValue(clip.name, out var replacement))
        {
            replacement = LoadReplacement(clip.name);
            Replacements.Add(clip.name, replacement);
            Owned.Add(replacement);
        }

        if (Logged.Add(clip.name))
        {
            try
            {
                Directory.CreateDirectory(RecoveryArt.EvidencePath);
                File.AppendAllText(Path.Combine(RecoveryArt.EvidencePath, "audio-replacements.tsv"),
                    clip.name + "\t" + replacement.name + "\n");
            }
            catch (IOException)
            {
                // Playback remains available if evidence cannot be written.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        RecoveryLiveGiftAudioCheck.Observe(clip, replacement);
        return replacement;
    }

    private static bool IsGenerated(string name)
    {
        switch (name)
        {
            case "Courier whistle":
            case "Courier impact":
            case "Haystack thump":
            case "Meteor storm and sling":
            case "Ascension wind":
            case "Ascension impact":
            case "Procedural Bee Buzz":
            case "Metal Detector Pulse":
            case "Soul Orb hum":
            case "OnAudioFilterReadVcOutput":
            case "VcAudioClip":
                return true;
            default:
                return false;
        }
    }

    private static AudioClip LoadReplacement(string clipName)
    {
        string name = clipName.ToLowerInvariant();
        switch (name)
        {
            case "airstrikemusic": return RecoveryGiftSound.Clip("airstrike-score");
            case "tornadomusic": return RecoveryGiftSound.Clip("tornado-score");
            case "bombingsiren": return RecoveryGiftSound.Clip("airstrike-siren");
            case "bombfalling": return RecoveryGiftSound.Clip("airstrike-fall");
            case "bombfuseloop": return RecoveryGiftSound.Clip("bomb-fuse");
        }
        if (name.StartsWith("lightexplosive", StringComparison.Ordinal))
            return RecoveryGiftSound.Clip("bomb-ignition");
        if (name.StartsWith("bombexplosion", StringComparison.Ordinal))
            return RecoveryGiftSound.Clip("bomb-impact");
        if (name == "goodjobcomrads" || name == "balerdoyoucopy" ||
            name == "affirmativeconfirmationonneedle" || name == "plushie claw drift")
            return Silence();

        string key = GetSynthesisKey(name);
        string asset = key == "music" ? "farm-strings.wav" : key == "chime" ? "wood-click.wav" : null;
        if (name.StartsWith("mixkit-", StringComparison.Ordinal))
        {
            int separator = name.LastIndexOf('-');
            if (int.TryParse(name.Substring(separator + 1), out int id))
                asset = "mixkit-" + id + ".wav";
        }
        else if (name == "diceroll")
            asset = "bigsoundbank-0581.ogg";
        else if (name.StartsWith("dogbark", StringComparison.Ordinal) ||
                 name.StartsWith("doghappy", StringComparison.Ordinal))
            asset = "bigsoundbank-0112.ogg";
        else if (name.StartsWith("horseneigh", StringComparison.Ordinal) || name == "horsewhinny")
            asset = "bigsoundbank-0511.ogg";

        if (asset != null && liveAudio)
        {
            var licensed = liveAudio.LoadAsset<AudioClip>("assets/liveaudio/" + asset);
            if (licensed)
                return licensed;
        }

        if (key == "music" || key == "chime")
            return Silence();

        var generated = RecoveryArt.Bundle.LoadAsset<AudioClip>("assets/art/audio/" + key + ".wav");
        return generated ? generated : Silence();
    }

    private static AudioClip Silence()
    {
        if (!silence)
            silence = AudioClip.Create("Live audio disabled", 2205, 1, 22050, false);
        return silence;
    }

    private static string GetSynthesisKey(string name)
    {
        if (name.Contains("explos") || name.Contains("bomb") || name.Contains("cannon"))
            return "explosion";
        if (name.Contains("music") || name.StartsWith("0", StringComparison.Ordinal) ||
            name.Contains("saloon") || name.Contains("piano") || name == "mud and mayhem2")
            return "music";
        if (name.Contains("thunder") || name.Contains("rain"))
            return "rain";
        if (name.Contains("wind") || name.Contains("storm") || name.Contains("tornado") || name.Contains("cyclone"))
            return "wind";
        if (name.Contains("plane") || name.Contains("vanidle") || name.Contains("helicopter"))
            return "plane";
        if (name.Contains("drill") || name.Contains("vacuum") || name.Contains("machine") || name.Contains("grinder"))
            return "drill";
        if (name.Contains("foot") || name.Contains("step"))
            return "step";
        if (name.Contains("hay") || name.Contains("hand_"))
            return "dig";
        if (name.Contains("night") || name.Contains("owl") || name.Contains("cricket"))
            return "night";
        if (name.Contains("ambien") || name.Contains("forest") || name.Contains("nature"))
            return "day";
        if (name.Contains("button") || name.Contains("tick") || name.Contains("purchase") ||
            name.Contains("found") || name.Contains("interact") || name.Contains("click"))
            return "chime";
        if (name.Contains("lever") || name.Contains("latch"))
            return "latch";
        return "impact";
    }
}

internal sealed class GameplayBackgroundMusic : MonoBehaviour
{
    private AudioSource normal, battle, current;
    private bool normalStarted, battleStarted;
    private static GameplayBackgroundMusic active;
    private readonly HashSet<UnityEngine.Video.VideoPlayer> videos = new HashSet<UnityEngine.Video.VideoPlayer>();

    private void Awake() => active = this;

    internal static void PauseCurrent()
    {
        if (!active) return;
        if (active.current) active.current.Pause();
        active.current = null;
    }

    public static void PlayVideo(UnityEngine.Video.VideoPlayer video)
    {
        if (active)
        {
            active.videos.Add(video);
            PauseCurrent();
        }
        video.Play();
    }

    public static void StopVideo(UnityEngine.Video.VideoPlayer video)
    {
        video.Stop();
        if (active) active.videos.Remove(video);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private AudioSource AddTrack(AudioClip clip)
    {
        if (!clip) return null;
        RecoveryAudio.RegisterGenerated(clip);
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.clip = clip;
        return source;
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (scene.name != "NeedleInAHaystack" || Application.isBatchMode) return;
        var track = Resources.Load<AudioClip>("GameplayMusic/Hyperfun");
        if (!track) return;
        var host = new GameObject("Gameplay BGM");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
        var player = host.AddComponent<GameplayBackgroundMusic>();
        player.normal = player.AddTrack(track);
        player.battle = player.AddTrack(Resources.Load<AudioClip>("GameplayMusic/heavy_battle_1_bpm190"));
        player.Update();
    }

    private void Update()
    {
        if (!normal) return;
        if (videos.Count > 0) videos.RemoveWhere(v => !v || !v.isActiveAndEnabled);
        if (videos.Count > 0 || RecoveryMeteorLasso.Active)
        {
            if (current) current.Pause();
            current = null;
            return;
        }
        var farm = NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector;
        var wanted = farm && farm.KatanaBurstActive && battle ? battle : normal;
        wanted.volume = NeedleInAHaystack.RadioEventDuck.Volume(0.35f);
        if (current == wanted) return;
        if (current) current.Pause();
        current = wanted;
        if (wanted == battle ? battleStarted : normalStarted) current.UnPause();
        else current.Play();
        if (wanted == battle) battleStarted = true;
        else normalStarted = true;
    }
}