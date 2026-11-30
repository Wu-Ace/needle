using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(BoxCollider))]
	public sealed class SeededFanVolume : MonoBehaviour
	{
		private const int MaximumOverlaps = 64;

		[Header("Recipe")]
		[SerializeField]
		[Min(0f)]
		private int stageIndex;

		[SerializeField]
		private IndoorStageSection stageSection;

		[Header("Volume")]
		[SerializeField]
		private BoxCollider fanVolume;

		[SerializeField]
		private LayerMask affectedLayers = -1;

		[Header("Bounded force")]
		[SerializeField]
		[Min(0.1f)]
		private float acceleration = 2.2f;

		[SerializeField]
		[Range(0.1f, 4f)]
		private float maximumAcceleration = 3.5f;

		[SerializeField]
		[Min(1f)]
		private float downwindSpeedCap = 7.5f;

		[SerializeField]
		[Range(0f, 0.45f)]
		private float pulseAmount = 0.12f;

		[SerializeField]
		[Range(0f, 0.45f)]
		private float minimumEdgeForce = 0.2f;

		[Header("Telegraph")]
		[SerializeField]
		private Transform directionCue;

		[SerializeField]
		private Renderer[] cueRenderers = Array.Empty<Renderer>();

		private readonly Collider[] overlaps = new Collider[64];

		private readonly HashSet<int> affectedBodies = new HashSet<int>();

		private IndoorRunRecipeCoordinator subscribedCoordinator;

		private IndoorStageDirector subscribedDirector;

		private Vector3 windDirection = Vector3.right;

		private int appliedSeed;

		private long simulationTick;

		private bool modifierSelected;

		private bool cuePoseCaptured;

		private Vector3 authoredCuePosition;

		public int StageIndex => stageIndex;

		public bool ModifierSelected => modifierSelected;

		public Vector3 WindDirection => windDirection;

		public int AppliedSeed => appliedSeed;

		public float Acceleration => Mathf.Min(acceleration, maximumAcceleration);

		public float DownwindSpeedCap => downwindSpeedCap;

		public static bool ShouldApplyPhysics(bool recipeSelected, bool serverAuthority, bool stageCurrent)
		{
			return recipeSelected & serverAuthority & stageCurrent;
		}

		private void Reset()
		{
			stageSection = GetComponentInParent<IndoorStageSection>();
			fanVolume = GetComponent<BoxCollider>();
			if (fanVolume != null)
			{
				fanVolume.isTrigger = true;
			}
		}

		private void Awake()
		{
			if (stageSection == null)
			{
				stageSection = GetComponentInParent<IndoorStageSection>();
			}
			ResolveReferences();
			SetTelegraphVisible(visible: false);
		}

		private void OnEnable()
		{
			BindRecipeCoordinator();
			RefreshFromRecipe();
		}

		private void Start()
		{
			BindRecipeCoordinator();
			RefreshFromRecipe();
		}

		private void OnDisable()
		{
			modifierSelected = false;
			SetTelegraphVisible(visible: false);
			UnbindRecipeCoordinator();
			UnbindStageDirector();
		}

		private void OnValidate()
		{
			stageIndex = Mathf.Max(0, stageIndex);
			acceleration = Mathf.Max(0.1f, acceleration);
			maximumAcceleration = Mathf.Clamp(maximumAcceleration, 0.1f, 4f);
			downwindSpeedCap = Mathf.Max(1f, downwindSpeedCap);
			pulseAmount = Mathf.Clamp(pulseAmount, 0f, 0.45f);
			minimumEdgeForce = Mathf.Clamp(minimumEdgeForce, 0f, 0.45f);
			if (cueRenderers == null)
			{
				cueRenderers = Array.Empty<Renderer>();
			}
			ResolveReferences();
		}

		private void FixedUpdate()
		{
			if (ShouldApplyPhysics(modifierSelected, HasServerPhysicsAuthority(), IsStageActive()) && !(fanVolume == null) && fanVolume.enabled && base.gameObject.activeInHierarchy)
			{
				simulationTick++;
				ApplyWindServer();
			}
		}

		private void Update()
		{
			if (subscribedCoordinator == null && IndoorRunRecipeCoordinator.Instance != null)
			{
				BindRecipeCoordinator();
				RefreshFromRecipe();
			}
			BindStageDirector();
			SetTelegraphVisible(modifierSelected && IsStageActive());
		}

		public void Configure(int configuredStageIndex, BoxCollider configuredVolume, Transform configuredDirectionCue, Renderer[] configuredCueRenderers, float configuredAcceleration = 2.2f, float configuredSpeedCap = 7.5f)
		{
			stageIndex = Mathf.Max(0, configuredStageIndex);
			fanVolume = ((configuredVolume != null) ? configuredVolume : GetComponent<BoxCollider>());
			if (fanVolume != null)
			{
				fanVolume.isTrigger = true;
			}
			if (directionCue != configuredDirectionCue)
			{
				cuePoseCaptured = false;
			}
			directionCue = configuredDirectionCue;
			cueRenderers = configuredCueRenderers ?? Array.Empty<Renderer>();
			CaptureCuePose();
			acceleration = Mathf.Max(0.1f, configuredAcceleration);
			downwindSpeedCap = Mathf.Max(1f, configuredSpeedCap);
			RefreshFromRecipe();
		}

		public void Configure(int configuredStageIndex, IndoorStageSection configuredStageSection, BoxCollider configuredVolume, Transform configuredDirectionCue, Renderer[] configuredCueRenderers, float configuredAcceleration = 2.2f, float configuredSpeedCap = 7.5f)
		{
			stageSection = configuredStageSection;
			Configure(configuredStageIndex, configuredVolume, configuredDirectionCue, configuredCueRenderers, configuredAcceleration, configuredSpeedCap);
		}

		public static float ComputeSafeAcceleration(float requestedAcceleration, float maximumAcceleration, float currentDownwindSpeed, float speedCap, float fixedDeltaTime)
		{
			if (!IsFinite(requestedAcceleration) || !IsFinite(maximumAcceleration) || !IsFinite(currentDownwindSpeed) || !IsFinite(speedCap) || !IsFinite(fixedDeltaTime) || fixedDeltaTime <= 0f || speedCap <= 0f)
			{
				return 0f;
			}
			float value = Mathf.Clamp(requestedAcceleration, 0f, Mathf.Max(0f, maximumAcceleration));
			float num = speedCap - currentDownwindSpeed;
			return Mathf.Clamp(value, 0f, Mathf.Max(0f, num / fixedDeltaTime));
		}

		public static float ComputeEdgeFade(Vector3 normalizedLocalPosition, float minimumForce)
		{
			float num = 1f - Mathf.Clamp01(Mathf.Max(Mathf.Abs(normalizedLocalPosition.x), Mathf.Max(Mathf.Abs(normalizedLocalPosition.y), Mathf.Abs(normalizedLocalPosition.z))));
			float t = num * num * (3f - 2f * num);
			return Mathf.Lerp(Mathf.Clamp01(minimumForce), 1f, t);
		}

		private void ApplyWindServer()
		{
			Vector3 halfExtents = Vector3.Scale(fanVolume.size * 0.5f, Abs(fanVolume.transform.lossyScale));
			int num = Physics.OverlapBoxNonAlloc(fanVolume.transform.TransformPoint(fanVolume.center), halfExtents, overlaps, fanVolume.transform.rotation, affectedLayers, QueryTriggerInteraction.Ignore);
			affectedBodies.Clear();
			float f = (float)(appliedSeed & 0x3FF) * 0.017f + (float)simulationTick * 0.09f;
			float num2 = 1f - pulseAmount + (Mathf.Sin(f) * 0.5f + 0.5f) * pulseAmount;
			for (int i = 0; i < num; i++)
			{
				Collider collider = overlaps[i];
				Rigidbody rigidbody = ((collider != null) ? collider.attachedRigidbody : null);
				if (rigidbody == null || !affectedBodies.Add(rigidbody.GetInstanceID()))
				{
					continue;
				}
				Vector3 vector = fanVolume.transform.InverseTransformPoint(rigidbody.worldCenterOfMass) - fanVolume.center;
				float num3 = ComputeEdgeFade(new Vector3(SafeNormalize(vector.x, fanVolume.size.x * 0.5f), SafeNormalize(vector.y, fanVolume.size.y * 0.5f), SafeNormalize(vector.z, fanVolume.size.z * 0.5f)), minimumEdgeForce);
				PhysicsPlayerController component = rigidbody.GetComponent<PhysicsPlayerController>();
				if (component != null)
				{
					if (IsEligiblePlayer(component))
					{
						float currentDownwindSpeed = Vector3.Dot(component.ServerObservedVelocity, windDirection);
						float num4 = ComputeSafeAcceleration(acceleration * num2 * num3, maximumAcceleration, currentDownwindSpeed, downwindSpeedCap, Time.fixedDeltaTime);
						if (num4 > 0f)
						{
							component.ServerCommandForce(windDirection * (num4 * rigidbody.mass));
						}
					}
				}
				else if (!rigidbody.isKinematic && !(rigidbody.GetComponent<GrabbableBody>() == null))
				{
					float currentDownwindSpeed2 = Vector3.Dot(rigidbody.linearVelocity, windDirection);
					float num5 = ComputeSafeAcceleration(acceleration * num2 * num3, maximumAcceleration, currentDownwindSpeed2, downwindSpeedCap, Time.fixedDeltaTime);
					if (num5 > 0f)
					{
						rigidbody.AddForce(windDirection * num5, ForceMode.Acceleration);
					}
				}
			}
		}

		private static bool IsEligiblePlayer(PhysicsPlayerController player)
		{
			if (player.IsSpawned && player.Body != null && !player.IsBodyHeldKinematic && !player.IsCollapsed && !player.IsExternallyDriven && !LadderItem.IsPlayerClimbingServer(player))
			{
				return !IndoorStageRope.IsPlayerClimbingServer(player);
			}
			return false;
		}

		private void HandleRecipeChanged(IndoorRunRecipe _)
		{
			RefreshFromRecipe();
		}

		private void HandleStageChanged()
		{
			SetTelegraphVisible(modifierSelected && IsStageActive());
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
			BindRecipeCoordinator();
			if (subscribedCoordinator == null || !subscribedCoordinator.TryGetStageRecipe(stageIndex, out var recipe))
			{
				ApplyRecipeState(selected: false, Vector3.right, 0);
				return;
			}
			bool flag = recipe.HasModifier(IndoorStageModifierKind.FanFromWest);
			bool flag2 = recipe.HasModifier(IndoorStageModifierKind.FanFromEast);
			if (flag == flag2)
			{
				ApplyRecipeState(selected: false, Vector3.right, recipe.ContentSeed);
			}
			else
			{
				ApplyRecipeState(selected: true, flag ? Vector3.right : Vector3.left, recipe.ContentSeed);
			}
		}

		private void ApplyRecipeState(bool selected, Vector3 direction, int seed)
		{
			modifierSelected = selected;
			windDirection = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
			if (windDirection.sqrMagnitude < 0.9f)
			{
				windDirection = Vector3.right;
			}
			appliedSeed = seed;
			simulationTick = 0L;
			if (directionCue != null)
			{
				CaptureCuePose();
				Vector3 obj = ((fanVolume != null) ? fanVolume.transform.TransformPoint(fanVolume.center) : authoredCuePosition);
				float num = ((fanVolume != null) ? fanVolume.bounds.extents.x : 0f);
				float x = obj.x - windDirection.x * num;
				directionCue.position = new Vector3(x, authoredCuePosition.y, authoredCuePosition.z);
				directionCue.rotation = Quaternion.LookRotation(windDirection, Vector3.up);
			}
			SetTelegraphVisible(selected && IsStageActive());
		}

		private void SetTelegraphVisible(bool visible)
		{
			for (int i = 0; i < cueRenderers.Length; i++)
			{
				if (cueRenderers[i] != null)
				{
					cueRenderers[i].enabled = visible;
				}
			}
		}

		private void ResolveReferences()
		{
			if (fanVolume == null)
			{
				fanVolume = GetComponent<BoxCollider>();
			}
			if (fanVolume != null)
			{
				fanVolume.isTrigger = true;
			}
			CaptureCuePose();
		}

		private void CaptureCuePose()
		{
			if (!cuePoseCaptured && !(directionCue == null))
			{
				authoredCuePosition = directionCue.position;
				cuePoseCaptured = true;
			}
		}

		private bool IsStageActive()
		{
			BindStageDirector();
			if (subscribedDirector != null && subscribedDirector.IsStageCurrent(stageIndex))
			{
				if (!(stageSection == null))
				{
					return stageSection.RuntimeState == IndoorStageSectionState.Active;
				}
				return true;
			}
			return false;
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

		private static float SafeNormalize(float value, float halfExtent)
		{
			if (!(Mathf.Abs(halfExtent) > 0.0001f))
			{
				return 0f;
			}
			return value / halfExtent;
		}

		private static Vector3 Abs(Vector3 value)
		{
			return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}
	}
}
