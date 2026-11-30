using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayHeldPresentationMath
	{
		public const float MinimumObserverPitch = -22f;

		public const float MaximumObserverPitch = 24f;

		public const float MinimumObserverGripForward = 0.22f;

		private static readonly Vector3 PoseLabRightLowerDirection = new Vector3(0.08686878f, -0.9886786f, 0.1223449f).normalized;

		private static readonly Vector3 PoseLabLeftLowerDirection = new Vector3(-0.1647056f, -0.9860279f, 0.0249203f).normalized;

		private static readonly Quaternion PoseLabRightHandRotation = new Quaternion(-0.719568f, 0.02968755f, 0.6859114f, -0.1042442f);

		private static readonly Quaternion PoseLabLeftHandRotation = new Quaternion(0.6868501f, -0.04463196f, 0.7178234f, 0.1047623f);

		public static float ClampObserverPitch(float pitchDegrees)
		{
			return Mathf.Clamp(Mathf.DeltaAngle(0f, pitchDegrees), -22f, 24f);
		}

		public static Quaternion ResolvePoseLabHandRotation(Vector3 solvedLowerDirection, Quaternion characterRotation, Quaternion itemFrame, bool left, Quaternion savedWristOffset)
		{
			if (solvedLowerDirection.sqrMagnitude < 1E-06f)
			{
				return characterRotation * (left ? PoseLabLeftHandRotation : PoseLabRightHandRotation) * savedWristOffset;
			}
			Vector3 vector = characterRotation * (left ? PoseLabLeftLowerDirection : PoseLabRightLowerDirection);
			Quaternion quaternion = characterRotation * (left ? PoseLabLeftHandRotation : PoseLabRightHandRotation);
			Vector3 vector2 = characterRotation * Vector3.up;
			Quaternion quaternion2 = Quaternion.FromToRotation(vector, solvedLowerDirection.normalized);
			Quaternion quaternion3 = Quaternion.Inverse(Quaternion.LookRotation(vector, vector2)) * (quaternion2 * quaternion);
			Vector3 vector3 = itemFrame * Vector3.up;
			if (left)
			{
				vector3 = -vector3;
			}
			if (Vector3.Cross(solvedLowerDirection, vector3).sqrMagnitude < 1E-06f)
			{
				vector3 = (left ? (-vector2) : vector2);
			}
			return Quaternion.LookRotation(solvedLowerDirection.normalized, vector3) * quaternion3 * savedWristOffset;
		}

		public static Quaternion ResolveItemLocalHandRotation(Quaternion itemFrame, Quaternion savedItemLocalOrientation)
		{
			return itemFrame * savedItemLocalOrientation;
		}

		public static void MirrorPoseAcrossLocalX(ref Vector3 localPosition, ref Quaternion localRotation)
		{
			localPosition.x = 0f - localPosition.x;
			localRotation = MirrorRotationAcrossLocalX(localRotation);
		}

		public static Quaternion MirrorRotationAcrossLocalX(Quaternion rotation)
		{
			return Quaternion.Normalize(new Quaternion(rotation.x, 0f - rotation.y, 0f - rotation.z, rotation.w));
		}

		public static void ResolveHandDrivenPose(Vector3 desiredItemPosition, Quaternion desiredItemRotation, float desiredItemScale, Vector3 primaryGripLocal, Vector3 supportGripLocal, out Vector3 primaryHandPosition, out Quaternion primaryHandRotation, out Vector3 itemLocalPosition, out float itemScale, out Vector3 supportHandLocalPosition)
		{
			itemScale = Mathf.Max(0.01f, desiredItemScale);
			Vector3 vector = primaryGripLocal * itemScale;
			primaryHandPosition = desiredItemPosition + desiredItemRotation * vector;
			primaryHandRotation = desiredItemRotation;
			itemLocalPosition = -vector;
			supportHandLocalPosition = (supportGripLocal - primaryGripLocal) * itemScale;
		}

		public static void ApplyLookPitch(Vector3 pivot, float pitchDegrees, ref Vector3 position, ref Quaternion rotation)
		{
			Quaternion quaternion = Quaternion.Euler(ClampObserverPitch(pitchDegrees), 0f, 0f);
			position = pivot + quaternion * (position - pivot);
			rotation = quaternion * rotation;
		}

		public static void KeepObserverGripsInFront(HayHeldPresentationProfile profile, float scale, ref Vector3 position, Quaternion rotation)
		{
			float num = Mathf.Max(0.01f, scale);
			float num2 = (position + rotation * (profile.RightGripLocalPosition * num)).z;
			if (profile.UsesLeftGrip)
			{
				num2 = Mathf.Min(num2, (position + rotation * (profile.LeftGripLocalPosition * num)).z);
			}
			if (num2 < 0.22f)
			{
				position.z += 0.22f - num2;
			}
		}
	}
}
