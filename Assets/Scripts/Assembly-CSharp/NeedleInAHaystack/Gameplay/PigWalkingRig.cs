using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class PigWalkingRig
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

			internal bool swinging;
		}

		private readonly Transform visual;

		private readonly Transform body;

		private readonly Transform collisionRoot;

		private readonly Bounds bounds;

		private readonly Leg[] legs = new Leg[4];

		private readonly RaycastHit[] groundHits = new RaycastHit[16];

		private Vector3 previousPosition;

		private float cycle;

		private float blend;

		private float speed;

		private bool initialized;

		internal Transform[] Bones { get; }

		internal event Action<int, RaycastHit> FootPlanted;

		internal PigWalkingRig(Transform visual, Transform body, Transform head, Bounds bounds, List<Vector3> points)
		{
			this.visual = visual;
			this.body = body;
			this.bounds = bounds;
			PigNpcItem componentInParent = visual.GetComponentInParent<PigNpcItem>();
			collisionRoot = ((componentInParent != null) ? componentInParent.transform : visual);
			List<Transform> list = new List<Transform> { body, head };
			for (int i = 0; i < legs.Length; i++)
			{
				Bounds bounds2 = default;
				bool flag = false;
				foreach (Vector3 point in points)
				{
					if (!(point.y > bounds.min.y + bounds.size.y * 0.08f) && Sector(point) == i)
					{
						if (!flag)
						{
							bounds2 = new Bounds(point, Vector3.zero);
							flag = true;
						}
						else
						{
							bounds2.Encapsulate(point);
						}
					}
				}
				Vector3 vector = new Vector3(bounds2.center.x, bounds.min.y + bounds.size.y * 0.035f, bounds2.center.z);
				Vector3 vector2 = vector + new Vector3(0f, bounds.size.y * 0.39f, (i < 2) ? (-0.04f) : (-0.035f));
				Vector3 vector3 = Vector3.Lerp(vector2, vector, 0.53f) + Vector3.forward * ((i < 2) ? (-0.055f) : 0.055f);
				Leg leg = new Leg
				{
					hip = vector2,
					knee = vector3,
					foot = vector
				};
				string text = i switch
				{
					2 => "Left rear", 
					1 => "Right front", 
					0 => "Left front", 
					_ => "Right rear", 
				};
				leg.upper = Joint(text + " hip", body, vector2);
				leg.lower = Joint(text + " knee", leg.upper, vector3 - vector2);
				leg.hoof = Joint(text + " hoof", leg.lower, vector - vector3);
				list.Add(leg.upper);
				list.Add(leg.lower);
				list.Add(leg.hoof);
				legs[i] = leg;
			}
			Bones = list.ToArray();
			previousPosition = visual.position;
		}

		private static Transform Joint(string name, Transform parent, Vector3 local)
		{
			Transform transform = new GameObject(name).transform;
			transform.SetParent(parent, worldPositionStays: false);
			transform.localPosition = local;
			return transform;
		}

		private int Sector(Vector3 point)
		{
			return ((!(point.z >= bounds.center.z)) ? 2 : 0) + ((point.x >= bounds.center.x) ? 1 : 0);
		}

		internal BoneWeight Weights(Vector3 point)
		{
			int num = Sector(point);
			Leg leg = legs[num];
			float num2 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(leg.hip.y - 0.09f, leg.hip.y + 0.04f, point.y));
			float num3 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.055f, 0.13f, Mathf.Abs(point.x - leg.hip.x)));
			float num4 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.19f, Mathf.Abs(point.z - leg.hip.z)));
			float num5 = num2 * num3 * num4;
			if (num5 < 0.0001f)
			{
				float num6 = PigGrazingMotion.HeadWeight(point, bounds);
				return new BoneWeight
				{
					boneIndex0 = 0,
					boneIndex1 = 1,
					weight0 = 1f - num6,
					weight1 = num6
				};
			}
			float num7 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(leg.knee.y - 0.03f, leg.knee.y + 0.03f, point.y));
			float num8 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(leg.foot.y + 0.025f, leg.foot.y + 0.065f, point.y));
			return new BoneWeight
			{
				boneIndex0 = 0,
				weight0 = 1f - num5,
				boneIndex1 = 2 + num * 3,
				weight1 = num5 * (1f - num7),
				boneIndex2 = 3 + num * 3,
				weight2 = num5 * num7 * (1f - num8),
				boneIndex3 = 4 + num * 3,
				weight3 = num5 * num7 * num8
			};
		}

		internal void Update(bool moving, bool reset, float dt)
		{
			dt = Mathf.Clamp(dt, 0.0001f, 0.1f);
			Vector3 position = visual.position;
			float magnitude = Vector3.ProjectOnPlane(position - previousPosition, Vector3.up).magnitude;
			previousPosition = position;
			if (reset || magnitude > 1.5f)
			{
				blend = (speed = 0f);
				initialized = false;
				body.localPosition = Vector3.zero;
				Leg[] array = legs;
				foreach (Leg leg in array)
				{
					Transform upper = leg.upper;
					Transform lower = leg.lower;
					Quaternion quaternion = (leg.hoof.localRotation = Quaternion.identity);
					Quaternion localRotation = (lower.localRotation = quaternion);
					upper.localRotation = localRotation;
				}
				return;
			}
			float b = (moving ? Mathf.Min(4f, magnitude / dt) : 0f);
			speed = Mathf.Lerp(speed, b, 1f - Mathf.Exp(-12f * dt));
			blend = Mathf.MoveTowards(blend, (moving && speed > 0.04f) ? 1f : 0f, dt * 7f);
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
			float num = PigWalkMotion.Stride(speed);
			if (moving)
			{
				cycle = Mathf.Repeat(cycle + magnitude / num, 1f);
			}
			body.localPosition = Vector3.up * ((-0.06f + Mathf.Sin(cycle * MathF.PI * 4f) * 0.004f) * blend);
			for (int j = 0; j < legs.Length; j++)
			{
				Leg leg3 = legs[j];
				float num2 = PigWalkMotion.Phase(cycle, j);
				bool flag = num2 >= 0.64f;
				Vector3 b2;
				if (flag & moving)
				{
					if (!leg3.swinging)
					{
						leg3.swingStart = leg3.planted;
					}
					float num3 = (num2 - 0.64f) / 0.36f;
					Vector3 point = visual.TransformPoint(leg3.foot + Vector3.forward * (num * 0.64f * 0.5f));
					point = Ground(point);
					b2 = Vector3.Lerp(leg3.swingStart, point, Mathf.SmoothStep(0f, 1f, num3));
					b2.y += Mathf.Sin(num3 * MathF.PI) * 0.075f * blend;
					leg3.planted = point;
				}
				else
				{
					b2 = leg3.planted;
				}
				bool num4 = ((leg3.swinging && !flag) & moving) && blend > 0.25f;
				leg3.swinging = flag & moving;
				Vector3 vector = visual.TransformPoint(leg3.foot);
				if (blend <= 0.001f)
				{
					leg3.planted = vector;
				}
				b2 = Vector3.Lerp(vector, b2, blend);
				PigWalkMotion.SolveLeg(leg3.hip, leg3.knee, leg3.foot, body.InverseTransformPoint(b2), (j < 2) ? (-1f) : 1f, out var knee, out var foot);
				Quaternion quaternion3 = Quaternion.FromToRotation(leg3.knee - leg3.hip, knee - leg3.hip);
				Quaternion quaternion4 = Quaternion.FromToRotation(leg3.foot - leg3.knee, foot - knee);
				leg3.upper.localRotation = Quaternion.Slerp(Quaternion.identity, quaternion3, blend);
				leg3.lower.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(quaternion3) * quaternion4, blend);
				leg3.hoof.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(quaternion4), blend);
				if (num4 && TryGround(leg3.hoof.position, out var closestHit) && leg3.hoof.position.y - closestHit.point.y <= 0.18f * Mathf.Abs(visual.lossyScale.y))
				{
					FootPlanted?.Invoke(j, closestHit);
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
			int num = Physics.RaycastNonAlloc(point + Vector3.up * 0.45f, Vector3.down, groundHits, 1f, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = groundHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(collisionRoot) && !(raycastHit.normal.y < 0.55f) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					closestHit = raycastHit;
				}
			}
			return closestHit.collider != null;
		}
	}
}
