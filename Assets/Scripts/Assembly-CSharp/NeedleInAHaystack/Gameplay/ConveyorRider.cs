using System;
using System.Collections.Generic;
using NeedleInAHaystack.Alpha;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Profiling;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class ConveyorRider : MonoBehaviour
	{
		private enum TrafficKind : byte
		{
			None = 0,
			Player = 1,
			Cargo = 2
		}

		internal const float CoastDistance = 0.55f;

		internal const float QueueGap = 0.04f;

		internal const float MaximumStepUp = 0.3f;

		internal const float MaximumStepDown = 0.45f;

		private const float RiseSpeed = 3f;

		private const float FallSpeed = 5f;

		private const float SurfaceSkin = 0.004f;

		private const float BundleAlignmentDegreesPerSecond = 300f;

		private const float ProbeHeadroom = 0.6f;

		internal const float MaximumStackHeight = 1f;

		internal const float DriveOverHeight = 0.06f;

		internal const float IdleAfterSeconds = 1f;

		internal const int IdleStepInterval = 4;

		private const float StillStep = 0.0005f;

		internal const float ContactAttachRetrySeconds = 0.1f;

		private float contactAttachRetryAt = float.NegativeInfinity;

		private static readonly Dictionary<Rigidbody, ConveyorRider> Active = new Dictionary<Rigidbody, ConveyorRider>();

		private static readonly RaycastHit[] ProbeHits = new RaycastHit[48];

		private static readonly RaycastHit[] CastHits = new RaycastHit[32];

		private static readonly Dictionary<Collider, HayInventoryWorldItem> DeckOwners = new Dictionary<Collider, HayInventoryWorldItem>();

		private static readonly Dictionary<Rigidbody, (TrafficKind Kind, HandheldItem Item)> Traffic = new Dictionary<Rigidbody, (TrafficKind, HandheldItem)>();

		private readonly ConveyorFlowMemory memory = new ConveyorFlowMemory();

		private Rigidbody body;

		private HandheldItem item;

		private HayPiecePickup hay;

		private GrabbableBody grabbable;

		private Collider[] colliders;

		private HayInventoryWorldItem belt;

		private HayInventoryWorldItem processingOwner;

		private ConveyorRider blockedBy;

		private Vector3 lastDirection;

		private float lastSpeed;

		private float coasted;

		private float deckY;

		private bool riding;

		private float stillSeconds;

		private int idleSteps;

		internal const float RideErrorTolerance = 0.04f;

		internal const float RideAngleTolerance = 5f;

		private NetworkTransform networkTransform;

		private bool transformMuted;

		private ConveyorRideState published;

		private float turnRate;

		private float spinRate;

		private Collider alphaSurface;

		private Collider alphaPublishedSurface;

		private Collider alphaCheckedSurface;

		private float alphaSpeed;

		private bool alphaCentering;

		internal static bool Disabled;

		internal static bool TransformReplication;

		internal static readonly int[] PublishReasons = new int[6];

		private const int TransferReason = 5;

		internal static readonly List<string> PublishSamples = new List<string>();

		internal static ConveyorRider TraceRider;

		internal static readonly List<string> TraceSamples = new List<string>();

		private static readonly ProfilerMarker AttachMarker = new ProfilerMarker("Needle.Conveyor.Attach");

		private static readonly ProfilerMarker AttachEligibleMarker = new ProfilerMarker("Needle.Conveyor.AttachEligible");

		private static readonly ProfilerMarker AttachCollidersMarker = new ProfilerMarker("Needle.Conveyor.AttachColliders");

		private static readonly ProfilerMarker AttachProbeMarker = new ProfilerMarker("Needle.Conveyor.AttachProbe");

		private static readonly ProfilerMarker AttachOverlapMarker = new ProfilerMarker("Needle.Conveyor.AttachOverlap");

		private static readonly List<ConveyorRider> detachScratch = new List<ConveyorRider>();

		private bool processingGathers = true;

		private const float GatherSpeed = 1.6f;

		private static double frameServerOffset;

		private static int offsetFrame = -1;

		private static bool offsetReady;

		private Collider lastSurface;

		internal const float MachineDeckMaximumHeight = 1f;

		private static readonly Collider[] OverlapHits = new Collider[32];

		internal static int ActiveCount => Active.Count;

		internal bool IsRidingInternal => riding;

		internal bool IsLoneStrand
		{
			get
			{
				if (hay != null)
				{
					return !hay.IsBundle;
				}
				return false;
			}
		}

		internal HayInventoryWorldItem Belt => belt;

		private byte AlphaAlignment
		{
			get
			{
				if (!(hay == null) && hay.IsBundle)
				{
					if (!hay.IsHayBale)
					{
						return 1;
					}
					return 2;
				}
				return 0;
			}
		}

		internal static bool IsLoneStrandCargo(Rigidbody cargo)
		{
			if (cargo != null && cargo.TryGetComponent<HayPiecePickup>(out var component))
			{
				return !component.IsBundle;
			}
			return false;
		}

		public static bool IsRiding(Rigidbody candidate)
		{
			if (candidate != null && Active.TryGetValue(candidate, out var value) && value != null)
			{
				return value.riding;
			}
			return false;
		}

		public static bool IsInert(Rigidbody candidate)
		{
			if (candidate != null && candidate.isKinematic)
			{
				return !IsRiding(candidate);
			}
			return false;
		}

		public static bool TryAttach(Rigidbody cargo, HayInventoryWorldItem deck)
		{
			return Attach(cargo, deck, fromContact: false);
		}

		internal static bool TryAttachFromContact(Rigidbody cargo, HayInventoryWorldItem deck)
		{
			return Attach(cargo, deck, fromContact: true);
		}

		private static bool Attach(Rigidbody cargo, HayInventoryWorldItem deck, bool fromContact)
		{
			if (cargo == null || Disabled)
			{
				return false;
			}
			if (IsRiding(cargo))
			{
				return true;
			}
			if (fromContact && cargo.TryGetComponent<ConveyorRider>(out var component) && Time.fixedTime < component.contactAttachRetryAt)
			{
				return false;
			}
			using (AttachMarker.Auto())
			{
				bool flag;
				HandheldItem handheldItem;
				HayPiecePickup hayPiecePickup;
				GrabbableBody grabbableBody;
				using (AttachEligibleMarker.Auto())
				{
					flag = IsEligible(cargo, out handheldItem, out hayPiecePickup, out grabbableBody);
				}
				if (!flag || cargo.isKinematic || !cargo.detectCollisions)
				{
					return false;
				}
				if (deck != null && (!deck.IsServer || !ConveyorFlow.IsDeck(deck)))
				{
					return false;
				}
				ConveyorRider conveyorRider = cargo.GetComponent<ConveyorRider>();
				if (conveyorRider == null)
				{
					conveyorRider = cargo.gameObject.AddComponent<ConveyorRider>();
				}
				conveyorRider.body = cargo;
				conveyorRider.item = handheldItem;
				conveyorRider.hay = hayPiecePickup;
				conveyorRider.grabbable = grabbableBody;
				using (AttachCollidersMarker.Auto())
				{
					conveyorRider.colliders = cargo.GetComponentsInChildren<Collider>();
				}
				bool flag2;
				float surfaceY;
				HayInventoryWorldItem deck2;
				ConveyorRider supportRider;
				using (AttachProbeMarker.Auto())
				{
					flag2 = conveyorRider.ProbeSupport(conveyorRider.CargoBounds(), out surfaceY, out deck2, out supportRider);
				}
				bool flag3 = flag2 && (deck2 != null || supportRider != null) && (deck2 != null || !(surfaceY - supportRider.deckY > 1f));
				if (flag3)
				{
					using (AttachOverlapMarker.Auto())
					{
						flag3 = !conveyorRider.OverlapsRider();
					}
				}
				if (!flag3)
				{
					if (fromContact)
					{
						conveyorRider.contactAttachRetryAt = Time.fixedTime + 0.1f;
					}
					return false;
				}
				if (cargo.TryGetComponent<ConveyorCargoStabilizer>(out var component2))
				{
					component2.enabled = false;
				}
				cargo.linearVelocity = Vector3.zero;
				cargo.angularVelocity = Vector3.zero;
				cargo.isKinematic = true;
				conveyorRider.belt = deck2 ?? supportRider.belt ?? deck;
				conveyorRider.memory.Clear();
				conveyorRider.processingOwner = null;
				conveyorRider.processingGathers = true;
				conveyorRider.blockedBy = null;
				conveyorRider.coasted = 0f;
				conveyorRider.stillSeconds = 0f;
				conveyorRider.idleSteps = 0;
				conveyorRider.deckY = ((deck2 != null) ? surfaceY : supportRider.deckY);
				conveyorRider.lastSpeed = 0f;
				conveyorRider.lastDirection = Vector3.zero;
				conveyorRider.riding = true;
				conveyorRider.enabled = true;
				Active[cargo] = conveyorRider;
				if (hayPiecePickup != null)
				{
					hayPiecePickup.RodeConveyorServer = true;
					hayPiecePickup.MarkLandedServer();
				}
				conveyorRider.alphaSurface = ((deck2 != null) ? conveyorRider.lastSurface : null);
				conveyorRider.alphaSpeed = ((deck2 != null && deck2.HasPower) ? ConveyorFlow.Speed(deck2) : 0f);
				conveyorRider.alphaCentering = deck2 != null;
				conveyorRider.BeginReplication();
				return true;
			}
		}

		private static bool IsEligible(Rigidbody cargo, out HandheldItem item, out HayPiecePickup hay, out GrabbableBody grabbable)
		{
			item = cargo.GetComponentInParent<HandheldItem>();
			hay = item as HayPiecePickup;
			cargo.TryGetComponent<GrabbableBody>(out grabbable);
			if (item == null || !item.IsServer || !item.IsSpawned || !item.IsWorldPickup || item.IsHeld)
			{
				return false;
			}
			if (item is PigNpcItem || cargo.TryGetComponent<HayWheelbarrowVehicle>(out var _) || cargo.GetComponentInParent<PhysicsPlayerController>() != null)
			{
				return false;
			}
			if (item is HayInventoryWorldItem { ToolActive: not false })
			{
				return false;
			}
			if (grabbable != null && grabbable.ActiveReservationCount > 0)
			{
				return false;
			}
			if (hay != null && (hay.IsSecuredAsCargo || hay.IsBalePhysicsStaged || hay.IsCarriedByBird || !hay.IsAvailableAsHandheld))
			{
				return false;
			}
			return true;
		}

		internal static void DetachAllOn(HayInventoryWorldItem deck)
		{
			if (deck == null)
			{
				return;
			}
			detachScratch.Clear();
			foreach (KeyValuePair<Rigidbody, ConveyorRider> item in Active)
			{
				if (item.Value != null && item.Value.belt == deck)
				{
					detachScratch.Add(item.Value);
				}
			}
			foreach (ConveyorRider item2 in detachScratch)
			{
				if (item2 != null)
				{
					item2.ReleaseToPhysics(Vector3.zero);
				}
			}
			detachScratch.Clear();
		}

		public static void Detach(Rigidbody cargo)
		{
			if (cargo != null && Active.TryGetValue(cargo, out var value) && value != null)
			{
				value.ReleaseToPhysics(Vector3.zero);
			}
		}

		internal static bool Pause(Rigidbody cargo, HayInventoryWorldItem owner, bool gather = true)
		{
			if (!Active.TryGetValue(cargo, out var value) || value == null || !value.riding)
			{
				return false;
			}
			value.processingOwner = owner;
			value.processingGathers = gather;
			return true;
		}

		internal static void ResumeOthers(HayInventoryWorldItem owner, HashSet<Rigidbody> keep)
		{
			if (owner == null)
			{
				return;
			}
			foreach (KeyValuePair<Rigidbody, ConveyorRider> item in Active)
			{
				if (item.Value != null && item.Value.processingOwner == owner && (keep == null || !keep.Contains(item.Key)))
				{
					item.Value.processingOwner = null;
				}
			}
		}

		internal static void Resume(Rigidbody cargo)
		{
			if (cargo != null && Active.TryGetValue(cargo, out var value) && value != null)
			{
				value.processingOwner = null;
			}
		}

		internal static HayInventoryWorldItem ProcessingOwner(Rigidbody cargo)
		{
			if (!(cargo != null) || !Active.TryGetValue(cargo, out var value) || !(value != null))
			{
				return null;
			}
			return value.processingOwner;
		}

		private void OnCollisionStay(Collision collision)
		{
			if (riding && collision.rigidbody != null && collision.rigidbody != body && !collision.rigidbody.isKinematic)
			{
				TryAttachFromContact(collision.rigidbody, belt);
			}
		}

		private void OnCollisionEnter(Collision collision)
		{
			OnCollisionStay(collision);
		}

		private void FixedUpdate()
		{
			if (!riding)
			{
				base.enabled = false;
				return;
			}
			if (!StillOurs())
			{
				EndWithoutRestore();
				return;
			}
			if (idleSteps > 0)
			{
				idleSteps--;
				return;
			}
			alphaSurface = null;
			float fixedDeltaTime = Time.fixedDeltaTime;
			Bounds bounds = CargoBounds();
			if (!ProbeSupport(bounds, out var surfaceY, out var deck, out var supportRider))
			{
				if (lastSpeed > 0f && coasted < 0.55f && lastDirection.sqrMagnitude > 0.5f)
				{
					float num = lastSpeed * fixedDeltaTime;
					coasted += num;
					body.MovePosition(body.position + lastDirection * num);
					Publish(body.position + lastDirection * num, lastDirection * lastSpeed, body.rotation, fixedDeltaTime);
					NoteMotion(num, fixedDeltaTime);
				}
				else
				{
					ReleaseToPhysics(lastDirection * lastSpeed);
				}
				return;
			}
			coasted = 0f;
			Vector3 correction = Vector3.zero;
			float num2 = 0f;
			Collider surface = null;
			Vector3 vector;
			float num3;
			if (deck == null)
			{
				if (supportRider == null || !supportRider.riding || !ConveyorFlow.IsDeck(supportRider.belt))
				{
					ReleaseToPhysics(Vector3.zero);
					return;
				}
				belt = supportRider.belt;
				deckY = supportRider.deckY;
				vector = supportRider.lastDirection;
				num3 = supportRider.lastSpeed;
			}
			else
			{
				belt = deck;
				deckY = surfaceY;
				surface = lastSurface;
				if (!belt.HasPower || HoldForProcessing() || !CarriesCargo(belt))
				{
					float distance = ((belt.HasPower && processingOwner != null && processingOwner.Tool == HayTool.BalePress && processingGathers) ? Gather(bounds, surfaceY, fixedDeltaTime) : Settle(bounds, surfaceY, fixedDeltaTime));
					lastSpeed = 0f;
					NoteMotion(distance, fixedDeltaTime);
					return;
				}
				ConveyorFlow.Sample(belt, surface, body, body.worldCenterOfMass, memory, out var direction, out var _, out correction, out var hold);
				vector = Vector3.ProjectOnPlane(direction, Vector3.up);
				if (vector.sqrMagnitude > 0.0001f)
				{
					num2 = direction.y / vector.magnitude;
				}
				if (vector.sqrMagnitude < 0.0001f)
				{
					vector = lastDirection;
				}
				vector.Normalize();
				num3 = (hold ? 0f : ConveyorFlow.Speed(belt));
				correction = Vector3.ProjectOnPlane(correction, Vector3.up);
			}
			float num4 = ((num3 > 0f) ? AllowedAdvance(bounds, vector, num3 * fixedDeltaTime) : 0f);
			if (deck != null && deck.Tool == HayTool.Conveyor && num3 > 0f &&
				num4 < num3 * fixedDeltaTime * .2f && hay != null && hay.SourceDirector != null &&
				hay.SourceDirector.TryUnloadFarmBaleServer(deck, hay, vector))
				return;
			Vector3 vector2 = vector * num4 + correction * fixedDeltaTime;
			if (!ProbeAt(bounds.center + vector2, Offset(bounds, vector2), out var surfaceY2, out var deck2, out var supportRider2))
			{
				surfaceY2 = surfaceY;
			}
			float y = bounds.min.y;
			float num5 = surfaceY2 + 0.004f - y;
			bool flag = deck != null && supportRider2 != null && num5 > 0.060000002f;
			if ((num5 > 0.3f) | flag)
			{
				vector2 = correction * fixedDeltaTime;
				num4 = 0f;
				num5 = surfaceY + 0.004f - y;
			}
			if (num5 < -0.45f && deck2 == null && supportRider2 == null)
			{
				ReleaseToPhysics(vector * num3);
				return;
			}
			float a = Mathf.Clamp(num5, -5f * fixedDeltaTime, 3f * fixedDeltaTime);
			a = Mathf.Min(a, Mathf.Max(0f, StackCeiling(deckY) - y));
			Vector3 vector3 = vector2 + Vector3.up * a;
			if (TraceRider == this && TraceSamples.Count < 300)
			{
				TraceSamples.Add(Time.fixedTimeAsDouble.ToString("0.0000") + " pos=" + body.position.ToString("0.0000") + " delta=" + vector3.ToString("0.0000") + " fwd=" + num4.ToString("0.0000") + " corr=" + correction.ToString("0.000") + " dt=" + fixedDeltaTime.ToString("0.0000") + " tr=" + base.transform.position.ToString("0.0000"));
			}
			body.MovePosition(body.position + vector3);
			Quaternion rotation = body.rotation;
			Quaternion quaternion = AlignBundle(vector);
			spinRate = ((fixedDeltaTime > 0f) ? Mathf.Lerp(spinRate, Vector3.SignedAngle(rotation * Vector3.forward, quaternion * Vector3.forward, Vector3.up) / fixedDeltaTime, 0.5f) : 0f);
			if (fixedDeltaTime > 0f && lastDirection.sqrMagnitude > 0.5f && num4 > 0f)
			{
				turnRate = Mathf.Lerp(turnRate, Vector3.SignedAngle(lastDirection, vector, Vector3.up) / fixedDeltaTime, 0.2f);
			}
			else
			{
				turnRate = 0f;
			}
			lastDirection = vector;
			lastSpeed = ((fixedDeltaTime > 0f) ? (num4 / fixedDeltaTime) : 0f);
			if (deck != null)
			{
				alphaSurface = surface;
				alphaSpeed = lastSpeed;
				alphaCentering = correction.sqrMagnitude > 1E-08f;
			}
			Publish(body.position + vector3, vector * lastSpeed + Vector3.up * (lastSpeed * num2), quaternion, fixedDeltaTime);
			NoteMotion(vector3.magnitude + Quaternion.Angle(rotation, quaternion) * 0.01f, fixedDeltaTime);
		}

		private void NoteMotion(float distance, float dt)
		{
			if (distance > 0.0005f)
			{
				stillSeconds = 0f;
				return;
			}
			stillSeconds += dt;
			if (stillSeconds >= 1f)
			{
				idleSteps = 3 - (GetInstanceID() & 1);
			}
		}

		internal static float StackCeiling(float deckY)
		{
			return deckY + 1f;
		}

		internal static bool CarriesCargo(HayInventoryWorldItem deck)
		{
			if (!(deck == null))
			{
				return deck.Tool != HayTool.BeltLift;
			}
			return true;
		}

		internal static Vector3 PressGatherPoint(HayInventoryWorldItem press)
		{
			return press.transform.TransformPoint(0f, 0f, 0.1f);
		}

		private float Gather(Bounds bounds, float surfaceY, float dt)
		{
			Vector3 vector = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(PressGatherPoint(processingOwner) - bounds.center, Vector3.up), 1.6f * dt);
			float num = surfaceY + 0.004f - bounds.min.y;
			vector += ((Mathf.Abs(num) > 0.001f) ? (Vector3.up * Mathf.Clamp(num, -5f * dt, 3f * dt)) : Vector3.zero);
			if (vector != Vector3.zero)
			{
				body.MovePosition(body.position + vector);
			}
			Publish(body.position + vector, vector / Mathf.Max(dt, 0.0001f), body.rotation, dt);
			return vector.magnitude;
		}

		private static bool IsGatheringInPress(Rigidbody other)
		{
			if (other != null)
			{
				HayInventoryWorldItem hayInventoryWorldItem = ConveyorCargoStabilizer.HeldBy(other);
				if ((object)hayInventoryWorldItem != null && hayInventoryWorldItem.Tool == HayTool.BalePress)
				{
					if (Active.TryGetValue(other, out var value) && !(value == null) && value.riding)
					{
						return value.processingGathers;
					}
					return true;
				}
			}
			return false;
		}

		private float Settle(Bounds bounds, float surfaceY, float dt)
		{
			float num = surfaceY + 0.004f - bounds.min.y;
			Vector3 vector = ((Mathf.Abs(num) > 0.001f) ? (Vector3.up * Mathf.Clamp(num, -5f * dt, 3f * dt)) : Vector3.zero);
			if (vector != Vector3.zero)
			{
				body.MovePosition(body.position + vector);
			}
			Publish(body.position + vector, Vector3.zero, body.rotation, dt);
			return vector.magnitude;
		}

		private void BeginReplication()
		{
			CargoStream.YieldToRiderServer(item);
			if (!TransformReplication)
			{
				if (networkTransform == null)
				{
					TryGetComponent<NetworkTransform>(out networkTransform);
				}
				if (networkTransform != null && !transformMuted)
				{
					transformMuted = NetworkTransformMute.Acquire(networkTransform, NetworkTransformMute.Owner.BeltRide);
				}
				published = default;
				Publish(body.position, Vector3.zero, body.rotation, 0f, force: true);
			}
		}

		internal static int PublishReason(in ConveyorRideState published, double now, Vector3 position, Vector3 velocity, Quaternion rotation, float lookahead)
		{
			double maximumExtrapolation = 7.5;
			if ((published.PositionAt(now, maximumExtrapolation) - position).sqrMagnitude > 0.0016f)
			{
				return 0;
			}
			if (lookahead > 0f && (published.PositionAt(now + (double)lookahead, maximumExtrapolation) - (position + velocity * lookahead)).sqrMagnitude > 0.0016f)
			{
				return 1;
			}
			if (Quaternion.Angle(rotation, published.RotationAt(now, maximumExtrapolation)) > 5f)
			{
				return 2;
			}
			double num = (published.Path.IsSet ? 20.0 : 5.0);
			if (published.IsMoving && now - published.Time >= num)
			{
				return 3;
			}
			return -1;
		}

		private void Publish(Vector3 position, Vector3 velocity, Quaternion rotation, float dt, bool force = false)
		{
			if (item == null || !item.IsSpawned || item.NetworkManager == null)
			{
				return;
			}
			double num = PhysicsServerTime(item.NetworkManager) + (double)dt;
			int num2 = 4;
			ConveyorRideState candidate = default;
			bool flag = false;
			if (!force && published.Riding)
			{
				num2 = PublishReason(in published, num, position, velocity, rotation, Time.fixedDeltaTime);
				if (num2 < 0 && AlphaNetworking.On && (object)alphaSurface != null && (object)alphaSurface != alphaPublishedSurface && (object)alphaSurface != alphaCheckedSurface)
				{
					candidate = NextState(num, position, velocity, rotation);
					flag = true;
					if (!candidate.Path.IsSet)
					{
						alphaCheckedSurface = alphaSurface;
					}
					else if (AlphaBeltPaths.IsInsideSegment(in candidate.Path))
					{
						if (AlphaBeltPaths.Diverges(in published, in candidate, num))
						{
							num2 = 5;
						}
						else
						{
							alphaCheckedSurface = alphaSurface;
						}
					}
				}
				if (num2 < 0)
				{
					return;
				}
			}
			PublishReasons[num2]++;
			if (PublishSamples.Count < 400 && num2 < 4)
			{
				PublishSamples.Add(num2 + " err=" + (published.PositionAt(num, 3.0) - position).ToString("0.000") + " age=" + (num - published.Time).ToString("0.000") + " pv=" + published.Velocity.ToString("0.00") + " " + position.ToString("0.00") + " v=" + velocity.ToString("0.00") + " rot=" + rotation.eulerAngles.ToString("0") + " pred=" + published.RotationAt(num, 3.0).eulerAngles.ToString("0") + " turn=" + turnRate.ToString("0") + " pturn=" + published.TurnRate.ToString("0") + " belt=" + ((belt != null) ? belt.Tool.ToString() : "-") + " surf=" + ((lastSurface != null) ? lastSurface.name : "-"));
			}
			if (!flag)
			{
				candidate = NextState(num, position, velocity, rotation);
			}
			published = candidate;
			alphaPublishedSurface = (candidate.Path.IsSet ? alphaSurface : null);
			alphaCheckedSurface = null;
			AlphaBeltPaths.Note(in published);
			item.PublishConveyorRideServer(in published);
		}

		private ConveyorRideState NextState(double now, Vector3 position, Vector3 velocity, Quaternion rotation)
		{
			bool flag = velocity.sqrMagnitude > 0.0001f;
			ConveyorRideState next = new ConveyorRideState
			{
				Riding = true,
				Time = now,
				Position = position,
				Velocity = (flag ? velocity : Vector3.zero),
				Rotation = rotation,
				TurnRate = (flag ? turnRate : 0f),
				SpinRate = (flag ? spinRate : 0f)
			};
			if (AlphaNetworking.On && alphaSurface != null)
			{
				AlphaBeltPaths.DescribeServer(ref next, belt, alphaSurface, alphaSpeed, alphaCentering, AlphaAlignment, in published);
			}
			ConveyorRideRelay.Quantize(ref next);
			return next;
		}

		private void Update()
		{
			if (offsetFrame != Time.frameCount && !(item == null) && !(item.NetworkManager == null))
			{
				offsetFrame = Time.frameCount;
				if (item.IsServer && offsetReady)
				{
					ConveyorRideRelay.FlushServer(item.NetworkManager, Time.fixedTimeAsDouble + (double)Time.fixedDeltaTime + frameServerOffset, Active.Count > 0);
				}
				double num = item.NetworkManager.ServerTime.Time - Time.timeAsDouble;
				if (!offsetReady || Math.Abs(num - frameServerOffset) > 0.25)
				{
					frameServerOffset = num;
				}
				else
				{
					frameServerOffset += (num - frameServerOffset) * 0.05;
				}
				offsetReady = true;
			}
		}

		private static double PhysicsServerTime(NetworkManager manager)
		{
			if (!offsetReady)
			{
				return manager.ServerTime.Time;
			}
			return Time.fixedTimeAsDouble + frameServerOffset;
		}

		private void EndReplication()
		{
			bool num = published.Riding;
			published = default;
			alphaPublishedSurface = (alphaCheckedSurface = null);
			if (transformMuted)
			{
				NetworkTransformMute.Release(networkTransform, NetworkTransformMute.Owner.BeltRide);
			}
			transformMuted = false;
			if (num && !(item == null) && item.IsSpawned && !(item.NetworkManager == null))
			{
				HandheldItem handheldItem = item;
				ConveyorRideState state = new ConveyorRideState
				{
					Riding = false,
					Time = item.NetworkManager.ServerTime.Time
				};
				handheldItem.PublishConveyorRideServer(in state);
				if (networkTransform != null && networkTransform.IsSpawned)
				{
					networkTransform.Teleport(base.transform.position, base.transform.rotation, base.transform.localScale);
				}
			}
		}

		private bool HoldForProcessing()
		{
			if (processingOwner == null)
			{
				return false;
			}
			if (processingOwner.IsSpawned && processingOwner.ToolActive && processingOwner.HasPower && (processingOwner.Tool != HayTool.BalePress || HaystackDirector.InsideLoosePressIntake(processingOwner.transform, body.worldCenterOfMass)))
			{
				return true;
			}
			processingOwner = null;
			return false;
		}

		private Quaternion AlignBundle(Vector3 direction)
		{
			if (hay == null || !hay.IsBundle)
			{
				return body.rotation;
			}
			Vector3 direction2 = (hay.IsHayBale ? Vector3.Cross(direction, Vector3.up) : direction);
			Quaternion quaternion = ConveyorCargoStabilizer.BundleTransportRotation(body.rotation, direction2, Vector3.up, 300f * Time.fixedDeltaTime);
			if (Quaternion.Angle(body.rotation, quaternion) > 0.01f)
			{
				body.MoveRotation(quaternion);
			}
			return quaternion;
		}

		private float AllowedAdvance(Bounds bounds, Vector3 direction, float step)
		{
			blockedBy = null;
			Quaternion quaternion = Quaternion.LookRotation(direction, Vector3.up);
			Vector3 vector = quaternion * Vector3.right;
			Vector3 halfExtents = new Vector3((Mathf.Abs(vector.x) * bounds.extents.x + Mathf.Abs(vector.z) * bounds.extents.z) * 0.85f, bounds.extents.y * 0.7f, Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z);
			if (halfExtents.x < 0.02f || halfExtents.y < 0.02f || halfExtents.z < 0.02f)
			{
				return step;
			}
			int num = Physics.BoxCastNonAlloc(bounds.center + Vector3.up * (bounds.extents.y * 0.2f) - direction * 0.01f, halfExtents, direction, CastHits, quaternion, step + 0.04f + 0.01f, -1, QueryTriggerInteraction.Ignore);
			float num2 = step;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = CastHits[i];
				Rigidbody rigidbody = raycastHit.rigidbody;
				if (rigidbody == null || rigidbody == body || (raycastHit.distance <= 0f && !IsAhead(rigidbody, direction)) || (raycastHit.distance <= 0f && IsInside(bounds, raycastHit.collider.bounds)))
				{
					continue;
				}
				TrafficKind num3 = Classify(rigidbody, out var otherItem);
				bool flag = num3 == TrafficKind.Player;
				bool flag2 = num3 == TrafficKind.Cargo && otherItem != null && !(otherItem is HayInventoryWorldItem { ToolActive: not false }) && !otherItem.IsHeld;
				if ((!flag && !flag2) || (flag2 && IsGatheringInPress(rigidbody)) || (flag2 && IsLoneStrandCargo(rigidbody)))
				{
					continue;
				}
				Bounds bounds2 = raycastHit.collider.bounds;
				if (!(bounds2.max.y <= bounds.min.y + 0.06f) && !(bounds2.min.y >= bounds.max.y - 0.06f) && IsAhead(rigidbody, direction) && (!flag2 || !Active.TryGetValue(rigidbody, out var value) || !(value != null) || !value.riding || !(value.blockedBy == this) || GetInstanceID() >= value.GetInstanceID()))
				{
					float num4 = Mathf.Max(0f, raycastHit.distance - 0.01f - 0.04f);
					if (num4 < num2)
					{
						num2 = num4;
						blockedBy = ((flag2 && Active.TryGetValue(rigidbody, out var value2)) ? value2 : null);
					}
				}
			}
			return num2;
		}

		private static TrafficKind Classify(Rigidbody other, out HandheldItem otherItem)
		{
			if (Traffic.TryGetValue(other, out (TrafficKind, HandheldItem) value))
			{
				otherItem = value.Item2;
				return value.Item1;
			}
			if (Traffic.Count > 4096)
			{
				Traffic.Clear();
			}
			otherItem = other.GetComponentInParent<HandheldItem>();
			TrafficKind trafficKind = ((other.GetComponentInParent<PhysicsPlayerController>() != null) ? TrafficKind.Player : ((otherItem != null) ? TrafficKind.Cargo : TrafficKind.None));
			Traffic[other] = (trafficKind, otherItem);
			return trafficKind;
		}

		private static HayInventoryWorldItem DeckOwner(Collider collider)
		{
			if (DeckOwners.TryGetValue(collider, out var value))
			{
				return value;
			}
			if (DeckOwners.Count > 4096)
			{
				DeckOwners.Clear();
			}
			value = collider.GetComponentInParent<HayInventoryWorldItem>();
			DeckOwners[collider] = value;
			return value;
		}

		internal static bool IsInside(Bounds mine, Bounds other)
		{
			float num = Mathf.Min(mine.max.y, other.max.y) - Mathf.Max(mine.min.y, other.min.y);
			float num2 = Mathf.Min(mine.max.x, other.max.x) - Mathf.Max(mine.min.x, other.min.x);
			float num3 = Mathf.Min(mine.max.z, other.max.z) - Mathf.Max(mine.min.z, other.min.z);
			if (num > Mathf.Min(mine.size.y, other.size.y) * 0.5f && num2 > Mathf.Min(mine.size.x, other.size.x) * 0.5f)
			{
				return num3 > Mathf.Min(mine.size.z, other.size.z) * 0.5f;
			}
			return false;
		}

		private bool IsAhead(Rigidbody other, Vector3 direction)
		{
			return Vector3.Dot(other.worldCenterOfMass - body.worldCenterOfMass, direction) > 0.025f;
		}

		internal static bool IsMachineHousing(HayInventoryWorldItem owner, float surfaceY)
		{
			if (owner != null && owner.Tool != HayTool.BeltLift && FactoryCatalog.IsMachine(owner.Tool))
			{
				return surfaceY - owner.transform.position.y > 1f;
			}
			return false;
		}

		private bool ProbeSupport(Bounds bounds, out float surfaceY, out HayInventoryWorldItem deck, out ConveyorRider supportRider)
		{
			if (ProbeAt(bounds.center, bounds, out surfaceY, out deck, out supportRider))
			{
				return true;
			}
			for (int i = -1; i <= 1; i += 2)
			{
				for (int j = -1; j <= 1; j += 2)
				{
					Vector3 point = bounds.center + new Vector3(bounds.extents.x * (float)j * 0.8f, 0f, bounds.extents.z * (float)i * 0.8f);
					if (ProbeAt(point, bounds, out surfaceY, out deck, out supportRider))
					{
						return true;
					}
				}
			}
			return false;
		}

		private bool ProbeAt(Vector3 point, Bounds bounds, out float surfaceY, out HayInventoryWorldItem deck, out ConveyorRider supportRider)
		{
			surfaceY = 0f;
			deck = null;
			supportRider = null;
			float num = Mathf.Max(0f, bounds.min.y + 0.3f - point.y);
			float maxDistance = bounds.extents.y + 0.6f + num;
			int num2 = Physics.RaycastNonAlloc(point + Vector3.up * num, Vector3.down, ProbeHits, maxDistance, -1, QueryTriggerInteraction.Ignore);
			float num3 = float.PositiveInfinity;
			Collider collider = null;
			for (int i = 0; i < num2; i++)
			{
				RaycastHit raycastHit = ProbeHits[i];
				if (!(raycastHit.collider == null) && !(raycastHit.distance >= num3) && !(raycastHit.collider.attachedRigidbody == body) && !IsDrivenOver(raycastHit.collider) && !IsGatheringInPress(raycastHit.collider.attachedRigidbody) && (!IsRiding(raycastHit.collider.attachedRigidbody) || !IsInside(bounds, raycastHit.collider.bounds)))
				{
					num3 = raycastHit.distance;
					collider = raycastHit.collider;
					surfaceY = raycastHit.point.y;
				}
			}
			if (collider == null)
			{
				return false;
			}
			Rigidbody attachedRigidbody = collider.attachedRigidbody;
			if (attachedRigidbody != null && Active.TryGetValue(attachedRigidbody, out var value) && value != null && value.riding)
			{
				supportRider = value;
				return true;
			}
			HayInventoryWorldItem hayInventoryWorldItem = DeckOwner(collider);
			if (!ConveyorFlow.IsDeck(hayInventoryWorldItem) || IsMachineHousing(hayInventoryWorldItem, surfaceY))
			{
				return false;
			}
			deck = hayInventoryWorldItem;
			lastSurface = collider;
			return true;
		}

		internal static bool CarriesStack(Bounds support)
		{
			return support.size.y > 0.06f;
		}

		private static bool IsDrivenOver(Collider surface)
		{
			Rigidbody attachedRigidbody = surface.attachedRigidbody;
			if (attachedRigidbody == null || !Active.TryGetValue(attachedRigidbody, out var value) || value == null || !value.riding)
			{
				return false;
			}
			if (value.IsLoneStrand)
			{
				return true;
			}
			Bounds support = value.CargoBounds();
			support.Encapsulate(surface.bounds);
			return !CarriesStack(support);
		}

		private bool OverlapsRider()
		{
			Bounds bounds = CargoBounds();
			Vector3 halfExtents = bounds.extents * 0.8f;
			if (halfExtents.x < 0.01f || halfExtents.y < 0.01f || halfExtents.z < 0.01f)
			{
				return false;
			}
			int num = Physics.OverlapBoxNonAlloc(bounds.center, halfExtents, OverlapHits, Quaternion.identity, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Rigidbody attachedRigidbody = OverlapHits[i].attachedRigidbody;
				if (attachedRigidbody != null && attachedRigidbody != body && IsRiding(attachedRigidbody))
				{
					return true;
				}
			}
			return false;
		}

		private static Bounds Offset(Bounds bounds, Vector3 delta)
		{
			bounds.center += delta;
			return bounds;
		}

		private Bounds CargoBounds()
		{
			Bounds result = new Bounds(body.worldCenterOfMass, Vector3.zero);
			bool flag = false;
			if (colliders != null)
			{
				Collider[] array = colliders;
				foreach (Collider collider in array)
				{
					if (!(collider == null) && collider.enabled && !collider.isTrigger)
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
			}
			return result;
		}

		private bool StillOurs()
		{
			if (body == null || !body.isKinematic || !body.detectCollisions || item == null || !item.IsSpawned || !item.IsWorldPickup || item.IsHeld)
			{
				return false;
			}
			if (grabbable != null && grabbable.ActiveReservationCount > 0)
			{
				return false;
			}
			if (!(hay == null))
			{
				if (!hay.IsSecuredAsCargo && !hay.IsBalePhysicsStaged && !hay.IsCarriedByBird)
				{
					return hay.IsAvailableAsHandheld;
				}
				return false;
			}
			return true;
		}

		private void ReleaseToPhysics(Vector3 velocity)
		{
			bool num = riding && body != null && body.isKinematic;
			EndWithoutRestore();
			if (num)
			{
				body.isKinematic = false;
				body.linearVelocity = velocity;
				body.angularVelocity = Vector3.zero;
				body.WakeUp();
			}
		}

		private void EndWithoutRestore()
		{
			EndReplication();
			riding = false;
			processingOwner = null;
			blockedBy = null;
			belt = null;
			lastSurface = null;
			lastSpeed = 0f;
			memory.Clear();
			if (body != null)
			{
				Active.Remove(body);
			}
			base.enabled = false;
		}

		private void OnDisable()
		{
			if (riding)
			{
				ReleaseToPhysics(Vector3.zero);
			}
		}

		private void OnDestroy()
		{
			if (body != null && Active.TryGetValue(body, out var value) && value == this)
			{
				Active.Remove(body);
			}
		}
	}
}
