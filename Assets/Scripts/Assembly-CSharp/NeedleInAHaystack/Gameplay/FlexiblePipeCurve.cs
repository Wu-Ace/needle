using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public static class FlexiblePipeCurve
	{
		public const float MinimumLength = 0.3f;

		public const float MaximumLength = 10f;

		public const float MaximumArc = 13f;

		public const float Radius = 0.085f;

		public const float FlangeRadius = 0.16f;

		public const float FlangeThickness = 0.05f;

		internal const string HoseName = "Flexible pipe hose";

		private const int Segments = 28;

		private const int Sides = 12;

		private const int ColliderSpans = 8;

		private const float MinimumBendRadius = 0.2f;

		public static Vector3 Direction(Vector3 value)
		{
			if (!float.IsFinite(value.x) || !float.IsFinite(value.y) || !float.IsFinite(value.z) || !(value.sqrMagnitude > 0.0001f))
			{
				return Vector3.forward;
			}
			return value.normalized;
		}

		private static void Handles(float length, Vector3 start, Vector3 end, out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 d)
		{
			a = Vector3.zero;
			d = new Vector3(0f, 0f, length);
			float num = Mathf.Clamp(length * 0.42f, 0.12f, 2.4f);
			b = a + Direction(start) * num;
			c = d - Direction(end) * num;
		}

		public static Vector3 Point(float length, Vector3 start, Vector3 end, float t)
		{
			Handles(length, start, end, out var a, out var b, out var c, out var d);
			t = Mathf.Clamp01(t);
			float num = 1f - t;
			return num * num * num * a + 3f * num * num * t * b + 3f * num * t * t * c + t * t * t * d;
		}

		public static Vector3 Tangent(float length, Vector3 start, Vector3 end, float t)
		{
			Handles(length, start, end, out var a, out var b, out var c, out var d);
			t = Mathf.Clamp01(t);
			float num = 1f - t;
			Vector3 vector = 3f * num * num * (b - a) + 6f * num * t * (c - b) + 3f * t * t * (d - c);
			if (!(vector.sqrMagnitude > 1E-08f))
			{
				return Direction((t < 0.5f) ? start : end);
			}
			return vector.normalized;
		}

		public static WaterNetwork.Socket[] Sockets(float length, Vector3 start, Vector3 end)
		{
			return new WaterNetwork.Socket[2]
			{
				new WaterNetwork.Socket(Vector3.zero, -Direction(start)),
				new WaterNetwork.Socket(new Vector3(0f, 0f, length), Direction(end))
			};
		}

		public static bool TrySpan(WaterNetwork.Socket first, WaterNetwork.Socket second, out Pose pose, out float length, out Vector3 start, out Vector3 end)
		{
			pose = default;
			start = (end = default);
			Vector3 forward = second.Position - first.Position;
			length = forward.magnitude;
			if (!float.IsFinite(length) || length < 0.3f || length > 10f)
			{
				return false;
			}
			Vector3 upwards = ((Mathf.Abs(forward.y / length) > 0.98f) ? Vector3.forward : Vector3.up);
			pose = new Pose(first.Position, Quaternion.LookRotation(forward, upwards));
			Quaternion quaternion = Quaternion.Inverse(pose.rotation);
			start = quaternion * first.Direction.normalized;
			end = quaternion * -second.Direction.normalized;
			return IsSmooth(length, start, end);
		}

		public static bool IsSmooth(float length, Vector3 start, Vector3 end)
		{
			float num = 0f;
			Vector3 vector = Point(length, start, end, 0f);
			Vector3 vector2 = Tangent(length, start, end, 0f);
			for (int i = 1; i <= 28; i++)
			{
				float t = (float)i / 28f;
				Vector3 vector3 = Point(length, start, end, t);
				Vector3 vector4 = Tangent(length, start, end, t);
				Vector3 lhs = vector3 - vector;
				float num2 = Vector3.Angle(vector2, vector4) * (MathF.PI / 180f);
				if (lhs.sqrMagnitude < 1E-08f || Vector3.Dot(lhs, vector2) <= 0f || (num2 > 0.001f && lhs.magnitude / num2 < 0.2f))
				{
					return false;
				}
				num += lhs.magnitude;
				vector = vector3;
				vector2 = vector4;
			}
			return num <= 13f;
		}

		internal static GameObject Build(Transform parent, float length, Vector3 start, Vector3 end, bool ghost, bool valid, GameObject existing = null)
		{
			GameObject gameObject = ((existing != null) ? existing : new GameObject("Flexible pipe hose"));
			gameObject.name = "Flexible pipe hose";
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = Vector3.zero;
			gameObject.transform.localRotation = Quaternion.identity;
			gameObject.transform.localScale = Vector3.one;
			for (int num = gameObject.transform.childCount - 1; num >= 0; num--)
			{
				Discard(gameObject.transform.GetChild(num).gameObject);
			}
			Material material = (ghost ? ConveyorBeltVisualFactory.ResolveCornerGhostMaterial(valid) : MachineRemakes.SlotMaterial("Working", new Color(0.1f, 0.11f, 0.12f)));
			Material sharedMaterial = (ghost ? material : MachineRemakes.SlotMaterial("Body", new Color(0.71f, 0.32f, 0.06f)));
			GameObject gameObject2 = new GameObject("Hose", typeof(MeshFilter), typeof(MeshRenderer));
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject2.GetComponent<MeshFilter>().sharedMesh = TubeMesh(length, start, end);
			MeshRenderer component = gameObject2.GetComponent<MeshRenderer>();
			component.sharedMaterial = material;
			if (ghost)
			{
				component.shadowCastingMode = ShadowCastingMode.Off;
				component.receiveShadows = false;
			}
			for (int i = 0; i <= 1; i++)
			{
				Vector3 vector = Tangent(length, start, end, i) * ((i == 0) ? 1f : (-1f));
				Vector3 localPosition = Point(length, start, end, i) + vector * 0.025f;
				GameObject gameObject3 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
				gameObject3.name = ((i == 0) ? "First flange" : "Second flange");
				Discard(gameObject3.GetComponent<Collider>());
				gameObject3.transform.SetParent(gameObject.transform, worldPositionStays: false);
				gameObject3.transform.localPosition = localPosition;
				gameObject3.transform.localRotation = Quaternion.FromToRotation(Vector3.up, vector);
				gameObject3.transform.localScale = new Vector3(0.32f, 0.025f, 0.32f);
				MeshRenderer component2 = gameObject3.GetComponent<MeshRenderer>();
				component2.sharedMaterial = sharedMaterial;
				if (ghost)
				{
					component2.shadowCastingMode = ShadowCastingMode.Off;
					component2.receiveShadows = false;
				}
			}
			if (!ghost)
			{
				for (int j = 0; j < 8; j++)
				{
					Vector3 vector2 = Point(length, start, end, (float)j / 8f);
					Vector3 vector3 = Point(length, start, end, (float)(j + 1) / 8f);
					if (!((vector3 - vector2).sqrMagnitude < 1E-06f))
					{
						GameObject gameObject4 = new GameObject("Hose collider " + j);
						gameObject4.transform.SetParent(gameObject.transform, worldPositionStays: false);
						gameObject4.transform.localPosition = (vector2 + vector3) * 0.5f;
						gameObject4.transform.localRotation = Quaternion.LookRotation(vector3 - vector2, Vector3.up);
						CapsuleCollider capsuleCollider = gameObject4.AddComponent<CapsuleCollider>();
						capsuleCollider.direction = 2;
						capsuleCollider.radius = 0.105000004f;
						capsuleCollider.height = Vector3.Distance(vector2, vector3) + capsuleCollider.radius * 2f;
					}
				}
			}
			return gameObject;
		}

		internal static GameObject CreateDemo()
		{
			GameObject gameObject = new GameObject("Flexible pipe visual");
			WaterNetwork.Socket first = new WaterNetwork.Socket(new Vector3(-0.35f, 0.35f, -1.3f), Vector3.forward);
			WaterNetwork.Socket second = new WaterNetwork.Socket(new Vector3(0.35f, 0.35f, 1.3f), Vector3.back);
			if (TrySpan(first, second, out var pose, out var length, out var start, out var end))
			{
				GameObject gameObject2 = new GameObject("Span");
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				gameObject2.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
				Build(gameObject2.transform, length, start, end, ghost: false, valid: true);
			}
			Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				Discard(componentsInChildren[i]);
			}
			return gameObject;
		}

		private static void Discard(UnityEngine.Object target)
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

		private static Mesh TubeMesh(float length, Vector3 start, Vector3 end)
		{
			int num = 29;
			int num2 = 13;
			Vector3[] array = new Vector3[num * num2];
			Vector3[] array2 = new Vector3[num * num2];
			Vector2[] array3 = new Vector2[num * num2];
			int[] array4 = new int[2016];
			Vector3 lhs = Tangent(length, start, end, 0f);
			Vector3 normalized = Vector3.Cross(rhs: (Mathf.Abs(lhs.y) < 0.9f) ? Vector3.up : Vector3.right, lhs: lhs).normalized;
			float num3 = 0f;
			Vector3 a = Point(length, start, end, 0f);
			for (int i = 0; i < num; i++)
			{
				float t = (float)i / 28f;
				Vector3 vector = Point(length, start, end, t);
				Vector3 vector2 = Tangent(length, start, end, t);
				normalized = Vector3.ProjectOnPlane(normalized, vector2).normalized;
				if (normalized.sqrMagnitude < 0.5f)
				{
					normalized = Vector3.Cross(vector2, Vector3.up).normalized;
				}
				Vector3 vector3 = Vector3.Cross(vector2, normalized);
				num3 += Vector3.Distance(a, vector);
				a = vector;
				for (int j = 0; j < num2; j++)
				{
					float f = (float)j / 12f * MathF.PI * 2f;
					Vector3 vector4 = normalized * Mathf.Cos(f) + vector3 * Mathf.Sin(f);
					int num4 = i * num2 + j;
					array[num4] = vector + vector4 * 0.085f;
					array2[num4] = vector4;
					array3[num4] = new Vector2((float)j / 12f, num3);
				}
			}
			int num5 = 0;
			for (int k = 0; k < 28; k++)
			{
				for (int l = 0; l < 12; l++)
				{
					int num6 = k * num2 + l;
					int num7 = num6 + num2;
					array4[num5++] = num6;
					array4[num5++] = num6 + 1;
					array4[num5++] = num7;
					array4[num5++] = num6 + 1;
					array4[num5++] = num7 + 1;
					array4[num5++] = num7;
				}
			}
			Mesh mesh = new Mesh();
			mesh.name = "Flexible pipe hose";
			mesh.vertices = array;
			mesh.normals = array2;
			mesh.uv = array3;
			mesh.triangles = array4;
			mesh.RecalculateBounds();
			return mesh;
		}
	}
}
