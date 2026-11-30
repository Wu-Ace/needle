using UnityEngine;

namespace NeedleInAHaystack
{
	public interface IThrownDamageSource
	{
		bool TryCreateThrownDamageHitServer(float relativeSpeed, Vector3 point, out ThrownDamageHit hit);
	}
}
