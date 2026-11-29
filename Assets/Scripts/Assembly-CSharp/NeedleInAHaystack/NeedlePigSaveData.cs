using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedlePigSaveData
	{
		public Vector3 position;

		public float yaw;

		public Vector3 home;

		public bool visitsDome = true;

		public bool respawn;

		internal NeedlePigSaveData CloneManaged()
		{
			return (NeedlePigSaveData)MemberwiseClone();
		}
	}
}
