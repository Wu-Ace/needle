using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class NetworkTransformRecovery : MonoBehaviour
	{
		internal const int StalledBufferCount = 40;

		internal const double ClockJumpSeconds = 1.0;

		private const float ScanIntervalSeconds = 1f;

		private static readonly BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

		private static readonly FieldInfo PositionInterpolatorField = typeof(NetworkTransform).GetField("m_PositionInterpolator", Instance);

		private static readonly MethodInfo ResetInterpolatorsMethod = typeof(NetworkTransform).GetMethod("ResetInterpolatedStateToCurrentAuthoritativeState", Instance);

		private static FieldInfo bufferQueueField;

		private static bool reflectionReported;

		private readonly List<NetworkTransform> transforms = new List<NetworkTransform>();

		private double lastServerTime;

		private float nextScan;

		private bool resetAllPending;

		internal static int RecoveredReplicas { get; private set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ctr-no-nt-recovery") < 0)
			{
				GameObject obj = new GameObject("Network transform recovery");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				obj.hideFlags = HideFlags.HideInHierarchy;
				obj.AddComponent<NetworkTransformRecovery>();
			}
		}

		private void Update()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || singleton.IsServer || !singleton.IsConnectedClient)
			{
				lastServerTime = 0.0;
				return;
			}
			double time = singleton.ServerTime.Time;
			if (lastServerTime > 0.0)
			{
				double num = time - lastServerTime;
				if (num < -1.0 || num > (double)(Time.unscaledDeltaTime + 1f))
				{
					string text = (singleton.NetworkConfig?.NetworkTransport as SteamNetworkingTransport)?.DescribeServerConnection();
					Debug.Log($"[NetworkTransformRecovery] Network clock jumped {num:0.00}s; resetting replica interpolation." + (string.IsNullOrEmpty(text) ? string.Empty : (" Link to the host: " + text + ".")));
					resetAllPending = true;
				}
			}
			lastServerTime = time;
		}

		private void LateUpdate()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || singleton.IsServer || !singleton.IsConnectedClient || (!resetAllPending && Time.unscaledTime < nextScan))
			{
				return;
			}
			nextScan = Time.unscaledTime + 1f;
			bool flag = resetAllPending;
			resetAllPending = false;
			int num = 0;
			foreach (NetworkObject spawnedObjects in singleton.SpawnManager.SpawnedObjectsList)
			{
				if (spawnedObjects == null)
				{
					continue;
				}
				spawnedObjects.GetComponents(transforms);
				foreach (NetworkTransform transform in transforms)
				{
					if (transform != null && transform.IsSpawned && transform.Interpolate && !transform.CanCommitToTransform && (flag || IsStalled(transform)) && TryReset(transform))
					{
						num++;
					}
				}
			}
			transforms.Clear();
			if (num != 0)
			{
				RecoveredReplicas += num;
				if (!flag)
				{
					Debug.Log($"[NetworkTransformRecovery] Reset {num} stalled replica(s).");
				}
			}
		}

		internal static bool IsStalled(NetworkTransform networkTransform)
		{
			object obj = PositionInterpolatorField?.GetValue(networkTransform);
			if (obj == null)
			{
				return false;
			}
			if ((object)bufferQueueField == null)
			{
				bufferQueueField = FindField(obj.GetType(), "m_BufferQueue");
			}
			if (bufferQueueField?.GetValue(obj) is ICollection collection)
			{
				return collection.Count > 40;
			}
			return false;
		}

		private static bool TryReset(NetworkTransform networkTransform)
		{
			if (ResetInterpolatorsMethod == null)
			{
				if (!reflectionReported)
				{
					Debug.LogWarning("[NetworkTransformRecovery] NetworkTransform reset hook is unavailable.");
				}
				reflectionReported = true;
				return false;
			}
			ResetInterpolatorsMethod.Invoke(networkTransform, null);
			return true;
		}

		private static FieldInfo FindField(Type type, string name)
		{
			while (type != null)
			{
				FieldInfo field = type.GetField(name, Instance | BindingFlags.DeclaredOnly);
				if (field != null)
				{
					return field;
				}
				type = type.BaseType;
			}
			return null;
		}
	}
}
