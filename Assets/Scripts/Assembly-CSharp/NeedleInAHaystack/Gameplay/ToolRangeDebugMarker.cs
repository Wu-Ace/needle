using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal readonly struct ToolRangeDebugMarker
	{
		public readonly Vector3 Position;

		public readonly ToolRangeDebugMarkerKind Kind;

		public ToolRangeDebugMarker(Vector3 position, ToolRangeDebugMarkerKind kind)
		{
			Position = position;
			Kind = kind;
		}
	}
}
