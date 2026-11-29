using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class AutomationSwitchPresentation : MonoBehaviour
	{
		private HayInventoryWorldItem machine;

		private Renderer indicator;

		private byte last = byte.MaxValue;

		internal void Configure(HayInventoryWorldItem value)
		{
			machine = value;
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer.name == "Switch indicator")
				{
					indicator = renderer;
					break;
				}
			}
		}

		private void Update()
		{
			if (!(machine == null) && !(indicator == null) && last != machine.MachineState)
			{
				last = machine.MachineState;
				indicator.sharedMaterial = AutomationExpansionVisuals.SwitchMaterial(AutomationSwitchPolicy.IsOn(machine));
			}
		}
	}
}
