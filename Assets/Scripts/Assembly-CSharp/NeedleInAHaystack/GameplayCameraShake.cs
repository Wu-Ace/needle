using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	public sealed class GameplayCameraShake : MonoBehaviour
	{
		private struct Source
		{
			public int Key;

			public Vector3 Position;

			public float Radius;

			public float Strength;

			public float Started;

			public float Expires;

			public bool Continuous;
			public bool Gunshot;
		}

		private static readonly Source[] sources = new Source[32];

		private static int nextImpulse;

		private Camera target;

		private PhysicsPlayerController player;

		private bool applied;

		private Vector3 originalPosition;

		private Quaternion originalRotation;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSources()
		{
			Array.Clear(sources, 0, sources.Length);
			nextImpulse = 0;
		}

		public static void Install(PhysicsPlayerController owner)
		{
			if (!(owner == null) && !(owner.ViewCamera == null))
			{
				GameplayCameraShake gameplayCameraShake = owner.ViewCamera.GetComponent<GameplayCameraShake>();
				if (gameplayCameraShake == null)
				{
					gameplayCameraShake = owner.ViewCamera.gameObject.AddComponent<GameplayCameraShake>();
				}
				gameplayCameraShake.target = owner.ViewCamera;
				gameplayCameraShake.player = owner;
			}
		}

		public static void Impulse(Vector3 position, float radius, float strength, float seconds = 0.55f)
		{
			SetSource(0, position, radius, strength, seconds, continuous: false);
		}

		public static void Sustain(int sourceId, Vector3 position, float radius, float strength)
		{
			SetSource(sourceId, position, radius, strength, 0.18f, continuous: true);
		}

		public static void Gunshot(Vector3 position,float radius,float strength,float seconds)
		{
			SetSource(0,position,radius,strength,seconds,false,true);
		}

		private static void SetSource(int key, Vector3 position, float radius, float strength, float seconds, bool continuous,bool gunshot=false)
		{
			if (radius <= 0f || strength <= 0f || seconds <= 0f)
			{
				return;
			}
			int num = -1;
			float unscaledTime = Time.unscaledTime;
			if (continuous)
			{
				for (int i = 0; i < sources.Length; i++)
				{
					if (sources[i].Continuous && sources[i].Key == key)
					{
						num = i;
						break;
					}
				}
			}
			if (num < 0)
			{
				for (int j = 0; j < sources.Length; j++)
				{
					if (sources[j].Expires <= unscaledTime)
					{
						num = j;
						break;
					}
				}
			}
			if (num < 0)
			{
				num = nextImpulse;
				nextImpulse = (nextImpulse + 1) % sources.Length;
			}
			bool flag = continuous && sources[num].Continuous && sources[num].Key == key && sources[num].Expires > unscaledTime;
			sources[num] = new Source
			{
				Key = key,
				Position = position,
				Radius = radius,
				Strength = Mathf.Clamp01(strength),
				Started = (flag ? sources[num].Started : unscaledTime),
				Expires = unscaledTime + seconds,
				Continuous = continuous, Gunshot = gunshot
			};
		}

		internal static float Attenuation(float distance, float radius)
		{
			if (!(radius > 0f))
			{
				return 0f;
			}
			return Mathf.Pow(Mathf.Clamp01(1f - distance / radius), 2f);
		}

		private float Sample(Vector3 position,out float shots)
		{
			shots=0f;
			float num = 0f;
			float unscaledTime = Time.unscaledTime;
			Source[] array = sources;
			for (int i = 0; i < array.Length; i++)
			{
				Source source = array[i];
				if (!(source.Expires <= unscaledTime))
				{
					float num2 = (source.Continuous ? (Mathf.Clamp01((unscaledTime - source.Started) / 0.2f) * Mathf.Clamp01((source.Expires - unscaledTime) / 0.12f)) : Mathf.Clamp01((source.Expires - unscaledTime) / Mathf.Max(0.01f, source.Expires - source.Started)));
					float weight=source.Strength * num2 * Attenuation(Vector3.Distance(position, source.Position), source.Radius);
					if(source.Gunshot) shots+=weight; else num+=weight;
				}
			}
			shots=Mathf.Clamp01(shots);
			return Mathf.Clamp01(num);
		}

		private void OnEnable()
		{
			RenderPipelineManager.beginCameraRendering += Begin;
			RenderPipelineManager.endCameraRendering += End;
		}

		private void OnDisable()
		{
			Restore();
			RenderPipelineManager.beginCameraRendering -= Begin;
			RenderPipelineManager.endCameraRendering -= End;
		}

		private void Begin(ScriptableRenderContext context, Camera camera)
		{
			if (camera == target)
			{
				Apply();
			}
		}

		private void End(ScriptableRenderContext context, Camera camera)
		{
			if (camera == target)
			{
				Restore();
			}
		}

		private void OnPreCull()
		{
			if (GraphicsSettings.currentRenderPipeline == null)
			{
				Apply();
			}
		}

		private void OnPostRender()
		{
			if (GraphicsSettings.currentRenderPipeline == null)
			{
				Restore();
			}
		}

		private void LateUpdate()
		{
			Restore();
		}

		private void Apply()
		{
			Restore();
			LocalGameSettings localGameSettings = LocalPauseSettingsService.Instance?.EffectiveSettings;
			if (!(player == null) && player.IsSpawned && player.IsOwner && player.AcceptMachineInput && !player.IsExternallyDriven && (localGameSettings == null || localGameSettings.screenShake) && (localGameSettings == null || !localGameSettings.reducedMotion))
			{
				float num = Sample(base.transform.position,out float shots);
				if (num>0f || shots>0f)
				{
					originalPosition = base.transform.localPosition;
					originalRotation = base.transform.localRotation;
					float unscaledTime = Time.unscaledTime;
					Vector3 vector = new Vector3(Mathf.Sin(unscaledTime * 71f), Mathf.Sin(unscaledTime * 83f + 1.7f), Mathf.Sin(unscaledTime * 59f + 0.4f));
					vector*=num;
					if(shots>0f){
						float t=unscaledTime*24f;
						vector+=shots*new Vector3(Mathf.PerlinNoise(t,1.37f)-.5f,Mathf.PerlinNoise(t,9.61f)-.5f,Mathf.PerlinNoise(t,22.73f)-.5f)*6f;
					}
					base.transform.localPosition = originalPosition + vector * .025f;
					base.transform.localRotation = originalRotation * Quaternion.Euler(Vector3.Scale(vector, new Vector3(0.7f, 0.45f, 0.8f)));
					applied = true;
				}
			}
		}

		private void Restore()
		{
			if (applied)
			{
				base.transform.SetLocalPositionAndRotation(originalPosition, originalRotation);
				applied = false;
			}
		}
	}
}
