using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class TerrainSandService : NetworkBehaviour
	{
		public struct SandPour : INetworkSerializable, IEquatable<SandPour>
		{
			public Vector3 Point;

			public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
			{
				serializer.SerializeValue(ref Point);
			}

			public bool Equals(SandPour other)
			{
				return Point.Equals(other.Point);
			}
		}

		private const int MaximumPours = 1600;

		public const float PourRadius = 2.4f;

		private const float PourHeight = 0.12f;

		private const float VanBlockRadius = 5f;

		private const float CraneBlockRadius = 3.6f;

		private const float TowerBlockRadius = 2.8f;

		private static readonly float[] PourSliceFractions = new float[6] { 0.25f, 0.21f, 0.18f, 0.14f, 0.12f, 0.1f };

		private NetworkList<SandPour> pours;

		private ProceduralCampaignLevel cachedLevel;

		private int appliedCount;

		private readonly Queue<Vector3> pendingLivePours = new Queue<Vector3>();

		private int headSliceIndex;

		private static readonly List<Terrain> ActiveTerrainScratch = new List<Terrain>(16);

		public static TerrainSandService Instance { get; private set; }

		private void Awake()
		{
			pours = new NetworkList<SandPour>();
			Instance = this;
		}

		public override void OnDestroy()
		{
			if (Instance == this)
			{
				Instance = null;
			}
			base.OnDestroy();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			pours.OnListChanged += HandlePoursChanged;
			ApplyPending(withDust: false);
		}

		public override void OnNetworkDespawn()
		{
			pours.OnListChanged -= HandlePoursChanged;
			pendingLivePours.Clear();
			headSliceIndex = 0;
			base.OnNetworkDespawn();
		}

		private void Update()
		{
			if (pendingLivePours.Count == 0)
			{
				return;
			}
			Vector3 point = pendingLivePours.Peek();
			if (!TryApplyPourHeight(point, 0.12f * PourSliceFractions[headSliceIndex]))
			{
				pendingLivePours.Dequeue();
				headSliceIndex = 0;
				return;
			}
			if (headSliceIndex == 0)
			{
				SandPourDust.EmitPour(point, 2.4f);
			}
			headSliceIndex++;
			if (headSliceIndex >= PourSliceFractions.Length)
			{
				pendingLivePours.Dequeue();
				headSliceIndex = 0;
			}
		}

		public bool RecordPourServer(Vector3 point)
		{
			if (!base.IsServer || !base.IsSpawned || pours.Count >= 1600)
			{
				return false;
			}
			if (IsPourBlocked(point))
			{
				return false;
			}
			pours.Add(new SandPour
			{
				Point = point
			});
			return true;
		}

		public static bool IsPourBlocked(Vector3 point)
		{
			CampaignVanHub campaignVanHub = UnityEngine.Object.FindFirstObjectByType<CampaignVanHub>();
			if (campaignVanHub != null && WithinCircle(point, campaignVanHub.transform.position, 5f))
			{
				return true;
			}
			VehicleCrane[] array = UnityEngine.Object.FindObjectsByType<VehicleCrane>(FindObjectsSortMode.None);
			foreach (VehicleCrane vehicleCrane in array)
			{
				if (vehicleCrane != null && WithinCircle(point, vehicleCrane.transform.position, 3.6f))
				{
					return true;
				}
			}
			RepairSocket[] array2 = UnityEngine.Object.FindObjectsByType<RepairSocket>(FindObjectsSortMode.None);
			foreach (RepairSocket repairSocket in array2)
			{
				if (repairSocket != null && WithinCircle(point, repairSocket.transform.position, 2.8f))
				{
					return true;
				}
			}
			return false;
		}

		public static bool TryGetTerrainHeight(Vector3 point, out float height)
		{
			height = 0f;
			List<Terrain> activeTerrainScratch = ActiveTerrainScratch;
			activeTerrainScratch.Clear();
			Terrain.GetActiveTerrains(activeTerrainScratch);
			return TryGetTerrainHeight(point, activeTerrainScratch, out height);
		}

		internal static bool TryGetTerrainHeight(Vector3 point, IReadOnlyList<Terrain> terrains, out float height)
		{
			height = 0f;
			for (int i = 0; i < terrains.Count; i++)
			{
				Terrain terrain = terrains[i];
				TerrainData terrainData = ((terrain != null) ? terrain.terrainData : null);
				if (!(terrainData == null))
				{
					Vector3 position = terrain.transform.position;
					Vector3 size = terrainData.size;
					if (!(point.x < position.x) && !(point.z < position.z) && !(point.x > position.x + size.x) && !(point.z > position.z + size.z))
					{
						height = terrain.SampleHeight(point) + position.y;
						return true;
					}
				}
			}
			return false;
		}

		private static bool WithinCircle(Vector3 point, Vector3 center, float radius)
		{
			Vector3 vector = point - center;
			vector.y = 0f;
			return vector.sqrMagnitude < radius * radius;
		}

		private void HandlePoursChanged(NetworkListEvent<SandPour> change)
		{
			if ((uint)change.Type == 0u)
			{
				ApplyPending(withDust: true);
			}
		}

		private void ApplyPending(bool withDust)
		{
			while (appliedCount < pours.Count)
			{
				ApplyPour(pours[appliedCount].Point, withDust);
				appliedCount++;
			}
		}

		private void ApplyPour(Vector3 point, bool withDust)
		{
			if (withDust)
			{
				pendingLivePours.Enqueue(point);
			}
			else
			{
				TryApplyPourHeight(point, 0.12f);
			}
		}

		private bool TryApplyPourHeight(Vector3 point, float height)
		{
			if (cachedLevel == null)
			{
				cachedLevel = ProceduralCampaignLevel.FindForScene(this);
			}
			if (cachedLevel != null)
			{
				return cachedLevel.TryApplySandPour(point, 2.4f, height);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (pours == null)
			{
				throw new Exception("TerrainSandService.pours cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			pours.Initialize(this);
			__nameNetworkVariable(pours, "pours");
			NetworkVariableFields.Add(pours);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "TerrainSandService";
		}
	}
}
