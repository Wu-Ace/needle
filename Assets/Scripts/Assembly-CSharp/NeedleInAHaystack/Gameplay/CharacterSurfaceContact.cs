using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class CharacterSurfaceContact
	{
		internal static bool TryResolve(Transform root, Vector3 contact, Vector3 fallbackNormal, out Transform socket, out Vector3 point, out Vector3 normal)
		{
			socket = null;
			point = contact;
			normal = fallbackNormal;
			float num = float.PositiveInfinity;
			Mesh mesh = new Mesh();
			try
			{
				SkinnedMeshRenderer[] componentsInChildren = root.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
				foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
				{
					if (skinnedMeshRenderer.sharedMesh == null || skinnedMeshRenderer.rootBone == null || !skinnedMeshRenderer.rootBone.IsChildOf(root))
					{
						continue;
					}
					skinnedMeshRenderer.BakeMesh(mesh);
					Vector3[] vertices = mesh.vertices;
					int[] triangles = mesh.triangles;
					Matrix4x4 localToWorldMatrix = skinnedMeshRenderer.transform.localToWorldMatrix;
					for (int j = 0; j + 2 < triangles.Length; j += 3)
					{
						Vector3 vector = localToWorldMatrix.MultiplyPoint3x4(vertices[triangles[j]]);
						Vector3 vector2 = localToWorldMatrix.MultiplyPoint3x4(vertices[triangles[j + 1]]);
						Vector3 vector3 = localToWorldMatrix.MultiplyPoint3x4(vertices[triangles[j + 2]]);
						Vector3 vector4 = Vector3.Cross(vector2 - vector, vector3 - vector);
						if (vector4.sqrMagnitude < 1E-12f)
						{
							continue;
						}
						Vector3 vector5 = ClosestTrianglePoint(contact, vector, vector2, vector3);
						float sqrMagnitude = (vector5 - contact).sqrMagnitude;
						if (sqrMagnitude >= num)
						{
							continue;
						}
						num = sqrMagnitude;
						point = vector5;
						normal = vector4.normalized;
						if (Vector3.Dot(normal, contact - vector5) < 0f)
						{
							normal = -normal;
						}
						socket = skinnedMeshRenderer.rootBone;
						float num2 = float.PositiveInfinity;
						Transform[] bones = skinnedMeshRenderer.bones;
						foreach (Transform transform in bones)
						{
							if (!(transform == null) && transform.IsChildOf(root))
							{
								float sqrMagnitude2 = (transform.position - point).sqrMagnitude;
								if (!(sqrMagnitude2 >= num2))
								{
									num2 = sqrMagnitude2;
									socket = transform;
								}
							}
						}
					}
				}
				return socket != null;
			}
			finally
			{
				if (Application.isPlaying)
				{
					Object.Destroy(mesh);
				}
				else
				{
					Object.DestroyImmediate(mesh);
				}
			}
		}

		private static Vector3 ClosestTrianglePoint(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
		{
			Vector3 vector = b - a;
			Vector3 vector2 = c - a;
			Vector3 rhs = p - a;
			float num = Vector3.Dot(vector, rhs);
			float num2 = Vector3.Dot(vector2, rhs);
			if (num <= 0f && num2 <= 0f)
			{
				return a;
			}
			Vector3 rhs2 = p - b;
			float num3 = Vector3.Dot(vector, rhs2);
			float num4 = Vector3.Dot(vector2, rhs2);
			if (num3 >= 0f && num4 <= num3)
			{
				return b;
			}
			float num5 = num * num4 - num3 * num2;
			if (num5 <= 0f && num >= 0f && num3 <= 0f)
			{
				return a + vector * (num / (num - num3));
			}
			Vector3 rhs3 = p - c;
			float num6 = Vector3.Dot(vector, rhs3);
			float num7 = Vector3.Dot(vector2, rhs3);
			if (num7 >= 0f && num6 <= num7)
			{
				return c;
			}
			float num8 = num6 * num2 - num * num7;
			if (num8 <= 0f && num2 >= 0f && num7 <= 0f)
			{
				return a + vector2 * (num2 / (num2 - num7));
			}
			float num9 = num3 * num7 - num6 * num4;
			if (num9 <= 0f && num4 - num3 >= 0f && num6 - num7 >= 0f)
			{
				return b + (c - b) * ((num4 - num3) / (num4 - num3 + (num6 - num7)));
			}
			float num10 = 1f / (num9 + num8 + num5);
			return a + vector * (num8 * num10) + vector2 * (num5 * num10);
		}
	}
}
