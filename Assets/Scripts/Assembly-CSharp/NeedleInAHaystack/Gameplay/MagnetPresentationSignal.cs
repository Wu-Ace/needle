using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal struct MagnetPresentationSignal
	{
		public Vector3 TargetPosition;

		public float Load01;

		public float UpdatedAt;

		public byte RecoilSequence;

		public MagnetRecoilFlags RecoilFlags;

		public bool Accelerating;
	}
}
