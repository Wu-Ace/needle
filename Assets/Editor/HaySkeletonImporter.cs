using UnityEditor;

public sealed class HaySkeletonImporter : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Resources/HaySkeletons/")) return;
        var model = (ModelImporter)assetImporter;
        model.animationType = ModelImporterAnimationType.Legacy;
        model.importAnimation = assetPath.Contains("/Rig_Medium_");
        model.preserveHierarchy = true;
    }
}
