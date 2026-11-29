using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Rigidbody), typeof(Collider), typeof(StackLoadTransfer))]
	public sealed class StructuralStabilityAssist : MonoBehaviour
	{
		private const int SampleGridSize = 3;

		private const int SampleCount = 9;

		private const int MaxHitsPerProbe = 16;

		[Header("References")]
		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private Collider footprintCollider;

		[Header("Support sampling")]
		[SerializeField]
		private LayerMask supportLayers = -1;

		[SerializeField]
		[Min(0.005f)]
		private float probeDistance = 0.12f;

		[SerializeField]
		[Range(0.2f, 0.95f)]
		private float footprintInset = 0.72f;

		[SerializeField]
		[Min(0f)]
		private float probeOriginLift = 0.03f;

		[SerializeField]
		[Range(0f, 1f)]
		private float minimumSupportNormalDot = 0.55f;

		[Header("Assist")]
		[SerializeField]
		[Range(0f, 1f)]
		private float assistThreshold = 0.62f;

		[SerializeField]
		[Min(0f)]
		private float horizontalDamping = 1.2f;

		[SerializeField]
		[Min(0f)]
		private float angularDamping = 1.8f;

		[SerializeField]
		[Min(0.01f)]
		private float settledLinearSpeed = 0.75f;

		[SerializeField]
		[Min(0.01f)]
		private float settledAngularSpeed = 1.5f;

		[Header("Stack load")]
		[Tooltip("Ensures cumulative supported-mass and player-footing isolation are active on this prop.")]
		[SerializeField]
		private bool enableStackLoadTransfer = true;

		[SerializeField]
		private StackLoadTransfer stackLoadTransfer;

		private readonly RaycastHit[] probeHits = new RaycastHit[16];

		private bool simulationAuthority = true;

		public float Stability01 { get; private set; }

		public bool SimulationAuthority => simulationAuthority;

		private void Reset()
		{
			body = GetComponent<Rigidbody>();
			footprintCollider = GetComponent<Collider>();
		}

		private void Awake()
		{
			EnsureReferences();
			EnsureStackLoadTransfer();
		}

		private void OnValidate()
		{
			probeDistance = Mathf.Max(0.005f, probeDistance);
			footprintInset = Mathf.Clamp(footprintInset, 0.2f, 0.95f);
			probeOriginLift = Mathf.Max(0f, probeOriginLift);
			minimumSupportNormalDot = Mathf.Clamp01(minimumSupportNormalDot);
			assistThreshold = Mathf.Clamp01(assistThreshold);
			horizontalDamping = Mathf.Max(0f, horizontalDamping);
			angularDamping = Mathf.Max(0f, angularDamping);
			settledLinearSpeed = Mathf.Max(0.01f, settledLinearSpeed);
			settledAngularSpeed = Mathf.Max(0.01f, settledAngularSpeed);
		}

		private void FixedUpdate()
		{
			if (!simulationAuthority || body == null || footprintCollider == null || body.isKinematic)
			{
				Stability01 = 0f;
				return;
			}
			Stability01 = MeasureStability();
			float num = Mathf.InverseLerp(assistThreshold, 1f, Stability01);
			if (!(num <= 0f))
			{
				Vector3 vector = Vector3.ProjectOnPlane(body.linearVelocity, Physics.gravity.normalized);
				float num2 = 1f - Mathf.Clamp01(vector.magnitude / settledLinearSpeed);
				float num3 = 1f - Mathf.Clamp01(body.angularVelocity.magnitude / settledAngularSpeed);
				if (num2 > 0f)
				{
					body.AddForce(-vector * horizontalDamping * num * num2, ForceMode.Acceleration);
				}
				if (num3 > 0f)
				{
					body.AddTorque(-body.angularVelocity * angularDamping * num * num3, ForceMode.Acceleration);
				}
			}
		}

		public void SetSimulationAuthority(bool hasAuthority)
		{
			simulationAuthority = hasAuthority;
			if (stackLoadTransfer != null)
			{
				stackLoadTransfer.SetSimulationAuthority(hasAuthority);
			}
			if (!hasAuthority)
			{
				Stability01 = 0f;
			}
		}

		private float MeasureStability()
		{
			Bounds bounds = footprintCollider.bounds;
			float y = bounds.min.y + probeOriginLift;
			float num = bounds.extents.x * footprintInset;
			float num2 = bounds.extents.z * footprintInset;
			float num3 = float.PositiveInfinity;
			float num4 = float.NegativeInfinity;
			float num5 = float.PositiveInfinity;
			float num6 = float.NegativeInfinity;
			int num7 = 0;
			for (int i = 0; i < 3; i++)
			{
				float z = bounds.center.z + Mathf.Lerp(0f - num2, num2, (float)i / 2f);
				for (int j = 0; j < 3; j++)
				{
					float x = bounds.center.x + Mathf.Lerp(0f - num, num, (float)j / 2f);
					Vector3 origin = new Vector3(x, y, z);
					if (TryFindExternalSupport(origin, out var nearestHit))
					{
						num7++;
						num3 = Mathf.Min(num3, nearestHit.point.x);
						num4 = Mathf.Max(num4, nearestHit.point.x);
						num5 = Mathf.Min(num5, nearestHit.point.z);
						num6 = Mathf.Max(num6, nearestHit.point.z);
					}
				}
			}
			if (num7 == 0)
			{
				return 0f;
			}
			float num8 = (float)num7 / 9f;
			Vector3 worldCenterOfMass = body.worldCenterOfMass;
			float a = AxisBalance(worldCenterOfMass.x, num3, num4, bounds.extents.x);
			float b = AxisBalance(worldCenterOfMass.z, num5, num6, bounds.extents.z);
			float num9 = Mathf.Min(a, b);
			float t = 1f - Mathf.Max(Mathf.Clamp01(body.linearVelocity.magnitude / settledLinearSpeed), Mathf.Clamp01(body.angularVelocity.magnitude / settledAngularSpeed));
			return Mathf.Clamp01(num8 * num9 * Mathf.Lerp(0.65f, 1f, t));
		}

		private bool TryFindExternalSupport(Vector3 origin, out RaycastHit nearestHit)
		{
			Vector3 vector = ((Physics.gravity.sqrMagnitude > 0.0001f) ? Physics.gravity.normalized : Vector3.down);
			int num = Physics.RaycastNonAlloc(origin, vector, probeHits, probeDistance + probeOriginLift, supportLayers, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			nearestHit = default;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = probeHits[i];
				if (!(raycastHit.collider == null) && !(raycastHit.rigidbody == body) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(Vector3.Dot(raycastHit.normal, -vector) < minimumSupportNormalDot) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					nearestHit = raycastHit;
				}
			}
			return num2 < float.PositiveInfinity;
		}

		private static float AxisBalance(float value, float minimum, float maximum, float fallbackExtent)
		{
			float num = maximum - minimum;
			if (num < 0.01f)
			{
				float num2 = Mathf.Max(0.04f, fallbackExtent * 0.15f);
				return 1f - Mathf.Clamp01(Mathf.Abs(value - minimum) / num2);
			}
			float num3 = num * 0.5f;
			float num4 = (minimum + maximum) * 0.5f;
			return 1f - Mathf.Clamp01(Mathf.Abs(value - num4) / num3);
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
		}

		private void EnsureStackLoadTransfer()
		{
			if (enableStackLoadTransfer)
			{
				if (stackLoadTransfer == null)
				{
					stackLoadTransfer = GetComponent<StackLoadTransfer>();
				}
				if (stackLoadTransfer == null && Application.isPlaying)
				{
					stackLoadTransfer = base.gameObject.AddComponent<StackLoadTransfer>();
				}
				if (stackLoadTransfer != null)
				{
					stackLoadTransfer.ConfigureReferences(body, footprintCollider, GetComponent<GrabbableBody>());
					stackLoadTransfer.SetSimulationAuthority(simulationAuthority);
				}
			}
		}
	}
}
