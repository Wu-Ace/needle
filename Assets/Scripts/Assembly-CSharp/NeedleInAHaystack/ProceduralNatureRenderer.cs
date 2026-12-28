using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[ExecuteAlways]
	// Cull against the final gameplay camera pose, including the tornado gift shot (12000).
	[DefaultExecutionOrder(12100)]
	public sealed class ProceduralNatureRenderer : MonoBehaviour
	{
		private readonly struct BatchKey : IEquatable<BatchKey>
		{
			public Mesh Mesh { get; }

			public Material Material { get; }

			public int Submesh { get; }

			public ShadowCastingMode Cast { get; }

			public Mesh FarMesh { get; }

			public float FarScreenHeight { get; }

			public int FarSubmesh { get; }

			public BatchKey(Mesh mesh, Material material, int submesh, ShadowCastingMode cast, Mesh farMesh = null, float farScreenHeight = 0f, int farSubmesh = -1)
			{
				Mesh = mesh;
				Material = material;
				Submesh = submesh;
				Cast = cast;
				FarMesh = farMesh;
				FarScreenHeight = farScreenHeight;
				FarSubmesh = ((farSubmesh < 0) ? submesh : farSubmesh);
			}

			public bool Equals(BatchKey other)
			{
				if (Mesh == other.Mesh && Material == other.Material && Submesh == other.Submesh && Cast == other.Cast && FarMesh == other.FarMesh && FarSubmesh == other.FarSubmesh)
				{
					return FarScreenHeight.Equals(other.FarScreenHeight);
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is BatchKey other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return (int)(((((((uint)(((((((Mesh != null) ? Mesh.GetInstanceID() : 0) * 397) ^ ((Material != null) ? Material.GetInstanceID() : 0)) * 397) ^ Submesh) * 397) ^ (uint)Cast) * 397) ^ (uint)((FarMesh != null) ? FarMesh.GetInstanceID() : 0)) * 397) ^ (uint)FarSubmesh) * 397) ^ FarScreenHeight.GetHashCode();
			}
		}

		private readonly struct SpatialBatchKey : IEquatable<SpatialBatchKey>
		{
			public BatchKey Batch { get; }

			public int CellX { get; }

			public int CellZ { get; }

			public SpatialBatchKey(BatchKey batch, int cellX, int cellZ)
			{
				Batch = batch;
				CellX = cellX;
				CellZ = cellZ;
			}

			public bool Equals(SpatialBatchKey other)
			{
				if (Batch.Equals(other.Batch) && CellX == other.CellX)
				{
					return CellZ == other.CellZ;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is SpatialBatchKey other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return (((Batch.GetHashCode() * 397) ^ CellX) * 397) ^ CellZ;
			}
		}

		private sealed class DrawBatch
		{
			public Mesh Mesh;

			public int Submesh;

			public Material Material;

			public Matrix4x4[] Matrices;

			public Matrix4x4[] OriginalMatrices;

			public Matrix4x4[] VisibleMatrices;

			public float[] GrassVisibility;

			public float[] GrassTargetVisibility;

			public float[] GrassStaticVisibility;

			public bool GrassStaticValid;

			public Matrix4x4[][] GrassOpacityMatrices;

			public int[] GrassOpacityCounts;

			public Material[] GrassOpacityMaterials;

			public bool HasGrassVisibilityTransition;

			public bool UsesGrassOpacityBuckets;

			public int VisibleCount;

			public ShadowCastingMode Cast;

			public Bounds Bounds;

			public float MaximumDistanceSq;

			public Mesh FarMesh;

			public int FarSubmesh;

			public float FarScreenHeight;

			public float LargestInstanceSize;

			public Camera LodCameraA;

			public Camera LodCameraB;

			public bool FarLodA;

			public bool FarLodB;

			public Bounds FootprintTestBounds;

			public Matrix4x4[] FootprintTestBoundsSource;
		}

		private sealed class BatchCell
		{
			public Bounds Bounds;

			public float MaximumDistanceSq;

			public int[] Batches;
		}

		private sealed class GrassFootprintBlocker
		{
			private readonly Behaviour owner;

			private readonly Vector2[] sortedCorners = new Vector2[8];

			private readonly Vector2[] hull = new Vector2[16];

			private Bounds localBounds;

			private Matrix4x4 lastLocalToWorld;

			private bool hasLastMatrix;

			private bool hasLocalBounds;

			private int hullCount;

			private float minimumX;

			private float maximumX;

			private float minimumZ;

			private float maximumZ;

			private float minimumY;

			private float maximumY;

			private readonly float visibilityCoreInset;

			private readonly float visibilityOuterFeather;

			private readonly float visibilityFullHideOutset;

			private bool isStatic;

			public int InstanceId
			{
				get
				{
					if (!(owner != null))
					{
						return 0;
					}
					return owner.GetInstanceID();
				}
			}

			public bool IsStatic
			{
				get
				{
					if (owner != null)
					{
						isStatic = owner is GrassFootprintOccluder grassFootprintOccluder && grassFootprintOccluder.IsStatic;
					}
					return isStatic;
				}
			}

			public bool IsUsable
			{
				get
				{
					if (owner != null && owner.isActiveAndEnabled)
					{
						return hasLocalBounds;
					}
					return false;
				}
			}

			public GrassFootprintBlocker(Behaviour configuredOwner)
			{
				owner = configuredOwner;
				if (!(owner == null))
				{
					GrassFootprintOccluder grassFootprintOccluder = owner as GrassFootprintOccluder;
					visibilityCoreInset = ((grassFootprintOccluder != null) ? grassFootprintOccluder.FullHideInset : 0.35f);
					visibilityOuterFeather = ((grassFootprintOccluder != null) ? grassFootprintOccluder.OuterFeather : 0.25f);
					visibilityFullHideOutset = ((grassFootprintOccluder != null) ? grassFootprintOccluder.FullHideOutset : 0f);
					hasLocalBounds = TryCalculateSolidLocalBounds(owner, out localBounds);
					if (hasLocalBounds)
					{
						RefreshWorldGeometry(force: true);
					}
				}
			}

			public GrassFootprintBlocker(Matrix4x4 localToWorld, Bounds configuredLocalBounds)
			{
				visibilityCoreInset = 0.35f;
				visibilityOuterFeather = 0.25f;
				visibilityFullHideOutset = 0f;
				localBounds = configuredLocalBounds;
				hasLocalBounds = true;
				BuildProjectedHull(localToWorld);
				lastLocalToWorld = localToWorld;
				hasLastMatrix = true;
			}

			public bool TryGetInfluenceBounds(out Bounds bounds)
			{
				if (!(minimumX <= maximumX) || !(minimumZ <= maximumZ) || !(minimumY <= maximumY))
				{
					bounds = default;
					return false;
				}
				float num = Mathf.Max(0.28f, Mathf.Max(0.001f, visibilityOuterFeather)) + 0.05f;
				float num2 = 0.6f;
				bounds = default;
				bounds.SetMinMax(new Vector3(minimumX - num, minimumY - num2, minimumZ - num), new Vector3(maximumX + num, maximumY + num2, maximumZ + num));
				return true;
			}

			public bool RefreshWorldGeometry()
			{
				return RefreshWorldGeometry(force: false);
			}

			public bool RefreshLocalBounds()
			{
				if (owner == null)
				{
					return false;
				}
				bool flag = TryCalculateSolidLocalBounds(owner, out var combined);
				bool num = flag != hasLocalBounds || (flag && !BoundsApproximatelyEqual(combined, localBounds));
				hasLocalBounds = flag;
				if (flag)
				{
					localBounds = combined;
				}
				if (num)
				{
					hasLastMatrix = false;
				}
				return num;
			}

			private bool RefreshWorldGeometry(bool force)
			{
				if (!IsUsable)
				{
					return false;
				}
				Matrix4x4 localToWorldMatrix = owner.transform.localToWorldMatrix;
				if (!force && hasLastMatrix && MatricesApproximatelyEqual(localToWorldMatrix, lastLocalToWorld))
				{
					return false;
				}
				BuildProjectedHull(localToWorldMatrix);
				lastLocalToWorld = localToWorldMatrix;
				hasLastMatrix = true;
				return true;
			}

			public bool Overlaps(Bounds batchBounds)
			{
				Vector3 min = batchBounds.min;
				Vector3 max = batchBounds.max;
				if (maximumX + 0.28f >= min.x && minimumX - 0.28f <= max.x && maximumZ + 0.28f >= min.z && minimumZ - 0.28f <= max.z && maximumY + 0.55f >= min.y)
				{
					return minimumY - 0.55f <= max.y;
				}
				return false;
			}

			public bool Contains(Vector3 worldPoint)
			{
				return Contains(worldPoint, 0.28f, 0.55f);
			}

			public bool Contains(Vector3 worldPoint, float padding, float groundContactTolerance)
			{
				padding = Mathf.Max(0f, padding);
				groundContactTolerance = Mathf.Max(0f, groundContactTolerance);
				if (worldPoint.x < minimumX - padding || worldPoint.x > maximumX + padding || worldPoint.z < minimumZ - padding || worldPoint.z > maximumZ + padding || worldPoint.y < minimumY - groundContactTolerance || worldPoint.y > maximumY + groundContactTolerance)
				{
					return false;
				}
				Vector2 vector = new Vector2(worldPoint.x, worldPoint.z);
				if (hullCount < 3)
				{
					return true;
				}
				bool flag = true;
				for (int i = 0; i < hullCount; i++)
				{
					Vector2 vector2 = hull[i];
					if (!(Cross(hull[(i + 1) % hullCount] - vector2, vector - vector2) >= -0.0001f))
					{
						flag = false;
						break;
					}
				}
				if (flag)
				{
					return true;
				}
				float num = padding * padding;
				for (int j = 0; j < hullCount; j++)
				{
					if (DistanceToSegmentSquared(vector, hull[j], hull[(j + 1) % hullCount]) <= num)
					{
						return true;
					}
				}
				return false;
			}

			public float EvaluateVisibility(Vector3 worldPoint)
			{
				return EvaluateVisibility(worldPoint, visibilityCoreInset, visibilityOuterFeather, 0.55f, visibilityFullHideOutset);
			}

			public float EvaluateVisibility(Vector3 worldPoint, float coreInset, float outerFeather, float groundContactTolerance, float fullHideOutset = 0f)
			{
				coreInset = Mathf.Max(0.001f, coreInset);
				outerFeather = Mathf.Max(0.001f, outerFeather);
				fullHideOutset = Mathf.Max(0f, fullHideOutset);
				groundContactTolerance = Mathf.Max(0f, groundContactTolerance);
				if (worldPoint.x < minimumX - outerFeather || worldPoint.x > maximumX + outerFeather || worldPoint.z < minimumZ - outerFeather || worldPoint.z > maximumZ + outerFeather || worldPoint.y < minimumY - groundContactTolerance || worldPoint.y > maximumY + groundContactTolerance)
				{
					return 1f;
				}
				Vector2 vector = new Vector2(worldPoint.x, worldPoint.z);
				if (hullCount < 3)
				{
					if (!Contains(worldPoint, outerFeather, groundContactTolerance))
					{
						return 1f;
					}
					return 0f;
				}
				bool flag = true;
				float num = float.PositiveInfinity;
				for (int i = 0; i < hullCount; i++)
				{
					Vector2 vector2 = hull[i];
					Vector2 vector3 = hull[(i + 1) % hullCount];
					if (Cross(vector3 - vector2, vector - vector2) < -0.0001f)
					{
						flag = false;
					}
					num = Mathf.Min(num, DistanceToSegmentSquared(vector, vector2, vector3));
				}
				float value = Mathf.Sqrt(num) * (flag ? (-1f) : 1f) - fullHideOutset;
				float num2 = Mathf.InverseLerp(0f - coreInset, outerFeather, value);
				return num2 * num2 * (3f - 2f * num2);
			}

			private void BuildProjectedHull(Matrix4x4 localToWorld)
			{
				if (owner is GrassFootprintOccluder { RoundFootprint: not false })
				{
					BuildRoundHull(localToWorld);
					return;
				}
				Vector3 min = localBounds.min;
				Vector3 max = localBounds.max;
				minimumX = (minimumZ = (minimumY = float.PositiveInfinity));
				maximumX = (maximumZ = (maximumY = float.NegativeInfinity));
				for (int i = 0; i < 8; i++)
				{
					Vector3 point = new Vector3(((i & 1) == 0) ? min.x : max.x, ((i & 2) == 0) ? min.y : max.y, ((i & 4) == 0) ? min.z : max.z);
					Vector3 vector = localToWorld.MultiplyPoint3x4(point);
					sortedCorners[i] = new Vector2(vector.x, vector.z);
					minimumX = Mathf.Min(minimumX, vector.x);
					maximumX = Mathf.Max(maximumX, vector.x);
					minimumZ = Mathf.Min(minimumZ, vector.z);
					maximumZ = Mathf.Max(maximumZ, vector.z);
					minimumY = Mathf.Min(minimumY, vector.y);
					maximumY = Mathf.Max(maximumY, vector.y);
				}
				for (int j = 1; j < sortedCorners.Length; j++)
				{
					Vector2 vector2 = sortedCorners[j];
					int num = j - 1;
					while (num >= 0 && ComesAfter(sortedCorners[num], vector2))
					{
						sortedCorners[num + 1] = sortedCorners[num];
						num--;
					}
					sortedCorners[num + 1] = vector2;
				}
				int num2 = 0;
				for (int k = 0; k < sortedCorners.Length; k++)
				{
					if (num2 <= 0 || !((sortedCorners[k] - sortedCorners[num2 - 1]).sqrMagnitude < 1E-06f))
					{
						sortedCorners[num2++] = sortedCorners[k];
					}
				}
				if (num2 <= 1)
				{
					hullCount = num2;
					if (num2 == 1)
					{
						hull[0] = sortedCorners[0];
					}
					return;
				}
				int num3 = 0;
				for (int l = 0; l < num2; l++)
				{
					while (num3 >= 2 && Cross(hull[num3 - 1] - hull[num3 - 2], sortedCorners[l] - hull[num3 - 1]) <= 0f)
					{
						num3--;
					}
					hull[num3++] = sortedCorners[l];
				}
				int num4 = num3;
				for (int num5 = num2 - 2; num5 >= 0; num5--)
				{
					while (num3 > num4 && Cross(hull[num3 - 1] - hull[num3 - 2], sortedCorners[num5] - hull[num3 - 1]) <= 0f)
					{
						num3--;
					}
					hull[num3++] = sortedCorners[num5];
				}
				hullCount = Mathf.Max(0, num3 - 1);
			}

			private void BuildRoundHull(Matrix4x4 localToWorld)
			{
				Vector3 center = localBounds.center;
				Vector3 extents = localBounds.extents;
				minimumX = (minimumZ = (minimumY = float.PositiveInfinity));
				maximumX = (maximumZ = (maximumY = float.NegativeInfinity));
				for (int i = 0; i < hull.Length; i++)
				{
					float f = (float)i * (MathF.PI * 2f / (float)hull.Length);
					Vector3 vector = localToWorld.MultiplyPoint3x4(new Vector3(center.x + extents.x * Mathf.Cos(f), center.y, center.z + extents.z * Mathf.Sin(f)));
					hull[i] = new Vector2(vector.x, vector.z);
					minimumX = Mathf.Min(minimumX, vector.x);
					maximumX = Mathf.Max(maximumX, vector.x);
					minimumZ = Mathf.Min(minimumZ, vector.z);
					maximumZ = Mathf.Max(maximumZ, vector.z);
				}
				for (int j = -1; j <= 1; j += 2)
				{
					float y = localToWorld.MultiplyPoint3x4(center + Vector3.up * (extents.y * (float)j)).y;
					minimumY = Mathf.Min(minimumY, y);
					maximumY = Mathf.Max(maximumY, y);
				}
				hullCount = hull.Length;
			}

			private static bool TryCalculateSolidLocalBounds(Behaviour body, out Bounds combined)
			{
				combined = default;
				if (body == null)
				{
					return false;
				}
				GrabbableBody grabbableBody = body as GrabbableBody;
				GrassFootprintOccluder grassFootprintOccluder = body as GrassFootprintOccluder;
				if (grassFootprintOccluder != null && grassFootprintOccluder.TryGetCustomLocalBounds(out combined))
				{
					return true;
				}
				Rigidbody rigidbody = ((grabbableBody != null) ? grabbableBody.Body : body.GetComponent<Rigidbody>());
				Matrix4x4 worldToLocalMatrix = body.transform.worldToLocalMatrix;
				Collider[] componentsInChildren = body.GetComponentsInChildren<Collider>(includeInactive: false);
				bool hasPoint = false;
				foreach (Collider collider in componentsInChildren)
				{
					if (collider == null || !collider.enabled || collider.isTrigger || collider is TerrainCollider)
					{
						continue;
					}
					if (grabbableBody != null)
					{
						if (collider.GetComponentInParent<GrabbableBody>() != grabbableBody)
						{
							continue;
						}
					}
					else if (grassFootprintOccluder != null && collider.GetComponentInParent<GrassFootprintOccluder>() != grassFootprintOccluder)
					{
						continue;
					}
					Rigidbody attachedRigidbody = collider.attachedRigidbody;
					if (!(attachedRigidbody != null) || !(attachedRigidbody != rigidbody))
					{
						if (TryGetColliderShapeBounds(collider, out var bounds))
						{
							Matrix4x4 transform = worldToLocalMatrix * collider.transform.localToWorldMatrix;
							EncapsulateTransformedBounds(bounds, transform, ref combined, ref hasPoint);
						}
						else
						{
							EncapsulateTransformedBounds(collider.bounds, worldToLocalMatrix, ref combined, ref hasPoint);
						}
					}
				}
				if (hasPoint && combined.size.x > 0.02f)
				{
					return combined.size.z > 0.02f;
				}
				return false;
			}

			private static bool TryGetColliderShapeBounds(Collider collider, out Bounds bounds)
			{
				if (!(collider is BoxCollider boxCollider))
				{
					if (!(collider is SphereCollider sphereCollider))
					{
						if (!(collider is CapsuleCollider capsuleCollider))
						{
							if (!(collider is MeshCollider meshCollider))
							{
								if (collider is CharacterController characterController)
								{
									Vector3 size = Vector3.one * (characterController.radius * 2f);
									size[1] = Mathf.Max(characterController.height, characterController.radius * 2f);
									bounds = new Bounds(characterController.center, size);
									return true;
								}
							}
							else if (meshCollider.sharedMesh != null)
							{
								bounds = meshCollider.sharedMesh.bounds;
								return true;
							}
							bounds = default;
							return false;
						}
						Vector3 size2 = Vector3.one * (capsuleCollider.radius * 2f);
						size2[capsuleCollider.direction] = Mathf.Max(capsuleCollider.height, capsuleCollider.radius * 2f);
						bounds = new Bounds(capsuleCollider.center, size2);
						return true;
					}
					bounds = new Bounds(sphereCollider.center, Vector3.one * (sphereCollider.radius * 2f));
					return true;
				}
				bounds = new Bounds(boxCollider.center, boxCollider.size);
				return true;
			}

			private static void EncapsulateTransformedBounds(Bounds source, Matrix4x4 transform, ref Bounds destination, ref bool hasPoint)
			{
				Vector3 min = source.min;
				Vector3 max = source.max;
				for (int i = 0; i < 8; i++)
				{
					Vector3 vector = transform.MultiplyPoint3x4(new Vector3(((i & 1) == 0) ? min.x : max.x, ((i & 2) == 0) ? min.y : max.y, ((i & 4) == 0) ? min.z : max.z));
					if (!hasPoint)
					{
						destination = new Bounds(vector, Vector3.zero);
						hasPoint = true;
					}
					else
					{
						destination.Encapsulate(vector);
					}
				}
			}

			private static bool ComesAfter(Vector2 left, Vector2 right)
			{
				if (!(left.x > right.x))
				{
					if (Mathf.Approximately(left.x, right.x))
					{
						return left.y > right.y;
					}
					return false;
				}
				return true;
			}

			private static float Cross(Vector2 left, Vector2 right)
			{
				return left.x * right.y - left.y * right.x;
			}

			private static float DistanceToSegmentSquared(Vector2 point, Vector2 start, Vector2 end)
			{
				Vector2 vector = end - start;
				float sqrMagnitude = vector.sqrMagnitude;
				if (sqrMagnitude <= 1E-06f)
				{
					return (point - start).sqrMagnitude;
				}
				float num = Mathf.Clamp01(Vector2.Dot(point - start, vector) / sqrMagnitude);
				return (point - (start + vector * num)).sqrMagnitude;
			}

			private static bool MatricesApproximatelyEqual(Matrix4x4 left, Matrix4x4 right)
			{
				for (int i = 0; i < 4; i++)
				{
					for (int j = 0; j < 4; j++)
					{
						if (Mathf.Abs(left[i, j] - right[i, j]) > 0.0005f)
						{
							return false;
						}
					}
				}
				return true;
			}

			private static bool BoundsApproximatelyEqual(Bounds left, Bounds right)
			{
				if ((left.center - right.center).sqrMagnitude <= 1E-06f)
				{
					return (left.size - right.size).sqrMagnitude <= 1E-06f;
				}
				return false;
			}
		}

		private readonly struct RendererTemplate
		{
			public readonly BatchKey Batch;

			public readonly Matrix4x4 RelativeMatrix;

			public RendererTemplate(BatchKey batch, Matrix4x4 relativeMatrix)
			{
				Batch = batch;
				RelativeMatrix = relativeMatrix;
			}
		}

		private sealed class InstanceSubmission
		{
			public readonly Matrix4x4[] Matrices = new Matrix4x4[511];

			public int Count;

			public Bounds Bounds;

			public int Append(Matrix4x4[] source, int start, int count, Bounds sourceBounds)
			{
				int num = Mathf.Min(count, Matrices.Length - Count);
				if (num <= 0)
				{
					return 0;
				}
				Array.Copy(source, start, Matrices, Count, num);
				if (Count == 0)
				{
					Bounds = sourceBounds;
				}
				else
				{
					Bounds.Encapsulate(sourceBounds);
				}
				Count += num;
				return num;
			}
		}

		internal readonly struct TreePiece
		{
			public readonly Mesh Mesh;

			public readonly int Submesh;

			public readonly Material Material;

			public readonly Matrix4x4 Relative;

			public readonly ShadowCastingMode Cast;

			public TreePiece(Mesh mesh, int submesh, Material material, Matrix4x4 relative, ShadowCastingMode cast)
			{
				Mesh = mesh;
				Submesh = submesh;
				Material = material;
				Relative = relative;
				Cast = cast;
			}
		}

		private static readonly ProfilerMarker GrassFootprintMarker = new ProfilerMarker("Needle.Nature.GrassFootprints");

		private static readonly ProfilerMarker NatureCullAndSubmitMarker = new ProfilerMarker("Needle.Nature.CullAndSubmit");

		private static readonly ProfilerMarker NatureVisibilityMarker = new ProfilerMarker("Needle.Nature.Visibility");

		private static readonly ProfilerMarker NatureFlushMarker = new ProfilerMarker("Needle.Nature.Flush");

		private const int MaximumInstancesPerDraw = 1023;

		private const float SpatialCellSize = 28f;

		private const float GrassFootprintPadding = 0.28f;

		private const float GrassFootprintCoreInset = 0.35f;

		private const float GrassFootprintOuterFeather = 0.25f;

		private const float GrassGroundContactTolerance = 0.55f;

		private const float GrassBlockerDiscoveryInterval = 0.45f;

		private const float GrassFootprintRefreshInterval = 0.12f;

		private const float GrassFadeOutResponseSeconds = 0.24f;

		private const float GrassFadeInResponseSeconds = 0.45f;

		private const float GrassVisibilityEpsilon = 0.004f;

		private const int GrassOpacityBucketCount = 12;

		private readonly List<DrawBatch> batches = new List<DrawBatch>();

		private const float BatchCellSize = 48f;

		private BatchCell[] batchCells = Array.Empty<BatchCell>();

		private int batchCellsVersion;

		private int batchCellsBuiltVersion = -1;

		private readonly List<int> visibleBatchScratch = new List<int>(1024);

		private readonly Dictionary<Material, Material> tunedMaterialsBySource = new Dictionary<Material, Material>();

		private readonly Dictionary<Material, Material[]> grassOpacityMaterialsByBase = new Dictionary<Material, Material[]>();

		private readonly List<Material> runtimeNatureMaterials = new List<Material>();

		private readonly Plane[] frustumPlanes = new Plane[6];

		private readonly Plane[] marketingFrustumPlanes = new Plane[6];

		private readonly List<GrassFootprintBlocker> grassFootprintBlockers = new List<GrassFootprintBlocker>();

		private readonly HashSet<int> discoveredGrassBlockerIds = new HashSet<int>();

		private const int MaximumGrassFootprintDirtyRegions = 256;

		private readonly List<Bounds> grassFootprintDirtyRegions = new List<Bounds>();

		private readonly List<GrassFootprintBlocker> relevantGrassBlockers = new List<GrassFootprintBlocker>();

		private readonly List<GrassFootprintBlocker> relevantStaticGrassBlockers = new List<GrassFootprintBlocker>();

		private readonly List<Bounds> grassStaticDirtyRegions = new List<Bounds>();

		private readonly Dictionary<int, GrassFootprintBlocker> grassBlockersById = new Dictionary<int, GrassFootprintBlocker>();

		private bool grassFootprintFullPassPending = true;

		[SerializeField]
		[HideInInspector]
		private ProceduralNatureBakeData bakedData;

		private GameObject[] transientPrefabs = Array.Empty<GameObject>();

		private ProceduralNaturePlacement[] transientPlacements = Array.Empty<ProceduralNaturePlacement>();

		private Color transientGroundColor = new Color(0.4f, 0.45f, 0.32f, 1f);

		private bool transientHasGroundColor;

		private bool transientGrass;

		private bool masksGrassUnderGameplayProps;

		private float nextGrassBlockerDiscoveryAt;

		private float nextGrassFootprintRefreshAt;

		private const float MaximumShadowSweep = 45f;

		internal static bool ShadowAwareCulling = true;

		private Bounds[] grassFootprintCellBounds = Array.Empty<Bounds>();

		private int grassFootprintCellBoundsVersion = -1;

		private const int MaximumInstancesPerSubmission = 511;

		private const float ShadowSubmissionCellSize = 56f;

		private readonly Dictionary<SpatialBatchKey, InstanceSubmission> submissionsByState = new Dictionary<SpatialBatchKey, InstanceSubmission>();

		private readonly Plane[] captureFrustumPlanes = new Plane[6];

		private float maximumDrawDistance;

		public ProceduralNatureBakeData BakedData => bakedData;

		public bool RepresentsGrass
		{
			get
			{
				if (!(bakedData != null))
				{
					return transientGrass;
				}
				return bakedData.Grass;
			}
		}

		public IReadOnlyList<GameObject> CurrentPrefabs
		{
			get
			{
				if (!(bakedData != null))
				{
					return transientPrefabs;
				}
				return bakedData.Prefabs;
			}
		}

		public IReadOnlyList<ProceduralNaturePlacement> CurrentPlacements
		{
			get
			{
				if (!(bakedData != null))
				{
					return transientPlacements;
				}
				return bakedData.Placements;
			}
		}

		public float MaximumDrawDistance
		{
			get
			{
				if (!(maximumDrawDistance > 0f))
				{
					if (!RepresentsGrass)
					{
						return 175f;
					}
					return 125f;
				}
				return maximumDrawDistance;
			}
		}

		private void EnsureBatchCells()
		{
			if (batchCellsBuiltVersion == batchCellsVersion && batchCells.Length != 0 == batches.Count > 0)
			{
				return;
			}
			batchCellsBuiltVersion = batchCellsVersion;
			Dictionary<Vector2Int, List<int>> dictionary = new Dictionary<Vector2Int, List<int>>();
			for (int i = 0; i < batches.Count; i++)
			{
				Vector3 center = batches[i].Bounds.center;
				Vector2Int key = new Vector2Int(Mathf.FloorToInt(center.x / 48f), Mathf.FloorToInt(center.z / 48f));
				if (!dictionary.TryGetValue(key, out var value))
				{
					dictionary.Add(key, value = new List<int>());
				}
				value.Add(i);
			}
			batchCells = new BatchCell[dictionary.Count];
			int num = 0;
			foreach (List<int> value2 in dictionary.Values)
			{
				BatchCell batchCell = new BatchCell
				{
					Batches = value2.ToArray(),
					Bounds = batches[value2[0]].Bounds
				};
				foreach (int item in value2)
				{
					batchCell.Bounds.Encapsulate(batches[item].Bounds);
					batchCell.MaximumDistanceSq = Mathf.Max(batchCell.MaximumDistanceSq, batches[item].MaximumDistanceSq);
				}
				batchCells[num++] = batchCell;
			}
		}

		public void Configure(IReadOnlyList<GameObject> prefabs, IReadOnlyList<ProceduralNaturePlacement> placements, float footprintSize, float verticalSize, ProceduralBiomeProfile biome, bool grass)
		{
			ProceduralNatureBakeData proceduralNatureBakeData = bakedData;
			bakedData = null;
			transientPrefabs = CopyToArray(prefabs);
			transientPlacements = CopyToArray(placements);
			transientGroundColor = ((proceduralNatureBakeData != null && proceduralNatureBakeData.HasBiomeGroundColor) ? proceduralNatureBakeData.BiomeGroundColor : (biome?.GroundColor ?? new Color(0.4f, 0.45f, 0.32f, 1f)));
			transientHasGroundColor = ((proceduralNatureBakeData != null) ? proceduralNatureBakeData.HasBiomeGroundColor : (biome != null));
			transientGrass = grass;
			RebuildBatches(transientPrefabs, transientPlacements, transientGroundColor, transientHasGroundColor, grass);
		}

		public void CopyRuntimeConfigurationTo(ProceduralNatureBakeData destination)
		{
			if (destination == null)
			{
				throw new ArgumentNullException("destination");
			}
			destination.Configure(transientPrefabs, transientPlacements, transientGroundColor, transientHasGroundColor, transientGrass);
		}

		public void UseBakedData(ProceduralNatureBakeData configuredData)
		{
			if (configuredData == null)
			{
				throw new ArgumentNullException("configuredData");
			}
			bakedData = configuredData;
			transientPrefabs = Array.Empty<GameObject>();
			transientPlacements = Array.Empty<ProceduralNaturePlacement>();
			RebuildFromBakedData();
		}

		private void OnEnable()
		{
			if (bakedData != null && batches.Count == 0)
			{
				RebuildFromBakedData();
			}
		}

		private void OnDisable()
		{
			ClearBatches();
		}

		private void OnDestroy()
		{
			ClearBatches();
		}

		private void RebuildFromBakedData()
		{
			if (!(bakedData == null))
			{
				RebuildBatches(bakedData.Prefabs, bakedData.Placements, bakedData.BiomeGroundColor, bakedData.HasBiomeGroundColor, bakedData.Grass);
			}
		}

		private void RebuildBatches(IReadOnlyList<GameObject> prefabs, IReadOnlyList<ProceduralNaturePlacement> placements, Color biomeGroundColor, bool hasBiomeGroundColor, bool grass)
		{
			ClearBatches();
			masksGrassUnderGameplayProps = grass;
			Dictionary<SpatialBatchKey, List<Matrix4x4>> dictionary = new Dictionary<SpatialBatchKey, List<Matrix4x4>>();
			var templatesByPrefab = new Dictionary<(GameObject, int), RendererTemplate[]>();
			for (int i = 0; i < placements.Count; i++)
			{
				ProceduralNaturePlacement proceduralNaturePlacement = placements[i];
				if (proceduralNaturePlacement.PrefabIndex < 0 || proceduralNaturePlacement.PrefabIndex >= prefabs.Count)
				{
					continue;
				}
				GameObject gameObject = prefabs[proceduralNaturePlacement.PrefabIndex];
				if (!(gameObject == null))
				{
					Matrix4x4 placementMatrix = Matrix4x4.TRS(proceduralNaturePlacement.Position, proceduralNaturePlacement.Rotation, proceduralNaturePlacement.Scale);
					int variant = !grass && RecoveryArt.Ready && RecoveryWinter.Applies(this.gameObject.scene) ? RecoveryWinterTrees.VariantAt(proceduralNaturePlacement.Position) : -1;
                    var key = (gameObject, variant);
                    if (!templatesByPrefab.TryGetValue(key, out var value))
					{
						value = BuildRendererTemplates(gameObject, grass, variant);
						templatesByPrefab.Add(key, value);
					}
					for (int j = 0; j < value.Length; j++)
					{
						AccumulateRenderer(dictionary, value[j], placementMatrix);
					}
				}
			}
			foreach (KeyValuePair<SpatialBatchKey, List<Matrix4x4>> item in dictionary)
			{
				for (int k = 0; k < item.Value.Count; k += 1023)
				{
					int num = Mathf.Min(1023, item.Value.Count - k);
					Matrix4x4[] array = new Matrix4x4[num];
					item.Value.CopyTo(k, array, 0, num);
					Material orCreateTunedMaterial = GetOrCreateTunedMaterial(item.Key.Batch.Material, biomeGroundColor, hasBiomeGroundColor, grass);
					batchCellsVersion++;
					batches.Add(new DrawBatch
					{
						Mesh = item.Key.Batch.Mesh,
						Submesh = item.Key.Batch.Submesh,
						Material = orCreateTunedMaterial,
						Matrices = array,
						OriginalMatrices = array,
						VisibleCount = array.Length,
						Cast = item.Key.Batch.Cast,
						Bounds = CalculateWorldBounds(item.Key.Batch.Mesh, array),
						FarMesh = item.Key.Batch.FarMesh,
						FarSubmesh = item.Key.Batch.FarSubmesh,
						FarScreenHeight = item.Key.Batch.FarScreenHeight,
						LargestInstanceSize = ((item.Key.Batch.FarMesh != null) ? CalculateLargestInstanceSize(item.Key.Batch.Mesh, array) : 0f),
						MaximumDistanceSq = MaximumDrawDistance * MaximumDrawDistance
					});
					if (item.Key.Batch.FarMesh != null)
					{
						batches[batches.Count - 1].Bounds.Encapsulate(CalculateWorldBounds(item.Key.Batch.FarMesh, array));
					}
				}
			}
		}

		private Material GetOrCreateTunedMaterial(Material source, Color biomeGroundColor, bool hasBiomeGroundColor, bool grass)
		{
			if (source == null)
			{
				return null;
			}
			if (tunedMaterialsBySource.TryGetValue(source, out var value) && value != null)
			{
				return value;
			}
			Material material = new Material(source)
			{
				enableInstancing = true,
				hideFlags = HideFlags.DontSave,
				name = source.name + " (Procedural Nature)"
			};
			TuneMaterial(material, biomeGroundColor, hasBiomeGroundColor, grass);
			if (grass || material.shader.name == "BK/Grass")
			{
				material.SetShaderPassEnabled("DepthNormals", enabled: false);
				material.SetShaderPassEnabled("DepthOnly", enabled: false);
			}
			tunedMaterialsBySource[source] = material;
			runtimeNatureMaterials.Add(material);
			return material;
		}

		private static GameObject[] CopyToArray(IReadOnlyList<GameObject> source)
		{
			if (source == null || source.Count == 0)
			{
				return Array.Empty<GameObject>();
			}
			GameObject[] array = new GameObject[source.Count];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = source[i];
			}
			return array;
		}

		private static ProceduralNaturePlacement[] CopyToArray(IReadOnlyList<ProceduralNaturePlacement> source)
		{
			if (source == null || source.Count == 0)
			{
				return Array.Empty<ProceduralNaturePlacement>();
			}
			ProceduralNaturePlacement[] array = new ProceduralNaturePlacement[source.Count];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = source[i];
			}
			return array;
		}

		private void ClearBatches()
		{
			submissionsByState.Clear();
			for (int i = 0; i < runtimeNatureMaterials.Count; i++)
			{
				Material material = runtimeNatureMaterials[i];
				if (!(material == null))
				{
					if (Application.isPlaying)
					{
						UnityEngine.Object.Destroy(material);
					}
					else
					{
						UnityEngine.Object.DestroyImmediate(material);
					}
				}
			}
			runtimeNatureMaterials.Clear();
			tunedMaterialsBySource.Clear();
			grassOpacityMaterialsByBase.Clear();
			batches.Clear();
			batchCellsVersion++;
			grassFootprintBlockers.Clear();
			discoveredGrassBlockerIds.Clear();
			grassFootprintDirtyRegions.Clear();
			grassFootprintFullPassPending = true;
		}

		private static void TuneMaterial(Material material, Color biomeGroundColor, bool hasBiomeGroundColor, bool grass)
		{
			if (material == null)
			{
				return;
			}
			material.enableInstancing = true;
			string text = ((material.shader != null) ? material.shader.name : string.Empty);
			bool flag = material.name.IndexOf("Trunk", StringComparison.OrdinalIgnoreCase) >= 0 || material.name.IndexOf("Branch", StringComparison.OrdinalIgnoreCase) >= 0;
			if (text.StartsWith("BK/", StringComparison.Ordinal))
			{
				if (material.HasProperty("_SmoothnessPower"))
				{
					material.SetFloat("_SmoothnessPower", Mathf.Min(material.GetFloat("_SmoothnessPower"), 0.2f));
				}
				if (material.HasProperty("_NormalPower"))
				{
					material.SetFloat("_NormalPower", Mathf.Min(material.GetFloat("_NormalPower"), grass ? 0.32f : 0.48f));
				}
				if (material.HasProperty("_WindMultiplier"))
				{
					material.SetFloat("_WindMultiplier", material.GetFloat("_WindMultiplier") * (grass ? 0.5f : 0.35f));
				}
				if (material.HasProperty("_MicroWindMultiplier"))
				{
					material.SetFloat("_MicroWindMultiplier", material.GetFloat("_MicroWindMultiplier") * 0.5f);
				}
				if (material.HasProperty("_TrunkWindAmplitude"))
				{
					material.SetFloat("_TrunkWindAmplitude", material.GetFloat("_TrunkWindAmplitude") * 0.4f);
				}
				if (material.HasProperty("_WindAmplitude"))
				{
					material.SetFloat("_WindAmplitude", material.GetFloat("_WindAmplitude") * 0.4f);
				}
				if (material.HasProperty("_ColorVariationPower"))
				{
					material.SetFloat("_ColorVariationPower", Mathf.Min(material.GetFloat("_ColorVariationPower"), 0.18f));
				}
				if (material.HasProperty("_TransAmbient"))
				{
					material.SetFloat("_TransAmbient", grass ? 0.35f : 0.44f);
				}
				if (material.HasProperty("_TransShadow"))
				{
					material.SetFloat("_TransShadow", grass ? 0.44f : 0.5f);
				}
				if ((material.HasProperty("_Color01") && material.HasProperty("_Color02")) & grass)
				{
					Color color = (hasBiomeGroundColor ? biomeGroundColor : new Color(0.4f, 0.45f, 0.32f, 1f));
					material.SetColor("_Color01", Color.Lerp(new Color(0.36f, 0.46f, 0.31f, 1f), color, 0.55f));
					material.SetColor("_Color02", Color.Lerp(new Color(0.32f, 0.41f, 0.31f, 1f), color * 0.92f, 0.55f));
				}
				if (material.HasProperty("_Opacity") & grass)
				{
					material.SetFloat("_Opacity", Mathf.Min(material.GetFloat("_Opacity"), 0.9f));
				}
				bool winterCanopy = material.name.Contains("(Winter canopy snow)");
                if (!winterCanopy && material.HasProperty("_MainColor") && !grass && !flag)
				{
					material.SetColor("_MainColor", new Color(0.41f, 0.53f, 0.37f, 1f));
				}
				if (!winterCanopy && material.HasProperty("_GradientColor") && !grass && !flag)
				{
					material.SetColor("_GradientColor", new Color(0.32f, 0.47f, 0.4f, 1f));
				}
				if (!winterCanopy && material.HasProperty("_ColorVariation") && !grass && !flag)
				{
					material.SetColor("_ColorVariation", new Color(0.25f, 0.39f, 0.37f, 1f));
				}
				if (material.HasProperty("_Color") & flag)
				{
					material.SetColor("_Color", new Color(0.62f, 0.48f, 0.34f, 1f));
				}
				if (material.HasProperty("_2ndColor") & flag)
				{
					material.SetColor("_2ndColor", new Color(0.48f, 0.34f, 0.23f, 1f));
				}
			}
			bool flag2 = grass && material.name.IndexOf("Snow", StringComparison.OrdinalIgnoreCase) >= 0;
			if (((hasBiomeGroundColor && material.HasProperty("_Color")) & grass) && !flag2)
			{
				Color color2 = material.GetColor("_Color");
				Color a = Color.Lerp(color2, new Color(0.42f, 0.58f, 0.32f, color2.a), 0.2f);
				material.SetColor("_Color", Color.Lerp(a, biomeGroundColor, 0.45f));
			}
			if ((hasBiomeGroundColor & grass) && !flag2 && !text.StartsWith("BK/", StringComparison.Ordinal) && material.HasProperty("_BaseColor"))
			{
				Color color3 = material.GetColor("_BaseColor");
				Color a2 = Color.Lerp(color3, new Color(0.42f, 0.58f, 0.32f, color3.a), 0.2f);
				material.SetColor("_BaseColor", Color.Lerp(a2, biomeGroundColor, 0.45f));
			}
		}

		internal Camera MenuVisibilityCamera { get; set; }

		private void LateUpdate()
		{
			StormForest.Tick();
            if (!SystemInfo.supportsInstancing)
			{
				return;
			}
			using (GrassFootprintMarker.Auto())
			{
				RefreshGrassFootprintMask();
			}
			AnimateGrassFootprintFade(Time.unscaledDeltaTime);
			using (NatureCullAndSubmitMarker.Auto())
			{
				Camera camera = MenuVisibilityCamera ? MenuVisibilityCamera : Camera.main;
				Camera camera2 = null;
				if (FilmCameraController.TryGetEnvironmentVisibilityCamera(out var visibilityCamera))
				{
					if (camera == null)
					{
						camera = visibilityCamera;
					}
					else if (visibilityCamera != camera)
					{
						camera2 = visibilityCamera;
					}
				}
				if (camera != null)
				{
					GeometryUtility.CalculateFrustumPlanes(camera, frustumPlanes);
				}
				if (camera2 != null)
				{
					GeometryUtility.CalculateFrustumPlanes(camera2, marketingFrustumPlanes);
				}
				DrawVisibleNature(camera, frustumPlanes);
				DrawVisibleNature(camera2, marketingFrustumPlanes);
				Camera launchCamera = RecoveryYeetCannon.NatureVisibilityCamera;
				if (launchCamera != null && launchCamera != camera && launchCamera != camera2)
				{
					GeometryUtility.CalculateFrustumPlanes(launchCamera, marketingFrustumPlanes);
					DrawVisibleNature(launchCamera, marketingFrustumPlanes);
				}
			}
		}

		private void DrawVisibleNature(Camera camera, Plane[] planes)
		{
			if (camera == null)
			{
				return;
			}
			using (NatureVisibilityMarker.Auto())
			{
				EnsureBatchCells();
				Vector3 position = camera.transform.position;
				Vector3 sun = ShadowSweepDirection();
				visibleBatchScratch.Clear();
				BatchCell[] array = batchCells;
				foreach (BatchCell batchCell in array)
				{
					if (batchCell.Bounds.SqrDistance(position) > batchCell.MaximumDistanceSq || !InViewOrShadow(planes, batchCell.Bounds, sun, castsShadows: true))
					{
						continue;
					}
					int[] array2 = batchCell.Batches;
					foreach (int num in array2)
					{
						DrawBatch drawBatch = batches[num];
						if (drawBatch.VisibleCount > 0 && IsVisibleFromCamera(drawBatch, camera, planes, sun))
						{
							visibleBatchScratch.Add(num);
						}
					}
				}
				visibleBatchScratch.Sort();
				foreach (int item in visibleBatchScratch)
				{
					DrawBatch batch = batches[item];
					DrawNatureBatchForCamera(batch, camera);
				}
			}
			using (NatureFlushMarker.Auto())
			{
				FlushNatureSubmissions(camera);
			}
		}

		private void DrawNatureBatchForCamera(DrawBatch batch, Camera targetCamera)
		{
			if (batch == null || targetCamera == null)
			{
				return;
			}
			if (batch.UsesGrassOpacityBuckets && batch.GrassOpacityCounts != null)
			{
				for (int i = 1; i < 12; i++)
				{
					int num = batch.GrassOpacityCounts[i];
					if (num > 0)
					{
						object obj;
						if (i != 11)
						{
							Material[] grassOpacityMaterials = batch.GrassOpacityMaterials;
							obj = ((grassOpacityMaterials != null) ? grassOpacityMaterials[i] : null);
						}
						else
						{
							obj = batch.Material;
						}
						Material material = (Material)obj;
						if (!(material == null))
						{
							DrawNatureBatch(batch, material, batch.GrassOpacityMatrices[i], num, targetCamera);
						}
					}
				}
			}
			else
			{
				DrawNatureBatch(batch, batch.Material, batch.Matrices, batch.VisibleCount, targetCamera);
			}
		}

		private static bool IsVisibleFromCamera(DrawBatch batch, Camera camera, Plane[] cameraFrustumPlanes, Vector3 sun = default(Vector3))
		{
			if (camera != null && batch.Bounds.SqrDistance(camera.transform.position) <= batch.MaximumDistanceSq)
			{
				return InViewOrShadow(cameraFrustumPlanes, batch.Bounds, sun, batch.Cast != ShadowCastingMode.Off);
			}
			return false;
		}

		private static Vector3 ShadowSweepDirection()
		{
			Light sun = RenderSettings.sun;
			if (sun == null || !sun.isActiveAndEnabled || sun.shadows == LightShadows.None || QualitySettings.shadows == ShadowQuality.Disable)
			{
				return Vector3.zero;
			}
			Vector3 forward = sun.transform.forward;
			if (!(forward.y < -0.05f))
			{
				return Vector3.zero;
			}
			return forward;
		}

		private static bool InViewOrShadow(Plane[] planes, Bounds bounds, Vector3 sun, bool castsShadows)
		{
			if (StormForest.Active) bounds.Expand(42f);
            if (GeometryUtility.TestPlanesAABB(planes, bounds))
			{
				return true;
			}
			if (!castsShadows || sun == Vector3.zero || !ShadowAwareCulling)
			{
				return false;
			}
			Vector3 vector = sun * Mathf.Min(45f, bounds.size.y / Mathf.Max(0.2f, 0f - sun.y));
			Bounds bounds2 = bounds;
			bounds2.Encapsulate(bounds.min + vector);
			bounds2.Encapsulate(bounds.max + vector);
			return GeometryUtility.TestPlanesAABB(planes, bounds2);
		}

		private Matrix4x4[] hayPullBouncingTrees;

		private void DrawNatureBatch(DrawBatch batch, Material material, Matrix4x4[] matrices, int count, Camera targetCamera = null)
		{
			if (batch != null && !(material == null) && matrices != null && count > 0)
			{
				float bounce = batch.Mesh != null && batch.Mesh.bounds.size.y >= 2.5f &&
					batch.GrassVisibility == null ? HayPullFeel.TreeBounce(batch.Bounds.center) : 0f;
				bool storm = !RepresentsGrass && StormForest.Active;
                if (storm || bounce > .0001f)
				{
					if (hayPullBouncingTrees == null || hayPullBouncingTrees.Length < count)
						hayPullBouncingTrees = new Matrix4x4[count];
					for (int i = 0; i < count; i++)
					{
						Matrix4x4 tree = matrices[i];
						if(storm) tree = StormForest.Pose(tree);
                        else tree.m13 += bounce;
						hayPullBouncingTrees[i] = tree;
					}
					matrices = hayPullBouncingTrees;
				}
				QueueNatureSubmission(batch, material, matrices, count, targetCamera);
			}
		}

		private void RefreshGrassFootprintMask()
		{
			if (!masksGrassUnderGameplayProps || !Application.isPlaying)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime < nextGrassFootprintRefreshAt)
			{
				return;
			}
			nextGrassFootprintRefreshAt = unscaledTime + 0.12f;
			bool flag = false;
			if (unscaledTime >= nextGrassBlockerDiscoveryAt)
			{
				nextGrassBlockerDiscoveryAt = unscaledTime + 0.45f;
				flag |= RefreshGrassBlockerRoster();
			}
			for (int num = grassFootprintBlockers.Count - 1; num >= 0; num--)
			{
				GrassFootprintBlocker grassFootprintBlocker = grassFootprintBlockers[num];
				bool flag2 = grassFootprintBlocker.TryGetInfluenceBounds(out var bounds);
				if (!grassFootprintBlocker.IsUsable)
				{
					grassFootprintBlockers.RemoveAt(num);
					if (flag2)
					{
						MarkGrassFootprintDirty(bounds, grassFootprintBlocker.IsStatic);
					}
					else
					{
						grassFootprintFullPassPending = true;
					}
					flag = true;
				}
				else if (grassFootprintBlocker.RefreshWorldGeometry())
				{
					flag = true;
					if (flag2)
					{
						MarkGrassFootprintDirty(bounds, grassFootprintBlocker.IsStatic);
					}
					else
					{
						grassFootprintFullPassPending = true;
					}
					if (grassFootprintBlocker.TryGetInfluenceBounds(out var bounds2))
					{
						MarkGrassFootprintDirty(bounds2, grassFootprintBlocker.IsStatic);
					}
				}
			}
			if (flag)
			{
				ApplyGrassFootprintMask();
			}
		}

		private bool RefreshGrassBlockerRoster()
		{
			discoveredGrassBlockerIds.Clear();
			grassBlockersById.Clear();
			foreach (GrassFootprintBlocker grassFootprintBlocker2 in grassFootprintBlockers)
			{
				if (grassFootprintBlocker2.InstanceId != 0)
				{
					grassBlockersById[grassFootprintBlocker2.InstanceId] = grassFootprintBlocker2;
				}
			}
			bool flag = false;
			foreach (Behaviour item in GrassFootprintRegistry.Active)
			{
				if (!(item == null) && item.isActiveAndEnabled && (item is GrassFootprintOccluder { IsStatic: not false } || !(item.GetComponentInParent<PhysicsPlayerController>() != null)))
				{
					flag |= TrackGrassFootprintOwner(item);
				}
			}
			for (int num = grassFootprintBlockers.Count - 1; num >= 0; num--)
			{
				GrassFootprintBlocker grassFootprintBlocker = grassFootprintBlockers[num];
				if (!grassFootprintBlocker.IsUsable || !discoveredGrassBlockerIds.Contains(grassFootprintBlocker.InstanceId))
				{
					if (grassFootprintBlocker.TryGetInfluenceBounds(out var bounds))
					{
						MarkGrassFootprintDirty(bounds, grassFootprintBlocker.IsStatic);
					}
					else
					{
						grassFootprintFullPassPending = true;
					}
					grassFootprintBlockers.RemoveAt(num);
					flag = true;
				}
			}
			return flag;
		}

		private bool TrackGrassFootprintOwner(Behaviour owner)
		{
			if (owner == null || !owner.isActiveAndEnabled)
			{
				return false;
			}
			int instanceID = owner.GetInstanceID();
			discoveredGrassBlockerIds.Add(instanceID);
			if (grassBlockersById.TryGetValue(instanceID, out var value))
			{
				bool isStatic = value.IsStatic;
				bool flag = value.RefreshLocalBounds();
				bool flag2 = isStatic != value.IsStatic;
				if ((flag | flag2) && value.TryGetInfluenceBounds(out var bounds))
				{
					MarkGrassFootprintDirty(bounds, staticBlocker: true);
				}
				return flag | flag2;
			}
			GrassFootprintBlocker grassFootprintBlocker = new GrassFootprintBlocker(owner);
			if (!grassFootprintBlocker.IsUsable)
			{
				return false;
			}
			grassFootprintBlockers.Add(grassFootprintBlocker);
			grassBlockersById[instanceID] = grassFootprintBlocker;
			if (grassFootprintBlocker.TryGetInfluenceBounds(out var bounds2))
			{
				MarkGrassFootprintDirty(bounds2, grassFootprintBlocker.IsStatic);
			}
			else
			{
				grassFootprintFullPassPending = true;
			}
			return true;
		}

		private void MarkGrassFootprintDirty(Bounds region, bool staticBlocker = false)
		{
			if (grassFootprintDirtyRegions.Count >= 256)
			{
				grassFootprintFullPassPending = true;
				return;
			}
			grassFootprintDirtyRegions.Add(region);
			if (staticBlocker)
			{
				grassStaticDirtyRegions.Add(region);
			}
		}

		private bool TouchesGrassStaticDirtyRegion(Bounds test)
		{
			for (int i = 0; i < grassStaticDirtyRegions.Count; i++)
			{
				if (grassStaticDirtyRegions[i].Intersects(test))
				{
					return true;
				}
			}
			return false;
		}

		private bool TouchesGrassFootprintDirtyRegion(Bounds test)
		{
			for (int i = 0; i < grassFootprintDirtyRegions.Count; i++)
			{
				if (grassFootprintDirtyRegions[i].Intersects(test))
				{
					return true;
				}
			}
			return false;
		}

		private static Bounds GrassFootprintTestBounds(DrawBatch batch)
		{
			if (batch.FootprintTestBoundsSource == batch.OriginalMatrices)
			{
				return batch.FootprintTestBounds;
			}
			Bounds bounds = batch.Bounds;
			Matrix4x4[] originalMatrices = batch.OriginalMatrices;
			if (originalMatrices != null && originalMatrices.Length != 0)
			{
				float num = float.PositiveInfinity;
				float num2 = float.PositiveInfinity;
				float num3 = float.PositiveInfinity;
				float num4 = float.NegativeInfinity;
				float num5 = float.NegativeInfinity;
				float num6 = float.NegativeInfinity;
				for (int i = 0; i < originalMatrices.Length; i++)
				{
					float m = originalMatrices[i].m03;
					float m2 = originalMatrices[i].m13;
					float m3 = originalMatrices[i].m23;
					if (m < num)
					{
						num = m;
					}
					if (m > num4)
					{
						num4 = m;
					}
					if (m2 < num2)
					{
						num2 = m2;
					}
					if (m2 > num5)
					{
						num5 = m2;
					}
					if (m3 < num3)
					{
						num3 = m3;
					}
					if (m3 > num6)
					{
						num6 = m3;
					}
				}
				if (num <= num4 && num2 <= num5 && num3 <= num6)
				{
					bounds.Encapsulate(new Vector3(num, num2, num3));
					bounds.Encapsulate(new Vector3(num4, num5, num6));
				}
			}
			batch.FootprintTestBounds = bounds;
			batch.FootprintTestBoundsSource = originalMatrices;
			return bounds;
		}

		private void ApplyGrassFootprintMask()
		{
			bool flag = grassFootprintFullPassPending;
			grassFootprintFullPassPending = false;
			if (!flag && grassFootprintDirtyRegions.Count == 0)
			{
				return;
			}
			if (flag)
			{
				for (int i = 0; i < batches.Count; i++)
				{
					ApplyGrassFootprintMask(batches[i], staticDirty: true);
				}
				EnsureBatchCells();
				EnsureGrassFootprintCellBounds();
			}
			else
			{
				EnsureBatchCells();
				EnsureGrassFootprintCellBounds();
				for (int j = 0; j < batchCells.Length; j++)
				{
					if (!TouchesGrassFootprintDirtyRegion(grassFootprintCellBounds[j]))
					{
						continue;
					}
					int[] array = batchCells[j].Batches;
					for (int k = 0; k < array.Length; k++)
					{
						DrawBatch batch = batches[array[k]];
						Bounds test = GrassFootprintTestBounds(batch);
						if (TouchesGrassFootprintDirtyRegion(test))
						{
							ApplyGrassFootprintMask(batch, TouchesGrassStaticDirtyRegion(test));
						}
					}
				}
			}
			relevantGrassBlockers.Clear();
			relevantStaticGrassBlockers.Clear();
			grassFootprintDirtyRegions.Clear();
			grassStaticDirtyRegions.Clear();
		}

		private void EnsureGrassFootprintCellBounds()
		{
			if (grassFootprintCellBoundsVersion == batchCellsBuiltVersion && grassFootprintCellBounds.Length == batchCells.Length)
			{
				return;
			}
			grassFootprintCellBoundsVersion = batchCellsBuiltVersion;
			grassFootprintCellBounds = new Bounds[batchCells.Length];
			for (int i = 0; i < batchCells.Length; i++)
			{
				int[] array = batchCells[i].Batches;
				Bounds bounds = GrassFootprintTestBounds(batches[array[0]]);
				for (int j = 1; j < array.Length; j++)
				{
					bounds.Encapsulate(GrassFootprintTestBounds(batches[array[j]]));
				}
				grassFootprintCellBounds[i] = bounds;
			}
		}

		private void ApplyGrassFootprintMask(DrawBatch batch, bool staticDirty)
		{
			bool flag = false;
			for (int i = 0; i < grassFootprintBlockers.Count; i++)
			{
				if (grassFootprintBlockers[i].Overlaps(batch.Bounds))
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				batch.GrassStaticValid = false;
				if (batch.GrassTargetVisibility == null)
				{
					return;
				}
				bool flag2 = false;
				for (int j = 0; j < batch.GrassTargetVisibility.Length; j++)
				{
					batch.GrassTargetVisibility[j] = 1f;
					if (batch.GrassVisibility[j] < 0.996f)
					{
						flag2 = true;
					}
				}
				batch.HasGrassVisibilityTransition |= flag2;
				return;
			}
			EnsureGrassFadeBuffers(batch);
			Bounds bounds = GrassFootprintTestBounds(batch);
			relevantGrassBlockers.Clear();
			relevantStaticGrassBlockers.Clear();
			for (int k = 0; k < grassFootprintBlockers.Count; k++)
			{
				GrassFootprintBlocker grassFootprintBlocker = grassFootprintBlockers[k];
				if (!grassFootprintBlocker.TryGetInfluenceBounds(out var bounds2) || bounds2.Intersects(bounds))
				{
					(grassFootprintBlocker.IsStatic ? relevantStaticGrassBlockers : relevantGrassBlockers).Add(grassFootprintBlocker);
				}
			}
			int num = batch.OriginalMatrices.Length;
			if (batch.GrassStaticVisibility == null || batch.GrassStaticVisibility.Length != num)
			{
				batch.GrassStaticVisibility = new float[num];
				batch.GrassStaticValid = false;
			}
			staticDirty |= !batch.GrassStaticValid;
			bool flag3 = false;
			for (int l = 0; l < batch.OriginalMatrices.Length; l++)
			{
				Matrix4x4 matrix4x = batch.OriginalMatrices[l];
				Vector4 column = matrix4x.GetColumn(3);
				Vector3 worldPoint = new Vector3(column.x, column.y, column.z);
				float num2 = 1f;
				if (staticDirty)
				{
					for (int m = 0; m < relevantStaticGrassBlockers.Count; m++)
					{
						if (!(num2 > 0f))
						{
							break;
						}
						num2 = Mathf.Min(num2, relevantStaticGrassBlockers[m].EvaluateVisibility(worldPoint));
					}
					batch.GrassStaticVisibility[l] = num2;
				}
				else
				{
					num2 = batch.GrassStaticVisibility[l];
				}
				for (int n = 0; n < relevantGrassBlockers.Count; n++)
				{
					if (!(num2 > 0f))
					{
						break;
					}
					GrassFootprintBlocker grassFootprintBlocker2 = relevantGrassBlockers[n];
					num2 = Mathf.Min(num2, grassFootprintBlocker2.EvaluateVisibility(worldPoint));
				}
				batch.GrassTargetVisibility[l] = num2;
				if (Mathf.Abs(batch.GrassVisibility[l] - num2) > 0.004f)
				{
					flag3 = true;
				}
			}
			batch.GrassStaticValid = true;
			batch.HasGrassVisibilityTransition |= flag3;
		}

		private static void EnsureGrassFadeBuffers(DrawBatch batch)
		{
			int num = batch.OriginalMatrices.Length;
			if (batch.GrassOpacityMatrices == null || batch.GrassOpacityMatrices.Length != 12)
			{
				batch.GrassOpacityMatrices = new Matrix4x4[12][];
				for (int i = 1; i < 12; i++)
				{
					batch.GrassOpacityMatrices[i] = new Matrix4x4[num];
				}
				batch.GrassOpacityCounts = new int[12];
			}
			if (batch.GrassVisibility == null || batch.GrassVisibility.Length != num || batch.GrassTargetVisibility == null || batch.GrassTargetVisibility.Length != num)
			{
				batch.GrassVisibility = new float[num];
				batch.GrassTargetVisibility = new float[num];
				for (int j = 0; j < num; j++)
				{
					batch.GrassVisibility[j] = 1f;
					batch.GrassTargetVisibility[j] = 1f;
				}
			}
		}

		private void AnimateGrassFootprintFade(float deltaTime)
		{
			if (!masksGrassUnderGameplayProps || !Application.isPlaying || deltaTime <= 0f)
			{
				return;
			}
			for (int i = 0; i < batches.Count; i++)
			{
				DrawBatch drawBatch = batches[i];
				if (!drawBatch.HasGrassVisibilityTransition || drawBatch.GrassVisibility == null)
				{
					continue;
				}
				EnsureGrassOpacityMaterials(drawBatch);
				Array.Clear(drawBatch.GrassOpacityCounts, 0, drawBatch.GrassOpacityCounts.Length);
				int num = 0;
				bool hasGrassVisibilityTransition = false;
				bool flag = true;
				for (int j = 0; j < drawBatch.OriginalMatrices.Length; j++)
				{
					float num2 = StepGrassVisibility(drawBatch.GrassVisibility[j], drawBatch.GrassTargetVisibility[j], deltaTime);
					drawBatch.GrassVisibility[j] = num2;
					if (Mathf.Abs(num2 - drawBatch.GrassTargetVisibility[j]) > 0.004f)
					{
						hasGrassVisibilityTransition = true;
					}
					if (num2 < 0.996f)
					{
						flag = false;
					}
					if (!(num2 <= 0.004f))
					{
						int num3 = Mathf.Clamp(Mathf.RoundToInt(num2 * 11f), 1, 11);
						int num4 = drawBatch.GrassOpacityCounts[num3]++;
						drawBatch.GrassOpacityMatrices[num3][num4] = drawBatch.OriginalMatrices[j];
						num++;
					}
				}
				drawBatch.HasGrassVisibilityTransition = hasGrassVisibilityTransition;
				if (flag)
				{
					drawBatch.Matrices = drawBatch.OriginalMatrices;
					drawBatch.VisibleCount = drawBatch.OriginalMatrices.Length;
					drawBatch.UsesGrassOpacityBuckets = false;
				}
				else
				{
					drawBatch.VisibleCount = num;
					drawBatch.UsesGrassOpacityBuckets = true;
				}
			}
		}

		private void EnsureGrassOpacityMaterials(DrawBatch batch)
		{
			if (batch.GrassOpacityMaterials != null && batch.GrassOpacityMaterials.Length == 12)
			{
				return;
			}
			if (batch.Material != null && grassOpacityMaterialsByBase.TryGetValue(batch.Material, out var value))
			{
				batch.GrassOpacityMaterials = value;
				return;
			}
			Material[] array = new Material[12];
			for (int i = 1; i < 11; i++)
			{
				float num = (float)i / 11f;
				Material material = new Material(batch.Material)
				{
					enableInstancing = true,
					hideFlags = HideFlags.DontSave,
					name = $"{batch.Material.name} (Grass Fade {num:0.00})"
				};
				ConfigureGrassOpacity(material, num);
				array[i] = material;
				runtimeNatureMaterials.Add(material);
			}
			batch.GrassOpacityMaterials = array;
			if (batch.Material != null)
			{
				grassOpacityMaterialsByBase[batch.Material] = array;
			}
		}

		private static void ConfigureGrassOpacity(Material material, float opacity)
		{
			if (material == null)
			{
				return;
			}
			opacity = Mathf.Clamp01(opacity);
			if (material.HasProperty("_Opacity"))
			{
				material.SetFloat("_Opacity", material.GetFloat("_Opacity") * opacity);
			}
			MultiplyMaterialAlpha(material, "_BaseColor", opacity);
			MultiplyMaterialAlpha(material, "_Color", opacity);
			MultiplyMaterialAlpha(material, "_MainColor", opacity);
			MultiplyMaterialAlpha(material, "_Color01", opacity);
			MultiplyMaterialAlpha(material, "_Color02", opacity);
			if (!material.HasProperty("_Opacity"))
			{
				if (material.HasProperty("_Surface"))
				{
					material.SetFloat("_Surface", 1f);
				}
				if (material.HasProperty("_SrcBlend"))
				{
					material.SetInt("_SrcBlend", 5);
				}
				if (material.HasProperty("_DstBlend"))
				{
					material.SetInt("_DstBlend", 10);
				}
				if (material.HasProperty("_ZWrite"))
				{
					material.SetInt("_ZWrite", 0);
				}
				material.SetOverrideTag("RenderType", "Transparent");
				material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
				material.renderQueue = 3000;
			}
		}

		private static void MultiplyMaterialAlpha(Material material, string property, float opacity)
		{
			if (material.HasProperty(property))
			{
				Color color = material.GetColor(property);
				color.a *= opacity;
				material.SetColor(property, color);
			}
		}

		internal static float StepGrassVisibility(float current, float target, float deltaTime)
		{
			current = Mathf.Clamp01(current);
			target = Mathf.Clamp01(target);
			if (deltaTime <= 0f || Mathf.Approximately(current, target))
			{
				return current;
			}
			float num = ((target < current) ? 0.24f : 0.45f);
			float t = 1f - Mathf.Exp((0f - deltaTime) / num);
			float num2 = Mathf.Lerp(current, target, t);
			if (!(Mathf.Abs(num2 - target) <= 0.004f))
			{
				return num2;
			}
			return target;
		}

		internal static bool IsInsideProjectedFootprint(Vector3 worldPoint, Matrix4x4 localToWorld, Bounds localBounds, float padding = 0.28f, float groundContactTolerance = 0.55f)
		{
			return new GrassFootprintBlocker(localToWorld, localBounds).Contains(worldPoint, padding, groundContactTolerance);
		}

		internal static float EvaluateProjectedFootprintVisibility(Vector3 worldPoint, Matrix4x4 localToWorld, Bounds localBounds, float coreInset = 0.35f, float outerFeather = 0.25f, float groundContactTolerance = 0.55f)
		{
			return new GrassFootprintBlocker(localToWorld, localBounds).EvaluateVisibility(worldPoint, coreInset, outerFeather, groundContactTolerance);
		}

		private static RendererTemplate[] BuildRendererTemplates(GameObject prefab, bool grass, int variant = -1)
		{
			if (FoliageContentPolicy.IsDisallowed(prefab))
			{
				return Array.Empty<RendererTemplate>();
			}
			List<RendererTemplate> templates = new List<RendererTemplate>();
			int preferredLod = ((!grass) ? 1 : 0);
			AddTemplates(CollectLodRenderers(prefab, preferredLod), ShadowCastingMode.Off);
			AddTemplates(CollectLooseRenderers(prefab), (!grass) ? ShadowCastingMode.On : ShadowCastingMode.Off);
			if (!grass)
			{
				AddTemplates(CollectLodRenderers(prefab, 2), ShadowCastingMode.ShadowsOnly);
			}
			return templates.ToArray();
			void AddTemplates(IEnumerable<MeshRenderer> renderers, ShadowCastingMode cast)
			{
				foreach (MeshRenderer renderer in renderers)
				{
					Mesh mesh = (renderer.TryGetComponent<MeshFilter>(out var component) ? component.sharedMesh : null);
					if (!(mesh == null))
					{
						Matrix4x4 relativeMatrix = prefab.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
						Material[] sharedMaterials = renderer.sharedMaterials;
						bool snow = false;
                        if (variant >= 0 && cast != ShadowCastingMode.ShadowsOnly &&
                            (mesh.name.StartsWith("Pine", StringComparison.OrdinalIgnoreCase) || mesh.name.StartsWith("Fir", StringComparison.OrdinalIgnoreCase)))
                        {
                            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "NeedleInAHaystack")
                            {
                                var baubles = RecoveryChristmas.OrnamentMesh();
                                var materials = RecoveryChristmas.OrnamentMaterials;
                                var placement = relativeMatrix * RecoveryChristmas.OrnamentPlacement(mesh.bounds);
                                for (int slot = 4; slot < materials.Length; slot++)
                                    templates.Add(new RendererTemplate(new BatchKey(baubles, materials[slot], slot, ShadowCastingMode.Off, null, 0f, slot), placement));
                            }
                            snow = RecoveryWinterNature.TryReplace(mesh, out var covered, ref sharedMaterials) ||
                                RecoveryWinterTrees.TryCover(mesh, variant, ref sharedMaterials, out covered);
                            if (snow) mesh = covered;
                        }
                        else if (!grass && variant >= 0 &&
                            RecoveryWinterNature.TryReplace(mesh, out var winterMesh, ref sharedMaterials))
                        {
                            mesh = winterMesh;
                            snow = true;
                        }
                        Mesh mesh2 = null;
						float screenHeight = 0f;
						int[] submeshes = null;
						if (!snow && !grass && cast == ShadowCastingMode.Off)
						{
							TryGetCompatibleFarLod(prefab, renderer, sharedMaterials, out mesh2, out screenHeight, out submeshes);
						}
						int num = Mathf.Min(mesh.subMeshCount, sharedMaterials.Length);
						for (int i = 0; i < num; i++)
						{
							if (sharedMaterials[i] != null)
							{
								Material material = sharedMaterials[i];
								if (!grass)
									material = RecoveryWinterTrees.NatureMaterial(material);
								templates.Add(new RendererTemplate(new BatchKey(mesh, material, i, cast, mesh2, screenHeight, (submeshes != null) ? submeshes[i] : i), relativeMatrix));
							}
						}
					}
				}
			}
		}

		private static void AccumulateRenderer(Dictionary<SpatialBatchKey, List<Matrix4x4>> matricesByBatch, RendererTemplate template, Matrix4x4 placementMatrix)
		{
			Matrix4x4 item = placementMatrix * template.RelativeMatrix;
			SpatialBatchKey key = new SpatialBatchKey(template.Batch, Mathf.FloorToInt(item.m03 / 28f), Mathf.FloorToInt(item.m23 / 28f));
			if (!matricesByBatch.TryGetValue(key, out var value))
			{
				value = new List<Matrix4x4>();
				matricesByBatch.Add(key, value);
			}
			value.Add(item);
		}

		private static Bounds CalculateWorldBounds(Mesh mesh, IReadOnlyList<Matrix4x4> matrices)
		{
			if (mesh == null || matrices == null || matrices.Count == 0)
			{
				return new Bounds(Vector3.zero, Vector3.one);
			}
			Bounds bounds = mesh.bounds;
			Bounds result = new Bounds(matrices[0].MultiplyPoint3x4(bounds.center), Vector3.zero);
			Vector3 extents = bounds.extents;
			for (int i = 0; i < matrices.Count; i++)
			{
				Matrix4x4 matrix4x = matrices[i];
				Vector3 vector = matrix4x.MultiplyPoint3x4(bounds.center);
				Vector3 vector2 = new Vector3(Mathf.Abs(matrix4x.m00) * extents.x + Mathf.Abs(matrix4x.m01) * extents.y + Mathf.Abs(matrix4x.m02) * extents.z, Mathf.Abs(matrix4x.m10) * extents.x + Mathf.Abs(matrix4x.m11) * extents.y + Mathf.Abs(matrix4x.m12) * extents.z, Mathf.Abs(matrix4x.m20) * extents.x + Mathf.Abs(matrix4x.m21) * extents.y + Mathf.Abs(matrix4x.m22) * extents.z);
				result.Encapsulate(vector - vector2);
				result.Encapsulate(vector + vector2);
			}
			result.Expand(2f);
			return result;
		}

		private static IEnumerable<MeshRenderer> CollectLodRenderers(GameObject prefab, int preferredLod)
		{
			HashSet<MeshRenderer> hashSet = new HashSet<MeshRenderer>();
			LODGroup[] componentsInChildren = prefab.GetComponentsInChildren<LODGroup>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				LOD[] lODs = componentsInChildren[i].GetLODs();
				if (lODs.Length == 0)
				{
					continue;
				}
				int num = Mathf.Min(preferredLod, lODs.Length - 1);
				int num2 = 0;
				for (int j = 0; j < lODs[num].renderers.Length; j++)
				{
					if (lODs[num].renderers[j] is MeshRenderer { enabled: not false } meshRenderer && hashSet.Add(meshRenderer))
					{
						num2++;
					}
				}
				if (num2 != 0 || num == 0)
				{
					continue;
				}
				for (int k = 0; k < lODs[0].renderers.Length; k++)
				{
					if (lODs[0].renderers[k] is MeshRenderer { enabled: not false } meshRenderer2)
					{
						hashSet.Add(meshRenderer2);
					}
				}
			}
			return hashSet;
		}

		private static IEnumerable<MeshRenderer> CollectLooseRenderers(GameObject prefab)
		{
			HashSet<Renderer> hashSet = new HashSet<Renderer>();
			LODGroup[] componentsInChildren = prefab.GetComponentsInChildren<LODGroup>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				LOD[] lODs = componentsInChildren[i].GetLODs();
				for (int j = 0; j < lODs.Length; j++)
				{
					for (int k = 0; k < lODs[j].renderers.Length; k++)
					{
						if (lODs[j].renderers[k] != null)
						{
							hashSet.Add(lODs[j].renderers[k]);
						}
					}
				}
			}
			List<MeshRenderer> list = new List<MeshRenderer>();
			MeshRenderer[] componentsInChildren2 = prefab.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
			for (int l = 0; l < componentsInChildren2.Length; l++)
			{
				if (componentsInChildren2[l].enabled && !hashSet.Contains(componentsInChildren2[l]))
				{
					list.Add(componentsInChildren2[l]);
				}
			}
			return list;
		}

		private static bool TryGetCompatibleFarLod(GameObject prefab, MeshRenderer near, Material[] materials, out Mesh mesh, out float screenHeight, out int[] submeshes)
		{
			mesh = null;
			screenHeight = 0f;
			submeshes = null;
			LODGroup[] componentsInChildren = prefab.GetComponentsInChildren<LODGroup>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				LOD[] lODs = componentsInChildren[i].GetLODs();
				if (lODs.Length < 3 || lODs[1].renderers.Length != 1 || lODs[1].renderers[0] != near || lODs[2].renderers.Length != 1 || !(lODs[2].renderers[0] is MeshRenderer { enabled: not false } meshRenderer))
				{
					continue;
				}
				Mesh mesh2 = (near.TryGetComponent<MeshFilter>(out var component) ? component.sharedMesh : null);
				Mesh mesh3 = (meshRenderer.TryGetComponent<MeshFilter>(out var component2) ? component2.sharedMesh : null);
				if (mesh2 == null || mesh3 == null || mesh2 == mesh3 || mesh2.subMeshCount != mesh3.subMeshCount)
				{
					continue;
				}
				Material[] sharedMaterials = meshRenderer.sharedMaterials;
				if (sharedMaterials.Length != materials.Length)
				{
					continue;
				}
				bool flag = true;
				int[] array = new int[materials.Length];
				bool[] array2 = new bool[sharedMaterials.Length];
				for (int j = 0; j < materials.Length; j++)
				{
					int num = -1;
					for (int k = 0; k < sharedMaterials.Length; k++)
					{
						if (!array2[k] && materials[j] == sharedMaterials[k])
						{
							num = k;
							break;
						}
					}
					if (num < 0)
					{
						flag = false;
						break;
					}
					array2[num] = true;
					array[j] = num;
				}
				Matrix4x4 localToWorldMatrix = near.transform.localToWorldMatrix;
				Matrix4x4 localToWorldMatrix2 = meshRenderer.transform.localToWorldMatrix;
				for (int l = 0; l < 16; l++)
				{
					flag &= Mathf.Abs(localToWorldMatrix[l] - localToWorldMatrix2[l]) < 1E-05f;
				}
				if (flag && !(lODs[1].screenRelativeTransitionHeight <= 0f))
				{
					mesh = mesh3;
					submeshes = array;
					screenHeight = lODs[1].screenRelativeTransitionHeight;
					return true;
				}
			}
			return false;
		}

		private static float CalculateLargestInstanceSize(Mesh mesh, Matrix4x4[] matrices)
		{
			float num = 0f;
			Vector3 size = mesh.bounds.size;
			float num2 = Mathf.Max(size.x, size.y, size.z);
			for (int i = 0; i < matrices.Length; i++)
			{
				Matrix4x4 matrix4x = matrices[i];
				Vector3 lhs = matrix4x.GetColumn(0);
				Vector3 vector = matrix4x.GetColumn(1);
				Vector3 rhs = matrix4x.GetColumn(2);
				float num3 = Mathf.Abs(Vector3.Dot(lhs, vector));
				float num4 = Mathf.Abs(Vector3.Dot(lhs, rhs));
				float num5 = Mathf.Abs(Vector3.Dot(vector, rhs));
				float num6 = Mathf.Sqrt(Mathf.Max(lhs.sqrMagnitude + num3 + num4, vector.sqrMagnitude + num3 + num5, rhs.sqrMagnitude + num4 + num5));
				num = Mathf.Max(num, num2 * num6);
			}
			return num;
		}

		private static Mesh SelectMeshForCamera(DrawBatch batch, Camera camera)
		{
			if (batch.FarMesh == null || camera == null)
			{
				return batch.Mesh;
			}
			float num = Mathf.Sqrt(batch.Bounds.SqrDistance(camera.transform.position));
			float num2 = (camera.orthographic ? (camera.orthographicSize * 2f) : (2f * Mathf.Tan(camera.fieldOfView * (MathF.PI / 180f) * 0.5f) * num));
			float projectedHeight = ((num2 > 0.001f) ? (batch.LargestInstanceSize * Mathf.Max(0.01f, QualitySettings.lodBias) / num2) : float.PositiveInfinity);
			bool flag;
			if (batch.LodCameraA == camera)
			{
				flag = (batch.FarLodA = ShouldUseFarLod(projectedHeight, batch.FarScreenHeight, batch.FarLodA));
			}
			else if (batch.LodCameraA == null)
			{
				batch.LodCameraA = camera;
				flag = (batch.FarLodA = ShouldUseFarLod(projectedHeight, batch.FarScreenHeight, wasFar: false));
			}
			else
			{
				bool wasFar = batch.LodCameraB == camera && batch.FarLodB;
				batch.LodCameraB = camera;
				flag = (batch.FarLodB = ShouldUseFarLod(projectedHeight, batch.FarScreenHeight, wasFar));
			}
			if (!flag)
			{
				return batch.Mesh;
			}
			return batch.FarMesh;
		}

		private static bool ShouldUseFarLod(float projectedHeight, float threshold, bool wasFar)
		{
			return projectedHeight < threshold * (wasFar ? 1.1f : 0.9f);
		}

		private void QueueNatureSubmission(DrawBatch batch, Material material, Matrix4x4[] matrices, int count, Camera camera)
		{
			Mesh mesh = SelectMeshForCamera(batch, camera);
			int submesh = ((mesh == batch.FarMesh) ? batch.FarSubmesh : batch.Submesh);
			if (material.renderQueue > 2500)
			{
				SubmitNatureInstances(mesh, submesh, material, batch.Cast, matrices, count, batch.Bounds, camera);
				return;
			}
			bool flag = batch.Cast != ShadowCastingMode.Off;
			SpatialBatchKey key = new SpatialBatchKey(new BatchKey(mesh, material, submesh, batch.Cast), flag ? Mathf.FloorToInt(batch.Bounds.center.x / 56f) : 0, flag ? Mathf.FloorToInt(batch.Bounds.center.z / 56f) : 0);
			if (!submissionsByState.TryGetValue(key, out var value))
			{
				value = new InstanceSubmission();
				submissionsByState.Add(key, value);
			}
			int num = 0;
			while (num < count)
			{
				num += value.Append(matrices, num, count - num, batch.Bounds);
				if (value.Count == 511)
				{
					FlushNatureSubmission(key.Batch, value, camera);
				}
			}
		}

		private void FlushNatureSubmissions(Camera camera)
		{
			foreach (KeyValuePair<SpatialBatchKey, InstanceSubmission> item in submissionsByState)
			{
				FlushNatureSubmission(item.Key.Batch, item.Value, camera);
			}
		}

		private void FlushNatureSubmission(BatchKey key, InstanceSubmission submission, Camera camera)
		{
			if (submission.Count != 0)
			{
				SubmitNatureInstances(key.Mesh, key.Submesh, key.Material, key.Cast, submission.Matrices, submission.Count, submission.Bounds, camera);
				submission.Count = 0;
			}
		}

		private Matrix4x4[] pigVisibleNature;

        private void SubmitNatureInstances(Mesh mesh, int submesh, Material material, ShadowCastingMode cast, Matrix4x4[] matrices, int count, Bounds bounds, Camera camera)
		{
			RenderParams renderParams = new RenderParams(material);
			if (!RepresentsGrass && StormForest.Active) bounds.Expand(42f);
            renderParams.worldBounds = bounds;
			renderParams.shadowCastingMode = cast;
			renderParams.receiveShadows = cast != ShadowCastingMode.ShadowsOnly;
			renderParams.layer = base.gameObject.layer;
			renderParams.lightProbeUsage = LightProbeUsage.Off;
			renderParams.camera = camera;
			RenderParams rparams = renderParams;
            var sight=global::RecoveryPigSightlines.Active;
            bool hideForAim=!RepresentsGrass && global::RecoverySling.CoversAim(camera,bounds);
            if(hideForAim || (sight && sight.CutsNature(camera,bounds)))
            {
                if(pigVisibleNature==null || pigVisibleNature.Length<count) pigVisibleNature=new Matrix4x4[count];
                int visible=0;
                var local=mesh.bounds;
                for(int j=0;j<count;j++)
                {
                    var matrix=matrices[j];
                    var e=local.extents;
                    Vector3 x=matrix.MultiplyVector(Vector3.right*e.x), y=matrix.MultiplyVector(Vector3.up*e.y), z=matrix.MultiplyVector(Vector3.forward*e.z);
                    Vector3 extent=new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z));
                    var itemBounds=new Bounds(matrix.MultiplyPoint3x4(local.center),extent*2f);
                    if(hideForAim && global::RecoverySling.CoversAim(camera,itemBounds))continue;
                    if(!sight || !sight.CutsNature(camera,itemBounds))pigVisibleNature[visible++]=matrix;
                }
                matrices=pigVisibleNature;
                count=visible;
            }
			for (int i = 0; i < count; i += 511)
			{
				Graphics.RenderMeshInstanced(in rparams, mesh, submesh, matrices, Mathf.Min(511, count - i), i);
			}
		}

		internal void DrawCaptureView(Camera photoCamera)
		{
			if (!base.isActiveAndEnabled || photoCamera == null || !SystemInfo.supportsInstancing)
			{
				return;
			}
			GeometryUtility.CalculateFrustumPlanes(photoCamera, captureFrustumPlanes);
			Vector3 sun = ShadowSweepDirection();
			using (NatureCullAndSubmitMarker.Auto())
			{
				for (int i = 0; i < batches.Count; i++)
				{
					DrawBatch drawBatch = batches[i];
					if (drawBatch.VisibleCount > 0 && IsVisibleFromCamera(drawBatch, photoCamera, captureFrustumPlanes, sun))
					{
						DrawNatureBatchForCamera(drawBatch, photoCamera);
					}
				}
				FlushNatureSubmissions(photoCamera);
			}
		}

		internal int RemoveRuntimeTree(GameObject prefab, Matrix4x4 placement)
		{
			if (RepresentsGrass || prefab == null)
			{
				return 0;
			}
			HashSet<Matrix4x4> hashSet = new HashSet<Matrix4x4>();
			RendererTemplate[] array = BuildRendererTemplates(prefab, grass: false);
			for (int i = 0; i < array.Length; i++)
			{
				RendererTemplate rendererTemplate = array[i];
				hashSet.Add(placement * rendererTemplate.RelativeMatrix);
			}
			if (bakedData == null)
			{
				transientPlacements = Array.FindAll(transientPlacements, (ProceduralNaturePlacement candidate) => candidate.PrefabIndex < 0 || candidate.PrefabIndex >= transientPrefabs.Length || transientPrefabs[candidate.PrefabIndex] != prefab || Matrix4x4.TRS(candidate.Position, candidate.Rotation, candidate.Scale) != placement);
			}
			int num = 0;
			foreach (DrawBatch batch in batches)
			{
				Matrix4x4[] originalMatrices = batch.OriginalMatrices;
				int num2 = 0;
				Matrix4x4[] array2 = originalMatrices;
				foreach (Matrix4x4 item in array2)
				{
					if (hashSet.Contains(item))
					{
						num2++;
					}
				}
				if (num2 == 0)
				{
					continue;
				}
				Matrix4x4[] array3 = new Matrix4x4[originalMatrices.Length - num2];
				int num3 = 0;
				array2 = originalMatrices;
				foreach (Matrix4x4 matrix4x in array2)
				{
					if (!hashSet.Contains(matrix4x))
					{
						array3[num3++] = matrix4x;
					}
				}
				batch.OriginalMatrices = (batch.Matrices = array3);
				batch.VisibleCount = array3.Length;
				num += num2;
			}
			return num;
		}

		internal int RemoveRuntimeTrees(IReadOnlyList<GameObject> prefabs, IReadOnlyList<Matrix4x4> placements)
		{
			if (RepresentsGrass || prefabs == null || placements == null)
			{
				return 0;
			}
			HashSet<Matrix4x4> hashSet = new HashSet<Matrix4x4>();
			HashSet<(GameObject, Matrix4x4)> removedPlacements = new HashSet<(GameObject, Matrix4x4)>();
			HashSet<GameObject> removedPrefabs = new HashSet<GameObject>();
			Dictionary<Mesh, List<Vector3>> dictionary = new Dictionary<Mesh, List<Vector3>>();
			var dictionary2 = new Dictionary<(GameObject, int), RendererTemplate[]>();
			int num = Mathf.Min(prefabs.Count, placements.Count);
			for (int i = 0; i < num; i++)
			{
				GameObject gameObject = prefabs[i];
				if (gameObject == null)
				{
					continue;
				}
				int variant = RecoveryArt.Ready && RecoveryWinter.Applies(this.gameObject.scene)
                    ? RecoveryWinterTrees.VariantAt(placements[i].GetColumn(3)) : -1;
                var templateKey = (gameObject, variant);
                if (!dictionary2.TryGetValue(templateKey, out var value))
				{
					dictionary2.Add(templateKey, value = BuildRendererTemplates(gameObject, grass: false, variant: variant));
				}
				removedPrefabs.Add(gameObject);
				removedPlacements.Add((gameObject, placements[i]));
				RendererTemplate[] array = value;
				for (int j = 0; j < array.Length; j++)
				{
					RendererTemplate rendererTemplate = array[j];
					Matrix4x4 item = placements[i] * rendererTemplate.RelativeMatrix;
					hashSet.Add(item);
					Mesh mesh = rendererTemplate.Batch.Mesh;
					if (!(mesh == null))
					{
						if (!dictionary.TryGetValue(mesh, out var value2))
						{
							dictionary.Add(mesh, value2 = new List<Vector3>());
						}
						value2.Add(item.MultiplyPoint3x4(mesh.bounds.center));
					}
				}
			}
			if (hashSet.Count == 0)
			{
				return 0;
			}
			if (bakedData == null)
			{
				transientPlacements = Array.FindAll(transientPlacements, (ProceduralNaturePlacement candidate) => candidate.PrefabIndex < 0 || candidate.PrefabIndex >= transientPrefabs.Length || !removedPrefabs.Contains(transientPrefabs[candidate.PrefabIndex]) || !removedPlacements.Contains((transientPrefabs[candidate.PrefabIndex], Matrix4x4.TRS(candidate.Position, candidate.Rotation, candidate.Scale))));
			}
			int num2 = 0;
			foreach (DrawBatch batch in batches)
			{
				if (batch.Mesh == null || !dictionary.TryGetValue(batch.Mesh, out var value3))
				{
					continue;
				}
				bool flag = false;
				foreach (Vector3 item3 in value3)
				{
					if (batch.Bounds.Contains(item3))
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					continue;
				}
				Matrix4x4[] originalMatrices = batch.OriginalMatrices;
				int num3 = 0;
				Matrix4x4[] array2 = originalMatrices;
				foreach (Matrix4x4 item2 in array2)
				{
					if (hashSet.Contains(item2))
					{
						num3++;
					}
				}
				if (num3 == 0)
				{
					continue;
				}
				Matrix4x4[] array3 = new Matrix4x4[originalMatrices.Length - num3];
				int num4 = 0;
				array2 = originalMatrices;
				foreach (Matrix4x4 matrix4x in array2)
				{
					if (!hashSet.Contains(matrix4x))
					{
						array3[num4++] = matrix4x;
					}
				}
				batch.OriginalMatrices = (batch.Matrices = array3);
				batch.VisibleCount = array3.Length;
				num2 += num3;
			}
			return num2;
		}

		internal void CollectTreePieces(GameObject prefab, Vector3 position, List<TreePiece> pieces)
		{
			if (prefab == null || pieces == null)
			{
				return;
			}
			RendererTemplate[] array = BuildRendererTemplates(prefab, false, RecoveryArt.Ready && RecoveryWinter.Applies(gameObject.scene) ? RecoveryWinterTrees.VariantAt(position) : -1);
			for (int i = 0; i < array.Length; i++)
			{
				RendererTemplate rendererTemplate = array[i];
				Material material = rendererTemplate.Batch.Material;
				Material material2 = ((material != null && tunedMaterialsBySource.TryGetValue(material, out var value) && value != null) ? value : material);
				if (!(rendererTemplate.Batch.Mesh == null) && !(material2 == null))
				{
					pieces.Add(new TreePiece(rendererTemplate.Batch.Mesh, rendererTemplate.Batch.Submesh, material2, rendererTemplate.RelativeMatrix, rendererTemplate.Batch.Cast));
				}
			}
		}

		public void ConfigureMaximumDrawDistance(float configuredDistance)
		{
			maximumDrawDistance = Mathf.Max(1f, configuredDistance);
			float maximumDistanceSq = maximumDrawDistance * maximumDrawDistance;
			for (int i = 0; i < batches.Count; i++)
			{
				batches[i].MaximumDistanceSq = maximumDistanceSq;
			}
		}

		public void ConfigureRuntimePlacementsPreservingPalette(IReadOnlyList<GameObject> prefabs, IReadOnlyList<ProceduralNaturePlacement> placements, ProceduralBiomeProfile fallbackBiome, bool grass)
		{
			bool flag = transientPrefabs.Length != 0 || transientPlacements.Length != 0;
			Color color = ((bakedData != null && bakedData.HasBiomeGroundColor) ? bakedData.BiomeGroundColor : (flag ? transientGroundColor : (fallbackBiome?.GroundColor ?? new Color(0.4f, 0.45f, 0.32f, 1f))));
			bool flag2 = ((bakedData != null) ? bakedData.HasBiomeGroundColor : (flag ? transientHasGroundColor : (fallbackBiome != null)));
			bakedData = null;
			transientPrefabs = CopyToArray(prefabs);
			transientPlacements = CopyToArray(placements);
			transientGroundColor = color;
			transientHasGroundColor = flag2;
			transientGrass = grass;
			RebuildBatches(transientPrefabs, transientPlacements, transientGroundColor, transientHasGroundColor, grass);
		}
	}
}
