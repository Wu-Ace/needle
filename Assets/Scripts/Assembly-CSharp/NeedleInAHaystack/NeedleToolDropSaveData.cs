using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedleToolDropSaveData
	{
		public bool recoverAtSavedAnchor;

		public bool recoverInVan;

		public int blueprintCount = 1;

		public ulong pressIdentity;

		public double generatorFuelSeconds;

		public int hopperBatch;

		public int hopperInterval;

		public byte splitterPriority;

		public int generatorFuelReserve;

		public bool generatorBroken;

		public float conveyorLength;

		public Vector3 platformSize;

		public Vector3 conveyorStartTangent;

		public Vector3 conveyorEndTangent;

		public uint dropId;

		public string placedByPlayerId;

		public int tool = 255;

		public float positionX;

		public float positionY;

		public float positionZ;

		public float rotationX;

		public float rotationY;

		public float rotationZ;

		public float rotationW = 1f;

		public List<int> storedHay = new List<int>();

		public int batteryCharge;

		public bool batteryStateInitialized;

		public bool active;

		public uint skinStyle;

		public byte machineState;

		public byte cargoFilterExcluded;

		internal NeedleToolDropSaveData CloneManaged()
		{
			NeedleToolDropSaveData obj = (NeedleToolDropSaveData)MemberwiseClone();
			obj.storedHay = ((storedHay != null) ? new List<int>(storedHay) : new List<int>());
			return obj;
		}
	}
}
