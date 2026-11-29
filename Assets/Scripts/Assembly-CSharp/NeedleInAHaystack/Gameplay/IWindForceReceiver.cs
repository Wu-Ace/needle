using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public interface IWindForceReceiver
	{
		void ApplyWindServer(Vector3 velocityChange);
	}
}
