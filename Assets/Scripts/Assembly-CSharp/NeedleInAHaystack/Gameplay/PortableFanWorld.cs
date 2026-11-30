using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PortableFanWorld : MonoBehaviour
	{
		private HayInventoryWorldItem item;

		private PortableFanPresentation visual;

		private float nextTick;

		private double paidUntil;

		private byte lastMachineState;

		public void Configure(HayInventoryWorldItem owner)
		{
			item = owner;
			visual = GetComponentInChildren<PortableFanPresentation>(includeInactive: true);
			if (TryGetComponent<Rigidbody>(out var component))
			{
				component.mass = 6f;
				component.constraints |= (RigidbodyConstraints)80;
				base.transform.rotation = Quaternion.Euler(0f, base.transform.eulerAngles.y, 0f);
			}
		}

		private void Update()
		{
			bool flag = item != null && item.IsSpawned && item.Tool == HayTool.Fan && PortableFanBattery.IsOn(item.MachineState) && !item.IsHeld;
			if (item != null && item.IsServer)
			{
				if (!flag || PortableFanBattery.IsOn(lastMachineState) != PortableFanBattery.IsOn(item.MachineState))
				{
					paidUntil = 0.0;
				}
				HaystackDirector haystackDirector = HaystackDirector.ForWorldTool(item.DropId, server: true);
				if (flag && haystackDirector != null)
				{
					flag = haystackDirector.TickWorldFanBatteryServer(item, ref paidUntil);
				}
				lastMachineState = item.MachineState;
			}
			visual?.SetRunning(flag);
			if (flag && item.IsServer && !(Time.time < nextTick))
			{
				nextTick = Time.time + 0.08f;
				HaystackDirector.ForWorldTool(item.DropId, server: true)?.TickPortableFanServer(base.transform.position + Vector3.up * 0.5f + base.transform.forward * 0.35f, base.transform.forward, base.transform, ulong.MaxValue);
			}
		}
	}
}
