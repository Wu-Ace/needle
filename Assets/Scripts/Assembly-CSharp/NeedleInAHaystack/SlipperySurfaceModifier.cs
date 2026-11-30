using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class SlipperySurfaceModifier : MonoBehaviour
	{
		private readonly struct ExternalSurfaceSnapshot
		{
			public readonly bool HadRegistration;

			public readonly float MinimumWalkableNormalDot;

			public readonly float StaticFriction;

			public readonly float DynamicFriction;

			public readonly bool HadBrakingMultiplier;

			public readonly float BrakingMultiplier;

			public ExternalSurfaceSnapshot(bool hadRegistration, float minimumWalkableNormalDot, float staticFriction, float dynamicFriction, bool hadBrakingMultiplier, float brakingMultiplier)
			{
				HadRegistration = hadRegistration;
				MinimumWalkableNormalDot = minimumWalkableNormalDot;
				StaticFriction = staticFriction;
				DynamicFriction = dynamicFriction;
				HadBrakingMultiplier = hadBrakingMultiplier;
				BrakingMultiplier = brakingMultiplier;
			}
		}

		private readonly struct SurfaceSnapshot
		{
			public readonly Collider Collider;

			public readonly PhysicsMaterial SharedMaterial;

			public SurfaceSnapshot(Collider collider)
			{
				Collider = collider;
				SharedMaterial = ((collider != null) ? collider.sharedMaterial : null);
			}
		}

		[Header("Recipe")]
		[SerializeField]
		[Min(0f)]
		private int stageIndex;

		[SerializeField]
		private IndoorStageSection stageSection;

		[Header("Surfaces")]
		[SerializeField]
		private Collider[] surfaces = Array.Empty<Collider>();

		[SerializeField]
		private Collider[] grippyExclusions = Array.Empty<Collider>();

		[Header("Traction")]
		[SerializeField]
		[Range(0f, 1f)]
		private float staticFriction = 0.035f;

		[SerializeField]
		[Range(0f, 1f)]
		private float dynamicFriction = 0.02f;

		[SerializeField]
		[Range(0.05f, 1f)]
		private float playerBrakingMultiplier = 0.18f;

		[SerializeField]
		[Range(0.35f, 0.9f)]
		private float minimumWalkableNormalDot = 0.58f;

		private static readonly Dictionary<int, float> PlayerBrakingByCollider = new Dictionary<int, float>();

		private static readonly Dictionary<int, ExternalSurfaceSnapshot> ExternalSurfaceSnapshots = new Dictionary<int, ExternalSurfaceSnapshot>();

		private readonly List<SurfaceSnapshot> appliedSurfaces = new List<SurfaceSnapshot>();

		private IndoorRunRecipeCoordinator subscribedCoordinator;

		private IndoorStageDirector subscribedDirector;

		private PhysicsMaterial slipperyMaterial;

		private bool modifierSelected;

		private bool physicsApplied;

		public int StageIndex => stageIndex;

		public bool ModifierEnabled => modifierSelected;

		public bool PhysicsApplied => physicsApplied;

		public float PlayerBrakingMultiplier => playerBrakingMultiplier;

		public static bool ShouldApplyPhysics(bool recipeSelected, bool serverAuthority, bool stageCurrent)
		{
			return recipeSelected & serverAuthority & stageCurrent;
		}

		private void Reset()
		{
			stageSection = GetComponentInParent<IndoorStageSection>();
			surfaces = GetComponentsInChildren<Collider>(includeInactive: true);
		}

		private void Awake()
		{
			if (stageSection == null)
			{
				stageSection = GetComponentInParent<IndoorStageSection>();
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStaticRegistry()
		{
			PlayerBrakingByCollider.Clear();
			ExternalSurfaceSnapshots.Clear();
		}

		private void OnEnable()
		{
			BindRecipeCoordinator();
			RefreshFromRecipe();
		}

		private void FixedUpdate()
		{
			if (subscribedCoordinator == null && IndoorRunRecipeCoordinator.Instance != null)
			{
				BindRecipeCoordinator();
				RefreshFromRecipe();
			}
			BindStageDirector();
			RefreshPhysicsApplication();
		}

		private void Start()
		{
			BindRecipeCoordinator();
			RefreshFromRecipe();
		}

		private void OnDisable()
		{
			SetModifierEnabled(enabled: false);
			UnbindRecipeCoordinator();
			UnbindStageDirector();
		}

		private void OnDestroy()
		{
			RestoreSurfaces();
			UnbindRecipeCoordinator();
			UnbindStageDirector();
			if (slipperyMaterial != null)
			{
				UnityEngine.Object.Destroy(slipperyMaterial);
				slipperyMaterial = null;
			}
		}

		private void OnValidate()
		{
			stageIndex = Mathf.Max(0, stageIndex);
			staticFriction = Mathf.Clamp01(staticFriction);
			dynamicFriction = Mathf.Clamp01(dynamicFriction);
			playerBrakingMultiplier = Mathf.Clamp(playerBrakingMultiplier, 0.05f, 1f);
			minimumWalkableNormalDot = Mathf.Clamp(minimumWalkableNormalDot, 0.35f, 0.9f);
			if (surfaces == null)
			{
				surfaces = Array.Empty<Collider>();
			}
			if (grippyExclusions == null)
			{
				grippyExclusions = Array.Empty<Collider>();
			}
		}

		public void Configure(int configuredStageIndex, Collider[] configuredSurfaces, Collider[] configuredGrippyExclusions = null, float configuredPlayerBrakingMultiplier = 0.18f)
		{
			SetModifierEnabled(enabled: false);
			stageIndex = Mathf.Max(0, configuredStageIndex);
			surfaces = configuredSurfaces ?? Array.Empty<Collider>();
			grippyExclusions = configuredGrippyExclusions ?? Array.Empty<Collider>();
			playerBrakingMultiplier = Mathf.Clamp(configuredPlayerBrakingMultiplier, 0.05f, 1f);
			RefreshFromRecipe();
		}

		public void Configure(int configuredStageIndex, IndoorStageSection configuredStageSection, Collider[] configuredSurfaces, Collider[] configuredGrippyExclusions = null, float configuredPlayerBrakingMultiplier = 0.18f)
		{
			stageSection = configuredStageSection;
			Configure(configuredStageIndex, configuredSurfaces, configuredGrippyExclusions, configuredPlayerBrakingMultiplier);
		}

		public static bool TryGetPlayerBrakingMultiplier(Collider ground, out float multiplier)
		{
			if (ground != null && PlayerBrakingByCollider.TryGetValue(ground.GetInstanceID(), out multiplier))
			{
				return true;
			}
			multiplier = 1f;
			return false;
		}

		public static void RegisterExternalSurface(Collider surface, float brakingMultiplier, float minimumWalkableNormalDot, float staticFriction, float dynamicFriction)
		{
			if (!(surface == null) && !surface.isTrigger)
			{
				int instanceID = surface.GetInstanceID();
				if (!ExternalSurfaceSnapshots.ContainsKey(instanceID))
				{
					bool hadRegistration = StackContactIsolation.TryGetSurfaceSettings(surface, out var num, out var num2, out var num3);
					bool hadBrakingMultiplier = PlayerBrakingByCollider.TryGetValue(instanceID, out var value);
					ExternalSurfaceSnapshots[instanceID] = new ExternalSurfaceSnapshot(hadRegistration, num, num2, num3, hadBrakingMultiplier, value);
				}
				float value2 = Mathf.Clamp(brakingMultiplier, 0.05f, 1f);
				float num4 = Mathf.Clamp(minimumWalkableNormalDot, 0.35f, 0.9f);
				float num5 = Mathf.Clamp01(staticFriction);
				float num6 = Mathf.Clamp01(dynamicFriction);
				StackContactIsolation.RegisterSurface(surface, num4, num5, num6);
				PlayerBrakingByCollider[instanceID] = value2;
			}
		}

		public static void UnregisterExternalSurface(Collider surface)
		{
			if (surface == null)
			{
				return;
			}
			int instanceID = surface.GetInstanceID();
			if (ExternalSurfaceSnapshots.TryGetValue(instanceID, out var value))
			{
				if (value.HadRegistration)
				{
					StackContactIsolation.RegisterSurface(surface, value.MinimumWalkableNormalDot, value.StaticFriction, value.DynamicFriction);
				}
				else
				{
					StackContactIsolation.UnregisterSurface(surface);
				}
				ExternalSurfaceSnapshots.Remove(instanceID);
			}
			else
			{
				StackContactIsolation.UnregisterSurface(surface);
			}
			if (value.HadBrakingMultiplier)
			{
				PlayerBrakingByCollider[instanceID] = value.BrakingMultiplier;
			}
			else
			{
				PlayerBrakingByCollider.Remove(instanceID);
			}
		}

		public static float ResolveAccelerationMultiplier(float brakingMultiplier, Vector3 desiredVelocity, Vector3 currentVelocity)
		{
			float num = Mathf.Clamp(brakingMultiplier, 0.05f, 1f);
			Vector3 lhs = Vector3.ProjectOnPlane(desiredVelocity, Vector3.up);
			Vector3 rhs = Vector3.ProjectOnPlane(currentVelocity, Vector3.up);
			int num2;
			int num3;
			if (!(lhs.sqrMagnitude < 0.0001f))
			{
				if (rhs.sqrMagnitude > 0.0001f)
				{
					num2 = ((Vector3.Dot(lhs, rhs) <= 0f) ? 1 : 0);
					if (num2 != 0)
					{
						goto IL_0071;
					}
				}
				else
				{
					num2 = 0;
				}
				num3 = ((lhs.sqrMagnitude < rhs.sqrMagnitude) ? 1 : 0);
				goto IL_0072;
			}
			num2 = 1;
			goto IL_0071;
			IL_0071:
			num3 = 0;
			goto IL_0072;
			IL_0072:
			bool flag = (byte)num3 != 0;
			if (((uint)num2 | (flag ? 1u : 0u)) != 0)
			{
				return num;
			}
			return Mathf.Sqrt(num);
		}

		private void HandleRecipeChanged(IndoorRunRecipe _)
		{
			RefreshFromRecipe();
		}

		private void HandleStageChanged()
		{
			RefreshPhysicsApplication();
		}

		private void BindRecipeCoordinator()
		{
			IndoorRunRecipeCoordinator instance = IndoorRunRecipeCoordinator.Instance;
			if (!(instance == subscribedCoordinator))
			{
				UnbindRecipeCoordinator();
				subscribedCoordinator = instance;
				if (subscribedCoordinator != null)
				{
					subscribedCoordinator.RecipeChanged += HandleRecipeChanged;
				}
			}
		}

		private void UnbindRecipeCoordinator()
		{
			if (subscribedCoordinator != null)
			{
				subscribedCoordinator.RecipeChanged -= HandleRecipeChanged;
				subscribedCoordinator = null;
			}
		}

		private void BindStageDirector()
		{
			IndoorStageDirector instance = IndoorStageDirector.Instance;
			if (!(instance == subscribedDirector))
			{
				UnbindStageDirector();
				subscribedDirector = instance;
				if (subscribedDirector != null)
				{
					subscribedDirector.Changed += HandleStageChanged;
				}
			}
		}

		private void UnbindStageDirector()
		{
			if (subscribedDirector != null)
			{
				subscribedDirector.Changed -= HandleStageChanged;
				subscribedDirector = null;
			}
		}

		private void RefreshFromRecipe()
		{
			if (base.isActiveAndEnabled)
			{
				BindRecipeCoordinator();
				bool modifierEnabled = subscribedCoordinator != null && subscribedCoordinator.TryGetStageRecipe(stageIndex, out var recipe) && recipe.HasModifier(IndoorStageModifierKind.SlipperyFloor);
				SetModifierEnabled(modifierEnabled);
			}
		}

		private void SetModifierEnabled(bool enabled)
		{
			modifierSelected = enabled;
			RefreshPhysicsApplication();
		}

		private void RefreshPhysicsApplication()
		{
			BindStageDirector();
			bool stageCurrent = subscribedDirector != null && subscribedDirector.IsStageCurrent(stageIndex) && (stageSection == null || stageSection.RuntimeState == IndoorStageSectionState.Active);
			bool flag = ShouldApplyPhysics(modifierSelected, HasServerPhysicsAuthority(), stageCurrent);
			if (flag == physicsApplied)
			{
				if (flag)
				{
					EnsureActiveRegistrations();
				}
				return;
			}
			RestoreSurfaces();
			physicsApplied = flag;
			if (!physicsApplied)
			{
				return;
			}
			EnsureRuntimeMaterial();
			for (int i = 0; i < surfaces.Length; i++)
			{
				Collider collider = surfaces[i];
				if (IsEligibleSurface(collider))
				{
					appliedSurfaces.Add(new SurfaceSnapshot(collider));
					collider.sharedMaterial = slipperyMaterial;
					StackContactIsolation.RegisterSurface(collider, minimumWalkableNormalDot, staticFriction, dynamicFriction);
					PlayerBrakingByCollider[collider.GetInstanceID()] = playerBrakingMultiplier;
				}
			}
		}

		private void EnsureActiveRegistrations()
		{
			for (int i = 0; i < appliedSurfaces.Count; i++)
			{
				Collider collider = appliedSurfaces[i].Collider;
				if (!(collider == null))
				{
					StackContactIsolation.RegisterSurface(collider, minimumWalkableNormalDot, staticFriction, dynamicFriction);
					PlayerBrakingByCollider[collider.GetInstanceID()] = playerBrakingMultiplier;
				}
			}
		}

		private bool IsEligibleSurface(Collider candidate)
		{
			if (candidate == null || candidate.isTrigger || candidate.GetComponentInParent<GrippySurface>() != null)
			{
				return false;
			}
			for (int i = 0; i < grippyExclusions.Length; i++)
			{
				if (grippyExclusions[i] == candidate)
				{
					return false;
				}
			}
			return true;
		}

		private void RestoreSurfaces()
		{
			for (int i = 0; i < appliedSurfaces.Count; i++)
			{
				SurfaceSnapshot surfaceSnapshot = appliedSurfaces[i];
				Collider collider = surfaceSnapshot.Collider;
				if (!(collider == null))
				{
					StackContactIsolation.UnregisterSurface(collider);
					PlayerBrakingByCollider.Remove(collider.GetInstanceID());
					if (collider.sharedMaterial == slipperyMaterial)
					{
						collider.sharedMaterial = surfaceSnapshot.SharedMaterial;
					}
				}
			}
			appliedSurfaces.Clear();
			physicsApplied = false;
		}

		private void EnsureRuntimeMaterial()
		{
			if (slipperyMaterial != null)
			{
				slipperyMaterial.staticFriction = staticFriction;
				slipperyMaterial.dynamicFriction = dynamicFriction;
				return;
			}
			slipperyMaterial = new PhysicsMaterial($"Stage {stageIndex + 1} Slippery Floor")
			{
				staticFriction = staticFriction,
				dynamicFriction = dynamicFriction,
				bounciness = 0f,
				frictionCombine = PhysicsMaterialCombine.Minimum,
				bounceCombine = PhysicsMaterialCombine.Minimum
			};
		}

		private static bool HasServerPhysicsAuthority()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return true;
		}
	}
}
