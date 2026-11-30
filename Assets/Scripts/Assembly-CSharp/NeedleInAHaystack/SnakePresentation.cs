using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class SnakePresentation : MonoBehaviour
	{
		[Serializable]
		private struct FeaturePose
		{
			public Transform Transform;

			public Vector3 RootPosition;

			public Quaternion RootRotation;
		}

		[SerializeField]
		private SnakeAgent agent;

		[SerializeField]
		private Transform visualRoot;

		[SerializeField]
		private MeshFilter deformingBody;

		[SerializeField]
		private Transform[] curvedFeatures = Array.Empty<Transform>();

		[Header("Whole-body motion")]
		[SerializeField]
		[Min(0f)]
		private float sideAmplitude = 0.012f;

		[SerializeField]
		[Min(0f)]
		private float yawAmplitude = 2.5f;

		[SerializeField]
		[Min(0f)]
		private float rollAmplitude = 1.2f;

		[SerializeField]
		[Min(0.1f)]
		private float slitherCyclesPerSecond = 3.4f;

		[Header("Body curve")]
		[SerializeField]
		[Min(0f)]
		private float bodyCurveAmplitude = 0.105f;

		[SerializeField]
		[Range(0.5f, 3f)]
		private float bodyWaveCount = 1.35f;

		private Vector3 restLocalPosition;

		private Quaternion restLocalRotation = Quaternion.identity;

		private Vector3 restLocalScale = Vector3.one;

		private Vector3 lastWorldPosition;

		private float phase;

		private float configuredPhase01;

		private float attackKick;

		private float deathSideSign = 1f;

		private ushort observedAttackSequence;

		private bool initialized;

		private Renderer[] corpseRenderers = Array.Empty<Renderer>();

		private readonly List<WildlifeDeathPresentation.FadingMaterial> deathFadingMaterials = new List<WildlifeDeathPresentation.FadingMaterial>(6);

		private Mesh sourceBodyMesh;

		private Mesh runtimeBodyMesh;

		private Mesh coiledBodyMesh;

		private Mesh extendedBodyMesh;

		private Vector3[] coiledSource;

		private Vector3[] coiledDeformed;

		private Vector3[] extendedSource;

		private Vector3[] extendedDeformed;

		private Vector3[] sourceVertices = Array.Empty<Vector3>();

		private Vector3[] deformedVertices = Array.Empty<Vector3>();

		private Matrix4x4 meshToRoot;

		private Matrix4x4 rootToMesh;

		private float bodyMinimumZ;

		private float bodyLength = 1f;

		private bool headAtMaximumZ = true;

		private FeaturePose[] featurePoses = Array.Empty<FeaturePose>();

		private bool deformationReady;

		private float bodyCenterX;

		private float bodyCenterY;

		private float coilAmount = 1f;

		private bool dormantPoseApplied;

		private bool refinedForCoil;

		private Vector3[] coiledRootVertices = Array.Empty<Vector3>();

		private const float UncoilSeconds = 0.65f;

		public void ConfigurePhase(float phase01)
		{
			configuredPhase01 = Mathf.Repeat(phase01, 1f);
			phase = configuredPhase01 * MathF.PI * 2f;
			deathSideSign = ((configuredPhase01 < 0.5f) ? (-1f) : 1f);
		}

		private void Awake()
		{
			if (agent == null)
			{
				agent = GetComponentInParent<SnakeAgent>();
			}
			if (visualRoot == null && base.transform.childCount > 0)
			{
				visualRoot = base.transform.GetChild(0);
			}
			CaptureRestPose();
			PrepareCurvedBody();
			CacheCorpseRenderers();
		}

		private void OnEnable()
		{
			if (!initialized)
			{
				CaptureRestPose();
			}
			if (!deformationReady)
			{
				PrepareCurvedBody();
			}
			if (corpseRenderers.Length == 0)
			{
				CacheCorpseRenderers();
			}
			lastWorldPosition = base.transform.position;
		}

		private void OnDestroy()
		{
			WildlifeDeathPresentation.ReleaseFadingMaterials(deathFadingMaterials);
			if (deformingBody != null && sourceBodyMesh != null && deformingBody.sharedMesh == runtimeBodyMesh)
			{
				deformingBody.sharedMesh = sourceBodyMesh;
			}
			if (runtimeBodyMesh != null)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(runtimeBodyMesh);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(runtimeBodyMesh);
				}
			}
			if (coiledBodyMesh != null && coiledBodyMesh != runtimeBodyMesh)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(coiledBodyMesh);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(coiledBodyMesh);
				}
			}
			if (extendedBodyMesh != null && extendedBodyMesh != runtimeBodyMesh)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(extendedBodyMesh);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(extendedBodyMesh);
				}
			}
		}

		private void CaptureRestPose()
		{
			if (!(visualRoot == null))
			{
				restLocalPosition = visualRoot.localPosition;
				restLocalRotation = visualRoot.localRotation;
				restLocalScale = visualRoot.localScale;
				phase = configuredPhase01 * MathF.PI * 2f;
				initialized = true;
			}
		}

		private void PrepareCurvedBody()
		{
			if (visualRoot == null || deformationReady)
			{
				return;
			}
			if (deformingBody == null)
			{
				deformingBody = FindLargestReadableMesh();
			}
			if (deformingBody == null || deformingBody.sharedMesh == null || !deformingBody.sharedMesh.isReadable)
			{
				return;
			}
			sourceBodyMesh = deformingBody.sharedMesh;
			runtimeBodyMesh = UnityEngine.Object.Instantiate(sourceBodyMesh);
			runtimeBodyMesh.name = sourceBodyMesh.name + " (Procedural Snake Curve)";
			runtimeBodyMesh.MarkDynamic();
			deformingBody.sharedMesh = runtimeBodyMesh;
			sourceVertices = sourceBodyMesh.vertices;
			deformedVertices = new Vector3[sourceVertices.Length];
			meshToRoot = visualRoot.worldToLocalMatrix * deformingBody.transform.localToWorldMatrix;
			rootToMesh = meshToRoot.inverse;
			float num = float.NegativeInfinity;
			Bounds bounds = new Bounds(meshToRoot.MultiplyPoint3x4(sourceVertices[0]), Vector3.zero);
			bodyMinimumZ = float.PositiveInfinity;
			for (int i = 0; i < sourceVertices.Length; i++)
			{
				Vector3 point = meshToRoot.MultiplyPoint3x4(sourceVertices[i]);
				bounds.Encapsulate(point);
				bodyMinimumZ = Mathf.Min(bodyMinimumZ, point.z);
				num = Mathf.Max(num, point.z);
			}
			bodyLength = Mathf.Max(0.01f, num - bodyMinimumZ);
			bodyCenterX = bounds.center.x;
			bodyCenterY = bounds.center.y;
			RefineLongBodyEdges();
			featurePoses = ResolveFeaturePoses();
			if (featurePoses.Length != 0)
			{
				float num2 = 0f;
				for (int j = 0; j < featurePoses.Length; j++)
				{
					num2 += featurePoses[j].RootPosition.z;
				}
				num2 /= (float)featurePoses.Length;
				headAtMaximumZ = Mathf.Abs(num2 - num) <= Mathf.Abs(num2 - bodyMinimumZ);
			}
			coiledRootVertices = new Vector3[sourceVertices.Length];
			for (int k = 0; k < sourceVertices.Length; k++)
			{
				coiledRootVertices[k] = CoilRootPoint(meshToRoot.MultiplyPoint3x4(sourceVertices[k]));
			}
			refinedForCoil = true;
			coiledBodyMesh = runtimeBodyMesh;
			coiledSource = sourceVertices;
			coiledDeformed = deformedVertices;
			deformationReady = true;
			ApplyBodyCurve(0f);
		}

		private void RefineLongBodyEdges()
		{
			List<Vector3> vertices = new List<Vector3>(sourceVertices);
			List<Vector2> uv = new List<Vector2>(sourceBodyMesh.uv);
			List<Vector4> tangents = new List<Vector4>(sourceBodyMesh.tangents);
			bool hasUv = uv.Count == vertices.Count;
			bool hasTangents = tangents.Count == vertices.Count;
			List<float> z = new List<float>(vertices.Count);
			foreach (Vector3 item in vertices)
			{
				z.Add(meshToRoot.MultiplyPoint3x4(item).z);
			}
			Dictionary<ulong, int> midpoints = new Dictionary<ulong, int>();
			float maximumSpan = bodyLength / 48f;
			List<int>[] array = new List<int>[sourceBodyMesh.subMeshCount];
			for (int i = 0; i < array.Length; i++)
			{
				int[] triangles = sourceBodyMesh.GetTriangles(i);
				List<int> list = new List<int>(triangles.Length * 2);
				for (int j = 0; j < triangles.Length; j += 3)
				{
					Split(triangles[j], triangles[j + 1], triangles[j + 2], list);
				}
				array[i] = list;
			}
			runtimeBodyMesh.Clear();
			runtimeBodyMesh.indexFormat = ((vertices.Count > 65535) ? IndexFormat.UInt32 : IndexFormat.UInt16);
			runtimeBodyMesh.SetVertices(vertices);
			if (hasUv)
			{
				runtimeBodyMesh.SetUVs(0, uv);
			}
			if (hasTangents)
			{
				runtimeBodyMesh.SetTangents(tangents);
			}
			runtimeBodyMesh.subMeshCount = array.Length;
			for (int k = 0; k < array.Length; k++)
			{
				runtimeBodyMesh.SetTriangles(array[k], k);
			}
			sourceVertices = vertices.ToArray();
			deformedVertices = new Vector3[sourceVertices.Length];
			int Midpoint(int a, int b)
			{
				ulong key = ((ulong)(uint)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
				if (midpoints.TryGetValue(key, out var value))
				{
					return value;
				}
				int count = vertices.Count;
				vertices.Add((vertices[a] + vertices[b]) * 0.5f);
				z.Add((z[a] + z[b]) * 0.5f);
				if (hasUv)
				{
					uv.Add((uv[a] + uv[b]) * 0.5f);
				}
				if (hasTangents)
				{
					tangents.Add((tangents[a] + tangents[b]) * 0.5f);
				}
				midpoints.Add(key, count);
				return count;
			}
			void Split(int a, int b, int c, List<int> output)
			{
				float num = Mathf.Abs(z[a] - z[b]);
				float num2 = Mathf.Abs(z[b] - z[c]);
				float num3 = Mathf.Abs(z[c] - z[a]);
				if (Mathf.Max(num, Mathf.Max(num2, num3)) <= maximumSpan)
				{
					output.Add(a);
					output.Add(b);
					output.Add(c);
				}
				else if (num >= num2 && num >= num3)
				{
					int num4 = Midpoint(a, b);
					Split(a, num4, c, output);
					Split(num4, b, c, output);
				}
				else if (num2 >= num3)
				{
					int num5 = Midpoint(b, c);
					Split(a, b, num5, output);
					Split(a, num5, c, output);
				}
				else
				{
					int num6 = Midpoint(c, a);
					Split(a, b, num6, output);
					Split(num6, b, c, output);
				}
			}
		}

		private MeshFilter FindLargestReadableMesh()
		{
			MeshFilter[] componentsInChildren = visualRoot.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			MeshFilter result = null;
			float num = 0f;
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				Mesh sharedMesh = componentsInChildren[i].sharedMesh;
				if (!(sharedMesh == null) && sharedMesh.isReadable)
				{
					Vector3 size = sharedMesh.bounds.size;
					float num2 = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
					if (!(num2 <= num))
					{
						result = componentsInChildren[i];
						num = num2;
					}
				}
			}
			return result;
		}

		private FeaturePose[] ResolveFeaturePoses()
		{
			List<Transform> list = new List<Transform>(4);
			if (curvedFeatures != null)
			{
				for (int i = 0; i < curvedFeatures.Length; i++)
				{
					Transform transform = curvedFeatures[i];
					if (transform != null && transform != deformingBody.transform && !list.Contains(transform))
					{
						list.Add(transform);
					}
				}
			}
			if (list.Count == 0)
			{
				Renderer component = deformingBody.GetComponent<Renderer>();
				Renderer[] componentsInChildren = visualRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
				foreach (Renderer renderer in componentsInChildren)
				{
					if (!(renderer == null) && !(renderer == component))
					{
						Transform transform2 = ((renderer.transform.parent != null) ? renderer.transform.parent : renderer.transform);
						if (transform2 != visualRoot && !list.Contains(transform2))
						{
							list.Add(transform2);
						}
					}
				}
			}
			FeaturePose[] array = new FeaturePose[list.Count];
			for (int k = 0; k < list.Count; k++)
			{
				Transform transform3 = list[k];
				array[k] = new FeaturePose
				{
					Transform = transform3,
					RootPosition = visualRoot.InverseTransformPoint(transform3.position),
					RootRotation = Quaternion.Inverse(visualRoot.rotation) * transform3.rotation
				};
			}
			return array;
		}

		public void ApplyStateImmediate(bool active, bool dead)
		{
			if (!(visualRoot == null) && initialized)
			{
				coilAmount = (active ? 0f : 1f);
				if (active)
				{
					UseExtendedBodyTopology();
				}
				else
				{
					UseCoiledBodyTopology();
				}
				dormantPoseApplied = false;
				if (dead)
				{
					ApplyDeadPresentation();
				}
				else if (!active && !dead)
				{
					visualRoot.localPosition = restLocalPosition;
					visualRoot.localRotation = restLocalRotation;
					visualRoot.localScale = restLocalScale;
					ApplyBodyCurve(0f);
					dormantPoseApplied = true;
				}
			}
		}

		private void Update()
		{
			if (visualRoot == null || agent == null || !initialized)
			{
				return;
			}
			float deltaTime = Time.deltaTime;
			Vector3 position = base.transform.position;
			float num = ((deltaTime > 0f) ? ((position - lastWorldPosition).magnitude / deltaTime) : 0f);
			lastWorldPosition = position;
			if (agent.IsDead)
			{
				ApplyDeadPresentation();
				return;
			}
			if (!agent.IsActive)
			{
				UseCoiledBodyTopology();
				coilAmount = Mathf.MoveTowards(coilAmount, 1f, deltaTime / 0.8f);
				float t = 1f - Mathf.Exp(-14f * deltaTime);
				visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, restLocalPosition, t);
				visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, restLocalRotation, t);
				visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, restLocalScale, t);
				if (!dormantPoseApplied)
				{
					ApplyBodyCurve(0f);
				}
				dormantPoseApplied = coilAmount >= 1f;
				return;
			}
			dormantPoseApplied = false;
			coilAmount = Mathf.MoveTowards(coilAmount, 0f, deltaTime / 0.65f);
			if (coilAmount <= 0f)
			{
				UseExtendedBodyTopology();
			}
			float num2 = Mathf.Sin((1f - coilAmount) * MathF.PI) * coilAmount;
			if (agent.AttackSequence != observedAttackSequence)
			{
				observedAttackSequence = agent.AttackSequence;
				attackKick = 1f;
			}
			attackKick = Mathf.MoveTowards(attackKick, 0f, deltaTime * 6.5f);
			float num3 = Mathf.Clamp01(num / 0.45f);
			phase += deltaTime * MathF.PI * 2f * Mathf.Lerp(slitherCyclesPerSecond * 0.45f, slitherCyclesPerSecond, num3);
			float num4 = Mathf.Sin(phase);
			float num5 = Mathf.Sin(phase * 2f + 0.65f);
			Vector3 b = restLocalPosition + Vector3.right * num4 * sideAmplitude * num3 + Vector3.forward * attackKick * 0.11f + Vector3.up * (attackKick * 0.025f + num2 * 0.12f);
			Quaternion b2 = restLocalRotation * Quaternion.Euler(0f, num4 * yawAmplitude * num3, num5 * rollAmplitude * num3);
			float t2 = 1f - Mathf.Exp(-16f * deltaTime);
			visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, b, t2);
			visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, b2, t2);
			ApplyBodyCurve(num3);
		}

		private void ApplyDeadPresentation()
		{
			attackKick = 0f;
			if (corpseRenderers.Length == 0)
			{
				CacheCorpseRenderers();
			}
			WildlifeDeathPresentation.PrepareFadingMaterials(corpseRenderers, deathFadingMaterials);
			float num = ((agent != null) ? agent.DeathElapsedSeconds : 0f);
			float num2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(num / 0.72f));
			float num3 = ((agent != null) ? agent.DeathFade01 : 0f);
			WildlifeDeathPresentation.ApplyTintAndFade(deathFadingMaterials, new Color(0.28f, 0.24f, 0.18f, 1f), 0.14f, num3);
			Vector3 b = restLocalPosition + Vector3.down * (0.045f * num2 + 0.055f * num3);
			Quaternion b2 = restLocalRotation * Quaternion.Euler(7f * deathSideSign * num2, -10f * deathSideSign * num2, 72f * deathSideSign * num2);
			float t = 1f - Mathf.Exp(-9f * Mathf.Max(0f, Time.deltaTime));
			if (num <= Time.deltaTime)
			{
				t = 1f;
			}
			visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, b, t);
			visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, b2, t);
			visualRoot.localScale = Vector3.Scale(restLocalScale, new Vector3(Mathf.Lerp(1f, 0.82f, num3), Mathf.Lerp(1f, 0.68f, num3), Mathf.Lerp(1f, 0.92f, num3)));
			ApplyDeathCurve(num2);
		}

		private void CacheCorpseRenderers()
		{
			corpseRenderers = ((visualRoot != null) ? visualRoot.GetComponentsInChildren<Renderer>(includeInactive: true) : Array.Empty<Renderer>());
		}

		private void UseExtendedBodyTopology()
		{
			if (refinedForCoil && !(sourceBodyMesh == null))
			{
				if (extendedBodyMesh == null)
				{
					extendedBodyMesh = UnityEngine.Object.Instantiate(sourceBodyMesh);
					extendedBodyMesh.name = sourceBodyMesh.name + " (Procedural Snake Curve)";
					extendedBodyMesh.MarkDynamic();
					extendedSource = sourceBodyMesh.vertices;
					extendedDeformed = new Vector3[extendedSource.Length];
				}
				runtimeBodyMesh = extendedBodyMesh;
				deformingBody.sharedMesh = runtimeBodyMesh;
				sourceVertices = extendedSource;
				deformedVertices = extendedDeformed;
				refinedForCoil = false;
			}
		}

		private void UseCoiledBodyTopology()
		{
			if (!refinedForCoil && !(coiledBodyMesh == null))
			{
				runtimeBodyMesh = coiledBodyMesh;
				deformingBody.sharedMesh = runtimeBodyMesh;
				sourceVertices = coiledSource;
				deformedVertices = coiledDeformed;
				refinedForCoil = true;
			}
		}

		private void ApplyBodyCurve(float motion01)
		{
			if (!deformationReady || runtimeBodyMesh == null)
			{
				return;
			}
			float num = Mathf.SmoothStep(0f, 1f, coilAmount);
			for (int i = 0; i < sourceVertices.Length; i++)
			{
				Vector3 rootPoint = meshToRoot.MultiplyPoint3x4(sourceVertices[i]);
				rootPoint = CurveExtendedRootPoint(rootPoint, motion01);
				if (num > 0f && refinedForCoil)
				{
					rootPoint = Vector3.Lerp(rootPoint, coiledRootVertices[i], num);
				}
				deformedVertices[i] = rootToMesh.MultiplyPoint3x4(rootPoint);
			}
			runtimeBodyMesh.SetVertices(deformedVertices);
			runtimeBodyMesh.RecalculateNormals();
			runtimeBodyMesh.RecalculateBounds();
			for (int j = 0; j < featurePoses.Length; j++)
			{
				FeaturePose featurePose = featurePoses[j];
				if (!(featurePose.Transform == null))
				{
					Vector3 position = CurveRootPoint(featurePose.RootPosition, motion01);
					featurePose.Transform.SetPositionAndRotation(visualRoot.TransformPoint(position), visualRoot.rotation * CoilFrame(featurePose.RootPosition.z) * featurePose.RootRotation);
				}
			}
		}

		private void ApplyDeathCurve(float collapse01)
		{
			if (!deformationReady || runtimeBodyMesh == null)
			{
				return;
			}
			for (int i = 0; i < sourceVertices.Length; i++)
			{
				Vector3 rootPoint = meshToRoot.MultiplyPoint3x4(sourceVertices[i]);
				rootPoint = CurveDeathRootPoint(rootPoint, collapse01);
				deformedVertices[i] = rootToMesh.MultiplyPoint3x4(rootPoint);
			}
			runtimeBodyMesh.SetVertices(deformedVertices);
			runtimeBodyMesh.RecalculateNormals();
			runtimeBodyMesh.RecalculateBounds();
			for (int j = 0; j < featurePoses.Length; j++)
			{
				FeaturePose featurePose = featurePoses[j];
				if (!(featurePose.Transform == null))
				{
					Vector3 position = CurveDeathRootPoint(featurePose.RootPosition, collapse01);
					featurePose.Transform.SetPositionAndRotation(visualRoot.TransformPoint(position), visualRoot.rotation * featurePose.RootRotation);
				}
			}
		}

		private Vector3 CurveRootPoint(Vector3 rootPoint, float motion01)
		{
			Vector3 b = ((coilAmount > 0f) ? CoilRootPoint(rootPoint) : rootPoint);
			return Vector3.Lerp(CurveExtendedRootPoint(rootPoint, motion01), b, Mathf.SmoothStep(0f, 1f, coilAmount));
		}

		private Vector3 CurveExtendedRootPoint(Vector3 rootPoint, float motion01)
		{
			float num = Mathf.Clamp01((rootPoint.z - bodyMinimumZ) / bodyLength);
			float num2 = (headAtMaximumZ ? (1f - num) : num);
			float num3 = Mathf.Lerp(0.24f, 1f, Mathf.SmoothStep(0f, 1f, num2));
			float f = phase - num2 * bodyWaveCount * MathF.PI * 2f;
			rootPoint.x += Mathf.Sin(f) * bodyCurveAmplitude * num3 * motion01;
			return rootPoint;
		}

		private float CoilAlong(float z)
		{
			float num = Mathf.Clamp01((z - bodyMinimumZ) / bodyLength);
			if (!headAtMaximumZ)
			{
				return 1f - num;
			}
			return num;
		}

		private Quaternion FullCoilFrame(float t)
		{
			float f = t * MathF.PI * 2f * 2.1f;
			Vector3 vector = new Vector3(0f - Mathf.Sin(f), 0.16f, Mathf.Cos(f));
			return Quaternion.LookRotation(headAtMaximumZ ? vector : (-vector), Vector3.up);
		}

		private Quaternion CoilFrame(float z)
		{
			return Quaternion.Slerp(Quaternion.identity, FullCoilFrame(CoilAlong(z)), Mathf.SmoothStep(0f, 1f, coilAmount));
		}

		private Vector3 CoilRootPoint(Vector3 point)
		{
			float num = CoilAlong(point.z);
			float f = num * MathF.PI * 2f * 2.1f;
			float num2 = bodyLength * (0.065f + 0.02f * Mathf.Sin(num * MathF.PI));
			return new Vector3(bodyCenterX + Mathf.Cos(f) * num2, bodyCenterY + num * bodyLength * 0.1f, bodyMinimumZ + bodyLength * 0.5f + Mathf.Sin(f) * num2) + FullCoilFrame(num) * new Vector3(point.x - bodyCenterX, point.y - bodyCenterY, 0f);
		}

		private Vector3 CurveDeathRootPoint(Vector3 rootPoint, float collapse01)
		{
			float num = Mathf.Clamp01((rootPoint.z - bodyMinimumZ) / bodyLength);
			float num2 = (headAtMaximumZ ? (1f - num) : num);
			float num3 = Mathf.Lerp(0.34f, 1f, Mathf.SmoothStep(0f, 1f, num2));
			float f = configuredPhase01 * MathF.PI * 2f + 0.85f - num2 * bodyWaveCount * MathF.PI * 1.7f;
			rootPoint.x += Mathf.Sin(f) * bodyCurveAmplitude * num3 * Mathf.Lerp(0.35f, 1.65f, collapse01);
			rootPoint.y -= Mathf.Sin(num * MathF.PI) * 0.035f * collapse01;
			return rootPoint;
		}
	}
}
