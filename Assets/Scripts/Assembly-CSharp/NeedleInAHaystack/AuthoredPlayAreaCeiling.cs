using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(BoxCollider))]
	public sealed class AuthoredPlayAreaCeiling : MonoBehaviour
	{
		private static readonly Color Fill = new Color(0.2f, 0.7f, 1f, 0.18f);

		private static readonly Color Edge = new Color(0.2f, 0.7f, 1f, 0.9f);

		private void OnDrawGizmos()
		{
			if (TryGetComponent<BoxCollider>(out var component))
			{
				Gizmos.matrix = base.transform.localToWorldMatrix;
				Gizmos.color = Fill;
				Gizmos.DrawCube(component.center, component.size);
				Gizmos.color = Edge;
				Gizmos.DrawWireCube(component.center, component.size);
			}
		}
	}
}
