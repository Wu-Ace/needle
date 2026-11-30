using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public static class FlexibleConveyorCurve
	{
		public const int Segments = 32;

		private static readonly Vector3[] centersBuffer = new Vector3[33];

		private static readonly Vector3[] upsBuffer = new Vector3[33];

		private static readonly Vector3[] rightsBuffer = new Vector3[33];

		private static readonly Vector3[] vertexBuffer = new Vector3[132];

		private static readonly Vector2[] uvBuffer = new Vector2[132];

		private static readonly Vector2[] distanceUvBuffer = new Vector2[132];

		private static readonly int[] triangleBuffer = new int[780];

		private const float CurveFraction = 0.42f;

		private const float LeadFraction = 0.16f;

		public static bool IsTraversable(float length, Vector3 start, Vector3 end)
		{
			float num = (IsCompactReturn(length, start, end) ? 0.28f : 0.65f);
			Vector3 vector = Point(length, start, end, 0f);
			Vector3 vector2 = Tangent(length, start, end, 0f);
			for (int i = 1; i <= 32; i++)
			{
				float t = (float)i / 32f;
				Vector3 vector3 = Point(length, start, end, t);
				Vector3 lhs = vector3 - vector;
				Vector3 vector4 = Tangent(length, start, end, t);
				float num2 = Vector3.Angle(vector2, vector4) * (MathF.PI / 180f);
				if (lhs.sqrMagnitude < 1E-06f || Vector3.Dot(lhs, vector2) <= 0f || (num2 > 0.001f && lhs.magnitude / num2 < num))
				{
					return false;
				}
				vector = vector3;
				vector2 = vector4;
			}
			return true;
		}

		public static Vector3 Direction(Vector3 value)
		{
			if (!float.IsFinite(value.x) || !float.IsFinite(value.y) || !float.IsFinite(value.z) || !(value.sqrMagnitude > 0.01f))
			{
				return Vector3.forward;
			}
			return value.normalized;
		}

		private static bool IsCompactReturn(float length, Vector3 start, Vector3 end)
		{
			start = Direction(start);
			end = Direction(end);
			if (length < 4.25f)
			{
				if (!(start.z < -0.12f))
				{
					return Vector3.Dot(start, end) < -0.72f;
				}
				return true;
			}
			return false;
		}

		private static bool IsParallelReturn(float length, Vector3 start, Vector3 end)
		{
			start = Direction(start);
			end = Direction(end);
			if (length < 4.25f && Vector3.Dot(start, end) < -0.98f && Mathf.Abs(start.z) < 0.12f)
			{
				return Mathf.Abs(end.z) < 0.12f;
			}
			return false;
		}

		private static bool IsStraight(Vector3 start, Vector3 end)
		{
			if (Vector3.Dot(Direction(start), Vector3.forward) > 0.999f)
			{
				return Vector3.Dot(Direction(end), Vector3.forward) > 0.999f;
			}
			return false;
		}

		private static void NormalCurve(float length, Vector3 startDirection, Vector3 endDirection, out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 join, out Vector3 d)
		{
			a = new Vector3(0f, 0.44f, (0f - length) * 0.5f);
			d = new Vector3(0f, 0.44f, length * 0.5f);
			Vector3 vector = Direction(startDirection);
			Vector3 vector2 = Direction(endDirection);
			float num = Mathf.Clamp(length * 0.35f, 0.7f, Mathf.Max(0.7f, length * 0.5f));
			join = d - vector2 * num;
			float num2 = Mathf.Max(0.5f, Vector3.Distance(a, join));
			b = a + vector * Mathf.Min(num2 * 0.55f, length * 0.42f);
			c = join - vector2 * Mathf.Min(num2 * 0.38f, num * 0.55f);
		}

		private static void TrimmedBend(float length, Vector3 startDirection, Vector3 endDirection, out Vector3 a, out Vector3 entry, out Vector3 b, out Vector3 c, out Vector3 exit, out Vector3 d)
		{
			a = new Vector3(0f, 0.44f, (0f - length) * 0.5f);
			d = new Vector3(0f, 0.44f, length * 0.5f);
			Vector3 vector = Direction(startDirection);
			Vector3 vector2 = Direction(endDirection);
			Vector3 rhs = Vector3.Cross(vector, vector2);
			float sqrMagnitude = rhs.sqrMagnitude;
			float num = ((sqrMagnitude > 0.0001f) ? (Vector3.Dot(Vector3.Cross(d - a, vector2), rhs) / sqrMagnitude) : (-1f));
			float num2 = ((sqrMagnitude > 0.0001f) ? (Vector3.Dot(Vector3.Cross(vector, d - a), rhs) / sqrMagnitude) : (-1f));
			if (num > 0.05f && num2 > 0.05f && (a + vector * num - (d - vector2 * num2)).sqrMagnitude < 0.001f)
			{
				float num3 = Vector3.Angle(vector, vector2) * (MathF.PI / 180f);
				float num4 = Mathf.Min(1.1f * Mathf.Tan(num3 * 0.5f), num * 0.65f, num2 * 0.65f);
				Vector3 vector3 = a + vector * num;
				entry = vector3 - vector * num4;
				exit = vector3 + vector2 * num4;
				float num5 = num4 * 1.3333334f * Mathf.Tan(num3 * 0.25f) / Mathf.Max(0.001f, Mathf.Tan(num3 * 0.5f));
				b = entry + vector * num5;
				c = exit - vector2 * num5;
			}
			else
			{
				float num6 = Mathf.Min(0.8f, length * 0.2f);
				entry = a + vector * num6;
				exit = d - vector2 * num6;
				float num7 = Vector3.Distance(entry, exit) * 0.4f;
				b = entry + vector * num7;
				c = exit - vector2 * num7;
			}
		}

		private static void ReturnCurve(float length, Vector3 startDirection, Vector3 endDirection, out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 middle, out Vector3 e, out Vector3 f, out Vector3 d)
		{
			a = new Vector3(0f, 0.44f, (0f - length) * 0.5f);
			d = new Vector3(0f, 0.44f, length * 0.5f);
			Vector3 vector = Direction(startDirection);
			Vector3 vector2 = Direction(endDirection);
			float num = ((Mathf.Abs(vector.x) > 0.08f) ? Mathf.Sign(vector.x) : ((Mathf.Abs(vector2.x) > 0.08f) ? (0f - Mathf.Sign(vector2.x)) : 1f));
			float num2 = Mathf.Max(2.1f, length * 0.62f);
			middle = (a + d) * 0.5f + Vector3.right * (num * num2);
			Vector3 forward = Vector3.forward;
			float num3 = Mathf.Max(0.75f, num2 * 0.82f);
			b = a + vector * num3;
			c = middle - forward * num3;
			e = middle + forward * num3;
			f = d - vector2 * num3;
		}

		private static Vector3 Cubic(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
		{
			float num = 1f - t;
			return num * num * num * a + 3f * num * num * t * b + 3f * num * t * t * c + t * t * t * d;
		}

		private static Vector3 CubicTangent(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
		{
			float num = 1f - t;
			return Direction(3f * num * num * (b - a) + 6f * num * t * (c - b) + 3f * t * t * (d - c));
		}

		public static Vector3 Point(float length, Vector3 startDirection, Vector3 endDirection, float t)
		{
			t = Mathf.Clamp01(t);
			if (IsStraight(startDirection, endDirection))
			{
				return Vector3.LerpUnclamped(new Vector3(0f, 0.44f, (0f - length) * 0.5f), new Vector3(0f, 0.44f, length * 0.5f), t);
			}
			if (IsParallelReturn(length, startDirection, endDirection))
			{
				Vector3 vector = new Vector3(0f, 0.44f, (0f - length) * 0.5f);
				Vector3 vector2 = new Vector3(0f, 0.44f, length * 0.5f);
				float num = length * 2f / 3f;
				return Cubic(vector, vector + Direction(startDirection) * num, vector2 - Direction(endDirection) * num, vector2, t);
			}
			if (IsCompactReturn(length, startDirection, endDirection))
			{
				ReturnCurve(length, startDirection, endDirection, out var a, out var b, out var c, out var middle, out var e, out var f, out var d);
				if (!(t <= 0.5f))
				{
					return Cubic(middle, e, f, d, (t - 0.5f) * 2f);
				}
				return Cubic(a, b, c, middle, t * 2f);
			}
			TrimmedBend(length, startDirection, endDirection, out var a2, out var entry, out var b2, out var c2, out var exit, out var d2);
			if (t < 0.16f)
			{
				return Vector3.LerpUnclamped(a2, entry, t / 0.16f);
			}
			if (!(t <= 0.42f))
			{
				return Vector3.LerpUnclamped(exit, d2, (t - 0.42f) / 0.58000004f);
			}
			return Cubic(entry, b2, c2, exit, (t - 0.16f) / 0.26f);
		}

		public static Vector3 Tangent(float length, Vector3 startDirection, Vector3 endDirection, float t)
		{
			t = Mathf.Clamp01(t);
			if (IsStraight(startDirection, endDirection))
			{
				return Vector3.forward;
			}
			if (IsParallelReturn(length, startDirection, endDirection))
			{
				Vector3 vector = new Vector3(0f, 0.44f, (0f - length) * 0.5f);
				Vector3 vector2 = new Vector3(0f, 0.44f, length * 0.5f);
				float num = length * 2f / 3f;
				return CubicTangent(vector, vector + Direction(startDirection) * num, vector2 - Direction(endDirection) * num, vector2, t);
			}
			if (IsCompactReturn(length, startDirection, endDirection))
			{
				ReturnCurve(length, startDirection, endDirection, out var a, out var b, out var c, out var middle, out var e, out var f, out var d);
				if (!(t <= 0.5f))
				{
					return CubicTangent(middle, e, f, d, (t - 0.5f) * 2f);
				}
				return CubicTangent(a, b, c, middle, t * 2f);
			}
			TrimmedBend(length, startDirection, endDirection, out var _, out var entry, out var b2, out var c2, out var exit, out var _);
			if (t < 0.16f)
			{
				return Direction(startDirection);
			}
			if (!(t <= 0.42f))
			{
				return Direction(endDirection);
			}
			return CubicTangent(entry, b2, c2, exit, (t - 0.16f) / 0.26f);
		}

		internal static GameObject Build(Transform parent, float length, Vector3 start, Vector3 end, bool ghost, bool valid, GameObject existing = null)
		{
			GameObject gameObject = ((existing != null) ? existing : new GameObject("Flexible conveyor surface"));
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localScale = new Vector3(1f, 1f, 1f / Mathf.Max(0.01f, parent.localScale.z));
			Vector3[] array = centersBuffer;
			Vector3[] array2 = upsBuffer;
			Vector3[] array3 = rightsBuffer;
			Vector3 fallback = parent.InverseTransformDirection(Vector3.up);
			Vector3 a = SocketUp(parent, length, start, end, 0, fallback, out var offset);
			Vector3 b = SocketUp(parent, length, start, end, 1, fallback, out var offset2);
			for (int i = 0; i < array.Length; i++)
			{
				float num = (float)i / 32f;
				array[i] = Point(length, start, end, num);
				array[i] += offset * (1f - Mathf.SmoothStep(0f, 1f, num / 0.2f)) + offset2 * Mathf.SmoothStep(0f, 1f, (num - 0.8f) / 0.2f);
				Vector3 vector = Tangent(length, start, end, num);
				Vector3 lhs = Vector3.Slerp(a, b, num);
				array3[i] = Vector3.Cross(lhs, vector).normalized;
				if (array3[i].sqrMagnitude < 0.1f)
				{
					array3[i] = Vector3.right;
				}
				array2[i] = Vector3.Cross(vector, array3[i]).normalized;
			}
			Material material = (ghost ? ConveyorBeltVisualFactory.ResolveCornerGhostMaterial(valid) : ConveyorBeltVisualFactory.CornerFrameMaterial);
			Material material2 = (ghost ? material : ConveyorBeltVisualFactory.CornerBeltMaterial);
			Material material3 = (ghost ? material : ConveyorBeltVisualFactory.CornerRailMaterial);
			if (ghost)
			{
				Ribbon(gameObject.transform, "Frame", array, array2, array3, 0f, 0.59f, -0.18f, 0.18f, material);
				MeshRenderer componentInChildren = gameObject.GetComponentInChildren<MeshRenderer>();
				componentInChildren.shadowCastingMode = ShadowCastingMode.Off;
				componentInChildren.receiveShadows = false;
				return gameObject;
			}
			Ribbon(gameObject.transform, "Frame", array, array2, array3, 0f, 0.59f, -0.19f, 0.17f, material);
			Ribbon(gameObject.transform, "Moving belt", array, array2, array3, 0f, 0.52f, -0.05f, 0.05f, material2);
			Ribbon(gameObject.transform, "Left rail", array, array2, array3, -0.55f, 0.04f, -0.01f, 0.0375f, material3);
			Ribbon(gameObject.transform, "Right rail", array, array2, array3, 0.55f, 0.04f, -0.01f, 0.0375f, material3);
			if (!ghost)
			{
				ConveyorContinuousDeck.Create(gameObject.transform, "Flexible driven deck", (Vector3[])array.Clone(), (Vector3[])array2.Clone(), array3, forward: true);
			}
			ElevatedConveyorSupports.Build(gameObject.transform, array, array3, material);
			return gameObject;
		}

		private static Vector3 SocketUp(Transform parent, float length, Vector3 start, Vector3 end, int endpoint, Vector3 fallback, out Vector3 offset)
		{
			offset = Vector3.zero;
			Vector3 vector = parent.position + parent.rotation * Point(length, start, end, endpoint);
			Vector3 lhs = parent.rotation * Tangent(length, start, end, endpoint) * ((endpoint == 0) ? 1 : (-1));
			float num = 0.0036f;
			foreach (HayInventoryWorldItem activeInstance in HayInventoryWorldItem.ActiveInstances)
			{
				if (activeInstance == null || activeInstance.transform == parent || !activeInstance.ToolActive || activeInstance.IsHeld || activeInstance.gameObject.scene != parent.gameObject.scene)
				{
					continue;
				}
				if (!FactoryCatalog.IsMachine(activeInstance.Tool))
				{
					HayTool tool = activeInstance.Tool;
					if (tool != HayTool.ConveyorTJunction && tool != HayTool.Joiner)
					{
						continue;
					}
				}
				for (int i = 0; i < FactoryCatalog.PortCount(activeInstance.Tool); i++)
				{
					HayTool tool = activeInstance.Tool;
					bool flag = tool == HayTool.ConveyorTJunction || tool == HayTool.FilterConveyor || tool == HayTool.Joiner;
					Vector3 rhs = ((activeInstance.Tool == HayTool.Joiner) ? activeInstance.transform.TransformDirection((i == 2) ? Vector3.forward : Vector3.back) : (flag ? activeInstance.transform.TransformDirection(i switch
					{
						1 => Vector3.right, 
						0 => Vector3.left, 
						_ => Vector3.back, 
					}) : (activeInstance.transform.forward * ((i != 0) ? 1 : (-1)))));
					if (!(Vector3.Dot(lhs, rhs) < 0.98f))
					{
						Vector3 vector2 = activeInstance.transform.TransformPoint(activeInstance.FactoryPort(i) + Vector3.up * 0.44f);
						float sqrMagnitude = (vector2 - vector).sqrMagnitude;
						if (!(sqrMagnitude > num) && (flag || !(sqrMagnitude > 0.0004f)))
						{
							num = sqrMagnitude;
							fallback = Quaternion.Inverse(parent.rotation) * activeInstance.transform.up;
							offset = (flag ? (Quaternion.Inverse(parent.rotation) * (vector2 - vector)) : Vector3.zero);
						}
					}
				}
			}
			return fallback;
		}

		private static void Ribbon(Transform root, string name, Vector3[] centers, Vector3[] ups, Vector3[] rights, float offset, float width, float height, float depth, Material material)
		{
			Vector3[] array = vertexBuffer;
			Vector2[] array2 = uvBuffer;
			int[] triangles = triangleBuffer;
			float num = 0f;
			for (int i = 0; i < centers.Length; i++)
			{
				if (i > 0)
				{
					num += Vector3.Distance(centers[i], centers[i - 1]);
				}
				Vector3 vector = centers[i] + rights[i] * offset + ups[i] * height;
				int num2 = i * 4;
				array[num2] = vector - rights[i] * width - ups[i] * depth;
				array[num2 + 1] = vector - rights[i] * width + ups[i] * depth;
				array[num2 + 2] = vector + rights[i] * width + ups[i] * depth;
				array[num2 + 3] = vector + rights[i] * width - ups[i] * depth;
				for (int j = 0; j < 4; j++)
				{
					array2[num2 + j] = new Vector2((j >= 2) ? 1 : 0, num);
					distanceUvBuffer[num2 + j] = new Vector2(1f, num);
				}
			}
			int n = 0;
			for (int k = 0; k < 32; k++)
			{
				int num3 = k * 4;
				int num4 = num3 + 4;
				Quad(num3 + 1, num4 + 1, num3 + 2, num4 + 2);
				Quad(num3, num3 + 3, num4, num4 + 3);
				Quad(num3, num4, num3 + 1, num4 + 1);
				Quad(num3 + 3, num3 + 2, num4 + 3, num4 + 2);
			}
			Quad(0, 1, 3, 2);
			int num5 = 128;
			Quad(num5, num5 + 3, num5 + 1, num5 + 2);
			Transform transform = root.Find(name);
			GameObject obj = ((transform != null) ? transform.gameObject : new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)));
			obj.transform.SetParent(root, worldPositionStays: false);
			MeshFilter component = obj.GetComponent<MeshFilter>();
			Mesh mesh = component.sharedMesh;
			if (mesh == null)
			{
				mesh = new Mesh
				{
					name = name + " curve",
					hideFlags = HideFlags.HideAndDontSave
				};
				mesh.MarkDynamic();
				component.sharedMesh = mesh;
			}
			mesh.vertices = array;
			mesh.uv = array2;
			mesh.uv3 = distanceUvBuffer;
			mesh.triangles = triangles;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			obj.GetComponent<MeshRenderer>().sharedMaterial = material;
			void Quad(int a, int b, int c, int d)
			{
				triangles[n++] = a;
				triangles[n++] = b;
				triangles[n++] = c;
				triangles[n++] = c;
				triangles[n++] = b;
				triangles[n++] = d;
			}
		}
	}
}
