using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class DogMotionRig
	{
		private sealed class Part
		{
			internal Transform transform;

			internal Vector3 restPosition;

			internal Quaternion restRotation;

			internal bool Valid => transform != null;
		}

		private const float GroundProbeAbove = 0.35f;

		private const float GroundProbeBelow = 0.6f;

		private const float GroundProbeSide = 0.16f;

		private const float MaximumGroundTilt = 25f;

		private const float GroundFitRate = 10f;

		private static readonly RaycastHit[] GroundHits = new RaycastHit[12];

		private readonly Transform root;

		private readonly Transform visual;

		private readonly Part body;

		private readonly Part head;

		private readonly Part tail;

		private readonly Part earLeft;

		private readonly Part earRight;

		private readonly Part[] upper = new Part[4];

		private readonly Part[] middle = new Part[4];

		private readonly Part[] lower = new Part[4];

		private readonly GameObject tongue;

		private readonly GameObject collar;

		private readonly Vector3 frontShouldersInBodyParent;

		private readonly Vector3 frontWristsInBodyParent;

		private readonly Transform groundFrame;

		private readonly Vector3 groundFrameRestPosition;

		private readonly Quaternion groundFrameRestRotation;

		private readonly float frontFootZ;

		private readonly float hindFootZ;

		private readonly float sitRearZ;

		private float groundPitch;

		private float groundRoll;

		private float groundLift;

		private readonly System.Random idleRandom;

		private Vector3 previousPosition;

		private float previousYaw;

		private float cycle;

		private float blend;

		private float speed;

		private float time;

		private float sit01;

		private float grab01;

		private float happy01;

		private float perk01;

		private float wary01;

		private float turn;

		private float nextLookAt;

		private float lookYaw;

		private float lookTarget;

		private DogGait gait;

		private bool initialized;

		internal Transform Mouth { get; }

		internal Transform Head => head.transform;

		internal DogGait Gait => gait;

		internal float Speed => speed;

		internal bool CollarShown
		{
			get
			{
				if (collar != null)
				{
					return collar.activeSelf;
				}
				return false;
			}
		}

		internal event Action<Vector3, float> PawPlanted;

		private DogMotionRig(Transform root, Transform visual, Vector3 mouthRootLocal)
		{
			this.root = root;
			this.visual = visual;
			idleRandom = new System.Random(visual.GetInstanceID());
			body = Find("Body");
			if (!body.Valid && visual.GetComponent<Renderer>() != null)
			{
				body = new Part
				{
					transform = visual,
					restPosition = visual.localPosition,
					restRotation = visual.localRotation
				};
			}
			head = Find("Head");
			tail = Find("Tail");
			earLeft = Find("EarL");
			earRight = Find("EarR");
			string[] array = new string[4] { "LegFL", "LegFR", "LegHL", "LegHR" };
			for (int i = 0; i < 4; i++)
			{
				upper[i] = Find(array[i] + "_Upper");
				middle[i] = Find(array[i] + "_Middle");
				lower[i] = Find(array[i] + "_Lower");
			}
			SortLegs();
			tongue = FindTransform("Tongue")?.gameObject;
			collar = FindTransform("Collar")?.gameObject;
			frontShouldersInBodyParent = Average(upper, 0, body);
			frontWristsInBodyParent = Average(lower, 0, body);
			Vector3 vector = Average(upper, 2, body);
			frontFootZ = AverageZ(lower, 0);
			hindFootZ = AverageZ(lower, 2);
			sitRearZ = hindFootZ;
			if (body.Valid && body.transform.parent != null)
			{
				Transform parent = body.transform.parent;
				Vector3 position = frontWristsInBodyParent + AxisRotation(parent, root.right, -18f) * (frontShouldersInBodyParent - frontWristsInBodyParent) + AxisRotation(parent, root.right, -54f) * (vector - frontShouldersInBodyParent);
				sitRearZ = root.InverseTransformPoint(parent.TransformPoint(position)).z;
			}
			Transform transform = visual;
			while (transform != null && transform.parent != root)
			{
				transform = transform.parent;
			}
			if (transform != null && (!body.Valid || transform != body.transform))
			{
				groundFrame = transform;
				groundFrameRestPosition = transform.localPosition;
				groundFrameRestRotation = transform.localRotation;
			}
			Transform transform2 = new GameObject("Dog mouth").transform;
			transform2.SetParent(head.Valid ? head.transform : root, worldPositionStays: false);
			transform2.position = root.TransformPoint(mouthRootLocal);
			transform2.rotation = root.rotation * Quaternion.Euler(0f, 90f, 0f);
			Mouth = transform2;
			previousPosition = root.position;
			previousYaw = root.eulerAngles.y;
			nextLookAt = 2f + (float)idleRandom.NextDouble() * 3f;
		}

		internal static DogMotionRig Create(Transform root, Transform visual, Vector3 mouthRootLocal)
		{
			if (root == null || visual == null)
			{
				return null;
			}
			DogMotionRig dogMotionRig = new DogMotionRig(root, visual, mouthRootLocal);
			if (!dogMotionRig.body.Valid || !dogMotionRig.head.Valid)
			{
				return null;
			}
			for (int i = 0; i < 4; i++)
			{
				if (!dogMotionRig.upper[i].Valid || !dogMotionRig.lower[i].Valid)
				{
					return null;
				}
			}
			return dogMotionRig;
		}

		private Transform FindTransform(string name)
		{
			Transform[] componentsInChildren = visual.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				string text = transform.name;
				int num = text.IndexOf('.');
				if (num > 0)
				{
					text = text.Substring(0, num);
				}
				if (text == name)
				{
					return transform;
				}
			}
			return null;
		}

		private Part Find(string name)
		{
			Transform transform = FindTransform(name);
			return new Part
			{
				transform = transform,
				restPosition = ((transform != null) ? transform.localPosition : Vector3.zero),
				restRotation = ((transform != null) ? transform.localRotation : Quaternion.identity)
			};
		}

		private void SortLegs()
		{
			for (int i = 0; i < 4; i++)
			{
				for (int j = i + 1; j < 4; j++)
				{
					if (Order(upper[j]) < Order(upper[i]))
					{
						ref Part reference = ref upper[i];
						ref Part reference2 = ref upper[j];
						Part part = upper[j];
						Part part2 = upper[i];
						reference = part;
						reference2 = part2;
						reference = ref middle[i];
						ref Part reference3 = ref middle[j];
						part2 = middle[j];
						part = middle[i];
						reference = part2;
						reference3 = part;
						reference = ref lower[i];
						ref Part reference4 = ref lower[j];
						part = lower[j];
						part2 = lower[i];
						reference = part;
						reference4 = part2;
					}
				}
			}
		}

		private static Vector3 Average(Part[] parts, int first, Part body)
		{
			if (!body.Valid || body.transform.parent == null)
			{
				return Vector3.zero;
			}
			Vector3 zero = Vector3.zero;
			int num = 0;
			for (int i = first; i < first + 2; i++)
			{
				if (parts[i].Valid)
				{
					zero += body.transform.parent.InverseTransformPoint(parts[i].transform.position);
					num++;
				}
			}
			if (num <= 0)
			{
				return body.restPosition;
			}
			return zero / num;
		}

		private float AverageZ(Part[] parts, int first)
		{
			float num = 0f;
			int num2 = 0;
			for (int i = first; i < first + 2; i++)
			{
				if (parts[i].Valid)
				{
					num += root.InverseTransformPoint(parts[i].transform.position).z;
					num2++;
				}
			}
			if (num2 <= 0)
			{
				return 0f;
			}
			return num / (float)num2;
		}

		private float Order(Part part)
		{
			if (!part.Valid)
			{
				return float.MaxValue;
			}
			Vector3 vector = root.InverseTransformPoint(part.transform.position);
			return ((vector.z >= 0f) ? 0f : 10f) + ((vector.x < 0f) ? 0f : 1f);
		}

		internal void SetTamed(bool tamed)
		{
			if (collar != null && collar.activeSelf != tamed)
			{
				collar.SetActive(tamed);
			}
		}

		internal void Update(DogActivity activity, bool happy, float grabElapsed, bool carrying, float deltaTime)
		{
			float num = Mathf.Clamp(deltaTime, 0.0001f, 0.1f);
			time += num;
			Vector3 position = root.position;
			float magnitude = Vector3.ProjectOnPlane(position - previousPosition, Vector3.up).magnitude;
			float y = root.eulerAngles.y;
			float num2 = Mathf.DeltaAngle(previousYaw, y) / num;
			previousPosition = position;
			previousYaw = y;
			bool flag = magnitude > 3f || !initialized;
			if (flag)
			{
				initialized = true;
				speed = 0f;
				blend = 0f;
			}
			else
			{
				speed = Mathf.Lerp(speed, Mathf.Min(10f, magnitude / num), 1f - Mathf.Exp(-10f * num));
			}
			turn = Mathf.Lerp(turn, Mathf.Clamp(num2 / 180f, -1f, 1f), 1f - Mathf.Exp(-6f * num));
			bool flag2 = speed > 0.15f;
			gait = DogGaitMotion.ResolveGait(gait, speed);
			blend = Mathf.MoveTowards(blend, flag2 ? 1f : 0f, num * 5f);
			if (flag2)
			{
				cycle = Mathf.Repeat(cycle + magnitude / DogGaitMotion.Stride(speed, gait), 1f);
			}
			bool flag3 = !flag2 && (activity == DogActivity.Sit || activity == DogActivity.Curious || activity == DogActivity.Happy || activity == DogActivity.WaitForLocker);
			sit01 = Mathf.MoveTowards(sit01, flag3 ? 1f : 0f, num * 3.2f);
			grab01 = DogGaitMotion.Grab01(grabElapsed);
			happy01 = Mathf.MoveTowards(happy01, happy ? 1f : 0f, num * 4f);
			perk01 = Mathf.MoveTowards(perk01, (activity == DogActivity.Curious || activity == DogActivity.Seek) ? 1f : 0f, num * 3f);
			wary01 = Mathf.MoveTowards(wary01, (activity == DogActivity.Wary || activity == DogActivity.Flee || activity == DogActivity.Dodge) ? 1f : 0f, num * 4f);
			float num3 = DogGaitMotion.SitBody(sit01);
			float num4 = DogGaitMotion.SitLegs(sit01);
			FitToGround(num3, num, flag);
			Quaternion quaternion = GroundTip(root.right, root.forward);
			Vector3 vector = quaternion * root.right;
			Vector3 vector2 = quaternion * root.up;
			Vector3 vector3 = quaternion * root.forward;
			float num5 = cycle * MathF.PI * 2f;
			float num6 = 1f - sit01;
			if (body.Valid)
			{
				Transform parent = body.transform.parent;
				float num7 = Mathf.Sin(num5 * 2f) * DogGaitMotion.Bounce(gait) * blend + Mathf.Sin(time * MathF.PI * 2f / 1.9f) * 0.004f * (1f - blend);
				float num8 = ((gait == DogGait.Run) ? (Mathf.Sin(num5) * 7f * blend) : 0f);
				Quaternion quaternion2 = AxisRotation(parent, vector, 9f * grab01 + num8) * AxisRotation(parent, vector3, (0f - turn) * 6f * blend);
				Quaternion quaternion3 = AxisRotation(parent, vector, -54f * num3);
				Quaternion quaternion4 = AxisRotation(parent, vector, -18f * num3);
				Vector3 localPosition = frontWristsInBodyParent + quaternion4 * (frontShouldersInBodyParent - frontWristsInBodyParent) + quaternion3 * (body.restPosition - frontShouldersInBodyParent);
				localPosition += parent.InverseTransformVector(vector2) * num7;
				body.transform.localPosition = localPosition;
				body.transform.localRotation = quaternion3 * quaternion2 * body.restRotation;
			}
			float num9 = DogGaitMotion.Swing(gait);
			for (int i = 0; i < 4; i++)
			{
				bool num10 = i >= 2;
				float num11 = DogGaitMotion.Phase(cycle, i, gait);
				float num12 = (0f - Mathf.Sin(num11 * MathF.PI * 2f)) * num9 * blend;
				float num13 = Mathf.Max(0f, Mathf.Sin(num11 * MathF.PI * 2f)) * 48f * blend;
				float num14 = num12 * num6;
				float num15 = (num10 ? (0f - num13) : num13) * num6;
				if (num10)
				{
					num14 += -29f * num4;
					num15 += -135f * num4;
					Pose(middle[i], vector, 129f * num4);
				}
				else
				{
					num14 += 36f * num3;
					num15 += 18f * num3;
				}
				if (!num10)
				{
					num14 += -6f * grab01;
				}
				Pose(upper[i], vector, num14);
				Pose(lower[i], vector, num15);
				if (blend > 0.3f && Application.isPlaying && PawPlanted != null && Mathf.Repeat(num11 - magnitude / Mathf.Max(0.1f, DogGaitMotion.Stride(speed, gait)), 1f) > 0.5f && num11 <= 0.5f && lower[i].Valid)
				{
					PawPlanted(lower[i].transform.position, speed);
				}
			}
			if (head.Valid)
			{
				if (time >= nextLookAt)
				{
					nextLookAt = time + 1.5f + (float)idleRandom.NextDouble() * 4f;
					lookTarget = ((float)idleRandom.NextDouble() - 0.5f) * 50f;
				}
				lookYaw = Mathf.MoveTowards(lookYaw, lookTarget * (1f - blend) * (1f - grab01), num * 60f);
				float degrees = Mathf.Sin(num5 * 2f + 0.7f) * ((gait == DogGait.Walk) ? 4f : 6f) * blend + 58f * grab01 - 10f * perk01 + 14f * wary01 + 42f * num3;
				Transform parent2 = head.transform.parent;
				head.transform.localRotation = AxisRotation(parent2, vector2, lookYaw + turn * 18f) * AxisRotation(parent2, vector, degrees) * head.restRotation;
			}
			if (tail.Valid)
			{
				float degrees2 = DogGaitMotion.Wag(time, happy01 > 0.5f, carrying, wary01 > 0.5f) * Mathf.Lerp(1f, 0.6f, sit01);
				float degrees3 = Mathf.Lerp(12f * perk01, -38f, wary01) + ((gait == DogGait.Run) ? (-18f * blend) : 0f) + 3f * num3;
				Transform parent3 = tail.transform.parent;
				tail.transform.localRotation = AxisRotation(parent3, vector2, degrees2) * AxisRotation(parent3, vector, degrees3) * tail.restRotation;
			}
			float num16 = Mathf.Sin(num5 * 2f + 1.3f) * 9f * blend;
			float num17 = -14f * perk01 + 24f * wary01;
			Ear(earLeft, vector, vector3, num16 + num17, 1f);
			Ear(earRight, vector, vector3, num16 + num17, -1f);
			if (tongue != null)
			{
				bool flag4 = !carrying && grab01 < 0.05f && (happy01 > 0.5f || (gait != DogGait.Walk && blend > 0.5f));
				if (tongue.activeSelf != flag4)
				{
					tongue.SetActive(flag4);
				}
			}
		}

		private void Ear(Part ear, Vector3 right, Vector3 forward, float pitch, float side)
		{
			if (ear.Valid)
			{
				Transform parent = ear.transform.parent;
				ear.transform.localRotation = AxisRotation(parent, forward, side * 6f * wary01) * AxisRotation(parent, right, pitch) * ear.restRotation;
			}
		}

		private void FitToGround(float sitBody, float dt, bool snap)
		{
			if (groundFrame == null)
			{
				return;
			}
			float num = Mathf.Lerp(hindFootZ, sitRearZ, sitBody);
			float num2 = frontFootZ - num;
			float num3 = 0f;
			float num4 = 0f;
			float b = 0f;
			float y = root.position.y;
			if (num2 > 0.05f && TrySampleGround(0f, frontFootZ, y, out var height) && TrySampleGround(0f, num, y, out var height2))
			{
				num3 = Mathf.Atan2(height - height2, num2) * 57.29578f;
				b = height2 + (height - height2) * ((0f - num) / num2) - y;
				float z = (frontFootZ + num) * 0.5f;
				if (TrySampleGround(-0.16f, z, y, out var height3) && TrySampleGround(0.16f, z, y, out var height4))
				{
					num4 = Mathf.Atan2(height4 - height3, 0.32f) * 57.29578f;
				}
				if (Mathf.Abs(num3) > 25f || Mathf.Abs(num4) > 25f)
				{
					num3 = 0f;
					num4 = 0f;
					b = 0f;
				}
			}
			float t = (snap ? 1f : (1f - Mathf.Exp(-10f * dt)));
			groundPitch = Mathf.Lerp(groundPitch, num3, t);
			groundRoll = Mathf.Lerp(groundRoll, num4, t);
			groundLift = Mathf.Lerp(groundLift, b, t);
			Transform parent = groundFrame.parent;
			Quaternion quaternion = GroundTip(parent.InverseTransformDirection(root.right), parent.InverseTransformDirection(root.forward));
			groundFrame.localRotation = quaternion * groundFrameRestRotation;
			groundFrame.localPosition = quaternion * groundFrameRestPosition + parent.InverseTransformVector(Vector3.up) * groundLift;
		}

		private Quaternion GroundTip(Vector3 right, Vector3 forward)
		{
			return Quaternion.AngleAxis(0f - groundPitch, right) * Quaternion.AngleAxis(groundRoll, forward);
		}

		private bool TrySampleGround(float x, float z, float rootY, out float height)
		{
			height = rootY;
			Vector3 vector = root.TransformPoint(new Vector3(x, 0f, z));
			int num = Physics.RaycastNonAlloc(new Vector3(vector.x, rootY + 0.35f, vector.z), Vector3.down, GroundHits, 0.95000005f, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = GroundHits[i];
				Collider collider = raycastHit.collider;
				if (!(collider == null) && !(raycastHit.distance >= num2) && !(raycastHit.normal.y < 0.3f) && !collider.transform.IsChildOf(root) && PigNpcItem.IsStableWalkingSupport(collider) && !(collider.GetComponentInParent<DogNpcItem>() != null) && !(collider.GetComponentInParent<PigNpcItem>() != null) && !(collider.GetComponentInParent<HorseNpcItem>() != null))
				{
					num2 = raycastHit.distance;
					height = raycastHit.point.y;
				}
			}
			float num3 = Mathf.Sqrt(x * x + z * z);
			if (float.IsFinite(num2))
			{
				return Mathf.Abs(height - rootY) <= num3 * Mathf.Tan(0.43633232f) + 0.05f;
			}
			return false;
		}

		private static void Pose(Part part, Vector3 worldAxis, float degrees)
		{
			if (part.Valid)
			{
				part.transform.localRotation = AxisRotation(part.transform.parent, worldAxis, degrees) * part.restRotation;
			}
		}

		private static Quaternion AxisRotation(Transform parent, Vector3 worldAxis, float degrees)
		{
			Vector3 axis = ((parent != null) ? parent.InverseTransformDirection(worldAxis) : worldAxis);
			return Quaternion.AngleAxis(degrees, axis);
		}
	}
}
