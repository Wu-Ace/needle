using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedleHorseSaveData
	{
		public Vector3 position;

		public float yaw;

		public Vector3 home;

		public bool tamed;

		public bool respawn;

		internal NeedleHorseSaveData CloneManaged()
		{
			return (NeedleHorseSaveData)MemberwiseClone();
		}
	}
}
