using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayShredderOutputVfx : MonoBehaviour
	{
		[SerializeField]
		private ParticleSystem outputParticles;

		public ParticleSystem OutputParticles => outputParticles;

		public Vector3 OutputWorldPosition
		{
			get
			{
				if (!(outputParticles != null))
				{
					return base.transform.position;
				}
				return outputParticles.transform.position;
			}
		}

		public void Configure(ParticleSystem configuredParticles)
		{
			outputParticles = configuredParticles;
		}

		public void PlayProcessedHay(int credits)
		{
			if (outputParticles == null)
			{
				outputParticles = GetComponentInChildren<ParticleSystem>(includeInactive: true);
			}
			HayShredSprayVfx.Play(OutputWorldPosition, Vector3.up, Mathf.Sqrt(Mathf.Max(1, credits)) / 30f);
		}
	}
}
