using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedleDogSaveData
	{
		public Vector3 position;

		public float yaw;

		public Vector3 home;

		public string tamerId = string.Empty;

		public int fetched;

		public bool respawn;

		internal NeedleDogSaveData CloneManaged()
		{
			return (NeedleDogSaveData)MemberwiseClone();
		}
	}
}
