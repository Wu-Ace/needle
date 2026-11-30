using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[ExecuteAlways]
	[DisallowMultipleComponent]
	public sealed class LowPolyTerrainVisualProxy : MonoBehaviour
	{
		public const string ShaderName = "Needle in a Haystack/Low-Poly Terrain Vertex Color";

		private const string GeneratedRootName = "__Generated Low-Poly Terrain Chunks";

		[Header("Editable source")]
		[SerializeField]
		private Terrain sourceTerrain;

		[Header("Faceted mesh")]
		[SerializeField]
		[Min(1f)]
		private int heightSampleStride = 8;

		[SerializeField]
		[Range(8f, 64f)]
		private int chunkCellSize = 32;

		[SerializeField]
		[Range(0f, 0.2f)]
		private float facetColorVariation = 0.045f;

		[SerializeField]
		private Color[] terrainLayerColors = Array.Empty<Color>();

		[Header("Rendering")]
		[SerializeField]
		private Material materialOverride;

		[SerializeField]
		private ShadowCastingMode shadowCastingMode = ShadowCastingMode.On;

		[SerializeField]
		private bool receiveShadows = true;

		private Transform generatedRoot;

		private Material generatedMaterial;

		[SerializeField]
		[HideInInspector]
		private bool visibilityOverrideActive;

		[SerializeField]
		[HideInInspector]
		private bool sourceHeightmapWasVisible;

		private int generatedChunkCount;

		private int generatedTriangleCount;

		public Terrain SourceTerrain => sourceTerrain;

		public int GeneratedChunkCount => generatedChunkCount;

		public int GeneratedTriangleCount => generatedTriangleCount;

		public bool IsPresenting
		{
			get
			{
				if (generatedRoot != null)
				{
					return generatedChunkCount > 0;
				}
				return false;
			}
		}

		public void Configure(Terrain configuredSource, Material configuredMaterial, int configuredHeightSampleStride, int configuredChunkCellSize, IReadOnlyList<Color> configuredLayerColors)
		{
			if (sourceTerrain != configuredSource)
			{
				ClearGeneratedGeometry();
				RestoreSourceRendering();
			}
			sourceTerrain = configuredSource;
			materialOverride = configuredMaterial;
			heightSampleStride = Mathf.Max(1, configuredHeightSampleStride);
			chunkCellSize = Mathf.Clamp(configuredChunkCellSize, 8, 64);
			if (configuredLayerColors == null)
			{
				terrainLayerColors = Array.Empty<Color>();
			}
			else
			{
				terrainLayerColors = new Color[configuredLayerColors.Count];
				for (int i = 0; i < configuredLayerColors.Count; i++)
				{
					terrainLayerColors[i] = configuredLayerColors[i];
				}
			}
			if (base.isActiveAndEnabled)
			{
				Rebuild();
			}
		}

		[ContextMenu("Rebuild Low-Poly Terrain Proxy")]
		public void Rebuild()
		{
			ClearGeneratedGeometry();
			generatedChunkCount = 0;
			generatedTriangleCount = 0;
			if (sourceTerrain == null || sourceTerrain.terrainData == null)
			{
				return;
			}
			CaptureAndHideSourceRendering();
			TerrainData terrainData = sourceTerrain.terrainData;
			int heightmapResolution = terrainData.heightmapResolution;
			if (heightmapResolution < 2)
			{
				return;
			}
			Material material = ResolveMaterial();
			if (material == null)
			{
				Debug.LogError("The low-poly terrain shader 'Needle in a Haystack/Low-Poly Terrain Vertex Color' was not found.", this);
				RestoreSourceRendering();
				return;
			}
			float[,] heights = terrainData.GetHeights(0, 0, heightmapResolution, heightmapResolution);
			float[,,] paint = ((terrainData.alphamapLayers > 0) ? terrainData.GetAlphamaps(0, 0, terrainData.alphamapWidth, terrainData.alphamapHeight) : null);
			GameObject gameObject = new GameObject("__Generated Low-Poly Terrain Chunks");
			gameObject.hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy;
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			generatedRoot = gameObject.transform;
			int num = Mathf.Clamp(heightSampleStride, 1, heightmapResolution - 1);
			int num2 = Mathf.CeilToInt((float)(heightmapResolution - 1) / (float)num);
			int num3 = Mathf.Clamp(chunkCellSize, 8, 64);
			for (int i = 0; i < num2; i += num3)
			{
				for (int j = 0; j < num2; j += num3)
				{
					int endCellX = Mathf.Min(j + num3, num2);
					int endCellZ = Mathf.Min(i + num3, num2);
					BuildChunk(terrainData, heights, paint, heightmapResolution, num, j, i, endCellX, endCellZ, material);
				}
			}
		}

		public void StopPresenting()
		{
			ClearGeneratedGeometry();
			RestoreSourceRendering();
		}

		private void OnEnable()
		{
			if (sourceTerrain != null)
			{
				Rebuild();
			}
		}

		private void OnDisable()
		{
			StopPresenting();
		}

		private void OnDestroy()
		{
			StopPresenting();
		}

		private void OnValidate()
		{
			heightSampleStride = Mathf.Max(1, heightSampleStride);
			chunkCellSize = Mathf.Clamp(chunkCellSize, 8, 64);
			facetColorVariation = Mathf.Clamp(facetColorVariation, 0f, 0.2f);
		}

		private void CaptureAndHideSourceRendering()
		{
			if (!(sourceTerrain == null))
			{
				if (!visibilityOverrideActive)
				{
					sourceHeightmapWasVisible = sourceTerrain.drawHeightmap;
					visibilityOverrideActive = true;
				}
				sourceTerrain.drawHeightmap = false;
			}
		}

		private void RestoreSourceRendering()
		{
			if (visibilityOverrideActive)
			{
				if (sourceTerrain != null)
				{
					sourceTerrain.drawHeightmap = sourceHeightmapWasVisible;
				}
				visibilityOverrideActive = false;
			}
		}

		private Material ResolveMaterial()
		{
			if (materialOverride != null)
			{
				return materialOverride;
			}
			Shader shader = Shader.Find("Needle in a Haystack/Low-Poly Terrain Vertex Color");
			if (shader == null)
			{
				return null;
			}
			generatedMaterial = new Material(shader)
			{
				name = "Low-Poly Terrain (Generated)",
				hideFlags = HideFlags.DontSave
			};
			return generatedMaterial;
		}

		private void BuildChunk(TerrainData data, float[,] heights, float[,,] paint, int heightResolution, int stride, int startCellX, int startCellZ, int endCellX, int endCellZ, Material material)
		{
			int num = (endCellX - startCellX) * (endCellZ - startCellZ);
			List<Vector3> list = new List<Vector3>(num * 6);
			List<Color32> colors = new List<Color32>(num * 6);
			List<int> list2 = new List<int>(num * 6);
			for (int i = startCellZ; i < endCellZ; i++)
			{
				for (int j = startCellX; j < endCellX; j++)
				{
					int num2 = Mathf.Min(j * stride, heightResolution - 1);
					int num3 = Mathf.Min(i * stride, heightResolution - 1);
					int num4 = Mathf.Min((j + 1) * stride, heightResolution - 1);
					int num5 = Mathf.Min((i + 1) * stride, heightResolution - 1);
					if (!CellContainsTerrainHole(data, num2, num3, num4, num5, heightResolution))
					{
						Vector3 a = BuildVertex(data, heights, num2, num3, heightResolution);
						Vector3 vector = BuildVertex(data, heights, num4, num3, heightResolution);
						Vector3 b = BuildVertex(data, heights, num2, num5, heightResolution);
						Vector3 vector2 = BuildVertex(data, heights, num4, num5, heightResolution);
						if (((j + i) & 1) == 0)
						{
							AddTriangle(list, colors, list2, a, b, vector2, SampleTriangleColor(paint, data, num2, num3, num2, num5, num4, num5, heightResolution, j, i, 0));
							AddTriangle(list, colors, list2, a, vector2, vector, SampleTriangleColor(paint, data, num2, num3, num4, num5, num4, num3, heightResolution, j, i, 1));
						}
						else
						{
							AddTriangle(list, colors, list2, a, b, vector, SampleTriangleColor(paint, data, num2, num3, num2, num5, num4, num3, heightResolution, j, i, 0));
							AddTriangle(list, colors, list2, vector, b, vector2, SampleTriangleColor(paint, data, num4, num3, num2, num5, num4, num5, heightResolution, j, i, 1));
						}
					}
				}
			}
			if (list.Count != 0)
			{
				Mesh mesh = new Mesh
				{
					name = $"Low-Poly Terrain {startCellX}_{startCellZ}",
					hideFlags = HideFlags.DontSave,
					indexFormat = ((list.Count > 65535) ? IndexFormat.UInt32 : IndexFormat.UInt16)
				};
				mesh.SetVertices(list);
				mesh.SetColors(colors);
				mesh.SetTriangles(list2, 0, calculateBounds: true);
				mesh.RecalculateNormals();
				mesh.RecalculateBounds();
				mesh.UploadMeshData(markNoLongerReadable: false);
				GameObject obj = new GameObject($"Chunk {startCellX}_{startCellZ}");
				obj.hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy;
				obj.layer = sourceTerrain.gameObject.layer;
				obj.transform.SetParent(generatedRoot, worldPositionStays: false);
				obj.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterial = material;
				meshRenderer.shadowCastingMode = shadowCastingMode;
				meshRenderer.receiveShadows = receiveShadows;
				meshRenderer.lightProbeUsage = LightProbeUsage.BlendProbes;
				meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
				generatedChunkCount++;
				generatedTriangleCount += list2.Count / 3;
			}
		}

		private Vector3 BuildVertex(TerrainData data, float[,] heights, int sampleX, int sampleZ, int heightResolution)
		{
			float num = (float)sampleX / (float)(heightResolution - 1);
			float num2 = (float)sampleZ / (float)(heightResolution - 1);
			Vector3 position = new Vector3(num * data.size.x, heights[sampleZ, sampleX] * data.size.y, num2 * data.size.z);
			Vector3 position2 = sourceTerrain.transform.TransformPoint(position);
			return base.transform.InverseTransformPoint(position2);
		}

		private bool CellContainsTerrainHole(TerrainData data, int sampleX0, int sampleZ0, int sampleX1, int sampleZ1, int heightResolution)
		{
			if (data.holesResolution <= 0)
			{
				return false;
			}
			float num = (float)(sampleX0 + sampleX1) * 0.5f / (float)(heightResolution - 1);
			float num2 = (float)(sampleZ0 + sampleZ1) * 0.5f / (float)(heightResolution - 1);
			int x = Mathf.Clamp(Mathf.RoundToInt(num * (float)(data.holesResolution - 1)), 0, data.holesResolution - 1);
			int y = Mathf.Clamp(Mathf.RoundToInt(num2 * (float)(data.holesResolution - 1)), 0, data.holesResolution - 1);
			return data.IsHole(x, y);
		}

		private Color32 SampleTriangleColor(float[,,] paint, TerrainData data, int sampleAX, int sampleAZ, int sampleBX, int sampleBZ, int sampleCX, int sampleCZ, int heightResolution, int cellX, int cellZ, int triangleIndex)
		{
			float u = (float)(sampleAX + sampleBX + sampleCX) / (3f * (float)(heightResolution - 1));
			float v = (float)(sampleAZ + sampleBZ + sampleCZ) / (3f * (float)(heightResolution - 1));
			Color color = SamplePaintColor(paint, data, u, v);
			float num = ((float)(uint)(((cellX * 73856093) ^ (cellZ * 19349663) ^ (triangleIndex * 83492791)) & 0x3FF) / 1023f * 2f - 1f) * facetColorVariation;
			color *= 1f + num;
			color.a = 1f;
			return color;
		}

		private Color SamplePaintColor(float[,,] paint, TerrainData data, float u, float v)
		{
			if (paint == null || data.alphamapLayers == 0)
			{
				return new Color(0.34f, 0.48f, 0.24f, 1f);
			}
			float num = Mathf.Clamp01(u) * (float)(data.alphamapWidth - 1);
			float num2 = Mathf.Clamp01(v) * (float)(data.alphamapHeight - 1);
			int num3 = Mathf.FloorToInt(num);
			int num4 = Mathf.FloorToInt(num2);
			int num5 = Mathf.Min(num3 + 1, data.alphamapWidth - 1);
			int num6 = Mathf.Min(num4 + 1, data.alphamapHeight - 1);
			float t = num - (float)num3;
			float t2 = num2 - (float)num4;
			Color black = Color.black;
			float num7 = 0f;
			for (int i = 0; i < data.alphamapLayers; i++)
			{
				float a = Mathf.Lerp(paint[num4, num3, i], paint[num4, num5, i], t);
				float b = Mathf.Lerp(paint[num6, num3, i], paint[num6, num5, i], t);
				float num8 = Mathf.Lerp(a, b, t2);
				Color layerColor = GetLayerColor(i);
				black += layerColor * num8;
				num7 += num8;
			}
			if (num7 > 0.0001f)
			{
				black /= num7;
			}
			black.a = 1f;
			return black;
		}

		private Color GetLayerColor(int layerIndex)
		{
			if (terrainLayerColors != null && layerIndex < terrainLayerColors.Length)
			{
				return terrainLayerColors[layerIndex];
			}
			return (layerIndex % 5) switch
			{
				0 => new Color(0.3f, 0.47f, 0.2f, 1f), 
				1 => new Color(0.38f, 0.25f, 0.14f, 1f), 
				2 => new Color(0.48f, 0.34f, 0.2f, 1f), 
				3 => new Color(0.22f, 0.39f, 0.16f, 1f), 
				_ => new Color(0.6f, 0.5f, 0.32f, 1f), 
			};
		}

		private static void AddTriangle(ICollection<Vector3> vertices, ICollection<Color32> colors, ICollection<int> indices, Vector3 a, Vector3 b, Vector3 c, Color32 color)
		{
			int count = vertices.Count;
			vertices.Add(a);
			vertices.Add(b);
			vertices.Add(c);
			colors.Add(color);
			colors.Add(color);
			colors.Add(color);
			indices.Add(count);
			indices.Add(count + 1);
			indices.Add(count + 2);
		}

		private void ClearGeneratedGeometry()
		{
			List<GameObject> list = new List<GameObject>();
			for (int num = base.transform.childCount - 1; num >= 0; num--)
			{
				Transform child = base.transform.GetChild(num);
				if (child.name == "__Generated Low-Poly Terrain Chunks")
				{
					list.Add(child.gameObject);
				}
			}
			foreach (GameObject item in list)
			{
				MeshFilter[] componentsInChildren = item.GetComponentsInChildren<MeshFilter>(includeInactive: true);
				foreach (MeshFilter meshFilter in componentsInChildren)
				{
					if (meshFilter != null && meshFilter.sharedMesh != null)
					{
						DestroyObject(meshFilter.sharedMesh);
					}
				}
				DestroyObject(item);
			}
			if (generatedMaterial != null)
			{
				DestroyObject(generatedMaterial);
			}
			generatedRoot = null;
			generatedMaterial = null;
			generatedChunkCount = 0;
			generatedTriangleCount = 0;
		}

		private new static void DestroyObject(UnityEngine.Object target)
		{
			if (!(target == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(target);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(target);
				}
			}
		}
	}
}
