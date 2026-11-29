using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class WeatherElectricalHazard : MonoBehaviour
	{
		private sealed class ElectricalExposure
		{
			public PlayerVitals Vitals;

			public UnityEngine.Object Source;

			public double StartedAt;

			public double LastRefreshedAt;
		}

		public const float ElectrocutionExposureSeconds = 0.45f;

		private const float ExposureRefreshGraceSeconds = 0.14f;

		private const string ElectricityResourcePath = "VFX/vfx_Electricity_01";

		[SerializeField]
		private WeatherElectricalElementKind elementKind;

		[SerializeField]
		private Collider[] contactColliders = Array.Empty<Collider>();

		private readonly List<ParticleSystem> sparkBursts = new List<ParticleSystem>(12);

		private readonly List<GameObject> electricityInstances = new List<GameObject>(12);

		private readonly List<ElectricalExposure> activeExposures = new List<ElectricalExposure>(4);

		private GameObject sparkRoot;

		private bool energized;

		private bool sparkVisualsActive;

		private float lastSparkIntensity = -1f;

		private static bool missingElectricityPrefabReported;

		public WeatherElectricalElementKind ElementKind => elementKind;

		public bool IsEnergized => ResolveRainEnergized();

		public int ContactColliderCount
		{
			get
			{
				Collider[] array = contactColliders;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		private void Awake()
		{
			if (contactColliders == null || contactColliders.Length == 0)
			{
				contactColliders = GetComponentsInChildren<Collider>(includeInactive: true);
			}
			contactColliders = FilterSolidContactColliders(contactColliders);
			InstallRelays();
		}

		private void Update()
		{
			energized = ResolveRainEnergized();
			PruneElectricalExposures();
			float num = ResolveRainVisualStrength();
			bool flag = num > 0.001f;
			if (flag != sparkVisualsActive)
			{
				sparkVisualsActive = flag;
				RefreshSparkState();
			}
			if (sparkVisualsActive)
			{
				UpdateSparkIntensity(num);
			}
		}

		private void OnDisable()
		{
			ResetPresentationImmediately();
		}

		public void Configure(WeatherElectricalElementKind kind, Collider[] colliders = null)
		{
			elementKind = kind;
			Collider[] candidates = ((colliders == null || colliders.Length == 0) ? GetComponentsInChildren<Collider>(includeInactive: true) : colliders);
			contactColliders = FilterSolidContactColliders(candidates);
			InstallRelays();
			RebuildSparks();
		}

		public void ResetPresentationImmediately()
		{
			energized = false;
			sparkVisualsActive = false;
			activeExposures.Clear();
			StopSparkBursts();
		}

		public static void ResetAllPresentationsForFreshRun()
		{
			WeatherElectricalHazard[] array = UnityEngine.Object.FindObjectsByType<WeatherElectricalHazard>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				array[i]?.ResetPresentationImmediately();
			}
		}

		public bool TryElectrocuteServer(PlayerVitals vitals)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			bool serverAuthority = singleton == null || !singleton.IsListening || singleton.IsServer;
			if (!ContactQualifies(ResolveRainEnergized(), serverAuthority, vitals))
			{
				return false;
			}
			return vitals.KillInstantlyServer();
		}

		public bool TryElectrocuteAfterGrabDelayServer(PlayerVitals vitals, UnityEngine.Object exposureSource)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			bool serverAuthority = singleton == null || !singleton.IsListening || singleton.IsServer;
			if (!ContactQualifies(ResolveRainEnergized(), serverAuthority, vitals))
			{
				CancelElectrocutionExposureServer(vitals, exposureSource);
				return false;
			}
			if ((object)exposureSource == null)
			{
				exposureSource = this;
			}
			double timeAsDouble = Time.timeAsDouble;
			ElectricalExposure electricalExposure = null;
			for (int i = 0; i < activeExposures.Count; i++)
			{
				ElectricalExposure electricalExposure2 = activeExposures[i];
				if (electricalExposure2 != null && electricalExposure2.Vitals == vitals && electricalExposure2.Source == exposureSource)
				{
					electricalExposure = electricalExposure2;
					break;
				}
			}
			if (electricalExposure == null)
			{
				activeExposures.Add(new ElectricalExposure
				{
					Vitals = vitals,
					Source = exposureSource,
					StartedAt = timeAsDouble,
					LastRefreshedAt = timeAsDouble
				});
				return false;
			}
			electricalExposure.LastRefreshedAt = timeAsDouble;
			if (timeAsDouble - electricalExposure.StartedAt < 0.44999998807907104)
			{
				return false;
			}
			activeExposures.Remove(electricalExposure);
			return vitals.KillInstantlyServer();
		}

		public void CancelElectrocutionExposureServer(PlayerVitals vitals, UnityEngine.Object exposureSource = null)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton != null && singleton.IsListening && !singleton.IsServer)
			{
				return;
			}
			for (int num = activeExposures.Count - 1; num >= 0; num--)
			{
				ElectricalExposure electricalExposure = activeExposures[num];
				if (electricalExposure == null || ((vitals == null || electricalExposure.Vitals == vitals) && (exposureSource == null || electricalExposure.Source == exposureSource)))
				{
					activeExposures.RemoveAt(num);
				}
			}
		}

		public static bool ContactQualifies(bool rainEnergized, bool serverAuthority, PlayerVitals vitals)
		{
			if ((rainEnergized & serverAuthority) && vitals != null)
			{
				return !vitals.IsDead;
			}
			return false;
		}

		private void PruneElectricalExposures()
		{
			if (activeExposures.Count == 0)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if ((!(singleton == null) && singleton.IsListening && !singleton.IsServer) || !ResolveRainEnergized())
			{
				activeExposures.Clear();
				return;
			}
			double timeAsDouble = Time.timeAsDouble;
			for (int num = activeExposures.Count - 1; num >= 0; num--)
			{
				ElectricalExposure electricalExposure = activeExposures[num];
				if (electricalExposure == null || electricalExposure.Vitals == null || electricalExposure.Vitals.IsDead || electricalExposure.Source == null || timeAsDouble - electricalExposure.LastRefreshedAt > 0.14000000059604645)
				{
					activeExposures.RemoveAt(num);
				}
			}
		}

		public static bool IsLethalContactCollider(Collider candidate)
		{
			if (candidate != null && candidate.enabled)
			{
				return !candidate.isTrigger;
			}
			return false;
		}

		private static Collider[] FilterSolidContactColliders(Collider[] candidates)
		{
			if (candidates == null || candidates.Length == 0)
			{
				return Array.Empty<Collider>();
			}
			List<Collider> list = new List<Collider>(candidates.Length);
			for (int i = 0; i < candidates.Length; i++)
			{
				if (IsLethalContactCollider(candidates[i]))
				{
					list.Add(candidates[i]);
				}
			}
			return list.ToArray();
		}

		public static void EnsureMissionHazardsInstalled()
		{
			RepairSocket[] array = UnityEngine.Object.FindObjectsByType<RepairSocket>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			foreach (RepairSocket repairSocket in array)
			{
				if (!(repairSocket == null))
				{
					Transform transform = ResolveTowerRoot(repairSocket.transform);
					EnsureOn((transform != null) ? transform.gameObject : repairSocket.gameObject, WeatherElectricalElementKind.Tower);
				}
			}
			GrabbableBody[] array2 = UnityEngine.Object.FindObjectsByType<GrabbableBody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			foreach (GrabbableBody grabbableBody in array2)
			{
				MissionCargoIntegrity missionCargoIntegrity = ((grabbableBody != null) ? grabbableBody.GetComponent<MissionCargoIntegrity>() : null);
				bool flag = missionCargoIntegrity != null && missionCargoIntegrity.Kind == MissionCargoKind.ReplacementFuse;
				if (!(grabbableBody == null) && (flag || grabbableBody.name.IndexOf("fuse", StringComparison.OrdinalIgnoreCase) >= 0))
				{
					EnsureOn(grabbableBody.gameObject, WeatherElectricalElementKind.ReplacementFuse);
				}
			}
		}

		public static WeatherElectricalHazard EnsureOn(GameObject target, WeatherElectricalElementKind kind)
		{
			if (target == null)
			{
				return null;
			}
			WeatherElectricalHazard weatherElectricalHazard = target.GetComponent<WeatherElectricalHazard>();
			bool num = weatherElectricalHazard == null;
			if (num)
			{
				weatherElectricalHazard = target.AddComponent<WeatherElectricalHazard>();
			}
			if (num || weatherElectricalHazard.ElementKind != kind || weatherElectricalHazard.ContactColliderCount == 0)
			{
				weatherElectricalHazard.Configure(kind);
			}
			return weatherElectricalHazard;
		}

		public static Transform ResolveTowerRoot(Transform socket)
		{
			Transform transform = socket;
			while (transform != null)
			{
				if (transform.name.IndexOf("electrical mast", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return transform;
				}
				transform = transform.parent;
			}
			return socket;
		}

		private void InstallRelays()
		{
			if (contactColliders == null)
			{
				contactColliders = Array.Empty<Collider>();
			}
			for (int i = 0; i < contactColliders.Length; i++)
			{
				Collider collider = contactColliders[i];
				if (IsLethalContactCollider(collider))
				{
					WeatherElectricalContactRelay weatherElectricalContactRelay = collider.GetComponent<WeatherElectricalContactRelay>();
					if (weatherElectricalContactRelay == null)
					{
						weatherElectricalContactRelay = collider.gameObject.AddComponent<WeatherElectricalContactRelay>();
					}
					weatherElectricalContactRelay.Configure(this);
				}
			}
		}

		private void RefreshSparkState()
		{
			if (sparkVisualsActive)
			{
				EnsureSparks();
				UpdateSparkIntensity(ResolveRainVisualStrength(), force: true);
			}
			else
			{
				StopSparkBursts();
			}
		}

		private void RebuildSparks()
		{
			if (sparkRoot != null)
			{
				UnityEngine.Object.Destroy(sparkRoot);
				sparkRoot = null;
			}
			sparkBursts.Clear();
			electricityInstances.Clear();
			lastSparkIntensity = -1f;
			if (sparkVisualsActive)
			{
				EnsureSparks();
			}
		}

		private void EnsureSparks()
		{
			if (sparkRoot != null)
			{
				sparkRoot.SetActive(value: true);
				return;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("VFX/vfx_Electricity_01");
			if (gameObject == null)
			{
				if (!missingElectricityPrefabReported)
				{
					missingElectricityPrefabReported = true;
					Debug.LogError("Weather electricity prefab is missing from Resources/VFX/vfx_Electricity_01. Run the Quick Effects VFX authoring import before building.", this);
				}
				return;
			}
			sparkRoot = new GameObject("Free Quick Effects Electricity");
			sparkRoot.transform.SetParent(base.transform, worldPositionStays: false);
			Vector3 lossyScale = base.transform.lossyScale;
			sparkRoot.transform.localScale = new Vector3(SafeScaleReciprocal(lossyScale.x), SafeScaleReciprocal(lossyScale.y), SafeScaleReciprocal(lossyScale.z));
			int num = ((elementKind == WeatherElectricalElementKind.Tower) ? 8 : 3);
			float num2 = ((elementKind == WeatherElectricalElementKind.Tower) ? 0.58f : 0.3f);
			for (int i = 0; i < num; i++)
			{
				GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, sparkRoot.transform, worldPositionStays: true);
				gameObject2.name = $"Electricity Contact {i + 1:00}";
				gameObject2.transform.SetPositionAndRotation(ResolveEmitterWorldPoint(i), Quaternion.Euler(Mathf.Repeat((float)i * 47f, 360f), Mathf.Repeat((float)i * 137.508f, 360f), Mathf.Repeat((float)i * 83f, 360f)));
				gameObject2.transform.localScale = Vector3.one * num2;
				electricityInstances.Add(gameObject2);
				ParticleSystem[] componentsInChildren = gameObject2.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
				foreach (ParticleSystem particleSystem in componentsInChildren)
				{
					if (!(particleSystem == null))
					{
						particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
						sparkBursts.Add(particleSystem);
					}
				}
			}
			UpdateSparkIntensity(ResolveRainVisualStrength(), force: true);
		}

		private static float SafeScaleReciprocal(float scale)
		{
			if (!(Mathf.Abs(scale) > 0.0001f))
			{
				return 1f;
			}
			return 1f / Mathf.Abs(scale);
		}

		private Vector3 ResolveEmitterWorldPoint(int emitterIndex)
		{
			Collider[] array = contactColliders;
			List<Collider> list = new List<Collider>((array != null) ? array.Length : 0);
			if (contactColliders != null)
			{
				for (int i = 0; i < contactColliders.Length; i++)
				{
					Collider collider = contactColliders[i];
					if (collider != null && collider.enabled && !collider.isTrigger)
					{
						list.Add(collider);
					}
				}
			}
			Bounds bounds = ((list.Count > 0) ? list[emitterIndex % list.Count].bounds : CalculateBounds());
			float t = Mathf.Repeat((float)(emitterIndex + 1) * 0.6180339f, 1f);
			float t2 = Mathf.Repeat((float)(emitterIndex + 1) * 0.381966f + 0.23f, 1f);
			return (emitterIndex % 6) switch
			{
				0 => new Vector3(bounds.max.x, Mathf.Lerp(bounds.min.y, bounds.max.y, t), Mathf.Lerp(bounds.min.z, bounds.max.z, t2)), 
				1 => new Vector3(bounds.min.x, Mathf.Lerp(bounds.min.y, bounds.max.y, t), Mathf.Lerp(bounds.min.z, bounds.max.z, t2)), 
				2 => new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, t), bounds.max.y, Mathf.Lerp(bounds.min.z, bounds.max.z, t2)), 
				3 => new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, t), bounds.min.y, Mathf.Lerp(bounds.min.z, bounds.max.z, t2)), 
				4 => new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, t), Mathf.Lerp(bounds.min.y, bounds.max.y, t2), bounds.max.z), 
				_ => new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, t), Mathf.Lerp(bounds.min.y, bounds.max.y, t2), bounds.min.z), 
			};
		}

		private bool ResolveRainEnergized()
		{
			WeatherHazardDirector active = WeatherHazardDirector.Active;
			if (!(active != null))
			{
				return energized;
			}
			return active.RainElectricalHazardActive;
		}

		private float ResolveRainVisualStrength()
		{
			WeatherHazardDirector active = WeatherHazardDirector.Active;
			if (!(active != null))
			{
				if (!energized)
				{
					return 0f;
				}
				return 1f;
			}
			return Mathf.Clamp01(active.CurrentRainStrength);
		}

		private void UpdateSparkIntensity(float rainStrength, bool force = false)
		{
			rainStrength = Mathf.Clamp01(rainStrength);
			if (!force && Mathf.Abs(rainStrength - lastSparkIntensity) < 0.025f)
			{
				return;
			}
			lastSparkIntensity = rainStrength;
			float t = ResolveSparkCueStrength(rainStrength);
			int num = Mathf.Clamp(Mathf.CeilToInt((float)electricityInstances.Count * Mathf.Lerp(0.12f, 1f, t)), (electricityInstances.Count > 0) ? 1 : 0, electricityInstances.Count);
			float simulationSpeed = Mathf.Lerp(0.42f, 1.25f, t);
			if (sparkRoot != null)
			{
				sparkRoot.SetActive(value: true);
			}
			for (int i = 0; i < electricityInstances.Count; i++)
			{
				GameObject gameObject = electricityInstances[i];
				if (gameObject == null)
				{
					continue;
				}
				bool flag = i < num;
				if (gameObject.activeSelf != flag)
				{
					gameObject.SetActive(flag);
				}
				ParticleSystem[] componentsInChildren = gameObject.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
				foreach (ParticleSystem particleSystem in componentsInChildren)
				{
					if (particleSystem == null)
					{
						continue;
					}
					ParticleSystem.MainModule main = particleSystem.main;
					main.simulationSpeed = simulationSpeed;
					if (flag)
					{
						if (!particleSystem.isPlaying)
						{
							particleSystem.Play(withChildren: true);
						}
					}
					else if (particleSystem.isPlaying)
					{
						particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
					}
				}
			}
		}

		private static float ResolveSparkCueStrength(float rainStrength)
		{
			return Mathf.Sqrt(Mathf.Clamp01(rainStrength));
		}

		private void StopSparkBursts()
		{
			lastSparkIntensity = -1f;
			for (int i = 0; i < sparkBursts.Count; i++)
			{
				ParticleSystem particleSystem = sparkBursts[i];
				if (particleSystem != null)
				{
					particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				}
			}
			if (sparkRoot != null)
			{
				sparkRoot.SetActive(value: false);
			}
		}

		private Bounds CalculateBounds()
		{
			bool flag = false;
			Bounds result = new Bounds(base.transform.position, Vector3.one * 0.5f);
			for (int i = 0; i < contactColliders.Length; i++)
			{
				Collider collider = contactColliders[i];
				if (!(collider == null) && !collider.isTrigger)
				{
					if (!flag)
					{
						result = collider.bounds;
						flag = true;
					}
					else
					{
						result.Encapsulate(collider.bounds);
					}
				}
			}
			return result;
		}
	}
}
