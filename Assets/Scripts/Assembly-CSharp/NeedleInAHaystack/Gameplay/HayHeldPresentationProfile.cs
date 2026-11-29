using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public readonly struct HayHeldPresentationProfile
	{
		public Vector3 OwnerPosition { get; }

		public Vector3 OwnerEuler { get; }

		public float OwnerScale { get; }

		public Vector3 ObserverPosition { get; }

		public Vector3 ObserverEuler { get; }

		public float ObserverScale { get; }

		public Vector3 OwnerRightGripLocalPosition { get; }

		public Vector3 OwnerLeftGripLocalPosition { get; }

		public Vector3 ObserverRightGripLocalPosition { get; }

		public Vector3 ObserverLeftGripLocalPosition { get; }

		public Vector3 RightGripLocalPosition => ObserverRightGripLocalPosition;

		public Vector3 LeftGripLocalPosition => ObserverLeftGripLocalPosition;

		public bool OwnerUsesLeftGrip { get; }

		public bool ObserverUsesLeftGrip { get; }

		public bool UsesLeftGrip => ObserverUsesLeftGrip;

		public Vector3 OwnerRightWristEuler { get; }

		public Vector3 OwnerLeftWristEuler { get; }

		public Vector3 ObserverRightWristEuler { get; }

		public Vector3 ObserverLeftWristEuler { get; }

		public Vector3 RightWristEuler => ObserverRightWristEuler;

		public Vector3 LeftWristEuler => ObserverLeftWristEuler;

		public bool OwnerWristsUseItemLocalOrientation { get; }

		public bool ObserverWristsUseItemLocalOrientation { get; }

		public Vector3 OwnerItemOffsetPosition { get; }

		public Vector3 OwnerItemOffsetEuler { get; }

		public Vector3 ObserverItemOffsetPosition { get; }

		public Vector3 ObserverItemOffsetEuler { get; }

		public float OwnerItemOffsetScale { get; }

		public float ObserverItemOffsetScale { get; }

		public HayPrimaryHandPoseVariant LeftPrimaryPose { get; }

		public Vector3 OwnerBodyPosition { get; }

		public Vector3 OwnerBodyEuler { get; }

		public Vector3 ObserverBodyPosition { get; }

		public Vector3 ObserverBodyEuler { get; }

		public HayHeldPresentationProfile(Vector3 ownerPosition, Vector3 ownerEuler, float ownerScale, Vector3 observerPosition, Vector3 observerEuler, float observerScale, Vector3 rightGripLocalPosition, Vector3 leftGripLocalPosition, bool usesLeftGrip)
			: this(ownerPosition, ownerEuler, ownerScale, observerPosition, observerEuler, observerScale, rightGripLocalPosition, leftGripLocalPosition, usesLeftGrip, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero)
		{
		}

		public HayHeldPresentationProfile(Vector3 ownerPosition, Vector3 ownerEuler, float ownerScale, Vector3 observerPosition, Vector3 observerEuler, float observerScale, Vector3 rightGripLocalPosition, Vector3 leftGripLocalPosition, bool usesLeftGrip, Vector3 rightWristEuler, Vector3 leftWristEuler)
			: this(ownerPosition, ownerEuler, ownerScale, observerPosition, observerEuler, observerScale, rightGripLocalPosition, leftGripLocalPosition, usesLeftGrip, rightWristEuler, leftWristEuler, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero)
		{
		}

		public HayHeldPresentationProfile(Vector3 ownerPosition, Vector3 ownerEuler, float ownerScale, Vector3 observerPosition, Vector3 observerEuler, float observerScale, Vector3 rightGripLocalPosition, Vector3 leftGripLocalPosition, bool usesLeftGrip, Vector3 rightWristEuler, Vector3 leftWristEuler, Vector3 ownerItemOffsetPosition, Vector3 ownerItemOffsetEuler, Vector3 observerItemOffsetPosition, Vector3 observerItemOffsetEuler)
			: this(ownerPosition, ownerEuler, ownerScale, observerPosition, observerEuler, observerScale, rightGripLocalPosition, leftGripLocalPosition, usesLeftGrip, rightWristEuler, leftWristEuler, ownerItemOffsetPosition, ownerItemOffsetEuler, observerItemOffsetPosition, observerItemOffsetEuler, 1f, 1f)
		{
		}

		public HayHeldPresentationProfile(Vector3 ownerPosition, Vector3 ownerEuler, float ownerScale, Vector3 observerPosition, Vector3 observerEuler, float observerScale, Vector3 rightGripLocalPosition, Vector3 leftGripLocalPosition, bool usesLeftGrip, Vector3 rightWristEuler, Vector3 leftWristEuler, Vector3 ownerItemOffsetPosition, Vector3 ownerItemOffsetEuler, Vector3 observerItemOffsetPosition, Vector3 observerItemOffsetEuler, float ownerItemOffsetScale, float observerItemOffsetScale)
			: this(ownerPosition, ownerEuler, ownerScale, observerPosition, observerEuler, observerScale, rightGripLocalPosition, leftGripLocalPosition, rightGripLocalPosition, leftGripLocalPosition, usesLeftGrip, rightWristEuler, leftWristEuler, rightWristEuler, leftWristEuler, ownerItemOffsetPosition, ownerItemOffsetEuler, observerItemOffsetPosition, observerItemOffsetEuler, ownerItemOffsetScale, observerItemOffsetScale)
		{
		}

		public HayHeldPresentationProfile(Vector3 ownerPosition, Vector3 ownerEuler, float ownerScale, Vector3 observerPosition, Vector3 observerEuler, float observerScale, Vector3 ownerRightGripLocalPosition, Vector3 ownerLeftGripLocalPosition, Vector3 observerRightGripLocalPosition, Vector3 observerLeftGripLocalPosition, bool usesLeftGrip, Vector3 ownerRightWristEuler, Vector3 ownerLeftWristEuler, Vector3 observerRightWristEuler, Vector3 observerLeftWristEuler, Vector3 ownerItemOffsetPosition, Vector3 ownerItemOffsetEuler, Vector3 observerItemOffsetPosition, Vector3 observerItemOffsetEuler, float ownerItemOffsetScale, float observerItemOffsetScale)
			: this(ownerPosition, ownerEuler, ownerScale, observerPosition, observerEuler, observerScale, ownerRightGripLocalPosition, ownerLeftGripLocalPosition, observerRightGripLocalPosition, observerLeftGripLocalPosition, usesLeftGrip, ownerRightWristEuler, ownerLeftWristEuler, observerRightWristEuler, observerLeftWristEuler, ownerItemOffsetPosition, ownerItemOffsetEuler, observerItemOffsetPosition, observerItemOffsetEuler, ownerItemOffsetScale, observerItemOffsetScale, ownerWristsUseItemLocalOrientation: false, observerWristsUseItemLocalOrientation: false)
		{
		}

		public HayHeldPresentationProfile(Vector3 ownerPosition, Vector3 ownerEuler, float ownerScale, Vector3 observerPosition, Vector3 observerEuler, float observerScale, Vector3 ownerRightGripLocalPosition, Vector3 ownerLeftGripLocalPosition, Vector3 observerRightGripLocalPosition, Vector3 observerLeftGripLocalPosition, bool usesLeftGrip, Vector3 ownerRightWristEuler, Vector3 ownerLeftWristEuler, Vector3 observerRightWristEuler, Vector3 observerLeftWristEuler, Vector3 ownerItemOffsetPosition, Vector3 ownerItemOffsetEuler, Vector3 observerItemOffsetPosition, Vector3 observerItemOffsetEuler, float ownerItemOffsetScale, float observerItemOffsetScale, bool ownerWristsUseItemLocalOrientation, bool observerWristsUseItemLocalOrientation, HayPrimaryHandPoseVariant leftPrimaryPose = default(HayPrimaryHandPoseVariant))
			: this(ownerPosition, ownerEuler, ownerScale, observerPosition, observerEuler, observerScale, ownerRightGripLocalPosition, ownerLeftGripLocalPosition, observerRightGripLocalPosition, observerLeftGripLocalPosition, usesLeftGrip, usesLeftGrip, ownerRightWristEuler, ownerLeftWristEuler, observerRightWristEuler, observerLeftWristEuler, ownerItemOffsetPosition, ownerItemOffsetEuler, observerItemOffsetPosition, observerItemOffsetEuler, ownerItemOffsetScale, observerItemOffsetScale, ownerWristsUseItemLocalOrientation, observerWristsUseItemLocalOrientation, leftPrimaryPose)
		{
		}

		public HayHeldPresentationProfile(Vector3 ownerPosition, Vector3 ownerEuler, float ownerScale, Vector3 observerPosition, Vector3 observerEuler, float observerScale, Vector3 ownerRightGripLocalPosition, Vector3 ownerLeftGripLocalPosition, Vector3 observerRightGripLocalPosition, Vector3 observerLeftGripLocalPosition, bool ownerUsesLeftGrip, bool observerUsesLeftGrip, Vector3 ownerRightWristEuler, Vector3 ownerLeftWristEuler, Vector3 observerRightWristEuler, Vector3 observerLeftWristEuler, Vector3 ownerItemOffsetPosition, Vector3 ownerItemOffsetEuler, Vector3 observerItemOffsetPosition, Vector3 observerItemOffsetEuler, float ownerItemOffsetScale, float observerItemOffsetScale, bool ownerWristsUseItemLocalOrientation, bool observerWristsUseItemLocalOrientation, HayPrimaryHandPoseVariant leftPrimaryPose = default(HayPrimaryHandPoseVariant), Vector3 ownerBodyPosition = default(Vector3), Vector3 ownerBodyEuler = default(Vector3), Vector3 observerBodyPosition = default(Vector3), Vector3 observerBodyEuler = default(Vector3))
		{
			OwnerPosition = ownerPosition;
			OwnerEuler = ownerEuler;
			OwnerScale = ownerScale;
			ObserverPosition = observerPosition;
			ObserverEuler = observerEuler;
			ObserverScale = observerScale;
			OwnerRightGripLocalPosition = ownerRightGripLocalPosition;
			OwnerLeftGripLocalPosition = ownerLeftGripLocalPosition;
			ObserverRightGripLocalPosition = observerRightGripLocalPosition;
			ObserverLeftGripLocalPosition = observerLeftGripLocalPosition;
			OwnerUsesLeftGrip = ownerUsesLeftGrip;
			ObserverUsesLeftGrip = observerUsesLeftGrip;
			OwnerRightWristEuler = ownerRightWristEuler;
			OwnerLeftWristEuler = ownerLeftWristEuler;
			ObserverRightWristEuler = observerRightWristEuler;
			ObserverLeftWristEuler = observerLeftWristEuler;
			OwnerItemOffsetPosition = ownerItemOffsetPosition;
			OwnerItemOffsetEuler = ownerItemOffsetEuler;
			ObserverItemOffsetPosition = observerItemOffsetPosition;
			ObserverItemOffsetEuler = observerItemOffsetEuler;
			OwnerItemOffsetScale = NormalizeItemOffsetScale(ownerItemOffsetScale);
			ObserverItemOffsetScale = NormalizeItemOffsetScale(observerItemOffsetScale);
			OwnerWristsUseItemLocalOrientation = ownerWristsUseItemLocalOrientation;
			ObserverWristsUseItemLocalOrientation = observerWristsUseItemLocalOrientation;
			LeftPrimaryPose = leftPrimaryPose;
			OwnerBodyPosition = ownerBodyPosition;
			OwnerBodyEuler = ownerBodyEuler;
			ObserverBodyPosition = observerBodyPosition;
			ObserverBodyEuler = observerBodyEuler;
		}

		private static float NormalizeItemOffsetScale(float scale)
		{
			if (!(scale <= 0.0001f))
			{
				return Mathf.Max(0.01f, scale);
			}
			return 1f;
		}
	}
}
