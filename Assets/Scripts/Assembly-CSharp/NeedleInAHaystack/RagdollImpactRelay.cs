using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class RagdollImpactRelay : MonoBehaviour
	{
		private RagdollImpactAudio owner;

		internal void Initialize(RagdollImpactAudio configuredOwner)
		{
			owner = configuredOwner;
		}

		private void OnCollisionEnter(Collision collision)
		{
			owner?.ReportBoneCollision(collision);
		}
	}
}
