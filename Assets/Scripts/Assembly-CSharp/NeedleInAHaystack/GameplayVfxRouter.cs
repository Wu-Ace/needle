using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class GameplayVfxRouter
	{
		private const int CameraBufferCapacity = 32;

		private const int WildlifeGroundHitCapacity = 16;

		private static readonly List<Camera> RegisteredCameras = new List<Camera>(4);

		private static readonly Camera[] CameraBuffer = new Camera[32];

		private static readonly RaycastHit[] WildlifeGroundHits = new RaycastHit[16];

		private static GameplayVfxPoolHost host;

		private static GameplayVfxQuality quality = GameplayVfxQuality.Automatic;

		private static bool reducedParticles;

		private static float distanceScale = 1f;

		public static GameplayVfxQuality Quality
		{
			get
			{
				return quality;
			}
			set
			{
				quality = value;
			}
		}

		public static bool ReducedParticles
		{
			get
			{
				return reducedParticles;
			}
			set
			{
				reducedParticles = value;
			}
		}

		public static float DistanceScale
		{
			get
			{
				return distanceScale;
			}
			set
			{
				distanceScale = Mathf.Clamp(value, 0.25f, 2f);
			}
		}

		public static GameplayVfxStats Stats
		{
			get
			{
				if (!(host != null))
				{
					return default;
				}
				return host.GetStats();
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			host = null;
			RegisteredCameras.Clear();
			quality = GameplayVfxQuality.Automatic;
			reducedParticles = false;
			distanceScale = 1f;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Bootstrap()
		{
			if (Application.isPlaying && !(host != null))
			{
				GameObject gameObject = new GameObject("Gameplay VFX Pool");
				Object.DontDestroyOnLoad(gameObject);
				host = gameObject.AddComponent<GameplayVfxPoolHost>();
			}
		}

		public static void RegisterVisibilityCamera(Camera camera)
		{
			if (camera != null && !RegisteredCameras.Contains(camera))
			{
				RegisteredCameras.Add(camera);
			}
		}

		public static void UnregisterVisibilityCamera(Camera camera)
		{
			if (camera != null)
			{
				RegisteredCameras.Remove(camera);
			}
		}

		public static void PlayWildlifeDamage(Transform subject, Vector3 impactPoint, bool lethal)
		{
			Vector3 vector = ((subject != null) ? subject.position : impactPoint);
			Play(GameplayVfxEvent.WildlifeHitBurst, impactPoint, Vector3.up, lethal ? 1.35f : 0.92f);
			int num = Physics.RaycastNonAlloc(vector + Vector3.up * 0.75f, Vector3.down, WildlifeGroundHits, 8f, -5, QueryTriggerInteraction.Ignore);
			bool flag = false;
			float num2 = float.PositiveInfinity;
			Vector3 position = vector + Vector3.up * 0.015f;
			Vector3 normal = Vector3.up;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = WildlifeGroundHits[i];
				if (!(raycastHit.collider == null) && !(raycastHit.normal.y < 0.35f) && (!(subject != null) || !raycastHit.collider.transform.IsChildOf(subject)) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					position = raycastHit.point + raycastHit.normal * 0.012f;
					normal = raycastHit.normal;
					flag = true;
				}
			}
			if (!flag)
			{
				position = vector + Vector3.up * 0.015f;
			}
			Play(GameplayVfxEvent.WildlifeGroundSplatter, position, normal, lethal ? 1.25f : 0.82f);
		}

		public static bool Play(GameplayVfxEvent eventType, Vector3 position, float intensity = 1f)
		{
			return Play(eventType, position, Vector3.up, intensity);
		}

		public static bool Play(GameplayVfxEvent eventType, Vector3 position, Vector3 normal, float intensity = 1f)
		{
			if (!Application.isPlaying || host == null)
			{
				return false;
			}
			return host.TryPlay(eventType, position, normal, Mathf.Clamp01(intensity), 1f, quality, reducedParticles, distanceScale, ResolveNearestViewerDistanceSquared(position));
		}

		public static bool PlayScaled(GameplayVfxEvent eventType, Vector3 position, Vector3 normal, float intensity, float sizeMultiplier)
		{
			if ((eventType != GameplayVfxEvent.ExplosionSmoke && eventType != GameplayVfxEvent.ExplosionDebris) || !Application.isPlaying || host == null)
			{
				return false;
			}
			return host.TryPlay(eventType, position, normal, Mathf.Clamp01(intensity), Mathf.Clamp(sizeMultiplier, 0.25f, 10f), quality, reducedParticles, distanceScale, ResolveNearestViewerDistanceSquared(position));
		}

		public static bool PlayHarvestBurst(HayTool tool, Vector3 position, Vector3 normal, float intensity = 1f)
		{
			if (SearchPileModes.IsMeshLevel || NeedleStackLook.Active)
			{
				return false;
			}
			GameplayVfxEvent eventType;
			switch (tool)
			{
			case HayTool.Shovel:
				eventType = GameplayVfxEvent.ShovelHarvestChaff;
				break;
			case HayTool.Pitchfork:
				eventType = GameplayVfxEvent.PitchforkHarvestChaff;
				break;
			default:
				return false;
			}
			return Play(eventType, position, normal, intensity);
		}

		public static bool PlayPair(GameplayVfxEvent eventType, Vector3 firstPosition, Vector3 secondPosition, Vector3 normal, float intensity = 1f)
		{
			if (!Application.isPlaying || host == null)
			{
				return false;
			}
			return host.TryPlayPair(eventType, firstPosition, secondPosition, normal, Mathf.Clamp01(intensity), quality, reducedParticles, distanceScale, Mathf.Min(ResolveNearestViewerDistanceSquared(firstPosition), ResolveNearestViewerDistanceSquared(secondPosition)));
		}

		public static int GetPrewarmedCapacity(GameplayVfxEvent eventType)
		{
			return GameplayVfxPoolHost.GetDefinition(eventType).PoolCapacity;
		}

		public static int GetPerEffectActiveCap(GameplayVfxEvent eventType)
		{
			return GameplayVfxPoolHost.GetDefinition(eventType).ActiveCap;
		}

		public static float GetMaximumDistance(GameplayVfxEvent eventType)
		{
			return GameplayVfxPoolHost.GetDefinition(eventType).MaximumDistance;
		}

		public static int GetAuthoredParticleCount(GameplayVfxEvent eventType)
		{
			return GameplayVfxPoolHost.GetDefinition(eventType).ParticleCount;
		}

		internal static void AttachHost(GameplayVfxPoolHost candidate)
		{
			if (candidate != null && host == null)
			{
				host = candidate;
			}
		}

		private static float ResolveNearestViewerDistanceSquared(Vector3 point)
		{
			float num = float.PositiveInfinity;
			for (int num2 = RegisteredCameras.Count - 1; num2 >= 0; num2--)
			{
				Camera camera = RegisteredCameras[num2];
				if (camera == null)
				{
					RegisteredCameras.RemoveAt(num2);
				}
				else if (camera.isActiveAndEnabled)
				{
					num = Mathf.Min(num, (point - camera.transform.position).sqrMagnitude);
				}
			}
			int allCameras = Camera.GetAllCameras(CameraBuffer);
			for (int i = 0; i < allCameras; i++)
			{
				Camera camera2 = CameraBuffer[i];
				if (camera2 != null && camera2.isActiveAndEnabled)
				{
					num = Mathf.Min(num, (point - camera2.transform.position).sqrMagnitude);
				}
				CameraBuffer[i] = null;
			}
			if (FilmCameraController.TryGetEnvironmentVisibilityCamera(out var visibilityCamera) && visibilityCamera != null)
			{
				num = Mathf.Min(num, (point - visibilityCamera.transform.position).sqrMagnitude);
			}
			return num;
		}
	}
}
