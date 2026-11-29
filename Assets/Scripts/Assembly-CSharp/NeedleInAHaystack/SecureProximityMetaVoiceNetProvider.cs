using System;
using System.Collections.Generic;
using MetaVoiceChat;
using MetaVoiceChat.NetProviders;
using MetaVoiceChat.Utils;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(MetaVc), typeof(ProximityVoiceChat))]
	public sealed class SecureProximityMetaVoiceNetProvider : NetworkBehaviour, INetProvider
	{
		private const int RpcEnvelopeReserveBytes = 96;

		private const float MaximumAdditionalLatency = 0.2f;

		internal const float MaximumFramesPerSecond = 65f;

		internal const float FrameBurstCapacity = 50f;

		internal const int SilenceTailFrames = 5;

		internal const int LastSilentHeartbeatFrame = 150;

		private static SecureProximityMetaVoiceNetProvider localPlayerInstance;

		private readonly List<ulong> relayTargets = new List<ulong>(5);

		private readonly List<ulong> previousRelayTargets = new List<ulong>(5);

		private readonly List<ulong> leftRangeTargets = new List<ulong>(2);

		private int silentFramesSinceSpeech = 150;

		private bool clientStarted;

		private bool hasAcceptedServerFrame;

		private int lastAcceptedServerFrameIndex;

		private float serverFrameAllowance = 50f;

		private float lastServerFrameTime;

		public MetaVc MetaVc { get; private set; }

		public bool IsLocalPlayerDeafened => localPlayerInstance?.MetaVc?.isDeafened?.Value == true;

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			MetaVc = GetComponent<MetaVc>();
			if (base.IsOwner)
			{
				localPlayerInstance = this;
			}
			int maxDataBytesPerPacket = Mathf.Max(256, base.NetworkManager.MaximumTransmissionUnitSize - 96);
			MetaVc.StartClient(this, base.IsOwner, maxDataBytesPerPacket);
			clientStarted = true;
			lastServerFrameTime = Time.realtimeSinceStartup;
		}

		public override void OnNetworkDespawn()
		{
			if (localPlayerInstance == this)
			{
				localPlayerInstance = null;
			}
			relayTargets.Clear();
			previousRelayTargets.Clear();
			silentFramesSinceSpeech = 150;
			if (clientStarted && MetaVc != null)
			{
				MetaVc.StopClient();
				clientStarted = false;
			}
			base.OnNetworkDespawn();
		}

		public void RelayFrame(int index, double timestamp, ReadOnlySpan<byte> data)
		{
			if (!base.IsSpawned || !base.IsOwner)
			{
				return;
			}
			if (data.Length == 0)
			{
				if (silentFramesSinceSpeech < int.MaxValue)
				{
					silentFramesSinceSpeech++;
				}
				if (!ShouldSendSilentFrame(silentFramesSinceSpeech))
				{
					return;
				}
			}
			else
			{
				silentFramesSinceSpeech = 0;
			}
			byte[] array = ((data.Length == 0) ? Array.Empty<byte>() : FixedLengthArrayPool<byte>.Rent(data.Length));
			if (data.Length > 0)
			{
				data.CopyTo(array);
			}
			try
			{
				float additionalLatency = Mathf.Clamp(Time.deltaTime, 0f, 0.2f);
				if (base.IsServer)
				{
					ProcessValidatedFrameOnServer(index, timestamp, additionalLatency, array, base.OwnerClientId);
				}
				else
				{
					RelayFrameServerRpc(index, timestamp, additionalLatency, array);
				}
			}
			finally
			{
				if (data.Length > 0)
				{
					FixedLengthArrayPool<byte>.Return(array);
				}
			}
		}

		[ServerRpc(Delivery = RpcDelivery.Unreliable, RequireOwnership = false)]
		private void RelayFrameServerRpc(int index, double timestamp, float additionalLatency, byte[] data, ServerRpcParams rpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(1088305964u, rpcParams, RpcDelivery.Unreliable);
				BytePacker.WriteValueBitPacked(bufferWriter, index);
				bufferWriter.WriteValueSafe(in timestamp, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in additionalLatency, default(FastBufferWriter.ForPrimitives));
				bool value = data != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(data, default(FastBufferWriter.ForPrimitives));
				}
				__endSendServerRpc(ref bufferWriter, 1088305964u, rpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				if (senderClientId == base.OwnerClientId)
				{
					ProcessValidatedFrameOnServer(index, timestamp, Mathf.Clamp(additionalLatency + Time.deltaTime, 0f, 0.2f), data, senderClientId);
				}
			}
		}

		private void ProcessValidatedFrameOnServer(int index, double timestamp, float additionalLatency, byte[] data, ulong senderClientId)
		{
			if (!base.IsServer || senderClientId != base.OwnerClientId || double.IsNaN(timestamp) || double.IsInfinity(timestamp) || float.IsNaN(additionalLatency) || float.IsInfinity(additionalLatency) || data == null || data.Length > MaximumPayloadBytes() || !IsNewerFrame(index) || !ConsumeServerFrameBudget())
			{
				return;
			}
			BuildRelayTargets();
			SendFrameToTargets(index, timestamp, additionalLatency, data, relayTargets);
			if (!RoyaleNetworkDiet.Active)
			{
				return;
			}
			CollectLeftRange(previousRelayTargets, relayTargets, leftRangeTargets);
			for (int num = leftRangeTargets.Count - 1; num >= 0; num--)
			{
				if (!base.NetworkManager.ConnectedClients.ContainsKey(leftRangeTargets[num]))
				{
					leftRangeTargets.RemoveAt(num);
				}
			}
			SendFrameToTargets(index, timestamp, additionalLatency, Array.Empty<byte>(), leftRangeTargets);
			previousRelayTargets.Clear();
			previousRelayTargets.AddRange(relayTargets);
		}

		private void BuildRelayTargets()
		{
			if (RoyaleNetworkDiet.Active && TryGetComponent<ProximityVoiceChat>(out var component))
			{
				RoyaleNetworkDiet.CollectClientsInRange(base.NetworkManager, base.OwnerClientId, base.transform.position, component.ServerRelayAudibleDistance() + 6f, relayTargets);
			}
			else
			{
				CollectRelayTargets((base.NetworkManager != null) ? base.NetworkManager.ConnectedClientsIds : null, base.OwnerClientId, relayTargets);
			}
		}

		internal static bool ShouldSendSilentFrame(int silentFramesSinceSpeech)
		{
			if (silentFramesSinceSpeech <= 0)
			{
				return true;
			}
			if (silentFramesSinceSpeech <= 5)
			{
				return true;
			}
			if (silentFramesSinceSpeech != 25 && silentFramesSinceSpeech != 50 && silentFramesSinceSpeech != 100)
			{
				return silentFramesSinceSpeech == 150;
			}
			return true;
		}

		internal static void CollectLeftRange(List<ulong> previous, List<ulong> current, List<ulong> left)
		{
			left.Clear();
			for (int i = 0; i < previous.Count; i++)
			{
				if (!current.Contains(previous[i]))
				{
					left.Add(previous[i]);
				}
			}
		}

		internal static void CollectRelayTargets(IReadOnlyList<ulong> connectedClientIds, ulong speakerClientId, List<ulong> targets)
		{
			if (targets == null)
			{
				throw new ArgumentNullException("targets");
			}
			targets.Clear();
			if (connectedClientIds == null)
			{
				return;
			}
			for (int i = 0; i < connectedClientIds.Count; i++)
			{
				ulong num = connectedClientIds[i];
				if (num != speakerClientId)
				{
					targets.Add(num);
				}
			}
		}

		private void SendFrameToTargets(int index, double timestamp, float additionalLatency, byte[] data, List<ulong> targets)
		{
			if (targets.Count != 0)
			{
				ClientRpcParams clientRpcParams = new ClientRpcParams
				{
					Send = new ClientRpcSendParams
					{
						TargetClientIds = targets
					}
				};
				ReceiveFrameClientRpc(index, timestamp, additionalLatency, data, clientRpcParams);
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void ReceiveFrameClientRpc(int index, double timestamp, float additionalLatency, byte[] data, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(2881849502u, clientRpcParams, RpcDelivery.Unreliable);
				BytePacker.WriteValueBitPacked(bufferWriter, index);
				bufferWriter.WriteValueSafe(in timestamp, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in additionalLatency, default(FastBufferWriter.ForPrimitives));
				bool value = data != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(data, default(FastBufferWriter.ForPrimitives));
				}
				__endSendClientRpc(ref bufferWriter, 2881849502u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!base.IsOwner && !(MetaVc == null) && data != null)
				{
					MetaVc.ReceiveFrame(index, timestamp, Mathf.Clamp(additionalLatency, 0f, 0.2f), data);
				}
			}
		}

		private int MaximumPayloadBytes()
		{
			return Mathf.Max(256, base.NetworkManager.MaximumTransmissionUnitSize - 96);
		}

		private bool IsNewerFrame(int incoming)
		{
			if (!hasAcceptedServerFrame)
			{
				hasAcceptedServerFrame = true;
				lastAcceptedServerFrameIndex = incoming;
				return true;
			}
			if (incoming - lastAcceptedServerFrameIndex <= 0)
			{
				return false;
			}
			lastAcceptedServerFrameIndex = incoming;
			return true;
		}

		private bool ConsumeServerFrameBudget()
		{
			return ConsumeFrameBudget(ref serverFrameAllowance, ref lastServerFrameTime, Time.realtimeSinceStartup);
		}

		internal static bool ConsumeFrameBudget(ref float allowance, ref float lastTime, float now)
		{
			float num = Mathf.Max(0f, now - lastTime);
			lastTime = now;
			allowance = Mathf.Min(50f, allowance + num * 65f);
			if (allowance < 1f)
			{
				return false;
			}
			allowance--;
			return true;
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(1088305964u, __rpc_handler_1088305964, "RelayFrameServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2881849502u, __rpc_handler_2881849502, "ReceiveFrameClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1088305964(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out int value);
				reader.ReadValueSafe(out double value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value3, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value4, default(FastBufferWriter.ForPrimitives));
				byte[] value5 = null;
				if (value4)
				{
					reader.ReadValueSafe(out value5, default(FastBufferWriter.ForPrimitives));
				}
				ServerRpcParams server = rpcParams.Server;
				((SecureProximityMetaVoiceNetProvider)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((SecureProximityMetaVoiceNetProvider)target).RelayFrameServerRpc(value, value2, value3, value5, server);
				((SecureProximityMetaVoiceNetProvider)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2881849502(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out int value);
				reader.ReadValueSafe(out double value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value3, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value4, default(FastBufferWriter.ForPrimitives));
				byte[] value5 = null;
				if (value4)
				{
					reader.ReadValueSafe(out value5, default(FastBufferWriter.ForPrimitives));
				}
				ClientRpcParams client = rpcParams.Client;
				((SecureProximityMetaVoiceNetProvider)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((SecureProximityMetaVoiceNetProvider)target).ReceiveFrameClientRpc(value, value2, value3, value5, client);
				((SecureProximityMetaVoiceNetProvider)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "SecureProximityMetaVoiceNetProvider";
		}
	}
}
