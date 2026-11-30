using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class CampfireParticleRig : MonoBehaviour
	{
		[SerializeField]
		private ParticleSystem hayContactSparks;

		[SerializeField]
		private ParticleSystem hayContactSmoke;

		public ParticleSystem HayContactSparks => hayContactSparks;

		public ParticleSystem HayContactSmoke => hayContactSmoke;

		public void Configure(ParticleSystem sparks, ParticleSystem smoke)
		{
			hayContactSparks = sparks;
			hayContactSmoke = smoke;
		}

		public static void PlayContact(ParticleSystem system)
		{
			if (!(system == null))
			{
				ParticleSystem.EmissionModule emission = system.emission;
				int num = ((emission.burstCount > 0) ? Mathf.RoundToInt(emission.GetBurst(0).count.Evaluate(0f, Random.value)) : 0);
				if (num > 0)
				{
					system.Emit(num);
				}
			}
		}
	}
}
