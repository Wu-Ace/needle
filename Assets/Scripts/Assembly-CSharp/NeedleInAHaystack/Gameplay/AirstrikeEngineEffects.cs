using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class AirstrikeEngineEffects : MonoBehaviour
	{
		private ParticleSystem[] emitters;

		private bool running;

		public void SetRunning(bool value)
		{
			if (value && emitters == null)
			{
				Create();
			}
			if (running == value)
			{
				return;
			}
			running = value;
			if (emitters == null)
			{
				return;
			}
			ParticleSystem[] array = emitters;
			foreach (ParticleSystem particleSystem in array)
			{
				if (value)
				{
					particleSystem.Play();
				}
				else
				{
					particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				}
			}
		}

		private void Create()
		{
			Material material = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/RoughParticles");
			if (material == null)
			{
				return;
			}
			emitters = new ParticleSystem[4];
			float num = Mathf.Max(0.01f, base.transform.lossyScale.x);
			for (int i = 0; i < 2; i++)
			{
				for (int j = 0; j < 2; j++)
				{
					bool flag = j == 1;
					GameObject obj = new GameObject(((i == 0) ? "Left" : "Right") + (flag ? " engine smoke" : " engine flame"));
					obj.transform.SetParent(base.transform, worldPositionStays: false);
					obj.transform.localPosition = new Vector3((i == 0) ? (-2.8f) : 2.8f, 2.9f, 7.8f);
					ParticleSystem particleSystem = obj.AddComponent<ParticleSystem>();
					particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
					ParticleSystem.MainModule main = particleSystem.main;
					main.playOnAwake = false;
					main.loop = true;
					main.simulationSpace = (flag ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local);
					main.scalingMode = ParticleSystemScalingMode.Shape;
					main.startLifetime = (flag ? 3f : 0.35f);
					main.startSpeed = (flag ? 2f : 9f) * num;
					main.startSize = (flag ? 1.2f : 0.65f) * num;
					main.maxParticles = (flag ? 90 : 32);
					ParticleSystem.EmissionModule emission = particleSystem.emission;
					emission.rateOverTime = (flag ? 24f : 65f);
					ParticleSystem.ShapeModule shape = particleSystem.shape;
					shape.shapeType = ParticleSystemShapeType.Cone;
					shape.angle = (flag ? 9f : 4f);
					shape.radius = 0.28f;
					ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
					colorOverLifetime.enabled = true;
					Gradient gradient = new Gradient();
					gradient.SetKeys(new GradientColorKey[2]
					{
						new GradientColorKey(flag ? new Color(0.19f, 0.21f, 0.24f) : new Color(1f, 0.8f, 0.3f), 0f),
						new GradientColorKey(flag ? new Color(0.4f, 0.43f, 0.46f) : new Color(1f, 0.2f, 0.03f), 1f)
					}, new GradientAlphaKey[2]
					{
						new GradientAlphaKey(flag ? 0.55f : 0.9f, 0f),
						new GradientAlphaKey(0f, 1f)
					});
					colorOverLifetime.color = gradient;
					ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
					sizeOverLifetime.enabled = true;
					sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, flag ? 3f : 0.5f), new Keyframe(1f, 0f)));
					ParticleSystemRenderer component = particleSystem.GetComponent<ParticleSystemRenderer>();
					component.sharedMaterial = material;
					component.renderMode = ParticleSystemRenderMode.Mesh;
					component.mesh = RoughParticleShapes.Circle;
					component.alignment = ParticleSystemRenderSpace.View;
					component.shadowCastingMode = ShadowCastingMode.Off;
					component.receiveShadows = false;
					emitters[i * 2 + j] = particleSystem;
				}
			}
		}
	}
}
