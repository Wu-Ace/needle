using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class AuthoredParticleBurst : MonoBehaviour
	{
		private ParticleSystem[] systems;

		private ParticleSystem.Burst[][] authoredBursts;

		private ParticleSystem.MinMaxCurve[] authoredRates;

		private Vector3 authoredScale;

		public bool IsAlive
		{
			get
			{
				Cache();
				ParticleSystem[] array = systems;
				foreach (ParticleSystem particleSystem in array)
				{
					if (particleSystem != null && particleSystem.IsAlive(withChildren: false))
					{
						return true;
					}
				}
				return false;
			}
		}

		private void Awake()
		{
			Cache();
		}

		private void Cache()
		{
			if (systems == null)
			{
				RecoveryQuickEffects.Prepare(gameObject);
				authoredScale = base.transform.localScale;
				systems = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
				authoredBursts = new ParticleSystem.Burst[systems.Length][];
				authoredRates = new ParticleSystem.MinMaxCurve[systems.Length];
				for (int i = 0; i < systems.Length; i++)
				{
					ParticleSystem.EmissionModule emission = systems[i].emission;
					authoredBursts[i] = new ParticleSystem.Burst[emission.burstCount];
					emission.GetBursts(authoredBursts[i]);
					authoredRates[i] = emission.rateOverTime;
				}
				Stop();
			}
		}

		public void Stop()
		{
			if (systems == null)
			{
				return;
			}
			ParticleSystem[] array = systems;
			foreach (ParticleSystem particleSystem in array)
			{
				if (particleSystem != null)
				{
					particleSystem.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmittingAndClear);
				}
			}
		}

		public void Play(Vector3 position, Vector3 normal, float scale, float density)
		{
			Cache();
			Stop();
			base.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, (normal.sqrMagnitude > 0.0001f) ? normal.normalized : Vector3.up));
			base.transform.localScale = authoredScale * scale;
			for (int i = 0; i < systems.Length; i++)
			{
				ParticleSystem particleSystem = systems[i];
				if (!(particleSystem == null))
				{
					ParticleSystem.EmissionModule emission = particleSystem.emission;
					ParticleSystem.MinMaxCurve rateOverTime = authoredRates[i];
					rateOverTime.curveMultiplier *= density;
					emission.rateOverTime = rateOverTime;
					for (int j = 0; j < authoredBursts[i].Length; j++)
					{
						ParticleSystem.Burst burst = authoredBursts[i][j];
						ParticleSystem.MinMaxCurve count = burst.count;
						count.curveMultiplier *= density;
						burst.count = count;
						emission.SetBurst(j, burst);
					}
					particleSystem.Play(withChildren: false);
				}
			}
		}
	}
}
