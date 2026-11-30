using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class AntAgent : NetworkBehaviour
	{
		private enum AntPhase : byte
		{
			Pursue = 0,
			Return = 1
		}

		[Header("References")]
		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private GrabbableBody grabbable;

		[SerializeField]
		private Transform visual;

		[Header("Pursuit")]
		[SerializeField]
		[Min(0.1f)]
		private float moveSpeed = 1.4f;

		[SerializeField]
		[Min(1f)]
		private float turnDegreesPerSecond = 420f;

		[Tooltip("Seconds between nearest-player comparisons. The tracked target still moves every physics tick.")]
		[SerializeField]
		[Min(0.05f)]
		private float targetRefreshSeconds = 0.28f;

		[Tooltip("A different player must be this many metres closer before the ant switches targets.")]
		[SerializeField]
		[Min(0f)]
		private float targetSwitchAdvantage = 2.5f;

		[Tooltip("Past this distance the current target loses its sticky preference when another player is available.")]
		[SerializeField]
		[Min(1f)]
		private float targetAbandonDistance = 28f;

		[Header("Bite")]
		[SerializeField]
		[Min(0.2f)]
		private float biteRange = 1.1f;

		[SerializeField]
		[Min(0.2f)]
		private float biteCooldownSeconds = 2.4f;

		[SerializeField]
		[Min(0f)]
		private int biteDamage = 3;

		[Header("Death")]
		[Tooltip("A crew member moving at least this fast squashes ants they touch.")]
		[SerializeField]
		[Min(0f)]
		private float squashSpeed = 1.2f;

		[Tooltip("Any impact this fast kills it - a slam, a throw, a dropped crate.")]
		[SerializeField]
		[Min(1f)]
		private float killImpactSpeed = 4.5f;

		private AntColony colony;

		private Vector3 homePosition;

		private Vector3 pursuitOffset;

		private AntPhase phase;

		private NetworkObject serverTargetPlayer;

		private ulong serverTargetClientId = ulong.MaxValue;

		private float nextTargetRefreshTime;

		private float serverNextBiteTime;

		private bool serverWasHeld;

		private float visualPhase;

		public void ConfigureServer(AntColony owner, Vector3 home, int seed)
		{
			colony = owner;
			homePosition = home;
			float f = Mathf.Repeat((float)seed * 0.000137f, 1f) * MathF.PI * 2f;
			float num = 0.15f + Mathf.Repeat((float)seed * 7.1E-05f, 1f) * 0.35f;
			pursuitOffset = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num;
		}

		public void RecallServer()
		{
			if (base.IsServer)
			{
				phase = AntPhase.Return;
				serverTargetPlayer = null;
				serverTargetClientId = ulong.MaxValue;
			}
		}

		private void Awake()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (grabbable == null)
			{
				grabbable = GetComponent<GrabbableBody>();
			}
			if (visual == null && base.transform.childCount > 0)
			{
				visual = base.transform.GetChild(0);
			}
		}

		public override void OnNetworkDespawn()
		{
			HurtBurst.Emit(base.transform.position + Vector3.up * 0.05f, 0.25f);
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || !base.IsServer || body == null)
			{
				return;
			}
			bool flag = grabbable != null && grabbable.HasAnyReservation;
			if (flag != serverWasHeld)
			{
				serverWasHeld = flag;
				body.constraints = ((!flag) ? ((RigidbodyConstraints)80) : RigidbodyConstraints.None);
				if (flag)
				{
					CritterSurfaceLocomotion.RestoreGravity(body);
				}
				else
				{
					body.angularVelocity = Vector3.zero;
					body.MoveRotation(Quaternion.Euler(0f, body.rotation.eulerAngles.y, 0f));
				}
			}
			if (flag)
			{
				return;
			}
			CritterSurfaceLocomotion.RecoverFreedBodyServer(body);
			if (CritterSurfaceLocomotion.IsFalling(body))
			{
				return;
			}
			Vector3 vector;
			if (phase == AntPhase.Return)
			{
				vector = homePosition;
				Vector3 vector2 = vector - body.position;
				vector2.y = 0f;
				if (vector2.sqrMagnitude < 0.36f)
				{
					RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
					return;
				}
			}
			else
			{
				if (!TryResolvePlayerTargetServer(out var target))
				{
					CritterSurfaceLocomotion.DriveAlongSurfaceServer(body, Vector3.zero, 0f);
					return;
				}
				TryBiteTargetServer(target);
				vector = target.transform.position + pursuitOffset;
			}
			Vector3 desiredDirection = vector - body.position;
			desiredDirection.y = 0f;
			if (desiredDirection.sqrMagnitude < 0.04f)
			{
				CritterSurfaceLocomotion.DriveAlongSurfaceServer(body, Vector3.zero, 0f);
				return;
			}
			desiredDirection.Normalize();
			desiredDirection = CritterSteering.SteerAroundObstacles(body, desiredDirection, 0.6f, 0.08f);
			Quaternion to = Quaternion.LookRotation(desiredDirection, Vector3.up);
			body.MoveRotation(Quaternion.RotateTowards(body.rotation, to, turnDegreesPerSecond * Time.fixedDeltaTime));
			CritterSurfaceLocomotion.DriveAlongSurfaceServer(body, desiredDirection, moveSpeed);
		}

		private bool TryResolvePlayerTargetServer(out NetworkObject target)
		{
			target = null;
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening)
			{
				return false;
			}
			bool flag = IsLivingPlayer(serverTargetPlayer) && serverTargetPlayer.OwnerClientId == serverTargetClientId;
			if (!flag || Time.time >= nextTargetRefreshTime)
			{
				nextTargetRefreshTime = Time.time + targetRefreshSeconds;
				NetworkObject networkObject = null;
				float num = float.PositiveInfinity;
				NetworkObject networkObject2 = (flag ? serverTargetPlayer : null);
				float f = ((networkObject2 != null) ? HorizontalDistanceSq(networkObject2.transform.position, body.position) : float.PositiveInfinity);
				foreach (NetworkClient connectedClients in singleton.ConnectedClientsList)
				{
					NetworkObject networkObject3 = connectedClients?.PlayerObject;
					if (IsLivingPlayer(networkObject3))
					{
						float num2 = HorizontalDistanceSq(networkObject3.transform.position, body.position);
						if (!(num2 >= num))
						{
							networkObject = networkObject3;
							num = num2;
						}
					}
				}
				if (networkObject2 == null)
				{
					SetTarget(networkObject);
				}
				else if (networkObject != null && networkObject != networkObject2)
				{
					float num3 = Mathf.Sqrt(f);
					float num4 = Mathf.Sqrt(num);
					if (num3 > targetAbandonDistance || num4 + targetSwitchAdvantage < num3)
					{
						SetTarget(networkObject);
					}
				}
			}
			target = (IsLivingPlayer(serverTargetPlayer) ? serverTargetPlayer : null);
			if (target != null)
			{
				return true;
			}
			serverTargetClientId = ulong.MaxValue;
			return false;
		}

		private void SetTarget(NetworkObject target)
		{
			serverTargetPlayer = target;
			serverTargetClientId = ((target != null) ? target.OwnerClientId : ulong.MaxValue);
		}

		private static bool IsLivingPlayer(NetworkObject candidate)
		{
			if (candidate == null || !candidate.IsSpawned)
			{
				return false;
			}
			PlayerVitals component = candidate.GetComponent<PlayerVitals>();
			if (component != null)
			{
				return !component.IsDowned;
			}
			return false;
		}

		private static float HorizontalDistanceSq(Vector3 a, Vector3 b)
		{
			Vector3 vector = a - b;
			vector.y = 0f;
			return vector.sqrMagnitude;
		}

		private void TryBiteTargetServer(NetworkObject playerObject)
		{
			float time = Time.time;
			if (time < serverNextBiteTime || !IsLivingPlayer(playerObject))
			{
				return;
			}
			Vector3 vector = playerObject.transform.position - body.position;
			vector.y = 0f;
			if (!(vector.sqrMagnitude > biteRange * biteRange))
			{
				PlayerVitals component = playerObject.GetComponent<PlayerVitals>();
				serverNextBiteTime = time + biteCooldownSeconds;
				component.ApplyDamageServer(biteDamage, body.position);
				PhysicsPlayerController component2 = playerObject.GetComponent<PhysicsPlayerController>();
				if (!(component2 == null))
				{
					Vector3 vector2 = ((vector.sqrMagnitude > 0.0001f) ? vector.normalized : (-playerObject.transform.forward));
					component2.ServerCommandImpulse(vector2 * 6.5f + Vector3.up * 3f);
				}
			}
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (base.IsSpawned && base.IsServer)
			{
				if (collision.relativeVelocity.magnitude >= killImpactSpeed)
				{
					colony?.NotifyAntSquashedServer(base.transform.position);
					RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
				}
				else
				{
					TrySquashByContactServer(collision.collider);
				}
			}
		}

		private void OnCollisionStay(Collision collision)
		{
			if (base.IsSpawned && base.IsServer)
			{
				TrySquashByContactServer(collision.collider);
			}
		}

		private void TrySquashByContactServer(Collider other)
		{
			if (other == null)
			{
				return;
			}
			Rigidbody attachedRigidbody = other.attachedRigidbody;
			if (!(attachedRigidbody == null))
			{
				PhysicsPlayerController component = attachedRigidbody.GetComponent<PhysicsPlayerController>();
				if (!(component == null) && component.IsSpawned && !(component.ServerObservedVelocity.magnitude < squashSpeed))
				{
					colony?.NotifyAntSquashedServer(base.transform.position);
					RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
				}
			}
		}

		private void Update()
		{
			if (!(visual == null))
			{
				visualPhase += Time.deltaTime * 22f;
				Vector3 localPosition = visual.localPosition;
				localPosition.y = Mathf.Abs(Mathf.Sin(visualPhase)) * 0.012f;
				visual.localPosition = localPosition;
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "AntAgent";
		}
	}
}
