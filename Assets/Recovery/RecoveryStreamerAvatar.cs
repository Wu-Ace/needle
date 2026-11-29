using NeedleInAHaystack;
using UnityEngine;
internal static class RecoveryStreamerAvatar
{
    public static bool Replace(SkinnedMeshRenderer target) => GrabbyStreamerSkin.Replace(target);
    internal static bool BindVariant(SkinnedMeshRenderer target, PhysicsPlayerController player, int variant)
        => GrabbyStreamerSkin.Bind(target, player, variant);
}
