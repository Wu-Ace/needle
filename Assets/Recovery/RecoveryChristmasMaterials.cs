using UnityEngine;

[RequireComponent(typeof(MeshRenderer))]
internal sealed class RecoveryChristmasMaterials : MonoBehaviour
{
    private void OnEnable()
    {
        GetComponent<MeshRenderer>().sharedMaterials = RecoveryChristmas.OrnamentMaterials;
    }
}
