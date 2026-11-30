using System;
using System.Collections;
using System.Reflection;
using System.Text;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class NetworkReplicaDiagnostics : MonoBehaviour
	{
		private static readonly FieldInfo StateField = typeof(NetworkTransform).GetField("m_LocalAuthoritativeNetworkState", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly FieldInfo InterpolatorField = typeof(NetworkTransform).GetField("m_PositionInterpolator", BindingFlags.Instance | BindingFlags.NonPublic);

		private double lastServerTime;

		private float nextReport;

		private int frames;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			for (int i = 0; i < commandLineArgs.Length; i++)
			{
				if (commandLineArgs[i] == "-ctr-netdiag")
				{
					GameObject obj = new GameObject("Network replica diagnostics");
					UnityEngine.Object.DontDestroyOnLoad(obj);
					obj.AddComponent<NetworkReplicaDiagnostics>();
					break;
				}
			}
		}

		private void Update()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || !singleton.IsConnectedClient)
			{
				lastServerTime = 0.0;
				return;
			}
			frames++;
			double time = singleton.ServerTime.Time;
			if (lastServerTime > 0.0)
			{
				double num = time - lastServerTime;
				if (num < -0.2 || num > (double)(Time.unscaledDeltaTime + 1f))
				{
					Debug.Log($"[NetDiag] server time jumped {num:0.000}s (frame {Time.unscaledDeltaTime:0.000}s)");
				}
			}
			lastServerTime = time;
			if (Time.unscaledTime < nextReport)
			{
				return;
			}
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append($"[NetDiag] fps={(float)frames / 2f:0} server={time:0.00} local={singleton.LocalTime.Time:0.00} tick={singleton.ServerTime.Tick}");
			frames = 0;
			nextReport = Time.unscaledTime + 2f;
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				if (physicsPlayerController.IsOwner)
				{
					continue;
				}
				NetworkTransform component = physicsPlayerController.GetComponent<NetworkTransform>();
				stringBuilder.Append($" | p{physicsPlayerController.OwnerClientId} pos={physicsPlayerController.transform.position:F2}");
				if (component == null)
				{
					continue;
				}
				stringBuilder.Append($" nt={component.enabled} spawned={component.IsSpawned} auth={component.CanCommitToTransform}");
				if (StateField?.GetValue(component) is NetworkTransform.NetworkTransformState networkTransformState)
				{
					stringBuilder.Append($" stateTick={networkTransformState.GetNetworkTick()} statePos={networkTransformState.GetPosition():F2}");
				}
				object obj = InterpolatorField?.GetValue(component);
				ICollection collection = obj?.GetType().GetField("m_BufferQueue", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) as ICollection;
				if (collection != null)
				{
					stringBuilder.Append($" buffered={collection.Count}");
				}
				IEnumerable enumerable = collection;
				if (enumerable != null)
				{
					{
						IEnumerator enumerator = enumerable.GetEnumerator();
						try
						{
							if (enumerator.MoveNext())
							{
								object current = enumerator.Current;
								stringBuilder.Append($" headSent={SentTime(current):0.00}");
							}
						}
						finally
						{
							IDisposable disposable = enumerator as IDisposable;
							if (disposable != null)
							{
								disposable.Dispose();
							}
						}
					}
				}
				object obj2 = obj?.GetType().GetField("InterpolateState", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
				object obj3 = obj2?.GetType().GetField("Target")?.GetValue(obj2);
				stringBuilder.Append((obj3 == null) ? " target=none" : $" targetSent={SentTime(obj3):0.00}");
			}
			stringBuilder.Append($" | recovered={NetworkTransformRecovery.RecoveredReplicas}");
			int num2 = 0;
			int num3 = 0;
			int num4 = 0;
			int num5 = 0;
			int num6 = 0;
			foreach (HayInventoryWorldItem activeInstance in HayInventoryWorldItem.ActiveInstances)
			{
				if (activeInstance != null && activeInstance.IsSpawned)
				{
					num2++;
					if (!DrawsAnything(activeInstance.gameObject))
					{
						num3++;
					}
				}
			}
			BuriedFindItem[] array2 = UnityEngine.Object.FindObjectsByType<BuriedFindItem>(FindObjectsSortMode.None);
			foreach (BuriedFindItem buriedFindItem in array2)
			{
				if (buriedFindItem.IsSpawned && !buriedFindItem.InventoryStowed)
				{
					num4++;
					if (!DrawsAnything(buriedFindItem.gameObject))
					{
						num5++;
					}
				}
			}
			HayPiecePickup[] array3 = UnityEngine.Object.FindObjectsByType<HayPiecePickup>(FindObjectsSortMode.None);
			for (int i = 0; i < array3.Length; i++)
			{
				if (array3[i].IsSpawned)
				{
					num6++;
				}
			}
			stringBuilder.Append($" | world items={num2} hidden={num3} finds={num4} hidden={num5} hay={num6}");
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector != null)
			{
				stringBuilder.Append(" hotbar=");
				for (int j = 0; j < 6; j++)
				{
					stringBuilder.Append((int)activeLocalDirector.GetHotbarTool(singleton.LocalClientId, j)).Append((j < 5) ? "," : "");
				}
			}
			HayHeightfield hayHeightfield = ((activeLocalDirector != null) ? activeLocalDirector.PhysicsHay : null);
			if (hayHeightfield != null)
			{
				stringBuilder.Append($" | heap rev={activeLocalDirector.PhysicsHayRevision} units={hayHeightfield.TotalUnits} hash={hayHeightfield.HeightHash():x16}" + $" markers={hayHeightfield.MarkerCount} glints={activeLocalDirector.PhysicsRareGlintCount}");
			}
			Debug.Log(stringBuilder.ToString());
		}

		private static bool DrawsAnything(GameObject root)
		{
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: false);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i].enabled)
				{
					return true;
				}
			}
			return false;
		}

		private static double SentTime(object item)
		{
			object obj = item?.GetType().GetField("TimeSent")?.GetValue(item);
			if (obj is double)
			{
				return (double)obj;
			}
			return double.NaN;
		}
	}
}
