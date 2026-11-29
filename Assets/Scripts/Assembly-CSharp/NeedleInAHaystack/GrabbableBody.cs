using System;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Rigidbody), typeof(GrabPointSet))]
	public sealed class GrabbableBody : MonoBehaviour
	{
		[Serializable]
		public struct PartyMassProfile
		{
			[SerializeField]
			[Range(1f, 4f)]
			private int partySize;

			[SerializeField]
			[Min(0.01f)]
			private float mass;

			public int PartySize => partySize;

			public float Mass => mass;

			public PartyMassProfile(int partySize, float mass)
			{
				this.partySize = Mathf.Clamp(partySize, 1, 4);
				this.mass = Mathf.Max(0.01f, mass);
			}
		}

		public readonly struct PointReservation
		{
			public ulong ClientId { get; }

			public HandSide Hand { get; }

			public PointReservation(ulong clientId, HandSide hand)
			{
				ClientId = clientId;
				Hand = hand;
			}
		}

		private struct ReservationSlot
		{
			public bool Occupied;

			public ulong ClientId;

			public HandSide Hand;
		}

		[Header("References")]
		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private GrabPointSet grabPoints;

		private HayWheelbarrowVehicle wheelbarrow;

		private bool wheelbarrowChecked;

		[Header("Party-size tuning")]
		[Tooltip("An exact party-size match overrides the Rigidbody's authored mass.")]
		[SerializeField]
		private PartyMassProfile[] partyMassProfiles = Array.Empty<PartyMassProfile>();

		[Header("Presentation")]
		[Tooltip("Suppresses the hover/grip marker rings. Living things (the critters) are grabbed bare-handed, per playtest - the circles made them read as furniture.")]
		[SerializeField]
		private bool hideGrabMarkers;

		[Header("Reset")]
		[Tooltip("Captures the spawn pose during Awake. Call CaptureResetPose later if a spawner repositions the object after Awake.")]
		[SerializeField]
		private bool captureResetPoseOnAwake = true;

		[Tooltip("Explicit authored reset mode. This avoids capturing NetworkRigidbody's temporary pre-spawn kinematic state.")]
		[SerializeField]
		private bool resetAsKinematic;

		[Tooltip("Enable only for non-networked runtime spawners that intentionally author the current kinematic state before capture.")]
		[SerializeField]
		private bool captureCurrentKinematicState;

		private ReservationSlot[] reservations = Array.Empty<ReservationSlot>();

		private Vector3 resetPosition;

		private Quaternion resetRotation;

		private bool resetIsKinematic;

		private bool hasResetPose;

		private float authoredMass;

		private bool hasAuthoredMass;

		private float partyScaledBaseMass;

		private float supportedMass;

		private float playerBodyContactUntil;

		private const float PlayerBodyPushSpeedCap = 0.24f;

		private const float PlayerBodyPushAngularSpeedCap = 0.65f;

		private const float MaximumHeldLinearSpeed = 30f;

		private const float MaximumHeldAngularSpeed = 20f;

		private RigidbodyInterpolation restingInterpolation;

		private bool capturedRestingInterpolation;

		private const float MassFeelMultiplier = 1.7f;

		public bool HideGrabMarkers => hideGrabMarkers;

		public Rigidbody Body
		{
			get
			{
				EnsureReferences();
				return body;
			}
		}

		public GrabPointSet GrabPoints
		{
			get
			{
				EnsureReferences();
				return grabPoints;
			}
		}

		public int PointCount
		{
			get
			{
				EnsureReferences();
				if (!(wheelbarrow != null))
				{
					return grabPoints.Count;
				}
				return 2;
			}
		}

		public int AppliedPartySize { get; private set; } = 1;

		public float BaseMass
		{
			get
			{
				EnsureReferences();
				CaptureAuthoredMassIfNeeded();
				if (!(partyScaledBaseMass > 0f))
				{
					return authoredMass;
				}
				return partyScaledBaseMass;
			}
		}

		public float SupportedMass => supportedMass;

		public float EffectiveCarryMass => BaseMass + supportedMass;

		public float CarryForceScale => Mathf.Clamp01(BaseMass / Mathf.Max(0.01f, EffectiveCarryMass));

		public bool HasAnyReservation
		{
			get
			{
				EnsureReservationSlotsAreCurrent();
				for (int i = 0; i < reservations.Length; i++)
				{
					if (reservations[i].Occupied)
					{
						return true;
					}
				}
				return false;
			}
		}

		public int ActiveReservationCount
		{
			get
			{
				EnsureReservationSlotsAreCurrent();
				int num = 0;
				for (int i = 0; i < reservations.Length; i++)
				{
					if (reservations[i].Occupied)
					{
						num++;
					}
				}
				return num;
			}
		}

		public event Action<int, bool> PointReservationChanged;

		public event Action ResetPerformed;

		private void OnCollisionEnter(Collision collision)
		{
			NotePlayerBodyContact(collision);
		}

		private void OnCollisionStay(Collision collision)
		{
			NotePlayerBodyContact(collision);
		}

		private void NotePlayerBodyContact(Collision collision)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || !singleton.IsListening || singleton.IsServer)
			{
				Rigidbody rigidbody = collision.rigidbody;
				if (!(rigidbody == null) && !(rigidbody.GetComponent<PhysicsPlayerController>() == null))
				{
					playerBodyContactUntil = Time.time + 0.15f;
				}
			}
		}

		private void FixedUpdate()
		{
			if (HasAnyReservation)
			{
				StabilizeHeldMotion();
			}
			else
			{
				if (Time.time >= playerBodyContactUntil)
				{
					return;
				}
				Rigidbody rigidbody = Body;
				if (!(rigidbody == null) && !rigidbody.isKinematic)
				{
					Vector3 linearVelocity = rigidbody.linearVelocity;
					Vector3 vector = new Vector3(linearVelocity.x, 0f, linearVelocity.z);
					float magnitude = vector.magnitude;
					if (magnitude > 0.24f)
					{
						vector *= 0.24f / magnitude;
						rigidbody.linearVelocity = new Vector3(vector.x, linearVelocity.y, vector.z);
					}
					Vector3 angularVelocity = rigidbody.angularVelocity;
					float magnitude2 = angularVelocity.magnitude;
					if (magnitude2 > 0.65f)
					{
						rigidbody.angularVelocity = angularVelocity * (0.65f / magnitude2);
					}
				}
			}
		}

		internal void StabilizeHeldMotion()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || !singleton.IsListening || singleton.IsServer)
			{
				Rigidbody rigidbody = Body;
				if (!(rigidbody == null) && !rigidbody.isKinematic)
				{
					rigidbody.linearVelocity = ClampFiniteVelocity(rigidbody.linearVelocity, 30f);
					rigidbody.angularVelocity = ClampFiniteVelocity(rigidbody.angularVelocity, 20f);
				}
			}
		}

		private static Vector3 ClampFiniteVelocity(Vector3 velocity, float maximumSpeed)
		{
			if (!float.IsFinite(velocity.x) || !float.IsFinite(velocity.y) || !float.IsFinite(velocity.z))
			{
				return Vector3.zero;
			}
			float magnitude = velocity.magnitude;
			if (!float.IsFinite(magnitude))
			{
				return Vector3.zero;
			}
			if (magnitude <= maximumSpeed)
			{
				return velocity;
			}
			return velocity * (maximumSpeed / magnitude);
		}

		private void Reset()
		{
			body = GetComponent<Rigidbody>();
			grabPoints = GetComponent<GrabPointSet>();
		}

		private void Awake()
		{
			EnsureReferences();
			HouseholdPropVisuals.EnsureInstalled(this);
			CaptureAuthoredMassIfNeeded();
			RebuildReservationSlots();
			PointReservationChanged += RefreshHeldInterpolation;
			if (captureResetPoseOnAwake)
			{
				CaptureResetPose();
			}
		}

		private void OnEnable()
		{
			GrassFootprintRegistry.Register(this);
			StormPhysicsRegistry.Register(body);
		}

		private void OnDisable()
		{
			GrassFootprintRegistry.Unregister(this);
			StormPhysicsRegistry.Unregister(body);
		}

		private void RefreshHeldInterpolation(int changedIndex, bool reserved)
		{
			if (body == null)
			{
				return;
			}
			if (HasAnyReservation)
			{
				if (!capturedRestingInterpolation)
				{
					capturedRestingInterpolation = true;
					restingInterpolation = body.interpolation;
				}
				if (body.interpolation != RigidbodyInterpolation.Interpolate)
				{
					body.interpolation = RigidbodyInterpolation.Interpolate;
				}
			}
			else if (capturedRestingInterpolation)
			{
				body.interpolation = restingInterpolation;
				capturedRestingInterpolation = false;
			}
		}

		public Vector3 GetPointWorld(int index)
		{
			EnsureReferences();
			if (wheelbarrow != null && wheelbarrow.TryGetGripWorld(index, out var worldPoint, out var _))
			{
				return worldPoint;
			}
			if (grabPoints == null)
			{
				throw new InvalidOperationException(base.name + " has no GrabPointSet reference.");
			}
			return grabPoints.GetWorldPosition(index);
		}

		public Vector3 GetPointNormalWorld(int index)
		{
			EnsureReferences();
			if (wheelbarrow != null && wheelbarrow.TryGetGripWorld(index, out var _, out var worldNormal))
			{
				return worldNormal;
			}
			if (grabPoints == null)
			{
				throw new InvalidOperationException(base.name + " has no GrabPointSet reference.");
			}
			return grabPoints.GetWorldNormal(index);
		}

		public bool TryReservePoint(ulong clientId, HandSide hand, int index)
		{
			EnsureReservationSlotsAreCurrent();
			if (index < 0 || index >= reservations.Length)
			{
				return false;
			}
			ReservationSlot reservationSlot = reservations[index];
			if (reservationSlot.Occupied)
			{
				if (reservationSlot.ClientId == clientId)
				{
					return reservationSlot.Hand == hand;
				}
				return false;
			}
			if (TryFindReservation(clientId, hand, out var _))
			{
				return false;
			}
			reservations[index] = new ReservationSlot
			{
				Occupied = true,
				ClientId = clientId,
				Hand = hand
			};
			PointReservationChanged?.Invoke(index, arg2: true);
			return true;
		}

		public void ReleasePoint(ulong clientId, HandSide hand)
		{
			EnsureReservationSlotsAreCurrent();
			if (TryFindReservation(clientId, hand, out var index))
			{
				reservations[index] = default;
				PointReservationChanged?.Invoke(index, arg2: false);
				ReclaimDynamicsIfAbandonedKinematic();
			}
		}

		public bool ReleasePoint(ulong clientId, HandSide hand, int index)
		{
			EnsureReservationSlotsAreCurrent();
			if (!IsReservedBy(clientId, hand, index))
			{
				return false;
			}
			reservations[index] = default;
			PointReservationChanged?.Invoke(index, arg2: false);
			ReclaimDynamicsIfAbandonedKinematic();
			return true;
		}

		private void ReclaimDynamicsIfAbandonedKinematic()
		{
			if ((!(NetworkManager.Singleton != null) || NetworkManager.Singleton.IsServer) && !HasAnyReservation)
			{
				Rigidbody rigidbody = Body;
				if (!(rigidbody == null) && rigidbody.isKinematic)
				{
					rigidbody.isKinematic = false;
					rigidbody.linearVelocity = Vector3.zero;
					rigidbody.angularVelocity = Vector3.zero;
				}
			}
		}

		public void ReleaseAllForClient(ulong clientId)
		{
			EnsureReservationSlotsAreCurrent();
			for (int i = 0; i < reservations.Length; i++)
			{
				if (reservations[i].Occupied && reservations[i].ClientId == clientId)
				{
					reservations[i] = default;
					PointReservationChanged?.Invoke(i, arg2: false);
				}
			}
			ReclaimDynamicsIfAbandonedKinematic();
		}

		public void ReleaseAllPoints()
		{
			EnsureReservationSlotsAreCurrent();
			for (int i = 0; i < reservations.Length; i++)
			{
				if (reservations[i].Occupied)
				{
					reservations[i] = default;
					PointReservationChanged?.Invoke(i, arg2: false);
				}
			}
		}

		public bool IsReservedBy(ulong clientId, HandSide hand, int index)
		{
			EnsureReservationSlotsAreCurrent();
			if (index < 0 || index >= reservations.Length)
			{
				return false;
			}
			ReservationSlot reservationSlot = reservations[index];
			if (reservationSlot.Occupied && reservationSlot.ClientId == clientId)
			{
				return reservationSlot.Hand == hand;
			}
			return false;
		}

		public bool IsPointAvailable(int index)
		{
			EnsureReservationSlotsAreCurrent();
			if (index >= 0 && index < reservations.Length)
			{
				return !reservations[index].Occupied;
			}
			return false;
		}

		public bool TryGetReservation(int index, out PointReservation reservation)
		{
			EnsureReservationSlotsAreCurrent();
			if (index < 0 || index >= reservations.Length || !reservations[index].Occupied)
			{
				reservation = default;
				return false;
			}
			ReservationSlot reservationSlot = reservations[index];
			reservation = new PointReservation(reservationSlot.ClientId, reservationSlot.Hand);
			return true;
		}

		public void ApplyPartySize(int count)
		{
			AppliedPartySize = Mathf.Clamp(count, 1, 4);
			EnsureReferences();
			CaptureAuthoredMassIfNeeded();
			float num = ((authoredMass > 0f) ? authoredMass : body.mass);
			int num2 = ((partyMassProfiles != null) ? partyMassProfiles.Length : 0);
			for (int i = 0; i < num2; i++)
			{
				PartyMassProfile partyMassProfile = partyMassProfiles[i];
				if (partyMassProfile.PartySize == AppliedPartySize)
				{
					num = partyMassProfile.Mass;
					break;
				}
			}
			partyScaledBaseMass = Mathf.Max(0.01f, num * 1.7f);
			supportedMass = 0f;
			body.mass = partyScaledBaseMass;
		}

		public void OverrideRuntimeBaseMass(float mass)
		{
			EnsureReferences();
			float mass2 = (partyScaledBaseMass = Mathf.Max(0.01f, mass));
			supportedMass = 0f;
			body.mass = mass2;
		}

		public void ApplySupportedMass(float cumulativeMass)
		{
			EnsureReferences();
			CaptureAuthoredMassIfNeeded();
			if (partyScaledBaseMass <= 0f)
			{
				partyScaledBaseMass = Mathf.Max(0.01f, authoredMass);
			}
			supportedMass = Mathf.Max(0f, cumulativeMass);
			if (!Mathf.Approximately(body.mass, partyScaledBaseMass))
			{
				body.mass = partyScaledBaseMass;
			}
		}

		public void ClearSupportedMass()
		{
			ApplySupportedMass(0f);
		}

		public void CaptureResetPose()
		{
			EnsureReferences();
			resetPosition = body.position;
			resetRotation = body.rotation;
			resetIsKinematic = (captureCurrentKinematicState ? body.isKinematic : resetAsKinematic);
			hasResetPose = true;
		}

		public void SetResetPose(Vector3 position, Quaternion rotation, bool isKinematic = false)
		{
			EnsureReferences();
			if (float.IsFinite(position.x) && float.IsFinite(position.y) && float.IsFinite(position.z) && float.IsFinite(rotation.x) && float.IsFinite(rotation.y) && float.IsFinite(rotation.z) && float.IsFinite(rotation.w))
			{
				resetPosition = position;
				resetRotation = rotation;
				resetIsKinematic = isKinematic;
				hasResetPose = true;
			}
		}

		internal bool TryGetResetPosition(out Vector3 position)
		{
			position = resetPosition;
			if (hasResetPose && float.IsFinite(position.x) && float.IsFinite(position.y))
			{
				return float.IsFinite(position.z);
			}
			return false;
		}

		public void ResetBody()
		{
			EnsureReferences();
			ReleaseAllPoints();
			ClearSupportedMass();
			if (!hasResetPose)
			{
				CaptureResetPose();
			}
			body.isKinematic = resetIsKinematic;
			body.position = resetPosition;
			body.rotation = resetRotation;
			base.transform.SetPositionAndRotation(resetPosition, resetRotation);
			if (!body.isKinematic)
			{
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
				body.Sleep();
			}
			ResetPerformed?.Invoke();
		}

		private bool TryFindReservation(ulong clientId, HandSide hand, out int index)
		{
			for (int i = 0; i < reservations.Length; i++)
			{
				ReservationSlot reservationSlot = reservations[i];
				if (reservationSlot.Occupied && reservationSlot.ClientId == clientId && reservationSlot.Hand == hand)
				{
					index = i;
					return true;
				}
			}
			index = -1;
			return false;
		}

		private void EnsureReservationSlotsAreCurrent()
		{
			if (reservations.Length != PointCount)
			{
				RebuildReservationSlots();
			}
		}

		private void RebuildReservationSlots()
		{
			reservations = new ReservationSlot[PointCount];
		}

		private void CaptureAuthoredMassIfNeeded()
		{
			if (!hasAuthoredMass)
			{
				authoredMass = body.mass;
				partyScaledBaseMass = Mathf.Max(0.01f, authoredMass * 1.7f);
				body.mass = partyScaledBaseMass;
				hasAuthoredMass = true;
			}
		}

		private void EnsureReferences()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (grabPoints == null)
			{
				grabPoints = GetComponent<GrabPointSet>();
			}
			if (!wheelbarrowChecked)
			{
				wheelbarrow = GetComponent<HayWheelbarrowVehicle>();
				wheelbarrowChecked = true;
			}
			if (body == null || grabPoints == null)
			{
				throw new InvalidOperationException("GrabbableBody on " + base.name + " requires a Rigidbody and GrabPointSet.");
			}
		}
	}
}
