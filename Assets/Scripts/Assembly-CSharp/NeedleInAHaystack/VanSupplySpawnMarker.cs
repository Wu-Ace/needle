using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class VanSupplySpawnMarker : MonoBehaviour
	{
		[SerializeField]
		[Min(0f)]
		private int index;

		public int Index => index;

		public void Configure(int spawnIndex)
		{
			index = Mathf.Max(0, spawnIndex);
		}
	}
}
