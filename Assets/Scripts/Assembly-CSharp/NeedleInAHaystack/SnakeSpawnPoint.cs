using UnityEngine;

namespace NeedleInAHaystack
{
	public readonly struct SnakeSpawnPoint
	{
		public int LogicalStrandIndex { get; }

		public int CellIndex { get; }

		public Pose Pose { get; }

		public int Seed { get; }

		public SnakeSpawnPoint(int logicalStrandIndex, int cellIndex, Pose pose, int seed)
		{
			LogicalStrandIndex = logicalStrandIndex;
			CellIndex = cellIndex;
			Pose = pose;
			Seed = seed;
		}
	}
}
