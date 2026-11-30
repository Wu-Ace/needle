using UnityEditor;
using UnityEditor.SceneManagement;
public static class RecoveryEditor
{
    [InitializeOnLoadMethod]
    static void ConfigureEditor()
    {
        // Recovered compiler-generated types collide in Burst's assembly hasher.
        // Managed jobs remain functional; do not apply this to the native preview.
        Unity.Burst.BurstCompiler.Options.EnableBurstCompilation=false;
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/NeedleInAHaystack/Scenes/Bootstrap.unity");
        EditorSceneManager.sceneOpened-=PreviewScene;
        EditorSceneManager.sceneOpened+=PreviewScene;
        EditorApplication.playModeStateChanged-=CleanPreviewCamera;
        EditorApplication.playModeStateChanged+=CleanPreviewCamera;
        EditorApplication.delayCall+=()=>
        {
            var settings=AssetDatabase.LoadMainAssetAtPath("Assets/MonoBehaviour/UniversalRenderPipelineGlobalSettings.asset");
            if(settings){var data=new SerializedObject(settings);var property=data.GetIterator();bool changed=false;while(property.Next(true))if(property.name=="m_EnableRenderCompatibilityMode"&&property.propertyType==SerializedPropertyType.Boolean){property.boolValue=true;changed=true;}if(changed){data.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.SaveAssetIfDirty(settings);}}
            PreviewScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),OpenSceneMode.Single);
            var output=System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath,"../../../Evidence/editor-repair-status.txt"));System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output));System.IO.File.WriteAllText(output,System.DateTime.UtcNow.ToString("O")+"\nEditor scripts loaded; Bootstrap Play entry configured; RenderGraph compatibility requested.\nActiveScene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name+"\n");
        };
    }
    [MenuItem("Recovery/Open game level for editing")]
    public static void OpenLevel()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var scene=EditorSceneManager.OpenScene("Assets/NeedleInAHaystack/Scenes/NeedleInAHaystack.unity");PreviewScene(scene,OpenSceneMode.Single);
    }
    [MenuItem("Recovery/Play from Bootstrap")]
    public static void PlayBootstrap(){EditorApplication.isPlaying=true;}
    static void CleanPreviewCamera(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.ExitingEditMode)return;
        foreach(var camera in UnityEngine.Object.FindObjectsByType<UnityEngine.Camera>(UnityEngine.FindObjectsSortMode.None))
            if(camera.gameObject.name=="Recovery editor preview camera")UnityEngine.Object.DestroyImmediate(camera.gameObject);
    }
    static void PreviewScene(UnityEngine.SceneManagement.Scene scene,OpenSceneMode mode)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||scene.name!="NeedleInAHaystack"||UnityEngine.Object.FindObjectsByType<UnityEngine.Camera>(UnityEngine.FindObjectsSortMode.None).Length>0)return;
        var go=new UnityEngine.GameObject("Recovery editor preview camera");go.hideFlags=UnityEngine.HideFlags.DontSaveInEditor;var camera=go.AddComponent<UnityEngine.Camera>();camera.clearFlags=UnityEngine.CameraClearFlags.Skybox;camera.farClipPlane=1500;go.transform.position=new UnityEngine.Vector3(30,32,-70);go.transform.LookAt(new UnityEngine.Vector3(-14,10,-28));
        var view=SceneView.lastActiveSceneView;if(view)view.LookAt(new UnityEngine.Vector3(-14,10,-28),UnityEngine.Quaternion.Euler(25,0,0),55);
    }
    [MenuItem("Recovery/Open original Bootstrap")]
    public static void OpenBootstrap()
    {
        EditorSceneManager.OpenScene("Assets/NeedleInAHaystack/Scenes/Bootstrap.unity");
        UnityEngine.Debug.Log("[Recovery] Opened recovered original Bootstrap scene.");
    }
}
