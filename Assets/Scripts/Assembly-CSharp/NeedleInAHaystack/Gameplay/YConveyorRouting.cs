using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class YConveyorRouting : MonoBehaviour
	{
		private bool nextRight;

		public int Select(HayInventoryWorldItem machine, Vector3 position)
		{
			Vector3 vector = machine.transform.InverseTransformPoint(position);
			int num = ((!(vector.z > 0.8f) || !(Mathf.Abs(vector.x) > 0.45f)) ? (nextRight ? 1 : (-1)) : ((vector.x > 0f) ? 1 : (-1)));
			nextRight = !nextRight;
			machine.SetAutomationServer(new AutomationFlightState
			{
				Phase = (byte)((num <= 0) ? 1u : 2u),
				Started = machine.NetworkManager.ServerTime.Time,
				Duration = 0.6f
			});
			return num;
		}
	}
}
