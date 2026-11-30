using System;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BasketballItem : ChargedBuriedFindItem
	{
		public const float Radius = 0.3f;

		private readonly NetworkVariable<bool> inFlight = new NetworkVariable<bool>(value: false);

		private readonly RaycastHit[] aimHits = new RaycastHit[64];

		private TrailRenderer trail;

		private Material trailMaterial;

		private Vector3 previousPosition;

		private float nextScore;

		private float groundContactUntil = -1f;

		private Vector3 groundNormal = Vector3.up;

		private float nextBounceSound;

		private uint serverShotSequence;

		protected override GameplaySfxEvent? DropSoundEvent => null;

		private static AudioClip[] BounceBank => AuthoredClipSfx.Bank("Audio/Items", "BasketballBounce1", "BasketballBounce2", "BasketballBounce3", "BasketballBounce4", "BasketballBounce5");

		private static AudioClip[] NetBank => AuthoredClipSfx.Bank("Audio/Items", "BasketballIntoNet1", "BasketballIntoNet2");

		internal void ReturnToCourtServer(Pose pose)
		{
			if (base.IsServer && base.IsSpawned && !base.IsHeld && !base.InventoryStowed)
			{
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
				base.Body.position = pose.position;
				base.Body.rotation = pose.rotation;
				GetComponent<NetworkTransform>().Teleport(pose.position, pose.rotation, base.transform.localScale);
				previousPosition = pose.position;
				inFlight.Value = false;
				ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, 0uL);
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			previousPosition = base.transform.position;
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (!base.IsHeld && !base.InventoryStowed && !base.Body.isKinematic && Time.fixedTime <= groundContactUntil)
			{
				Vector3 vector = Vector3.ProjectOnPlane(base.Body.linearVelocity, groundNormal);
				base.Body.linearVelocity += Vector3.MoveTowards(vector, Vector3.zero, 4f * Time.fixedDeltaTime) - vector;
				base.Body.angularVelocity = Vector3.MoveTowards(base.Body.angularVelocity, Vector3.zero, 12f * Time.fixedDeltaTime);
			}
			Vector3 position = base.Body.position;
			if (!base.IsHeld && !base.InventoryStowed && Time.time >= nextScore)
			{
				foreach (BasketballHoop item in BasketballHoop.Active)
				{
					if (BasketballHoop.CrossedRim(previousPosition, position, item.transform.position, item.Radius))
					{
						nextScore = Time.time + 1f;
						CelebrateRpc(item.transform.position);
						HaystackDirector.ActiveServerDirector?.AwardAchievementServer(base.LastThrowerClientIdServer, NeedleAchievement.Basketball);
						break;
					}
				}
			}
			previousPosition = position;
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
				FastBufferWriter bufferWriter = __beginSendRpc(2647927385u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in position);
				__endSendRpc(ref bufferWriter, 2647927385u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			GameObject gameObject = global::RecoveryArt.LoadModel("VFX/Special/SkinRedeemConfetti");
			if (!(gameObject == null))
			{
				GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, position, Quaternion.identity);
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
				AuthoredClipSfx.PlayAt(AuthoredClipSfx.Pick(NetBank), position, 1f, 1f, 2f, 40f);
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.ConfettiBurst, position, 1f, 0.5f);
				UnityEngine.Object.Destroy(gameObject2, num);
			}
		}

		public static Vector3 ArcVelocity(Vector3 origin, Vector3 target, float charge, float gravity)
		{
			gravity = Mathf.Max(0.1f, gravity);
			float magnitude = Vector3.ProjectOnPlane(target - origin, Vector3.up).magnitude;
			float num = Mathf.Max(origin.y, target.y) + Mathf.Lerp(0.9f, 2f, Mathf.Clamp01(charge)) + magnitude * 0.08f;
			float num2 = Mathf.Sqrt(2f * (num - origin.y) / gravity);
			float num3 = Mathf.Sqrt(2f * (num - target.y) / gravity);
			return Vector3.ProjectOnPlane(target - origin, Vector3.up) / (num2 + num3) + Vector3.up * (gravity * num2);
		}

		protected override Vector3 ResolveLaunchVelocity(HandheldItemController holder, Vector3 origin, Vector3 direction, float charge, float impulse)
		{
			Pose aim = new Pose(origin, Quaternion.LookRotation(direction));
			if (holder != null && holder.TryGetViewPose(authoritativeServerPose: true, out var pose))
			{
				aim = pose;
			}
			Vector3 velocity = AimedVelocity(origin, aim, charge, (holder != null) ? holder.transform : null, out var aimDistance);
			PhysicsPlayerController physicsPlayerController = ((holder != null) ? holder.GetComponent<PhysicsPlayerController>() : null);
			return BasketballShotSpread.Apply(holderSpeed: (physicsPlayerController != null) ? physicsPlayerController.ServerObservedVelocity.magnitude : 0f, seed: BasketballShotSpread.Seed(tick: (base.IsSpawned && base.NetworkManager != null) ? ((uint)base.NetworkManager.ServerTime.Tick) : 0u, objectId: (uint)base.NetworkObjectId, sequence: ++serverShotSequence), velocity: velocity, aimDistance: aimDistance, charge: charge);
		}

		internal override Vector3 ResolvePredictedHotbarVelocity(Vector3 direction, float charge)
		{
			Camera main = Camera.main;
			Pose aim = ((main != null) ? new Pose(main.transform.position, main.transform.rotation) : new Pose(base.transform.position, Quaternion.LookRotation(direction)));
			PhysicsPlayerController physicsPlayerController = ((main != null) ? main.GetComponentInParent<PhysicsPlayerController>() : null);
			float aimDistance;
			return AimedVelocity(base.transform.position, aim, charge, (physicsPlayerController != null) ? physicsPlayerController.transform : null, out aimDistance);
		}

		private Vector3 AimedVelocity(Vector3 origin, Pose aim, float charge, Transform owner, out float aimDistance)
		{
			float num = Mathf.Lerp(5f, 28f, Mathf.Clamp01(charge));
			Ray ray = new Ray(aim.position, aim.rotation * Vector3.forward);
			Vector3 target = ray.GetPoint(num);
			int num2 = Physics.RaycastNonAlloc(ray, aimHits, num, -1, QueryTriggerInteraction.Ignore);
			RaycastHit[] array = ((num2 == aimHits.Length) ? Physics.RaycastAll(ray, num, -1, QueryTriggerInteraction.Ignore) : aimHits);
			if (array != aimHits)
			{
				num2 = array.Length;
			}
			float num3 = num;
			for (int i = 0; i < num2; i++)
			{
				RaycastHit raycastHit = array[i];
				if (!raycastHit.transform.IsChildOf(base.transform) && (!(owner != null) || !raycastHit.transform.IsChildOf(owner)) && !(raycastHit.distance >= num3))
				{
					num3 = raycastHit.distance;
					target = raycastHit.point + raycastHit.normal * 0.3f;
				}
			}
			aimDistance = num3;
			return ArcVelocity(origin, target, charge, Mathf.Abs(Physics.gravity.y));
		}

		protected override void OnThrownServer(HandheldItemController holder, Vector3 direction, float impulse)
		{
			base.OnThrownServer(holder, direction, impulse);
			inFlight.Value = true;
			groundContactUntil = -1f;
		}

		protected override void OnCollisionEnter(Collision collision)
		{
			base.OnCollisionEnter(collision);
			if (base.IsSpawned && base.IsServer)
			{
				inFlight.Value = false;
			}
			RecordGroundContact(collision);
			if (base.IsSpawned && base.IsServer && !base.IsHeld && !base.InventoryStowed && collision != null)
			{
				float magnitude = collision.relativeVelocity.magnitude;
				if (!(magnitude < 0.7f) && !(Time.unscaledTime < nextBounceSound))
				{
					nextBounceSound = Time.unscaledTime + 0.08f;
					BounceRpc((byte)Mathf.RoundToInt(Mathf.InverseLerp(0.7f, 9f, magnitude) * 255f));
				}
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void BounceRpc(byte strength)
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
					InvokePermission = RpcInvokePermission.Server,
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(3453875375u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in strength, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 3453875375u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				float t = (float)(int)strength / 255f;
				AuthoredClipSfx.PlayAttached(AuthoredClipSfx.Pick(BounceBank), base.transform, Mathf.Lerp(0.3f, 1f, t), UnityEngine.Random.Range(0.96f, 1.04f), 1.5f, 28f);
			}
		}

		private void OnCollisionStay(Collision collision)
		{
			RecordGroundContact(collision);
		}

		private void RecordGroundContact(Collision collision)
		{
			if (!base.IsSpawned || !base.IsServer || base.IsHeld || base.InventoryStowed)
			{
				return;
			}
			for (int i = 0; i < collision.contactCount; i++)
			{
				Vector3 normal = collision.GetContact(i).normal;
				if (!(normal.y < 0.65f) && !(Vector3.Dot(base.Body.linearVelocity, normal) > 0.5f))
				{
					groundNormal = normal;
					groundContactUntil = Time.fixedTime + Time.fixedDeltaTime * 1.5f;
					break;
				}
			}
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			if (trail == null)
			{
				Material material = global::RecoveryArt.LoadMaterial("FullGameTools/Laser Beam");
				if (material == null)
				{
					return;
				}
				trailMaterial = new Material(material);
				trailMaterial.SetColor("_BaseColor", Color.white);
				trailMaterial.SetColor("_EmissionColor", Color.black);
				trail = base.gameObject.AddComponent<TrailRenderer>();
				trail.sharedMaterial = trailMaterial;
				trail.time = 0.3f;
				trail.minVertexDistance = 0.025f;
				trail.startWidth = 0.075f;
				trail.endWidth = 0f;
				trail.startColor = new Color(1f, 1f, 1f, 0.5f);
				trail.endColor = new Color(1f, 1f, 1f, 0f);
				trail.numCapVertices = 4;
				trail.shadowCastingMode = ShadowCastingMode.Off;
				trail.receiveShadows = false;
				trail.emitting = false;
			}
			trail.emitting = base.IsSpawned && inFlight.Value && !base.IsHeld && !base.InventoryStowed;
			if (base.IsHeld || base.InventoryStowed)
			{
				trail.Clear();
			}
		}

		public override void OnNetworkDespawn()
		{
			if (trail != null)
			{
				trail.Clear();
			}
			if (trail != null)
			{
				UnityEngine.Object.Destroy(trail);
			}
			if (trailMaterial != null)
			{
				UnityEngine.Object.Destroy(trailMaterial);
			}
			trail = null;
			trailMaterial = null;
			base.OnNetworkDespawn();
		}

		protected override void __initializeVariables()
		{
			if (inFlight == null)
			{
				throw new Exception("BasketballItem.inFlight cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			inFlight.Initialize(this);
			__nameNetworkVariable(inFlight, "inFlight");
			NetworkVariableFields.Add(inFlight);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(2647927385u, __rpc_handler_2647927385, "CelebrateRpc", RpcInvokePermission.Server);
			__registerRpc(3453875375u, __rpc_handler_3453875375, "BounceRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_2647927385(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				((BasketballItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BasketballItem)target).CelebrateRpc(value);
				((BasketballItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3453875375(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out byte value, default(FastBufferWriter.ForPrimitives));
				((BasketballItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BasketballItem)target).BounceRpc(value);
				((BasketballItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "BasketballItem";
		}
	}
}
