using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class LaserWorldCooling : MonoBehaviour
	{
		private float nextTick;

		private HayInventoryWorldItem item;

		private void Awake()
		{
			item = GetComponent<HayInventoryWorldItem>();
		}

		private void Update()
		{
			if (!(item == null) && item.IsSpawned && item.IsServer && item.Tool == HayTool.Laser && item.MachineState != 0 && !(Time.time < nextTick))
			{
				nextTick = Time.time + 0.09887999f;
				HaystackDirector.ForWorldTool(item.DropId, server: true)?.CoolWorldLaserServer(item);
			}
		}
	}
}
