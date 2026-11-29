using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Rigidbody), typeof(Collider), typeof(GrabbableBody))]
	public sealed class StackLoadTransfer : MonoBehaviour
	{
		private const int MaximumProbeGridSize = 5;

		private const int MaximumProbeHits = 24;

		[Header("References")]
		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private Collider footprintCollider;

		[SerializeField]
		private GrabbableBody grabbable;

		[SerializeField]
		private NetworkObject networkObject;

		[Header("Support detection")]
		[SerializeField]
		private LayerMask supportLayers = -1;

		[SerializeField]
		[Range(2f, 5f)]
		private int probeGridSize = 3;

		[SerializeField]
		[Min(0.005f)]
		private float probeDistance = 0.16f;

		[SerializeField]
		[Range(0.2f, 0.95f)]
		private float footprintInset = 0.76f;

		[SerializeField]
		[Min(0f)]
		private float probeOriginLift = 0.035f;

		[SerializeField]
		[Range(0f, 1f)]
		private float minimumSupportNormalDot = 0.62f;

		[SerializeField]
		[Min(0f)]
		private float verticalOrderingEpsilon = 0.015f;

		[Header("Load response")]
		[Tooltip("Fraction of mass above that becomes temporary carry resistance on a support.")]
		[SerializeField]
		[Range(0f, 2f)]
		private float loadTransferFraction = 1f;

		[Tooltip("Caps total effective carry mass relative to the party-scaled base mass.")]
		[SerializeField]
		[Min(1f)]
		private float maximumEffectiveMassMultiplier = 12f;

		[Tooltip("A short ramp avoids a solver shock when a heavy object first settles. Load removal is immediate.")]
		[SerializeField]
		[Min(0f)]
		private float loadRiseSharpness = 18f;

		[Header("Player footing isolation")]
		[Tooltip("Only near-horizontal player contacts are isolated; side impacts can still push the object.")]
		[SerializeField]
		[Range(0f, 1f)]
		private float minimumWalkableNormalDot = 0.7f;

		[SerializeField]
		[Min(0f)]
		private float playerSurfaceStaticFriction;

		[SerializeField]
		[Min(0f)]
		private float playerSurfaceDynamicFriction;

		[Header("Prop stack traction")]
		[Tooltip("Extra static friction used only between two stackable prop footprints on a support-like contact.")]
		[SerializeField]
		[Min(0f)]
		private float stackSurfaceStaticFriction = 1.35f;

		[Tooltip("Extra dynamic friction used only after two stacked props have begun sliding.")]
		[SerializeField]
		[Min(0f)]
		private float stackSurfaceDynamicFriction = 1.05f;

		private readonly RaycastHit[] probeHits = new RaycastHit[24];

		private readonly Dictionary<StackLoadTransfer, int> supportSampleCounts = new Dictionary<StackLoadTransfer, int>(4);

		private readonly List<Collider> registeredSurfaces = new List<Collider>(16);

		private bool simulationAuthority = true;

		private float appliedSupportedMass;

		private bool hasSleepingSupportCache;

		public Rigidbody Body
		{
			get
			{
				EnsureReferences();
				return body;
			}
		}

		public GrabbableBody Grabbable
		{
			get
			{
				EnsureReferences();
				return grabbable;
			}
		}

		public float BaseMass => Grabbable.BaseMass;

		public float AppliedSupportedMass => appliedSupportedMass;

		public float EffectiveCarryMass => Grabbable.EffectiveCarryMass;

		public bool SimulationAuthority => simulationAuthority;

		public int RegisteredContactSurfaceCount => registeredSurfaces.Count;

		internal float VerticalSortPosition => Body.worldCenterOfMass.y;

		internal bool CanSimulate
		{
			get
			{
				if (simulationAuthority && HasNetworkSimulationAuthority && base.isActiveAndEnabled && body != null && grabbable != null && footprintCollider != null)
				{
					return !body.isKinematic;
				}
				return false;
			}
		}

		private bool HasNetworkSimulationAuthority
		{
			get
			{
				if (!(networkObject == null) && !(networkObject.NetworkManager == null) && networkObject.NetworkManager.IsListening)
				{
					return networkObject.NetworkManager.IsServer;
				}
				return true;
			}
		}

		private void Reset()
		{
			body = GetComponent<Rigidbody>();
			footprintCollider = GetComponent<Collider>();
			grabbable = GetComponent<GrabbableBody>();
			networkObject = GetComponent<NetworkObject>();
		}

		private void Awake()
		{
			EnsureReferences();
		}

		private void OnEnable()
		{
			EnsureReferences();
			StackLoadCoordinator.Register(this);
			RegisterContactSurface();
			if (grabbable != null)
			{
				grabbable.ResetPerformed -= HandleBodyReset;
				grabbable.ResetPerformed += HandleBodyReset;
			}
		}

		private void OnDisable()
		{
			StackLoadCoordinator.Unregister(this);
			UnregisterContactSurface();
			if (grabbable != null)
			{
				grabbable.ResetPerformed -= HandleBodyReset;
			}
			ClearAppliedLoad();
		}

		private void OnValidate()
		{
			probeGridSize = Mathf.Clamp(probeGridSize, 2, 5);
			probeDistance = Mathf.Max(0.005f, probeDistance);
			footprintInset = Mathf.Clamp(footprintInset, 0.2f, 0.95f);
			probeOriginLift = Mathf.Max(0f, probeOriginLift);
			minimumSupportNormalDot = Mathf.Clamp01(minimumSupportNormalDot);
			verticalOrderingEpsilon = Mathf.Max(0f, verticalOrderingEpsilon);
			loadTransferFraction = Mathf.Clamp(loadTransferFraction, 0f, 2f);
			maximumEffectiveMassMultiplier = Mathf.Max(1f, maximumEffectiveMassMultiplier);
			loadRiseSharpness = Mathf.Max(0f, loadRiseSharpness);
			stackSurfaceStaticFriction = Mathf.Max(0f, stackSurfaceStaticFriction);
			stackSurfaceDynamicFriction = Mathf.Max(0f, stackSurfaceDynamicFriction);
			minimumWalkableNormalDot = Mathf.Clamp01(minimumWalkableNormalDot);
			playerSurfaceStaticFriction = Mathf.Max(0f, playerSurfaceStaticFriction);
			playerSurfaceDynamicFriction = Mathf.Max(0f, playerSurfaceDynamicFriction);
			if (base.isActiveAndEnabled)
			{
				RegisterContactSurface();
			}
		}

		private void FixedUpdate()
		{
			StackLoadCoordinator.ResolveOncePerFixedStep();
		}

		public void SetSimulationAuthority(bool hasAuthority)
		{
			simulationAuthority = hasAuthority;
			if (!hasAuthority)
			{
				ClearAppliedLoad();
			}
		}

		public void ConfigureReferences(Rigidbody configuredBody, Collider configuredFootprint, GrabbableBody configuredGrabbable)
		{
			if (configuredBody != null)
			{
				body = configuredBody;
			}
			if (configuredFootprint != null)
			{
				footprintCollider = configuredFootprint;
			}
			if (configuredGrabbable != null)
			{
				grabbable = configuredGrabbable;
			}
			RegisterContactSurface();
		}

		public void RefreshContactSurfaces()
		{
			if (base.isActiveAndEnabled)
			{
				RegisterContactSurface();
			}
		}

		internal Dictionary<StackLoadTransfer, int> CollectDirectSupports()
		{
			if (!CanSimulate)
			{
				supportSampleCounts.Clear();
				hasSleepingSupportCache = false;
				return supportSampleCounts;
			}
			if (body.IsSleeping() && hasSleepingSupportCache && SleepingSupportCacheIsValid())
			{
				return supportSampleCounts;
			}
			supportSampleCounts.Clear();
			Bounds bounds = footprintCollider.bounds;
			Vector3 vector = ((Physics.gravity.sqrMagnitude > 0.0001f) ? Physics.gravity.normalized : Vector3.down);
			Vector3 supportUp = -vector;
			float num = bounds.extents.x * footprintInset;
			float num2 = bounds.extents.z * footprintInset;
			float y = bounds.min.y + probeOriginLift;
			int num3 = Mathf.Max(1, probeGridSize - 1);
			for (int i = 0; i < probeGridSize; i++)
			{
				float z = bounds.center.z + Mathf.Lerp(0f - num2, num2, (float)i / (float)num3);
				for (int j = 0; j < probeGridSize; j++)
				{
					float x = bounds.center.x + Mathf.Lerp(0f - num, num, (float)j / (float)num3);
					Vector3 origin = new Vector3(x, y, z);
					StackLoadTransfer stackLoadTransfer = FindNearestStackSupport(origin, vector, supportUp);
					if (!(stackLoadTransfer == null))
					{
						supportSampleCounts.TryGetValue(stackLoadTransfer, out var value);
						supportSampleCounts[stackLoadTransfer] = value + 1;
					}
				}
			}
			hasSleepingSupportCache = body.IsSleeping();
			return supportSampleCounts;
		}

		private bool SleepingSupportCacheIsValid()
		{
			foreach (KeyValuePair<StackLoadTransfer, int> supportSampleCount in supportSampleCounts)
			{
				StackLoadTransfer key = supportSampleCount.Key;
				if (key == null || !key.CanSimulate)
				{
					return false;
				}
			}
			return true;
		}

		internal void ApplyResolvedSupportedMass(float resolvedMass)
		{
			if (!CanSimulate)
			{
				ClearAppliedLoad();
				return;
			}
			float max = Mathf.Max(0.01f, grabbable.BaseMass) * (maximumEffectiveMassMultiplier - 1f);
			float num = Mathf.Clamp(Mathf.Max(0f, resolvedMass) * loadTransferFraction, 0f, max);
			if (num <= appliedSupportedMass || loadRiseSharpness <= 0f)
			{
				appliedSupportedMass = num;
			}
			else
			{
				float t = 1f - Mathf.Exp((0f - loadRiseSharpness) * Time.fixedDeltaTime);
				appliedSupportedMass = Mathf.Lerp(appliedSupportedMass, num, t);
			}
			grabbable.ApplySupportedMass(appliedSupportedMass);
		}

		private StackLoadTransfer FindNearestStackSupport(Vector3 origin, Vector3 gravityDirection, Vector3 supportUp)
		{
			int num = Physics.RaycastNonAlloc(origin, gravityDirection, probeHits, probeDistance + probeOriginLift, supportLayers, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			StackLoadTransfer result = null;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = probeHits[i];
				if (!(raycastHit.collider == null) && !(raycastHit.rigidbody == body) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(Vector3.Dot(raycastHit.normal, supportUp) < minimumSupportNormalDot) && !(raycastHit.distance >= num2))
				{
					Rigidbody rigidbody = raycastHit.rigidbody;
					StackLoadTransfer stackLoadTransfer = ((rigidbody != null) ? rigidbody.GetComponent<StackLoadTransfer>() : raycastHit.collider.GetComponentInParent<StackLoadTransfer>());
					if (!(stackLoadTransfer == null) && !(stackLoadTransfer == this) && stackLoadTransfer.CanSimulate && !(stackLoadTransfer.VerticalSortPosition + verticalOrderingEpsilon >= VerticalSortPosition))
					{
						num2 = raycastHit.distance;
						result = stackLoadTransfer;
					}
				}
			}
			return result;
		}

		private void RegisterContactSurface()
		{
			EnsureReferences();
			UnregisterContactSurface();
			if (body == null)
			{
				return;
			}
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				if (!(collider == null) && !collider.isTrigger)
				{
					Rigidbody rigidbody = collider.attachedRigidbody;
					if (rigidbody == null && !collider.enabled)
					{
						rigidbody = collider.GetComponentInParent<Rigidbody>(includeInactive: true);
					}
					if (!(rigidbody != body))
					{
						StackContactIsolation.RegisterSurface(collider, minimumWalkableNormalDot, playerSurfaceStaticFriction, playerSurfaceDynamicFriction);
						StackContactIsolation.RegisterStackSurface(collider, minimumSupportNormalDot, stackSurfaceStaticFriction, stackSurfaceDynamicFriction);
						registeredSurfaces.Add(collider);
					}
				}
			}
		}

		private void UnregisterContactSurface()
		{
			for (int i = 0; i < registeredSurfaces.Count; i++)
			{
				Collider collider = registeredSurfaces[i];
				if (!(collider == null))
				{
					StackContactIsolation.UnregisterSurface(collider);
					StackContactIsolation.UnregisterStackSurface(collider);
				}
			}
			registeredSurfaces.Clear();
		}

		private void HandleBodyReset()
		{
			appliedSupportedMass = 0f;
			hasSleepingSupportCache = false;
		}

		private void ClearAppliedLoad()
		{
			appliedSupportedMass = 0f;
			hasSleepingSupportCache = false;
			if (grabbable != null)
			{
				grabbable.ClearSupportedMass();
			}
		}

		private void EnsureReferences()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (footprintCollider == null)
			{
				footprintCollider = GetComponent<Collider>();
			}
			if (grabbable == null)
			{
				grabbable = GetComponent<GrabbableBody>();
			}
			if (networkObject == null)
			{
				networkObject = GetComponent<NetworkObject>();
			}
		}
	}
}
