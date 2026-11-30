using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayDebugOverlay : MonoBehaviour
	{
		private sealed class WireCache
		{
			public Mesh Source;

			public Mesh Lines;

			public int VertexCount;

			public int IndexCount;

			public uint Revision;
		}

		private sealed class FindXrayMarker
		{
			public LineRenderer Trace;

			public LineRenderer Ring;
		}

		private readonly Dictionary<int, WireCache> wireMeshes = new Dictionary<int, WireCache>();

		private readonly List<int> staleKeys = new List<int>();

		private readonly List<MeshCollider> collisionScratch = new List<MeshCollider>(160);

		private HayExcavationCollider excavation;

		private Material lineMaterial;

		private Material xrayMaterial;

		private LineRenderer interactionRay;

		private LineRenderer needleTrace;

		private LineRenderer needleRing;

		private readonly List<Vector3> needlePositions = new List<Vector3>();

		private readonly List<FindXrayMarker> extraNeedleMarkers = new List<FindXrayMarker>();

		private readonly List<FindXrayMarker> buriedFindMarkers = new List<FindXrayMarker>(68);

		private readonly HashSet<uint> markedBuriedFindIds = new HashSet<uint>();

		private readonly ToolRangeDebugSnapshot toolRange = new ToolRangeDebugSnapshot();

		private readonly List<LineRenderer> toolRangeShape = new List<LineRenderer>(4);

		private readonly List<FindXrayMarker> toolRangeMarkers = new List<FindXrayMarker>(12);

		private const int ToolRangeRingPoints = 32;

		private const int ToolRangeCapSegments = 12;

		private static int DebugVisualLayer => Mathf.Max(0, LayerMask.NameToLayer("OwnerViewmodel"));

		private void Awake()
		{
			excavation = GetComponentInChildren<HayExcavationCollider>(includeInactive: true);
		}

		private void LateUpdate()
		{
			if (!DevAdminPanel.ShowHayCollisionDebug && !DevAdminPanel.ShowHayInteractionDebug && !DevAdminPanel.ShowNeedleXrayDebug && !DevAdminPanel.ShowBuriedFindXrayDebug && !DevAdminPanel.ShowToolRangeDebug)
			{
				if (interactionRay != null)
				{
					interactionRay.enabled = false;
				}
				SetNeedleXrayVisible(visible: false);
				SetBuriedFindXraysVisible(0);
				SetToolRangeVisible(0);
				return;
			}
			EnsureMaterial();
			if (DevAdminPanel.ShowHayCollisionDebug)
			{
				DrawCollisionWireframes();
			}
			DrawInteractionRay();
			DrawToolRange();
			DrawNeedleXray();
			DrawBuriedFindXrays();
		}

		private void DrawCollisionWireframes()
		{
			if (excavation == null)
			{
				excavation = GetComponentInChildren<HayExcavationCollider>(includeInactive: true);
			}
			if (excavation == null || lineMaterial == null)
			{
				return;
			}
			excavation.GetComponentsInChildren(includeInactive: true, collisionScratch);
			staleKeys.Clear();
			foreach (KeyValuePair<int, WireCache> wireMesh in wireMeshes)
			{
				staleKeys.Add(wireMesh.Key);
			}
			for (int i = 0; i < collisionScratch.Count; i++)
			{
				MeshCollider meshCollider = collisionScratch[i];
				Mesh mesh = ResolveCollisionWireMesh(meshCollider);
				if (!(mesh == null))
				{
					int instanceID = meshCollider.GetInstanceID();
					staleKeys.Remove(instanceID);
					Graphics.DrawMesh(mesh, meshCollider.transform.localToWorldMatrix, lineMaterial, DebugVisualLayer, Camera.main);
				}
			}
			for (int j = 0; j < staleKeys.Count; j++)
			{
				ReleaseCache(staleKeys[j]);
			}
		}

		private Mesh ResolveCollisionWireMesh(MeshCollider collider)
		{
			if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy)
			{
				return null;
			}
			Mesh sharedMesh = collider.sharedMesh;
			if (sharedMesh == null || sharedMesh.vertexCount == 0)
			{
				return null;
			}
			int instanceID = collider.GetInstanceID();
			int indexCount = (int)sharedMesh.GetIndexCount(0);
			uint num = ((excavation != null) ? excavation.GetCollisionMeshRevision(sharedMesh) : 0u);
			if (!wireMeshes.TryGetValue(instanceID, out var value) || value.Source != sharedMesh || value.VertexCount != sharedMesh.vertexCount || value.IndexCount != indexCount || value.Revision != num)
			{
				ReleaseCache(instanceID);
				value = BuildWireCache(sharedMesh, num);
				wireMeshes[instanceID] = value;
			}
			return value.Lines;
		}

		private void DrawInteractionRay()
		{
			if (!DevAdminPanel.ShowHayInteractionDebug)
			{
				if (interactionRay != null)
				{
					interactionRay.enabled = false;
				}
				return;
			}
			Camera main = Camera.main;
			if (main == null)
			{
				if (interactionRay != null)
				{
					interactionRay.enabled = false;
				}
			}
			else
			{
				EnsureInteractionRay();
				interactionRay.enabled = true;
				Vector3 position = main.transform.position;
				interactionRay.SetPosition(0, position);
				interactionRay.SetPosition(1, position + main.transform.forward * 4.5f);
			}
		}

		private void EnsureMaterial()
		{
			if (lineMaterial != null)
			{
				return;
			}
			Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
			if (!(shader == null))
			{
				lineMaterial = new Material(shader)
				{
					name = "Hay Debug Wire Material",
					hideFlags = HideFlags.HideAndDontSave
				};
				if (lineMaterial.HasProperty("_BaseColor"))
				{
					lineMaterial.SetColor("_BaseColor", new Color(0.05f, 1f, 0.95f, 0.86f));
				}
				if (lineMaterial.HasProperty("_Color"))
				{
					lineMaterial.SetColor("_Color", new Color(0.05f, 1f, 0.95f, 0.86f));
				}
			}
		}

		private void EnsureInteractionRay()
		{
			if (!(interactionRay != null))
			{
				GameObject gameObject = new GameObject("Hay Interaction Debug Ray")
				{
					hideFlags = HideFlags.DontSave,
					layer = DebugVisualLayer
				};
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				interactionRay = gameObject.AddComponent<LineRenderer>();
				interactionRay.useWorldSpace = true;
				interactionRay.positionCount = 2;
				interactionRay.startWidth = 0.012f;
				interactionRay.endWidth = 0.004f;
				interactionRay.numCapVertices = 2;
				interactionRay.shadowCastingMode = ShadowCastingMode.Off;
				interactionRay.receiveShadows = false;
				interactionRay.material = lineMaterial;
				interactionRay.startColor = Color.yellow;
				interactionRay.endColor = new Color(1f, 0.25f, 0.05f, 0.15f);
			}
		}

		private void DrawNeedleXray()
		{
			if (!DevAdminPanel.ShowNeedleXrayDebug)
			{
				SetNeedleXrayVisible(visible: false);
				return;
			}
			Camera main = Camera.main;
			HaystackDirector haystackDirector = GetComponentInParent<HaystackDirector>() ?? HaystackDirector.ActiveLocalDirector;
			if (main == null || haystackDirector == null)
			{
				SetNeedleXrayVisible(visible: false);
				return;
			}
			EnsureNeedleXray();
			if (needleTrace == null || needleRing == null)
			{
				return;
			}
			haystackDirector.CopyNeedleDebugWorldPositions(needlePositions);
			SetNeedleXrayVisible(visible: false);
			for (int i = 0; i < needlePositions.Count; i++)
			{
				LineRenderer trace = needleTrace;
				LineRenderer ring = needleRing;
				if (i > 0)
				{
					while (extraNeedleMarkers.Count < i)
					{
						LineRenderer trace2 = UnityEngine.Object.Instantiate(needleTrace, base.transform);
						LineRenderer ring2 = UnityEngine.Object.Instantiate(needleRing, base.transform);
						extraNeedleMarkers.Add(new FindXrayMarker
						{
							Trace = trace2,
							Ring = ring2
						});
					}
					trace = extraNeedleMarkers[i - 1].Trace;
					ring = extraNeedleMarkers[i - 1].Ring;
				}
				DrawNeedleMarker(main, needlePositions[i], trace, ring);
			}
		}

		private static void DrawNeedleMarker(Camera camera, Vector3 needlePosition, LineRenderer trace, LineRenderer ring)
		{
			bool flag = (ring.enabled = true);
			trace.enabled = flag;
			trace.SetPosition(0, camera.transform.position);
			trace.SetPosition(1, needlePosition);
			Vector3 vector = camera.transform.right * 0.28f;
			Vector3 vector2 = camera.transform.up * 0.28f;
			for (int i = 0; i < ring.positionCount; i++)
			{
				float f = (float)i / (float)ring.positionCount * MathF.PI * 2f;
				ring.SetPosition(i, needlePosition + vector * Mathf.Cos(f) + vector2 * Mathf.Sin(f));
			}
		}

		private void EnsureNeedleXray()
		{
			if (xrayMaterial == null)
			{
				Shader shader = Shader.Find("Hidden/Internal-Colored") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
				if (shader == null)
				{
					return;
				}
				xrayMaterial = new Material(shader)
				{
					name = "Needle X-Ray Debug Material",
					hideFlags = HideFlags.HideAndDontSave
				};
				xrayMaterial.SetInt("_ZWrite", 0);
				xrayMaterial.SetInt("_ZTest", 8);
				xrayMaterial.SetInt("_Cull", 0);
				xrayMaterial.SetInt("_SrcBlend", 5);
				xrayMaterial.SetInt("_DstBlend", 10);
				xrayMaterial.renderQueue = 4000;
			}
			if (needleTrace == null)
			{
				GameObject gameObject = new GameObject("Needle X-Ray Trace")
				{
					hideFlags = HideFlags.DontSave,
					layer = DebugVisualLayer
				};
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				needleTrace = gameObject.AddComponent<LineRenderer>();
				ConfigureXrayLine(needleTrace, 2, 0.014f);
				needleTrace.startColor = new Color(1f, 0.12f, 0.72f, 0.28f);
				needleTrace.endColor = new Color(1f, 0.92f, 0.15f, 0.95f);
			}
			if (needleRing == null)
			{
				GameObject gameObject2 = new GameObject("Needle X-Ray Marker")
				{
					hideFlags = HideFlags.DontSave,
					layer = DebugVisualLayer
				};
				gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
				needleRing = gameObject2.AddComponent<LineRenderer>();
				ConfigureXrayLine(needleRing, 32, 0.032f);
				needleRing.loop = true;
				needleRing.startColor = new Color(1f, 0.86f, 0.08f, 1f);
				needleRing.endColor = needleRing.startColor;
			}
		}

		private void ConfigureXrayLine(LineRenderer line, int positions, float width)
		{
			line.useWorldSpace = true;
			line.positionCount = positions;
			line.startWidth = width;
			line.endWidth = width;
			line.numCapVertices = 3;
			line.numCornerVertices = 3;
			line.shadowCastingMode = ShadowCastingMode.Off;
			line.receiveShadows = false;
			line.material = xrayMaterial;
		}

		private void SetNeedleXrayVisible(bool visible)
		{
			if (needleTrace != null)
			{
				needleTrace.enabled = visible;
			}
			if (needleRing != null)
			{
				needleRing.enabled = visible;
			}
			foreach (FindXrayMarker extraNeedleMarker in extraNeedleMarkers)
			{
				extraNeedleMarker.Trace.enabled = visible;
				extraNeedleMarker.Ring.enabled = visible;
			}
		}

		private void DrawBuriedFindXrays()
		{
			if (!DevAdminPanel.ShowBuriedFindXrayDebug)
			{
				SetBuriedFindXraysVisible(0);
				return;
			}
			Camera main = Camera.main;
			HaystackDirector haystackDirector = GetComponentInParent<HaystackDirector>() ?? HaystackDirector.ActiveLocalDirector;
			if (main == null || haystackDirector == null)
			{
				SetBuriedFindXraysVisible(0);
				return;
			}
			EnsureNeedleXray();
			if (xrayMaterial == null)
			{
				SetBuriedFindXraysVisible(0);
				return;
			}
			markedBuriedFindIds.Clear();
			int buriedFindXraysVisible = 0;
			BuriedFindItem[] array = UnityEngine.Object.FindObjectsByType<BuriedFindItem>(FindObjectsSortMode.None);
			for (int i = 0; i < haystackDirector.BuriedFindCount; i++)
			{
				if (!haystackDirector.TryGetBuriedFindDebugWorldPosition(i, out var findId, out var type, out var _, out var worldPosition))
				{
					continue;
				}
				foreach (BuriedFindItem buriedFindItem in array)
				{
					if (!(buriedFindItem == null) && buriedFindItem.FindId == findId)
					{
						worldPosition = buriedFindItem.transform.position;
						break;
					}
				}
				markedBuriedFindIds.Add(findId);
				DrawBuriedFindMarker(buriedFindXraysVisible++, main, worldPosition, type);
			}
			foreach (BuriedFindItem buriedFindItem2 in array)
			{
				if (!(buriedFindItem2 == null) && buriedFindItem2.FindId != 0 && markedBuriedFindIds.Add(buriedFindItem2.FindId))
				{
					DrawBuriedFindMarker(buriedFindXraysVisible++, main, buriedFindItem2.transform.position, buriedFindItem2.FindType);
				}
			}
			SetBuriedFindXraysVisible(buriedFindXraysVisible);
		}

		private void DrawBuriedFindMarker(int markerIndex, Camera camera, Vector3 position, BuriedFindType type)
		{
			FindXrayMarker findXrayMarker = EnsureBuriedFindMarker(markerIndex);
			if (!(findXrayMarker?.Trace == null) && !(findXrayMarker.Ring == null))
			{
				Color color = ResolveBuriedFindDebugColor(type);
				findXrayMarker.Trace.enabled = true;
				findXrayMarker.Ring.enabled = true;
				findXrayMarker.Trace.startColor = new Color(color.r, color.g, color.b, 0.24f);
				findXrayMarker.Trace.endColor = color;
				findXrayMarker.Ring.startColor = color;
				findXrayMarker.Ring.endColor = color;
				findXrayMarker.Trace.SetPosition(0, camera.transform.position);
				findXrayMarker.Trace.SetPosition(1, position);
				float num = ((type == BuriedFindType.Nail) ? 0.18f : 0.3f);
				Vector3 vector = camera.transform.right * num;
				Vector3 vector2 = camera.transform.up * num;
				for (int i = 0; i < findXrayMarker.Ring.positionCount; i++)
				{
					float f = (float)i / (float)findXrayMarker.Ring.positionCount * MathF.PI * 2f;
					findXrayMarker.Ring.SetPosition(i, position + vector * Mathf.Cos(f) + vector2 * Mathf.Sin(f));
				}
			}
		}

		private FindXrayMarker EnsureBuriedFindMarker(int index)
		{
			return EnsureXrayMarker(buriedFindMarkers, index, "Buried Find");
		}

		private FindXrayMarker EnsureXrayMarker(List<FindXrayMarker> pool, int index, string label)
		{
			while (pool.Count <= index)
			{
				int num = pool.Count + 1;
				GameObject obj = new GameObject($"{label} X-Ray Trace {num}");
				obj.hideFlags = HideFlags.DontSave;
				obj.layer = DebugVisualLayer;
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
				ConfigureXrayLine(lineRenderer, 2, 0.01f);
				GameObject obj2 = new GameObject($"{label} X-Ray Marker {num}");
				obj2.hideFlags = HideFlags.DontSave;
				obj2.layer = DebugVisualLayer;
				obj2.transform.SetParent(base.transform, worldPositionStays: false);
				LineRenderer lineRenderer2 = obj2.AddComponent<LineRenderer>();
				ConfigureXrayLine(lineRenderer2, 28, 0.026f);
				lineRenderer2.loop = true;
				pool.Add(new FindXrayMarker
				{
					Trace = lineRenderer,
					Ring = lineRenderer2
				});
			}
			return pool[index];
		}

		private void DrawToolRange()
		{
			HaystackDirector componentInParent = GetComponentInParent<HaystackDirector>();
			Camera main = Camera.main;
			if (!DevAdminPanel.ShowToolRangeDebug || !DeveloperAccessPolicy.AreDeveloperSettingsAvailable || main == null || componentInParent == null || componentInParent != HaystackDirector.ActiveLocalDirector || !componentInParent.TryGetLocalToolRangeDebug(toolRange))
			{
				SetToolRangeVisible(0);
				return;
			}
			EnsureNeedleXray();
			if (xrayMaterial == null)
			{
				SetToolRangeVisible(0);
				return;
			}
			Vector3 vector = toolRange.End - toolRange.Start;
			Vector3 vector2 = ((vector.sqrMagnitude > 1E-06f) ? vector.normalized : main.transform.forward);
			Vector3 vector3 = Vector3.Cross(vector2, Vector3.up);
			if (vector3.sqrMagnitude < 0.0001f)
			{
				vector3 = Vector3.Cross(vector2, Vector3.right);
			}
			vector3.Normalize();
			Vector3 vector4 = Vector3.Cross(vector3, vector2);
			Color color = ((toolRange.Tool == HayTool.Magnet) ? new Color(0.12f, 0.9f, 1f, 1f) : new Color(1f, 0.55f, 0.1f, 1f));
			color.a = (toolRange.Active ? 0.85f : 0.3f);
			for (int i = 0; i < 4; i++)
			{
				LineRenderer lineRenderer = EnsureToolRangeShape(i);
				lineRenderer.enabled = true;
				lineRenderer.startColor = color;
				lineRenderer.endColor = color;
			}
			SetCapsuleRing(toolRangeShape[0], toolRange.Start, vector3, vector4, toolRange.Radius);
			SetCapsuleRing(toolRangeShape[1], toolRange.End, vector3, vector4, toolRange.Radius);
			SetCapsuleOutline(toolRangeShape[2], toolRange.Start, toolRange.End, vector2, vector3, toolRange.Radius);
			SetCapsuleOutline(toolRangeShape[3], toolRange.Start, toolRange.End, vector2, vector4, toolRange.Radius);
			for (int j = 0; j < toolRange.Markers.Count; j++)
			{
				DrawToolRangeMarker(j, main, toolRange.Origin, toolRange.Markers[j]);
			}
			SetToolRangeVisible(toolRange.Markers.Count, shape: true);
		}

		private LineRenderer EnsureToolRangeShape(int index)
		{
			while (toolRangeShape.Count <= index)
			{
				GameObject obj = new GameObject($"Tool Range Debug Shape {toolRangeShape.Count + 1}");
				obj.hideFlags = HideFlags.DontSave;
				obj.layer = DebugVisualLayer;
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
				ConfigureXrayLine(lineRenderer, 32, 0.012f);
				lineRenderer.loop = true;
				toolRangeShape.Add(lineRenderer);
			}
			return toolRangeShape[index];
		}

		private static void SetCapsuleRing(LineRenderer line, Vector3 centre, Vector3 a, Vector3 b, float radius)
		{
			line.positionCount = 32;
			for (int i = 0; i < 32; i++)
			{
				float f = (float)i / 32f * MathF.PI * 2f;
				line.SetPosition(i, centre + (a * Mathf.Cos(f) + b * Mathf.Sin(f)) * radius);
			}
		}

		private static void SetCapsuleOutline(LineRenderer line, Vector3 start, Vector3 end, Vector3 forward, Vector3 side, float radius)
		{
			line.positionCount = 26;
			int num = 0;
			for (int i = 0; i <= 12; i++)
			{
				float f = (float)i / 12f * MathF.PI;
				line.SetPosition(num++, end + (side * Mathf.Cos(f) + forward * Mathf.Sin(f)) * radius);
			}
			for (int j = 0; j <= 12; j++)
			{
				float f2 = (float)j / 12f * MathF.PI;
				line.SetPosition(num++, start - (side * Mathf.Cos(f2) + forward * Mathf.Sin(f2)) * radius);
			}
		}

		private void DrawToolRangeMarker(int index, Camera camera, Vector3 from, in ToolRangeDebugMarker marker)
		{
			FindXrayMarker findXrayMarker = EnsureXrayMarker(toolRangeMarkers, index, "Tool Range");
			if (!(findXrayMarker?.Trace == null) && !(findXrayMarker.Ring == null))
			{
				var (color, num, flag) = marker.Kind switch
				{
					ToolRangeDebugMarkerKind.DetectorNeedle => (new Color(1f, 0.16f, 0.1f, 1f), 0.3f, true), 
					ToolRangeDebugMarkerKind.DetectorMetal => (new Color(0.2f, 1f, 0.42f, 1f), 0.24f, true), 
					ToolRangeDebugMarkerKind.DetectorSignal => (new Color(1f, 1f, 1f, 0.9f), 0.12f, false), 
					ToolRangeDebugMarkerKind.NeedleInRange => (new Color(1f, 0.12f, 0.72f, 0.9f), 0.2f, false), 
					ToolRangeDebugMarkerKind.MagnetPullPoint => (new Color(0.12f, 0.9f, 1f, 1f), 0.1f, false), 
					ToolRangeDebugMarkerKind.MagnetTarget => (new Color(1f, 0.16f, 0.1f, 1f), 0.3f, true), 
					ToolRangeDebugMarkerKind.MagnetPulled => (new Color(1f, 0.86f, 0.08f, 1f), 0.18f, true), 
					_ => (new Color(0.2f, 1f, 0.42f, 1f), 0.16f, false), 
				};
				findXrayMarker.Ring.enabled = true;
				findXrayMarker.Ring.startColor = color;
				findXrayMarker.Ring.endColor = color;
				Vector3 vector = camera.transform.right * num;
				Vector3 vector2 = camera.transform.up * num;
				for (int i = 0; i < findXrayMarker.Ring.positionCount; i++)
				{
					float f = (float)i / (float)findXrayMarker.Ring.positionCount * MathF.PI * 2f;
					findXrayMarker.Ring.SetPosition(i, marker.Position + vector * Mathf.Cos(f) + vector2 * Mathf.Sin(f));
				}
				findXrayMarker.Trace.enabled = flag;
				if (flag)
				{
					findXrayMarker.Trace.startColor = new Color(color.r, color.g, color.b, 0.24f);
					findXrayMarker.Trace.endColor = color;
					findXrayMarker.Trace.SetPosition(0, from);
					findXrayMarker.Trace.SetPosition(1, marker.Position);
				}
			}
		}

		private void SetToolRangeVisible(int visibleMarkers, bool shape = false)
		{
			foreach (LineRenderer item in toolRangeShape)
			{
				if (item != null)
				{
					item.enabled = shape;
				}
			}
			for (int i = visibleMarkers; i < toolRangeMarkers.Count; i++)
			{
				FindXrayMarker findXrayMarker = toolRangeMarkers[i];
				if (findXrayMarker?.Trace != null)
				{
					findXrayMarker.Trace.enabled = false;
				}
				if (findXrayMarker?.Ring != null)
				{
					findXrayMarker.Ring.enabled = false;
				}
			}
		}

		private void SetBuriedFindXraysVisible(int visibleCount)
		{
			for (int i = 0; i < buriedFindMarkers.Count; i++)
			{
				bool flag = i < visibleCount;
				FindXrayMarker findXrayMarker = buriedFindMarkers[i];
				if (findXrayMarker?.Trace != null)
				{
					findXrayMarker.Trace.enabled = flag;
				}
				if (findXrayMarker?.Ring != null)
				{
					findXrayMarker.Ring.enabled = flag;
				}
			}
		}

		private static Color ResolveBuriedFindDebugColor(BuriedFindType type)
		{
			return type switch
			{
				BuriedFindType.BeeNest => new Color(1f, 0.22f, 0.08f, 1f), 
				BuriedFindType.WrappedPackage => new Color(0.12f, 0.95f, 1f, 1f), 
				BuriedFindType.GardenGnome => new Color(1f, 0.77f, 0.08f, 1f), 
				BuriedFindType.BowlingBall => new Color(0.2f, 0.48f, 1f, 1f), 
				BuriedFindType.Plunger => new Color(1f, 0.2f, 0.66f, 1f), 
				BuriedFindType.Nail => new Color(0.94f, 0.98f, 1f, 1f), 
				BuriedFindType.Bomb => new Color(1f, 0.35f, 0.12f, 1f), 
				BuriedFindType.Dynamite => new Color(1f, 0.08f, 0.08f, 1f), 
				BuriedFindType.Rock => new Color(0.55f, 0.58f, 0.56f, 1f), 
				_ => Color.white, 
			};
		}

		private static WireCache BuildWireCache(Mesh source, uint revision)
		{
			int[] triangles = source.triangles;
			int[] array = new int[triangles.Length * 2];
			int num = 0;
			for (int i = 0; i + 2 < triangles.Length; i += 3)
			{
				int num2 = triangles[i];
				int num3 = triangles[i + 1];
				int num4 = triangles[i + 2];
				array[num++] = num2;
				array[num++] = num3;
				array[num++] = num3;
				array[num++] = num4;
				array[num++] = num4;
				array[num++] = num2;
			}
			Mesh mesh = new Mesh
			{
				name = source.name + " Debug Lines",
				hideFlags = HideFlags.HideAndDontSave,
				indexFormat = source.indexFormat
			};
			mesh.vertices = source.vertices;
			mesh.SetIndices(array, MeshTopology.Lines, 0, calculateBounds: false);
			mesh.bounds = source.bounds;
			return new WireCache
			{
				Source = source,
				Lines = mesh,
				VertexCount = source.vertexCount,
				IndexCount = (int)source.GetIndexCount(0),
				Revision = revision
			};
		}

		private void ReleaseCache(int key)
		{
			if (!wireMeshes.TryGetValue(key, out var value))
			{
				return;
			}
			if (value?.Lines != null)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(value.Lines);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(value.Lines);
				}
			}
			wireMeshes.Remove(key);
		}

		private void OnDestroy()
		{
			staleKeys.Clear();
			foreach (int key in wireMeshes.Keys)
			{
				staleKeys.Add(key);
			}
			for (int i = 0; i < staleKeys.Count; i++)
			{
				ReleaseCache(staleKeys[i]);
			}
			if (lineMaterial != null)
			{
				UnityEngine.Object.Destroy(lineMaterial);
			}
			if (xrayMaterial != null)
			{
				UnityEngine.Object.Destroy(xrayMaterial);
			}
			buriedFindMarkers.Clear();
			toolRangeShape.Clear();
			toolRangeMarkers.Clear();
		}
	}
}
