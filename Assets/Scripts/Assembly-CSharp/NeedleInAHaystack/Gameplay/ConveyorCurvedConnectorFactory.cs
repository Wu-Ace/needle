using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class ConveyorCurvedConnectorFactory
	{
		private readonly struct Connection
		{
			public readonly HayInventoryWorldItem Neighbor;

			public readonly Vector3 Joint;

			public readonly Vector3 OwnerAway;

			public readonly Vector3 NeighborAway;

			public readonly Vector3 OwnerUp;

			public readonly Vector3 NeighborUp;

			public readonly Vector3 OwnerTangentPoint;

			public readonly Vector3 NeighborTangentPoint;

			public readonly int OwnerEndpointSign;

			public readonly int NeighborEndpointSign;

			public Connection(HayInventoryWorldItem neighbor, Vector3 joint, Vector3 ownerAway, Vector3 neighborAway, Vector3 ownerUp, Vector3 neighborUp, Vector3 ownerTangentPoint, Vector3 neighborTangentPoint, int ownerEndpointSign, int neighborEndpointSign)
			{
				Neighbor = neighbor;
				Joint = joint;
				OwnerAway = ownerAway;
				NeighborAway = neighborAway;
				OwnerUp = ownerUp;
				NeighborUp = neighborUp;
				OwnerTangentPoint = ownerTangentPoint;
				NeighborTangentPoint = neighborTangentPoint;
				OwnerEndpointSign = ownerEndpointSign;
				NeighborEndpointSign = neighborEndpointSign;
			}
		}

		private const float EndpointTolerance = 0.44f;

		private const float CornerAlignmentTolerance = 0.16f;

		private const int CurveSegments = 32;

		private static readonly HashSet<Mesh> GeneratedMeshes = new HashSet<Mesh>();

		internal static Mesh TrackGenerated(Mesh mesh)
		{
			if (mesh != null)
			{
				GeneratedMeshes.Add(mesh);
			}
			return mesh;
		}

		internal static bool IsEndpointOccupied(HayInventoryWorldItem owner, int endpointSign)
		{
			if (owner == null || endpointSign == 0)
			{
				return false;
			}
			endpointSign = ((endpointSign >= 0) ? 1 : (-1));
			Vector3 vector = owner.ConveyorSurface((endpointSign > 0) ? 1f : 0f);
			IReadOnlyList<HayInventoryWorldItem> activeInstances = HayInventoryWorldItem.ActiveInstances;
			for (int i = 0; i < activeInstances.Count; i++)
			{
				HayInventoryWorldItem hayInventoryWorldItem = activeInstances[i];
				if (IsLiveConveyorNeighbor(owner, hayInventoryWorldItem))
				{
					Vector3 vector2 = hayInventoryWorldItem.ConveyorSurface(1f);
					Vector3 vector3 = hayInventoryWorldItem.ConveyorSurface(0f);
					float num = ConveyorBeltVisualFactory.PlacementBoundsSize.x * 0.5f;
					Vector3 vector4 = hayInventoryWorldItem.transform.position + hayInventoryWorldItem.transform.right * num + hayInventoryWorldItem.transform.up * 0.44f;
					Vector3 vector5 = hayInventoryWorldItem.transform.position - hayInventoryWorldItem.transform.right * num + hayInventoryWorldItem.transform.up * 0.44f;
					if ((vector2 - vector).sqrMagnitude <= 0.1936f || (vector3 - vector).sqrMagnitude <= 0.1936f || (!hayInventoryWorldItem.HasFlexibleConveyor && ((vector4 - vector).sqrMagnitude <= 0.1936f || (vector5 - vector).sqrMagnitude <= 0.1936f)))
					{
						return true;
					}
					if (TryDescribeOwnedConnection(owner, hayInventoryWorldItem, out var connection) && connection.OwnerEndpointSign == endpointSign)
					{
						return true;
					}
					if (TryDescribeOwnedConnection(hayInventoryWorldItem, owner, out var connection2) && connection2.NeighborEndpointSign == endpointSign)
					{
						return true;
					}
				}
			}
			return false;
		}

		internal static bool IsSideSocketOccupied(HayInventoryWorldItem owner, int sideSign)
		{
			if (owner == null || sideSign == 0)
			{
				return false;
			}
			sideSign = ((sideSign >= 0) ? 1 : (-1));
			float num = ConveyorBeltVisualFactory.PlacementBoundsSize.x * 0.5f;
			Vector3 vector = owner.transform.position + owner.transform.right * ((float)sideSign * num);
			IReadOnlyList<HayInventoryWorldItem> activeInstances = HayInventoryWorldItem.ActiveInstances;
			for (int i = 0; i < activeInstances.Count; i++)
			{
				HayInventoryWorldItem hayInventoryWorldItem = activeInstances[i];
				if (IsLiveConveyorNeighbor(owner, hayInventoryWorldItem))
				{
					Vector3 vector2 = hayInventoryWorldItem.transform.TransformPoint(Vector3.forward * 2.9f);
					Vector3 vector3 = hayInventoryWorldItem.transform.TransformPoint(Vector3.back * 2.9f);
					if ((vector2 - vector).sqrMagnitude <= 0.1936f || (vector3 - vector).sqrMagnitude <= 0.1936f)
					{
						return true;
					}
				}
			}
			return false;
		}

		private static bool IsLiveConveyorNeighbor(HayInventoryWorldItem owner, HayInventoryWorldItem candidate)
		{
			if (candidate != null && candidate != owner && candidate.isActiveAndEnabled && candidate.Tool == HayTool.Conveyor)
			{
				return candidate.ToolActive;
			}
			return false;
		}

		internal static int CalculateOwnedConnectionSignature(HayInventoryWorldItem owner)
		{
			if (owner == null)
			{
				return 0;
			}
			int num = 17;
			int num2 = 0;
			IReadOnlyList<HayInventoryWorldItem> activeInstances = HayInventoryWorldItem.ActiveInstances;
			for (int i = 0; i < activeInstances.Count; i++)
			{
				HayInventoryWorldItem hayInventoryWorldItem = activeInstances[i];
				if (TryDescribeOwnedConnection(owner, hayInventoryWorldItem, out var connection))
				{
					num = num * 31 + hayInventoryWorldItem.GetInstanceID();
					num = num * 31 + connection.OwnerEndpointSign;
					num = num * 31 + connection.NeighborEndpointSign;
					num2++;
				}
			}
			return num * 31 + num2;
		}

		internal static void BuildOwnedConnections(HayInventoryWorldItem owner, string rootName)
		{
			if (owner == null || string.IsNullOrEmpty(rootName))
			{
				return;
			}
			Transform transform = null;
			int num = 0;
			IReadOnlyList<HayInventoryWorldItem> activeInstances = HayInventoryWorldItem.ActiveInstances;
			for (int i = 0; i < activeInstances.Count; i++)
			{
				if (TryDescribeOwnedConnection(owner, activeInstances[i], out var connection))
				{
					if (transform == null)
					{
						transform = new GameObject(rootName).transform;
						transform.SetParent(owner.transform, worldPositionStays: false);
					}
					BuildConnection(transform, in connection, ++num);
				}
			}
		}

		internal static GameObject BuildPreviewConnection(Transform previewParent, HayInventoryWorldItem neighbor, bool valid)
		{
			if (previewParent == null || neighbor == null || neighbor.Tool != HayTool.Conveyor || !neighbor.ToolActive)
			{
				return null;
			}
			Pose pose = new Pose(neighbor.transform.position, neighbor.transform.rotation);
			Pose pose2 = new Pose(previewParent.position, previewParent.rotation);
			float num = float.PositiveInfinity;
			Connection connection = default;
			bool flag = false;
			for (int i = -1; i <= 1; i += 2)
			{
				Vector3 vector = pose.position + pose.rotation * Vector3.forward * ((float)i * 2.9f);
				Vector3 vector2 = pose.position - vector;
				if (vector2.sqrMagnitude < 0.01f)
				{
					continue;
				}
				vector2.Normalize();
				for (int j = -1; j <= 1; j += 2)
				{
					Vector3 vector3 = pose2.position + pose2.rotation * Vector3.forward * ((float)j * 2.9f);
					Vector3 vector4 = pose2.position - vector3;
					if (vector4.sqrMagnitude < 0.01f)
					{
						continue;
					}
					vector4.Normalize();
					Vector3 vector5 = Vector3.ProjectOnPlane(vector2, Vector3.up);
					Vector3 to = Vector3.ProjectOnPlane(vector4, Vector3.up);
					if (vector5.sqrMagnitude < 0.1f || to.sqrMagnitude < 0.1f)
					{
						continue;
					}
					float num2 = Vector3.Angle(vector5, to);
					if (!(num2 < 62f) && !(num2 > 172f))
					{
						float num3 = 0.68f;
						Vector3 vector6 = vector - vector2 * num3;
						Vector3 vector7 = vector3 - vector4 * num3;
						float sqrMagnitude = (vector6 - vector7).sqrMagnitude;
						if (!(sqrMagnitude > 0.0256f) && !(sqrMagnitude >= num))
						{
							num = sqrMagnitude;
							flag = true;
							connection = new Connection(neighbor, (vector6 + vector7) * 0.5f, vector2, vector4, pose.rotation * Vector3.up, pose2.rotation * Vector3.up, vector, vector3, i, j);
						}
					}
				}
			}
			if (!flag)
			{
				return null;
			}
			GameObject gameObject = new GameObject("Dynamic Curved Corner Preview");
			gameObject.transform.SetParent(previewParent, worldPositionStays: false);
			BuildConnection(gameObject.transform, in connection, 1, ghost: true, valid);
			return gameObject;
		}

		internal static void DestroyGeneratedRoot(GameObject root)
		{
			if (root == null)
			{
				return;
			}
			MeshFilter[] componentsInChildren = root.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				Mesh sharedMesh = componentsInChildren[i].sharedMesh;
				if (sharedMesh != null && GeneratedMeshes.Remove(sharedMesh))
				{
					if (Application.isPlaying)
					{
						Object.Destroy(sharedMesh);
					}
					else
					{
						Object.DestroyImmediate(sharedMesh);
					}
				}
			}
			if (Application.isPlaying)
			{
				Object.Destroy(root);
			}
			else
			{
				Object.DestroyImmediate(root);
			}
		}

		private static bool TryDescribeOwnedConnection(HayInventoryWorldItem owner, HayInventoryWorldItem candidate, out Connection connection)
		{
			connection = default;
			if (owner == null || candidate == null || candidate == owner || owner.HasFlexibleConveyor || candidate.HasFlexibleConveyor || !candidate.isActiveAndEnabled || candidate.Tool != HayTool.Conveyor || !candidate.ToolActive || !OwnsPair(owner, candidate))
			{
				return false;
			}
			float num = float.PositiveInfinity;
			Vector3 joint = default;
			Vector3 ownerAway = default;
			Vector3 neighborAway = default;
			Vector3 ownerTangentPoint = default;
			Vector3 neighborTangentPoint = default;
			int num2 = 0;
			int neighborEndpointSign = 0;
			for (int i = -1; i <= 1; i += 2)
			{
				Vector3 vector = owner.transform.TransformPoint(Vector3.forward * ((float)i * 2.9f));
				for (int j = -1; j <= 1; j += 2)
				{
					Vector3 vector2 = candidate.transform.TransformPoint(Vector3.forward * ((float)j * 2.9f));
					Vector3 vector3 = owner.transform.position - vector;
					Vector3 vector4 = candidate.transform.position - vector2;
					if (vector3.sqrMagnitude < 0.01f || vector4.sqrMagnitude < 0.01f)
					{
						continue;
					}
					vector3.Normalize();
					vector4.Normalize();
					Vector3 normalized = Vector3.ProjectOnPlane(vector3, Vector3.up).normalized;
					Vector3 normalized2 = Vector3.ProjectOnPlane(vector4, Vector3.up).normalized;
					if (normalized.sqrMagnitude < 0.1f || normalized2.sqrMagnitude < 0.1f)
					{
						continue;
					}
					float num3 = Vector3.Angle(normalized, normalized2);
					if (num3 > 172f || num3 < 62f)
					{
						continue;
					}
					float num4 = 0.68f;
					Vector3 vector5 = vector - vector3 * num4;
					Vector3 vector6 = vector2 - vector4 * num4;
					float sqrMagnitude = (vector5 - vector6).sqrMagnitude;
					float sqrMagnitude2 = (vector - vector2).sqrMagnitude;
					bool flag = sqrMagnitude <= 0.0256f;
					bool flag2 = sqrMagnitude2 <= 0.1936f;
					if (flag || flag2)
					{
						float num5 = (flag ? sqrMagnitude : (1f + sqrMagnitude2));
						if (!(num5 >= num))
						{
							num = num5;
							Vector3 vector7 = (flag ? ((vector5 + vector6) * 0.5f) : ((vector + vector2) * 0.5f));
							joint = vector7;
							ownerAway = vector3;
							neighborAway = vector4;
							ownerTangentPoint = (flag ? vector : (vector7 + vector3 * num4));
							neighborTangentPoint = (flag ? vector2 : (vector7 + vector4 * num4));
							num2 = i;
							neighborEndpointSign = j;
						}
					}
				}
			}
			if (num2 == 0)
			{
				return false;
			}
			connection = new Connection(candidate, joint, ownerAway, neighborAway, owner.transform.up.normalized, candidate.transform.up.normalized, ownerTangentPoint, neighborTangentPoint, num2, neighborEndpointSign);
			return true;
		}

		private static bool OwnsPair(HayInventoryWorldItem owner, HayInventoryWorldItem candidate)
		{
			uint dropId = owner.DropId;
			uint dropId2 = candidate.DropId;
			if (dropId != 0 && dropId2 != 0 && dropId != dropId2)
			{
				return dropId < dropId2;
			}
			return owner.GetInstanceID() < candidate.GetInstanceID();
		}

		private static void BuildConnection(Transform parent, in Connection connection, int ordinal, bool ghost = false, bool valid = true)
		{
			Transform transform = new GameObject($"Curved Corner {ordinal:00}").transform;
			transform.SetParent(parent, worldPositionStays: false);
			transform.SetPositionAndRotation(connection.Joint, Quaternion.identity);
			Vector3 p = transform.InverseTransformPoint(connection.OwnerTangentPoint);
			Vector3 p2 = transform.InverseTransformPoint(connection.NeighborTangentPoint);
			Vector3 normalized = transform.InverseTransformDirection(connection.OwnerUp).normalized;
			Vector3 normalized2 = transform.InverseTransformDirection(connection.NeighborUp).normalized;
			Material material = (ghost ? ConveyorBeltVisualFactory.ResolveCornerGhostMaterial(valid) : ConveyorBeltVisualFactory.CornerFrameMaterial);
			Material material2 = (ghost ? ConveyorBeltVisualFactory.ResolveCornerGhostMaterial(valid) : ConveyorBeltVisualFactory.CornerBeltMaterial);
			Material material3 = (ghost ? ConveyorBeltVisualFactory.ResolveCornerGhostMaterial(valid) : ConveyorBeltVisualFactory.CornerRailMaterial);
			BuildRibbonVolume(transform, "Curved Frame Body", p, p2, normalized, normalized2, 0f, 0.59f, 0.25f, 0.17f, material, ghost);
			BuildRibbonVolume(transform, "Curved Moving Belt", p, p2, normalized, normalized2, 0f, 0.52f, 0.39f, 0.05f, material2, ghost);
			BuildRibbonVolume(transform, "Curved Left Rail", p, p2, normalized, normalized2, -0.55f, 0.04f, 0.43f, 0.0375f, material3, ghost);
			BuildRibbonVolume(transform, "Curved Right Rail", p, p2, normalized, normalized2, 0.55f, 0.04f, 0.43f, 0.0375f, material3, ghost);
			bool flowFromOwnerToNeighbor = (connection.OwnerEndpointSign > 0 && connection.NeighborEndpointSign < 0) || (connection.OwnerEndpointSign == connection.NeighborEndpointSign && connection.OwnerEndpointSign > 0);
			if (!ghost)
			{
				BuildCurveColliders(transform, p, p2, normalized, normalized2, flowFromOwnerToNeighbor);
			}
		}

		private static void BuildRibbonVolume(Transform parent, string name, Vector3 p0, Vector3 p2, Vector3 up0, Vector3 up2, float lateralCenter, float halfWidth, float centerHeight, float halfHeight, Material material, bool ghost)
		{
			int num = 33;
			Vector3[] array = new Vector3[num * 4];
			Vector2[] array2 = new Vector2[array.Length];
			int[] triangles = new int[780];
			Vector2[] array3 = new Vector2[array.Length];
			float num2 = 0f;
			Vector3 a = p0;
			for (int i = 0; i < num; i++)
			{
				float num3 = (float)i / 32f;
				Vector3 vector = EvaluateCurve(p0, p2, num3);
				if (i > 0)
				{
					num2 += Vector3.Distance(a, vector);
				}
				a = vector;
				Vector3 rhs = EvaluateCurveTangent(p0, p2, num3);
				Vector3 normalized = Vector3.Slerp(up0, up2, num3).normalized;
				Vector3 normalized2 = Vector3.Cross(normalized, rhs).normalized;
				vector += normalized * centerHeight + normalized2 * lateralCenter;
				int num4 = i * 4;
				array[num4] = vector - normalized2 * halfWidth - normalized * halfHeight;
				array[num4 + 1] = vector - normalized2 * halfWidth + normalized * halfHeight;
				array[num4 + 2] = vector + normalized2 * halfWidth + normalized * halfHeight;
				array[num4 + 3] = vector + normalized2 * halfWidth - normalized * halfHeight;
				array2[num4] = new Vector2(0f, num3);
				array2[num4 + 1] = new Vector2(0f, num3);
				array2[num4 + 2] = new Vector2(1f, num3);
				array2[num4 + 3] = new Vector2(1f, num3);
				for (int j = 0; j < 4; j++)
				{
					array3[num4 + j] = new Vector2(1f, num2);
				}
			}
			int index = 0;
			for (int k = 0; k < 32; k++)
			{
				int num5 = k * 4;
				int num6 = num5 + 4;
				AddQuad(triangles, ref index, num5 + 1, num6 + 1, num5 + 2, num6 + 2);
				AddQuad(triangles, ref index, num5, num5 + 3, num6, num6 + 3);
				AddQuad(triangles, ref index, num5, num6, num5 + 1, num6 + 1);
				AddQuad(triangles, ref index, num5 + 3, num5 + 2, num6 + 3, num6 + 2);
			}
			AddQuad(triangles, ref index, 0, 1, 3, 2);
			int num7 = 128;
			AddQuad(triangles, ref index, num7, num7 + 3, num7 + 1, num7 + 2);
			Mesh mesh = new Mesh
			{
				name = name + " Mesh",
				hideFlags = HideFlags.HideAndDontSave,
				vertices = array,
				uv = array2,
				uv3 = array3,
				triangles = triangles
			};
			TrackGenerated(mesh);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			GameObject gameObject = new GameObject(name);
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = material;
			meshRenderer.shadowCastingMode = ((!ghost) ? ShadowCastingMode.On : ShadowCastingMode.Off);
			meshRenderer.receiveShadows = !ghost;
		}

		private static void AddQuad(int[] triangles, ref int index, int a, int b, int c, int d)
		{
			triangles[index++] = a;
			triangles[index++] = b;
			triangles[index++] = c;
			triangles[index++] = c;
			triangles[index++] = b;
			triangles[index++] = d;
		}

		private static void BuildStrip(Transform parent, string name, Vector3 p0, Vector3 p2, Vector3 up0, Vector3 up2, float lateralCenter, float halfWidth, float height, Material material)
		{
			int num = 33;
			Vector3[] array = new Vector3[num * 2];
			Vector3[] array2 = new Vector3[array.Length];
			Vector2[] array3 = new Vector2[array.Length];
			int[] array4 = new int[384];
			for (int i = 0; i < num; i++)
			{
				float num2 = (float)i / 32f;
				Vector3 vector = EvaluateCurve(p0, p2, num2);
				Vector3 rhs = EvaluateCurveTangent(p0, p2, num2);
				Vector3 normalized = Vector3.Slerp(up0, up2, num2).normalized;
				Vector3 normalized2 = Vector3.Cross(normalized, rhs).normalized;
				vector += normalized * height + normalized2 * lateralCenter;
				int num3 = i * 2;
				array[num3] = vector - normalized2 * halfWidth;
				array[num3 + 1] = vector + normalized2 * halfWidth;
				array2[num3] = (array2[num3 + 1] = normalized);
				array3[num3] = new Vector2(0f, num2);
				array3[num3 + 1] = new Vector2(1f, num2);
			}
			for (int j = 0; j < 32; j++)
			{
				int num4 = j * 2;
				int num5 = num4 + 1;
				int num6 = num4 + 2;
				int num7 = num4 + 3;
				int num8 = j * 12;
				array4[num8] = num4;
				array4[num8 + 1] = num6;
				array4[num8 + 2] = num5;
				array4[num8 + 3] = num5;
				array4[num8 + 4] = num6;
				array4[num8 + 5] = num7;
				array4[num8 + 6] = num5;
				array4[num8 + 7] = num6;
				array4[num8 + 8] = num4;
				array4[num8 + 9] = num7;
				array4[num8 + 10] = num6;
				array4[num8 + 11] = num5;
			}
			Mesh mesh = new Mesh
			{
				name = name + " Mesh",
				hideFlags = HideFlags.HideAndDontSave,
				vertices = array,
				normals = array2,
				uv = array3,
				triangles = array4
			};
			TrackGenerated(mesh);
			mesh.RecalculateBounds();
			GameObject gameObject = new GameObject(name);
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = material;
			meshRenderer.shadowCastingMode = ShadowCastingMode.On;
			meshRenderer.receiveShadows = true;
		}

		private static void BuildCurveColliders(Transform parent, Vector3 p0, Vector3 p2, Vector3 up0, Vector3 up2, bool flowFromOwnerToNeighbor)
		{
			Vector3[] array = new Vector3[33];
			Vector3[] array2 = new Vector3[array.Length];
			Vector3[] array3 = new Vector3[array.Length];
			for (int i = 0; i < array.Length; i++)
			{
				float t = (float)i / 32f;
				Vector3 rhs = EvaluateCurveTangent(p0, p2, t);
				array2[i] = Vector3.Slerp(up0, up2, t).normalized;
				array3[i] = Vector3.Cross(array2[i], rhs).normalized;
				array[i] = EvaluateCurve(p0, p2, t) + array2[i] * 0.44f;
			}
			ConveyorContinuousDeck.Create(parent, "Continuous Curved Deck", array, array2, array3, flowFromOwnerToNeighbor);
		}

		private static Vector3 EvaluateCurve(Vector3 p0, Vector3 p2, float t)
		{
			float num = 1f - t;
			return num * num * p0 + t * t * p2;
		}

		private static Vector3 EvaluateCurveTangent(Vector3 p0, Vector3 p2, float t)
		{
			Vector3 vector = -2f * (1f - t) * p0 + 2f * t * p2;
			if (!(vector.sqrMagnitude > 0.0001f))
			{
				return Vector3.forward;
			}
			return vector.normalized;
		}
	}
}
