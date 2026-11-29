using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedleBuriedFindSaveData
	{
		public uint findId;

		public int type;

		public int logicalStrandIndex = -1;

		public int lifecycle;

		public int variantStage;

		public string skinReceipt;

		public float positionX;

		public float positionY;

		public float positionZ;

		public float rotationX;

		public float rotationY;

		public float rotationZ;

		public float rotationW = 1f;

		public ulong attachmentNetworkId;

		public string attachmentSocket = string.Empty;

		public string attachmentTargetPath = string.Empty;

		public bool explosiveFuseLit;

		public float explosiveFuseRemainingSeconds;

		public int tributeDay;

		public bool tributeClaimed;

		public bool airstrikeActive;

		public float airstrikeElapsed;

		public int airstrikeNextBomb;

		public float airstrikeRadius;

		public float airstrikeHeight;

		public bool airstrikeRouteSaved;

		public float airstrikeRouteYaw;

		internal NeedleBuriedFindSaveData CloneManaged()
		{
			return (NeedleBuriedFindSaveData)MemberwiseClone();
		}
	}
}
