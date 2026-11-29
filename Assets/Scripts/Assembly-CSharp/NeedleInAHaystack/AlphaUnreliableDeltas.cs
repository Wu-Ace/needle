using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class AlphaUnreliableDeltas
	{
		internal static void Apply(Component owner)
		{
			if (AlphaNetworking.On && !(owner == null) && owner.TryGetComponent<NetworkTransform>(out var component) && !component.SwitchTransformSpaceWhenParented)
			{
				component.UseUnreliableDeltas = true;
			}
		}
	}
}
