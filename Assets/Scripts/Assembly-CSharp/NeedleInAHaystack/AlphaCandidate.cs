using UnityEngine;

namespace NeedleInAHaystack
{
	public struct AlphaCandidate
	{
		public ulong Key;

		public int Tag;

		public Vector3 Position;

		public float Importance;

		public float Speed;

		public int SizeHint;

		public bool IgnoreDistance;

		public byte SourceId;

		public ulong ClientId;

		public int AgeTicks;

		public float Priority;

		public int ServerTick;
	}
}
