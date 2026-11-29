using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class CritterAgent : NetworkBehaviour
	{
		[Header("References")]
		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private GrabbableBody grabbable;

		[SerializeField]
		private Transform visual;

		[Header("Wander")]
		[SerializeField]
		[Min(0.1f)]
		private float moveSpeed = 1.1f;

		[SerializeField]
		[Min(0.1f)]
		private float turnDegreesPerSecond = 320f;

		[Tooltip("How far a single wander leg can travel.")]
		[SerializeField]
		[Min(0.5f)]
		private float wanderRadius = 6f;

		[SerializeField]
		[Min(0f)]
		private float minimumPauseSeconds = 0.6f;

		[SerializeField]
		[Min(0f)]
		private float maximumPauseSeconds = 2.8f;

		[Tooltip("Never strays further than this from where it was released.")]
		[SerializeField]
		[Min(1f)]
		private float homeRadius = 18f;

		[Header("Death")]
		[Tooltip("An impact this fast squashes it - a slam, a throw, a falling crate.")]
		[SerializeField]
		[Min(1f)]
		private float killImpactSpeed = 4.5f;

		[Header("Presentation")]
		[SerializeField]
		[Min(0f)]
		private float bobHeight = 0.035f;

		[SerializeField]
		[Min(0f)]
		private float bobRate = 9f;

		private Vector3 homePosition;

		private Vector3 serverTarget;

		private float serverPauseRemaining;

		private System.Random serverRandom;

		private bool serverPrimed;

		private bool serverWasHeld;

		private float visualPhase;

		private Vector3 visualRestLocalPosition;

		private Vector3 lastPresentationPosition;

		private readonly List<PhysicsPlayerController> seekPlayers = new List<PhysicsPlayerController>(6);

		private readonly List<StackLoadTransfer> seekProps = new List<StackLoadTransfer>(32);

		private float nextSeekScanTime;

		private Transform seekTarget;

		public void ConfigureServer(Vector3 home, int seed)
		{
			homePosition = home;
			serverRandom = new System.Random(seed);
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
			if (visual != null)
			{
				visualRestLocalPosition = visual.localPosition;
			}
		}

		public override void OnNetworkSpawn()
		{
			lastPresentationPosition = base.transform.position;
			if (base.IsServer)
			{
				if (homePosition == Vector3.zero)
				{
					homePosition = base.transform.position;
				}
				if (serverRandom == null)
				{
					serverRandom = new System.Random(((int)base.NetworkObjectId * 2654435761u).GetHashCode());
				}
				ChooseTargetServer();
				serverPrimed = true;
			}
		}

		public override void OnNetworkDespawn()
		{
			HurtBurst.Emit(base.transform.position + Vector3.up * 0.08f, 0.3f);
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || !base.IsServer || !serverPrimed || body == null)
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
			if (serverPauseRemaining > 0f)
			{
				serverPauseRemaining -= Time.fixedDeltaTime;
				CritterSurfaceLocomotion.DriveAlongSurfaceServer(body, Vector3.zero, 0f);
				return;
			}
			RefreshSeekTargetServer();
			Vector3 obj = ((seekTarget != null) ? seekTarget.position : serverTarget);
			float num = ((seekTarget != null) ? 1.3f : 0.09f);
			Vector3 vector = obj - body.position;
			vector.y = 0f;
			if (vector.sqrMagnitude < num)
			{
				serverPauseRemaining = Mathf.Lerp(minimumPauseSeconds, maximumPauseSeconds, (float)serverRandom.NextDouble());
				ChooseTargetServer();
				return;
			}
			Vector3 vector2 = CritterSteering.SteerAroundObstacles(body, vector.normalized, 0.9f, 0.13f);
			Quaternion to = Quaternion.LookRotation(vector2, Vector3.up);
			body.MoveRotation(Quaternion.RotateTowards(body.rotation, to, turnDegreesPerSecond * Time.fixedDeltaTime));
			CritterSurfaceLocomotion.DriveAlongSurfaceServer(body, vector2, moveSpeed);
		}

		private void RefreshSeekTargetServer()
		{
			if (Time.time < nextSeekScanTime)
			{
				return;
			}
			nextSeekScanTime = Time.time + 1.4f;
			seekTarget = null;
			float num = 144f;
			PhysicsPlayerController.CopySpawnedPlayers(seekPlayers);
			for (int i = 0; i < seekPlayers.Count; i++)
			{
				PhysicsPlayerController physicsPlayerController = seekPlayers[i];
				if (!(physicsPlayerController == null))
				{
					float sqrMagnitude = (physicsPlayerController.transform.position - body.position).sqrMagnitude;
					if (sqrMagnitude < num)
					{
						num = sqrMagnitude;
						seekTarget = physicsPlayerController.transform;
					}
				}
			}
			if (seekTarget != null)
			{
				return;
			}
			num = 81f;
			StackLoadCoordinator.CopyRegistered(seekProps);
			for (int j = 0; j < seekProps.Count; j++)
			{
				StackLoadTransfer stackLoadTransfer = seekProps[j];
				if (!(stackLoadTransfer == null))
				{
					float sqrMagnitude2 = (stackLoadTransfer.transform.position - body.position).sqrMagnitude;
					if (sqrMagnitude2 < num)
					{
						num = sqrMagnitude2;
						seekTarget = stackLoadTransfer.transform;
					}
				}
			}
		}

		private void ChooseTargetServer()
		{
			float f = (float)serverRandom.NextDouble() * MathF.PI * 2f;
			float num = 1.5f + (float)serverRandom.NextDouble() * wanderRadius;
			Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num;
			Vector3 vector2 = ClampToHome(body.position + vector);
			vector2.y = body.position.y;
			serverTarget = vector2;
		}

		private Vector3 ClampToHome(Vector3 candidate)
		{
			Vector3 vector = candidate - homePosition;
			vector.y = 0f;
			if (vector.sqrMagnitude > homeRadius * homeRadius)
			{
				candidate = homePosition + vector.normalized * homeRadius;
			}
			return candidate;
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (base.IsSpawned && base.IsServer && !(collision.relativeVelocity.magnitude < killImpactSpeed))
			{
				RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
			}
		}

		private void Update()
		{
			if (!(visual == null))
			{
				Vector3 position = base.transform.position;
				float deltaTime = Time.deltaTime;
				float num = ((deltaTime > 0f) ? ((position - lastPresentationPosition).magnitude / deltaTime) : 0f);
				lastPresentationPosition = position;
				visualPhase += deltaTime * bobRate * Mathf.Lerp(0.4f, 1.6f, Mathf.Clamp01(num / 1.2f));
				Vector3 localPosition = visualRestLocalPosition;
				localPosition.y += Mathf.Abs(Mathf.Sin(visualPhase)) * bobHeight * Mathf.Clamp01(num / 0.4f + 0.2f);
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
			return "CritterAgent";
		}
	}
}
