using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public struct ProceduralNaturePlacement
	{
		[SerializeField]
		private int prefabIndex;

		[SerializeField]
		private Vector3 position;

		[SerializeField]
		private Quaternion rotation;

		[SerializeField]
		private Vector3 scale;

		public int PrefabIndex => prefabIndex;

		public Vector3 Position => position;

		public Quaternion Rotation => rotation;

		public Vector3 Scale => scale;

		public ProceduralNaturePlacement(int prefabIndex, Vector3 position, Quaternion rotation, Vector3 scale)
		{
			this.prefabIndex = prefabIndex;
			this.position = position;
			this.rotation = rotation;
			this.scale = scale;
		}
	}
}
