using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal interface IThrownImpactReceiver
	{
		void ApplyThrownImpactServer(Vector3 velocityChange, Vector3 contactPoint);
	}
}
