using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public sealed class AutomationDiagnosticSnapshot
	{
		public uint id;

		public uint receiver;

		public int phase;

		public int level;

		public int cargo;

		public int scanned;

		public int surfaceMisses;

		public int strandMisses;

		public int reserved;

		public int rejectedRoutes;

		public float reach;

		public float speed;

		public float retrySeconds;

		public float routeProgress;

		public bool powered;

		public bool hostTrace;

		public Vector3 origin;

		public Vector3 target;

		public Vector3 blockerCenter;

		public Vector3 blockerSize;

		public string blocker = "";

		public string rejection = "";
	}
}
