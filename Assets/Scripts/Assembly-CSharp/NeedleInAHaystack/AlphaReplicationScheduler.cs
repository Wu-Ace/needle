using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(10000)]
	public sealed class AlphaReplicationScheduler : MonoBehaviour
	{
		private sealed class Window
		{
			public readonly long[] Totals;

			public readonly float[] Rates;

			private readonly long[] previous;

			private double since = -1.0;

			public Window(int counters)
			{
				Totals = new long[counters];
				Rates = new float[counters];
				previous = new long[counters];
			}

			public void Roll(double now)
			{
				if (since < 0.0)
				{
					since = now;
					Array.Copy(Totals, previous, Totals.Length);
					return;
				}
				double num = now - since;
				if (!(num < 1.0))
				{
					for (int i = 0; i < Totals.Length; i++)
					{
						Rates[i] = (float)((double)(Totals[i] - previous[i]) / num);
						previous[i] = Totals[i];
					}
					since = now;
				}
			}

			public void Reset()
			{
				Array.Clear(Totals, 0, Totals.Length);
				Array.Clear(Rates, 0, Rates.Length);
				Array.Clear(previous, 0, previous.Length);
				since = -1.0;
			}
		}

		private struct AgeEntry
		{
			public int LastSent;

			public int LastOffered;
		}

		private sealed class ClientState
		{
			public readonly ulong ClientId;

			public readonly double FirstSeenAt;

			public readonly AlphaBandwidthController Controller = new AlphaBandwidthController(TargetBytesPerSecond, MinimumBytesPerSecond);

			public readonly AlphaTickPacker Packer = new AlphaTickPacker();

			public readonly Dictionary<(byte, ulong), AgeEntry> Ages = new Dictionary<(byte, ulong), AgeEntry>();

			public readonly Window Window = new Window(5);

			public ulong TransportId = ulong.MaxValue;

			public NetworkBacklog.Link Link;

			public bool LinkKnown;

			public double LastLinkSampledAt = double.NaN;

			public ushort Sequence;

			public int LastPacketTick = int.MinValue;

			public double LastCongestionLogAt = double.NegativeInfinity;

			public bool CongestionLogged;

			public ClientState(ulong clientId, double now)
			{
				ClientId = clientId;
				FirstSeenAt = now;
			}
		}

		private sealed class PriorityOrder : IComparer<AlphaCandidate>
		{
			public static readonly PriorityOrder Instance = new PriorityOrder();

			public int Compare(AlphaCandidate a, AlphaCandidate b)
			{
				int num = b.Priority.CompareTo(a.Priority);
				if (num != 0)
				{
					return num;
				}
				num = a.SourceId.CompareTo(b.SourceId);
				if (num == 0)
				{
					return a.Key.CompareTo(b.Key);
				}
				return num;
			}
		}

		public const string MessageName = "NIH.Alpha.Budget.v1";

		private const double LinkSampleSeconds = 0.25;

		private const double LinkStaleSeconds = 1.0;

		private const int MaxCatchUpTicks = 30;

		private const int PruneEveryTicks = 300;

		private const int ForgetAfterTicks = 300;

		private const int HeartbeatTicks = 15;

		private const double ReadyFallbackSeconds = 30.0;

		private const double DiagnosticsSeconds = 2.0;

		private const double CongestionLogRepeatSeconds = 10.0;

		private static readonly IAlphaReplicationSource[] SourcesById = new IAlphaReplicationSource[256];

		private static readonly List<byte> RegisteredIds = new List<byte>();

		private static readonly HashSet<string> ReportedFailures = new HashSet<string>();

		private static AlphaReplicationScheduler instance;

		private static bool diagnostics;

		private const int SentBytes = 0;

		private const int SentPackets = 1;

		private const int SentRecords = 2;

		private const int Deferred = 3;

		private const int Dropped = 4;

		private const int ReceivedBytes = 0;

		private const int ReceivedPackets = 1;

		private const int ReceivedRecords = 2;

		private const int Lost = 3;

		private const int Late = 4;

		private const int Rejected = 5;

		private NetworkManager boundManager;

		private CustomMessagingManager boundMessaging;

		private NetworkSceneManager boundScenes;

		private bool handlerRegistered;

		private readonly Dictionary<ulong, ClientState> clients = new Dictionary<ulong, ClientState>();

		private readonly HashSet<ulong> readyClients = new HashSet<ulong>();

		private readonly List<ulong> departedClients = new List<ulong>();

		private readonly List<AlphaCandidate> candidates = new List<AlphaCandidate>();

		private readonly List<(byte, ulong)> expiredKeys = new List<(byte, ulong)>();

		private readonly Window received = new Window(6);

		private bool hasReceivedSequence;

		private ushort lastReceivedSequence;

		private FastBufferWriter packet;

		private FastBufferWriter scratch;

		private Func<int, int> hintOf;

		private Func<int, int> writeRecord;

		private Action<int> commitRecord;

		private Action openPacket;

		private Action flushPacket;

		private NetworkManager currentManager;

		private ClientState current;

		private int currentTick;

		private int lastTick = int.MinValue;

		private int nextPruneTick;

		private double nextLinkSampleAt;

		private double nextDiagnosticsAt;

		public static int TargetBytesPerSecond { get; set; } = 49152;

		public static int MinimumBytesPerSecond { get; set; } = 6144;

		public static bool IsInstalled => instance != null;

		public static void Register(byte sourceId, IAlphaReplicationSource source)
		{
			if (sourceId == 0 || source == null)
			{
				Debug.LogError($"[AlphaBudget] Source id {sourceId} is reserved or the source is missing.");
				return;
			}
			IAlphaReplicationSource alphaReplicationSource = SourcesById[sourceId];
			if (alphaReplicationSource != null && alphaReplicationSource != source)
			{
				Debug.LogWarning($"[AlphaBudget] Source {sourceId} ({alphaReplicationSource.GetType().Name}) replaced by {source.GetType().Name}.");
			}
			SourcesById[sourceId] = source;
			if (!RegisteredIds.Contains(sourceId))
			{
				RegisteredIds.Add(sourceId);
				RegisteredIds.Sort();
			}
		}

		public static void Unregister(byte sourceId, IAlphaReplicationSource source)
		{
			if (SourcesById[sourceId] == source)
			{
				SourcesById[sourceId] = null;
				RegisteredIds.Remove(sourceId);
			}
		}

		public static bool TryGetViewerPosition(ulong clientId, out Vector3 position)
		{
			return TryGetViewerPosition(NetworkManager.Singleton, clientId, out position);
		}

		public static string Describe()
		{
			if (!(instance != null))
			{
				return "alpha budget: not running";
			}
			return instance.BuildDescription();
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Array.Clear(SourcesById, 0, SourcesById.Length);
			RegisteredIds.Clear();
			ReportedFailures.Clear();
			instance = null;
			diagnostics = false;
			TargetBytesPerSecond = 49152;
			MinimumBytesPerSecond = 6144;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!AlphaNetworking.On || instance != null)
			{
				return;
			}
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			for (int i = 0; i < commandLineArgs.Length; i++)
			{
				int result;
				if (commandLineArgs[i] == "-ctr-netdiag")
				{
					diagnostics = true;
				}
				else if (commandLineArgs[i] == "-ctr-alpha-budget" && i + 1 < commandLineArgs.Length && int.TryParse(commandLineArgs[i + 1], out result) && result > 0)
				{
					TargetBytesPerSecond = Math.Max(MinimumBytesPerSecond, result * 1024);
				}
			}
			GameObject obj = new GameObject("Alpha replication scheduler");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			instance = obj.AddComponent<AlphaReplicationScheduler>();
		}

		private void Awake()
		{
			packet = new FastBufferWriter(1100, Allocator.Persistent);
			scratch = new FastBufferWriter(1090, Allocator.Persistent);
			hintOf = (int index) => candidates[index].SizeHint;
			writeRecord = WriteCandidate;
			commitRecord = CommitCandidate;
			openPacket = OpenPacket;
			flushPacket = FlushPacket;
		}

		private void OnDestroy()
		{
			Unbind();
			if (packet.IsInitialized)
			{
				packet.Dispose();
			}
			if (scratch.IsInitialized)
			{
				scratch.Dispose();
			}
			if (instance == this)
			{
				instance = null;
			}
		}

		private void Update()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || singleton.CustomMessagingManager == null)
			{
				if (boundManager != null || boundMessaging != null)
				{
					Unbind();
				}
			}
			else if (singleton != boundManager || singleton.CustomMessagingManager != boundMessaging || singleton.SceneManager != boundScenes)
			{
				Unbind();
				Bind(singleton);
			}
		}

		private void Bind(NetworkManager manager)
		{
			boundManager = manager;
			boundMessaging = manager.CustomMessagingManager;
			boundScenes = manager.SceneManager;
			lastTick = int.MinValue;
			if (manager.IsServer)
			{
				if (boundScenes != null)
				{
					boundScenes.OnSceneEvent += HandleSceneEvent;
				}
			}
			else
			{
				received.Reset();
				hasReceivedSequence = false;
				boundMessaging.RegisterNamedMessageHandler("NIH.Alpha.Budget.v1", HandlePacket);
				handlerRegistered = true;
			}
		}

		private void Unbind()
		{
			if (handlerRegistered && boundMessaging != null)
			{
				try
				{
					boundMessaging.UnregisterNamedMessageHandler("NIH.Alpha.Budget.v1");
				}
				catch (Exception)
				{
				}
			}
			handlerRegistered = false;
			if (boundScenes != null)
			{
				boundScenes.OnSceneEvent -= HandleSceneEvent;
			}
			boundScenes = null;
			boundMessaging = null;
			boundManager = null;
			clients.Clear();
			readyClients.Clear();
			lastTick = int.MinValue;
			NetworkBacklog.SchedulerHoldsBulk = false;
		}

		private void HandleSceneEvent(SceneEvent sceneEvent)
		{
			if (sceneEvent != null && sceneEvent.SceneEventType == SceneEventType.SynchronizeComplete)
			{
				readyClients.Add(sceneEvent.ClientId);
			}
		}

		private void LateUpdate()
		{
			NetworkManager networkManager = boundManager;
			if (networkManager == null || !networkManager.IsListening)
			{
				return;
			}
			double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
			try
			{
				if (networkManager.IsServer)
				{
					RunServer(networkManager, realtimeSinceStartupAsDouble);
				}
				else
				{
					received.Roll(realtimeSinceStartupAsDouble);
				}
			}
			catch (Exception exception)
			{
				current = null;
				currentManager = null;
				ReportOnce(0, "scheduler", exception);
			}
			if (diagnostics && !(realtimeSinceStartupAsDouble < nextDiagnosticsAt))
			{
				nextDiagnosticsAt = realtimeSinceStartupAsDouble + 2.0;
				string[] array = BuildDescription().Split('\n');
				foreach (string text in array)
				{
					Debug.Log("[AlphaBudget] " + text.Trim());
				}
			}
		}

		private void RunServer(NetworkManager manager, double now)
		{
			int tick = manager.ServerTime.Tick;
			if (lastTick == int.MinValue)
			{
				lastTick = tick;
				nextPruneTick = tick + 300;
				return;
			}
			int num = tick - lastTick;
			if (num <= 0)
			{
				return;
			}
			lastTick = tick;
			num = Math.Min(num, 30);
			float num2 = Mathf.Max(1, (int)manager.NetworkConfig.TickRate);
			bool flag = now >= nextLinkSampleAt;
			if (flag)
			{
				nextLinkSampleAt = now + 0.25;
			}
			bool flag2 = tick >= nextPruneTick;
			if (flag2)
			{
				nextPruneTick = tick + 300;
			}
			ForgetDepartedClients(manager);
			bool flag3 = false;
			IReadOnlyList<ulong> connectedClientsIds = manager.ConnectedClientsIds;
			for (int i = 0; i < connectedClientsIds.Count; i++)
			{
				ulong num3 = connectedClientsIds[i];
				if (num3 == manager.LocalClientId)
				{
					continue;
				}
				if (!clients.TryGetValue(num3, out var value))
				{
					clients.Add(num3, value = new ClientState(num3, now));
				}
				if (flag)
				{
					SampleLink(manager, value, now);
				}
				flag3 |= value.Controller.HoldsBulk;
				value.Packer.Refill(value.Controller.BytesPerSecond / num2, num);
				if (IsReady(manager, value, now))
				{
					if (RegisteredIds.Count > 0)
					{
						PackClient(manager, value, tick);
					}
					if (diagnostics && (long)tick - (long)value.LastPacketTick >= 15)
					{
						SendHeartbeat(manager, value, tick);
					}
				}
				if (flag2)
				{
					PruneAges(value, tick);
				}
				value.Window.Roll(now);
			}
			NetworkBacklog.SchedulerHoldsBulk = flag3;
		}

		private void ForgetDepartedClients(NetworkManager manager)
		{
			if (clients.Count == 0)
			{
				return;
			}
			departedClients.Clear();
			foreach (KeyValuePair<ulong, ClientState> client in clients)
			{
				if (!manager.ConnectedClients.ContainsKey(client.Key))
				{
					departedClients.Add(client.Key);
				}
			}
			for (int i = 0; i < departedClients.Count; i++)
			{
				clients.Remove(departedClients[i]);
				readyClients.Remove(departedClients[i]);
			}
		}

		private bool IsReady(NetworkManager manager, ClientState state, double now)
		{
			if (manager.NetworkConfig.EnableSceneManagement && !readyClients.Contains(state.ClientId))
			{
				return now - state.FirstSeenAt >= 30.0;
			}
			return true;
		}

		private static void SampleLink(NetworkManager manager, ClientState state, double now)
		{
			ulong num = (state.TransportId = manager.GetTransportIdFromClientId(state.ClientId));
			if (num != ulong.MaxValue && NetworkBacklog.TryGetLink(num, out var link) && now - link.SampledAt <= 1.0)
			{
				state.Link = link;
				state.LinkKnown = true;
				if (link.SampledAt.Equals(state.LastLinkSampledAt))
				{
					return;
				}
				state.LastLinkSampledAt = link.SampledAt;
				state.Controller.Observe(now, link.PendingReliableBytes, link.PendingUnreliableBytes, link.QueueMilliseconds, link.PingMilliseconds);
			}
			else
			{
				int pingMilliseconds = -1;
				if (num != ulong.MaxValue)
				{
					try
					{
						ulong currentRtt = manager.NetworkConfig.NetworkTransport.GetCurrentRtt(num);
						if (currentRtt != 0 && currentRtt < int.MaxValue)
						{
							pingMilliseconds = (int)currentRtt;
						}
					}
					catch (Exception)
					{
					}
				}
				state.LinkKnown = false;
				state.Link = default;
				state.Link.PingMilliseconds = pingMilliseconds;
				state.Link.QueueMilliseconds = -1;
				state.Controller.Observe(now, 0, 0, -1, pingMilliseconds);
			}
			LogCongestion(state, now);
		}

		private static void LogCongestion(ClientState state, double now)
		{
			AlphaBandwidthController controller = state.Controller;
			if (controller.Severe || (controller.Congested && controller.BytesPerSecond <= (float)controller.MinimumBytesPerSecond))
			{
				if (!(now - state.LastCongestionLogAt < 10.0))
				{
					state.LastCongestionLogAt = now;
					state.CongestionLogged = true;
					Debug.LogWarning($"[AlphaBudget] Player {state.ClientId}: link congested ({controller.Reason}); " + $"unreliable budget cut to {controller.BytesPerSecond / 1024f:0.0} KB/s{DescribeLink(state)}.");
				}
			}
			else if (state.CongestionLogged && controller.BytesPerSecond >= (float)controller.TargetBytesPerSecond)
			{
				state.CongestionLogged = false;
				Debug.Log($"[AlphaBudget] Player {state.ClientId}: link clear; budget back to " + $"{controller.BytesPerSecond / 1024f:0.0} KB/s.");
			}
		}

		private static string DescribeLink(ClientState state)
		{
			NetworkBacklog.Link link = state.Link;
			string text = ((link.PingMilliseconds > 0) ? $", ping {link.PingMilliseconds} ms (base {state.Controller.BaselinePingMilliseconds})" : "");
			if (!state.LinkKnown)
			{
				return text;
			}
			return $", queue {link.QueueMilliseconds} ms, {link.PendingReliableBytes / 1024} KB reliable and " + $"{link.PendingUnreliableBytes / 1024} KB unreliable waiting, Steam rate " + $"{link.SendRateBytesPerSecond / 1024} KB/s, out {link.OutBytesPerSecond / 1024f:0} KB/s{text}";
		}

		private void PackClient(NetworkManager manager, ClientState state, int tick)
		{
			candidates.Clear();
			for (int i = 0; i < RegisteredIds.Count; i++)
			{
				byte b = RegisteredIds[i];
				IAlphaReplicationSource alphaReplicationSource = SourcesById[b];
				if (alphaReplicationSource == null)
				{
					continue;
				}
				int count = candidates.Count;
				try
				{
					alphaReplicationSource.CollectCandidates(state.ClientId, candidates);
				}
				catch (Exception exception)
				{
					ReportOnce(b, "CollectCandidates", exception);
					if (candidates.Count > count)
					{
						candidates.RemoveRange(count, candidates.Count - count);
					}
					continue;
				}
				for (int j = count; j < candidates.Count; j++)
				{
					AlphaCandidate value = candidates[j];
					value.SourceId = b;
					candidates[j] = value;
				}
			}
			if (candidates.Count == 0)
			{
				return;
			}
			bool flag = TryGetViewerPosition(manager, state.ClientId, out var position);
			for (int k = 0; k < candidates.Count; k++)
			{
				AlphaCandidate value2 = candidates[k];
				(byte, ulong) key = (value2.SourceId, value2.Key);
				if (state.Ages.TryGetValue(key, out var value3))
				{
					value3.LastOffered = tick;
				}
				else
				{
					value3 = new AgeEntry
					{
						LastSent = tick - 30,
						LastOffered = tick
					};
				}
				state.Ages[key] = value3;
				bool flag2 = flag && !value2.IgnoreDistance;
				float distance = (flag2 ? Vector3.Distance(position, value2.Position) : 0f);
				value2.ClientId = state.ClientId;
				value2.ServerTick = tick;
				value2.AgeTicks = tick - value3.LastSent;
				value2.Priority = AlphaPriority.Compute(value2.Importance, distance, flag2, value2.Speed, value2.AgeTicks);
				candidates[k] = value2;
			}
			candidates.Sort(PriorityOrder.Instance);
			currentManager = manager;
			current = state;
			currentTick = tick;
			try
			{
				state.Packer.Run(candidates.Count, hintOf, writeRecord, commitRecord, openPacket, flushPacket);
			}
			finally
			{
				current = null;
				currentManager = null;
			}
			AlphaTickPacker packer = state.Packer;
			long[] totals = state.Window.Totals;
			totals[0] += packer.LastBytes;
			totals[1] += packer.LastPackets;
			totals[2] += packer.LastSent;
			totals[3] += packer.LastDeferred;
			totals[4] += packer.LastDropped;
			if (packer.LastPackets > 0)
			{
				state.LastPacketTick = tick;
			}
		}

		private int WriteCandidate(int index)
		{
			AlphaCandidate c = candidates[index];
			IAlphaReplicationSource alphaReplicationSource = SourcesById[c.SourceId];
			if (alphaReplicationSource == null)
			{
				return 0;
			}
			scratch.Seek(0);
			scratch.Truncate(0);
			try
			{
				return (alphaReplicationSource.Write(ref scratch, c) > 0) ? scratch.Position : 0;
			}
			catch (Exception exception)
			{
				ReportOnce(c.SourceId, "Write", exception);
				return 0;
			}
		}

		private void CommitCandidate(int index)
		{
			AlphaCandidate alphaCandidate = candidates[index];
			AlphaPacketCodec.WriteRecord(ref packet, alphaCandidate.SourceId, scratch);
			(byte, ulong) key = (alphaCandidate.SourceId, alphaCandidate.Key);
			if (current.Ages.TryGetValue(key, out var value))
			{
				value.LastSent = currentTick;
				current.Ages[key] = value;
			}
		}

		private void OpenPacket()
		{
			packet.Seek(0);
			packet.Truncate(0);
			AlphaPacketCodec.WriteHeader(ref packet, current.Sequence++, currentTick);
		}

		private void FlushPacket()
		{
			try
			{
				currentManager.CustomMessagingManager.SendNamedMessage("NIH.Alpha.Budget.v1", current.ClientId, packet, NetworkDelivery.Unreliable);
			}
			catch (Exception exception)
			{
				ReportOnce(0, "send", exception);
			}
		}

		private void SendHeartbeat(NetworkManager manager, ClientState state, int tick)
		{
			if (state.Packer.TrySpendHeartbeat())
			{
				currentManager = manager;
				current = state;
				currentTick = tick;
				try
				{
					OpenPacket();
					FlushPacket();
				}
				finally
				{
					current = null;
					currentManager = null;
				}
				state.LastPacketTick = tick;
				state.Window.Totals[0] += 19L;
				state.Window.Totals[1]++;
			}
		}

		private void PruneAges(ClientState state, int tick)
		{
			expiredKeys.Clear();
			foreach (KeyValuePair<(byte, ulong), AgeEntry> age in state.Ages)
			{
				if (tick - age.Value.LastOffered > 300)
				{
					expiredKeys.Add(age.Key);
				}
			}
			for (int i = 0; i < expiredKeys.Count; i++)
			{
				state.Ages.Remove(expiredKeys[i]);
			}
		}

		private void HandlePacket(ulong senderId, FastBufferReader reader)
		{
			if (senderId != 0L)
			{
				return;
			}
			long[] totals = received.Totals;
			totals[1]++;
			totals[0] += reader.Length;
			if (!AlphaPacketCodec.TryReadHeader(ref reader, out var sequence, out var serverTick))
			{
				totals[5]++;
				return;
			}
			NoteSequence(sequence);
			byte sourceId;
			int payloadBytes;
			while (AlphaPacketCodec.TryReadRecord(ref reader, out sourceId, out payloadBytes))
			{
				int num = reader.Position + payloadBytes;
				IAlphaReplicationSource alphaReplicationSource = SourcesById[sourceId];
				if (alphaReplicationSource == null)
				{
					totals[5]++;
				}
				else
				{
					totals[2]++;
					try
					{
						alphaReplicationSource.Read(ref reader, serverTick);
					}
					catch (Exception exception)
					{
						ReportOnce(sourceId, "Read", exception);
					}
				}
				reader.Seek(num);
			}
		}

		private void NoteSequence(ushort sequence)
		{
			long[] totals = received.Totals;
			if (!hasReceivedSequence)
			{
				hasReceivedSequence = true;
				lastReceivedSequence = sequence;
				return;
			}
			int num = (ushort)(sequence - lastReceivedSequence);
			if (num == 0 || num >= 32768)
			{
				totals[4]++;
				return;
			}
			totals[3] += num - 1;
			lastReceivedSequence = sequence;
		}

		private static bool TryGetViewerPosition(NetworkManager manager, ulong clientId, out Vector3 position)
		{
			position = default;
			if (manager == null || !manager.IsServer || !manager.ConnectedClients.TryGetValue(clientId, out var value) || value == null || value.PlayerObject == null)
			{
				return false;
			}
			position = value.PlayerObject.transform.position;
			return true;
		}

		private static void ReportOnce(int sourceId, string stage, Exception exception)
		{
			if (ReportedFailures.Add(sourceId + ":" + stage))
			{
				string arg = ((sourceId > 0) ? $"Source {sourceId} ({SourcesById[sourceId]?.GetType().Name})" : "The scheduler");
				Debug.LogWarning($"[AlphaBudget] {arg} failed in {stage} (reported once): {exception}");
			}
		}

		private string BuildDescription()
		{
			NetworkManager networkManager = boundManager;
			if (networkManager == null)
			{
				return "alpha budget: no session";
			}
			StringBuilder stringBuilder = new StringBuilder(256);
			stringBuilder.Append("alpha budget: ").Append(networkManager.IsServer ? "host" : "client").Append(", sources [");
			for (int i = 0; i < RegisteredIds.Count; i++)
			{
				byte b = RegisteredIds[i];
				if (i > 0)
				{
					stringBuilder.Append(", ");
				}
				stringBuilder.Append(b).Append(' ').Append(SourcesById[b]?.GetType().Name);
			}
			stringBuilder.Append(']');
			if (!networkManager.IsServer)
			{
				float[] rates = received.Rates;
				float num = rates[1] + rates[3];
				stringBuilder.Append($"\nreceived {rates[0] / 1024f:0.0} KB/s, {rates[1]:0} msg/s, " + $"{rates[2]:0} records/s; lost {((num > 0f) ? (100f * rates[3] / num) : 0f):0.0}%, " + $"late {rates[4]:0.0}/s, rejected {rates[5]:0.0}/s");
				return stringBuilder.ToString();
			}
			stringBuilder.Append($", heap held {NetworkBacklog.HoldBulk} (scheduler {NetworkBacklog.SchedulerHoldsBulk}), " + $"target {TargetBytesPerSecond / 1024} KB/s");
			foreach (ClientState value in clients.Values)
			{
				AlphaBandwidthController controller = value.Controller;
				float[] rates2 = value.Window.Rates;
				stringBuilder.Append($"\np{value.ClientId}: budget {controller.BytesPerSecond / 1024f:0.0} KB/s ({controller.Reason}), " + $"sent {rates2[0] / 1024f:0.0} KB/s, {rates2[1]:0} msg/s, {rates2[2]:0} records/s, " + $"deferred {rates2[3]:0}/s, dropped {rates2[4]:0}/s, tokens {value.Packer.Tokens:0}, " + string.Format("tracked {0}{1}", value.Ages.Count, readyClients.Contains(value.ClientId) ? "" : ", not synchronized") + DescribeLink(value));
			}
			return stringBuilder.ToString();
		}
	}
}
