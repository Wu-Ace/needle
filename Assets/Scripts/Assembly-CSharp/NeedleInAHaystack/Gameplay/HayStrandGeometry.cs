using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal readonly struct HayStrandGeometry
	{
		internal readonly int LogicalIndex;

		internal readonly int CellIndex;

		internal readonly Vector3 Root;

		internal readonly Vector3 Direction;

		internal readonly float Length;

		internal readonly float LocalHeight;

		internal readonly float DomeSurface;

		internal readonly uint HashState;

		internal Vector3 Midpoint => Root + ((Direction.sqrMagnitude > 1E-06f) ? Direction.normalized : Vector3.forward) * (Mathf.Max(0.01f, Length) * 0.5f);

		internal HayStrandGeometry(int logicalIndex, int cellIndex, Vector3 root, Vector3 direction, float length, float localHeight, float domeSurface, uint hashState)
		{
			LogicalIndex = logicalIndex;
			CellIndex = cellIndex;
			Root = root;
			Direction = direction;
			Length = length;
			LocalHeight = localHeight;
			DomeSurface = domeSurface;
			HashState = hashState;
		}
	}
}
