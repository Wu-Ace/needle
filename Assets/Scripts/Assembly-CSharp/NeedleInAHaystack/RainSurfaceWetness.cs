using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RainSurfaceWetness : MonoBehaviour
	{
		private readonly struct SurfaceSnapshot
		{
			public readonly Collider Collider;

			public readonly PhysicsMaterial OriginalMaterial;

			public readonly PhysicsMaterial RuntimeWetMaterial;

			public SurfaceSnapshot(Collider collider, PhysicsMaterial runtimeWetMaterial)
			{
				Collider = collider;
				OriginalMaterial = ((collider != null) ? collider.sharedMaterial : null);
				RuntimeWetMaterial = runtimeWetMaterial;
			}
		}

		private sealed class WetMaterialVariant
		{
			public readonly PhysicsMaterial RuntimeMaterial;

			private readonly float dryStaticFriction;

			private readonly float dryDynamicFriction;

			public WetMaterialVariant(PhysicsMaterial source, float strength)
			{
				dryStaticFriction = ((source != null) ? source.staticFriction : 0.6f);
				dryDynamicFriction = ((source != null) ? source.dynamicFriction : 0.6f);
				RuntimeMaterial = new PhysicsMaterial("Runtime Rain-Wet " + ((source != null) ? source.name : "Default Surface"))
				{
					bounciness = ((source != null) ? source.bounciness : 0f),
					frictionCombine = ((source != null) ? source.frictionCombine : PhysicsMaterialCombine.Average),
					bounceCombine = ((source != null) ? source.bounceCombine : PhysicsMaterialCombine.Average)
				};
				Apply(strength);
			}

			public void Apply(float strength)
			{
				strength = Mathf.Clamp01(strength);
				RuntimeMaterial.staticFriction = ResolveSurfaceFriction(dryStaticFriction, 0.42f, strength);
				RuntimeMaterial.dynamicFriction = ResolveSurfaceFriction(dryDynamicFriction, 0.28f, strength);
			}
		}

		public const float WetStaticFriction = 0.42f;

		public const float WetDynamicFriction = 0.28f;

		public const float WetPlayerBrakingMultiplier = 0.58f;

		private const float DryStaticFriction = 0.6f;

		private const float DryDynamicFriction = 0.6f;

		private const float MinimumWalkableNormalDot = 0.58f;

		private const float RescanSeconds = 5f;

		private readonly Dictionary<int, SurfaceSnapshot> wetSurfaces = new Dictionary<int, SurfaceSnapshot>();

		private readonly Dictionary<int, WetMaterialVariant> wetMaterialVariants = new Dictionary<int, WetMaterialVariant>();

		private bool wet;

		private float wetnessStrength;

		private float appliedWetnessStrength = -1f;

		private float nextScanAt;

		public bool IsWet => wet;

		public float WetnessStrength => wetnessStrength;

		public int WetSurfaceCount => wetSurfaces.Count;

		private void Update()
		{
			if (wet && !(Time.unscaledTime < nextScanAt))
			{
				ApplyToNewCargoSurfaces();
				nextScanAt = Time.unscaledTime + 5f;
			}
		}

		private void OnDisable()
		{
			SetWetness(0f);
		}

		private void OnDestroy()
		{
			RestoreAll();
			foreach (WetMaterialVariant value in wetMaterialVariants.Values)
			{
				if (value?.RuntimeMaterial != null)
				{
					Object.Destroy(value.RuntimeMaterial);
				}
			}
			wetMaterialVariants.Clear();
		}

		public void SetWet(bool enabled)
		{
			SetWetness(enabled ? 1f : 0f);
		}

		public void SetWetness(float strength)
		{
			strength = Mathf.Clamp01(strength);
			wetnessStrength = strength;
			bool flag = strength > 0.001f;
			bool flag2 = wet != flag;
			wet = flag;
			if (!wet)
			{
				if (flag2 || wetSurfaces.Count > 0)
				{
					RestoreAll();
				}
				appliedWetnessStrength = -1f;
				return;
			}
			bool flag3 = Mathf.Abs(appliedWetnessStrength - strength) > 0.015f;
			if (flag3)
			{
				ApplyWetnessTuning(strength);
			}
			if (flag2)
			{
				ApplyToAllSurfaces();
				nextScanAt = Time.unscaledTime + 5f;
			}
			else if (flag3)
			{
				RefreshRegisteredSurfaceTuning();
			}
			if (Time.unscaledTime >= nextScanAt)
			{
				ApplyToNewCargoSurfaces();
				nextScanAt = Time.unscaledTime + 5f;
			}
		}

		public static bool IsEligibleWetSurface(Collider candidate)
		{
			if (candidate == null || !candidate.enabled || candidate.isTrigger || candidate.GetComponentInParent<PhysicsPlayerController>() != null || candidate.GetComponentInParent<CrewRagdoll>() != null || candidate.GetComponentInParent<SpringyMattress>() != null || candidate.GetComponentInParent<GrippySurface>() != null || candidate.GetComponentInParent<ProceduralNatureColliderCuller>() != null)
			{
				return false;
			}
			if (!(candidate is TerrainCollider) && !(candidate.attachedRigidbody == null))
			{
				return candidate.GetComponentInParent<GrabbableBody>() != null;
			}
			return true;
		}

		private void ApplyToAllSurfaces()
		{
			Collider[] array = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				ApplySurface(array[i]);
			}
			PruneDestroyed();
		}

		private void ApplyToNewCargoSurfaces()
		{
			GrabbableBody[] array = Object.FindObjectsByType<GrabbableBody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			foreach (GrabbableBody grabbableBody in array)
			{
				if (!(grabbableBody == null))
				{
					Collider[] componentsInChildren = grabbableBody.GetComponentsInChildren<Collider>(includeInactive: true);
					for (int j = 0; j < componentsInChildren.Length; j++)
					{
						ApplySurface(componentsInChildren[j]);
					}
				}
			}
			PruneDestroyed();
		}

		private void ApplySurface(Collider candidate)
		{
			if (IsEligibleWetSurface(candidate))
			{
				int instanceID = candidate.GetInstanceID();
				if (!wetSurfaces.TryGetValue(instanceID, out var value))
				{
					WetMaterialVariant orCreateWetMaterial = GetOrCreateWetMaterial(candidate.sharedMaterial);
					value = new SurfaceSnapshot(candidate, orCreateWetMaterial.RuntimeMaterial);
					wetSurfaces.Add(instanceID, value);
				}
				candidate.sharedMaterial = value.RuntimeWetMaterial;
				SlipperySurfaceModifier.RegisterExternalSurface(candidate, ResolvePlayerBraking(wetnessStrength), 0.58f, value.RuntimeWetMaterial.staticFriction, value.RuntimeWetMaterial.dynamicFriction);
			}
		}

		private void RefreshRegisteredSurfaceTuning()
		{
			float brakingMultiplier = ResolvePlayerBraking(wetnessStrength);
			foreach (SurfaceSnapshot value in wetSurfaces.Values)
			{
				Collider collider = value.Collider;
				if (!(collider == null))
				{
					collider.sharedMaterial = value.RuntimeWetMaterial;
					SlipperySurfaceModifier.RegisterExternalSurface(collider, brakingMultiplier, 0.58f, value.RuntimeWetMaterial.staticFriction, value.RuntimeWetMaterial.dynamicFriction);
				}
			}
		}

		private void RestoreAll()
		{
			foreach (SurfaceSnapshot value in wetSurfaces.Values)
			{
				Collider collider = value.Collider;
				if (!(collider == null))
				{
					SlipperySurfaceModifier.UnregisterExternalSurface(collider);
					if (collider.sharedMaterial == value.RuntimeWetMaterial)
					{
						collider.sharedMaterial = value.OriginalMaterial;
					}
				}
			}
			wetSurfaces.Clear();
		}

		private void PruneDestroyed()
		{
			if (wetSurfaces.Count == 0)
			{
				return;
			}
			List<int> list = new List<int>();
			foreach (KeyValuePair<int, SurfaceSnapshot> wetSurface in wetSurfaces)
			{
				if (wetSurface.Value.Collider == null)
				{
					list.Add(wetSurface.Key);
				}
			}
			for (int i = 0; i < list.Count; i++)
			{
				wetSurfaces.Remove(list[i]);
			}
		}

		private WetMaterialVariant GetOrCreateWetMaterial(PhysicsMaterial source)
		{
			int key = ((source != null) ? source.GetInstanceID() : 0);
			if (!wetMaterialVariants.TryGetValue(key, out var value))
			{
				value = new WetMaterialVariant(source, wetnessStrength);
				wetMaterialVariants.Add(key, value);
			}
			return value;
		}

		private void ApplyWetnessTuning(float strength)
		{
			foreach (WetMaterialVariant value in wetMaterialVariants.Values)
			{
				value?.Apply(strength);
			}
			appliedWetnessStrength = strength;
		}

		public static float ResolveStaticFriction(float strength)
		{
			return Mathf.Lerp(0.6f, 0.42f, Mathf.Clamp01(strength));
		}

		public static float ResolveDynamicFriction(float strength)
		{
			return Mathf.Lerp(0.6f, 0.28f, Mathf.Clamp01(strength));
		}

		public static float ResolvePlayerBraking(float strength)
		{
			return Mathf.Lerp(1f, 0.58f, Mathf.Clamp01(strength));
		}

		public static float ResolveSurfaceFriction(float authoredDryFriction, float wetTargetFriction, float strength)
		{
			float a = Mathf.Clamp01(authoredDryFriction);
			float b = Mathf.Min(a, Mathf.Clamp01(wetTargetFriction));
			return Mathf.Lerp(a, b, Mathf.Clamp01(strength));
		}
	}
}
