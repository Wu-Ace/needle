using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class HayStrandHeap : MonoBehaviour
	{
		internal enum Fit
		{
			Loose = 0,
			Basin = 1
		}

		private struct Straw
		{
			public Vector2 Footprint;

			public float Share;

			public Quaternion Heading;

			public float Length;

			public float HalfWidth;

			public Color Color;
		}

		internal const int MaximumStraws = 160;

		private const float RootShade = 0.76f;

		private static Material material;

		internal const float BasinRimMargin = 0.94f;

		private const float BasinLongAxisBias = 0.5f;

		private const float BasinFloorClearance = 0.004f;

		private const int BasinStraws = 260;

		internal const float BasinCoreShare = 0.84f;

		private const int CoreRings = 8;

		private const int CoreSegments = 28;

		private Fit fit;

		private Transform core;

		private Mesh coreMesh;

		private readonly List<Straw> straws = new List<Straw>();

		private float halfWidth;

		private float halfLength;

		private float height;

		private float fill = -1f;

		private Mesh mesh;

		private readonly List<Vector3> vertices = new List<Vector3>();

		private readonly List<Vector3> normals = new List<Vector3>();

		private readonly List<Color> colors = new List<Color>();

		private readonly List<int> triangles = new List<int>();

		internal static Material SharedStrandMaterial => StrandMaterial;

		private static Material StrandMaterial
		{
			get
			{
				if (material != null)
				{
					return material;
				}
				Shader shader = Resources.Load<Shader>("HayStrandMesh") ?? Shader.Find("Needle in a Haystack/Hay Strand Mesh");
				material = ((shader != null) ? new Material(shader)
				{
					name = "Runtime Hay Strand Mesh",
					hideFlags = HideFlags.DontSave
				} : HayStrandVisualResources.HayMaterial);
				return material;
			}
		}

		internal static HayStrandHeap Create(Transform parent, float halfWidth, float halfLength, float height, int seed, Fit fit = Fit.Loose)
		{
			GameObject obj = new GameObject("Hay strand heap", typeof(MeshFilter), typeof(MeshRenderer));
			obj.transform.SetParent(parent, worldPositionStays: false);
			obj.layer = parent.gameObject.layer;
			HayStrandHeap hayStrandHeap = obj.AddComponent<HayStrandHeap>();
			hayStrandHeap.fit = fit;
			hayStrandHeap.Build(halfWidth, halfLength, height, seed);
			return hayStrandHeap;
		}

		private float Surface(float x, float y)
		{
			float num = x / halfWidth * (x / halfWidth) + y / halfLength * (y / halfLength);
			if (!(num >= 1f))
			{
				return height * Mathf.Pow(1f - num, 0.6f);
			}
			return 0f;
		}

		private void Build(float width, float length, float peak, int seed)
		{
			halfWidth = width;
			halfLength = length;
			height = peak;
			System.Random random = new System.Random(seed);
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			bool flag = fit == Fit.Basin;
			float num = Mathf.Min(halfWidth, halfLength) * (flag ? 1f : 1.5f);
			int num2 = (flag ? 260 : 160);
			for (int i = 0; i < num2; i++)
			{
				float num3 = Mathf.Sqrt(Next(0f, 1f)) * 0.92f;
				float f = Next(0f, MathF.PI * 2f);
				Vector2 footprint = new Vector2(Mathf.Cos(f) * num3 * halfWidth, Mathf.Sin(f) * num3 * halfLength);
				float share = Next(0f, 1f);
				float num4 = Next(0f, 360f);
				float num5 = Next(-16f, 16f);
				float num6 = Next(0.12f, 0.22f);
				if (flag)
				{
					num4 = BiasTowardLongAxis(num4, halfWidth, halfLength);
				}
				Straw item = new Straw
				{
					Footprint = footprint,
					Share = share,
					Heading = Quaternion.AngleAxis(num4, Vector3.forward) * Quaternion.Euler(0f, 90f + num5, 0f),
					Color = new Color(0.88f, 0.5f, 0.08f, 1f),
					Length = (flag ? Mathf.Min(num6, num) : num6),
					HalfWidth = 0.006f
				};
				if (activeLocalDirector != null && activeLocalDirector.TrySampleStrandAppearance(seed * 7919 + i, out var pose))
				{
					item.Color = pose.Color;
					item.Length = Mathf.Clamp(pose.Length, 0.08f, num);
					item.HalfWidth = Mathf.Clamp(pose.Width, 0.003f, 0.012f);
				}
				if (flag)
				{
					FitInsideFootprint(ref item.Footprint, ref item.Length, item.Heading * Vector3.forward, halfWidth * 0.94f, halfLength * 0.94f);
				}
				straws.Add(item);
			}
			straws.Sort((Straw a, Straw b) => a.Share.CompareTo(b.Share));
			mesh = new Mesh
			{
				name = "Hay strand heap"
			};
			mesh.MarkDynamic();
			GetComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer component = GetComponent<MeshRenderer>();
			component.sharedMaterial = StrandMaterial;
			component.shadowCastingMode = ShadowCastingMode.On;
			component.receiveShadows = false;
			if (flag)
			{
				BuildCore(seed);
			}
			SetFill(1f);
			float Next(float low, float high)
			{
				return low + (float)random.NextDouble() * (high - low);
			}
		}

		private void BuildCore(int seed)
		{
			Vector4[] waves = HayFallenChunkVisual.LumpNoise(seed);
			List<Vector3> list = new List<Vector3>(225);
			List<int> list2 = new List<int>(1260);
			list.Add(new Vector3(0f, 0f, Height(0f, 0f, Vector3.forward)));
			for (int i = 1; i <= 8; i++)
			{
				float num = (float)i / 8f * 0.94f;
				for (int j = 0; j < 28; j++)
				{
					float f = (float)j * MathF.PI * 2f / 28f;
					float x = Mathf.Cos(f) * num * halfWidth;
					float y = Mathf.Sin(f) * num * halfLength;
					float z = ((i == 8) ? 0.004f : Mathf.Max(0.004f, Height(x, y, new Vector3(Mathf.Cos(f) * num, Mathf.Sin(f) * num, 1f - num))));
					list.Add(new Vector3(x, y, z));
				}
			}
			for (int k = 0; k < 28; k++)
			{
				int num2 = (k + 1) % 28;
				list2.Add(0);
				list2.Add(1 + k);
				list2.Add(1 + num2);
				for (int l = 1; l < 8; l++)
				{
					int num3 = 1 + (l - 1) * 28;
					int num4 = num3 + 28;
					list2.Add(num3 + k);
					list2.Add(num4 + k);
					list2.Add(num4 + num2);
					list2.Add(num3 + k);
					list2.Add(num4 + num2);
					list2.Add(num3 + num2);
				}
			}
			coreMesh = new Mesh
			{
				name = "Hay strand heap core"
			};
			coreMesh.SetVertices(list);
			coreMesh.SetTriangles(list2, 0);
			coreMesh.RecalculateNormals();
			coreMesh.RecalculateBounds();
			GameObject gameObject = new GameObject("Packed hay core", typeof(MeshFilter), typeof(MeshRenderer));
			gameObject.layer = base.gameObject.layer;
			core = gameObject.transform;
			core.SetParent(base.transform, worldPositionStays: false);
			gameObject.GetComponent<MeshFilter>().sharedMesh = coreMesh;
			MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
			component.sharedMaterial = HayFallenChunkVisual.CoreMaterial;
			component.shadowCastingMode = ShadowCastingMode.On;
			float Height(float x2, float y2, Vector3 direction)
			{
				return Surface(x2, y2) * 0.84f * (1f + (HayFallenChunkVisual.Lumpiness(direction.normalized, waves) - 1f) * 0.4f);
			}
		}

		internal static float BiasTowardLongAxis(float headingDegrees, float halfWidth, float halfLength)
		{
			float f = headingDegrees * (MathF.PI / 180f);
			float num = Mathf.Cos(f);
			float num2 = Mathf.Sin(f);
			if (halfLength >= halfWidth)
			{
				num *= 0.5f;
			}
			else
			{
				num2 *= 0.5f;
			}
			return Mathf.Atan2(num2, num) * 57.29578f;
		}

		internal static void FitInsideFootprint(ref Vector2 center, ref float length, Vector3 axis, float a, float b)
		{
			if (!(a <= 0f) && !(b <= 0f))
			{
				Vector2 lhs = new Vector2(center.x / a, center.y / b);
				Vector2 rhs = new Vector2(axis.x / a, axis.y / b);
				if (lhs.sqrMagnitude >= 1f)
				{
					lhs *= 0.98f / Mathf.Sqrt(lhs.sqrMagnitude);
					center = new Vector2(lhs.x * a, lhs.y * b);
				}
				float sqrMagnitude = rhs.sqrMagnitude;
				if (!(sqrMagnitude < 1E-08f))
				{
					float num = Vector2.Dot(lhs, rhs);
					float num2 = Mathf.Sqrt(Mathf.Max(0f, num * num - sqrMagnitude * (lhs.sqrMagnitude - 1f)));
					float num3 = (0f - num + num2) / sqrMagnitude;
					float num4 = (0f - num - num2) / sqrMagnitude;
					length = Mathf.Min(length, (num3 - num4) * 0.98f);
					float num5 = length * 0.5f;
					float num6 = Mathf.Clamp(0f, num4 + num5, num3 - num5);
					center += new Vector2(axis.x, axis.y) * num6;
				}
			}
		}

		internal bool StrawEndsInsideFootprint(float tolerance)
		{
			float num = halfWidth + tolerance;
			float num2 = halfLength + tolerance;
			foreach (Straw straw in straws)
			{
				Vector3 vector = straw.Heading * Vector3.forward;
				Vector2 vector2 = new Vector2(vector.x, vector.y) * (straw.Length * 0.5f);
				Vector2 vector3 = straw.Footprint - vector2;
				Vector2 vector4 = straw.Footprint + vector2;
				if (vector3.x / num * (vector3.x / num) + vector3.y / num2 * (vector3.y / num2) > 1f)
				{
					return false;
				}
				if (vector4.x / num * (vector4.x / num) + vector4.y / num2 * (vector4.y / num2) > 1f)
				{
					return false;
				}
			}
			return straws.Count > 0;
		}

		internal void SetFill(float value)
		{
			value = Mathf.Clamp01(value);
			if (Mathf.Abs(value - fill) < 0.005f || mesh == null)
			{
				return;
			}
			fill = value;
			int num = ((!(value <= 0f)) ? Mathf.Clamp(Mathf.CeilToInt(value * (float)straws.Count), 12, straws.Count) : 0);
			float num2 = Mathf.Lerp(0.35f, 1f, Mathf.Sqrt(value));
			if (core != null)
			{
				core.gameObject.SetActive(num > 0);
				core.localScale = new Vector3(1f, 1f, num2);
			}
			float a = ((core != null) ? 0.84f : 0.55f);
			vertices.Clear();
			normals.Clear();
			colors.Clear();
			triangles.Clear();
			for (int i = 0; i < num; i++)
			{
				Straw straw = straws[i];
				float num3 = Mathf.Max(0.006f, Surface(straw.Footprint.x, straw.Footprint.y) * num2 * Mathf.Lerp(a, 1.02f, straw.Share));
				Vector3 vector = straw.Heading * Vector3.forward;
				if (fit == Fit.Basin)
				{
					num3 = Mathf.Max(num3, Mathf.Abs(vector.z) * straw.Length * 0.5f + 0.004f);
				}
				Vector3 vector2 = new Vector3(straw.Footprint.x, straw.Footprint.y, num3);
				Vector3 root = vector2 - vector * (straw.Length * 0.5f);
				Vector3 tip = vector2 + vector * (straw.Length * 0.5f);
				Vector3 vector3 = straw.Heading * Vector3.right;
				Vector3 vector4 = straw.Heading * Vector3.up;
				AddBlade(root, tip, vector3 * straw.HalfWidth, straw.Color);
				AddBlade(root, tip, vector4 * straw.HalfWidth, straw.Color);
			}
			mesh.Clear();
			mesh.SetVertices(vertices);
			mesh.SetNormals(normals);
			mesh.SetColors(colors);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
		}

		private void AddBlade(Vector3 root, Vector3 tip, Vector3 side, Color color)
		{
			int count = vertices.Count;
			Vector3 normalized = Vector3.Cross(side, tip - root).normalized;
			if (QualitySettings.activeColorSpace == ColorSpace.Linear)
			{
				color = color.linear;
			}
			Color item = color * 0.76f;
			item.a = 1f;
			vertices.Add(root - side);
			vertices.Add(root + side);
			vertices.Add(tip);
			normals.Add(normalized);
			normals.Add(normalized);
			normals.Add(normalized);
			colors.Add(item);
			colors.Add(item);
			colors.Add(color);
			triangles.Add(count);
			triangles.Add(count + 1);
			triangles.Add(count + 2);
		}

		private void OnDestroy()
		{
			if (mesh != null)
			{
				UnityEngine.Object.Destroy(mesh);
			}
			if (coreMesh != null)
			{
				UnityEngine.Object.Destroy(coreMesh);
			}
		}
	}
}
