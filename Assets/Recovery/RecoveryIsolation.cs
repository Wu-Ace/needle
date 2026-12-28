using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using UnityEngine;
public static class RecoveryIsolation
{
    public static bool Enabled => true;

#if NEEDLE_PLAYER_RELEASE
    public static bool PlayerRelease => true;
#else
    public static bool PlayerRelease => false;
#endif

    internal static bool IsReleasePlay => PlayerRelease
        && !RecoveryFontCheck.LaunchLocaleCheck
        && Array.IndexOf(Environment.GetCommandLineArgs(), "-recovery-locale-test") < 0
        && Array.IndexOf(Environment.GetCommandLineArgs(), "-tiktok-recovery-smoke") < 0
        && Array.IndexOf(Environment.GetCommandLineArgs(), "-tiktok-recovery-classic-smoke") < 0;

    private static string releaseSaveDirectory;

    private static string ReleaseSavePath()
    {
        if (releaseSaveDirectory != null) return releaseSaveDirectory;
        string legacy = Path.GetFullPath(Path.Combine(Application.dataPath, "../../PlayerSaves"));
        string portable = Path.Combine(Path.GetDirectoryName(Application.dataPath), "PlayerSaves");
        string profile = Path.Combine(Application.persistentDataPath, "PlayerSaves");

        // Only recognize the old shared parent folder when it contains game data.
        bool hasLegacy = File.Exists(Path.Combine(legacy, "campaign-save-slots.json"))
            || File.Exists(Path.Combine(legacy, "isolated-playerprefs.json"))
            || File.Exists(Path.Combine(legacy, "local-settings.json"))
            || File.Exists(Path.Combine(legacy, "server-farm.json"))
            || Directory.Exists(Path.Combine(legacy, "Profiles"));
        if (hasLegacy && CanWriteSaves(legacy)) return releaseSaveDirectory = legacy;
        if (Directory.Exists(portable) && CanWriteSaves(portable)) return releaseSaveDirectory = portable;

        foreach (string path in new[] { profile, portable })
        {
            if (!Path.IsPathRooted(path)) continue;
            try
            {
                if (!Directory.Exists(path) && hasLegacy)
                    ImportLegacySaves(legacy, path);
                Directory.CreateDirectory(path);
                if (CanWriteSaves(path)) return releaseSaveDirectory = path;
            }
            catch (IOException error) { Debug.LogWarning("[PlayerSaves] " + error.Message); }
            catch (UnauthorizedAccessException error) { Debug.LogWarning("[PlayerSaves] " + error.Message); }
        }
        throw new IOException("Cannot write game saves in the Windows user profile or game folder.");
    }

