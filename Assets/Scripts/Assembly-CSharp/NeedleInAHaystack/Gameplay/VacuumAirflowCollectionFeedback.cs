using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class VacuumAirflowCollectionFeedback : MonoBehaviour
	{
		private ParticleSystem[] systems;

		private float collectionRate01;

		private float lastAppliedRate01 = float.NegativeInfinity;

		private float nextApplyAt;

		private const float ApplyIntervalSeconds = 0.05f;

		public void Pulse(float rate01)
		{
			float num = collectionRate01;
			collectionRate01 = Mathf.Max(collectionRate01, Mathf.Clamp01(rate01));
			if (systems == null || systems.Length == 0)
			{
				systems = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			}
			Apply(collectionRate01 > num + 0.08f);
		}

		private void OnEnable()
		{
			systems = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			collectionRate01 = 0.08f;
			Apply(force: true);
		}

		private void Update()
		{
			collectionRate01 = Mathf.MoveTowards(collectionRate01, 0.08f, Time.unscaledDeltaTime * 2.8f);
			Apply(force: false);
		}

		private void Apply(bool force)
		{
			if (systems == null || (!force && Time.unscaledTime < nextApplyAt) || Mathf.Abs(collectionRate01 - lastAppliedRate01) < 0.0025f)
			{
				return;
			}
			nextApplyAt = Time.unscaledTime + 0.05f;
			lastAppliedRate01 = collectionRate01;
			for (int i = 0; i < systems.Length; i++)
			{
				ParticleSystem particleSystem = systems[i];
				if (!(particleSystem == null))
				{
					bool flag = particleSystem.name.Contains("Curl");
					ParticleSystem.EmissionModule emission = particleSystem.emission;
					emission.rateOverTime = Mathf.Lerp(flag ? 7f : 11f, flag ? 22f : 38f, collectionRate01) * (GameplayVfxRouter.ReducedParticles ? 0.45f : 1f);
					ParticleSystem.MainModule main = particleSystem.main;
					float num = Mathf.Lerp(0.72f, 1.16f, collectionRate01);
					main.startSpeed = new ParticleSystem.MinMaxCurve(-4.8f * num, -3f * num);
				}
			}
		}
	}
}
