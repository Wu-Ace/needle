using UnityEngine;

namespace BKPureNature
{
	[ExecuteInEditMode]
	[RequireComponent(typeof(ParticleSystem))]
	public class TerrainParticleFollow : MonoBehaviour
	{
		public Terrain terrain;

		public float yOffset;

		private ParticleSystem particleSystem;

		private ParticleSystem.Particle[] particles;

		private void Start()
		{
			particleSystem = GetComponent<ParticleSystem>();
		}

		private void LateUpdate()
		{
			if (terrain == null || particleSystem == null)
			{
				return;
			}
			int particleCount = particleSystem.particleCount;
			if (particles == null || particles.Length < particleCount)
			{
				particles = new ParticleSystem.Particle[particleCount];
			}
			particleSystem.GetParticles(particles);
			bool flag = particleSystem.main.simulationSpace == ParticleSystemSimulationSpace.World;
			Vector3 position = particleSystem.transform.position;
			for (int i = 0; i < particleCount; i++)
			{
				Vector3 position2 = particles[i].position;
				if (flag)
				{
					float y = terrain.SampleHeight(position2) + terrain.transform.position.y + yOffset;
					particles[i].position = new Vector3(position2.x, y, position2.z);
				}
				else
				{
					Vector3 worldPosition = position2 + position;
					float num = terrain.SampleHeight(worldPosition) + terrain.transform.position.y + yOffset;
					particles[i].position = new Vector3(worldPosition.x - position.x, num - position.y, worldPosition.z - position.z);
				}
			}
			particleSystem.SetParticles(particles, particleCount);
		}

		private void OnValidate()
		{
			if (particleSystem == null)
			{
				particleSystem = GetComponent<ParticleSystem>();
			}
			particleSystem.Clear();
		}
	}
}
