using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class DiceFindItem : ChargedBuriedFindItem
	{
		private readonly NetworkVariable<int> networkStake = new NetworkVariable<int>(0);

		private const float RollSoundSeconds = 1.25f;

		private const float RollSoundMinimumSpeed = 1f;

		private float rollSoundQuietUntil = -1f;

		private bool rollPending;

		private ulong rollThrower = ulong.MaxValue;

		private float rollStartedAt;

		private float restSince = -1f;

		private float tumbleRadians;

		private Vector3 lastRollPosition;

		private float nextStakeRefreshAt;

		private static AudioClip[] RollBank => AuthoredClipSfx.Bank("Audio/Items", "DiceRoll");

		public int StakeCredits => networkStake.Value;

		protected override float ThrowWhooshPitch => 1.18f;

		protected override float ThrowWhooshVolume => 0.42f;

		protected override float ThrownImpactMultiplier => 0.5f;

		protected override GameplaySfxEvent? DropSoundEvent
		{
			get
			{
				if (!(Time.unscaledTime < rollSoundQuietUntil))
				{
					return GameplaySfxEvent.TinyObjectDrop;
				}
				return null;
			}
		}

		public static string HotbarStatus(DiceFindItem die)
		{
			return EconomyDisplay.MoneyText("Stake: ${0}. A 6 wins the most, a 1 loses the most.", (die != null) ? die.StakeCredits : 0);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (base.IsServer && !(base.Body == null))
			{
				base.Body.maxAngularVelocity = 40f;
				ApplyLoadedCenterOfMassServer();
			}
		}

		private void ApplyLoadedCenterOfMassServer()
		{
			if (base.IsServer && !(base.Body == null) && TryGetComponent<BoxCollider>(out var component))
			{
				base.Body.centerOfMass = DicePolicy.LoadedCenterOfMass(component, 0f);
			}
		}

		public override void OnNetworkDespawn()
		{
			CancelRollServer();
			base.OnNetworkDespawn();
		}

		protected override void OnThrownServer(HandheldItemController previousHolder, Vector3 direction, float impulse)
		{
			base.OnThrownServer(previousHolder, direction, impulse);
			if (!base.IsServer || previousHolder == null || base.Body == null || base.Body.isKinematic)
			{
				CancelRollServer();
				return;
			}
			base.Body.maxAngularVelocity = 40f;
			ApplyLoadedCenterOfMassServer();
			Quaternion rotation = DicePolicy.RandomOrientation(UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value);
			base.Body.rotation = rotation;
			base.transform.rotation = rotation;
			base.Body.angularVelocity = DicePolicy.RandomSpin(UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value);
			base.Body.WakeUp();
			rollPending = true;
			rollThrower = previousHolder.OwnerClientId;
			rollStartedAt = Time.fixedTime;
			restSince = -1f;
			tumbleRadians = 0f;
			lastRollPosition = base.transform.position;
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			CancelRollServer();
			base.OnPickedUpServer(holder, hand);
		}

		protected override void OnWorldRecoveryServer()
		{
			CancelRollServer();
			base.OnWorldRecoveryServer();
		}

		protected override void OnCollisionEnter(Collision collision)
		{
			if (base.IsServer && base.IsSpawned && rollPending && collision != null && !base.IsHeld && !base.InventoryStowed && Time.unscaledTime >= rollSoundQuietUntil)
			{
				float magnitude = collision.relativeVelocity.magnitude;
				if (magnitude >= 1f)
				{
					rollSoundQuietUntil = Time.unscaledTime + 1.25f;
					RollSoundRpc((byte)Mathf.RoundToInt(Mathf.InverseLerp(1f, 9f, magnitude) * 255f));
				}
			}
			base.OnCollisionEnter(collision);
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void RollSoundRpc(byte strength)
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
				FastBufferWriter bufferWriter = __beginSendRpc(2215943370u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in strength, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 2215943370u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				float t = (float)(int)strength / 255f;
				AuthoredClipSfx.PlayAttached(AuthoredClipSfx.Pick(RollBank), base.transform, Mathf.Lerp(0.45f, 1f, t), UnityEngine.Random.Range(0.95f, 1.05f), 1.5f, 28f);
			}
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (!base.IsServer || !base.IsSpawned)
			{
				return;
			}
			TickRollServer();
			if (!base.IsHeld && !base.InventoryStowed)
			{
				nextStakeRefreshAt = 0f;
			}
			else if (!(Time.unscaledTime < nextStakeRefreshAt))
			{
				nextStakeRefreshAt = Time.unscaledTime + 1f;
				HaystackDirector haystackDirector = base.SourceDirector;
				int num = ((haystackDirector != null && haystackDirector.IsSpawned) ? haystackDirector.DiceStakeCreditsServer() : 0);
				if (networkStake.Value != num)
				{
					networkStake.Value = num;
				}
			}
		}

		private void TickRollServer()
		{
			if (!rollPending)
			{
				return;
			}
			if (base.IsHeld || base.InventoryStowed || base.Body == null || base.Body.isKinematic)
			{
				CancelRollServer();
				return;
			}
			Vector3 position = base.transform.position;
			if ((position - lastRollPosition).sqrMagnitude > 36f)
			{
				CancelRollServer();
				return;
			}
			lastRollPosition = position;
			float num = Time.fixedTime - rollStartedAt;
			if (num > 30f)
			{
				CancelRollServer();
				return;
			}
			float magnitude = base.Body.angularVelocity.magnitude;
			tumbleRadians += magnitude * Time.fixedDeltaTime;
			bool flag = base.Body.IsSleeping();
			if ((!flag && (!(base.Body.linearVelocity.sqrMagnitude <= 0.0036f) || !(magnitude <= 0.3f))) || num < 0.3f)
			{
				restSince = -1f;
				return;
			}
			if (restSince < 0f)
			{
				restSince = Time.fixedTime;
			}
			if (flag || !(Time.fixedTime - restSince < 0.5f))
			{
				rollPending = false;
				int face = DicePolicy.FaceUp(base.transform.rotation);
				base.SourceDirector?.ScoreDiceRollServer(this, face, rollThrower, tumbleRadians >= MathF.PI * 2f);
				rollThrower = ulong.MaxValue;
			}
		}

		private void CancelRollServer()
		{
			rollPending = false;
			restSince = -1f;
			tumbleRadians = 0f;
			rollThrower = ulong.MaxValue;
		}

		protected override void __initializeVariables()
		{
			if (networkStake == null)
			{
				throw new Exception("DiceFindItem.networkStake cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkStake.Initialize(this);
			__nameNetworkVariable(networkStake, "networkStake");
			NetworkVariableFields.Add(networkStake);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(2215943370u, __rpc_handler_2215943370, "RollSoundRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_2215943370(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out byte value, default(FastBufferWriter.ForPrimitives));
				((DiceFindItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((DiceFindItem)target).RollSoundRpc(value);
				((DiceFindItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "DiceFindItem";
		}
	}
}
