using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class VanInteriorSpawnMarker : MonoBehaviour
	{
		[SerializeField]
		[Range(0f, 3f)]
		private int index;

		public int Index => index;

		public void Configure(int spawnIndex)
		{
			index = Mathf.Clamp(spawnIndex, 0, 3);
		}
	}
}