    private static bool CanWriteSaves(string path)
    {
        try
        {
            using (new FileStream(Path.Combine(path, Guid.NewGuid().ToString("N") + ".tmp"),
                FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static void ImportLegacySaves(string source, string destination)
    {
        // Publish only a complete copy and leave the original save tree intact.
        string staging = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        Directory.CreateDirectory(staging);
        try
        {
            CopySaveDirectory(source, staging);
            try { Directory.Move(staging, destination); }
            catch (IOException) when (Directory.Exists(destination)) { }
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
    }

    private static void CopySaveDirectory(string source, string destination)
    {
        foreach (var file in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
            string target = Path.Combine(destination, file.Name);
            if ((file.Attributes & FileAttributes.Directory) != 0)
            {
                Directory.CreateDirectory(target);
                CopySaveDirectory(file.FullName, target);
            }
            else
            {
                File.Copy(file.FullName, target);
                File.SetAttributes(target, File.GetAttributes(target) & ~FileAttributes.ReadOnly);
            }
        }
    }
    internal static bool ReviewRun => Array.IndexOf(Environment.GetCommandLineArgs(), "-farm-review") >= 0;
    private static readonly bool farmAutomationPreviewArgument =
        Array.IndexOf(Environment.GetCommandLineArgs(), "-farm-automation-preview") >= 0;

    internal static bool FarmAutomationPreview => farmAutomationPreviewArgument;

    public static string PersistentDataPath
    {
        get
        {
            if (FarmAutomationPreview)
            {
                string save = Path.Combine(Path.GetDirectoryName(Application.dataPath), "FarmAutomationPreviewSave");
                Directory.CreateDirectory(save);
                return save;
            }
#if UNITY_EDITOR
#endif
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(EquipmentFieldTrial.SessionKey, false))
                return Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(Application.dataPath), "EquipmentFieldTrialSave")).FullName;
            if (UnityEditor.SessionState.GetBool("SlingCheckRunning",false)) { var d=Path.GetFullPath(Path.Combine(Application.dataPath,"../Logs/SlingCheck/Save")); Directory.CreateDirectory(d); return d; }
            if (UnityEditor.SessionState.GetBool("NeedleFootprintTest", false)) return Path.GetFullPath(Path.Combine(Application.dataPath, "../../../HayFootprintVerification/SourceEditor/Save"));
            var bootstrapCheck = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../BootstrapMenuCheck-20261130"));
            if (File.Exists(Path.Combine(bootstrapCheck, "isolate"))) return Path.Combine(bootstrapCheck, "Save");
#endif
            if (!ReviewRun) {
                string preview = Path.Combine(Path.GetDirectoryName(Application.dataPath),"ClearingSettings.json");
                if (!File.Exists(preview)) return DefaultPersistentDataPath;
                string save = Path.Combine(Path.GetDirectoryName(preview),"ClearingPlaytestSave");
                Directory.CreateDirectory(save);
                return save;
            }
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "IsolatedReview", "Save");
            Directory.CreateDirectory(path);
            return path;
        }
    }
private static string DefaultPersistentDataPath { get { if (RecoveryFontCheck.LaunchLocaleCheck) return Path.Combine(Path.GetTempPath(), "Needle-LS-Language", NeedleInAHaystack.GameLocalizationSupplement.LaunchLanguage() ?? "en"); if (IsReleasePlay) return ReleaseSavePath(); var suffix=Array.IndexOf(Environment.GetCommandLineArgs(),"-tiktok-recovery-classic-smoke")>=0?"../../../LocalSaves/TikTokRecoveryClassicSmoke":Array.IndexOf(Environment.GetCommandLineArgs(),"-tiktok-recovery-smoke")>=0?"../../../LocalSaves/TikTokRecoverySmoke":Array.IndexOf(Environment.GetCommandLineArgs(),"-live-gift-audio-physics")>=0?"../../../LocalSaves/LiveGiftAudioPhysicsTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-live-gift-audio-audit")>=0?"../../../LocalSaves/LiveGiftAudioTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-gift-pile-clearance-check")>=0?"../../../LocalSaves/GiftPileClearanceTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-meteor-lasso-test")>=0?"../../../LocalSaves/MeteorLassoTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-winter-preview-test")>=0?"../../../LocalSaves/WinterCanopyVariation20261122":Array.IndexOf(Environment.GetCommandLineArgs(),"-local-return-test")>=0?"../../../LocalSaves/MenuBackdropReturn20261121":Array.IndexOf(Environment.GetCommandLineArgs(),"-streamer-tpose-capture")>=0?"../../../LocalSaves/StreamerTPoseCapture":Array.IndexOf(Environment.GetCommandLineArgs(),"-check-airdrop-recording")>=0?"../../../LocalSaves/AirdropRepeatCheck":Array.IndexOf(Environment.GetCommandLineArgs(),"-check-airdrop-tall")>=0?"../../../LocalSaves/AirdropClearanceTallTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-check-airdrop-physics")>=0?"../../../LocalSaves/AirdropClearanceTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-straw-ascension-test")>=0?"../../../LocalSaves/StrawAscensionTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-streamer-clones-save-copy")>=0?"../../../LocalSaves/StreamerClonesSaveCopy":Array.IndexOf(Environment.GetCommandLineArgs(),"-streamer-clones-test")>=0?"../../../LocalSaves/StreamerClonesTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-hay-courier-test")>=0?"../../../LocalSaves/HayCourierTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-rapid-sweep-test")>=0?"../../../LocalSaves/RapidSweepTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-haystack-drop-test")>=0?"../../../LocalSaves/HaystackDropTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-yeet-cannon-test")>=0?"../../../LocalSaves/YeetCannonTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-shrink-test")>=0?"../../../LocalSaves/StreamerShrinkTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-engraving-game-acceptance")>=0?"../../../LocalSaves/EngravingGameAcceptance":Array.IndexOf(Environment.GetCommandLineArgs(),"-hot-potato-test")>=0?"../../../LocalSaves/HotPotatoTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-equipment-eight")>=0?"../../../LocalSaves/EquipmentEightTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-equipment-market-test")>=0?"../../../LocalSaves/EquipmentUseTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-hole-flow-test")>=0?"../../../LocalSaves/HoleFlowTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-hay-waterfall-test")>=0?"../../../LocalSaves/HayWaterfallTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-licensed-cage-test")>=0?"../../../LocalSaves/LicensedCageTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-worker-ground-test")>=0?"../../../LocalSaves/WorkerGroundTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-viewer-gifts-test")>=0?RecoveryViewerGiftAcceptancePaths.SaveSuffix:Array.IndexOf(Environment.GetCommandLineArgs(),"-control-signs-test")>=0?"../../../LocalSaves/ControlSignsTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-gift-hotkey-test")>=0?"../../../LocalSaves/GiftHotkeyTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-gift-queue-test")>=0?"../../../LocalSaves/GiftQueueTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-tornado-respawn-test")>=0?"../../../LocalSaves/TornadoRespawnTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-terrain-continuity-test")>=0?"../../../LocalSaves/TerrainContinuityTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-scenery-removal-test")>=0?"../../../LocalSaves/SceneryRemovalTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-airstrike-test")>=0?"../../../LocalSaves/AirstrikeTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-campaign-menu-test")>=0?"../../../LocalSaves/CampaignMenuTestV2":Array.IndexOf(Environment.GetCommandLineArgs(),"-structure-scale-test")>=0?"../../../LocalSaves/StructureScaleTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-singleplayer-cleanup-test")>=0?"../../../LocalSaves/SinglePlayerCleanupTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-hud-redesign-test")>=0?"../../../LocalSaves/HudRedesignTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-recovery-font-test")>=0?"../../../LocalSaves/FontTest":Application.isEditor?"../../../LocalSaves/EditorPreview":Array.IndexOf(Environment.GetCommandLineArgs(),"-recovery-hand-test")>=0?"../../../LocalSaves/ToonHandTest":Array.IndexOf(Environment.GetCommandLineArgs(),"-replacement-art-test")>=0?"../../../LocalSaves/ArtReplacementTest":File.Exists(Path.Combine(Path.GetDirectoryName(Application.dataPath),"replacement-art"))?"../../../LocalSaves/ArtPreview":"../../../LocalSaves";var p=Path.GetFullPath(Path.Combine(Application.dataPath,suffix));Directory.CreateDirectory(p);return p;} }
}
public static class RecoveryPrefs
{
    static readonly Dictionary<string,string> data = new();
    static readonly HashSet<string> deleted = new();
    static bool loaded, dirty, retryPending;
    static string FilePath=>Path.Combine(RecoveryIsolation.PersistentDataPath,"isolated-playerprefs.json");

