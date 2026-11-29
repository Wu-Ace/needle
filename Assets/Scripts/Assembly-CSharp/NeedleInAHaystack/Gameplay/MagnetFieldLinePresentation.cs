using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class MagnetFieldLinePresentation : MonoBehaviour
	{
		private const int LineCount = 6;

		private const int PointsPerLine = 13;

		private static Material sharedLineMaterial;

		private readonly LineRenderer[] lines = new LineRenderer[6];

		private bool built;

		private bool powered;

		private float visibility;

		public void SetPowered(bool value)
		{
			if (!built)
			{
				Build();
			}
			powered = value;
			base.enabled = powered || visibility > 0.001f;
		}

		private void Build()
		{
			if (!built)
			{
				built = true;
				Material sharedMaterial = ResolveLineMaterial();
				for (int i = 0; i < lines.Length; i++)
				{
					GameObject obj = new GameObject($"Magnetic Field Line {i + 1}");
					obj.layer = base.gameObject.layer;
					obj.transform.SetParent(base.transform, worldPositionStays: false);
					LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
					lineRenderer.useWorldSpace = false;
					lineRenderer.loop = false;
					lineRenderer.positionCount = 13;
					lineRenderer.alignment = LineAlignment.TransformZ;
					lineRenderer.textureMode = LineTextureMode.Stretch;
					lineRenderer.numCapVertices = 2;
					lineRenderer.numCornerVertices = 2;
					lineRenderer.sharedMaterial = sharedMaterial;
					lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
					lineRenderer.receiveShadows = false;
					lineRenderer.startWidth = 0f;
					lineRenderer.endWidth = 0f;
					lineRenderer.startColor = Color.clear;
					lineRenderer.endColor = Color.clear;
					lineRenderer.enabled = false;
					lines[i] = lineRenderer;
				}
			}
		}

		private void Update()
		{
			float target = (powered ? 1f : 0f);
			visibility = Mathf.MoveTowards(visibility, target, Time.unscaledDeltaTime * 5.5f);
			float num = Time.unscaledTime * 1.45f;
			for (int i = 0; i < lines.Length; i++)
			{
				LineRenderer lineRenderer = lines[i];
				if (!(lineRenderer == null) && (lineRenderer.enabled = visibility > 0.002f))
				{
					float num2 = Mathf.Lerp(-1f, 1f, (float)i / 5f);
					float num3 = Mathf.Sin(num * 2.2f + (float)i * 1.37f);
					float num4 = 0.19f + Mathf.Repeat(num + (float)i * 0.19f, 1f) * 0.2f;
					for (int j = 0; j < 13; j++)
					{
						float num5 = (float)j / 12f;
						float num6 = Mathf.Sin(num5 * MathF.PI);
						lineRenderer.SetPosition(j, new Vector3(num2 * (0.045f + num6 * num4), Mathf.Cos(num5 * MathF.PI) * num4 * 0.46f + num3 * num6 * 0.012f, Mathf.Lerp(0.02f, 0.47f, num5) + num6 * num4 * 0.36f));
					}
					float num7 = visibility * Mathf.Sin(Mathf.Clamp01(Mathf.Repeat(num + (float)i * 0.19f, 1f)) * MathF.PI);
					Color startColor = new Color(1f, 0.22f, 0.08f, num7 * 0.88f);
					Color endColor = new Color(1f, 0.74f, 0.22f, num7 * 0.08f);
					lineRenderer.startColor = startColor;
					lineRenderer.endColor = endColor;
					lineRenderer.startWidth = 0.014f * visibility;
					lineRenderer.endWidth = 0.004f * visibility;
				}
			}
			if (!powered && visibility <= 0.001f)
			{
				base.enabled = false;
			}
		}

		private static Material ResolveLineMaterial()
		{
			if (sharedLineMaterial != null)
			{
				return sharedLineMaterial;
			}
			sharedLineMaterial = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"))
			{
				name = "Magnet Field Lines",
				hideFlags = HideFlags.HideAndDontSave
			};
			return sharedLineMaterial;
		}
	}
}
