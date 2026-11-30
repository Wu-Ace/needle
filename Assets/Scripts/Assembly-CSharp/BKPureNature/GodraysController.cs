using UnityEngine;

namespace BKPureNature
{
	[ExecuteInEditMode]
	public class GodraysController : MonoBehaviour
	{
		public Light directionalLight;

		public bool affectAllChildren;

		[SerializeField]
		private ParticleSystem[] particleSystems;

		private Quaternion lastLightRotation;

		private void Start()
		{
			if (directionalLight != null)
			{
				lastLightRotation = directionalLight.transform.rotation;
			}
			if (affectAllChildren)
			{
				FindChildParticles();
			}
		}

		private void Update()
		{
			if (directionalLight != null && directionalLight.transform.rotation != lastLightRotation)
			{
				if (affectAllChildren)
				{
					FindChildParticles();
				}
				UpdateParticles();
				lastLightRotation = directionalLight.transform.rotation;
			}
		}

		private void FindChildParticles()
		{
			particleSystems = GetComponentsInChildren<ParticleSystem>();
		}

		private void UpdateParticles()
		{
			ParticleSystem[] array = particleSystems;
			foreach (ParticleSystem particleSystem in array)
			{
				if (particleSystem != null)
				{
					UpdateRotation(particleSystem);
					UpdateAlpha(particleSystem);
				}
			}
		}

		private void UpdateRotation(ParticleSystem ps)
		{
			Quaternion rotation = directionalLight.transform.rotation;
			Quaternion quaternion = Quaternion.Euler(-90f, 0f, 0f);
			ps.transform.rotation = rotation * quaternion;
		}

		private void UpdateAlpha(ParticleSystem ps)
		{
			float num = directionalLight.transform.eulerAngles.x;
			if (num > 180f)
			{
				num -= 360f;
			}
			float a = 0f;
			if (num >= 20f && num <= 170f)
			{
				a = Mathf.Clamp01((170f - Mathf.Abs(num)) / 150f);
			}
			ParticleSystem.MainModule main = ps.main;
			ParticleSystem.MinMaxGradient startColor = main.startColor;
			startColor.color = new Color(startColor.color.r, startColor.color.g, startColor.color.b, a);
			main.startColor = startColor;
		}
	}
}
