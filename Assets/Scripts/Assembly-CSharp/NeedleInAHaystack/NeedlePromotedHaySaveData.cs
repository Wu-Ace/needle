using System;
using System.Collections.Generic;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedlePromotedHaySaveData
	{
		public int logicalStrandIndex = -1;

		public List<int> bundledLogicalStrandIndices = new List<int>();

		public int rendererCompensationMode = -1;

		public float toolCubeEdge;

		public bool toolHandful;

		public List<float> fallenChunkShape = new List<float>();

		public int fallenChunkFullCount;

		public bool vacuumGroundOutput;

		public float vacuumOutputX;

		public float vacuumOutputY;

		public float vacuumOutputZ;

		public float positionX;

		public float positionY;

		public float positionZ;

		public float rotationX;

		public float rotationY;

		public float rotationZ;

		public float rotationW = 1f;

		public string bundledLogicalStrandPacked;

		public int bundledLogicalStrandPackedCount;

		internal NeedlePromotedHaySaveData ShallowCopy()
		{
			return (NeedlePromotedHaySaveData)MemberwiseClone();
		}

		internal NeedlePromotedHaySaveData CloneManaged()
		{
			NeedlePromotedHaySaveData obj = (NeedlePromotedHaySaveData)MemberwiseClone();
			obj.bundledLogicalStrandIndices = ((bundledLogicalStrandIndices != null) ? new List<int>(bundledLogicalStrandIndices) : new List<int>());
			return obj;
		}
	}
}
