using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public interface ILivingExplosionReceiver
	{
		bool IsAliveForExplosion { get; }

		void ReceiveExplosionServer(Vector3 origin);
	}
}
