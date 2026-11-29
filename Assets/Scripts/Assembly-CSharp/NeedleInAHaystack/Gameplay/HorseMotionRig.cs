using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class HorseMotionRig
	{
		private sealed class Leg
		{
			internal Transform upper;

			internal Transform lower;

			internal Transform hoof;

			internal Vector3 hip;

			internal Vector3 knee;

			internal Vector3 foot;

			internal Vector3 planted;

			internal Vector3 swingStart;

			internal float bendSign;

			internal float halfWidth;

			internal float halfLength;

			internal bool swinging;
		}

		private static readonly Dictionary<(Mesh, Matrix4x4), Mesh> Skins = new Dictionary<(Mesh, Matrix4x4), Mesh>();

		private const int TailBoneIndex = 14;

		private readonly Transform visual;

		private readonly Transform body;

		private readonly Transform head;

		private readonly Transform tail;

		private readonly Transform collisionRoot;

		private readonly Bounds bounds;

		private readonly Leg[] legs = new Leg[4];

		private readonly RaycastHit[] groundHits = new RaycastHit[16];

		private readonly float neckStartZ;

		private readonly float neckEndZ;

		private readonly float chestY;

		private readonly float chestTopY;

		private readonly Vector3 tailRoot;

		private readonly bool hasTail;

		private readonly System.Random idleRandom;

		private Vector3 previousPosition;

		private float cycle;

		private float blend;

		private float speed;

		private float idleTime;

		private float nextStampAt;

		private float stampStartedAt = float.NegativeInfinity;

		private float nextSwishAt;

		private float swishStartedAt = float.NegativeInfinity;

		private float headSwaySeed;

		private float nextTossAt;

		private float tossStartedAt = float.NegativeInfinity;

		private int stampLeg = -1;

		private bool initialized;

		private HorseGait gait;

		internal Transform BodyJoint => body;

		internal HorseGait Gait => gait;

		private Transform[] Bones
		{
			get
			{
				List<Transform> list = new List<Transform>(15) { body, head };
				Leg[] array = legs;
				foreach (Leg leg in array)
				{
					list.Add(leg.upper);
					list.Add(leg.lower);
					list.Add(leg.hoof);
				}
				list.Add(tail);
				return list.ToArray();
			}
		}

		internal event Action<RaycastHit, float> HoofPlanted;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetCache()
		{
			foreach (Mesh value in Skins.Values)
			{
				if (value != null)
				{
					UnityEngine.Object.Destroy(value);
				}
			}
			Skins.Clear();
		}

		private HorseMotionRig(Transform visual, Transform collisionRoot, Bounds bounds, List<Vector3> points, Vector3? tailRoot)
		{
			this.visual = visual;
			this.collisionRoot = ((collisionRoot != null) ? collisionRoot : visual);
			this.bounds = bounds;
			idleRandom = new System.Random(visual.GetInstanceID());
			headSwaySeed = (float)idleRandom.NextDouble() * 100f;
			nextStampAt = Mathf.Lerp(7f, 16f, (float)idleRandom.NextDouble());
			nextSwishAt = Mathf.Lerp(1f, 9f, (float)idleRandom.NextDouble());
			nextTossAt = 4f + (float)idleRandom.NextDouble() * 8f;
			body = Joint("Horse rest joint", visual, Vector3.zero);
			float num = bounds.min.y + bounds.size.y * 0.08f;
			float num2 = float.NegativeInfinity;
			float num3 = float.PositiveInfinity;
			foreach (Vector3 point in points)
			{
				if (!(point.y > num))
				{
					num2 = Mathf.Max(num2, point.z);
					num3 = Mathf.Min(num3, point.z);
				}
			}
			float num4 = ((float.IsFinite(num2) && float.IsFinite(num3)) ? ((num2 + num3) * 0.5f) : bounds.center.z);
			float num5 = bounds.min.y + bounds.size.y * 0.43f;
			Bounds[] array = new Bounds[4];
			bool[] array2 = new bool[4];
			foreach (Vector3 point2 in points)
			{
				if (!(point2.y > num))
				{
					int num6 = ((!(point2.z >= num4)) ? 2 : 0) + ((point2.x >= bounds.center.x) ? 1 : 0);
					if (!array2[num6])
					{
						array[num6] = new Bounds(point2, Vector3.zero);
						array2[num6] = true;
					}
					else
					{
						array[num6].Encapsulate(point2);
					}
				}
			}
			for (int i = 0; i < legs.Length; i++)
			{
				bool flag = i < 2;
				Bounds bounds2 = (array2[i] ? array[i] : new Bounds(new Vector3(bounds.center.x + ((i % 2 == 0) ? (-1f) : 1f) * bounds.extents.x * 0.45f, bounds.min.y, flag ? (num4 + bounds.extents.z * 0.35f) : (num4 - bounds.extents.z * 0.35f)), new Vector3(0.12f, 0.05f, 0.12f)));
				Vector3 vector = new Vector3(bounds2.center.x, bounds.min.y + bounds.size.y * 0.035f, bounds2.center.z);
				Vector3 vector2 = new Vector3(vector.x, num5, vector.z);
				Vector3 vector3 = Vector3.Lerp(vector2, vector, 0.52f) + Vector3.forward * (flag ? 0.02f : (-0.05f));
				Leg leg = new Leg
				{
					hip = vector2,
					knee = vector3,
					foot = vector,
					bendSign = (flag ? 1f : (-1f)),
					halfWidth = Mathf.Max(0.05f, bounds2.extents.x + 0.02f),
					halfLength = Mathf.Max(0.05f, bounds2.extents.z + 0.03f)
				};
				string text = i switch
				{
					2 => "Left hind", 
					1 => "Right front", 
					0 => "Left front", 
					_ => "Right hind", 
				};
				leg.upper = Joint(text + " hip", body, vector2);
				leg.lower = Joint(text + " knee", leg.upper, vector3 - vector2);
				leg.hoof = Joint(text + " hoof", leg.lower, vector - vector3);
				legs[i] = leg;
			}
			float num7 = Mathf.Max(legs[0].hip.z, legs[1].hip.z);
			neckStartZ = num7 + 0.04f;
			neckEndZ = num7 + Mathf.Max(0.18f, bounds.size.z * 0.1f);
			chestY = num5 + bounds.size.y * 0.05f;
			chestTopY = num5 + bounds.size.y * 0.2f;
			head = Joint("Horse neck joint", body, new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, 0.6f), num7 + bounds.size.z * 0.08f));
			hasTail = tailRoot.HasValue;
			this.tailRoot = tailRoot ?? new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, 0.68f), bounds.min.z);
			tail = Joint("Horse tail joint", body, this.tailRoot);
			previousPosition = visual.position;
		}

		private static Transform Joint(string name, Transform parent, Vector3 local)
		{
			Transform transform = new GameObject(name).transform;
			transform.SetParent(parent, worldPositionStays: false);
			transform.localPosition = local;
			return transform;
		}

		private BoneWeight Weights(Vector3 point, bool tailMesh)
		{
			if (tailMesh && hasTail && point.z < tailRoot.z + 0.06f)
			{
				float num = HorseGaitMotion.TailWeight(point, tailRoot);
				return new BoneWeight
				{
					boneIndex0 = 0,
					weight0 = 1f - num,
					boneIndex1 = 14,
					weight1 = num
				};
			}
			int num2 = ((!(point.z >= (legs[0].hip.z + legs[2].hip.z) * 0.5f)) ? 2 : 0) + ((point.x >= bounds.center.x) ? 1 : 0);
			Leg leg = legs[num2];
			float num3 = 1f - HorseGaitMotion.Smooth01(Mathf.InverseLerp(leg.hip.y - 0.14f, leg.hip.y + 0.04f, point.y));
			float num4 = 1f - HorseGaitMotion.Smooth01(Mathf.InverseLerp(leg.halfWidth, leg.halfWidth + 0.09f, Mathf.Abs(point.x - leg.hip.x)));
			float num5 = 1f - HorseGaitMotion.Smooth01(Mathf.InverseLerp(leg.halfLength, leg.halfLength + 0.1f, Mathf.Abs(point.z - leg.hip.z)));
			float num6 = num3 * num4 * num5;
			if (num6 < 0.0001f)
			{
				float num7 = HorseGaitMotion.HeadWeight(point, neckStartZ, neckEndZ, chestY, chestTopY);
				return new BoneWeight
				{
					boneIndex0 = 0,
					boneIndex1 = 1,
					weight0 = 1f - num7,
					weight1 = num7
				};
			}
			float num8 = 1f - HorseGaitMotion.Smooth01(Mathf.InverseLerp(leg.knee.y - 0.04f, leg.knee.y + 0.04f, point.y));
			float num9 = 1f - HorseGaitMotion.Smooth01(Mathf.InverseLerp(leg.foot.y + 0.03f, leg.foot.y + 0.08f, point.y));
			return new BoneWeight
			{
				boneIndex0 = 0,
				weight0 = 1f - num6,
				boneIndex1 = 2 + num2 * 3,
				weight1 = num6 * (1f - num8),
				boneIndex2 = 3 + num2 * 3,
				weight2 = num6 * num8 * (1f - num9),
				boneIndex3 = 4 + num2 * 3,
				weight3 = num6 * num8 * num9
			};
		}

		private static bool IsTailMesh(MeshRenderer renderer)
		{
			if (renderer != null && renderer.sharedMaterial != null)
			{
				return renderer.sharedMaterial.name.IndexOf("Mane", StringComparison.OrdinalIgnoreCase) >= 0;
			}
			return false;
		}

		internal static HorseMotionRig Create(Transform visual, Transform collisionRoot)
		{
			if (visual == null)
			{
				return null;
			}
			MeshFilter[] componentsInChildren = visual.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			Bounds bounds = default;
			bool flag = false;
			List<Vector3> list = new List<Vector3>(4096);
			List<Vector3> list2 = new List<Vector3>(256);
			MeshFilter[] array = componentsInChildren;
			foreach (MeshFilter meshFilter in array)
			{
				if (meshFilter.sharedMesh == null || !meshFilter.sharedMesh.isReadable)
				{
					continue;
				}
				Matrix4x4 matrix4x = visual.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
				bool flag2 = IsTailMesh(meshFilter.GetComponent<MeshRenderer>());
				Vector3[] vertices = meshFilter.sharedMesh.vertices;
				foreach (Vector3 point in vertices)
				{
					Vector3 vector = matrix4x.MultiplyPoint3x4(point);
					list.Add(vector);
					if (flag2)
					{
						list2.Add(vector);
					}
					if (!flag)
					{
						bounds = new Bounds(vector, Vector3.zero);
						flag = true;
					}
					else
					{
						bounds.Encapsulate(vector);
					}
				}
			}
			if (!flag)
			{
				return null;
			}
			Vector3? vector2 = null;
			float num = bounds.min.z + bounds.size.z * 0.07f;
			foreach (Vector3 item2 in list2)
			{
				if (!(item2.z > num) && (!vector2.HasValue || item2.y > vector2.Value.y))
				{
					vector2 = new Vector3(bounds.center.x, item2.y, item2.z);
				}
			}
			HorseMotionRig horseMotionRig = new HorseMotionRig(visual, collisionRoot, bounds, list, vector2);
			Transform[] bones = horseMotionRig.Bones;
			Quaternion quaternion = Quaternion.Euler(70f, 0f, 0f);
			array = componentsInChildren;
			foreach (MeshFilter meshFilter2 in array)
			{
				Mesh sharedMesh = meshFilter2.sharedMesh;
				MeshRenderer component = meshFilter2.GetComponent<MeshRenderer>();
				if (sharedMesh == null || !sharedMesh.isReadable || component == null)
				{
					continue;
				}
				bool tailMesh = IsTailMesh(component);
				Matrix4x4 item = horseMotionRig.body.worldToLocalMatrix * meshFilter2.transform.localToWorldMatrix;
				(Mesh, Matrix4x4) key = (sharedMesh, item);
				if (!Skins.TryGetValue(key, out var value) || value == null || value.bindposes.Length != bones.Length)
				{
					value = UnityEngine.Object.Instantiate(sharedMesh);
					value.name = sharedMesh.name + " horse skin";
					value.hideFlags = HideFlags.HideAndDontSave;
					Vector3[] vertices2 = sharedMesh.vertices;
					Vector3[] normals = sharedMesh.normals;
					Vector4[] tangents = sharedMesh.tangents;
					BoneWeight[] array2 = new BoneWeight[vertices2.Length];
					Bounds bounds2 = new Bounds(item.MultiplyPoint3x4(vertices2[0]), Vector3.zero);
					Matrix4x4 transpose = item.inverse.transpose;
					Vector3 localPosition = horseMotionRig.head.localPosition;
					for (int k = 0; k < vertices2.Length; k++)
					{
						Vector3 vector3 = (vertices2[k] = item.MultiplyPoint3x4(vertices2[k]));
						if (k < normals.Length)
						{
							normals[k] = transpose.MultiplyVector(normals[k]).normalized;
						}
						if (k < tangents.Length)
						{
							Vector3 normalized = item.MultiplyVector(tangents[k]).normalized;
							tangents[k] = new Vector4(normalized.x, normalized.y, normalized.z, tangents[k].w);
						}
						array2[k] = horseMotionRig.Weights(vector3, tailMesh);
						float t = HorseGaitMotion.HeadWeight(vector3, horseMotionRig.neckStartZ, horseMotionRig.neckEndZ, horseMotionRig.chestY, horseMotionRig.chestTopY);
						Vector3 b = localPosition + quaternion * (vector3 - localPosition);
						bounds2.Encapsulate(vector3);
						bounds2.Encapsulate(Vector3.Lerp(vector3, b, t));
					}
					bounds2.Expand(new Vector3(0.6f, 0.5f, 0.9f));
					value.vertices = vertices2;
					value.normals = normals;
					value.tangents = tangents;
					value.boneWeights = array2;
					Matrix4x4[] array3 = new Matrix4x4[bones.Length];
					for (int l = 0; l < bones.Length; l++)
					{
						array3[l] = bones[l].worldToLocalMatrix * horseMotionRig.body.localToWorldMatrix;
					}
					value.bindposes = array3;
					value.bounds = bounds2;
					Skins[key] = value;
				}
				GameObject gameObject = new GameObject("Horse surface");
				gameObject.layer = meshFilter2.gameObject.layer;
				gameObject.transform.SetParent(visual, worldPositionStays: false);
				SkinnedMeshRenderer skinnedMeshRenderer = gameObject.AddComponent<SkinnedMeshRenderer>();
				skinnedMeshRenderer.sharedMesh = value;
				skinnedMeshRenderer.sharedMaterials = component.sharedMaterials;
				skinnedMeshRenderer.bones = bones;
				skinnedMeshRenderer.rootBone = horseMotionRig.body;
				skinnedMeshRenderer.localBounds = value.bounds;
				skinnedMeshRenderer.quality = SkinQuality.Bone4;
				skinnedMeshRenderer.shadowCastingMode = component.shadowCastingMode;
				skinnedMeshRenderer.receiveShadows = component.receiveShadows;
				skinnedMeshRenderer.lightProbeUsage = component.lightProbeUsage;
				skinnedMeshRenderer.reflectionProbeUsage = component.reflectionProbeUsage;
				skinnedMeshRenderer.renderingLayerMask = component.renderingLayerMask;
				skinnedMeshRenderer.enabled = component.enabled;
				component.enabled = false;
			}
			return horseMotionRig;
		}

		internal void Update(float headPitch, float deltaTime)
		{
			float num = Mathf.Clamp(deltaTime, 0.0001f, 0.1f);
			Vector3 position = visual.position;
			float magnitude = Vector3.ProjectOnPlane(position - previousPosition, Vector3.up).magnitude;
			previousPosition = position;
			if (magnitude > 3f)
			{
				blend = (speed = 0f);
				initialized = false;
				stampLeg = -1;
				body.localPosition = Vector3.zero;
				body.localRotation = Quaternion.identity;
				Leg[] array = legs;
				foreach (Leg leg in array)
				{
					Transform upper = leg.upper;
					Transform lower = leg.lower;
					Quaternion quaternion = (leg.hoof.localRotation = Quaternion.identity);
					Quaternion localRotation = (lower.localRotation = quaternion);
					upper.localRotation = localRotation;
				}
				head.localRotation = Quaternion.Euler(headPitch, 0f, 0f);
				tail.localRotation = Quaternion.identity;
				return;
			}
			float b = Mathf.Min(14f, magnitude / num);
			speed = Mathf.Lerp(speed, b, 1f - Mathf.Exp(-10f * num));
			bool flag = speed > 0.12f;
			gait = HorseGaitMotion.ResolveGait(gait, speed);
			blend = Mathf.MoveTowards(blend, flag ? 1f : 0f, num * 5f);
			idleTime += num;
			float num2 = 1f - blend;
			if (!initialized)
			{
				Leg[] array = legs;
				foreach (Leg leg2 in array)
				{
					leg2.planted = Ground(visual.TransformPoint(leg2.foot));
					leg2.swinging = false;
				}
				initialized = true;
			}
			float num3 = HorseGaitMotion.Stride(speed, gait);
			float num4 = HorseGaitMotion.Stance(gait);
			float num5 = HorseGaitMotion.Lift(speed);
			if (flag)
			{
				cycle = Mathf.Repeat(cycle + magnitude / num3, 1f);
			}
			float num6 = cycle * MathF.PI * 2f;
			float num7 = ((gait == HorseGait.Gallop) ? (Mathf.Abs(Mathf.Sin(num6)) * 2f - 1f) : Mathf.Sin(num6 * 2f)) * HorseGaitMotion.Bounce(gait) * blend + HorseGaitMotion.Breath(idleTime) * num2;
			body.localPosition = Vector3.up * num7;
			float num8 = ((gait == HorseGait.Gallop) ? (Mathf.Sin(num6) * 4f) : ((gait == HorseGait.Trot) ? (Mathf.Sin(num6) * 1.5f) : 0f));
			float num9 = Mathf.Sin(idleTime * MathF.PI * 2f / 8.5f) * 0.9f;
			body.localRotation = Quaternion.Euler(num8 * blend, 0f, num9 * num2);
			float num10 = Mathf.Sin(num6 * 2f + 0.6f) * ((gait == HorseGait.Walk) ? 4.5f : 3f) * blend;
			float num11 = Mathf.Clamp01(headPitch / 12f);
			float num12 = num2 * (1f - num11);
			float y = (Mathf.PerlinNoise(headSwaySeed, idleTime * 0.11f) - 0.5f) * 2f * 9f * num12;
			float num13 = (Mathf.PerlinNoise(headSwaySeed + 7.3f, idleTime * 0.15f) - 0.5f) * 2f * 4f * num12;
			if (idleTime >= nextTossAt)
			{
				tossStartedAt = idleTime;
				nextTossAt = idleTime + 6f + (float)idleRandom.NextDouble() * 9f;
			}
			float num14 = idleTime - tossStartedAt;
			float num15 = ((num14 > 0f && num14 < 0.7f) ? ((0f - Mathf.Sin(num14 / 0.7f * MathF.PI)) * 9f * num12) : 0f);
			head.localRotation = Quaternion.Euler(headPitch + num10 + num13 + num15, y, 0f);
			if (idleTime >= nextSwishAt)
			{
				swishStartedAt = idleTime;
				nextSwishAt = idleTime + Mathf.Lerp(3.5f, 9f, (float)idleRandom.NextDouble());
			}
			float num16 = HorseGaitMotion.Swish(idleTime - swishStartedAt);
			float num17 = ((gait == HorseGait.Gallop) ? 38f : ((gait == HorseGait.Trot) ? 18f : 4f));
			float num18 = Mathf.Sin(num6) * 7f * blend + Mathf.Sin(idleTime * 1.3f) * 3f * num2;
			tail.localRotation = Quaternion.Euler((0f - num17) * blend, num16 + num18, 0f);
			if (blend > 0.05f)
			{
				stampLeg = -1;
			}
			else if (stampLeg < 0 && idleTime >= nextStampAt)
			{
				stampLeg = idleRandom.Next(0, legs.Length);
				stampStartedAt = idleTime;
			}
			if (stampLeg >= 0 && idleTime - stampStartedAt >= 0.5f)
			{
				Leg leg3 = legs[stampLeg];
				if (Application.isPlaying && TryGround(leg3.hoof.position, out var closestHit))
				{
					HoofPlanted?.Invoke(closestHit, 0f);
				}
				stampLeg = -1;
				nextStampAt = idleTime + Mathf.Lerp(7f, 16f, (float)idleRandom.NextDouble());
			}
			for (int j = 0; j < legs.Length; j++)
			{
				Leg leg4 = legs[j];
				float num19 = HorseGaitMotion.Phase(cycle, j, gait);
				bool flag2 = num19 >= num4;
				Vector3 b2;
				if (flag2 & flag)
				{
					if (!leg4.swinging)
					{
						leg4.swingStart = leg4.planted;
					}
					float num20 = (num19 - num4) / (1f - num4);
					Vector3 vector = Ground(visual.TransformPoint(leg4.foot + Vector3.forward * (num3 * num4 * 0.5f)));
					b2 = Vector3.Lerp(leg4.swingStart, vector, Mathf.SmoothStep(0f, 1f, num20));
					b2.y += Mathf.Sin(num20 * MathF.PI) * num5 * blend;
					leg4.planted = vector;
				}
				else
				{
					b2 = leg4.planted;
				}
				bool num21 = ((leg4.swinging && !flag2) & flag) && blend > 0.25f;
				leg4.swinging = flag2 & flag;
				Vector3 vector2 = visual.TransformPoint(leg4.foot);
				if (blend <= 0.001f)
				{
					leg4.planted = vector2;
				}
				float t = blend;
				if (j == stampLeg)
				{
					t = 1f;
					b2 = vector2 + Vector3.up * HorseGaitMotion.StampHeight(idleTime - stampStartedAt);
				}
				else
				{
					b2 = Vector3.Lerp(vector2, b2, blend);
				}
				PigWalkMotion.SolveLeg(leg4.hip, leg4.knee, leg4.foot, body.InverseTransformPoint(b2), leg4.bendSign, out var knee, out var foot);
				Quaternion quaternion3 = Quaternion.FromToRotation(leg4.knee - leg4.hip, knee - leg4.hip);
				Quaternion quaternion4 = Quaternion.FromToRotation(leg4.foot - leg4.knee, foot - knee);
				leg4.upper.localRotation = Quaternion.Slerp(Quaternion.identity, quaternion3, t);
				leg4.lower.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(quaternion3) * quaternion4, t);
				leg4.hoof.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(quaternion4), t);
				if (num21 && Application.isPlaying && TryGround(leg4.hoof.position, out var closestHit2) && leg4.hoof.position.y - closestHit2.point.y <= 0.25f)
				{
					FootstepDust.Emit(closestHit2.point, closestHit2.normal, FootstepDust.ClassifySurface(closestHit2.collider), crouched: false);
					HoofPlanted?.Invoke(closestHit2, speed);
				}
			}
		}

		private Vector3 Ground(Vector3 point)
		{
			if (TryGround(point, out var closestHit))
			{
				point.y = closestHit.point.y + bounds.size.y * 0.035f * Mathf.Abs(visual.lossyScale.y) + 0.012f;
			}
			return point;
		}

		private bool TryGround(Vector3 point, out RaycastHit closestHit)
		{
			closestHit = default;
			int num = Physics.RaycastNonAlloc(point + Vector3.up * 0.6f, Vector3.down, groundHits, 1.4f, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = groundHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(collisionRoot) && !(raycastHit.normal.y < 0.55f) && !(raycastHit.collider.GetComponentInParent<PhysicsPlayerController>() != null) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					closestHit = raycastHit;
				}
			}
			return closestHit.collider != null;
		}
	}
}
