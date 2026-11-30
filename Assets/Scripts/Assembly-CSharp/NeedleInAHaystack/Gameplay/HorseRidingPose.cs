using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public readonly struct HorseRidingPose
	{
		public readonly Vector3 HorsePosition;

		public readonly Quaternion HorseRotation;

		public readonly Vector3 LeftHand;

		public readonly Vector3 RightHand;

		public readonly Vector3 LeftFoot;

		public readonly Vector3 RightFoot;

		public readonly Vector3 LeftKnee;

		public readonly Vector3 RightKnee;

		public static HorseRidingPose Default => new HorseRidingPose(new Vector3(0f, -0.86f, -0.06f), Quaternion.identity, new Vector3(-0.12f, 1.98f, 0.5f), new Vector3(0.12f, 1.98f, 0.5f), new Vector3(-0.37f, 1.36f, 0.16f), new Vector3(0.37f, 1.36f, 0.16f), new Vector3(-0.45f, 1.65f, 0.6f), new Vector3(0.45f, 1.65f, 0.6f));

		public static HorseRidingPose Current
		{
			get
			{
				if (!HayHeldPresentationProfiles.TryGetAuthoredEntry(HayHeldItemKind.HorseRider, out var entry) || entry.ridingPoseVersion < 1)
				{
					return Default;
				}
				return FromEntry(entry);
			}
		}

		public Matrix4x4 RiderRootInHorse => Matrix4x4.TRS(HorsePosition, HorseRotation, Vector3.one).inverse;

		public HorseRidingPose(Vector3 horsePosition, Quaternion horseRotation, Vector3 leftHand, Vector3 rightHand, Vector3 leftFoot, Vector3 rightFoot, Vector3 leftKnee, Vector3 rightKnee)
		{
			HorsePosition = horsePosition;
			HorseRotation = horseRotation;
			LeftHand = leftHand;
			RightHand = rightHand;
			LeftFoot = leftFoot;
			RightFoot = rightFoot;
			LeftKnee = leftKnee;
			RightKnee = rightKnee;
		}

		public static HorseRidingPose FromEntry(HayHeldPresentationEntry entry)
		{
			return new HorseRidingPose(entry.thirdPersonPosition, Quaternion.Euler(entry.thirdPersonEuler), entry.GetLeftHandGrip(firstPerson: false), entry.GetRightHandGrip(firstPerson: false), entry.ridingLeftFoot, entry.ridingRightFoot, entry.ridingLeftKnee, entry.ridingRightKnee);
		}

		public void WriteTo(HayHeldPresentationEntry entry)
		{
			entry.thirdPersonPosition = HorsePosition;
			entry.thirdPersonEuler = HorseRotation.eulerAngles;
			entry.thirdPersonScale = 1f;
			entry.SetLeftHandGrip(firstPerson: false, LeftHand);
			entry.SetRightHandGrip(firstPerson: false, RightHand);
			entry.ridingLeftFoot = LeftFoot;
			entry.ridingRightFoot = RightFoot;
			entry.ridingLeftKnee = LeftKnee;
			entry.ridingRightKnee = RightKnee;
			entry.ridingPoseVersion = 1;
		}
	}
}
