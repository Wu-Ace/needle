using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class ScorpionAgent : NetworkBehaviour
	{
		[Header("References")]
		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private GrabbableBody grabbable;

		[SerializeField]
		private Transform visual;

		[Header("Hunt")]
		[Tooltip("Crew within this range are hunted; there is no neutral state.")]
		[SerializeField]
		[Min(0f)]
		private float aggroRadius = 9f;

		[SerializeField]
		[Min(0.1f)]
		private float wanderSpeed = 1.1f;

		[SerializeField]
		[Min(0.1f)]
		private float chaseSpeed = 3.1f;

		[SerializeField]
		[Min(0.1f)]
		private float turnDegreesPerSecond = 300f;

		[Tooltip("Never hunts further than this from where it was released.")]
		[SerializeField]
		[Min(1f)]
		private float homeRadius = 24f;

		[SerializeField]
		[Min(0.5f)]
		private float wanderRadius = 5f;

		[Header("Sting")]
		[SerializeField]
		[Min(0.1f)]
		private float stingRange = 1.05f;

		[SerializeField]
		[Min(1f)]
		private int stingDamage = 14;

		[Tooltip("Every few seconds, per playtest - including while it is being carried.")]
		[SerializeField]
		[Min(0.1f)]
		private float stingCooldownSeconds = 3f;

		[Tooltip("Horizontal shove from a sting. Strong enough to sell the hit without launching the crew.")]
		[SerializeField]
		[Min(0f)]
		private float stingHorizontalImpulse = 24f;

		[Tooltip("Small hop paired with the sting shove; kept low so it does not add fall damage.")]
		[SerializeField]
		[Min(0f)]
		private float stingVerticalImpulse = 5.5f;

		[Header("Death")]
		[Tooltip("An impact this fast kills it. Low enough that a genuine carried slam registers; walking speed still does not.")]
		[SerializeField]
		[Min(1f)]
		private float killImpactSpeed = 4.5f;

		[SerializeField]
		[Min(1f)]
		private float corpseSeconds = 30f;

		private readonly NetworkVariable<bool> networkDead = new NetworkVariable<bool>(value: false);

		private Vector3 homePosition;

		private Vector3 serverWanderTarget;

		private System.Random serverRandom;

		private float serverNextStingTime;

		private double serverDeathTime;

		private bool serverWasHeld;

		private float visualPhase;

		private Vector3 lastPresentationPosition;

		public bool IsDead => networkDead.Value;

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
		}

		public override void OnNetworkSpawn()
		{
			NetworkVariable<bool> networkVariable = networkDead;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDeadChanged));
			lastPresentationPosition = base.transform.position;
			if (base.IsServer)
			{
				if (homePosition == Vector3.zero)
				{
					homePosition = base.transform.position;
				}
				if (serverRandom == null)
				{
					serverRandom = new System.Random((int)base.NetworkObjectId * 486187739);
				}
				ChooseWanderTargetServer();
			}
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<bool> networkVariable = networkDead;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDeadChanged));
		}

		private void HandleDeadChanged(bool previous, bool current)
		{
			if (!(!current | previous))
			{
				HurtBurst.Emit(base.transform.position + Vector3.up * 0.15f, 0.55f);
				GetComponent<CritterLiveliness>()?.SetLively(lively: false);
			}
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || !base.IsServer || body == null)
			{
				return;
			}
			if (networkDead.Value)
			{
				TickCorpseServer();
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
				BiteWhateverIsInReachServer();
				return;
			}
			CritterSurfaceLocomotion.RecoverFreedBodyServer(body);
			if (!CritterSurfaceLocomotion.IsFalling(body))
			{
				bool flag2 = TryFindPreyServer(out var preyPosition, out var prey);
				Vector3 vector = (flag2 ? preyPosition : serverWanderTarget) - body.position;
				vector.y = 0f;
				if (!flag2 && vector.sqrMagnitude < 0.09f)
				{
					ChooseWanderTargetServer();
					return;
				}
				if (flag2 && vector.magnitude <= stingRange)
				{
					TryStingServer(prey);
					return;
				}
				Vector3 vector2 = CritterSteering.SteerAroundObstacles(body, vector.normalized, 1.1f, 0.16f);
				Quaternion to = Quaternion.LookRotation(vector2, Vector3.up);
				body.MoveRotation(Quaternion.RotateTowards(body.rotation, to, turnDegreesPerSecond * Time.fixedDeltaTime));
				float speed = (flag2 ? chaseSpeed : wanderSpeed);
				CritterSurfaceLocomotion.DriveAlongSurfaceServer(body, vector2, speed);
			}
		}

		private void TickCorpseServer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null))
			{
				if (grabbable != null && grabbable.HasAnyReservation)
				{
					serverDeathTime = singleton.ServerTime.Time;
				}
				else if (!(singleton.ServerTime.Time < serverDeathTime + (double)corpseSeconds))
				{
					RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
				}
			}
		}

		private void TryStingServer(PlayerVitals prey)
		{
			if (prey == null)
			{
				return;
			}
			float time = Time.time;
			if (!(time < serverNextStingTime))
			{
				serverNextStingTime = time + stingCooldownSeconds;
				prey.ApplyDamageServer(stingDamage, body.position);
				PhysicsPlayerController component = prey.GetComponent<PhysicsPlayerController>();
				if (component != null)
				{
					Vector3 vector = component.transform.position - body.position;
					vector.y = 0f;
					vector = ((vector.sqrMagnitude > 0.0001f) ? vector.normalized : (-component.transform.forward));
					component.ServerCommandImpulse(vector * stingHorizontalImpulse + Vector3.up * stingVerticalImpulse);
				}
			}
		}

		private void BiteWhateverIsInReachServer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening)
			{
				return;
			}
			float num = stingRange * stingRange * 4f;
			PlayerVitals prey = null;
			foreach (NetworkClient connectedClients in singleton.ConnectedClientsList)
			{
				NetworkObject networkObject = connectedClients?.PlayerObject;
				if (networkObject == null)
				{
					continue;
				}
				PlayerVitals component = networkObject.GetComponent<PlayerVitals>();
				if (!(component == null) && !component.IsDowned)
				{
					float sqrMagnitude = (networkObject.transform.position - body.position).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						num = sqrMagnitude;
						prey = component;
					}
				}
			}
			TryStingServer(prey);
		}

		private bool TryFindPreyServer(out Vector3 preyPosition, out PlayerVitals prey)
		{
			preyPosition = default;
			prey = null;
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening)
			{
				return false;
			}
			float num = aggroRadius * aggroRadius;
			foreach (NetworkClient connectedClients in singleton.ConnectedClientsList)
			{
				NetworkObject networkObject = connectedClients?.PlayerObject;
				if (networkObject == null)
				{
					continue;
				}
				PlayerVitals component = networkObject.GetComponent<PlayerVitals>();
				if (component == null || component.IsDowned)
				{
					continue;
				}
				Vector3 position = networkObject.transform.position;
				Vector3 vector = position - homePosition;
				vector.y = 0f;
				if (!(vector.sqrMagnitude > homeRadius * homeRadius))
				{
					Vector3 vector2 = position - body.position;
					vector2.y = 0f;
					float sqrMagnitude = vector2.sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						num = sqrMagnitude;
						preyPosition = position;
						prey = component;
					}
				}
			}
			return prey != null;
		}

		private void ChooseWanderTargetServer()
		{
			float f = (float)serverRandom.NextDouble() * MathF.PI * 2f;
			float num = 1f + (float)serverRandom.NextDouble() * wanderRadius;
			Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num;
			Vector3 vector2 = homePosition + vector;
			vector2.y = body.position.y;
			serverWanderTarget = vector2;
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (base.IsSpawned && base.IsServer && !networkDead.Value && !(collision.relativeVelocity.magnitude < killImpactSpeed))
			{
				KillServer();
			}
		}

		private void KillServer()
		{
			networkDead.Value = true;
			serverDeathTime = ((NetworkManager.Singleton != null) ? NetworkManager.Singleton.ServerTime.Time : 0.0);
			body.constraints = RigidbodyConstraints.None;
			CritterSurfaceLocomotion.RestoreGravity(body);
		}

		private void Update()
		{
			if (!(visual == null))
			{
				Vector3 position = base.transform.position;
				float deltaTime = Time.deltaTime;
				float num = ((deltaTime > 0f) ? ((position - lastPresentationPosition).magnitude / deltaTime) : 0f);
				lastPresentationPosition = position;
				if (networkDead.Value)
				{
					visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.Euler(0f, 0f, 180f), 1f - Mathf.Exp(-8f * deltaTime));
					return;
				}
				visualPhase += deltaTime * Mathf.Lerp(6f, 16f, Mathf.Clamp01(num / 3f));
				float y = Mathf.Abs(Mathf.Sin(visualPhase)) * 0.02f * Mathf.Clamp01(num / 0.6f);
				visual.localPosition = new Vector3(0f, y, 0f);
				visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.identity, 1f - Mathf.Exp(-10f * deltaTime));
			}
		}

		protected override void __initializeVariables()
		{
			if (networkDead == null)
			{
				throw new Exception("ScorpionAgent.networkDead cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDead.Initialize(this);
			__nameNetworkVariable(networkDead, "networkDead");
			NetworkVariableFields.Add(networkDead);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "ScorpionAgent";
		}
	}
}
