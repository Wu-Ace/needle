using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-1100)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class ExactWeightScaleObjective : NetworkBehaviour, IIndoorStageObjective
	{
		private const int MaximumOverlapColliders = 128;

		private const int MaximumProbeHits = 24;

		private const int ProbeGridSize = 3;

		[Header("Stage recipe")]
		[SerializeField]
		private IndoorStageDirector director;

		[SerializeField]
		[Min(0f)]
		private int stageIndex;

		[SerializeField]
		private IndoorStageSection stageSection;

		[Header("Scale geometry")]
		[SerializeField]
		private Collider plateSurfaceCollider;

		[SerializeField]
		private BoxCollider weighingVolume;

		[SerializeField]
		private Renderer[] scaleRenderers = Array.Empty<Renderer>();

		[SerializeField]
		private Collider[] scaleColliders = Array.Empty<Collider>();

		[SerializeField]
		private TextMesh targetText;

		[SerializeField]
		private TextMesh currentText;

		[SerializeField]
		private PuzzleWeight[] eligibleWeights = Array.Empty<PuzzleWeight>();

		[Header("Support solve")]
		[SerializeField]
		private LayerMask weightLayers = -1;

		[SerializeField]
		[Min(0.01f)]
		private float supportProbeDistance = 0.24f;

		[SerializeField]
		[Min(0f)]
		private float probeOriginLift = 0.035f;

		[SerializeField]
		[Range(0.2f, 0.95f)]
		private float footprintInset = 0.7f;

		[SerializeField]
		[Min(0f)]
		private float verticalOrderingEpsilon = 0.01f;

		[Header("Completion")]
		[SerializeField]
		[Min(0.1f)]
		private float settledHoldSeconds = 1.25f;

		[SerializeField]
		[Min(0.01f)]
		private float maximumSettledLinearSpeed = 0.12f;

		[SerializeField]
		[Min(0.01f)]
		private float maximumSettledAngularSpeed = 0.35f;

		[SerializeField]
		private Color readyColor = new Color(0.8f, 0.16f, 0.11f, 1f);

		[SerializeField]
		private Color completedColor = new Color(0.16f, 0.88f, 0.28f, 1f);

		private readonly Collider[] overlapResults = new Collider[128];

		private readonly RaycastHit[] probeResults = new RaycastHit[24];

		private readonly HashSet<PuzzleWeight> candidateSet = new HashSet<PuzzleWeight>();

		private readonly Dictionary<PuzzleWeight, bool> rootedCache = new Dictionary<PuzzleWeight, bool>();

		private readonly HashSet<PuzzleWeight> recursionGuard = new HashSet<PuzzleWeight>();

		private readonly NetworkVariable<int> replicatedTargetTenths = new NetworkVariable<int>(0);

		private readonly NetworkVariable<int> replicatedCurrentTenths = new NetworkVariable<int>(0);

		private readonly NetworkVariable<bool> replicatedSatisfied = new NetworkVariable<bool>(value: false);

		private MaterialPropertyBlock propertyBlock;

		private bool[] authoredRendererEnabled = Array.Empty<bool>();

		private bool[] authoredColliderEnabled = Array.Empty<bool>();

		private bool selectedForRecipe;

		private uint selectedPropMask;

		private int localTargetTenths;

		private int localCurrentTenths;

		private bool localSatisfied;

		private float stableSeconds;

		private bool advanceRequested;

		public int StageIndex => stageIndex;

		public IndoorStageObjectiveKind ObjectiveKind => IndoorStageObjectiveKind.ExactWeightScale;

		public bool IsActiveForRecipe => selectedForRecipe;

		public bool IsSatisfied
		{
			get
			{
				if (!base.IsSpawned)
				{
					return localSatisfied;
				}
				return replicatedSatisfied.Value;
			}
		}

		public int TargetTenths
		{
			get
			{
				if (!base.IsSpawned)
				{
					return localTargetTenths;
				}
				return replicatedTargetTenths.Value;
			}
		}

		public int CurrentTenths
		{
			get
			{
				if (!base.IsSpawned)
				{
					return localCurrentTenths;
				}
				return replicatedCurrentTenths.Value;
			}
		}

		public float StableProgress => Mathf.Clamp01(stableSeconds / Mathf.Max(0.01f, settledHoldSeconds));

		private void Reset()
		{
			director = UnityEngine.Object.FindFirstObjectByType<IndoorStageDirector>();
			stageSection = GetComponentInParent<IndoorStageSection>();
			plateSurfaceCollider = GetComponent<Collider>();
			weighingVolume = GetComponentInChildren<BoxCollider>(includeInactive: true);
			scaleRenderers = GetComponentsInChildren<Renderer>(includeInactive: true);
			scaleColliders = GetComponentsInChildren<Collider>(includeInactive: true);
		}

		private void Awake()
		{
			NormalizeConfiguration();
			CaptureAuthoredPresentation();
			propertyBlock = new MaterialPropertyBlock();
		}

		private void OnValidate()
		{
			stageIndex = Mathf.Max(0, stageIndex);
			supportProbeDistance = Mathf.Max(0.01f, supportProbeDistance);
			probeOriginLift = Mathf.Max(0f, probeOriginLift);
			footprintInset = Mathf.Clamp(footprintInset, 0.2f, 0.95f);
			verticalOrderingEpsilon = Mathf.Max(0f, verticalOrderingEpsilon);
			settledHoldSeconds = Mathf.Max(0.1f, settledHoldSeconds);
			maximumSettledLinearSpeed = Mathf.Max(0.01f, maximumSettledLinearSpeed);
			maximumSettledAngularSpeed = Mathf.Max(0.01f, maximumSettledAngularSpeed);
			NormalizeConfiguration();
			CaptureAuthoredPresentation();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<int> networkVariable = replicatedTargetTenths;
			networkVariable.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleIntegerStateChanged));
			NetworkVariable<int> networkVariable2 = replicatedCurrentTenths;
			networkVariable2.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleIntegerStateChanged));
			NetworkVariable<bool> networkVariable3 = replicatedSatisfied;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleSatisfiedChanged));
			if (base.IsServer)
			{
				replicatedTargetTenths.Value = Mathf.Max(0, localTargetTenths);
				replicatedCurrentTenths.Value = Mathf.Max(0, localCurrentTenths);
				replicatedSatisfied.Value = localSatisfied;
			}
			ApplyPresentation();
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<int> networkVariable = replicatedTargetTenths;
			networkVariable.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleIntegerStateChanged));
			NetworkVariable<int> networkVariable2 = replicatedCurrentTenths;
			networkVariable2.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleIntegerStateChanged));
			NetworkVariable<bool> networkVariable3 = replicatedSatisfied;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleSatisfiedChanged));
			base.OnNetworkDespawn();
		}

		private void FixedUpdate()
		{
			if (!selectedForRecipe || IsSatisfied || director == null || !director.IsStageCurrent(stageIndex) || !HasServerAuthority())
			{
				return;
			}
			int num = EvaluateSupportedWeightNow(out var allCountedBodiesSettled);
			SetCurrentTenths(num);
			bool flag = num == TargetTenths && TargetTenths > 0;
			stableSeconds = ((flag & allCountedBodiesSettled) ? (stableSeconds + Time.fixedDeltaTime) : 0f);
			if (!(stableSeconds + 0.0001f < settledHoldSeconds))
			{
				SetSatisfied(value: true);
				ApplyPresentation();
				if (!advanceRequested)
				{
					advanceRequested = true;
					director.TryAdvanceStageServer(stageIndex, requireObjectives: true);
				}
			}
		}

		public void Configure(IndoorStageDirector configuredDirector, int configuredStageIndex, Collider configuredPlateSurface, BoxCollider configuredWeighingVolume, TextMesh configuredTargetText, TextMesh configuredCurrentText, Renderer[] configuredRenderers, Collider[] configuredColliders, float configuredSettledHoldSeconds = 1.25f, PuzzleWeight[] configuredEligibleWeights = null)
		{
			director = configuredDirector;
			stageIndex = Mathf.Max(0, configuredStageIndex);
			plateSurfaceCollider = configuredPlateSurface;
			weighingVolume = configuredWeighingVolume;
			targetText = configuredTargetText;
			currentText = configuredCurrentText;
			scaleRenderers = configuredRenderers ?? Array.Empty<Renderer>();
			scaleColliders = configuredColliders ?? Array.Empty<Collider>();
			eligibleWeights = configuredEligibleWeights ?? Array.Empty<PuzzleWeight>();
			settledHoldSeconds = Mathf.Max(0.1f, configuredSettledHoldSeconds);
			NormalizeConfiguration();
			authoredRendererEnabled = Array.Empty<bool>();
			authoredColliderEnabled = Array.Empty<bool>();
			CaptureAuthoredPresentation();
		}

		public void ApplyRecipe(IndoorStageRecipe recipe)
		{
			if (recipe.StageIndex == stageIndex)
			{
				selectedForRecipe = recipe.ObjectiveKind == IndoorStageObjectiveKind.ExactWeightScale;
				selectedPropMask = (selectedForRecipe ? recipe.SelectedPropMask : 0u);
				localTargetTenths = (selectedForRecipe ? Mathf.Max(1, recipe.ScaleTargetTenths) : 0);
				if (base.IsSpawned && base.IsServer)
				{
					replicatedTargetTenths.Value = localTargetTenths;
				}
				ApplyPresentation();
			}
		}

		public void ResetObjectiveServer()
		{
			if (!base.IsSpawned || base.IsServer)
			{
				stableSeconds = 0f;
				advanceRequested = false;
				SetCurrentTenths(0);
				SetSatisfied(value: false);
				ApplyPresentation();
			}
		}

		public int EvaluateSupportedWeightNow(out bool allCountedBodiesSettled)
		{
			candidateSet.Clear();
			rootedCache.Clear();
			recursionGuard.Clear();
			allCountedBodiesSettled = true;
			if (!selectedForRecipe || plateSurfaceCollider == null || weighingVolume == null || !plateSurfaceCollider.enabled || !weighingVolume.enabled)
			{
				return 0;
			}
			Vector3 center = weighingVolume.transform.TransformPoint(weighingVolume.center);
			Vector3 lossyScale = weighingVolume.transform.lossyScale;
			Vector3 halfExtents = Vector3.Scale(weighingVolume.size * 0.5f, new Vector3(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
			int num = Physics.OverlapBoxNonAlloc(center, halfExtents, overlapResults, weighingVolume.transform.rotation, weightLayers, QueryTriggerInteraction.Collide);
			for (int i = 0; i < num; i++)
			{
				PuzzleWeight puzzleWeight = ResolvePuzzleWeight(overlapResults[i]);
				if (IsRecipeEligibleWeight(puzzleWeight) && puzzleWeight.enabled && puzzleWeight.gameObject.activeInHierarchy && !puzzleWeight.IsHeld)
				{
					candidateSet.Add(puzzleWeight);
				}
			}
			int num2 = 0;
			foreach (PuzzleWeight item in candidateSet)
			{
				if (HasSupportPathToPlate(item))
				{
					num2 += item.WeightTenths;
					Rigidbody body = item.Body;
					if (body != null && !body.isKinematic && (body.linearVelocity.sqrMagnitude > maximumSettledLinearSpeed * maximumSettledLinearSpeed || body.angularVelocity.sqrMagnitude > maximumSettledAngularSpeed * maximumSettledAngularSpeed))
					{
						allCountedBodiesSettled = false;
					}
				}
			}
			return Mathf.Max(0, num2);
		}

		public static string FormatTenths(int tenths)
		{
			int num = Mathf.Max(0, tenths);
			return $"{num / 10}.{num % 10}";
		}

		private bool HasSupportPathToPlate(PuzzleWeight weight)
		{
			if (weight == null || weight.IsHeld || !candidateSet.Contains(weight))
			{
				return false;
			}
			if (rootedCache.TryGetValue(weight, out var value))
			{
				return value;
			}
			if (!recursionGuard.Add(weight))
			{
				return false;
			}
			bool flag = false;
			Collider footprintCollider = weight.FootprintCollider;
			if (footprintCollider != null && footprintCollider.enabled)
			{
				Bounds bounds = footprintCollider.bounds;
				int num = 2;
				float num2 = bounds.extents.x * footprintInset;
				float num3 = bounds.extents.z * footprintInset;
				for (int i = 0; i < 3; i++)
				{
					if (flag)
					{
						break;
					}
					float z = bounds.center.z + Mathf.Lerp(0f - num3, num3, (float)i / (float)num);
					for (int j = 0; j < 3; j++)
					{
						if (flag)
						{
							break;
						}
						float x = bounds.center.x + Mathf.Lerp(0f - num2, num2, (float)j / (float)num);
						flag = ProbeForRootedSupport(weight, new Vector3(x, bounds.min.y + probeOriginLift, z));
					}
				}
			}
			recursionGuard.Remove(weight);
			rootedCache[weight] = flag;
			return flag;
		}

		private bool ProbeForRootedSupport(PuzzleWeight payload, Vector3 origin)
		{
			int num = Physics.RaycastNonAlloc(origin, Vector3.down, probeResults, supportProbeDistance + probeOriginLift, weightLayers, QueryTriggerInteraction.Ignore);
			float y = payload.FootprintCollider.bounds.center.y;
			float num2 = float.PositiveInfinity;
			Collider collider = null;
			for (int i = 0; i < num; i++)
			{
				Collider collider2 = probeResults[i].collider;
				if (!(collider2 == null) && !(collider2 == payload.FootprintCollider) && !collider2.transform.IsChildOf(payload.transform) && !(probeResults[i].distance >= num2))
				{
					num2 = probeResults[i].distance;
					collider = collider2;
				}
			}
			if (collider == null)
			{
				return false;
			}
			if (collider == plateSurfaceCollider)
			{
				return true;
			}
			PuzzleWeight puzzleWeight = ResolvePuzzleWeight(collider);
			if (puzzleWeight != null && puzzleWeight != payload && candidateSet.Contains(puzzleWeight) && !puzzleWeight.IsHeld && puzzleWeight.FootprintCollider.bounds.center.y + verticalOrderingEpsilon < y)
			{
				return HasSupportPathToPlate(puzzleWeight);
			}
			return false;
		}

		private void ApplyPresentation()
		{
			bool flag = selectedForRecipe;
			bool flag2 = ((stageSection != null) ? (stageSection.RuntimeState != IndoorStageSectionState.Future) : (director != null && director.IsStageCurrent(stageIndex)));
			for (int i = 0; i < scaleRenderers.Length; i++)
			{
				if (scaleRenderers[i] != null)
				{
					bool flag3 = i < authoredRendererEnabled.Length && authoredRendererEnabled[i];
					scaleRenderers[i].enabled = flag & flag3;
				}
			}
			for (int j = 0; j < scaleColliders.Length; j++)
			{
				if (scaleColliders[j] != null)
				{
					bool flag4 = j < authoredColliderEnabled.Length && authoredColliderEnabled[j];
					scaleColliders[j].enabled = flag & flag2 & flag4;
				}
			}
			if (targetText != null)
			{
				targetText.text = (flag ? ("TARGET  " + FormatTenths(TargetTenths)) : string.Empty);
			}
			if (currentText != null)
			{
				currentText.text = (flag ? ("CURRENT  " + FormatTenths(CurrentTenths)) : string.Empty);
			}
			for (int k = 0; k < eligibleWeights.Length; k++)
			{
				bool flag5 = k < 32 && (selectedPropMask & (uint)(1 << k)) != 0;
				eligibleWeights[k]?.SetLabelVisible(flag & flag5);
			}
			Color value = (IsSatisfied ? completedColor : readyColor);
			if (propertyBlock == null)
			{
				propertyBlock = new MaterialPropertyBlock();
			}
			for (int l = 0; l < scaleRenderers.Length; l++)
			{
				Renderer renderer = scaleRenderers[l];
				if (!(renderer == null))
				{
					renderer.GetPropertyBlock(propertyBlock);
					propertyBlock.SetColor("_BaseColor", value);
					propertyBlock.SetColor("_Color", value);
					renderer.SetPropertyBlock(propertyBlock);
				}
			}
		}

		private void SetCurrentTenths(int value)
		{
			localCurrentTenths = Mathf.Max(0, value);
			if (base.IsSpawned && base.IsServer && replicatedCurrentTenths.Value != localCurrentTenths)
			{
				replicatedCurrentTenths.Value = localCurrentTenths;
			}
			ApplyText();
		}

		private void SetSatisfied(bool value)
		{
			localSatisfied = value;
			if (base.IsSpawned && base.IsServer && replicatedSatisfied.Value != value)
			{
				replicatedSatisfied.Value = value;
			}
		}

		private void ApplyText()
		{
			if (targetText != null)
			{
				targetText.text = (selectedForRecipe ? ("TARGET  " + FormatTenths(TargetTenths)) : string.Empty);
			}
			if (currentText != null)
			{
				currentText.text = (selectedForRecipe ? ("CURRENT  " + FormatTenths(CurrentTenths)) : string.Empty);
			}
		}

		private void HandleIntegerStateChanged(int _, int __)
		{
			ApplyText();
		}

		private void HandleSatisfiedChanged(bool _, bool __)
		{
			ApplyPresentation();
		}

		private bool HasServerAuthority()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!base.IsSpawned)
			{
				if (singleton != null && singleton.IsListening)
				{
					return singleton.IsServer;
				}
				return false;
			}
			return base.IsServer;
		}

		private void NormalizeConfiguration()
		{
			if (scaleRenderers == null)
			{
				scaleRenderers = Array.Empty<Renderer>();
			}
			if (scaleColliders == null)
			{
				scaleColliders = Array.Empty<Collider>();
			}
			if (eligibleWeights == null)
			{
				eligibleWeights = Array.Empty<PuzzleWeight>();
			}
			if (director == null)
			{
				director = UnityEngine.Object.FindFirstObjectByType<IndoorStageDirector>();
			}
			if (stageSection == null)
			{
				stageSection = GetComponentInParent<IndoorStageSection>();
			}
		}

		private void CaptureAuthoredPresentation()
		{
			if (authoredRendererEnabled.Length != scaleRenderers.Length)
			{
				authoredRendererEnabled = new bool[scaleRenderers.Length];
				for (int i = 0; i < scaleRenderers.Length; i++)
				{
					authoredRendererEnabled[i] = scaleRenderers[i] != null && scaleRenderers[i].enabled;
				}
			}
			if (authoredColliderEnabled.Length != scaleColliders.Length)
			{
				authoredColliderEnabled = new bool[scaleColliders.Length];
				for (int j = 0; j < scaleColliders.Length; j++)
				{
					authoredColliderEnabled[j] = scaleColliders[j] != null && scaleColliders[j].enabled;
				}
			}
		}

		private static PuzzleWeight ResolvePuzzleWeight(Collider candidate)
		{
			if (candidate == null)
			{
				return null;
			}
			if (candidate.attachedRigidbody != null && candidate.attachedRigidbody.TryGetComponent<PuzzleWeight>(out var component))
			{
				return component;
			}
			return candidate.GetComponentInParent<PuzzleWeight>();
		}

		private bool IsRecipeEligibleWeight(PuzzleWeight weight)
		{
			if (weight == null)
			{
				return false;
			}
			for (int i = 0; i < eligibleWeights.Length && i < 32; i++)
			{
				if (eligibleWeights[i] == weight)
				{
					return (selectedPropMask & (uint)(1 << i)) != 0;
				}
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (replicatedTargetTenths == null)
			{
				throw new Exception("ExactWeightScaleObjective.replicatedTargetTenths cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedTargetTenths.Initialize(this);
			__nameNetworkVariable(replicatedTargetTenths, "replicatedTargetTenths");
			NetworkVariableFields.Add(replicatedTargetTenths);
			if (replicatedCurrentTenths == null)
			{
				throw new Exception("ExactWeightScaleObjective.replicatedCurrentTenths cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedCurrentTenths.Initialize(this);
			__nameNetworkVariable(replicatedCurrentTenths, "replicatedCurrentTenths");
			NetworkVariableFields.Add(replicatedCurrentTenths);
			if (replicatedSatisfied == null)
			{
				throw new Exception("ExactWeightScaleObjective.replicatedSatisfied cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedSatisfied.Initialize(this);
			__nameNetworkVariable(replicatedSatisfied, "replicatedSatisfied");
			NetworkVariableFields.Add(replicatedSatisfied);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "ExactWeightScaleObjective";
		}
	}
}
