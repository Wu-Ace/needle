using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class ToolRangeDebugSnapshot
	{
		public HayTool Tool;

		public bool Active;

		public Vector3 Start;

		public Vector3 End;

		public Vector3 Origin;

		public float Radius;

		public readonly List<ToolRangeDebugMarker> Markers = new List<ToolRangeDebugMarker>();
	}
}
