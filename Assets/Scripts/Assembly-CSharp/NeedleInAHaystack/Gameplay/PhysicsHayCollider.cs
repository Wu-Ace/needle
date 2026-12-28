using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class PhysicsHayCollider : MonoBehaviour
	{
		internal struct BakeJob : IJobParallelFor
		{
			[ReadOnly]
			public NativeArray<EntityId> Meshes;

			public void Execute(int index)
			{
				Physics.BakeMesh(Meshes[index], convex: false, Cooking);
			}
		}

		private sealed class Chunk
		{
			public GameObject GameObject;

			public Mesh[] Meshes;

			public int Spare;

			public MeshCollider Collider;
            public Mesh CutSurface;

			public Mesh Building => Meshes[Spare];
		}

		private const int MaxRebuildsPerFrame = 6;
        private float[] sortDistances;
        private System.Comparison<int> distanceComparison;

		internal const float FarRebuildDistance = 50f;

		private static readonly ProfilerMarker RebuildMarker = new ProfilerMarker("Needle.PhysicsHay.ColliderRebuild");

		private static readonly MeshColliderCookingOptions Cooking = MeshColliderCookingOptions.UseFastMidphase;

		internal const float ImmediateRebuildDistance = 8f;

		private HayHeightfield field;

		private Chunk[] chunks;

		private bool[] dirty;

		private readonly List<int> dirtyList = new List<int>();

		private readonly List<int> rebuildNow = new List<int>();

		private readonly List<int> bakeNow = new List<int>();

		private readonly List<int> bakeLater = new List<int>();

		private readonly List<int> baking = new List<int>();

		private NativeArray<EntityId> bakingMeshes;

		private JobHandle bakingJob;

		private readonly List<Vector3> vertices = new List<Vector3>();

		private readonly List<int> triangles = new List<int>();

		private readonly List<Vector3> players = new List<Vector3>();

		private PhysicsMaterial material;

		private int layer;

		private float nextPlayerScan;

		

		public bool Bound => field != null;

		public int PendingChunks => dirtyList.Count;

		#if UNITY_EDITOR
        internal static void DisableOrphanedEditorColliders()
        {
            // Older play sessions left generated colliders in an unnamed editor scene.
            // They still answer physics queries alongside the loaded farm.
            foreach (var owner in Resources.FindObjectsOfTypeAll<PhysicsHayCollider>())
            {
                if (UnityEditor.EditorUtility.IsPersistent(owner) || owner.name != "Physics Haystack" ||
                    !string.IsNullOrEmpty(owner.gameObject.scene.name)) continue;
                foreach (var collider in owner.GetComponentsInChildren<MeshCollider>(true))
                {
                    if (collider.name.StartsWith("Physics Hay Collision ", System.StringComparison.Ordinal))
                        collider.enabled = false;
                }
            }
        }
#endif

        public void Bind(HayHeightfield heap, int collisionLayer)
		{
			Release();
			field = heap;
			if (field != null)
			{
				layer = collisionLayer;
				if ((object)material == null)
				{
					material = new PhysicsMaterial("Physics Hay Low Friction")
					{
						hideFlags = HideFlags.HideAndDontSave,
						staticFriction = 0f,
						dynamicFriction = 0f,
						bounciness = 0f,
						frictionCombine = PhysicsMaterialCombine.Minimum,
						bounceCombine = PhysicsMaterialCombine.Minimum
					};
				}
				int num = field.ChunksPerSide * field.ChunksPerSide;
				chunks = new Chunk[num];
				dirty = new bool[num];
				for (int i = 0; i < num; i++)
				{
					Mark(i);
				}
			}
		}

		public void MarkDirty(List<int> changedChunks)
		{
			if (field == null || changedChunks == null)
			{
				return;
			}
			foreach (int changedChunk in changedChunks)
			{
				Mark(changedChunk);
			}
		}

		private void Mark(int chunk)
		{
			if ((uint)chunk < (uint)dirty.Length && !dirty[chunk])
			{
				dirty[chunk] = true;
				dirtyList.Add(chunk);
			}
		}

		public void RebuildAllNow()
		{
			while (dirtyList.Count > 0)
			{
				RebuildSome(int.MaxValue);
			}
		}

		private void LateUpdate()
		{
			if (field == null || (dirtyList.Count == 0 && baking.Count == 0))
			{
				return;
			}
			using (RebuildMarker.Auto())
			{
				FinishBaking();
				if (dirtyList.Count > 0)
				{
					RebuildSome(6);
				}
			}
		}

		private void RebuildSome(int maximum)
		{
			FinishBaking();
			ScanPlayers();
			bool flag = maximum == 6 && players.Count > 0;
            var shot = global::RecoveryMeteorLasso.Active;
            // Keep nearby collision responsive. Distant chunks stay in the
            // sorted queue and catch up once the beam has passed.
            float deferDistance = shot && shot.Sweeping(HaystackDirector.ActiveLocalDirector)
                ? ImmediateRebuildDistance : FarRebuildDistance;
			if (dirtyList.Count > 1 && players.Count > 0)
			{
                if (sortDistances == null || sortDistances.Length != dirty.Length) sortDistances = new float[dirty.Length];
                foreach (int chunk in dirtyList) sortDistances[chunk] = NearestPlayerSqr(chunk);
                if (distanceComparison == null) distanceComparison = (a, b) => sortDistances[a].CompareTo(sortDistances[b]);
				dirtyList.Sort(distanceComparison);
			}
			rebuildNow.Clear();
			for (int num = 0; num < dirtyList.Count; num++)
			{
				if (rebuildNow.Count >= maximum)
				{
					break;
				}
				if (flag && rebuildNow.Count > 0 && NearestPlayerSqr(dirtyList[num]) > deferDistance * deferDistance)
				{
					break;
				}
				rebuildNow.Add(dirtyList[num]);
			}
			dirtyList.RemoveRange(0, rebuildNow.Count);
			RebuildListed(maximum == 6);
		}

		public void RebuildNear(Vector3 world)
		{
			if (field == null || (dirtyList.Count == 0 && baking.Count == 0) || !field.TryCellAt(world, out var x, out var z))
			{
				return;
			}
			FinishBaking();
			if (dirtyList.Count == 0)
			{
				return;
			}
			int num = 32;
			int chunksPerSide = field.ChunksPerSide;
			int num2 = x / num;
			int num3 = z / num;
			rebuildNow.Clear();
			for (int i = -1; i <= 1; i++)
			{
				for (int j = -1; j <= 1; j++)
				{
					int num4 = num2 + j;
					int num5 = num3 + i;
					if (num4 >= 0 && num5 >= 0 && num4 < chunksPerSide && num5 < chunksPerSide)
					{
						int num6 = num5 * chunksPerSide + num4;
						if (dirty[num6])
						{
							rebuildNow.Add(num6);
						}
					}
				}
			}
			if (rebuildNow.Count == 0)
			{
				return;
			}
			foreach (int item in rebuildNow)
			{
				dirtyList.Remove(item);
			}
			RebuildListed(deferFar: false);
		}

		private void RebuildListed(bool deferFar)
		{
			bakeNow.Clear();
			bakeLater.Clear();
			foreach (int item in rebuildNow)
			{
				dirty[item] = false;
				if (BuildChunk(item))
				{
					((deferFar && NearestPlayerSqr(item) > ImmediateRebuildDistance * ImmediateRebuildDistance) ? bakeLater : bakeNow).Add(item);
				}
			}
			if (bakeNow.Count > 0)
			{
				NativeArray<EntityId> meshes = GatherMeshes(bakeNow);
				IJobParallelForExtensions.Schedule(new BakeJob
				{
					Meshes = meshes
				}, meshes.Length, 1).Complete();
				meshes.Dispose();
				foreach (int item2 in bakeNow)
				{
					Show(item2);
				}
			}
			if (bakeLater.Count > 0)
			{
				bakingMeshes = GatherMeshes(bakeLater);
				bakingJob = IJobParallelForExtensions.Schedule(new BakeJob
				{
					Meshes = bakingMeshes
				}, bakingMeshes.Length, 1);
				JobHandle.ScheduleBatchedJobs();
				baking.AddRange(bakeLater);
			}
		}

		private NativeArray<EntityId> GatherMeshes(List<int> list)
		{
			NativeArray<EntityId> result = new NativeArray<EntityId>(list.Count, Allocator.TempJob);
			for (int i = 0; i < list.Count; i++)
			{
				result[i] = chunks[list[i]].Building.GetEntityId();
			}
			return result;
		}

		private void FinishBaking()
		{
			if (baking.Count == 0)
			{
				return;
			}
			bakingJob.Complete();
			bakingMeshes.Dispose();
			foreach (int item in baking)
			{
				Show(item);
			}
			baking.Clear();
		}

		private void Show(int chunk)
		{
			Chunk chunk2 = chunks[chunk];
			chunk2.Collider.sharedMesh = chunk2.Building;
			chunk2.Spare ^= 1;
			chunk2.GameObject.SetActive(value: true);
		}

        private void AddCollisionQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            int first=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            triangles.Add(first);triangles.Add(first+1);triangles.Add(first+2);
            triangles.Add(first);triangles.Add(first+2);triangles.Add(first+3);
        }
        private float RoofCorner(int x,int z)
        {
            float sum=0;
            for(int k=-1;k<=0;k++)for(int j=-1;j<=0;j++){
                int cell=field.CellIndex(Mathf.Clamp(x+j,0,field.Width-1),Mathf.Clamp(z+k,0,field.Width-1));
                field.openings.TryGetValue(cell,out var cut);
                sum+=field.Origin.y+field.GroundAt(cell)+(field.UnitsAt(cell)+cut.gap)*field.MetresPerUnit;
            }
            return sum*.25f;
        }
        private void AddRoofCollision(int startX,int startZ)
        {
            if(field.openings.Count==0)return;
            for(int z=startZ;z<startZ+32;z++)for(int x=startX;x<startX+32;x++)
            {
                int cell=field.CellIndex(x,z);
                if(!field.openings.TryGetValue(cell,out var cut))continue;
                var center=field.CellCenter(x,z);
                float low=center.y+(cut.floor+cut.gap)*field.MetresPerUnit;
                float high=center.y+(field.UnitsAt(cell)+cut.gap)*field.MetresPerUnit;
                if(high<=low)continue;
                float h=HayHeightfield.CellSize*.5f;
                var a=new Vector3(center.x-h,low,center.z-h);
                var b=new Vector3(center.x-h,low,center.z+h);
                var c=new Vector3(center.x+h,low,center.z+h);
                var d=new Vector3(center.x+h,low,center.z-h);
                var ta=a;ta.y=Mathf.Max(low+.01f,RoofCorner(x,z));
                var tb=b;tb.y=Mathf.Max(low+.01f,RoofCorner(x,z+1));
                var tc=c;tc.y=Mathf.Max(low+.01f,RoofCorner(x+1,z+1));
                var td=d;td.y=Mathf.Max(low+.01f,RoofCorner(x+1,z));
                AddCollisionQuad(a,d,c,b);
                AddCollisionQuad(ta,tb,tc,td);
                AddCollisionQuad(a,b,tb,ta);
                AddCollisionQuad(b,c,tc,tb);
                AddCollisionQuad(c,d,td,tc);
                AddCollisionQuad(d,a,ta,td);
            }
        }

        private Material cutMaterial;
        private readonly List<Vector3> cutVertices = new();
        private readonly List<Vector2> cutHeights = new();
        private readonly List<int> cutIndices = new();

        private void AddOuterFace(int x, int z, Vector3 outward)
        {
            int cell = field.CellIndex(x, z);
            float depth = field.FloorDepth(cell);
            if (depth < .03f) return;
            float half = HayHeightfield.CellSize * .5f;
            Vector3 mid = field.CellCenter(x, z) + outward * half;
            Vector3 along = Vector3.Cross(Vector3.up, outward) * half;
            AddCollisionQuad(mid - along, mid + along, mid + along + Vector3.up * depth,
                mid - along + Vector3.up * depth);
        }

        private void UpdateCutSurface(Chunk chunk, int firstVertex, int firstIndex)
        {
            if (firstIndex == triangles.Count)
            {
                if (chunk.CutSurface) chunk.CutSurface.Clear();
                return;
            }
            if (!cutMaterial)
            {
                var shader = Resources.Load<Shader>("LayeredFarmPackedHay");
                if (!shader || !shader.isSupported) return;
                cutMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                var farm = HaystackDirector.ActiveLocalDirector;
                if (farm)
                {
                    var look = farm.PhysicsStrawLook;
                    cutMaterial.SetColor("_HayBaseColor", look.Base);
                    cutMaterial.SetColor("_HayTipColor", look.Tip);
                    cutMaterial.SetColor("_HayDarkColor", look.Dark);
                    cutMaterial.SetVector("_PhysHayStraw", look.Parameters);
                    cutMaterial.SetFloat("_HayPileHeight", look.PileHeight);
                }
            }
            if (!chunk.CutSurface)
            {
                chunk.CutSurface = new Mesh { name = "Exposed packed hay", hideFlags = HideFlags.HideAndDontSave };
                chunk.CutSurface.MarkDynamic();
                chunk.GameObject.AddComponent<MeshFilter>().sharedMesh = chunk.CutSurface;
                chunk.GameObject.AddComponent<MeshRenderer>().sharedMaterial = cutMaterial;
            }
            cutVertices.Clear();
            cutIndices.Clear();
            cutHeights.Clear();
            // The straw shader scatters a bounded number of blades per triangle.
            // Split tall faces for even coverage, keeping the collision mesh coarse.
            for (int i = firstVertex; i < vertices.Count; i += 4)
            {
                Vector3 a = vertices[i], b = vertices[i+1], c = vertices[i+2], d = vertices[i+3];
                Vector3 normal = Vector3.Cross(b-a, d-a).normalized;
                Vector3 offset = normal * .012f;
                // Split faces belong to a single field column.
                float ground = field.GroundHeight((a+b+c+d)*.25f);
                int strips = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((d-a).magnitude, (c-b).magnitude) / .2f), 1, 96);
                for (int j = 0; j < strips; j++)
                {
                    float low = j / (float)strips, high = (j+1) / (float)strips;
                    int v = cutVertices.Count;
                    cutVertices.Add(Vector3.Lerp(a,d,low) + offset);
                    cutVertices.Add(Vector3.Lerp(b,c,low) + offset);
                    cutVertices.Add(Vector3.Lerp(b,c,high) + offset);
                    cutVertices.Add(Vector3.Lerp(a,d,high) + offset);
                    for (int corner = v; corner < v+4; corner++)
                        cutHeights.Add(new Vector2(cutVertices[corner].y - ground, 0f));
                    cutIndices.Add(v); cutIndices.Add(v+1); cutIndices.Add(v+2);
                    cutIndices.Add(v); cutIndices.Add(v+2); cutIndices.Add(v+3);
                }
            }
            chunk.CutSurface.indexFormat = cutVertices.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            chunk.CutSurface.Clear();
            chunk.CutSurface.SetVertices(cutVertices);
            chunk.CutSurface.SetUVs(0, cutHeights);
            chunk.CutSurface.SetTriangles(cutIndices, 0);
        }
        private bool BuildChunk(int chunk)
		{
			int num = 32;
			int chunksPerSide = field.ChunksPerSide;
			int width = field.Width;
			int num2 = chunk % chunksPerSide * num;
			int num3 = chunk / chunksPerSide * num;
			vertices.Clear();
			triangles.Clear();
			// FloorDepth falls back to HeightAt when the field has no openings, so skip the
			// dictionary probe for every sampled cell while the pile is uncut.
			bool hasOpenings = field.openings.Count > 0;
			for (int z = num3; z <= num3 + num; z++)
            {
                for (int x = num2; x <= num2 + num; x++)
                {
                    float height = 0f;
                    for (int dz = -1; dz <= 0; dz++)
                    for (int dx = -1; dx <= 0; dx++)
                    {
                        int cell = field.CellIndex(Mathf.Clamp(x + dx, 0, width - 1), Mathf.Clamp(z + dz, 0, width - 1));
                        height += field.GroundAt(cell) + (hasOpenings ? field.FloorDepth(cell) : field.HeightAt(cell));
                    }
                    vertices.Add(field.Origin + new Vector3(x * HayHeightfield.CellSize, height * .25f, z * HayHeightfield.CellSize));
                }
            }
            for (int z = 0; z < num; z++)
            for (int x = 0; x < num; x++)
            {
                // Match the rendered cell footprint, diagonal and visibility threshold.
                int floorCell = field.CellIndex(num2 + x, num3 + z);
                if ((hasOpenings ? field.FloorDepth(floorCell) : field.HeightAt(floorCell)) < .03f) continue;
                int a = z * (num + 1) + x;
                int b = a + 1;
                int c = a + num + 1;
                int d = c + 1;
                triangles.Add(a); triangles.Add(d); triangles.Add(b);
                triangles.Add(a); triangles.Add(c); triangles.Add(d);
            }
            int firstCutVertex = vertices.Count;
            int firstCutIndex = triangles.Count;
            for (int i = 0; i < num; i++)
            {
                if (num2 == 0) AddOuterFace(0, num3 + i, Vector3.left);
                if (num2 + num == width) AddOuterFace(width - 1, num3 + i, Vector3.right);
                if (num3 == 0) AddOuterFace(num2 + i, 0, Vector3.back);
                if (num3 + num == width) AddOuterFace(num2 + i, width - 1, Vector3.forward);
            }
            AddRoofCollision(num2, num3);
            Chunk chunk2 = chunks[chunk];
			if (triangles.Count == 0)
			{
				chunk2?.GameObject.SetActive(value: false);
				return false;
			}
			if (chunk2 == null)
			{
				GameObject gameObject = new GameObject($"Physics Hay Collision {chunk}")
				{
					// Runtime chunks follow the lifetime of their game scene.
					layer = layer
				};
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
				Mesh[] array2 = new Mesh[2];
				for (int m = 0; m < 2; m++)
				{
					array2[m] = new Mesh
					{
						name = $"Physics Hay Collision {chunk}",
						hideFlags = HideFlags.HideAndDontSave
					};
					array2[m].MarkDynamic();
				}
				MeshCollider meshCollider = gameObject.AddComponent<MeshCollider>();
				meshCollider.convex = false;
				meshCollider.cookingOptions = Cooking;
				meshCollider.material = material;
				Chunk[] array3 = chunks;
				Chunk obj = new Chunk
				{
					GameObject = gameObject,
					Meshes = array2,
					Collider = meshCollider
				};
				chunk2 = obj;
				array3[chunk] = obj;
			}
			chunk2.GameObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			chunk2.GameObject.transform.localScale = InverseScale(base.transform.lossyScale);
			
            UpdateCutSurface(chunk2, firstCutVertex, firstCutIndex);
            Mesh building = chunk2.Building;
			building.Clear();
			building.SetVertices(vertices);
			building.SetTriangles(triangles, 0);
			building.RecalculateBounds();
			return true;
		}

		private static Vector3 InverseScale(Vector3 scale)
		{
			return new Vector3((Mathf.Abs(scale.x) > 1E-06f) ? (1f / scale.x) : 1f, (Mathf.Abs(scale.y) > 1E-06f) ? (1f / scale.y) : 1f, (Mathf.Abs(scale.z) > 1E-06f) ? (1f / scale.z) : 1f);
		}

		private void ScanPlayers()
		{
			if (Time.unscaledTime < nextPlayerScan)
			{
				return;
			}
			nextPlayerScan = Time.unscaledTime + 0.5f;
			players.Clear();
			PhysicsPlayerController[] array = Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				if (physicsPlayerController != null)
				{
					players.Add(physicsPlayerController.transform.position);
				}
			}
		}

		private float NearestPlayerSqr(int chunk)
		{
			float num = 6.4f;
			Vector3 vector = field.Origin + new Vector3(((float)(chunk % field.ChunksPerSide) + 0.5f) * num, 0f, ((float)(chunk / field.ChunksPerSide) + 0.5f) * num);
			float num2 = float.MaxValue;
			foreach (Vector3 player in players)
			{
				float num3 = player.x - vector.x;
				float num4 = player.z - vector.z;
				num2 = Mathf.Min(num2, num3 * num3 + num4 * num4);
			}
			return num2;
		}

		private void Release()
		{
			if (baking.Count > 0)
			{
				bakingJob.Complete();
				bakingMeshes.Dispose();
				baking.Clear();
			}
			if (chunks != null)
			{
				Chunk[] array = chunks;
				foreach (Chunk chunk in array)
				{
					if (chunk == null)
					{
						continue;
					}
					if (chunk.CutSurface) Object.Destroy(chunk.CutSurface);
                    Mesh[] meshes = chunk.Meshes;
					foreach (Mesh mesh in meshes)
					{
						if (mesh != null)
						{
							Object.Destroy(mesh);
						}
					}
					if (chunk.GameObject != null)
					{


                        Object.Destroy(chunk.GameObject);
					}
				}
			}
			chunks = null;
			dirtyList.Clear();
			field = null;
		}

		private void OnDestroy()
		{
			Release();


			if (cutMaterial) Object.Destroy(cutMaterial);
            if (material != null)
			{
				Object.Destroy(material);
			}
		}
	}
}
