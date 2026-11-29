using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PlacementGridOverlay : MonoBehaviour
	{
		public delegate bool GroundSampler(Vector3 point, float nearY, out float height);

		public delegate bool AreaTest(Vector3 point);

		public const int LinesPerAxis = 10;

		private const float Lift = 0.04f;

		private const float Width = 0.035f;

		private const float EdgeWidth = 0.4f;

		private static readonly Color LineColor = new Color(0.78f, 1f, 0.82f, 0.4f);

		private static readonly Color RespawnColor = new Color(1f, 0.56f, 0.12f, 0.8f);

		private const float RespawnLift = 0.008f;

		private readonly LineRenderer[] lines = new LineRenderer[20];

		private readonly Vector3[] points = new Vector3[10];

		private readonly float[] heights = new float[100];

		private readonly bool[] crossingInArea = new bool[100];

		private readonly bool[] segmentInArea = new bool[180];

		private readonly List<LineRenderer> respawnRuns = new List<LineRenderer>();

		private readonly Vector3[] runPoints = new Vector3[10];

		private AnimationCurve taper;

		private AnimationCurve runTaper;

		private const int RunTaperKeys = 5;

		private Material material;

		private Material respawnMaterial;

		private bool built;

		private bool current;

		private int cellX;

		private int cellZ;

		private int areaVersion = int.MinValue;

		private float baseHeight;

		public int Rebuilds { get; private set; }

		public int RespawnRunCount
		{
			get
			{
				int num = 0;
				foreach (LineRenderer respawnRun in respawnRuns)
				{
					if (respawnRun != null && respawnRun.enabled)
					{
						num++;
					}
				}
				return num;
			}
		}

		public Vector3 Point(int line, int along)
		{
			if (!(lines[line] != null))
			{
				return default;
			}
			return lines[line].GetPosition(along);
		}

		public void Show(Vector3 center, GroundSampler sampler, AreaTest area = null, int version = 0)
		{
			if (!base.gameObject.activeSelf)
			{
				base.gameObject.SetActive(value: true);
				current = false;
			}
			int num = PlacementGrid.Cell(center.x);
			int num2 = PlacementGrid.Cell(center.z);
			if ((current && num == cellX && num2 == cellZ && Mathf.Abs(center.y - baseHeight) < 0.1f && version == areaVersion) || !Build())
			{
				return;
			}
			cellX = num;
			cellZ = num2;
			baseHeight = center.y;
			current = true;
			Rebuilds++;
			areaVersion = version;
			for (int i = 0; i < 10; i++)
			{
				for (int j = 0; j < 10; j++)
				{
					heights[i * 10 + j] = ((sampler != null && sampler(Crossing(i, j), baseHeight, out var height)) ? height : baseHeight);
				}
			}
			for (int k = 0; k < 10; k++)
			{
				for (int l = 0; l < 10; l++)
				{
					points[l] = Lifted(k, l);
				}
				lines[k].SetPositions(points);
				for (int m = 0; m < 10; m++)
				{
					points[m] = Lifted(m, k);
				}
				lines[10 + k].SetPositions(points);
			}
			ShowRespawnArea(area);
		}

		private void ShowRespawnArea(AreaTest area)
		{
			for (int i = 0; i < 10; i++)
			{
				for (int j = 0; j < 10; j++)
				{
					crossingInArea[i * 10 + j] = area?.Invoke(Crossing(i, j)) ?? false;
				}
			}
			int num = 9;
			int num2 = 0;
			for (int k = 0; k < 10; k++)
			{
				for (int l = 0; l < num; l++)
				{
					segmentInArea[k * num + l] = area != null && (crossingInArea[l * 10 + k] || crossingInArea[(l + 1) * 10 + k] || area((Crossing(l, k) + Crossing(l + 1, k)) * 0.5f));
					segmentInArea[(10 + k) * num + l] = area != null && (crossingInArea[k * 10 + l] || crossingInArea[k * 10 + l + 1] || area((Crossing(k, l) + Crossing(k, l + 1)) * 0.5f));
				}
			}
			for (int m = 0; m < lines.Length; m++)
			{
				int n = 0;
				while (n < num)
				{
					if (!segmentInArea[m * num + n])
					{
						n++;
						continue;
					}
					int first = n;
					for (; n < num && segmentInArea[m * num + n]; n++)
					{
					}
					ShowRun(num2++, m, first, n);
				}
			}
			for (int num3 = num2; num3 < respawnRuns.Count; num3++)
			{
				respawnRuns[num3].enabled = false;
			}
		}

		private void ShowRun(int index, int line, int first, int last)
		{
			while (respawnRuns.Count <= index)
			{
				respawnRuns.Add(NewLine("Placement grid respawn area", respawnMaterial));
			}
			LineRenderer lineRenderer = respawnRuns[index];
			bool flag = line < 10;
			int num = (flag ? line : (line - 10));
			int num2 = last - first + 1;
			for (int i = 0; i < num2; i++)
			{
				Vector3 vector = (flag ? Lifted(first + i, num) : Lifted(num, first + i));
				runPoints[i] = vector + Vector3.up * 0.008f;
			}
			lineRenderer.positionCount = num2;
			lineRenderer.SetPositions(runPoints);
			float a = (float)first / 9f;
			float b = (float)last / 9f;
			for (int j = 0; j < 5; j++)
			{
				float num3 = (float)j / 4f;
				runTaper.MoveKey(j, new Keyframe(num3, taper.Evaluate(Mathf.Lerp(a, b, num3))));
			}
			lineRenderer.widthCurve = runTaper;
			lineRenderer.widthMultiplier = lines[line].widthMultiplier;
			lineRenderer.enabled = true;
		}

		public void Hide()
		{
			current = false;
			if (base.gameObject.activeSelf)
			{
				base.gameObject.SetActive(value: false);
			}
		}

		private Vector3 Crossing(int i, int j)
		{
			return new Vector3((float)(cellX - 4 + i) * 1f, baseHeight, (float)(cellZ - 4 + j) * 1f);
		}

		private Vector3 Lifted(int i, int j)
		{
			Vector3 result = Crossing(i, j);
			result.y = heights[i * 10 + j] + 0.04f;
			return result;
		}

		private bool Build()
		{
			if (built)
			{
				return material != null;
			}
			built = true;
			Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
			if (shader == null)
			{
				return false;
			}
			material = new Material(shader)
			{
				name = "Placement Grid Lines",
				renderQueue = 3050
			};
			material.SetColor("_BaseColor", LineColor);
			material.SetFloat("_Surface", 1f);
			material.SetFloat("_ZWrite", 0f);
			material.SetFloat("_SrcBlend", 5f);
			material.SetFloat("_DstBlend", 10f);
			material.SetFloat("_SrcBlendAlpha", 1f);
			material.SetFloat("_DstBlendAlpha", 10f);
			material.SetOverrideTag("RenderType", "Transparent");
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			respawnMaterial = new Material(material)
			{
				name = "Placement Grid Respawn Area",
				renderQueue = 3051
			};
			respawnMaterial.SetColor("_BaseColor", RespawnColor);
			taper = new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.4f));
			runTaper = new AnimationCurve();
			for (int i = 0; i < 5; i++)
			{
				runTaper.AddKey((float)i / 4f, 1f);
			}
			float num = 4.5f;
			for (int j = 0; j < lines.Length; j++)
			{
				LineRenderer lineRenderer = NewLine("Placement grid line", material);
				lineRenderer.positionCount = 10;
				lineRenderer.widthCurve = taper;
				lineRenderer.widthMultiplier = 0.035f * Mathf.Lerp(1f, 0.4f, Mathf.Abs((float)(j % 10) - num) / num);
				lines[j] = lineRenderer;
			}
			return true;
		}

		private LineRenderer NewLine(string name, Material shared)
		{
			GameObject obj = new GameObject(name);
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
			lineRenderer.sharedMaterial = shared;
			lineRenderer.useWorldSpace = true;
			lineRenderer.numCapVertices = 0;
			lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
			lineRenderer.receiveShadows = false;
			lineRenderer.lightProbeUsage = LightProbeUsage.Off;
			lineRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
			return lineRenderer;
		}

		private void OnDestroy()
		{
			Material[] array = new Material[2] { this.material, respawnMaterial };
			foreach (Material material in array)
			{
				if (!(material == null))
				{
					if (Application.isPlaying)
					{
						Object.Destroy(material);
					}
					else
					{
						Object.DestroyImmediate(material);
					}
				}
			}
		}
	}
}
