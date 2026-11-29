using System;
using System.Collections.Generic;
using System.Reflection;
using NeedleInAHaystack.Gameplay;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack.Alpha
{
	[DefaultExecutionOrder(-40)]
	internal sealed class CargoStream : MonoBehaviour, IAlphaReplicationSource
	{
		private sealed class ClientSlot
		{
			public ushort Index;

			public bool Bound;

			public ulong NetworkObjectId;

			public double BoundAt;

			public double ReleasedAt = double.NegativeInfinity;

			public HayPiecePickup Item;

			public NetworkTransform Transform;

			public Rigidbody Body;

			public readonly CargoSnapshotBuffer Buffer = new CargoSnapshotBuffer();

			public bool Governed;

			public bool HasScale;

			public Vector3 Scale;

			public bool HasApplied;

			public Vector3 LastPosition;

			public float WaitingSince;

			public float LastSnapshotAt;

			public int ActiveIndex = -1;

			public int GovernedIndex = -1;
		}

		private sealed class ServerEntry
		{
			public HayPiecePickup Item;

			public Rigidbody Body;

			public NetworkTransform Transform;

			public int InstanceId;

			public ulong NetworkObjectId;

			public ushort Index;

			public int ListIndex;

			public int SeenStamp;

			public int BindVersion;

			public bool Governed;

			public int GovernVersion;

			public bool HasSample;

			public double SampleTime;

			public Vector3 Position;

			public Quaternion Rotation;

			public float Speed;

			public int StillTicks;

			public bool AtRest;

			public Vector3 RestPosition;

			public Quaternion RestRotation;

			public int RestVersion;

			public int TeleportVersion;

			public Vector3 Scale;

			public int ScaleVersion;
		}

		private struct PendingRelease
		{
			public ushort Index;

			public Vector3 Position;

			public uint Rotation;
		}

		private struct Candidate
		{
			public ServerEntry Entry;

			public float Priority;

			public int Bytes;

			public bool Rest;

			public bool Bind;

			public bool Scale;

			public bool First;

			public bool Teleport;
		}

		private sealed class ClientState
		{
			public ulong ClientId;

			public ushort Sequence;

			public int[] AnnouncedBind = Array.Empty<int>();

			public int[] SentGovern = Array.Empty<int>();

			public int[] SentRest = Array.Empty<int>();

			public int[] SentTeleport = Array.Empty<int>();

			public int[] SentScale = Array.Empty<int>();

			public Vector3[] SentPosition = Array.Empty<Vector3>();

			public Quaternion[] SentRotation = Array.Empty<Quaternion>();

			public double[] SentTime = Array.Empty<double>();

			public readonly List<Candidate> Candidates = new List<Candidate>();

			public int CandidateBytes;

			public float CandidateTopPriority;

			public int CandidatesTick = int.MinValue;

			public readonly List<PendingRelease> Releases = new List<PendingRelease>();

			public readonly List<ushort> Unbinds = new List<ushort>();

			public bool AnchorSent;

			public void EnsureCapacity(int size)
			{
				if (AnnouncedBind.Length < size)
				{
					Array.Resize(ref AnnouncedBind, size);
					Array.Resize(ref SentGovern, size);
					Array.Resize(ref SentRest, size);
					Array.Resize(ref SentTeleport, size);
					Array.Resize(ref SentScale, size);
					Array.Resize(ref SentPosition, size);
					Array.Resize(ref SentRotation, size);
					Array.Resize(ref SentTime, size);
				}
			}
		}

		private struct FreeIndex
		{
			public ushort Index;

			public double FreedAt;
		}

		internal static float ClientRenderDelaySeconds = 0.034f;

		internal const float ExternalMoveMetres = 0.5f;

		private const float UnresolvedGiveUpSeconds = 3f;

		private const float QuietSeconds = 2f;

		private const float GovernedSweepSeconds = 1f;

		private const int MaximumMessageBytes = 65536;

		internal static long ClientStateMessages;

		internal static long ClientEntries;

		internal static long ClientStaleEntries;

		internal static long ClientUnboundEntries;

		internal static long ClientMalformed;

		internal static long ClientLostMessages;

		internal static long ClientTakeOvers;

		internal static long ClientHandBacks;

		internal static long ClientExternalMoves;

		private static readonly MethodInfo ResetInterpolatorsMethod = typeof(NetworkTransform).GetMethod("ResetInterpolatedStateToCurrentAuthoritativeState", BindingFlags.Instance | BindingFlags.NonPublic);

		private NetworkManager clientManager;

		private CustomMessagingManager clientMessaging;

		private bool helloSent;

		private ClientSlot[] slots = new ClientSlot[256];

		private readonly List<ClientSlot> activeSlots = new List<ClientSlot>();

		private readonly List<ClientSlot> governedSlots = new List<ClientSlot>();

		private readonly CargoPacket receivePacket = new CargoPacket(2048);

		private float nextGovernedSweep;

		private bool haveSequence;

		private ushort lastSequence;

		private Vector3Int clientAnchor;

		private bool hasClientAnchor;

		internal const string StateMessageName = "NIH.Alpha.CargoState.v1";

		internal const string ControlMessageName = "NIH.Alpha.CargoControl.v1";

		internal const string HelloMessageName = "NIH.Alpha.CargoHello.v1";

		internal const int ChunkBytes = 1000;

		internal const int DefaultBytesPerTick = 8192;

		internal const int ScheduledControlBytesPerTick = 4096;

		internal const int CongestedControlBytesPerTick = 512;

		internal const double KeyframeSeconds = 1.0;

		internal const double IndexReuseDelaySeconds = 2.0;

		internal const float TeleportSlackMetres = 0.5f;

		private const float NeverSentSeconds = 5f;

		internal static bool Disabled;

		internal static int BoundEntries;

		internal static int Acquired;

		internal static int Released;

		internal static int Rested;

		internal static int Teleports;

		internal static int Deferred;

		internal static long StateMessages;

		internal static long StateEntries;

		internal static long StateBytes;

		internal static long ControlMessages;

		internal static long ControlBytes;

		private static readonly Comparison<Candidate> ByPriorityDescending = (Candidate a, Candidate b) => b.Priority.CompareTo(a.Priority);

		private static readonly Comparison<Candidate> ByIndex = (Candidate a, Candidate b) => a.Entry.Index.CompareTo(b.Entry.Index);

		private NetworkManager serverManager;

		private CustomMessagingManager serverMessaging;

		private readonly List<HayPiecePickup> gatherScratch = new List<HayPiecePickup>();

		private readonly Dictionary<int, ServerEntry> entriesByItem = new Dictionary<int, ServerEntry>();

		private ServerEntry[] entriesByIndex = new ServerEntry[256];

		private readonly List<ServerEntry> entries = new List<ServerEntry>();

		private readonly Queue<FreeIndex> freeIndices = new Queue<FreeIndex>();

		private int nextIndex = 1;

		private int versionCounter;

		private int gatherStamp;

		private int lastSampledTick = int.MinValue;

		private int selfSentTick = int.MinValue;

		private double sampleTime;

		private readonly Dictionary<ulong, ClientState> clients = new Dictionary<ulong, ClientState>();

		private readonly List<ClientState> clientList = new List<ClientState>();

		private readonly List<ulong> pendingHellos = new List<ulong>();

		private readonly List<Candidate> taken = new List<Candidate>();

		private readonly List<Candidate> kept = new List<Candidate>();

		private readonly List<Candidate> moving = new List<Candidate>();

		private readonly CargoPacket statePacket = new CargoPacket(1095);

		private readonly CargoPacket controlPacket = new CargoPacket(1064);

		private readonly CargoPacket entryPacket = new CargoPacket(55);

		private int controlRecords;

		private Vector3Int sessionAnchor;

		private bool sessionAnchorSet;

		private double frameServerOffset;

		private int offsetFrame = -1;

		private bool offsetReady;

		internal static bool IsEnabled => !Disabled;

		internal static CargoStream Instance { get; private set; }

		private static void ResetClientStatics()
		{
			ClientRenderDelaySeconds = 0.034f;
			ClientStateMessages = (ClientEntries = (ClientStaleEntries = (ClientUnboundEntries = (ClientMalformed = 0L))));
			ClientLostMessages = (ClientTakeOvers = (ClientHandBacks = (ClientExternalMoves = 0L)));
		}

		private static string DescribeClientStats()
		{
			return $"client: {ClientStateMessages} msgs ({ClientLostMessages} lost), {ClientEntries} entries ({ClientStaleEntries} stale, " + $"{ClientUnboundEntries} unbound, {ClientMalformed} malformed), take-overs {ClientTakeOvers}, hand-backs {ClientHandBacks}, " + $"external moves {ClientExternalMoves}.";
		}

		private void Update()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!IsEnabled || !(singleton != null) || !singleton.IsListening || !singleton.IsClient || singleton.IsServer || singleton.ShutdownInProgress || singleton.CustomMessagingManager == null)
			{
				if (clientManager != null)
				{
					ShutdownClient();
				}
				return;
			}
			if (clientManager != singleton || clientMessaging != singleton.CustomMessagingManager)
			{
				ShutdownClient();
				StartClient(singleton);
			}
			if (!helloSent && singleton.IsConnectedClient)
			{
				SendHello();
			}
			TickClient(singleton);
		}

		private void StartClient(NetworkManager manager)
		{
			clientManager = manager;
			clientMessaging = manager.CustomMessagingManager;
			clientMessaging.RegisterNamedMessageHandler("NIH.Alpha.CargoState.v1", HandleStateClient);
			clientMessaging.RegisterNamedMessageHandler("NIH.Alpha.CargoControl.v1", HandleControlClient);
			helloSent = false;
			haveSequence = false;
			hasClientAnchor = false;
		}

		private void ShutdownClient()
		{
			for (int num = governedSlots.Count - 1; num >= 0; num--)
			{
				DropGovernance(governedSlots[num], applyPose: false, default, default);
			}
			governedSlots.Clear();
			activeSlots.Clear();
			Array.Clear(slots, 0, slots.Length);
			if (clientMessaging != null)
			{
				try
				{
					clientMessaging.UnregisterNamedMessageHandler("NIH.Alpha.CargoState.v1");
					clientMessaging.UnregisterNamedMessageHandler("NIH.Alpha.CargoControl.v1");
				}
				catch (Exception)
				{
				}
			}
			clientMessaging = null;
			clientManager = null;
			helloSent = false;
			haveSequence = false;
			hasClientAnchor = false;
		}

		private void SendHello()
		{
			helloSent = true;
			try
			{
				using FastBufferWriter messageStream = new FastBufferWriter(8, Allocator.Temp);
				messageStream.WriteValueSafe<byte>((byte)1, default(FastBufferWriter.ForPrimitives));
				clientMessaging.SendNamedMessage("NIH.Alpha.CargoHello.v1", 0uL, messageStream);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}

		private void TickClient(NetworkManager manager)
		{
			if (activeSlots.Count > 0)
			{
				double render = PlaybackClock.Now(manager) - (double)ClientRenderDelaySeconds;
				double tickSeconds = 1.0 / (double)Math.Max(1u, manager.NetworkConfig.TickRate);
				for (int num = activeSlots.Count - 1; num >= 0; num--)
				{
					ClientSlot slot = activeSlots[num];
					if (!TickSlot(slot, render, tickSeconds))
					{
						Deactivate(slot);
					}
				}
			}
			if (!(Time.unscaledTime < nextGovernedSweep))
			{
				nextGovernedSweep = Time.unscaledTime + 1f;
				SweepGoverned();
			}
		}

		private bool TickSlot(ClientSlot slot, double render, double tickSeconds)
		{
			if (!slot.Bound)
			{
				DropGovernance(slot, applyPose: false, default, default);
				slot.Buffer.Clear();
				return false;
			}
			if (!ResolveSlot(slot))
			{
				if (Time.unscaledTime - slot.WaitingSince <= 3f)
				{
					return true;
				}
				slot.Buffer.Clear();
				return false;
			}
			HayPiecePickup item = slot.Item;
			if (!IsEligibleClient(item))
			{
				HandBackLocal(slot);
				return false;
			}
			if (slot.Buffer.Count == 0)
			{
				return false;
			}
			Transform transform = item.transform;
			if (!slot.Governed)
			{
				TakeOver(slot, render);
			}
			else
			{
				if (slot.Transform != null && slot.Transform.enabled)
				{
					slot.Transform.enabled = false;
				}
				if (slot.HasApplied && (transform.position - slot.LastPosition).sqrMagnitude > 0.25f)
				{
					slot.Buffer.Clear();
					slot.Buffer.Insert(render, transform.position, transform.rotation, 0);
					ClientExternalMoves++;
				}
			}
			if (slot.HasScale && transform.localScale != slot.Scale)
			{
				transform.localScale = slot.Scale;
			}
			if (!slot.Buffer.Sample(render, tickSeconds * 4.0, tickSeconds, out var position, out var rotation, out var settled))
			{
				return false;
			}
			Apply(slot, position, rotation);
			if (settled)
			{
				return false;
			}
			if (!(render < slot.Buffer.NewestTime))
			{
				return Time.unscaledTime - slot.LastSnapshotAt < 2f;
			}
			return true;
		}

		private static bool IsEligibleClient(HayPiecePickup item)
		{
			if (item.IsSpawned && item.isActiveAndEnabled && item.Mode == HandheldItemMode.World && item.IsAvailableAsHandheld && !item.IsCarriedByBird && !item.IsBalePhysicsStaged && !item.PublishedConveyorRide.Riding && !item.ConveyorRideReplicaActive)
			{
				return item.transform.parent == null;
			}
			return false;
		}

		private bool ResolveSlot(ClientSlot slot)
		{
			HayPiecePickup item = slot.Item;
			if (item != null && item.IsSpawned && item.NetworkObjectId == slot.NetworkObjectId)
			{
				return true;
			}
			if (slot.Governed)
			{
				DropGovernance(slot, applyPose: false, default, default);
			}
			slot.Item = null;
			slot.Transform = null;
			slot.Body = null;
			slot.HasApplied = false;
			Dictionary<ulong, NetworkObject> dictionary = ((!(clientManager != null)) ? null : clientManager.SpawnManager?.SpawnedObjects);
			if (dictionary == null || !dictionary.TryGetValue(slot.NetworkObjectId, out var value) || value == null || !value.TryGetComponent<HayPiecePickup>(out var component))
			{
				return false;
			}
			slot.Item = component;
			slot.Transform = component.GetComponent<NetworkTransform>();
			slot.Body = component.Body;
			return true;
		}

		private void TakeOver(ClientSlot slot, double render)
		{
			if (slot.Transform != null)
			{
				slot.Transform.enabled = false;
			}
			slot.Governed = true;
			if (slot.GovernedIndex < 0)
			{
				slot.GovernedIndex = governedSlots.Count;
				governedSlots.Add(slot);
			}
			Transform transform = slot.Item.transform;
			slot.Buffer.SeedIfAhead(render, transform.position, transform.rotation);
			slot.LastPosition = transform.position;
			slot.HasApplied = true;
			ClientTakeOvers++;
		}

		private static void Apply(ClientSlot slot, Vector3 position, Quaternion rotation)
		{
			Rigidbody body = slot.Body;
			if (body != null && body.isKinematic)
			{
				body.position = position;
				body.rotation = rotation;
			}
			slot.Item.transform.SetPositionAndRotation(position, rotation);
			slot.LastPosition = position;
			slot.HasApplied = true;
		}

		private void HandBackLocal(ClientSlot slot)
		{
			bool applyPose = slot.Buffer.TryGetNewest(out var position, out var rotation, out var snapshotFlags) && (snapshotFlags & 1) != 0;
			if (slot.Buffer.NewestTime > slot.ReleasedAt)
			{
				slot.ReleasedAt = slot.Buffer.NewestTime;
			}
			slot.Buffer.Clear();
			DropGovernance(slot, applyPose, position, rotation);
		}

		private void DropGovernance(ClientSlot slot, bool applyPose, Vector3 position, Quaternion rotation)
		{
			if (!slot.Governed)
			{
				return;
			}
			slot.Governed = false;
			if (slot.GovernedIndex >= 0)
			{
				int index = governedSlots.Count - 1;
				ClientSlot clientSlot = governedSlots[index];
				governedSlots[slot.GovernedIndex] = clientSlot;
				clientSlot.GovernedIndex = slot.GovernedIndex;
				governedSlots.RemoveAt(index);
				slot.GovernedIndex = -1;
			}
			HayPiecePickup item = slot.Item;
			if (item == null)
			{
				return;
			}
			if (applyPose)
			{
				Apply(slot, position, rotation);
			}
			NetworkTransform networkTransform = slot.Transform;
			if (networkTransform == null || item.ConveyorRideReplicaActive || item.PublishedConveyorRide.Riding)
			{
				return;
			}
			if (ResetInterpolatorsMethod != null && networkTransform.IsSpawned)
			{
				try
				{
					ResetInterpolatorsMethod.Invoke(networkTransform, null);
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
			networkTransform.enabled = true;
			ClientHandBacks++;
		}

		private void SweepGoverned()
		{
			for (int num = governedSlots.Count - 1; num >= 0; num--)
			{
				if (num < governedSlots.Count)
				{
					ClientSlot clientSlot = governedSlots[num];
					if (ResolveSlot(clientSlot))
					{
						if (!IsEligibleClient(clientSlot.Item))
						{
							HandBackLocal(clientSlot);
							Deactivate(clientSlot);
						}
						else if (clientSlot.Transform != null && clientSlot.Transform.enabled)
						{
							clientSlot.Transform.enabled = false;
						}
					}
				}
			}
		}

		private ClientSlot SlotFor(ushort index)
		{
			if (index >= slots.Length)
			{
				int num;
				for (num = slots.Length; num <= index; num *= 2)
				{
				}
				Array.Resize(ref slots, Math.Min(num, 65536));
			}
			ref ClientSlot reference = ref slots[index];
			object obj = reference;
			if (obj == null)
			{
				ClientSlot obj2 = new ClientSlot
				{
					Index = index
				};
				ClientSlot clientSlot = obj2;
				reference = obj2;
				obj = clientSlot;
			}
			return (ClientSlot)obj;
		}

		private ClientSlot ExistingSlot(ushort index)
		{
			if (index >= slots.Length)
			{
				return null;
			}
			return slots[index];
		}

		private void Activate(ClientSlot slot)
		{
			if (slot.ActiveIndex < 0)
			{
				slot.ActiveIndex = activeSlots.Count;
				slot.WaitingSince = Time.unscaledTime;
				activeSlots.Add(slot);
			}
		}

		private void Deactivate(ClientSlot slot)
		{
			if (slot.ActiveIndex >= 0)
			{
				int index = activeSlots.Count - 1;
				ClientSlot clientSlot = activeSlots[index];
				activeSlots[slot.ActiveIndex] = clientSlot;
				clientSlot.ActiveIndex = slot.ActiveIndex;
				activeSlots.RemoveAt(index);
				slot.ActiveIndex = -1;
			}
		}

		private void ResetSlot(ClientSlot slot)
		{
			DropGovernance(slot, applyPose: false, default, default);
			slot.Buffer.Clear();
			Deactivate(slot);
			slot.Bound = false;
			slot.NetworkObjectId = 0uL;
			slot.BoundAt = 0.0;
			slot.ReleasedAt = double.NegativeInfinity;
			slot.Item = null;
			slot.Transform = null;
			slot.Body = null;
			slot.HasScale = false;
			slot.HasApplied = false;
		}

		private bool Load(FastBufferReader reader)
		{
			int num = reader.Length - reader.Position;
			if (num <= 0 || num > 65536)
			{
				ClientMalformed++;
				return false;
			}
			receivePacket.EnsureCapacity(num);
			byte[] value = receivePacket.Data;
			try
			{
				reader.ReadBytesSafe(ref value, num);
			}
			catch (Exception)
			{
				ClientMalformed++;
				return false;
			}
			receivePacket.Load(num);
			return true;
		}

		private void HandleStateClient(ulong senderClientId, FastBufferReader reader)
		{
			if (clientManager == null || senderClientId != 0L || !Load(reader))
			{
				return;
			}
			try
			{
				if (!CargoStreamCodec.TryReadStateHeader(receivePacket, out var sequence, out var time, out var anchor, out var count))
				{
					ClientMalformed++;
					return;
				}
				ClientStateMessages++;
				NoteSequence(sequence);
				int previousIndex = 0;
				for (int i = 0; i < count; i++)
				{
					CargoStreamCodec.ReadStateEntry(receivePacket, ref previousIndex, anchor, out var index, out var position, out var rotation, out var teleport, out var hasScale, out var scale);
					ClientEntries++;
					AcceptSnapshot(index, time, position, CargoStreamCodec.UnpackRotation(rotation), (byte)(teleport ? 2 : 0), hasScale, scale);
				}
			}
			catch (FormatException)
			{
				ClientMalformed++;
			}
		}

		public void Read(ref FastBufferReader reader, int serverTick)
		{
			if (!LoadScheduledEntry(ref reader))
			{
				ClientMalformed++;
			}
			else
			{
				if (clientManager == null)
				{
					return;
				}
				double tickTime = (double)serverTick / (double)Math.Max(1u, clientManager.NetworkConfig.TickRate);
				try
				{
					CargoStreamCodec.ReadScheduledEntry(receivePacket, tickTime, clientAnchor, out var index, out var time, out var position, out var rotation, out var teleport, out var hasScale, out var scale, out var near);
					if (near && !hasClientAnchor)
					{
						ClientUnboundEntries++;
						return;
					}
					ClientEntries++;
					AcceptSnapshot(index, time, position, CargoStreamCodec.UnpackRotation(rotation), (byte)(teleport ? 2 : 0), hasScale, scale);
				}
				catch (FormatException)
				{
					ClientMalformed++;
				}
			}
		}

		private bool LoadScheduledEntry(ref FastBufferReader reader)
		{
			receivePacket.Reset();
			receivePacket.EnsureCapacity(39);
			byte[] value = receivePacket.Data;
			int num = 0;
			byte value2;
			do
			{
				if (num >= 3 || !reader.TryBeginRead(1))
				{
					return false;
				}
				reader.ReadByteSafe(out value2);
				value[num++] = value2;
			}
			while ((value2 & 0x80) != 0);
			int num2 = CargoStreamCodec.ScheduledEntryTailBytes(value[0] & 0xF);
			if (!reader.TryBeginRead(num2))
			{
				return false;
			}
			reader.ReadBytesSafe(ref value, num2, num);
			receivePacket.Load(num + num2);
			return true;
		}

		private void HandleControlClient(ulong senderClientId, FastBufferReader reader)
		{
			if (clientManager == null || senderClientId != 0L || !Load(reader))
			{
				return;
			}
			try
			{
				if (!CargoStreamCodec.TryReadControlHeader(receivePacket, out var time, out var count))
				{
					ClientMalformed++;
					return;
				}
				for (int i = 0; i < count; i++)
				{
					if (!CargoStreamCodec.TryReadControlRecord(receivePacket, out var kind, out var index, out var networkObjectId, out var position, out var rotation, out var hasScale, out var scale))
					{
						ClientMalformed++;
						break;
					}
					switch (kind)
					{
					case 1:
						BindClient(index, networkObjectId, time);
						break;
					case 2:
						AcceptSnapshot(index, time, position, CargoStreamCodec.UnpackRotation(rotation), 1, hasScale, scale);
						break;
					case 3:
						ReleaseClient(index, time, position, CargoStreamCodec.UnpackRotation(rotation));
						break;
					case 4:
					{
						ClientSlot clientSlot = ExistingSlot(index);
						if (clientSlot != null)
						{
							ResetSlot(clientSlot);
						}
						break;
					}
					case 5:
						clientAnchor = new Vector3Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.y), Mathf.RoundToInt(position.z));
						hasClientAnchor = true;
						break;
					}
				}
			}
			catch (FormatException)
			{
				ClientMalformed++;
			}
		}

		private void NoteSequence(ushort sequence)
		{
			if (haveSequence)
			{
				int num = (ushort)(sequence - lastSequence);
				if (num == 0 || num >= 32768)
				{
					return;
				}
				if (num > 1)
				{
					ClientLostMessages += num - 1;
				}
			}
			lastSequence = sequence;
			haveSequence = true;
		}

		private void BindClient(ushort index, ulong networkObjectId, double time)
		{
			ClientSlot clientSlot = SlotFor(index);
			if (!clientSlot.Bound || clientSlot.NetworkObjectId != networkObjectId)
			{
				ResetSlot(clientSlot);
				clientSlot.Bound = true;
				clientSlot.NetworkObjectId = networkObjectId;
				clientSlot.BoundAt = time;
			}
		}

		private void AcceptSnapshot(ushort index, double time, Vector3 position, Quaternion rotation, byte flags, bool hasScale, Vector3 scale)
		{
			ClientSlot clientSlot = ExistingSlot(index);
			if (clientSlot == null || !clientSlot.Bound)
			{
				ClientUnboundEntries++;
				return;
			}
			if (time < clientSlot.BoundAt || time <= clientSlot.ReleasedAt || !CargoStreamCodec.IsFinite(position) || !clientSlot.Buffer.Insert(time, position, rotation, flags))
			{
				ClientStaleEntries++;
				return;
			}
			if (hasScale && CargoStreamCodec.IsFinite(scale))
			{
				clientSlot.HasScale = true;
				clientSlot.Scale = scale;
			}
			clientSlot.LastSnapshotAt = Time.unscaledTime;
			Activate(clientSlot);
		}

		private void ReleaseClient(ushort index, double time, Vector3 position, Quaternion rotation)
		{
			ClientSlot clientSlot = ExistingSlot(index);
			if (clientSlot == null || !clientSlot.Bound)
			{
				return;
			}
			if (time > clientSlot.ReleasedAt)
			{
				clientSlot.ReleasedAt = time;
			}
			clientSlot.Buffer.DropThrough(time);
			if (clientSlot.Buffer.Count <= 0)
			{
				Deactivate(clientSlot);
				if (clientSlot.Governed)
				{
					bool applyPose = ResolveSlot(clientSlot);
					DropGovernance(clientSlot, applyPose, position, rotation);
				}
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Instance = null;
			Disabled = false;
			BoundEntries = (Acquired = (Released = (Rested = (Teleports = (Deferred = 0)))));
			StateMessages = (StateEntries = (StateBytes = (ControlMessages = (ControlBytes = 0L))));
			ResetClientStatics();
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (Array.IndexOf(Environment.GetCommandLineArgs(), "-alpha-no-cargo-stream") >= 0)
			{
				Disabled = true;
			}
			if (IsEnabled && !(Instance != null))
			{
				GameObject obj = new GameObject("Alpha cargo stream");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				obj.hideFlags = HideFlags.HideInHierarchy;
				obj.AddComponent<CargoStream>();
			}
		}

		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				UnityEngine.Object.Destroy(this);
				return;
			}
			Instance = this;
			AlphaReplicationScheduler.Register(1, this);
		}

		private void OnDestroy()
		{
			if (!(Instance != this))
			{
				ShutdownServer();
				ShutdownClient();
				AlphaReplicationScheduler.Unregister(1, this);
				Instance = null;
			}
		}

		internal static string DescribeStats()
		{
			return $"[CargoStream] host: bound {BoundEntries}, acquired {Acquired}, released {Released}, rested {Rested}, teleports {Teleports}, " + $"deferred {Deferred}; state {StateMessages} msgs / {StateEntries} entries / {StateBytes} B; control {ControlMessages} msgs / {ControlBytes} B. " + DescribeClientStats();
		}

		internal static void YieldToRiderServer(HandheldItem item)
		{
			CargoStream instance = Instance;
			if (IsEnabled && !(instance == null) && !(instance.serverManager == null) && item is HayPiecePickup hayPiecePickup && instance.entriesByItem.TryGetValue(hayPiecePickup.GetInstanceID(), out var value) && value.Governed)
			{
				instance.ReleaseServer(value, handBack: true, teleport: false);
			}
		}

		private void LateUpdate()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!IsEnabled || !(singleton != null) || !singleton.IsListening || !singleton.IsServer || singleton.ShutdownInProgress || singleton.CustomMessagingManager == null)
			{
				if (!(serverManager == null))
				{
					if (singleton == serverManager && singleton.IsListening && !singleton.ShutdownInProgress)
					{
						HandBackAllServer();
					}
					ShutdownServer();
				}
				return;
			}
			if (serverManager != singleton || serverMessaging != singleton.CustomMessagingManager)
			{
				ShutdownServer();
				StartServer(singleton);
			}
			EnsureSampledServer();
			for (int i = 0; i < clientList.Count; i++)
			{
				FlushControl(clientList[i]);
			}
			if (!AlphaReplicationScheduler.IsInstalled && selfSentTick != lastSampledTick)
			{
				selfSentTick = lastSampledTick;
				for (int j = 0; j < clientList.Count; j++)
				{
					SendSelfScheduled(clientList[j].ClientId, 8192);
				}
			}
		}

		private void StartServer(NetworkManager manager)
		{
			serverManager = manager;
			serverMessaging = manager.CustomMessagingManager;
			serverMessaging.RegisterNamedMessageHandler("NIH.Alpha.CargoHello.v1", HandleHelloServer);
			lastSampledTick = (selfSentTick = int.MinValue);
			sampleTime = 0.0;
			offsetReady = false;
			sessionAnchorSet = false;
		}

		private void HandBackAllServer()
		{
			for (int i = 0; i < entries.Count; i++)
			{
				ServerEntry serverEntry = entries[i];
				bool flag = serverEntry.Item != null && serverEntry.Item.IsSpawned && serverEntry.Item.NetworkObjectId == serverEntry.NetworkObjectId;
				if (serverEntry.Governed)
				{
					ReleaseServer(serverEntry, flag, flag);
				}
			}
			for (int j = 0; j < clientList.Count; j++)
			{
				FlushControl(clientList[j]);
			}
		}

		private void ShutdownServer()
		{
			for (int i = 0; i < entries.Count; i++)
			{
				ServerEntry serverEntry = entries[i];
				if (serverEntry.Governed)
				{
					RestoreThresholds(serverEntry);
				}
				serverEntry.Governed = false;
			}
			entries.Clear();
			entriesByItem.Clear();
			Array.Clear(entriesByIndex, 0, entriesByIndex.Length);
			freeIndices.Clear();
			nextIndex = 1;
			clients.Clear();
			clientList.Clear();
			pendingHellos.Clear();
			if (serverMessaging != null)
			{
				try
				{
					serverMessaging.UnregisterNamedMessageHandler("NIH.Alpha.CargoHello.v1");
				}
				catch (Exception)
				{
				}
			}
			serverMessaging = null;
			serverManager = null;
			lastSampledTick = (selfSentTick = int.MinValue);
			sessionAnchorSet = false;
		}

		private void HandleHelloServer(ulong senderClientId, FastBufferReader reader)
		{
			if (!(serverManager == null) && senderClientId != 0L)
			{
				byte value;
				try
				{
					reader.ReadValueSafe(out value, default(FastBufferWriter.ForPrimitives));
				}
				catch (Exception)
				{
					return;
				}
				if (value != 1)
				{
					Debug.LogWarning($"[CargoStream] Player {senderClientId} speaks cargo stream version {value}, not {(byte)1}; not streaming to it.");
				}
				else if (!pendingHellos.Contains(senderClientId))
				{
					pendingHellos.Add(senderClientId);
				}
			}
		}

		private int NextVersion()
		{
			versionCounter = ((versionCounter == int.MaxValue) ? 1 : (versionCounter + 1));
			return versionCounter;
		}

		private void UpdatePhysicsClock(NetworkManager manager)
		{
			if (offsetFrame != Time.frameCount)
			{
				offsetFrame = Time.frameCount;
				double num = manager.ServerTime.Time - Time.timeAsDouble;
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

		private void EnsureSampledServer()
		{
			NetworkManager networkManager = serverManager;
			if (!(networkManager == null))
			{
				int tick = networkManager.ServerTime.Tick;
				if (tick != lastSampledTick)
				{
					lastSampledTick = tick;
					UpdatePhysicsClock(networkManager);
					double num = (offsetReady ? (Time.fixedTimeAsDouble + (double)Time.fixedDeltaTime + frameServerOffset) : networkManager.ServerTime.Time);
					sampleTime = ((num > sampleTime) ? num : (sampleTime + 0.0001));
					ProcessHellos(networkManager);
					DropDisconnectedClients(networkManager);
					GatherServer();
				}
			}
		}

		private static bool IsConnected(NetworkManager manager, ulong clientId)
		{
			IReadOnlyList<ulong> connectedClientsIds = manager.ConnectedClientsIds;
			for (int i = 0; i < connectedClientsIds.Count; i++)
			{
				if (connectedClientsIds[i] == clientId)
				{
					return true;
				}
			}
			return false;
		}

		private void ProcessHellos(NetworkManager manager)
		{
			for (int i = 0; i < pendingHellos.Count; i++)
			{
				ulong num = pendingHellos[i];
				if (IsConnected(manager, num))
				{
					if (clients.TryGetValue(num, out var value))
					{
						clientList.Remove(value);
					}
					ClientState clientState = new ClientState
					{
						ClientId = num
					};
					clientState.EnsureCapacity(entriesByIndex.Length);
					clients[num] = clientState;
					clientList.Add(clientState);
				}
			}
			pendingHellos.Clear();
		}

		private void DropDisconnectedClients(NetworkManager manager)
		{
			for (int num = clientList.Count - 1; num >= 0; num--)
			{
				if (!IsConnected(manager, clientList[num].ClientId))
				{
					clients.Remove(clientList[num].ClientId);
					clientList.RemoveAt(num);
				}
			}
		}

		private void GatherServer()
		{
			gatherStamp++;
			HayPiecePickup.CopySpawnedPickups(gatherScratch);
			for (int i = 0; i < gatherScratch.Count; i++)
			{
				HayPiecePickup hayPiecePickup = gatherScratch[i];
				if (hayPiecePickup == null)
				{
					continue;
				}
				entriesByItem.TryGetValue(hayPiecePickup.GetInstanceID(), out var value);
				if (value != null && value.NetworkObjectId != hayPiecePickup.NetworkObjectId)
				{
					UnbindServer(value);
					value = null;
				}
				bool flag = IsEligibleServer(hayPiecePickup);
				if (value == null)
				{
					if (!flag)
					{
						continue;
					}
					value = BindServer(hayPiecePickup);
					if (value == null)
					{
						continue;
					}
				}
				value.SeenStamp = gatherStamp;
				if (!flag || !TransformUsable(value.Transform))
				{
					if (value.Governed)
					{
						ReleaseServer(value, handBack: true, teleport: true);
					}
				}
				else if (value.Governed || AcquireServer(value))
				{
					SampleServer(value);
				}
			}
			gatherScratch.Clear();
			for (int num = entries.Count - 1; num >= 0; num--)
			{
				if (entries[num].SeenStamp != gatherStamp)
				{
					UnbindServer(entries[num]);
				}
			}
		}

		private static bool IsEligibleServer(HayPiecePickup pickup)
		{
			if (!pickup.IsSpawned || !pickup.IsServer)
			{
				return false;
			}
			Rigidbody body = pickup.Body;
			if (body == null || body.isKinematic || !body.detectCollisions)
			{
				return false;
			}
			if (!pickup.IsWorldPickup || pickup.IsSecuredAsCargo || pickup.IsSecuredInWheelbarrow || pickup.IsBalePhysicsStaged || pickup.IsCarriedByBird)
			{
				return false;
			}
			if (pickup.transform.parent == null)
			{
				return !ConveyorRider.IsRiding(body);
			}
			return false;
		}

		private static bool TransformUsable(NetworkTransform networkTransform)
		{
			if (networkTransform != null && networkTransform.enabled && networkTransform.IsSpawned && networkTransform.CanCommitToTransform && !networkTransform.InLocalSpace)
			{
				return !networkTransform.SwitchTransformSpaceWhenParented;
			}
			return false;
		}

		private ServerEntry BindServer(HayPiecePickup pickup)
		{
			if (!pickup.TryGetComponent<NetworkTransform>(out var component))
			{
				return null;
			}
			ushort num = AllocateIndex();
			if (num == 0)
			{
				return null;
			}
			ServerEntry serverEntry = new ServerEntry
			{
				Item = pickup,
				Body = pickup.Body,
				Transform = component,
				InstanceId = pickup.GetInstanceID(),
				NetworkObjectId = pickup.NetworkObjectId,
				Index = num,
				ListIndex = entries.Count,
				BindVersion = NextVersion()
			};
			entries.Add(serverEntry);
			entriesByItem[serverEntry.InstanceId] = serverEntry;
			if (num >= entriesByIndex.Length)
			{
				int num2;
				for (num2 = entriesByIndex.Length; num2 <= num; num2 *= 2)
				{
				}
				Array.Resize(ref entriesByIndex, Math.Min(num2, 65536));
			}
			entriesByIndex[num] = serverEntry;
			BoundEntries++;
			return serverEntry;
		}

		private ushort AllocateIndex()
		{
			if (freeIndices.Count > 0 && sampleTime - freeIndices.Peek().FreedAt >= 2.0)
			{
				return freeIndices.Dequeue().Index;
			}
			if (nextIndex <= 65535)
			{
				return (ushort)nextIndex++;
			}
			return 0;
		}

		private void UnbindServer(ServerEntry entry)
		{
			bool flag = entry.Item != null && entry.Item.IsSpawned && entry.Item.NetworkObjectId == entry.NetworkObjectId;
			if (entry.Governed)
			{
				ReleaseServer(entry, flag, flag);
			}
			for (int i = 0; i < clientList.Count; i++)
			{
				ClientState clientState = clientList[i];
				if (entry.Index < clientState.AnnouncedBind.Length && clientState.AnnouncedBind[entry.Index] == entry.BindVersion)
				{
					clientState.AnnouncedBind[entry.Index] = 0;
					clientState.Unbinds.Add(entry.Index);
				}
			}
			if (entriesByItem.TryGetValue(entry.InstanceId, out var value) && value == entry)
			{
				entriesByItem.Remove(entry.InstanceId);
			}
			if (entry.Index < entriesByIndex.Length && entriesByIndex[entry.Index] == entry)
			{
				entriesByIndex[entry.Index] = null;
			}
			freeIndices.Enqueue(new FreeIndex
			{
				Index = entry.Index,
				FreedAt = sampleTime
			});
			int num = entries.Count - 1;
			if (entry.ListIndex >= 0 && entry.ListIndex <= num && entries[entry.ListIndex] == entry)
			{
				ServerEntry serverEntry = entries[num];
				entries[entry.ListIndex] = serverEntry;
				serverEntry.ListIndex = entry.ListIndex;
				entries.RemoveAt(num);
			}
			entry.ListIndex = -1;
		}

		private bool AcquireServer(ServerEntry entry)
		{
			NetworkTransform networkTransform = entry.Transform;
			if (NetworkTransformMute.IsHeldBy(networkTransform, NetworkTransformMute.Owner.BeltRide) && !ConveyorRider.IsRiding(entry.Body))
			{
				NetworkTransformMute.Release(networkTransform, NetworkTransformMute.Owner.BeltRide);
				NetworkTransformMute.StaleTokensReleased++;
			}
			if (!NetworkTransformMute.Acquire(networkTransform, NetworkTransformMute.Owner.CargoStream, exclusive: true))
			{
				return false;
			}
			entry.Governed = true;
			entry.GovernVersion = NextVersion();
			entry.HasSample = false;
			entry.StillTicks = 0;
			entry.AtRest = false;
			Acquired++;
			return true;
		}

		private static void RestoreThresholds(ServerEntry entry)
		{
			NetworkTransformMute.Release(entry.Transform, NetworkTransformMute.Owner.CargoStream);
		}

		private void ReleaseServer(ServerEntry entry, bool handBack, bool teleport)
		{
			if (!entry.Governed)
			{
				return;
			}
			entry.Governed = false;
			RestoreThresholds(entry);
			entry.HasSample = false;
			entry.AtRest = false;
			entry.StillTicks = 0;
			Released++;
			if (!handBack || entry.Item == null)
			{
				return;
			}
			Transform transform = entry.Item.transform;
			transform.GetPositionAndRotation(out var position, out var rotation);
			NetworkTransform networkTransform = entry.Transform;
			if (teleport && networkTransform != null && networkTransform.IsSpawned && networkTransform.CanCommitToTransform)
			{
				networkTransform.Teleport(position, rotation, transform.localScale);
			}
			uint rotation2 = CargoStreamCodec.PackRotation(rotation);
			for (int i = 0; i < clientList.Count; i++)
			{
				ClientState clientState = clientList[i];
				if (entry.Index < clientState.SentGovern.Length && clientState.SentGovern[entry.Index] == entry.GovernVersion)
				{
					clientState.Releases.Add(new PendingRelease
					{
						Index = entry.Index,
						Position = position,
						Rotation = rotation2
					});
				}
			}
		}

		private void SampleServer(ServerEntry entry)
		{
			Rigidbody body = entry.Body;
			Vector3 position = body.position;
			if (!CargoStreamCodec.IsFinite(position))
			{
				return;
			}
			Quaternion quaternion = CargoStreamCodec.Normalize(body.rotation);
			bool flag = body.IsSleeping();
			float num = (flag ? 0f : body.linearVelocity.magnitude);
			float angularSpeed = (flag ? 0f : body.angularVelocity.magnitude);
			float num2 = 0f;
			float stepDegrees = 0f;
			if (entry.HasSample)
			{
				num2 = Vector3.Distance(position, entry.Position);
				stepDegrees = Quaternion.Angle(quaternion, entry.Rotation);
				float num3 = (float)Math.Max(0.001, sampleTime - entry.SampleTime);
				if (num2 > Mathf.Max(num, entry.Speed) * num3 * 1.5f + 0.5f)
				{
					entry.TeleportVersion = NextVersion();
					Teleports++;
				}
			}
			bool flag2 = CargoStreamCodec.IsStill(flag, num, angularSpeed, num2, stepDegrees);
			entry.StillTicks = CargoStreamCodec.NextStillTicks(entry.StillTicks, flag2, flag);
			entry.Position = position;
			entry.Rotation = quaternion;
			entry.Speed = num;
			entry.SampleTime = sampleTime;
			entry.HasSample = true;
			Vector3 localScale = entry.Item.transform.localScale;
			bool flag3 = entry.ScaleVersion == 0 || (localScale - entry.Scale).sqrMagnitude > 1E-08f;
			if (flag3)
			{
				entry.Scale = localScale;
				entry.ScaleVersion = NextVersion();
			}
			if (entry.AtRest)
			{
				if (!flag2 || CargoStreamCodec.NeedsSend(entry.RestPosition, entry.RestRotation, position, quaternion))
				{
					entry.AtRest = false;
					entry.StillTicks = 0;
				}
				else if (flag3)
				{
					entry.RestVersion = NextVersion();
				}
			}
			else if (CargoStreamCodec.IsAtRest(entry.StillTicks))
			{
				entry.AtRest = true;
				entry.RestPosition = position;
				entry.RestRotation = quaternion;
				entry.RestVersion = NextVersion();
				Rested++;
			}
		}

		public void CollectCandidates(ulong clientId, List<AlphaCandidate> into)
		{
			if (into == null || !TryGetClient(clientId, out var client))
			{
				return;
			}
			FlushControl(client);
			List<Candidate> candidates = client.Candidates;
			if (candidates.Count == 0)
			{
				return;
			}
			int num = (NetworkBacklog.HoldBulk ? 512 : 4096);
			int num2 = 0;
			for (int i = 0; i < candidates.Count; i++)
			{
				num2 += ControlRecordBytes(candidates[i]);
			}
			if (num2 > num)
			{
				candidates.Sort(ByPriorityDescending);
			}
			Vector3Int anchor = EnsureSessionAnchor(candidates[0].Entry.Position);
			BeginControl();
			if (!client.AnchorSent)
			{
				CargoStreamCodec.WriteAnchor(controlPacket, anchor);
				controlRecords++;
				client.AnchorSent = true;
			}
			int num3 = 0;
			for (int j = 0; j < candidates.Count; j++)
			{
				Candidate candidate = candidates[j];
				ServerEntry entry = candidate.Entry;
				int num4 = ControlRecordBytes(in candidate);
				if (num4 > 0)
				{
					if (num3 + num4 > num)
					{
						Deferred++;
						continue;
					}
					num3 += num4;
				}
				if (candidate.Bind)
				{
					ReserveControl(client, CargoStreamCodec.BindRecordBytes(entry.NetworkObjectId));
					CargoStreamCodec.WriteBind(controlPacket, entry.Index, entry.NetworkObjectId);
					controlRecords++;
					client.AnnouncedBind[entry.Index] = entry.BindVersion;
				}
				if (candidate.Rest)
				{
					WriteRestRecord(client, in candidate);
					continue;
				}
				bool flag = CargoStreamCodec.TryQuantize(entry.Position, anchor, out var _, out var _, out var _);
				into.Add(new AlphaCandidate
				{
					Key = entry.NetworkObjectId,
					Tag = entry.Index,
					Position = entry.Position,
					Speed = entry.Speed,
					Importance = ((candidate.First || candidate.Teleport) ? 2f : 1f),
					SizeHint = CargoStreamCodec.ScheduledEntryBytes(entry.Index, !flag, candidate.Scale, fullTime: false)
				});
			}
			SendControl(client);
			candidates.Clear();
			client.CandidateBytes = 0;
			client.CandidateTopPriority = 0f;
		}

		public int Write(ref FastBufferWriter writer, AlphaCandidate candidate)
		{
			if (!IsEnabled || serverManager == null || !sessionAnchorSet || !clients.TryGetValue(candidate.ClientId, out var value))
			{
				return 0;
			}
			int num = candidate.Tag;
			if (num <= 0 || num >= entriesByIndex.Length)
			{
				return 0;
			}
			ServerEntry serverEntry = entriesByIndex[num];
			if (serverEntry == null || serverEntry.NetworkObjectId != candidate.Key || !serverEntry.Governed || !serverEntry.HasSample || serverEntry.AtRest)
			{
				return 0;
			}
			value.EnsureCapacity(entriesByIndex.Length);
			if (value.AnnouncedBind[num] != serverEntry.BindVersion)
			{
				return 0;
			}
			bool num2 = value.SentGovern[num] == serverEntry.GovernVersion;
			bool flag = !num2 || value.SentScale[num] != serverEntry.ScaleVersion;
			bool teleport = num2 && value.SentTeleport[num] != serverEntry.TeleportVersion;
			uint num3 = CargoStreamCodec.PackRotation(serverEntry.Rotation);
			double tickTime = (double)candidate.ServerTick / (double)Math.Max(1u, serverManager.NetworkConfig.TickRate);
			entryPacket.Reset();
			CargoStreamCodec.WriteScheduledEntry(entryPacket, serverEntry.Index, sampleTime, tickTime, serverEntry.Position, num3, teleport, flag, serverEntry.Scale, sessionAnchor, out var sentPosition);
			writer.WriteBytesSafe(entryPacket.Data, entryPacket.Length);
			value.SentGovern[num] = serverEntry.GovernVersion;
			value.SentTeleport[num] = serverEntry.TeleportVersion;
			if (flag)
			{
				value.SentScale[num] = serverEntry.ScaleVersion;
			}
			value.SentPosition[num] = sentPosition;
			value.SentRotation[num] = CargoStreamCodec.UnpackRotation(num3);
			value.SentTime[num] = sampleTime;
			StateEntries++;
			StateBytes += entryPacket.Length;
			return entryPacket.Length;
		}

		private static int ControlRecordBytes(in Candidate candidate)
		{
			return (candidate.Bind ? CargoStreamCodec.BindRecordBytes(candidate.Entry.NetworkObjectId) : 0) + (candidate.Rest ? CargoStreamCodec.RestRecordBytes(candidate.Scale) : 0);
		}

		private Vector3Int EnsureSessionAnchor(Vector3 fallback)
		{
			if (sessionAnchorSet)
			{
				return sessionAnchor;
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			Vector3 vector = ((activeServerDirector != null) ? activeServerDirector.DomeCenterWorld : fallback);
			if (!CargoStreamCodec.IsFinite(vector))
			{
				vector = (CargoStreamCodec.IsFinite(fallback) ? fallback : Vector3.zero);
			}
			sessionAnchor = CargoStreamCodec.SessionAnchor(vector);
			sessionAnchorSet = true;
			return sessionAnchor;
		}

		private int SendSelfScheduled(ulong clientId, int maxBytes)
		{
			if (!TryGetClient(clientId, out var client))
			{
				return 0;
			}
			int num = FlushControl(client);
			if (client.Candidates.Count == 0 || maxBytes <= 0)
			{
				return num;
			}
			taken.Clear();
			if (client.CandidateBytes <= maxBytes)
			{
				taken.AddRange(client.Candidates);
				client.Candidates.Clear();
				client.CandidateBytes = 0;
				client.CandidateTopPriority = 0f;
			}
			else
			{
				client.Candidates.Sort(ByPriorityDescending);
				kept.Clear();
				int num2 = maxBytes;
				int num3 = 0;
				float num4 = 0f;
				for (int i = 0; i < client.Candidates.Count; i++)
				{
					Candidate item = client.Candidates[i];
					if (item.Bytes <= num2)
					{
						taken.Add(item);
						num2 -= item.Bytes;
					}
					else
					{
						kept.Add(item);
						num3 += item.Bytes;
						num4 = Mathf.Max(num4, item.Priority);
					}
				}
				client.Candidates.Clear();
				client.Candidates.AddRange(kept);
				client.CandidateBytes = num3;
				client.CandidateTopPriority = num4;
				Deferred += kept.Count;
			}
			return num + WriteUpdates(client);
		}

		private bool TryGetClient(ulong clientId, out ClientState client)
		{
			client = null;
			if (!IsEnabled || serverManager == null)
			{
				return false;
			}
			EnsureSampledServer();
			if (!clients.TryGetValue(clientId, out client))
			{
				return false;
			}
			if (client.CandidatesTick != lastSampledTick)
			{
				BuildCandidates(client);
			}
			return true;
		}

		private bool TryGetListener(ulong clientId, out Vector3 position)
		{
			position = default;
			IReadOnlyDictionary<ulong, NetworkClient> readOnlyDictionary = ((serverManager != null) ? serverManager.ConnectedClients : null);
			if (readOnlyDictionary == null || !readOnlyDictionary.TryGetValue(clientId, out var value) || value == null || value.PlayerObject == null)
			{
				return false;
			}
			position = value.PlayerObject.transform.position;
			return true;
		}

		private void BuildCandidates(ClientState client)
		{
			client.Candidates.Clear();
			client.CandidateBytes = 0;
			client.CandidateTopPriority = 0f;
			client.CandidatesTick = lastSampledTick;
			client.EnsureCapacity(entriesByIndex.Length);
			bool flag = TryGetListener(client.ClientId, out var position);
			for (int i = 0; i < entries.Count; i++)
			{
				ServerEntry serverEntry = entries[i];
				if (!serverEntry.Governed || !serverEntry.HasSample)
				{
					continue;
				}
				int index = serverEntry.Index;
				bool flag2 = client.SentGovern[index] == serverEntry.GovernVersion;
				bool flag3 = !flag2 || client.SentScale[index] != serverEntry.ScaleVersion;
				bool num;
				if (!serverEntry.AtRest)
				{
					if (!(!flag2 | flag3) && client.SentTeleport[index] == serverEntry.TeleportVersion && !(sampleTime - client.SentTime[index] >= 1.0))
					{
						num = CargoStreamCodec.NeedsSend(client.SentPosition[index], client.SentRotation[index], serverEntry.Position, serverEntry.Rotation);
						goto IL_0131;
					}
				}
				else if (flag2)
				{
					num = client.SentRest[index] != serverEntry.RestVersion;
					goto IL_0131;
				}
				goto IL_0136;
				IL_0131:
				if (!num)
				{
					continue;
				}
				goto IL_0136;
				IL_0136:
				NetworkObject networkObject = ((serverEntry.Item != null) ? serverEntry.Item.NetworkObject : null);
				if (!(networkObject == null) && networkObject.IsNetworkVisibleTo(client.ClientId))
				{
					bool flag4 = client.AnnouncedBind[index] != serverEntry.BindVersion;
					int num2 = (serverEntry.AtRest ? CargoStreamCodec.RestRecordBytes(flag3) : CargoStreamCodec.StateEntryBytesEstimate(flag3));
					if (flag4)
					{
						num2 += CargoStreamCodec.BindRecordBytes(serverEntry.NetworkObjectId);
					}
					float distanceMetres = (flag ? Vector3.Distance(position, serverEntry.Position) : 0f);
					float secondsSinceSent = (flag2 ? ((float)(sampleTime - client.SentTime[index])) : 5f);
					float num3 = CargoStreamCodec.Priority(distanceMetres, secondsSinceSent, serverEntry.Speed, serverEntry.AtRest, !flag2);
					client.Candidates.Add(new Candidate
					{
						Entry = serverEntry,
						Priority = num3,
						Bytes = num2,
						Rest = serverEntry.AtRest,
						Bind = flag4,
						Scale = flag3,
						First = !flag2,
						Teleport = (flag2 && client.SentTeleport[index] != serverEntry.TeleportVersion)
					});
					client.CandidateBytes += num2;
					if (num3 > client.CandidateTopPriority)
					{
						client.CandidateTopPriority = num3;
					}
				}
			}
		}

		private int WriteUpdates(ClientState client)
		{
			int num = 0;
			BeginControl();
			for (int i = 0; i < taken.Count; i++)
			{
				Candidate candidate = taken[i];
				if (candidate.Bind)
				{
					ServerEntry entry = candidate.Entry;
					num += ReserveControl(client, CargoStreamCodec.BindRecordBytes(entry.NetworkObjectId));
					CargoStreamCodec.WriteBind(controlPacket, entry.Index, entry.NetworkObjectId);
					controlRecords++;
					client.AnnouncedBind[entry.Index] = entry.BindVersion;
				}
			}
			moving.Clear();
			for (int j = 0; j < taken.Count; j++)
			{
				Candidate candidate2 = taken[j];
				if (!candidate2.Rest)
				{
					moving.Add(candidate2);
				}
				else
				{
					num += WriteRestRecord(client, in candidate2);
				}
			}
			num += SendControl(client);
			num += WriteStates(client);
			taken.Clear();
			moving.Clear();
			return num;
		}

		private int WriteRestRecord(ClientState client, in Candidate candidate)
		{
			ServerEntry entry = candidate.Entry;
			int index = entry.Index;
			uint num = CargoStreamCodec.PackRotation(entry.RestRotation);
			int result = ReserveControl(client, CargoStreamCodec.RestRecordBytes(candidate.Scale));
			CargoStreamCodec.WriteRest(controlPacket, entry.Index, entry.RestPosition, num, candidate.Scale, entry.Scale);
			controlRecords++;
			client.SentGovern[index] = entry.GovernVersion;
			client.SentRest[index] = entry.RestVersion;
			client.SentTeleport[index] = entry.TeleportVersion;
			if (candidate.Scale)
			{
				client.SentScale[index] = entry.ScaleVersion;
			}
			client.SentPosition[index] = entry.RestPosition;
			client.SentRotation[index] = CargoStreamCodec.UnpackRotation(num);
			client.SentTime[index] = sampleTime;
			return result;
		}

		private int WriteStates(ClientState client)
		{
			if (moving.Count == 0)
			{
				return 0;
			}
			moving.Sort(ByIndex);
			Vector3 vector = moving[0].Entry.Position;
			Vector3 vector2 = vector;
			for (int i = 1; i < moving.Count; i++)
			{
				vector = Vector3.Min(vector, moving[i].Entry.Position);
				vector2 = Vector3.Max(vector2, moving[i].Entry.Position);
			}
			Vector3 fallback = (TryGetListener(client.ClientId, out var position) ? position : vector);
			Vector3Int anchor = CargoStreamCodec.ChooseAnchor(vector, vector2, fallback);
			int num = 0;
			int num2 = 0;
			int previousIndex = 0;
			CargoStreamCodec.BeginState(statePacket, client.Sequence++, sampleTime, anchor);
			for (int j = 0; j < moving.Count; j++)
			{
				Candidate candidate = moving[j];
				ServerEntry entry = candidate.Entry;
				int index = entry.Index;
				if (num2 > 0 && statePacket.Length + 31 > 1000)
				{
					num += SendState(client, num2);
					num2 = 0;
					previousIndex = 0;
					CargoStreamCodec.BeginState(statePacket, client.Sequence++, sampleTime, anchor);
				}
				bool teleport = client.SentGovern[index] == entry.GovernVersion && client.SentTeleport[index] != entry.TeleportVersion;
				uint num3 = CargoStreamCodec.PackRotation(entry.Rotation);
				CargoStreamCodec.WriteStateEntry(statePacket, ref previousIndex, entry.Index, entry.Position, num3, teleport, candidate.Scale, entry.Scale, anchor, out var sentPosition);
				num2++;
				client.SentGovern[index] = entry.GovernVersion;
				client.SentTeleport[index] = entry.TeleportVersion;
				if (candidate.Scale)
				{
					client.SentScale[index] = entry.ScaleVersion;
				}
				client.SentPosition[index] = sentPosition;
				client.SentRotation[index] = CargoStreamCodec.UnpackRotation(num3);
				client.SentTime[index] = sampleTime;
			}
			return num + SendState(client, num2);
		}

		private int SendState(ClientState client, int count)
		{
			if (count == 0)
			{
				return 0;
			}
			CargoStreamCodec.FinishState(statePacket, count);
			int num = Send(client.ClientId, "NIH.Alpha.CargoState.v1", statePacket, NetworkDelivery.Unreliable);
			StateMessages++;
			StateEntries += count;
			StateBytes += num;
			return num;
		}

		private int FlushControl(ClientState client)
		{
			if (client.Releases.Count == 0 && client.Unbinds.Count == 0)
			{
				return 0;
			}
			int num = 0;
			BeginControl();
			for (int i = 0; i < client.Releases.Count; i++)
			{
				PendingRelease pendingRelease = client.Releases[i];
				num += ReserveControl(client, 19);
				CargoStreamCodec.WriteRelease(controlPacket, pendingRelease.Index, pendingRelease.Position, pendingRelease.Rotation);
				controlRecords++;
			}
			for (int j = 0; j < client.Unbinds.Count; j++)
			{
				num += ReserveControl(client, 3);
				CargoStreamCodec.WriteUnbind(controlPacket, client.Unbinds[j]);
				controlRecords++;
			}
			client.Releases.Clear();
			client.Unbinds.Clear();
			return num + SendControl(client);
		}

		private void BeginControl()
		{
			CargoStreamCodec.BeginControl(controlPacket, sampleTime);
			controlRecords = 0;
		}

		private int ReserveControl(ClientState client, int recordBytes)
		{
			if (controlRecords == 0 || controlPacket.Length + recordBytes <= 1000)
			{
				return 0;
			}
			int result = SendControl(client);
			BeginControl();
			return result;
		}

		private int SendControl(ClientState client)
		{
			if (controlRecords == 0)
			{
				return 0;
			}
			CargoStreamCodec.FinishControl(controlPacket, controlRecords);
			int num = Send(client.ClientId, "NIH.Alpha.CargoControl.v1", controlPacket, NetworkDelivery.ReliableSequenced);
			ControlMessages++;
			ControlBytes += num;
			controlRecords = 0;
			return num;
		}

		private int Send(ulong clientId, string messageName, CargoPacket packet, NetworkDelivery delivery)
		{
			if (serverMessaging == null || packet.Length == 0)
			{
				return 0;
			}
			using FastBufferWriter messageStream = new FastBufferWriter(packet.Length, Allocator.Temp);
			messageStream.WriteBytesSafe(packet.Data, packet.Length);
			serverMessaging.SendNamedMessage(messageName, clientId, messageStream, delivery);
			return packet.Length;
		}
	}
}