    // Keep changes made during a sharing violation until the existing file can be read.
    static bool TrySync()
    {
        string temp = null;
        try
        {
            string path = FilePath;
            if (!loaded)
            {
                Dictionary<string,string> saved = null;
                try { saved = JsonConvert.DeserializeObject<Dictionary<string,string>>(File.ReadAllText(path)); }
                catch (FileNotFoundException) { }
                if (saved != null)
                    foreach (var pair in saved)
                        if (!deleted.Contains(pair.Key)) data.TryAdd(pair.Key, pair.Value);
                loaded = true;
                deleted.Clear();
            }
            if (!dirty) return true;
            temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp, JsonConvert.SerializeObject(data));
            if (File.Exists(path)) File.Replace(temp, path, null, true);
            else File.Move(temp, path);
            temp = null;
            dirty = false;
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
        {
            if (!retryPending) Debug.LogWarning("[RecoveryPrefs] Keeping changes in memory: " + e.GetType().Name);
            return false;
        }
        finally
        {
            if (temp != null)
            {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    // Resume on the Unity context without sleeping the game thread.
    static async System.Threading.Tasks.Task RetryAsync()
    {
        retryPending = true;
        try
        {
            var token = Application.exitCancellationToken;
            foreach (int delay in new[] { 100, 400, 1500 })
            {
                await System.Threading.Tasks.Task.Delay(delay, token);
                lock (data) if ((loaded && !dirty) || TrySync()) return;
            }
        }
        catch (OperationCanceledException) { }
        finally { lock (data) retryPending = false; }
    }

    static void EnsureLoaded()
    {
        if (!loaded && !retryPending && !TrySync()) _ = RetryAsync();
    }
    public static bool HasKey(string key) { lock (data) { EnsureLoaded(); return data.ContainsKey(key); } }
    public static string GetString(string key,string defaultValue="")
    {
        lock (data) { EnsureLoaded(); return data.TryGetValue(key,out var v) ? v : defaultValue; }
    }
    public static int GetInt(string key,int defaultValue=0)=>int.TryParse(GetString(key),NumberStyles.Integer,CultureInfo.InvariantCulture,out var v)?v:defaultValue;
    public static float GetFloat(string key,float defaultValue=0)=>float.TryParse(GetString(key),NumberStyles.Float,CultureInfo.InvariantCulture,out var v)?v:defaultValue;
    public static void SetString(string key,string value)
    {
        lock (data)
        {
            data[key] = value ?? "";
            deleted.Remove(key);
            dirty = true;
            Save();
        }
    }
    public static void SetInt(string key,int value)=>SetString(key,value.ToString(CultureInfo.InvariantCulture));
    public static void SetFloat(string key,float value)=>SetString(key,value.ToString("R",CultureInfo.InvariantCulture));
    public static void DeleteKey(string key)
    {
        lock (data)
        {
            if (!loaded) deleted.Add(key);
            data.Remove(key);
            dirty = true;
            Save();
        }
    }
    public static void DeleteAll()
    {
        lock (data)
        {
            data.Clear();
            deleted.Clear();
            loaded = dirty = true;
            Save();
        }
    }
    public static void Save()
    {
        lock (data) if (dirty && !TrySync() && !retryPending) _ = RetryAsync();
    }
}














