using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[RequireComponent(typeof(Rigidbody), typeof(SphereCollider), typeof(NetworkObject))]
	public sealed class HaySoccerBall : NetworkBehaviour
	{
		[SerializeField]
		[Min(5f)]
		private float recoveryDistance = 20f;

		[SerializeField]
		private Transform goalA;

		[SerializeField]
		private Transform goalB;

		private Rigidbody body;

		private Vector3 home;

		private Quaternion homeRotation;

		private float resetAt = -1f;

		private float nextKick;

		private float groundedUntil;

		private ulong lastKicker = ulong.MaxValue;

		public Vector3 PreviousPosition { get; private set; }

		public float Radius => GetComponent<SphereCollider>().radius * Mathf.Max(base.transform.lossyScale.x, base.transform.lossyScale.y, base.transform.lossyScale.z);

		private void Awake()
		{
			body = GetComponent<Rigidbody>();
			body.linearDamping = 0.65f;
			body.angularDamping = 0.8f;
			home = base.transform.position;
			homeRotation = base.transform.rotation;
			PreviousPosition = home;
			if ((goalA == null || goalB == null) && base.transform.parent != null)
			{
				HaySoccerGoal[] componentsInChildren = base.transform.parent.GetComponentsInChildren<HaySoccerGoal>(includeInactive: true);
				if (componentsInChildren.Length >= 2)
				{
					goalA = componentsInChildren[0].transform;
					goalB = componentsInChildren[1].transform;
				}
			}
			if (goalA != null && goalB != null)
			{
				HaySoccerPitch.Create(goalA, goalB);
			}
		}

		internal static float RecoveryRadius(float configured, Vector3 a, Vector3 b)
		{
			return Mathf.Max(configured, Vector3.Distance(a, b) * 0.5f + 8f);
		}

		private Vector3 ResolveHome()
		{
			if (goalA == null || goalB == null)
			{
				return home;
			}
			Vector3 vector = (goalA.position + goalB.position) * 0.5f;
			if (HaystackDirector.TrySampleRescueTerrain(vector, out var ground, requireFlat: false))
			{
				vector = ground;
			}
			return vector + Vector3.up * (Radius + 0.04f);
		}

		private void FixedUpdate()
		{
			if (base.IsSpawned && base.IsServer)
			{
				if (goalA != null)
				{
					goalA.GetComponent<HaySoccerGoal>()?.CheckBall(this);
				}
				if (goalB != null)
				{
					goalB.GetComponent<HaySoccerGoal>()?.CheckBall(this);
				}
				Vector3 vector = ((goalA != null && goalB != null) ? ((goalA.position + goalB.position) * 0.5f) : home);
				float num = ((goalA != null && goalB != null) ? RecoveryRadius(recoveryDistance, goalA.position, goalB.position) : recoveryDistance);
				if ((resetAt >= 0f && Time.time >= resetAt) || (body.position - vector).sqrMagnitude > num * num || body.position.y < vector.y - 8f)
				{
					ReturnHome();
				}
				Vector3 linearVelocity = body.linearVelocity;
				if (Time.time <= groundedUntil)
				{
					Vector3 vector2 = Vector3.ProjectOnPlane(linearVelocity, Vector3.up);
					linearVelocity += Vector3.MoveTowards(vector2, Vector3.zero, 2.5f * Time.fixedDeltaTime) - vector2;
				}
				body.linearVelocity = Vector3.ClampMagnitude(linearVelocity, 5f);
				PreviousPosition = body.position;
			}
		}

		private void OnCollisionStay(Collision collision)
		{
			if (!base.IsSpawned || !base.IsServer)
			{
				return;
			}
			for (int i = 0; i < collision.contactCount; i++)
			{
				if (collision.GetContact(i).normal.y > 0.55f)
				{
					groundedUntil = Time.time + Time.fixedDeltaTime * 2f;
				}
			}
			if (resetAt >= 0f || Time.time < nextKick)
			{
				return;
			}
			PhysicsPlayerController componentInParent = collision.collider.GetComponentInParent<PhysicsPlayerController>();
			if (!(componentInParent == null))
			{
				lastKicker = componentInParent.OwnerClientId;
				Vector3 normalized = Vector3.ProjectOnPlane(body.position - componentInParent.transform.position, Vector3.up).normalized;
				float num = Vector3.Dot(componentInParent.ServerObservedVelocity, normalized);
				if (!(num < 0.35f))
				{
					float num2 = Mathf.Min(3.5f, num * 0.55f);
					float num3 = Mathf.Max(0f, num2 - Vector3.Dot(body.linearVelocity, normalized));
					body.AddForce(normalized * num3 * body.mass, ForceMode.Impulse);
					nextKick = Time.time + 0.35f;
				}
			}
		}

		public bool TryScore(Vector3 celebrationPosition)
		{
			if (!base.IsSpawned || !base.IsServer || resetAt >= 0f)
			{
				return false;
			}
			resetAt = Time.time + 1.75f;
			CelebrateRpc(celebrationPosition);
			return true;
		}

		private void ReturnHome()
		{
			home = ResolveHome();
			body.linearVelocity = Vector3.zero;
			body.angularVelocity = Vector3.zero;
			body.position = home;
			body.rotation = homeRotation;
			GetComponent<NetworkTransform>().Teleport(home, homeRotation, base.transform.localScale);
			PreviousPosition = home;
			resetAt = -1f;
			nextKick = Time.time + 0.25f;
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void CelebrateRpc(Vector3 position)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Server
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(3668079545u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in position);
				__endSendRpc(ref bufferWriter, 3668079545u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			GameObject gameObject = global::RecoveryArt.LoadModel("VFX/Special/SkinRedeemConfetti");
			if (!(gameObject == null))
			{
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.ConfettiBurst, position, 1f, 0.8f);
				GameObject gameObject2 = Object.Instantiate(gameObject, position, Quaternion.identity);
				gameObject2.transform.localScale *= 2f;
				float num = 3f;
				ParticleSystem[] componentsInChildren = gameObject2.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
				foreach (ParticleSystem obj in componentsInChildren)
				{
					ParticleSystem.MainModule main = obj.main;
					main.scalingMode = ParticleSystemScalingMode.Hierarchy;
					num = Mathf.Max(num, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax + 0.5f);
					obj.Play(withChildren: false);
				}
				Object.Destroy(gameObject2, num);
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3668079545u, __rpc_handler_3668079545, "CelebrateRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3668079545(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				((HaySoccerBall)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HaySoccerBall)target).CelebrateRpc(value);
				((HaySoccerBall)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "HaySoccerBall";
		}
	}
}
