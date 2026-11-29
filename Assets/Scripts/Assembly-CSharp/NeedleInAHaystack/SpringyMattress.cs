using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Rigidbody), typeof(BoxCollider), typeof(GrabbableBody))]
	public sealed class SpringyMattress : MonoBehaviour
	{
		private const float DefaultBounceVelocity = 8.25f;

		private const float MinimumProductionBounceVelocity = 5.5f;

		private const float DefaultPerPlayerCooldown = 0.35f;

		private const float DefaultMinimumDownwardSpeed = 0.75f;

		private const float DefaultMinimumContactSpeed = 0.6f;

		private const float DefaultMinimumTopContactDot = 0.65f;

		private const float DefaultMinimumSurfaceUpDot = 0.25f;

		private const float DefaultTopFaceDepthTolerance = 0.12f;

		private const float DefaultMinimumPlayerCenterAboveTop = 0.02f;

		[Header("References")]
		[Tooltip("Authoritative dynamic body on the mattress root.")]
		[SerializeField]
		private Rigidbody body;

		[Tooltip("Rectangular spring surface. Mattresses select the live top; circular mats retain their broad face.")]
		[SerializeField]
		private BoxCollider surfaceCollider;

		[SerializeField]
		private GrabbableBody grabbable;

		[Tooltip("Restrict valid top contacts to an ellipse inscribed in the BoxCollider face. Used by the round trampoline mat.")]
		[SerializeField]
		private bool circularTopSurface;

		[Header("Bounce")]
		[Tooltip("Resulting world-up speed. This is intentionally above the player's 5.4 m/s normal jump.")]
		[SerializeField]
		[Min(5.5f)]
		private float bounceVelocity = 8.25f;

		[Tooltip("Prevents one player from being launched by duplicate or rapidly re-entering contacts.")]
		[SerializeField]
		[Min(0.05f)]
		private float perPlayerCooldown = 0.35f;

		[Header("Landing filter")]
		[Tooltip("The player must have at least this much world-down speed at impact. Resting players therefore do not chatter-bounce.")]
		[SerializeField]
		[Min(0.05f)]
		private float minimumDownwardSpeed = 0.75f;

		[Tooltip("Minimum speed closing into the mattress at the selected contact point.")]
		[SerializeField]
		[Min(0.05f)]
		private float minimumContactSpeed = 0.6f;

		[Tooltip("Required alignment between the contact normal and the mattress's authored top direction.")]
		[SerializeField]
		[Range(0f, 1f)]
		private float minimumTopContactDot = 0.65f;

		[Tooltip("Rejects the authored top when it is effectively vertical or upside down.")]
		[SerializeField]
		[Range(0f, 1f)]
		private float minimumSurfaceUpDot = 0.25f;

		[Tooltip("World-space depth below the BoxCollider's top plane still accepted as a top-face contact.")]
		[SerializeField]
		[Min(0.001f)]
		private float topFaceDepthTolerance = 0.12f;

		[Tooltip("Player center-of-mass clearance above the authored top plane.")]
		[SerializeField]
		[Min(0f)]
		private float minimumPlayerCenterAboveTop = 0.02f;

		private readonly Dictionary<ulong, double> nextBounceTimeByPlayer = new Dictionary<ulong, double>(4);

		public Rigidbody Body
		{
			get
			{
				ResolveReferences();
				return body;
			}
		}

		public BoxCollider SurfaceCollider
		{
			get
			{
				ResolveReferences();
				return surfaceCollider;
			}
		}

		public GrabbableBody Grabbable
		{
			get
			{
				ResolveReferences();
				return grabbable;
			}
		}

		public float BounceVelocity => bounceVelocity;

		public bool UsesCircularTopSurface => circularTopSurface;

		private void Reset()
		{
			ResolveReferences();
		}

		private void Awake()
		{
			ResolveReferences();
			SanitizeTuning();
		}

		private void OnValidate()
		{
			ResolveReferences();
			SanitizeTuning();
		}

		private void OnEnable()
		{
			ResolveReferences();
			SanitizeTuning();
			nextBounceTimeByPlayer.Clear();
		}

		private void OnDisable()
		{
			nextBounceTimeByPlayer.Clear();
		}

		public void ConfigureReferences(Rigidbody configuredBody, BoxCollider configuredSurfaceCollider, GrabbableBody configuredGrabbable)
		{
			if (configuredBody != null)
			{
				body = configuredBody;
			}
			if (configuredSurfaceCollider != null)
			{
				surfaceCollider = configuredSurfaceCollider;
			}
			if (configuredGrabbable != null)
			{
				grabbable = configuredGrabbable;
			}
		}

		public void ConfigureCircularTopSurface(bool enabled)
		{
			circularTopSurface = enabled;
		}

		public void ConfigureTuning(float configuredBounceVelocity, float configuredPerPlayerCooldown, float configuredMinimumDownwardSpeed, float configuredMinimumContactSpeed, float configuredMinimumTopContactDot = 0.65f, float configuredMinimumSurfaceUpDot = 0.25f, float configuredTopFaceDepthTolerance = 0.12f, float configuredMinimumPlayerCenterAboveTop = 0.02f)
		{
			bounceVelocity = configuredBounceVelocity;
			perPlayerCooldown = configuredPerPlayerCooldown;
			minimumDownwardSpeed = configuredMinimumDownwardSpeed;
			minimumContactSpeed = configuredMinimumContactSpeed;
			minimumTopContactDot = configuredMinimumTopContactDot;
			minimumSurfaceUpDot = configuredMinimumSurfaceUpDot;
			topFaceDepthTolerance = configuredTopFaceDepthTolerance;
			minimumPlayerCenterAboveTop = configuredMinimumPlayerCenterAboveTop;
			SanitizeTuning();
		}

		private void OnCollisionEnter(Collision collision)
		{
			TryBouncePlayer(collision, reportRejection: true);
		}

		private void OnCollisionStay(Collision collision)
		{
			TryBouncePlayer(collision, reportRejection: false);
		}

		private void TryBouncePlayer(Collision collision, bool reportRejection)
		{
			if (collision == null || body == null || surfaceCollider == null || grabbable == null || !surfaceCollider.enabled || collision.thisRigidbody != body || surfaceCollider.attachedRigidbody != body || grabbable.Body != body)
			{
				return;
			}
			PhysicsPlayerController physicsPlayerController = ((collision.rigidbody != null) ? collision.rigidbody.GetComponent<PhysicsPlayerController>() : null);
			if (physicsPlayerController == null)
			{
				physicsPlayerController = ((collision.collider != null) ? collision.collider.GetComponentInParent<PhysicsPlayerController>() : null);
			}
			if (physicsPlayerController == null || !physicsPlayerController.IsSpawned || !physicsPlayerController.IsOwner)
			{
				return;
			}
			Rigidbody rigidbody = physicsPlayerController.Body;
			if (rigidbody == null || rigidbody == body || rigidbody.isKinematic)
			{
				if (reportRejection)
				{
					RejectedForDiagnostics("player body missing, self, or kinematic");
				}
				return;
			}
			double timeAsDouble = Time.timeAsDouble;
			if (!IsFinite(timeAsDouble))
			{
				return;
			}
			ulong networkObjectId = physicsPlayerController.NetworkObjectId;
			if (nextBounceTimeByPlayer.TryGetValue(networkObjectId, out var value) && IsFinite(value) && timeAsDouble < value)
			{
				return;
			}
			if (!physicsPlayerController.TryGetRecentAirborneVelocity(out var velocity) || !IsFinite(velocity))
			{
				if (reportRejection)
				{
					RejectedForDiagnostics("player was not recently airborne");
				}
				return;
			}
			if (0f - velocity.y < minimumDownwardSpeed)
			{
				if (reportRejection)
				{
					RejectedForDiagnostics("pre-impact fall too slow");
				}
				return;
			}
			if (!HasQualifyingTopContact(collision, rigidbody, velocity))
			{
				if (reportRejection)
				{
					RejectedForDiagnostics("no qualifying top-face landing contact");
				}
				return;
			}
			Vector3 linearVelocity = rigidbody.linearVelocity;
			if (IsFinite(linearVelocity))
			{
				float num = Vector3.Dot(linearVelocity, Vector3.up);
				float num2 = bounceVelocity - num;
				if (IsFinite(num2) && !(num2 <= 0f))
				{
					rigidbody.AddForce(Vector3.up * num2, ForceMode.VelocityChange);
					physicsPlayerController.GetComponent<PlayerVitals>()?.NotifyFallConsumedOwner();
					nextBounceTimeByPlayer[networkObjectId] = timeAsDouble + (double)perPlayerCooldown;
				}
			}
		}

		private bool HasQualifyingTopContact(Collision collision, Rigidbody playerBody, Vector3 preImpactPlayerVelocity)
		{
			Vector3 linearVelocity = body.linearVelocity;
			Vector3 angularVelocity = body.angularVelocity;
			int num = (circularTopSurface ? FindThinnestWorldAxis(surfaceCollider) : FindMostUpwardWorldAxis(surfaceCollider));
			Vector3 vector = AxisVector(num);
			Vector3 vector2 = surfaceCollider.transform.TransformDirection(vector);
			if (Vector3.Dot(vector2, Vector3.up) < 0f)
			{
				vector2 = -vector2;
			}
			Vector3 vector3 = surfaceCollider.transform.TransformPoint(surfaceCollider.center);
			Vector3 value = surfaceCollider.transform.TransformVector(vector);
			if (!IsFinite(preImpactPlayerVelocity) || !IsFinite(linearVelocity) || !IsFinite(angularVelocity) || !IsFinite(vector2) || !IsFinite(vector3) || !IsFinite(value) || vector2.sqrMagnitude < 0.999f || Vector3.Dot(vector2, Vector3.up) < minimumSurfaceUpDot)
			{
				return false;
			}
			vector2.Normalize();
			float num2 = surfaceCollider.size[num] * value.magnitude * 0.5f;
			if (!IsFinite(num2) || num2 <= 0.0001f)
			{
				return false;
			}
			Vector3 vector4 = vector3 + vector2 * num2;
			Vector3 worldCenterOfMass = playerBody.worldCenterOfMass;
			Vector3 worldCenterOfMass2 = body.worldCenterOfMass;
			if (!IsFinite(vector4) || !IsFinite(worldCenterOfMass) || !IsFinite(worldCenterOfMass2))
			{
				return false;
			}
			if (Vector3.Dot(worldCenterOfMass - vector4, vector2) < minimumPlayerCenterAboveTop)
			{
				return false;
			}
			int contactCount = collision.contactCount;
			for (int i = 0; i < contactCount; i++)
			{
				ContactPoint contact = collision.GetContact(i);
				if (contact.thisCollider != surfaceCollider || !IsFinite(contact.point) || !IsFinite(contact.normal))
				{
					continue;
				}
				float num3 = num2 - Vector3.Dot(contact.point - vector3, vector2);
				if (!IsFinite(num3) || num3 > topFaceDepthTolerance || (circularTopSurface && !IsInsideCircularTopSurface(surfaceCollider, contact.point, num)))
				{
					continue;
				}
				Vector3 vector5 = contact.normal;
				Vector3 rhs = worldCenterOfMass - contact.point;
				if (Vector3.Dot(vector5, rhs) < 0f)
				{
					vector5 = -vector5;
				}
				float magnitude = vector5.magnitude;
				if (!IsFinite(magnitude) || magnitude <= 0.0001f)
				{
					continue;
				}
				vector5 /= magnitude;
				if (Vector3.Dot(vector5, vector2) < minimumTopContactDot)
				{
					continue;
				}
				Vector3 vector6 = linearVelocity + Vector3.Cross(angularVelocity, contact.point - worldCenterOfMass2);
				Vector3 vector7 = preImpactPlayerVelocity - vector6;
				if (IsFinite(vector6) && IsFinite(vector7))
				{
					float num4 = 0f - Vector3.Dot(vector7, vector5);
					if (IsFinite(num4) && num4 >= minimumContactSpeed)
					{
						return true;
					}
				}
			}
			return false;
		}

		public static int FindThinnestWorldAxis(BoxCollider collider)
		{
			if (collider == null)
			{
				return 1;
			}
			int result = 0;
			float num = WorldAxisThickness(collider, 0);
			for (int i = 1; i < 3; i++)
			{
				float num2 = WorldAxisThickness(collider, i);
				if (num2 < num)
				{
					result = i;
					num = num2;
				}
			}
			return result;
		}

		public static int FindMostUpwardWorldAxis(BoxCollider collider)
		{
			if (collider == null)
			{
				return 1;
			}
			int result = 0;
			float num = Mathf.Abs(Vector3.Dot(collider.transform.TransformDirection(Vector3.right), Vector3.up));
			for (int i = 1; i < 3; i++)
			{
				float num2 = Mathf.Abs(Vector3.Dot(collider.transform.TransformDirection(AxisVector(i)), Vector3.up));
				if (num2 > num)
				{
					result = i;
					num = num2;
				}
			}
			return result;
		}

		private static bool IsInsideCircularTopSurface(BoxCollider collider, Vector3 worldPoint, int normalAxis)
		{
			Vector3 vector = collider.transform.InverseTransformPoint(worldPoint) - collider.center;
			int index = ((normalAxis == 0) ? 1 : 0);
			int index2 = ((normalAxis == 2) ? 1 : 2);
			if (normalAxis == 1)
			{
				index2 = 2;
			}
			float num = collider.size[index] * 0.5f;
			float num2 = collider.size[index2] * 0.5f;
			if (num <= 0.0001f || num2 <= 0.0001f)
			{
				return false;
			}
			float num3 = vector[index] / num;
			float num4 = vector[index2] / num2;
			return num3 * num3 + num4 * num4 <= 1.0001f;
		}

		private static float WorldAxisThickness(BoxCollider collider, int axis)
		{
			Vector3 vector = collider.transform.TransformVector(AxisVector(axis));
			return collider.size[axis] * vector.magnitude;
		}

		private static Vector3 AxisVector(int axis)
		{
			return axis switch
			{
				0 => Vector3.right, 
				2 => Vector3.forward, 
				_ => Vector3.up, 
			};
		}

		private void ResolveReferences()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (surfaceCollider == null)
			{
				surfaceCollider = GetComponent<BoxCollider>();
			}
			if (grabbable == null)
			{
				grabbable = GetComponent<GrabbableBody>();
			}
		}

		private void RejectedForDiagnostics(string reason)
		{
		}

		private void SanitizeTuning()
		{
			bounceVelocity = Mathf.Max(5.5f, FiniteOrDefault(bounceVelocity, 8.25f));
			perPlayerCooldown = Mathf.Max(0.05f, FiniteOrDefault(perPlayerCooldown, 0.35f));
			minimumDownwardSpeed = Mathf.Max(0.05f, FiniteOrDefault(minimumDownwardSpeed, 0.75f));
			minimumContactSpeed = Mathf.Max(0.05f, FiniteOrDefault(minimumContactSpeed, 0.6f));
			minimumTopContactDot = Mathf.Clamp01(FiniteOrDefault(minimumTopContactDot, 0.65f));
			minimumSurfaceUpDot = Mathf.Clamp01(FiniteOrDefault(minimumSurfaceUpDot, 0.25f));
			topFaceDepthTolerance = Mathf.Max(0.001f, FiniteOrDefault(topFaceDepthTolerance, 0.12f));
			minimumPlayerCenterAboveTop = Mathf.Max(0f, FiniteOrDefault(minimumPlayerCenterAboveTop, 0.02f));
		}

		private static float FiniteOrDefault(float value, float fallback)
		{
			if (!IsFinite(value))
			{
				return fallback;
			}
			return value;
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}

		private static bool IsFinite(double value)
		{
			if (!double.IsNaN(value))
			{
				return !double.IsInfinity(value);
			}
			return false;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (IsFinite(value.x) && IsFinite(value.y))
			{
				return IsFinite(value.z);
			}
			return false;
		}
	}
}
