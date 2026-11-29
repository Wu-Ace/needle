using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class ConveyorContinuousDeck
	{
		internal const float JoinInset = 0.24f;

		internal const int Samples = 33;

		private const float EndpointUnderlap = 0.002f;

		private static PhysicsMaterial deckMaterial;

		private static readonly int[] EndSigns = new int[2] { -1, 1 };

		internal static PhysicsMaterial DeckMaterial
		{
			get
			{
				if (!(deckMaterial != null))
				{
					PhysicsMaterial result = new PhysicsMaterial("Conveyor driven surface")
					{
						staticFriction = 0f,
						dynamicFriction = 0f,
						bounciness = 0f,
						frictionCombine = PhysicsMaterialCombine.Minimum,
						bounceCombine = PhysicsMaterialCombine.Minimum,
						hideFlags = HideFlags.HideAndDontSave
					};
					deckMaterial = result;
					return result;
				}
				return deckMaterial;
			}
		}

		internal static bool TryStraightNeighbor(HayInventoryWorldItem owner, int sign, out HayInventoryWorldItem neighbor, out int neighborSign)
		{
			neighbor = null;
			neighborSign = 0;
			Vector3 vector = owner.ConveyorSurface((sign > 0) ? 1f : 0f);
			Vector3 vector2 = owner.ConveyorTangent((sign > 0) ? 1f : 0f) * sign;
			float num = 0.0256f;
			foreach (HayInventoryWorldItem activeInstance in HayInventoryWorldItem.ActiveInstances)
			{
				if (activeInstance == null || activeInstance == owner || !activeInstance.isActiveAndEnabled || activeInstance.Tool != HayTool.Conveyor || !activeInstance.ToolActive)
				{
					continue;
				}
				int[] endSigns = EndSigns;
				foreach (int num2 in endSigns)
				{
					Vector3 vector3 = activeInstance.ConveyorTangent((num2 > 0) ? 1f : 0f) * num2;
					if (!(Vector3.Dot(Vector3.ProjectOnPlane(vector2, Vector3.up).normalized, Vector3.ProjectOnPlane(vector3, Vector3.up).normalized) > -0.985f))
					{
						Vector3 vector4 = activeInstance.ConveyorSurface((num2 > 0) ? 1f : 0f);
						float sqrMagnitude = (vector - vector4).sqrMagnitude;
						if (!(sqrMagnitude > num))
						{
							num = sqrMagnitude;
							neighbor = activeInstance;
							neighborSign = num2;
						}
					}
				}
			}
			return neighbor != null;
		}

		private static bool TrySocketNeighbor(HayInventoryWorldItem owner, int sign, out HayInventoryWorldItem neighbor, out Vector3 surface, out Vector3 tangent, out Vector3 up)
		{
			neighbor = null;
			surface = (tangent = Vector3.zero);
			up = Vector3.up;
			Vector3 vector = owner.transform.TransformPoint(Vector3.forward * ((float)sign * 2.9f));
			Vector3 normalized = Vector3.ProjectOnPlane(owner.transform.forward * sign, Vector3.up).normalized;
			float num = 0.0256f;
			foreach (HayInventoryWorldItem activeInstance in HayInventoryWorldItem.ActiveInstances)
			{
				if (activeInstance == null || activeInstance == owner || !activeInstance.isActiveAndEnabled || !activeInstance.ToolActive)
				{
					continue;
				}
				if (activeInstance.Tool == HayTool.Conveyor)
				{
					int[] endSigns = EndSigns;
					foreach (int num2 in endSigns)
					{
						Vector3 vector2 = activeInstance.transform.TransformPoint(Vector3.right * ((float)num2 * ConveyorBeltVisualFactory.PlacementBoundsSize.x * 0.5f));
						Vector3 vector3 = -activeInstance.transform.right * num2;
						float sqrMagnitude = (vector - vector2).sqrMagnitude;
						if (!(sqrMagnitude > num) && !(Vector3.Dot(normalized, Vector3.ProjectOnPlane(vector3, Vector3.up).normalized) < 0.985f))
						{
							num = sqrMagnitude;
							neighbor = activeInstance;
							up = activeInstance.transform.up;
							tangent = vector3;
							surface = activeInstance.transform.TransformPoint(new Vector3((float)num2 * (ConveyorBeltVisualFactory.ColliderSize.x * 0.5f - 0.01f), 0.44f, 0f));
						}
					}
					continue;
				}
				HayTool tool = activeInstance.Tool;
				if (tool == HayTool.ConveyorTJunction || tool == HayTool.FilterConveyor || tool == HayTool.Joiner)
				{
					for (int j = 0; j < FactoryCatalog.PortCount(activeInstance.Tool); j++)
					{
						Vector3 vector4 = activeInstance.transform.TransformPoint(FactoryCatalog.Port(activeInstance.Tool, j));
						Vector3 vector5 = activeInstance.transform.TransformDirection((activeInstance.Tool != HayTool.Joiner) ? (j switch
						{
							1 => Vector3.left, 
							0 => Vector3.right, 
							_ => Vector3.forward, 
						}) : ((j == 2) ? Vector3.back : Vector3.forward));
						float sqrMagnitude2 = (vector - vector4).sqrMagnitude;
						if (!(sqrMagnitude2 > num) && !(Vector3.Dot(normalized, Vector3.ProjectOnPlane(vector5, Vector3.up).normalized) < 0.985f))
						{
							num = sqrMagnitude2;
							neighbor = activeInstance;
							up = activeInstance.transform.up;
							tangent = vector5;
							surface = vector4 + up * 0.44f + tangent * 0.03f;
						}
					}
					continue;
				}
				tool = activeInstance.Tool;
				Vector3 position;
				Vector3 outward;
				Vector3 up2;
				if (tool == HayTool.BalePress || tool == HayTool.HayPackager || tool == HayTool.Sorter || tool == HayTool.Hopper)
				{
					for (int k = 0; k < FactoryCatalog.PortCount(activeInstance.Tool); k++)
					{
						Vector3 vector6 = activeInstance.transform.TransformPoint(FactoryCatalog.Port(activeInstance.Tool, k));
						Vector3 vector7 = activeInstance.transform.forward * ((k == 0) ? 1f : (-1f));
						float sqrMagnitude3 = (vector - vector6).sqrMagnitude;
						if (!(sqrMagnitude3 > num) && !(Vector3.Dot(normalized, Vector3.ProjectOnPlane(vector7, Vector3.up).normalized) < 0.985f))
						{
							num = sqrMagnitude3;
							neighbor = activeInstance;
							up = activeInstance.transform.up;
							tangent = vector7;
							surface = vector6 + up * 0.44f + vector7 * 0.06f;
						}
					}
				}
				else if (activeInstance.Tool == HayTool.Shredder && ShredderPlacementVisualFactory.TryGetConveyorIntakeSocket(activeInstance.transform, out position, out outward, out up2))
				{
					float sqrMagnitude4 = (vector - position).sqrMagnitude;
					if (!(sqrMagnitude4 > num) && !(Vector3.Dot(normalized, Vector3.ProjectOnPlane(-outward, Vector3.up).normalized) < 0.985f))
					{
						num = sqrMagnitude4;
						neighbor = activeInstance;
						up = up2;
						tangent = -outward;
						surface = position + up * 0.44f + tangent * 0.01f;
					}
				}
			}
			return neighbor != null;
		}

		internal static int Signature(HayInventoryWorldItem owner)
		{
			int num = owner.transform.position.GetHashCode() * 31 + owner.transform.rotation.GetHashCode();
			int[] endSigns = EndSigns;
			foreach (int sign in endSigns)
			{
				Vector3 surface;
				Vector3 tangent;
				Vector3 up;
				if (TryStraightNeighbor(owner, sign, out var neighbor, out var neighborSign))
				{
					num = num * 31 + neighbor.GetInstanceID();
					num = num * 31 + neighborSign;
					num = num * 31 + neighbor.transform.position.GetHashCode();
					num = num * 31 + neighbor.transform.rotation.GetHashCode();
					num = num * 31 + neighbor.ConveyorLength.GetHashCode();
					num = num * 31 + neighbor.ConveyorStartTangent.GetHashCode();
					num = num * 31 + neighbor.ConveyorEndTangent.GetHashCode();
				}
				else if (TrySocketNeighbor(owner, sign, out neighbor, out surface, out tangent, out up))
				{
					num = num * 31 + neighbor.GetInstanceID();
					num = num * 31 + surface.GetHashCode();
					num = num * 31 + tangent.GetHashCode();
					num = num * 31 + up.GetHashCode();
				}
			}
			return num;
		}

		internal static void BuildJoinedEnds(HayInventoryWorldItem owner, Transform root)
		{
			bool flag = TryStraightNeighbor(owner, -1, out var neighbor, out var neighborSign) || TrySocketNeighbor(owner, -1, out neighbor, out var surface, out var tangent, out var up);
			bool flag2 = TryStraightNeighbor(owner, 1, out neighbor, out neighborSign) || TrySocketNeighbor(owner, 1, out neighbor, out up, out tangent, out surface);
			BoxCollider component = owner.GetComponent<BoxCollider>();
			if (component != null)
			{
				float num = -2.9f + (flag ? 0.24f : 0f);
				float num2 = 2.9f - (flag2 ? 0.24f : 0f);
				component.center = new Vector3(0f, ConveyorBeltVisualFactory.ColliderCenter.y, (num + num2) * 0.5f);
				component.size = new Vector3(ConveyorBeltVisualFactory.ColliderSize.x, ConveyorBeltVisualFactory.ColliderSize.y, num2 - num);
				component.enabled = false;
				CreateOpenEnded(root, "Continuous Main Deck", new Vector3[2]
				{
					new Vector3(0f, 0.44f, num),
					new Vector3(0f, 0.44f, num2)
				}, new Vector3[2]
				{
					Vector3.up,
					Vector3.up
				}, new Vector3[2]
				{
					Vector3.right,
					Vector3.right
				}, forward: true, !flag, !flag2);
			}
			int[] endSigns = EndSigns;
			foreach (int num3 in endSigns)
			{
				Vector3 tangent2;
				Vector3 up2;
				Vector3 surface2;
				string name;
				if (TryStraightNeighbor(owner, num3, out var neighbor2, out var neighborSign2))
				{
					if (!neighbor2.HasFlexibleConveyor && !Owns(owner, neighbor2))
					{
						continue;
					}
					float num4 = (neighbor2.HasFlexibleConveyor ? 0.002f : 0.242f);
					float t = ((neighborSign2 > 0) ? (1f - num4 / neighbor2.ConveyorLength) : (num4 / neighbor2.ConveyorLength));
					tangent2 = -neighbor2.ConveyorTangent(t) * neighborSign2;
					up2 = Quaternion.LookRotation(tangent2, Vector3.up) * Vector3.up;
					surface2 = neighbor2.ConveyorSurface(t);
					name = "Continuous Straight Joint";
				}
				else
				{
					if (!TrySocketNeighbor(owner, num3, out neighbor2, out surface2, out tangent2, out up2))
					{
						continue;
					}
					name = ((neighbor2.Tool == HayTool.Shredder) ? "Continuous Intake Joint" : "Continuous Side Joint");
				}
				Vector3 up3 = owner.transform.up;
				Vector3 vector = owner.transform.TransformPoint(Vector3.forward * ((float)num3 * 2.658f)) + up3 * 0.44f;
				Vector3 vector2 = owner.transform.forward * num3;
				float num5 = Vector3.Distance(vector, surface2);
				Vector3 vector3 = vector2 * num5;
				Vector3 vector4 = tangent2 * num5;
				Vector3[] array = new Vector3[33];
				Vector3[] array2 = new Vector3[33];
				Vector3[] array3 = new Vector3[33];
				for (int i = 0; i < 33; i++)
				{
					float num6 = (float)i / 32f;
					float num7 = num6 * num6;
					float num8 = num7 * num6;
					Vector3 position = (2f * num8 - 3f * num7 + 1f) * vector + (num8 - 2f * num7 + num6) * vector3 + (-2f * num8 + 3f * num7) * surface2 + (num8 - num7) * vector4;
					Vector3 normalized = ((6f * num7 - 6f * num6) * vector + (3f * num7 - 4f * num6 + 1f) * vector3 + (-6f * num7 + 6f * num6) * surface2 + (3f * num7 - 2f * num6) * vector4).normalized;
					Vector3 normalized2 = Vector3.Slerp(up3, up2, num6).normalized;
					array[i] = root.InverseTransformPoint(position);
					array2[i] = root.InverseTransformDirection(normalized2);
					array3[i] = root.InverseTransformDirection(Vector3.Cross(normalized2, normalized).normalized);
				}
				CreateOpenEnded(root, name, array, array2, array3, num3 > 0, capStart: false, capEnd: false);
			}
		}

		private static bool Owns(HayInventoryWorldItem a, HayInventoryWorldItem b)
		{
			if (a.DropId == 0 || b.DropId == 0 || a.DropId == b.DropId)
			{
				return a.GetInstanceID() < b.GetInstanceID();
			}
			return a.DropId < b.DropId;
		}

		internal static GameObject Create(Transform parent, string name, Vector3[] centers, Vector3[] ups, Vector3[] rights, bool forward)
		{
			return CreateOpenEnded(parent, name, centers, ups, rights, forward, capStart: false, capEnd: false);
		}

		internal static void CreateTJunction(Transform parent)
		{
			float[] array = new float[4] { -2.02f, -0.48f, 0.48f, 2.02f };
			float[] array2 = new float[3] { -2.02f, -0.48f, 0.48f };
			Vector3[] array3 = new Vector3[24];
			for (int i = 0; i < 3; i++)
			{
				for (int j = 0; j < 4; j++)
				{
					int num = i * 4 + j;
					array3[num] = new Vector3(array[j], 0.44f, array2[i]);
					array3[num + 12] = array3[num] - Vector3.up * 0.1f;
				}
			}
			List<int> indices = new List<int>();
			Deck(1, 5, 2, 6);
			Deck(4, 8, 5, 9);
			Deck(5, 9, 6, 10);
			Deck(6, 10, 7, 11);
			(int, int)[] array4 = new (int, int)[5]
			{
				(1, 5),
				(5, 4),
				(8, 11),
				(7, 6),
				(6, 2)
			};
			for (int k = 0; k < array4.Length; k++)
			{
				(int, int) tuple = array4[k];
				Quad(tuple.Item1, tuple.Item1 + 12, tuple.Item2, tuple.Item2 + 12);
			}
			Mesh mesh = new Mesh
			{
				name = "Continuous T deck",
				hideFlags = HideFlags.HideAndDontSave,
				vertices = array3,
				triangles = indices.ToArray()
			};
			ConveyorCurvedConnectorFactory.TrackGenerated(mesh);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			GameObject gameObject = new GameObject("Continuous T Driven Deck");
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshCollider meshCollider = gameObject.AddComponent<MeshCollider>();
			meshCollider.sharedMesh = mesh;
			meshCollider.sharedMaterial = DeckMaterial;
			void Deck(int a, int b, int c, int d)
			{
				Quad(a, b, c, d);
				Quad(a + 12, c + 12, b + 12, d + 12);
			}
			void Quad(int a, int b, int c, int d)
			{
				indices.Add(a);
				indices.Add(b);
				indices.Add(c);
				indices.Add(c);
				indices.Add(b);
				indices.Add(d);
			}
		}

		internal static void ReplaceMachineDeck(BoxCollider deck)
		{
			if (!(deck == null) && !(deck.transform.Find("Continuous machine deck") != null))
			{
				Vector3 vector = deck.center + Vector3.up * (deck.size.y * 0.5f);
				float num = Mathf.Min(0.06f / Mathf.Max(0.001f, Mathf.Abs(deck.transform.lossyScale.z)), deck.size.z * 0.1f);
				float num2 = 0.015f / Mathf.Max(0.001f, Mathf.Abs(deck.transform.lossyScale.y));
				Vector3 vector2 = vector - Vector3.forward * (deck.size.z * 0.5f);
				Vector3 vector3 = vector + Vector3.forward * (deck.size.z * 0.5f);
				CreateOpenEnded(deck.transform, "Continuous machine deck", new Vector3[4]
				{
					vector2 - Vector3.up * num2,
					vector2 + Vector3.forward * num,
					vector3 - Vector3.forward * num,
					vector3 - Vector3.up * num2
				}, new Vector3[4]
				{
					Vector3.up,
					Vector3.up,
					Vector3.up,
					Vector3.up
				}, new Vector3[4]
				{
					Vector3.right,
					Vector3.right,
					Vector3.right,
					Vector3.right
				}, forward: true, capStart: false, capEnd: false, deck.size.x * 0.5f);
				deck.enabled = false;
			}
		}

		private static GameObject CreateOpenEnded(Transform parent, string name, Vector3[] centers, Vector3[] ups, Vector3[] rights, bool forward, bool capStart, bool capEnd, float halfWidth = -1f)
		{
			int num = centers.Length;
			Vector3[] array = new Vector3[num * 4];
			int[] triangles = new int[(num - 1) * 24 + (capStart ? 6 : 0) + (capEnd ? 6 : 0)];
			float num2 = ((halfWidth > 0f) ? halfWidth : (ConveyorBeltVisualFactory.ColliderSize.x * 0.5f));
			for (int i = 0; i < num; i++)
			{
				int num3 = i * 4;
				Vector3 vector = centers[i] - rights[i] * num2;
				Vector3 vector2 = centers[i] + rights[i] * num2;
				array[num3] = vector - ups[i] * 0.1f;
				array[num3 + 1] = vector;
				array[num3 + 2] = vector2;
				array[num3 + 3] = vector2 - ups[i] * 0.1f;
			}
			int k = 0;
			for (int j = 0; j < num - 1; j++)
			{
				int num4 = j * 4;
				int num5 = num4 + 4;
				Quad(num4 + 1, num5 + 1, num4 + 2, num5 + 2);
				Quad(num4, num4 + 3, num5, num5 + 3);
				Quad(num4, num5, num4 + 1, num5 + 1);
				Quad(num4 + 3, num4 + 2, num5 + 3, num5 + 2);
			}
			if (capStart)
			{
				Quad(0, 1, 3, 2);
			}
			int num6 = (num - 1) * 4;
			if (capEnd)
			{
				Quad(num6, num6 + 3, num6 + 1, num6 + 2);
			}
			Mesh mesh = new Mesh
			{
				name = name + " Mesh",
				hideFlags = HideFlags.HideAndDontSave,
				vertices = array,
				triangles = triangles
			};
			ConveyorCurvedConnectorFactory.TrackGenerated(mesh);
			mesh.RecalculateBounds();
			mesh.RecalculateNormals();
			GameObject gameObject = new GameObject(name);
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshCollider meshCollider = gameObject.AddComponent<MeshCollider>();
			meshCollider.sharedMesh = mesh;
			meshCollider.convex = false;
			meshCollider.sharedMaterial = DeckMaterial;
			gameObject.AddComponent<ConveyorCornerFlowSegment>().ConfigurePath(centers, ups, forward);
			return gameObject;
			void Quad(int a, int b, int c, int d)
			{
				triangles[k++] = a;
				triangles[k++] = b;
				triangles[k++] = c;
				triangles[k++] = c;
				triangles[k++] = b;
				triangles[k++] = d;
			}
		}
	}
}
