using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class WeatherPuddlePresentation : MonoBehaviour
	{
		private const int TargetPuddleCount = 24;

		private const int MaximumPlacementAttempts = 520;

		private readonly Collider[] clearance = new Collider[32];

		private readonly List<Transform> puddles = new List<Transform>();

		private readonly List<Vector3> authoredScales = new List<Vector3>();

		private readonly List<RainPuddleSlipTrigger> slipTriggers = new List<RainPuddleSlipTrigger>();

		private GameObject puddleRoot;

		private Material puddleMaterial;

		private Mesh puddleMesh;

		private Mesh puddleTriggerMesh;

		private uint builtForSeed;

		private bool hasBuiltSeed;

		private float rainStrength;

		private float visibleAmount;

		private bool puddlePresentationDirty = true;

		private bool appliedPuddleArming;

		private void Update()
		{
			float num = ((rainStrength <= 0.001f) ? 0f : Mathf.Lerp(0.24f, 1f, rainStrength));
			float num2 = visibleAmount;
			visibleAmount = Mathf.MoveTowards(visibleAmount, num, Time.unscaledDeltaTime * ((num > visibleAmount) ? 0.2f : 0.42f));
			bool flag = rainStrength > 0.04f;
			if (!puddlePresentationDirty && num2 == visibleAmount && appliedPuddleArming == flag)
			{
				return;
			}
			puddlePresentationDirty = false;
			appliedPuddleArming = flag;
			for (int i = 0; i < puddles.Count; i++)
			{
				Transform transform = puddles[i];
				if (!(transform == null))
				{
					float num3 = Mathf.Clamp01(visibleAmount * 1.2f - (float)i * 0.0075f);
					num3 = num3 * num3 * (3f - 2f * num3);
					transform.localScale = authoredScales[i] * Mathf.Max(0.001f, num3);
					if (i < slipTriggers.Count && slipTriggers[i] != null)
					{
						slipTriggers[i].SetArmed(flag && num3 > 0.16f);
					}
				}
			}
			if (puddleRoot != null)
			{
				puddleRoot.SetActive(visibleAmount > 0.001f || rainStrength > 0.001f);
			}
		}

		private void OnDestroy()
		{
			if (puddleMaterial != null)
			{
				UnityEngine.Object.Destroy(puddleMaterial);
			}
			if (puddleMesh != null)
			{
				UnityEngine.Object.Destroy(puddleMesh);
			}
			if (puddleTriggerMesh != null)
			{
				UnityEngine.Object.Destroy(puddleTriggerMesh);
			}
		}

		public void SetRainStrength(float value)
		{
			rainStrength = Mathf.Clamp01(value);
			if (rainStrength <= 0.001f)
			{
				return;
			}
			ProceduralCampaignLevel proceduralCampaignLevel = ProceduralCampaignLevel.FindForScene(this);
			if (!(proceduralCampaignLevel == null))
			{
				uint contentSeed = proceduralCampaignLevel.ActiveRecipe.ContentSeed;
				if (puddleRoot == null || !hasBuiltSeed || builtForSeed != contentSeed)
				{
					RebuildPuddles(proceduralCampaignLevel, contentSeed);
				}
			}
		}

		public void ResetImmediately()
		{
			puddlePresentationDirty = true;
			rainStrength = 0f;
			visibleAmount = 0f;
			for (int i = 0; i < puddles.Count; i++)
			{
				Transform transform = puddles[i];
				if (transform != null)
				{
					transform.localScale = authoredScales[i] * 0.001f;
				}
				if (i < slipTriggers.Count && slipTriggers[i] != null)
				{
					slipTriggers[i].SetArmed(value: false);
				}
			}
			if (puddleRoot != null)
			{
				puddleRoot.SetActive(value: false);
			}
		}

		private void RebuildPuddles(ProceduralCampaignLevel level, uint activeSeed)
		{
			Terrain activeTerrain = Terrain.activeTerrain;
			if (level == null || activeTerrain == null || activeTerrain.terrainData == null)
			{
				return;
			}
			if (puddleRoot != null)
			{
				UnityEngine.Object.Destroy(puddleRoot);
			}
			puddles.Clear();
			authoredScales.Clear();
			slipTriggers.Clear();
			puddleRoot = new GameObject("Runtime Rain Puddles");
			puddlePresentationDirty = true;
			puddleRoot.transform.SetParent(base.transform, worldPositionStays: true);
			EnsurePuddleAssets();
			builtForSeed = activeSeed;
			hasBuiltSeed = true;
			uint num = activeSeed ^ 0xA17E5D43u;
			System.Random random = new System.Random((int)((num == 0) ? 1 : num));
			Bounds bounds = new Bounds(activeTerrain.transform.position + activeTerrain.terrainData.size * 0.5f, activeTerrain.terrainData.size);
			Vector2 vanPosition = level.ActiveRecipe.VanPosition;
			Vector3 vector = new Vector3(vanPosition.x, 0f, vanPosition.y);
			for (int i = 0; i < 520; i++)
			{
				if (puddles.Count >= 24)
				{
					break;
				}
				float f = (float)random.NextDouble() * MathF.PI * 2f;
				float num2 = Mathf.Sqrt(Mathf.Lerp(0.025f, 1f, (float)random.NextDouble())) * 34f;
				float num3 = Mathf.Clamp(vector.x + Mathf.Cos(f) * num2, bounds.min.x + 6f, bounds.max.x - 6f);
				float num4 = Mathf.Clamp(vector.z + Mathf.Sin(f) * num2, bounds.min.z + 6f, bounds.max.z - 6f);
				Vector3 worldPosition = new Vector3(num3, bounds.max.y + 5f, num4);
				float y = activeTerrain.SampleHeight(worldPosition) + activeTerrain.transform.position.y;
				Vector3 vector2 = new Vector3(num3, y, num4);
				Vector3 vector3 = new Vector3(Mathf.InverseLerp(bounds.min.x, bounds.max.x, num3), 0f, Mathf.InverseLerp(bounds.min.z, bounds.max.z, num4));
				float num5 = Mathf.Lerp(1.45f, 3.25f, (float)random.NextDouble());
				float num6 = Mathf.Lerp(1.05f, 2.55f, (float)random.NextDouble());
				if (!(activeTerrain.terrainData.GetInterpolatedNormal(vector3.x, vector3.z).y < 0.95f) && HasOpenGround(vector2, Mathf.Max(num5, num6) * 0.7f))
				{
					GameObject gameObject = new GameObject($"Rain Puddle {puddles.Count + 1:00}");
					gameObject.transform.SetParent(puddleRoot.transform, worldPositionStays: true);
					gameObject.transform.position = vector2 + Vector3.up * 0.04f;
					gameObject.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
					gameObject.transform.localScale = new Vector3(num5, 1f, num6) * 0.001f;
					gameObject.AddComponent<MeshFilter>().sharedMesh = puddleMesh;
					MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
					meshRenderer.sharedMaterial = puddleMaterial;
					meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
					meshRenderer.receiveShadows = false;
					meshRenderer.lightProbeUsage = LightProbeUsage.Off;
					meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
					MeshCollider meshCollider = gameObject.AddComponent<MeshCollider>();
					meshCollider.sharedMesh = puddleTriggerMesh;
					meshCollider.convex = true;
					meshCollider.isTrigger = true;
					meshCollider.enabled = false;
					RainPuddleSlipTrigger rainPuddleSlipTrigger = gameObject.AddComponent<RainPuddleSlipTrigger>();
					rainPuddleSlipTrigger.Configure(meshCollider);
					puddles.Add(gameObject.transform);
					authoredScales.Add(new Vector3(num5, 1f, num6));
					slipTriggers.Add(rainPuddleSlipTrigger);
				}
			}
		}

		private bool HasOpenGround(Vector3 point, float radius)
		{
			int num = Physics.OverlapSphereNonAlloc(point + Vector3.up * 0.35f, Mathf.Max(0.9f, radius), clearance, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = clearance[i];
				if (!(collider == null) && !(collider is TerrainCollider) && !(collider.GetComponentInParent<ProceduralNatureColliderCuller>() != null) && !(collider.attachedRigidbody != null))
				{
					return false;
				}
			}
			return true;
		}

		private void EnsurePuddleAssets()
		{
			if (puddleMesh == null)
			{
				puddleMesh = BuildPuddleMesh();
			}
			if (puddleTriggerMesh == null)
			{
				puddleTriggerMesh = BuildPuddleTriggerMesh();
			}
			if (!(puddleMaterial != null))
			{
				puddleMaterial = ToonWaterMaterialFactory.CreateRuntimeMaterial("Runtime Toon Rain Puddle", useAuthoredMeshShoreline: true);
			}
		}

		private static Mesh BuildPuddleMesh()
		{
			Vector3[] array = new Vector3[17];
			Color[] array2 = new Color[17];
			int[] array3 = new int[48];
			array[0] = Vector3.zero;
			array2[0] = Color.black;
			for (int i = 0; i < 16; i++)
			{
				array[i + 1] = PuddleVertex(i, 16, 0f);
				array2[i + 1] = Color.white;
				int num = i * 3;
				array3[num] = 0;
				array3[num + 1] = (i + 1) % 16 + 1;
				array3[num + 2] = i + 1;
			}
			Mesh mesh = new Mesh();
			mesh.name = "Runtime Low-Poly Puddle Mesh";
			mesh.vertices = array;
			mesh.colors = array2;
			mesh.triangles = array3;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Mesh BuildPuddleTriggerMesh()
		{
			Vector3[] array = new Vector3[32];
			List<int> list = new List<int>(180);
			for (int i = 0; i < 16; i++)
			{
				array[i] = PuddleVertex(i, 16, 0.16f);
				array[i + 16] = PuddleVertex(i, 16, -0.09f);
			}
			for (int j = 1; j < 15; j++)
			{
				list.Add(0);
				list.Add(j + 1);
				list.Add(j);
				list.Add(16);
				list.Add(16 + j);
				list.Add(16 + j + 1);
			}
			for (int k = 0; k < 16; k++)
			{
				int num = (k + 1) % 16;
				int item = k;
				int item2 = num;
				int item3 = k + 16;
				int item4 = num + 16;
				list.Add(item);
				list.Add(item4);
				list.Add(item2);
				list.Add(item);
				list.Add(item3);
				list.Add(item4);
			}
			Mesh mesh = new Mesh();
			mesh.name = "Runtime Puddle Exact Trigger Mesh";
			mesh.vertices = array;
			mesh.triangles = list.ToArray();
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Vector3 PuddleVertex(int index, int sides, float y)
		{
			float num = (float)index / (float)sides * MathF.PI * 2f;
			float num2 = 0.86f + 0.1f * Mathf.Sin(num * 3f + 0.8f) + 0.055f * Mathf.Sin(num * 5f + 1.9f);
			return new Vector3(Mathf.Cos(num) * num2, y, Mathf.Sin(num) * num2);
		}
	}
}
