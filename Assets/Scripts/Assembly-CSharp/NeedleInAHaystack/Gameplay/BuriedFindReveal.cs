using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public readonly struct BuriedFindReveal
	{
		public HaystackDirector Director { get; }

		public uint FindId { get; }

		public BuriedFindType Type { get; }

		public int LogicalStrandIndex { get; }

		public Vector3 Position { get; }

		public Quaternion Rotation { get; }

		public Pose Pose => new Pose(Position, Rotation);

		public BuriedFindReveal(HaystackDirector director, uint findId, BuriedFindType type, int logicalStrandIndex, Vector3 position, Quaternion rotation)
		{
			Director = director;
			FindId = findId;
			Type = type;
			LogicalStrandIndex = logicalStrandIndex;
			Position = position;
			Rotation = rotation;
		}
	}
}
