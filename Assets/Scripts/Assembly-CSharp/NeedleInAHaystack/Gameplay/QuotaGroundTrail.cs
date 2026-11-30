using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class QuotaGroundTrail : MonoBehaviour
	{
		private Coroutine routeSearch;

		private Vector3 routeOrigin;

		private Vector3 routeDestination;

		private float nextRouteSearchAt;

		private readonly Collider[] routeObstacles = new Collider[24];

		private readonly RaycastHit[] routeEdgeHits = new RaycastHit[24];

		private const float Spacing = 2.4f;

		private const float ViewDistance = 29f;

		private const float ArrivalDistance = 4.5f;

		private readonly List<Vector3> route = new List<Vector3>(48);

		private readonly List<Vector3> vertices = new List<Vector3>(320);

		private readonly List<Vector2> uv = new List<Vector2>(320);

		private readonly List<Color> colors = new List<Color>(320);

		private readonly List<int> indices = new List<int>(1200);

		private readonly List<Vector3> arrowCenters = new List<Vector3>(16);

		private readonly List<float> arrowBaseAlpha = new List<float>(16);

		private Terrain[] terrains;

		private Mesh mesh;

		private Material material;

		private float nextRebuild;

		private const float PulseSeconds = 3.2f;

		private const float WaveStagger = 0.12f;

		private const float NearVisibleDistance = 12f;

		private const float FarVisibleDistance = 18f;

		private const int WaveArrows = 12;

		private const int ArrowCells = 4;

		private const int ArrowVertices = 25;

		private static readonly int FadeId = Shader.PropertyToID("_Fade");

		private Func<bool> guideWhen;

		private bool BlocksRoute(Collider obstacle)
		{
			if (obstacle == null || obstacle is TerrainCollider || obstacle.transform.IsChildOf(base.transform) || obstacle.GetComponentInParent<PhysicsPlayerController>() != null || obstacle.GetComponentInParent<HandheldItem>() != null)
			{
				return false;
			}
			if (!(obstacle.attachedRigidbody == null))
			{
				return obstacle.attachedRigidbody.isKinematic;
			}
			return true;
		}

		private bool EdgeIsClear(Vector3 from, Vector3 to)
		{
			Vector3 vector = to - from;
			float magnitude = vector.magnitude;
			if (magnitude < 0.001f)
			{
				return true;
			}
			int num = Physics.CapsuleCastNonAlloc(from + Vector3.up * 0.65f, from + Vector3.up * 1.5f, 0.4f, vector / magnitude, routeEdgeHits, magnitude, -5, QueryTriggerInteraction.Ignore);
			if (num == routeEdgeHits.Length)
			{
				return false;
			}
			for (int i = 0; i < num; i++)
			{
				if (BlocksRoute(routeEdgeHits[i].collider))
				{
					return false;
				}
			}
			return true;
		}

		private void CancelRouteSearch()
		{
			if (routeSearch != null)
			{
				StopCoroutine(routeSearch);
			}
			routeSearch = null;
			route.Clear();
			nextRouteSearchAt = 0f;
		}

		private void UpdateRouteSearch(Vector3 player, Vector3 dome, float radius)
		{
			if ((routeDestination - base.transform.position).sqrMagnitude > 4f)
			{
				CancelRouteSearch();
			}
			if (routeSearch == null && !(Time.unscaledTime < nextRouteSearchAt) && (route.Count <= 1 || !((player - routeOrigin).sqrMagnitude < 36f)))
			{
				routeOrigin = player;
				routeDestination = base.transform.position;
				nextRouteSearchAt = Time.unscaledTime + 2f;
				routeSearch = StartCoroutine(FindWalkableRoute(player, routeDestination, dome, radius + 2f));
			}
		}

		private bool SampleWalkable(Vector3 point, Vector3 dome, float radius, out Vector3 ground)
		{
			ground = point;
			if (new Vector2(point.x - dome.x, point.z - dome.z).sqrMagnitude < radius * radius || !Ground(point, out ground, out var normal) || normal.y < 0.7f)
			{
				return false;
			}
			int num = Physics.OverlapCapsuleNonAlloc(ground + Vector3.up * 0.65f, ground + Vector3.up * 1.5f, 0.4f, routeObstacles, -5, QueryTriggerInteraction.Ignore);
			if (num == routeObstacles.Length)
			{
				return false;
			}
			for (int i = 0; i < num; i++)
			{
				if (BlocksRoute(routeObstacles[i]))
				{
					return false;
				}
			}
			return true;
		}

		private IEnumerator FindWalkableRoute(Vector3 from, Vector3 to, Vector3 dome, float radius)
		{
			yield return null;
			Vector3 vector = from - dome;
			vector.y = 0f;
			if (vector.magnitude < radius + 1f)
			{
				from = dome + ((vector.sqrMagnitude > 0.01f) ? vector.normalized : Vector3.forward) * (radius + 1f);
			}
			float minX = Mathf.Min(from.x, to.x, dome.x - radius) - 24f;
			float minZ = Mathf.Min(from.z, to.z, dome.z - radius) - 24f;
			float num = Mathf.Max(from.x, to.x, dome.x + radius) + 24f;
			float num2 = Mathf.Max(from.z, to.z, dome.z + radius) + 24f;
			float cell = Mathf.Max(2.5f, Mathf.Max(num - minX, num2 - minZ) / 128f);
			int width = Mathf.CeilToInt((num - minX) / cell) + 1;
			int depth = Mathf.CeilToInt((num2 - minZ) / cell) + 1;
			int num3 = width * depth;
			float[] cost = new float[num3];
			int[] parent = new int[num3];
			byte[] state = new byte[num3];
			bool[] closed = new bool[num3];
			Vector3[] ground = new Vector3[num3];
			List<(int id, float score)> open = new List<(int, float)>();
			int num4 = Index(from);
			int goal = Index(to);
			int found = -1;
			if (!Ground(from, out ground[num4], out var normal))
			{
				routeSearch = null;
				yield break;
			}
			state[num4] = 1;
			parent[num4] = -1;
			Push(num4, Heuristic(num4));
			int expanded = 0;
			while (open.Count > 0 && expanded < 8192)
			{
				int num5 = Pop();
				if (closed[num5])
				{
					continue;
				}
				closed[num5] = true;
				if (num5 == goal || Heuristic(num5) < 4.5f)
				{
					found = num5;
					break;
				}
				for (int i = -1; i <= 1; i++)
				{
					for (int j = -1; j <= 1; j++)
					{
						if (j == 0 && i == 0)
						{
							continue;
						}
						int num6 = num5 % width + j;
						int num7 = num5 / width + i;
						if (num6 < 0 || num7 < 0 || num6 >= width || num7 >= depth)
						{
							continue;
						}
						int num8 = num7 * width + num6;
						if (closed[num8] || !Sample(num8) || (j != 0 && i != 0 && (!Sample(num5 + j) || !Sample(num5 + i * width))))
						{
							continue;
						}
						float num9 = cell * ((j != 0 && i != 0) ? 1.414214f : 1f);
						float num10 = Mathf.Abs(ground[num8].y - ground[num5].y);
						if (!(num10 > num9 * 0.7f) && SampleWalkable((ground[num5] + ground[num8]) * 0.5f, dome, radius, out normal) && EdgeIsClear(ground[num5], ground[num8]))
						{
							float num11 = cost[num5] + num9 + num10 * 2f;
							if (!(cost[num8] > 0f) || !(num11 >= cost[num8]))
							{
								cost[num8] = num11;
								parent[num8] = num5;
								Push(num8, num11 + Heuristic(num8));
							}
						}
					}
				}
				int num12 = expanded + 1;
				expanded = num12;
				if (num12 % 64 == 0)
				{
					yield return null;
				}
			}
			if (found >= 0)
			{
				List<Vector3> list = new List<Vector3>();
				for (int num13 = found; num13 >= 0; num13 = parent[num13])
				{
					list.Add(ground[num13]);
				}
				list.Reverse();
				list.Add(to);
				route.Clear();
				route.AddRange(list);
				for (int k = 0; k < route.Count; k++)
				{
					Vector3 value = route[k];
					value.y = 0f;
					route[k] = value;
				}
				nextRebuild = 0f;
			}
			routeSearch = null;
			float Heuristic(int id)
			{
				return Vector2.Distance(new Vector2(ground[id].x, ground[id].z), new Vector2(to.x, to.z));
			}
			int Index(Vector3 p)
			{
				return Mathf.Clamp(Mathf.RoundToInt((p.z - minZ) / cell), 0, depth - 1) * width + Mathf.Clamp(Mathf.RoundToInt((p.x - minX) / cell), 0, width - 1);
			}
			int Pop()
			{
				int item = open[0].id;
				(int, float) value2 = open[open.Count - 1];
				open.RemoveAt(open.Count - 1);
				if (open.Count == 0)
				{
					return item;
				}
				int num14 = 0;
				while (num14 * 2 + 1 < open.Count)
				{
					int num15 = num14 * 2 + 1;
					if (num15 + 1 < open.Count && open[num15 + 1].score < open[num15].score)
					{
						num15++;
					}
					if (open[num15].score >= value2.Item2)
					{
						break;
					}
					open[num14] = open[num15];
					num14 = num15;
				}
				open[num14] = value2;
				return item;
			}
			void Push(int id, float score)
			{
				int num14 = open.Count;
				open.Add((id, score));
				while (num14 > 0)
				{
					int num15 = (num14 - 1) / 2;
					if (open[num15].score <= score)
					{
						break;
					}
					open[num14] = open[num15];
					num14 = num15;
				}
				open[num14] = (id, score);
			}
			bool Sample(int id)
			{
				if (state[id] == 0)
				{
					Vector3 point = new Vector3(minX + (float)(id % width) * cell, 0f, minZ + (float)(id / width) * cell);
					state[id] = (byte)(SampleWalkable(point, dome, radius, out ground[id]) ? 1u : 2u);
				}
				return state[id] == 1;
			}
		}

		private void AdvanceRouteOrigin(Vector3 player)
		{
			player.y = 0f;
			while (route.Count > 2 && (player - route[1]).sqrMagnitude < 9f)
			{
				route.RemoveAt(0);
			}
			if ((player - route[0]).sqrMagnitude < 36f)
			{
				route[0] = player;
			}
		}

		internal static QuotaGroundTrail Guide(Transform target, Func<bool> when)
		{
			if (target == null)
			{
				return null;
			}
			QuotaGroundTrail[] components = target.GetComponents<QuotaGroundTrail>();
			foreach (QuotaGroundTrail quotaGroundTrail in components)
			{
				if (quotaGroundTrail.guideWhen != null)
				{
					quotaGroundTrail.guideWhen = when;
					return quotaGroundTrail;
				}
			}
			QuotaGroundTrail quotaGroundTrail2 = target.gameObject.AddComponent<QuotaGroundTrail>();
			quotaGroundTrail2.guideWhen = when;
			return quotaGroundTrail2;
		}

		internal static bool IsHoldingGnome(HaystackDirector director, PhysicsPlayerController player)
		{
			if (director == null || player == null)
			{
				return false;
			}
			if (director.GetEquippedTool(player.OwnerClientId) == HayTool.GardenGnome)
			{
				return true;
			}
			HandheldItemController component = player.GetComponent<HandheldItemController>();
			if (component != null)
			{
				if (!(component.GetHeldItem(HandSide.Left) is GardenGnomeFindItemBase))
				{
					return component.GetHeldItem(HandSide.Right) is GardenGnomeFindItemBase;
				}
				return true;
			}
			return false;
		}

		private void Update()
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			NetworkManager singleton = NetworkManager.Singleton;
			NetworkObject networkObject = ((!(singleton != null) || !singleton.IsClient) ? null : singleton.LocalClient?.PlayerObject);
			PhysicsPlayerController physicsPlayerController = ((networkObject != null) ? networkObject.GetComponent<PhysicsPlayerController>() : null);
			if (activeLocalDirector != null && activeLocalDirector.gameObject.scene == base.gameObject.scene && physicsPlayerController != null && physicsPlayerController.IsSpawned && physicsPlayerController.IsOwner && !physicsPlayerController.IsCollapsed && !physicsPlayerController.IsDeveloperSpectator && physicsPlayerController.ViewCamera != null)
			{
				bool num;
				if (guideWhen == null)
				{
					if (activeLocalDirector.TributeGnome.Gone)
					{
						goto IL_00f9;
					}
					num = IsHoldingGnome(activeLocalDirector, physicsPlayerController);
				}
				else
				{
					num = guideWhen();
				}
				if (num && (CampaignVanHub.Active == null || !CampaignVanHub.Active.IsTransitionMaskActive))
				{
					if (!(mesh == null) || Initialize())
					{
						Vector3 position = physicsPlayerController.transform.position;
						UpdateRouteSearch(position, activeLocalDirector.DomeCenterWorld, activeLocalDirector.DomeRadius);
						if (Time.unscaledTime >= nextRebuild)
						{
							nextRebuild = Time.unscaledTime + 3.2f;
							Rebuild(position, activeLocalDirector.DomeCenterWorld, activeLocalDirector.DomeRadius);
						}
						if (arrowCenters.Count != 0 && ApplyArrowOpacity(3.2f - (nextRebuild - Time.unscaledTime), position))
						{
							Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0, physicsPlayerController.ViewCamera, 0, null, ShadowCastingMode.Off, receiveShadows: false, null, LightProbeUsage.Off);
						}
					}
					return;
				}
			}
			goto IL_00f9;
			IL_00f9:
			nextRebuild = 0f;
			CancelRouteSearch();
			if (mesh != null)
			{
				mesh.Clear();
			}
			arrowCenters.Clear();
			arrowBaseAlpha.Clear();
		}

		private bool ApplyArrowOpacity(float elapsed, Vector3 player)
		{
			bool flag = false;
			for (int i = 0; i < arrowCenters.Count; i++)
			{
				Vector3 vector = arrowCenters[i];
				float playerDistance = Vector2.Distance(new Vector2(vector.x, vector.z), new Vector2(player.x, player.z));
				float num = arrowBaseAlpha[i] * ArrowOpacity(elapsed, i, playerDistance);
				flag |= num > 0.001f;
				Color value = new Color(1f, 1f, 1f, num);
				int j = i * 25;
				for (int num2 = j + 25; j < num2; j++)
				{
					colors[j] = value;
				}
			}
			mesh.SetColors(colors);
			return flag;
		}

		internal static float ArrowOpacity(float elapsed, int index, float playerDistance)
		{
			float num = (float)Mathf.Clamp(index, 0, 11) * 0.12f;
			float num2 = Mathf.SmoothStep(0f, 1f, (elapsed - 0.15f - num) / 0.4f);
			float num3 = 1f - Mathf.SmoothStep(0f, 1f, (elapsed - 2.35f) / 0.5f);
			return num2 * num3 * ProximityOpacity(playerDistance);
		}

		internal static float ProximityOpacity(float playerDistance)
		{
			return 1f - Mathf.SmoothStep(0f, 1f, (playerDistance - 12f) / 6f);
		}

		internal static float PulseOpacity(float elapsed)
		{
			return ArrowOpacity(elapsed, 0, 0f);
		}

		private bool Initialize()
		{
			Shader shader = Resources.Load<Shader>("NeedleInAHaystack/Shaders/QuotaGroundTrail");
			if (shader == null)
			{
				return false;
			}
			mesh = new Mesh
			{
				name = "Local quota ground arrows"
			};
			mesh.MarkDynamic();
			material = new Material(shader)
			{
				name = "Local quota trail"
			};
			material.SetFloat(FadeId, 1f);
			terrains = Terrain.activeTerrains;
			return true;
		}

		private void Rebuild(Vector3 player, Vector3 dome, float radius)
		{
			if (route.Count > 1)
			{
				AdvanceRouteOrigin(player);
			}
			vertices.Clear();
			uv.Clear();
			colors.Clear();
			indices.Clear();
			mesh.Clear();
			arrowCenters.Clear();
			arrowBaseAlpha.Clear();
			float num = 0f;
			for (int i = 1; i < route.Count; i++)
			{
				num += Vector3.Distance(route[i - 1], route[i]);
			}
			Vector3 point;
			Vector3 forward;
			for (float num2 = 1.8f + Mathf.Repeat(num - 1.8f, 2.4f); num2 < Mathf.Min(29f, num - 4.5f) && SampleRoute(route, num2, out point, out forward); num2 += 2.4f)
			{
				if (!(Vector2.Distance(new Vector2(point.x, point.z), new Vector2(dome.x, dome.z)) < radius + 0.5f) && Ground(point, out var _, out var normal) && !(normal.y < 0.6f))
				{
					AddArrow(point, forward, num2, num);
				}
			}
			mesh.SetVertices(vertices);
			mesh.SetUVs(0, uv);
			mesh.SetColors(colors);
			mesh.SetTriangles(indices, 0);
			mesh.RecalculateBounds();
		}

		private void AddArrow(Vector3 point, Vector3 forward, float distance, float total)
		{
			int count = vertices.Count;
			Vector3 vector = Vector3.Cross(Vector3.up, forward);
			float item = Mathf.SmoothStep(0f, 1f, (distance - 1f) / 3f) * Mathf.SmoothStep(0f, 1f, (total - distance - 4.5f) / 3f);
			for (int i = 0; i <= 4; i++)
			{
				for (int j = 0; j <= 4; j++)
				{
					Vector2 item2 = new Vector2((float)j / 4f, (float)i / 4f);
					Vector3 point2 = point + vector * ((item2.x - 0.5f) * 1.4f) + forward * ((item2.y - 0.5f) * 1.45f);
					if (!Ground(point2, out var ground, out var _))
					{
						vertices.RemoveRange(count, vertices.Count - count);
						uv.RemoveRange(count, uv.Count - count);
						colors.RemoveRange(count, colors.Count - count);
						return;
					}
					vertices.Add(ground + Vector3.up * 0.035f);
					uv.Add(item2);
					colors.Add(new Color(1f, 1f, 1f, 0f));
				}
			}
			arrowCenters.Add(point);
			arrowBaseAlpha.Add(item);
			for (int k = 0; k < 4; k++)
			{
				for (int l = 0; l < 4; l++)
				{
					int num = count + k * 5 + l;
					indices.Add(num);
					indices.Add(num + 4 + 1);
					indices.Add(num + 1);
					indices.Add(num + 1);
					indices.Add(num + 4 + 1);
					indices.Add(num + 4 + 2);
				}
			}
		}

		private bool Ground(Vector3 point, out Vector3 ground, out Vector3 normal)
		{
			ground = point;
			normal = Vector3.up;
			Terrain[] array = terrains;
			foreach (Terrain terrain in array)
			{
				if (!(terrain == null) && terrain.isActiveAndEnabled && !(terrain.gameObject.scene != base.gameObject.scene) && !(terrain.terrainData == null))
				{
					Vector3 vector = point - terrain.transform.position;
					Vector3 size = terrain.terrainData.size;
					if (!(vector.x < 0f) && !(vector.z < 0f) && !(vector.x > size.x) && !(vector.z > size.z))
					{
						ground.y = terrain.SampleHeight(point) + terrain.transform.position.y;
						normal = terrain.terrainData.GetInterpolatedNormal(vector.x / size.x, vector.z / size.z);
						return true;
					}
				}
			}
			return false;
		}

		internal static bool SampleRoute(List<Vector3> path, float distance, out Vector3 point, out Vector3 forward)
		{
			point = default;
			forward = Vector3.forward;
			for (int i = 1; i < path.Count; i++)
			{
				Vector3 vector = path[i] - path[i - 1];
				float magnitude = vector.magnitude;
				if (!(magnitude < 0.001f))
				{
					if (distance <= magnitude)
					{
						forward = vector / magnitude;
						point = path[i - 1] + forward * distance;
						return true;
					}
					distance -= magnitude;
				}
			}
			return false;
		}

		internal static void BuildRoute(List<Vector3> path, Vector3 from, Vector3 to, Vector3 center, float radius)
		{
			path.Clear();
			from.y = (to.y = (center.y = 0f));
			Vector3 vector = from - center;
			if (vector.magnitude < radius + 0.1f)
			{
				from = center + ((vector.sqrMagnitude > 0.01f) ? vector.normalized : (to - center).normalized) * (radius + 0.1f);
			}
			path.Add(from);
			Vector3 vector2 = to - from;
			float num = ((vector2.sqrMagnitude > 0.001f) ? Mathf.Clamp01(Vector3.Dot(center - from, vector2) / vector2.sqrMagnitude) : 0f);
			if ((from + vector2 * num - center).sqrMagnitude >= radius * radius || (to - center).magnitude <= radius)
			{
				path.Add(to);
				return;
			}
			Vector3 vector3 = from - center;
			Vector3 vector4 = to - center;
			float num2 = Mathf.Atan2(vector3.z, vector3.x);
			float num3 = Mathf.Atan2(vector4.z, vector4.x);
			float num4 = Mathf.Acos(Mathf.Clamp01(radius / vector3.magnitude));
			float num5 = Mathf.Acos(Mathf.Clamp01(radius / vector4.magnitude));
			float num6 = Mathf.Repeat(num3 - num5 - num2 - num4, MathF.PI * 2f);
			float num7 = Mathf.Repeat(num2 - num4 - num3 - num5, MathF.PI * 2f);
			float num8 = ((num6 <= num7) ? 1 : (-1));
			float num9 = Mathf.Min(num6, num7);
			float num10 = num2 + num8 * num4;
			int num11 = Mathf.Max(1, Mathf.CeilToInt(num9 / (MathF.PI / 36f)));
			for (int i = 0; i <= num11; i++)
			{
				float f = num10 + num8 * num9 * (float)i / (float)num11;
				path.Add(center + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * radius);
			}
			path.Add(to);
		}

		private void OnDisable()
		{
			nextRebuild = 0f;
			CancelRouteSearch();
		}

		private void OnDestroy()
		{
			if (mesh != null)
			{
				UnityEngine.Object.Destroy(mesh);
			}
			if (material != null)
			{
				UnityEngine.Object.Destroy(material);
			}
		}
	}
}
