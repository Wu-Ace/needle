using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Prototypes
{
	public sealed class HeightfieldHayPile : MonoBehaviour
	{
		private sealed class Chunk
		{
			public GameObject Root;

			public Mesh Mesh;

			public Mesh ColliderMesh;

			public MeshCollider Collider;

			public bool Dirty;

			public bool ColliderDirty;

			public float ColliderReadyAt;
		}

		[Header("Shape")]
		[SerializeField]
		private float baseRadius = 12f;

		[SerializeField]
		private float peakHeight = 8.5f;

		[SerializeField]
		private float cellSize = 0.2f;

		[SerializeField]
		[Range(0f, 0.3f)]
		private float outlineWobble = 0.09f;

		[SerializeField]
		private int seed = 7;

		[Header("Settling")]
		[SerializeField]
		[Range(25f, 75f)]
		private float reposeAngle = 56f;

		[SerializeField]
		[Range(1f, 32f)]
		private int settleIterationsPerFrame = 5;

		[SerializeField]
		[Range(0.05f, 0.5f)]
		private float settleRate = 0.22f;

		[Header("Strands")]
		[SerializeField]
		[Range(1f, 12f)]
		private int strandsPerCell = 6;

		[SerializeField]
		private float strandsPerCubicMetre = 1400f;

		[SerializeField]
		private Material hayMaterial;

		private const int ChunkCells = 16;

		private const float SettleEpsilon = 0.0005f;

		private const int MaximumChunkRebuildsPerFrame = 4;

		private int nextChunk;

		private int points;

		private float[] heights;

		private float[] delta;

		private Vector2 minCorner;

		private float talus;

		private int chunksPerSide;

		private Chunk[] chunks;

		private RectInt active;

		private bool settling;

		private double removedVolume;

		private double initialVolume;

		private readonly List<Vector3> vertices = new List<Vector3>();

		private readonly List<Vector3> normals = new List<Vector3>();

		private readonly List<Color32> colors = new List<Color32>();

		private readonly List<int> indices = new List<int>();

		private readonly List<int> colliderIndices = new List<int>();

		private readonly List<Vector3> colliderVertices = new List<Vector3>();

		public double HayLeft => Math.Max(0.0, (initialVolume - removedVolume) * (double)strandsPerCubicMetre);

		public double HayTaken => removedVolume * (double)strandsPerCubicMetre;

		public bool IsSettling => settling;

		public float CellSize => cellSize;

		private void Awake()
		{
			talus = Mathf.Tan(reposeAngle * (MathF.PI / 180f)) * cellSize;
			points = Mathf.CeilToInt(2f * baseRadius * (1f + outlineWobble + 0.1f) / cellSize) + 1;
			points = (points - 1 + 16 - 1) / 16 * 16 + 1;
			chunksPerSide = (points - 1) / 16;
			float num = (float)(points - 1) * cellSize * 0.5f;
			minCorner = new Vector2(0f - num, 0f - num);
			heights = new float[points * points];
			delta = new float[points * points];
			BuildInitialShape();
			active = new RectInt(0, 0, points, points);
			for (int i = 0; i < 400; i++)
			{
				if (!SettleStep())
				{
					break;
				}
			}
			initialVolume = Volume();
			BuildChunks();
		}

		private void BuildInitialShape()
		{
			System.Random random = new System.Random(seed);
			int num = 5;
			float[] array = new float[num];
			float[] array2 = new float[num];
			for (int i = 0; i < num; i++)
			{
				array[i] = (float)(random.NextDouble() * Math.PI * 2.0);
				array2[i] = outlineWobble * (float)(0.4 + random.NextDouble()) / (float)(i + 1);
			}
			for (int j = 0; j < points; j++)
			{
				for (int k = 0; k < points; k++)
				{
					Vector2 vector = PointLocal(k, j);
					float num2 = Mathf.Atan2(vector.y, vector.x);
					float num3 = 1f;
					for (int l = 0; l < num; l++)
					{
						num3 += array2[l] * Mathf.Sin(num2 * (float)(l + 2) + array[l]);
					}
					float num4 = vector.magnitude / (baseRadius * num3);
					if (num4 >= 1f)
					{
						heights[j * points + k] = 0f;
						continue;
					}
					float num5 = Mathf.Pow(1f - Mathf.Pow(num4, 2.4f), 0.55f);
					float num6 = 1f + 0.035f * Mathf.Sin(vector.x * 1.7f + (float)seed) * Mathf.Cos(vector.y * 1.3f - (float)seed);
					heights[j * points + k] = peakHeight * num5 * num6;
				}
			}
		}

		private Vector2 PointLocal(int x, int z)
		{
			return minCorner + new Vector2(x, z) * cellSize;
		}

		private double Volume()
		{
			double num = 0.0;
			for (int i = 0; i < heights.Length; i++)
			{
				num += (double)heights[i];
			}
			return num * (double)cellSize * (double)cellSize;
		}

		public float SampleHeight(Vector2 local)
		{
			Vector2 vector = (local - minCorner) / cellSize;
			int num = Mathf.Clamp(Mathf.FloorToInt(vector.x), 0, points - 2);
			int num2 = Mathf.Clamp(Mathf.FloorToInt(vector.y), 0, points - 2);
			float t = Mathf.Clamp01(vector.x - (float)num);
			float t2 = Mathf.Clamp01(vector.y - (float)num2);
			float a = heights[num2 * points + num];
			float b = heights[num2 * points + num + 1];
			float a2 = heights[(num2 + 1) * points + num];
			return Mathf.Lerp(b: Mathf.Lerp(a2, heights[(num2 + 1) * points + num + 1], t), a: Mathf.Lerp(a, b, t), t: t2);
		}

		public float SampleHeightWorld(Vector3 world)
		{
			Vector3 vector = base.transform.InverseTransformPoint(world);
			return base.transform.TransformPoint(new Vector3(vector.x, SampleHeight(new Vector2(vector.x, vector.z)), vector.z)).y;
		}

		public double Take(Vector3 worldPoint, float radius, float depth)
		{
			Vector3 vector = base.transform.InverseTransformPoint(worldPoint);
			Vector2 vector2 = new Vector2(vector.x, vector.z);
			Vector2 vector3 = (vector2 - minCorner) / cellSize;
			int num = Mathf.CeilToInt(radius / cellSize) + 1;
			int num2 = Mathf.Max(0, Mathf.FloorToInt(vector3.x) - num);
			int num3 = Mathf.Min(points - 1, Mathf.CeilToInt(vector3.x) + num);
			int num4 = Mathf.Max(0, Mathf.FloorToInt(vector3.y) - num);
			int num5 = Mathf.Min(points - 1, Mathf.CeilToInt(vector3.y) + num);
			float a = Mathf.Max(0f, vector.y - radius);
			double num6 = 0.0;
			for (int i = num4; i <= num5; i++)
			{
				for (int j = num2; j <= num3; j++)
				{
					float num7 = Vector2.Distance(PointLocal(j, i), vector2) / radius;
					if (!(num7 >= 1f))
					{
						float num8 = (1f - num7 * num7) * (1f - num7 * num7);
						int num9 = i * points + j;
						float num10 = Mathf.Max(a, heights[num9] - depth * num8);
						if (!(num10 >= heights[num9]))
						{
							num6 += (double)(heights[num9] - num10);
							heights[num9] = num10;
						}
					}
				}
			}
			if (num6 <= 0.0)
			{
				return 0.0;
			}
			removedVolume += num6 * (double)cellSize * (double)cellSize;
			Activate(new RectInt(num2, num4, num3 - num2 + 1, num5 - num4 + 1));
			MarkDirty(num2, num4, num3, num5);
			return num6 * (double)cellSize * (double)cellSize * (double)strandsPerCubicMetre;
		}

		private void Activate(RectInt rect)
		{
			rect = Expand(rect, 2);
			active = (settling ? Union(active, rect) : rect);
			settling = true;
		}

		private RectInt Expand(RectInt rect, int by)
		{
			int num = Mathf.Max(0, rect.xMin - by);
			int num2 = Mathf.Max(0, rect.yMin - by);
			int num3 = Mathf.Min(points, rect.xMax + by);
			int num4 = Mathf.Min(points, rect.yMax + by);
			return new RectInt(num, num2, num3 - num, num4 - num2);
		}

		private static RectInt Union(RectInt a, RectInt b)
		{
			int num = Mathf.Min(a.xMin, b.xMin);
			int num2 = Mathf.Min(a.yMin, b.yMin);
			return new RectInt(num, num2, Mathf.Max(a.xMax, b.xMax) - num, Mathf.Max(a.yMax, b.yMax) - num2);
		}

		private void Update()
		{
			if (settling)
			{
				for (int i = 0; i < settleIterationsPerFrame; i++)
				{
					if (!settling)
					{
						break;
					}
					settling = SettleStep();
				}
			}
			RebuildDirtyChunks();
		}

		private bool SettleStep()
		{
			if (active.width <= 0 || active.height <= 0)
			{
				return false;
			}
			int xMin = active.xMin;
			int yMin = active.yMin;
			int num = active.xMax - 1;
			int num2 = active.yMax - 1;
			float limit = talus * 1.4142135f;
			int cx0 = int.MaxValue;
			int cz0 = int.MaxValue;
			int cx1 = -1;
			int cz1 = -1;
			for (int i = yMin; i <= num2; i++)
			{
				for (int j = xMin; j <= num; j++)
				{
					int i2 = i * points + j;
					Pair(i2, j + 1, i, talus);
					Pair(i2, j, i + 1, talus);
					Pair(i2, j + 1, i + 1, limit);
					Pair(i2, j - 1, i + 1, limit);
				}
			}
			if (cx1 < 0)
			{
				return false;
			}
			for (int k = Mathf.Max(0, cz0); k <= Mathf.Min(points - 1, cz1); k++)
			{
				for (int l = Mathf.Max(0, cx0); l <= Mathf.Min(points - 1, cx1); l++)
				{
					int num3 = k * points + l;
					heights[num3] = Mathf.Max(0f, heights[num3] + delta[num3]);
					delta[num3] = 0f;
				}
			}
			if (chunks != null)
			{
				MarkDirty(cx0, cz0, cx1, cz1);
			}
			active = Expand(new RectInt(cx0, cz0, cx1 - cx0 + 1, cz1 - cz0 + 1), 1);
			return true;
			void Pair(int num6, int nx, int nz, float num8)
			{
				if ((uint)nx < (uint)points && (uint)nz < (uint)points)
				{
					int num4 = nz * points + nx;
					float num5 = heights[num6] - heights[num4];
					float num7 = Mathf.Abs(num5) - num8;
					if (!(num7 <= 0.0005f))
					{
						float num9 = num7 * settleRate;
						if (num5 > 0f)
						{
							delta[num6] -= num9;
							delta[num4] += num9;
						}
						else
						{
							delta[num6] += num9;
							delta[num4] -= num9;
						}
						int a = num6 % points;
						int a2 = num6 / points;
						cx0 = Mathf.Min(cx0, Mathf.Min(a, nx));
						cx1 = Mathf.Max(cx1, Mathf.Max(a, nx));
						cz0 = Mathf.Min(cz0, Mathf.Min(a2, nz));
						cz1 = Mathf.Max(cz1, Mathf.Max(a2, nz));
					}
				}
			}
		}

		private void MarkDirty(int x0, int z0, int x1, int z1)
		{
			if (chunks == null)
			{
				return;
			}
			int num = Mathf.Clamp((x0 - 1) / 16, 0, chunksPerSide - 1);
			int num2 = Mathf.Clamp((x1 + 1) / 16, 0, chunksPerSide - 1);
			int num3 = Mathf.Clamp((z0 - 1) / 16, 0, chunksPerSide - 1);
			int num4 = Mathf.Clamp((z1 + 1) / 16, 0, chunksPerSide - 1);
			for (int i = num3; i <= num4; i++)
			{
				for (int j = num; j <= num2; j++)
				{
					Chunk obj = chunks[i * chunksPerSide + j];
					obj.Dirty = true;
					obj.ColliderDirty = true;
				}
			}
		}

		private void BuildChunks()
		{
			chunks = new Chunk[chunksPerSide * chunksPerSide];
			for (int i = 0; i < chunks.Length; i++)
			{
				GameObject gameObject = new GameObject("Hay chunk " + i);
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				Chunk chunk = new Chunk
				{
					Root = gameObject,
					Mesh = new Mesh
					{
						name = "Heightfield hay " + i,
						indexFormat = IndexFormat.UInt32
					},
					ColliderMesh = new Mesh
					{
						name = "Heightfield hay collision " + i
					},
					Dirty = true,
					ColliderDirty = true
				};
				chunk.Mesh.MarkDynamic();
				gameObject.AddComponent<MeshFilter>().sharedMesh = chunk.Mesh;
				MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterial = hayMaterial;
				meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
				chunk.Collider = gameObject.AddComponent<MeshCollider>();
				chunks[i] = chunk;
			}
			for (int j = 0; j < chunks.Length; j++)
			{
				BuildChunk(j, first: true);
			}
		}

		private void RebuildDirtyChunks()
		{
			float time = Time.time;
			int num = 4;
			for (int i = 0; i < chunks.Length; i++)
			{
				int num2 = (nextChunk + i) % chunks.Length;
				Chunk chunk = chunks[num2];
				if (chunk.Dirty && num > 0)
				{
					BuildChunk(num2, first: false);
					num--;
					nextChunk = num2 + 1;
				}
				if (chunk.ColliderDirty && time >= chunk.ColliderReadyAt)
				{
					chunk.Collider.sharedMesh = null;
					chunk.Collider.sharedMesh = ((chunk.ColliderMesh.vertexCount > 0) ? chunk.ColliderMesh : null);
					chunk.ColliderDirty = false;
					chunk.ColliderReadyAt = time + 0.1f;
				}
			}
		}

		private Vector3 NormalAt(int x, int z)
		{
			float num = heights[z * points + Mathf.Max(0, x - 1)];
			float num2 = heights[z * points + Mathf.Min(points - 1, x + 1)];
			float num3 = heights[Mathf.Max(0, z - 1) * points + x];
			return new Vector3(z: num3 - heights[Mathf.Min(points - 1, z + 1) * points + x], x: num - num2, y: 2f * cellSize).normalized;
		}

		private static uint Hash(uint a)
		{
			a ^= a >> 16;
			a *= 2146121005;
			a ^= a >> 15;
			a *= 2221713035u;
			a ^= a >> 16;
			return a;
		}

		private static float Unit(ref uint state)
		{
			state = Hash(state + 2654435769u);
			return (float)(state & 0xFFFFFF) / 16777216f;
		}

		private void BuildChunk(int index, bool first)
		{
			Chunk chunk = chunks[index];
			chunk.Dirty = false;
			int num = index % chunksPerSide * 16;
			int num2 = index / chunksPerSide * 16;
			vertices.Clear();
			normals.Clear();
			colors.Clear();
			indices.Clear();
			colliderVertices.Clear();
			colliderIndices.Clear();
			Color32 item = new Color32(118, 82, 36, byte.MaxValue);
			for (int i = 0; i <= 16; i++)
			{
				for (int j = 0; j <= 16; j++)
				{
					int num3 = num + j;
					int num4 = num2 + i;
					Vector2 vector = PointLocal(num3, num4);
					Vector3 vector2 = new Vector3(vector.x, heights[num4 * points + num3] - 0.03f, vector.y);
					vertices.Add(vector2);
					normals.Add(NormalAt(num3, num4));
					colors.Add(item);
					colliderVertices.Add(vector2 + new Vector3(0f, 0.03f, 0f));
				}
			}
			bool flag = false;
			for (int k = 0; k < 16; k++)
			{
				for (int l = 0; l < 16; l++)
				{
					int num5 = num + l;
					int num6 = num2 + k;
					if (!(Mathf.Max(Mathf.Max(heights[num6 * points + num5], heights[num6 * points + num5 + 1]), Mathf.Max(heights[(num6 + 1) * points + num5], heights[(num6 + 1) * points + num5 + 1])) <= 0.015f))
					{
						flag = true;
						int num7 = k * 17 + l;
						int item2 = num7 + 1;
						int num8 = num7 + 16 + 1;
						int item3 = num8 + 1;
						indices.Add(num7);
						indices.Add(num8);
						indices.Add(item2);
						indices.Add(item2);
						indices.Add(num8);
						indices.Add(item3);
						colliderIndices.Add(num7);
						colliderIndices.Add(num8);
						colliderIndices.Add(item2);
						colliderIndices.Add(item2);
						colliderIndices.Add(num8);
						colliderIndices.Add(item3);
					}
				}
			}
			for (int m = 0; m < 16; m++)
			{
				for (int n = 0; n < 16; n++)
				{
					int num9 = num + n;
					int num10 = num2 + m;
					for (int num11 = 0; num11 < strandsPerCell; num11++)
					{
						uint state = Hash((uint)((num9 * 73856093) ^ (num10 * 19349663) ^ (num11 * 83492791) ^ seed));
						float num12 = Unit(ref state);
						float num13 = Unit(ref state);
						Vector2 local = PointLocal(num9, num10) + new Vector2(num12, num13) * cellSize;
						float num14 = SampleHeight(local);
						if (!(num14 <= 0.02f))
						{
							flag = true;
							Vector3 vector3 = NormalAt(Mathf.Clamp(num9 + Mathf.RoundToInt(num12), 0, points - 1), Mathf.Clamp(num10 + Mathf.RoundToInt(num13), 0, points - 1));
							float f = Unit(ref state) * MathF.PI * 2f;
							Vector3 vector4 = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
							Vector3 normalized = (vector4 - vector3 * Vector3.Dot(vector4, vector3)).normalized;
							float num15 = (Unit(ref state) - 0.35f) * 0.7f;
							normalized = (normalized + vector3 * num15).normalized;
							float num16 = 0.32f + Unit(ref state) * 0.3f;
							float num17 = Unit(ref state) * 0.06f;
							Vector3 vector5 = new Vector3(local.x, num14 - num17, local.y) - normalized * (num16 * 0.35f);
							Vector3 tip = vector5 + normalized * num16;
							Vector3 side = Vector3.Cross(normalized, vector3).normalized * 0.012f;
							Color32 colour = ((Unit(ref state) < 0.15f) ? new Color32(150, 104, 44, byte.MaxValue) : Color32.Lerp(new Color32(196, 144, 62, byte.MaxValue), new Color32(240, 196, 108, byte.MaxValue), Unit(ref state)));
							AddRibbon(vector5, tip, side, vector3, colour);
							AddRibbon(vector5, tip, vector3 * 0.012f, vector3, colour);
						}
					}
				}
			}
			chunk.Mesh.Clear();
			if (flag)
			{
				chunk.Mesh.SetVertices(vertices);
				chunk.Mesh.SetNormals(normals);
				chunk.Mesh.SetColors(colors);
				chunk.Mesh.SetTriangles(indices, 0, calculateBounds: false);
				chunk.Mesh.RecalculateBounds();
			}
			chunk.ColliderMesh.Clear();
			if (colliderIndices.Count > 0)
			{
				chunk.ColliderMesh.SetVertices(colliderVertices);
				chunk.ColliderMesh.SetTriangles(colliderIndices, 0, calculateBounds: true);
			}
			chunk.ColliderDirty = true;
			if (first)
			{
				chunk.ColliderReadyAt = 0f;
			}
		}

		private void AddRibbon(Vector3 root, Vector3 tip, Vector3 side, Vector3 normal, Color32 colour)
		{
			int count = vertices.Count;
			vertices.Add(root - side);
			vertices.Add(root + side);
			vertices.Add(tip + side);
			vertices.Add(tip - side);
			for (int i = 0; i < 4; i++)
			{
				normals.Add(normal);
				colors.Add(colour);
			}
			indices.Add(count);
			indices.Add(count + 1);
			indices.Add(count + 2);
			indices.Add(count);
			indices.Add(count + 2);
			indices.Add(count + 3);
		}

		private void OnDestroy()
		{
			if (chunks == null)
			{
				return;
			}
			Chunk[] array = chunks;
			foreach (Chunk chunk in array)
			{
				if (chunk != null)
				{
					UnityEngine.Object.Destroy(chunk.Mesh);
					UnityEngine.Object.Destroy(chunk.ColliderMesh);
				}
			}
		}
	}
}
