using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class AutomationArmRig : MonoBehaviour
	{
		public readonly struct JointPose
		{
			internal readonly Quaternion Shoulder;

			internal readonly Quaternion Elbow;

			internal readonly Quaternion Wrist;

			internal JointPose(Quaternion shoulder, Quaternion elbow, Quaternion wrist)
			{
				Shoulder = shoulder;
				Elbow = elbow;
				Wrist = wrist;
			}
		}

		private Transform shoulder;

		private Transform elbow;

		private Transform wrist;

		private Transform left;

		private Transform right;

		private Transform leftTip;

		private Transform rightTip;

		private Quaternion shoulderRest;

		private Quaternion elbowRest;

		private Vector3 upperRest;

		private Vector3 forearmRest;

		private Vector3 gripLocal;

		private float upperLength;

		private float forearmLength;

		private float reachMultiplier = 1f;

		private float modelUpper;

		private float modelForearm;

		private Vector3 modelShoulderScale;

		private Vector3 modelElbowScale;

		private Vector3 modelWristScale;

		private static readonly Dictionary<int, bool> remadeMovingCollider = new Dictionary<int, bool>();

		private Transform[] restJoints;

		private Quaternion[] restRotations;

		private Vector3 restGripLocal;

		private Vector3 gripDirection;

		private Vector3? clawPalm;

		private Vector3? clawTip;

		private Vector3? gripOverride;

		private float cargoClosed = 1f;

		private Vector3 GripOffset => gripOverride ?? Vector3.Scale(gripLocal, wrist.lossyScale);

		public float CargoWidth { get; private set; } = 0.625f;

		public Vector3 Shoulder => shoulder.position;

		public Vector3 Elbow => elbow.position;

		public Vector3 Wrist => wrist.position;

		public Vector3 Grip => wrist.position + wrist.rotation * GripOffset;

		public Quaternion CargoRotation => wrist.rotation * Quaternion.FromToRotation(Vector3.down, gripDirection);

		public bool Ready
		{
			get
			{
				if (shoulder != null && elbow != null)
				{
					return wrist != null;
				}
				return false;
			}
		}

		public Vector3 RestGrip => base.transform.TransformPoint(restGripLocal);

		public float MaximumReach => upperLength + forearmLength + GripOffset.magnitude - 0.02f;

		internal IReadOnlyList<Transform> AnimatedJoints => restJoints ?? Array.Empty<Transform>();

		public bool IsMovingPart(Collider collider)
		{
			if (collider == null || !Ready)
			{
				return false;
			}
			if (!collider.transform.IsChildOf(shoulder))
			{
				return IsRemadeMovingCollider(collider);
			}
			return true;
		}

		private static bool IsRemadeMovingCollider(Collider collider)
		{
			int instanceID = collider.GetInstanceID();
			if (remadeMovingCollider.TryGetValue(instanceID, out var value))
			{
				return value;
			}
			if (remadeMovingCollider.Count > 16384)
			{
				remadeMovingCollider.Clear();
			}
			string text = collider.transform.name;
			value = text.StartsWith("COL_") && text != "COL_Base";
			remadeMovingCollider[instanceID] = value;
			return value;
		}

		public void SetReachLevel(int level)
		{
			if (!Ready)
			{
				return;
			}
			float num = 1.44f * AutomationBalance.ReachMultiplier(level);
			if (Mathf.Approximately(num, reachMultiplier))
			{
				return;
			}
			float num2 = 1.44f * AutomationBalance.ReachMultiplier(1);
			float num3 = (modelUpper + modelForearm) * num;
			float num4 = Mathf.Min(num3, Mathf.Abs(modelUpper - modelForearm) * num2);
			float num5 = (num3 + num4) * 0.5f;
			float num6 = (num3 - num4) * 0.5f;
			if (modelForearm > modelUpper)
			{
				float num7 = num6;
				float num8 = num5;
				num5 = num7;
				num6 = num8;
			}
			float num9 = num5 / Mathf.Max(0.0001f, modelUpper);
			float num10 = num6 / Mathf.Max(0.0001f, modelForearm);
			shoulder.localScale = modelShoulderScale * num9;
			elbow.localScale = modelElbowScale * (num10 / num9);
			wrist.localScale = modelWristScale * (num / num10);
			upperLength = num5;
			forearmLength = num6;
			reachMultiplier = num;
			if (restJoints != null)
			{
				Quaternion[] array = new Quaternion[restJoints.Length];
				for (int i = 0; i < restJoints.Length; i++)
				{
					array[i] = restJoints[i].localRotation;
				}
				for (int j = 0; j < restJoints.Length; j++)
				{
					restJoints[j].localRotation = restRotations[j];
				}
				restGripLocal = base.transform.InverseTransformPoint(Grip);
				for (int k = 0; k < restJoints.Length; k++)
				{
					restJoints[k].localRotation = array[k];
				}
			}
		}

		internal static float ClawGripDistance(float clawLength, float width)
		{
			float num = width * 0.5f;
			if (width < 0.2f)
			{
				return Mathf.Max(num, clawLength - 0.06f - num);
			}
			return Mathf.Max(num + 0.02f, Mathf.Min(Mathf.Max(clawLength * 0.5f, num + 0.03f), clawLength - 0.04f - num));
		}

		private void ApplyClawGrip()
		{
			if (clawPalm.HasValue && clawTip.HasValue)
			{
				Vector3 vector = clawTip.Value - clawPalm.Value;
				float magnitude = vector.magnitude;
				if (!(magnitude < 0.01f))
				{
					gripOverride = clawPalm.Value + vector / magnitude * ClawGripDistance(magnitude, CargoWidth);
					gripDirection = gripOverride.Value.normalized;
				}
			}
		}

		public JointPose CapturePose()
		{
			return new JointPose(shoulder.localRotation, elbow.localRotation, wrist.localRotation);
		}

		public void RestorePose(JointPose pose)
		{
			shoulder.localRotation = pose.Shoulder;
			elbow.localRotation = pose.Elbow;
			wrist.localRotation = pose.Wrist;
		}

		public void ReturnToRest(float blend)
		{
			if (restJoints != null)
			{
				for (int i = 0; i < restJoints.Length; i++)
				{
					restJoints[i].localRotation = ((Quaternion.Angle(restJoints[i].localRotation, restRotations[i]) < 0.1f) ? restRotations[i] : Quaternion.Slerp(restJoints[i].localRotation, restRotations[i], blend));
				}
			}
		}

		public void Configure(Transform model)
		{
			Transform[] componentsInChildren = model.GetComponentsInChildren<Transform>();
			foreach (Transform transform in componentsInChildren)
			{
				if (transform.name.StartsWith("joint1_"))
				{
					shoulder = transform;
				}
				else if (transform.name.StartsWith("joint2_"))
				{
					elbow = transform;
				}
				else if (transform.name.StartsWith("joint3_"))
				{
					wrist = transform;
				}
				else if (transform.name.StartsWith("joint4_"))
				{
					left = transform;
				}
				else if (transform.name.StartsWith("joint5_"))
				{
					leftTip = transform;
				}
				else if (transform.name.StartsWith("joint6_"))
				{
					right = transform;
				}
				else if (transform.name.StartsWith("joint7_"))
				{
					rightTip = transform;
				}
			}
			if (Ready && !(leftTip == null) && !(rightTip == null))
			{
				shoulderRest = shoulder.localRotation;
				elbowRest = elbow.localRotation;
				upperRest = shoulder.InverseTransformDirection(elbow.position - shoulder.position);
				forearmRest = elbow.InverseTransformDirection(wrist.position - elbow.position);
				upperLength = Vector3.Distance(shoulder.position, elbow.position);
				forearmLength = Vector3.Distance(elbow.position, wrist.position);
				modelUpper = upperLength;
				modelForearm = forearmLength;
				modelShoulderScale = shoulder.localScale;
				modelElbowScale = elbow.localScale;
				modelWristScale = wrist.localScale;
				restJoints = new Transform[7] { shoulder, elbow, wrist, left, right, leftTip, rightTip };
				restRotations = new Quaternion[restJoints.Length];
				for (int j = 0; j < restJoints.Length; j++)
				{
					restRotations[j] = restJoints[j].localRotation;
				}
				SetClosed(1f);
				gripLocal = wrist.InverseTransformPoint((leftTip.position + rightTip.position) * 0.5f);
				gripDirection = gripLocal.normalized;
				FitCargo(0.625f);
				Solve(Shoulder + base.transform.up * ((upperLength + forearmLength) * 0.72f) + base.transform.forward * 0.4f);
				for (int k = 0; k < restJoints.Length; k++)
				{
					restRotations[k] = restJoints[k].localRotation;
				}
				restGripLocal = base.transform.InverseTransformPoint(Grip);
				SetReachLevel(1);
				ReturnToRest(1f);
			}
		}

		internal void SetGripPoint(Vector3 world)
		{
			if (Ready)
			{
				Vector3 value = Quaternion.Inverse(wrist.rotation) * (world - wrist.position);
				if (!(value.sqrMagnitude < 0.0001f))
				{
					clawPalm = (clawTip = null);
					gripOverride = value;
					gripDirection = value.normalized;
				}
			}
		}

		internal void SetClawGrip(Vector3 palmWorld, Vector3 tipWorld)
		{
			if (Ready)
			{
				Quaternion quaternion = Quaternion.Inverse(wrist.rotation);
				clawPalm = quaternion * (palmWorld - wrist.position);
				clawTip = quaternion * (tipWorld - wrist.position);
				ApplyClawGrip();
			}
		}

		public void SetClosed(float closed)
		{
			if (!(left == null) && !(right == null) && !(leftTip == null) && !(rightTip == null))
			{
				closed *= cargoClosed;
				left.localRotation = Quaternion.Euler(Mathf.Lerp(30f, 14f, closed), 0f, 0f);
				right.localRotation = Quaternion.Euler(Mathf.Lerp(-30f, -14f, closed), 0f, 0f);
				leftTip.localRotation = Quaternion.Euler(Mathf.Lerp(-60f, -28f, closed), 0f, 0f);
				rightTip.localRotation = Quaternion.Euler(Mathf.Lerp(60f, 28f, closed), 0f, 0f);
			}
		}

		public void FitCargo(float width)
		{
			if (!Ready || leftTip == null || rightTip == null)
			{
				return;
			}
			CargoWidth = width;
			ApplyClawGrip();
			cargoClosed = 1f;
			float num = 0f;
			float num2 = 1f;
			for (int i = 0; i < 10; i++)
			{
				float num3 = (num + num2) * 0.5f;
				SetClosed(num3);
				if (Vector3.Distance(leftTip.position, rightTip.position) > width + 0.025f)
				{
					num = num3;
				}
				else
				{
					num2 = num3;
				}
			}
			cargoClosed = num;
			SetClosed(1f);
			Vector3 normalized = wrist.TransformDirection(gripDirection).normalized;
			Vector3 vector = (leftTip.position + rightTip.position) * 0.5f;
			float num4 = Vector3.Dot(vector - wrist.position, normalized);
			Transform[] array = new Transform[2] { left, right };
			for (int j = 0; j < array.Length; j++)
			{
				MeshFilter[] componentsInChildren = array[j].GetComponentsInChildren<MeshFilter>();
				foreach (MeshFilter meshFilter in componentsInChildren)
				{
					if (!(meshFilter.sharedMesh == null))
					{
						Bounds bounds = meshFilter.sharedMesh.bounds;
						for (int l = 0; l < 8; l++)
						{
							Vector3 vector2 = meshFilter.transform.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3(((l & 1) != 0) ? 1 : (-1), ((l & 2) != 0) ? 1 : (-1), ((l & 4) != 0) ? 1 : (-1))));
							num4 = Mathf.Max(num4, Vector3.Dot(vector2 - wrist.position, normalized));
						}
					}
				}
			}
			vector += normalized * (num4 + width * 0.5f + 0.025f - Vector3.Dot(vector - wrist.position, normalized));
			if (!gripOverride.HasValue)
			{
				gripLocal = wrist.InverseTransformPoint(vector);
			}
		}

		private Quaternion WristRotation(Vector3 target)
		{
			Vector3 forward = Vector3.ProjectOnPlane(target - shoulder.position, Vector3.up);
			return ((forward.sqrMagnitude > 0.001f) ? Quaternion.LookRotation(forward) : base.transform.rotation) * Quaternion.FromToRotation(GripOffset.normalized, Vector3.down);
		}

		public bool Solve(Vector3 target)
		{
			if (!Ready)
			{
				return false;
			}
			Quaternion quaternion = WristRotation(target);
			Vector3 vector = target - quaternion * GripOffset;
			Vector3 vector2 = target - shoulder.position;
			float magnitude = vector2.magnitude;
			float magnitude2 = GripOffset.magnitude;
			float num = Mathf.Abs(upperLength - forearmLength) + 0.015f;
			float num2 = upperLength + forearmLength - 0.015f;
			float num3 = Vector3.Distance(vector, shoulder.position);
			if (magnitude > 0.001f && (num3 < num || num3 > num2))
			{
				float num4 = Mathf.Max(num, Mathf.Abs(magnitude - magnitude2) + 0.001f);
				float num5 = Mathf.Min(num2, magnitude + magnitude2 - 0.001f);
				if (num4 > num5)
				{
					return false;
				}
				float num6 = Mathf.Clamp(num3, num4, num5);
				Vector3 vector3 = vector2 / magnitude;
				Vector3 normalized = Vector3.ProjectOnPlane(vector - shoulder.position, vector3).normalized;
				if (normalized.sqrMagnitude < 0.01f)
				{
					normalized = Vector3.ProjectOnPlane(base.transform.forward, vector3).normalized;
				}
				if (normalized.sqrMagnitude < 0.01f)
				{
					normalized = Vector3.ProjectOnPlane(base.transform.right, vector3).normalized;
				}
				float num7 = (magnitude * magnitude + num6 * num6 - magnitude2 * magnitude2) / (2f * magnitude);
				vector = shoulder.position + vector3 * num7 + normalized * Mathf.Sqrt(Mathf.Max(0f, num6 * num6 - num7 * num7));
				quaternion = Quaternion.FromToRotation(quaternion * GripOffset, target - vector) * quaternion;
			}
			Vector3 vector4 = vector - shoulder.position;
			float magnitude3 = vector4.magnitude;
			bool num8 = magnitude3 <= num2 + 0.001f && magnitude3 >= num - 0.001f;
			float num9 = Mathf.Clamp(magnitude3, Mathf.Abs(upperLength - forearmLength) + 0.015f, upperLength + forearmLength - 0.015f);
			Vector3 vector5 = ((magnitude3 > 0.001f) ? (vector4 / magnitude3) : Vector3.forward);
			Vector3 vector6 = Vector3.ProjectOnPlane(Vector3.up, vector5).normalized;
			if (vector6.sqrMagnitude < 0.01f)
			{
				vector6 = base.transform.forward;
			}
			float num10 = (upperLength * upperLength - forearmLength * forearmLength + num9 * num9) / (2f * num9);
			Vector3 vector7 = shoulder.position + vector5 * num10 + vector6 * Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - num10 * num10));
			shoulder.localRotation = shoulderRest;
			shoulder.rotation = Quaternion.FromToRotation(shoulder.TransformDirection(upperRest), vector7 - shoulder.position) * shoulder.rotation;
			elbow.localRotation = elbowRest;
			elbow.rotation = Quaternion.FromToRotation(elbow.TransformDirection(forearmRest), vector - elbow.position) * elbow.rotation;
			wrist.rotation = quaternion;
			if (num8)
			{
				return Vector3.Distance(Grip, target) < 0.04f;
			}
			return false;
		}
	}
}
