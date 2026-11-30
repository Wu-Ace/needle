using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public sealed class HayHeldPresentationEntry
	{
		public HayHeldItemKind item;

		public Vector3 firstPersonPosition;

		public Vector3 firstPersonEuler;

		[Min(0.01f)]
		public float firstPersonScale = 1f;

		public Vector3 thirdPersonPosition;

		public Vector3 thirdPersonEuler;

		[Min(0.01f)]
		public float thirdPersonScale = 1f;

		public Vector3 rightHandGrip;

		public Vector3 leftHandGrip;

		public Vector3 rightWristEuler;

		public Vector3 leftWristEuler;

		public Vector3 firstPersonRightHandGrip;

		public Vector3 firstPersonLeftHandGrip;

		public Vector3 firstPersonRightWristEuler;

		public Vector3 firstPersonLeftWristEuler;

		[SerializeField]
		[HideInInspector]
		private int separatedViewHandPoseVersion;

		[SerializeField]
		[HideInInspector]
		private int firstPersonWristOrientationVersion;

		[SerializeField]
		[HideInInspector]
		private int thirdPersonWristOrientationVersion;

		public Vector3 firstPersonItemOffsetPosition;

		public Vector3 firstPersonItemOffsetEuler;

		public Vector3 thirdPersonItemOffsetPosition;

		public Vector3 thirdPersonItemOffsetEuler;

		public Vector3 firstPersonBodyPosition;

		public Vector3 firstPersonBodyEuler;

		public Vector3 thirdPersonBodyPosition;

		public Vector3 thirdPersonBodyEuler;

		public Vector3 ridingLeftFoot;

		public Vector3 ridingRightFoot;

		public Vector3 ridingLeftKnee;

		public Vector3 ridingRightKnee;

		public int ridingPoseVersion;

		[Min(0.01f)]
		public float firstPersonItemOffsetScale = 1f;

		[Min(0.01f)]
		public float thirdPersonItemOffsetScale = 1f;

		public bool usesLeftHand;

		[SerializeField]
		[HideInInspector]
		private bool firstPersonUsesLeftHand;

		[SerializeField]
		[HideInInspector]
		private int separatedViewLeftHandUsageVersion;

		[SerializeField]
		[HideInInspector]
		private bool usesLooseHayLeftPrimaryPose;

		[SerializeField]
		[HideInInspector]
		private int looseHayLeftPrimaryPoseVersion;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftFirstPersonPosition;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftFirstPersonEuler;

		[SerializeField]
		[HideInInspector]
		private float looseHayLeftFirstPersonScale;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftThirdPersonPosition;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftThirdPersonEuler;

		[SerializeField]
		[HideInInspector]
		private float looseHayLeftThirdPersonScale;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftFirstPersonGrip;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftThirdPersonGrip;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftFirstPersonWristEuler;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftThirdPersonWristEuler;

		[SerializeField]
		[HideInInspector]
		private int looseHayLeftFirstPersonWristOrientationVersion;

		[SerializeField]
		[HideInInspector]
		private int looseHayLeftThirdPersonWristOrientationVersion;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftFirstPersonItemOffsetPosition;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftFirstPersonItemOffsetEuler;

		[SerializeField]
		[HideInInspector]
		private float looseHayLeftFirstPersonItemOffsetScale;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftThirdPersonItemOffsetPosition;

		[SerializeField]
		[HideInInspector]
		private Vector3 looseHayLeftThirdPersonItemOffsetEuler;

		[SerializeField]
		[HideInInspector]
		private float looseHayLeftThirdPersonItemOffsetScale;

		public bool UsesLooseHayLeftPrimaryPose
		{
			get
			{
				if (item == HayHeldItemKind.LooseHay)
				{
					return usesLooseHayLeftPrimaryPose;
				}
				return false;
			}
		}

		public HayHeldPresentationProfile ToProfile()
		{
			bool flag = separatedViewHandPoseVersion >= 1;
			return new HayHeldPresentationProfile(firstPersonPosition, firstPersonEuler, Mathf.Max(0.01f, firstPersonScale), thirdPersonPosition, thirdPersonEuler, Mathf.Max(0.01f, thirdPersonScale), flag ? firstPersonRightHandGrip : rightHandGrip, flag ? firstPersonLeftHandGrip : leftHandGrip, rightHandGrip, leftHandGrip, GetUsesLeftHand(firstPerson: true), GetUsesLeftHand(firstPerson: false), flag ? firstPersonRightWristEuler : rightWristEuler, flag ? firstPersonLeftWristEuler : leftWristEuler, rightWristEuler, leftWristEuler, firstPersonItemOffsetPosition, firstPersonItemOffsetEuler, thirdPersonItemOffsetPosition, thirdPersonItemOffsetEuler, NormalizeItemOffsetScale(firstPersonItemOffsetScale), NormalizeItemOffsetScale(thirdPersonItemOffsetScale), firstPersonWristOrientationVersion >= 1, thirdPersonWristOrientationVersion >= 1, BuildLooseHayLeftPrimaryPose(), firstPersonBodyPosition, firstPersonBodyEuler, thirdPersonBodyPosition, thirdPersonBodyEuler);
		}

		public void CopyFrom(HayHeldPresentationProfile profile)
		{
			firstPersonBodyPosition = profile.OwnerBodyPosition;
			firstPersonBodyEuler = profile.OwnerBodyEuler;
			thirdPersonBodyPosition = profile.ObserverBodyPosition;
			thirdPersonBodyEuler = profile.ObserverBodyEuler;
			firstPersonPosition = profile.OwnerPosition;
			firstPersonEuler = profile.OwnerEuler;
			firstPersonScale = Mathf.Max(0.01f, profile.OwnerScale);
			thirdPersonPosition = profile.ObserverPosition;
			thirdPersonEuler = profile.ObserverEuler;
			thirdPersonScale = Mathf.Max(0.01f, profile.ObserverScale);
			firstPersonRightHandGrip = profile.OwnerRightGripLocalPosition;
			firstPersonLeftHandGrip = profile.OwnerLeftGripLocalPosition;
			rightHandGrip = profile.ObserverRightGripLocalPosition;
			leftHandGrip = profile.ObserverLeftGripLocalPosition;
			firstPersonRightWristEuler = profile.OwnerRightWristEuler;
			firstPersonLeftWristEuler = profile.OwnerLeftWristEuler;
			rightWristEuler = profile.ObserverRightWristEuler;
			leftWristEuler = profile.ObserverLeftWristEuler;
			firstPersonWristOrientationVersion = (profile.OwnerWristsUseItemLocalOrientation ? 1 : 0);
			thirdPersonWristOrientationVersion = (profile.ObserverWristsUseItemLocalOrientation ? 1 : 0);
			separatedViewHandPoseVersion = 1;
			firstPersonItemOffsetPosition = profile.OwnerItemOffsetPosition;
			firstPersonItemOffsetEuler = profile.OwnerItemOffsetEuler;
			thirdPersonItemOffsetPosition = profile.ObserverItemOffsetPosition;
			thirdPersonItemOffsetEuler = profile.ObserverItemOffsetEuler;
			firstPersonItemOffsetScale = profile.OwnerItemOffsetScale;
			thirdPersonItemOffsetScale = profile.ObserverItemOffsetScale;
			firstPersonUsesLeftHand = profile.OwnerUsesLeftGrip;
			usesLeftHand = profile.ObserverUsesLeftGrip;
			separatedViewLeftHandUsageVersion = 1;
			usesLooseHayLeftPrimaryPose = item == HayHeldItemKind.LooseHay && profile.LeftPrimaryPose.Enabled;
			if (usesLooseHayLeftPrimaryPose)
			{
				CopyLooseHayLeftPrimaryPose(profile.LeftPrimaryPose);
				looseHayLeftPrimaryPoseVersion = 1;
			}
			else
			{
				looseHayLeftPrimaryPoseVersion = 0;
			}
		}

		public void CopyViewFrom(HayHeldPresentationProfile profile, bool firstPerson)
		{
			if (firstPerson)
			{
				firstPersonBodyPosition = profile.OwnerBodyPosition;
				firstPersonBodyEuler = profile.OwnerBodyEuler;
				firstPersonPosition = profile.OwnerPosition;
				firstPersonEuler = profile.OwnerEuler;
				firstPersonScale = Mathf.Max(0.01f, profile.OwnerScale);
				firstPersonRightHandGrip = profile.OwnerRightGripLocalPosition;
				firstPersonLeftHandGrip = profile.OwnerLeftGripLocalPosition;
				firstPersonRightWristEuler = profile.OwnerRightWristEuler;
				firstPersonLeftWristEuler = profile.OwnerLeftWristEuler;
				firstPersonWristOrientationVersion = (profile.OwnerWristsUseItemLocalOrientation ? 1 : 0);
				firstPersonItemOffsetPosition = profile.OwnerItemOffsetPosition;
				firstPersonItemOffsetEuler = profile.OwnerItemOffsetEuler;
				firstPersonItemOffsetScale = NormalizeItemOffsetScale(profile.OwnerItemOffsetScale);
				firstPersonUsesLeftHand = profile.OwnerUsesLeftGrip;
			}
			else
			{
				thirdPersonBodyPosition = profile.ObserverBodyPosition;
				thirdPersonBodyEuler = profile.ObserverBodyEuler;
				thirdPersonPosition = profile.ObserverPosition;
				thirdPersonEuler = profile.ObserverEuler;
				thirdPersonScale = Mathf.Max(0.01f, profile.ObserverScale);
				rightHandGrip = profile.ObserverRightGripLocalPosition;
				leftHandGrip = profile.ObserverLeftGripLocalPosition;
				rightWristEuler = profile.ObserverRightWristEuler;
				leftWristEuler = profile.ObserverLeftWristEuler;
				thirdPersonWristOrientationVersion = (profile.ObserverWristsUseItemLocalOrientation ? 1 : 0);
				thirdPersonItemOffsetPosition = profile.ObserverItemOffsetPosition;
				thirdPersonItemOffsetEuler = profile.ObserverItemOffsetEuler;
				thirdPersonItemOffsetScale = NormalizeItemOffsetScale(profile.ObserverItemOffsetScale);
				usesLeftHand = profile.ObserverUsesLeftGrip;
			}
			separatedViewHandPoseVersion = 1;
			separatedViewLeftHandUsageVersion = 1;
		}

		public void NormalizeAddedFields()
		{
			EnsureSeparatedViewLeftHandUsage();
			EnsureSeparatedViewHandPose();
			firstPersonItemOffsetScale = NormalizeItemOffsetScale(firstPersonItemOffsetScale);
			thirdPersonItemOffsetScale = NormalizeItemOffsetScale(thirdPersonItemOffsetScale);
			if (UsesLooseHayLeftPrimaryPose)
			{
				looseHayLeftFirstPersonScale = NormalizeItemOffsetScale(looseHayLeftFirstPersonScale);
				looseHayLeftThirdPersonScale = NormalizeItemOffsetScale(looseHayLeftThirdPersonScale);
				looseHayLeftFirstPersonItemOffsetScale = NormalizeItemOffsetScale(looseHayLeftFirstPersonItemOffsetScale);
				looseHayLeftThirdPersonItemOffsetScale = NormalizeItemOffsetScale(looseHayLeftThirdPersonItemOffsetScale);
			}
		}

		public void SetLooseHayLeftPrimaryPoseEnabled(bool enabled)
		{
			if (item != HayHeldItemKind.LooseHay)
			{
				usesLooseHayLeftPrimaryPose = false;
				return;
			}
			if (enabled && looseHayLeftPrimaryPoseVersion < 1)
			{
				InitializeLooseHayLeftPrimaryPoseFromMirroredRight();
				looseHayLeftPrimaryPoseVersion = 1;
			}
			usesLooseHayLeftPrimaryPose = enabled;
		}

		public void ResetLooseHayLeftPrimaryPoseToMirroredRight()
		{
			if (UsesLooseHayLeftPrimaryPose)
			{
				InitializeLooseHayLeftPrimaryPoseFromMirroredRight();
			}
		}

		public Vector3 GetLooseHayLeftPrimaryPosition(bool firstPerson)
		{
			if (!firstPerson)
			{
				return looseHayLeftThirdPersonPosition;
			}
			return looseHayLeftFirstPersonPosition;
		}

		public Quaternion GetLooseHayLeftPrimaryRotation(bool firstPerson)
		{
			return Quaternion.Euler(firstPerson ? looseHayLeftFirstPersonEuler : looseHayLeftThirdPersonEuler);
		}

		public Vector3 GetLooseHayLeftPrimaryEuler(bool firstPerson)
		{
			if (!firstPerson)
			{
				return looseHayLeftThirdPersonEuler;
			}
			return looseHayLeftFirstPersonEuler;
		}

		public float GetLooseHayLeftPrimaryScale(bool firstPerson)
		{
			return NormalizeItemOffsetScale(firstPerson ? looseHayLeftFirstPersonScale : looseHayLeftThirdPersonScale);
		}

		public Vector3 GetLooseHayLeftPrimaryGrip(bool firstPerson)
		{
			if (!firstPerson)
			{
				return looseHayLeftThirdPersonGrip;
			}
			return looseHayLeftFirstPersonGrip;
		}

		public Vector3 GetLooseHayLeftPrimaryWristEuler(bool firstPerson)
		{
			if (!firstPerson)
			{
				return looseHayLeftThirdPersonWristEuler;
			}
			return looseHayLeftFirstPersonWristEuler;
		}

		public bool LooseHayLeftPrimaryWristUsesItemLocalOrientation(bool firstPerson)
		{
			if (!firstPerson)
			{
				return looseHayLeftThirdPersonWristOrientationVersion >= 1;
			}
			return looseHayLeftFirstPersonWristOrientationVersion >= 1;
		}

		public Vector3 GetLooseHayLeftPrimaryItemOffsetPosition(bool firstPerson)
		{
			if (!firstPerson)
			{
				return looseHayLeftThirdPersonItemOffsetPosition;
			}
			return looseHayLeftFirstPersonItemOffsetPosition;
		}

		public Vector3 GetLooseHayLeftPrimaryItemOffsetEuler(bool firstPerson)
		{
			if (!firstPerson)
			{
				return looseHayLeftThirdPersonItemOffsetEuler;
			}
			return looseHayLeftFirstPersonItemOffsetEuler;
		}

		public float GetLooseHayLeftPrimaryItemOffsetScale(bool firstPerson)
		{
			return NormalizeItemOffsetScale(firstPerson ? looseHayLeftFirstPersonItemOffsetScale : looseHayLeftThirdPersonItemOffsetScale);
		}

		public void SetLooseHayLeftPrimaryWholePose(bool firstPerson, Vector3 position, Vector3 euler, float scale)
		{
			if (UsesLooseHayLeftPrimaryPose)
			{
				if (firstPerson)
				{
					looseHayLeftFirstPersonPosition = position;
					looseHayLeftFirstPersonEuler = euler;
					looseHayLeftFirstPersonScale = NormalizeItemOffsetScale(scale);
				}
				else
				{
					looseHayLeftThirdPersonPosition = position;
					looseHayLeftThirdPersonEuler = euler;
					looseHayLeftThirdPersonScale = NormalizeItemOffsetScale(scale);
				}
			}
		}

		public void SetLooseHayLeftPrimaryGrip(bool firstPerson, Vector3 value)
		{
			if (UsesLooseHayLeftPrimaryPose)
			{
				if (firstPerson)
				{
					looseHayLeftFirstPersonGrip = value;
				}
				else
				{
					looseHayLeftThirdPersonGrip = value;
				}
			}
		}

		public void SetLooseHayLeftPrimaryWristEuler(bool firstPerson, Vector3 value)
		{
			if (UsesLooseHayLeftPrimaryPose)
			{
				if (firstPerson)
				{
					looseHayLeftFirstPersonWristEuler = value;
				}
				else
				{
					looseHayLeftThirdPersonWristEuler = value;
				}
			}
		}

		public void SetLooseHayLeftPrimaryItemLocalWristOrientation(bool firstPerson, Vector3 value)
		{
			if (UsesLooseHayLeftPrimaryPose)
			{
				SetLooseHayLeftPrimaryWristEuler(firstPerson, value);
				if (firstPerson)
				{
					looseHayLeftFirstPersonWristOrientationVersion = 1;
				}
				else
				{
					looseHayLeftThirdPersonWristOrientationVersion = 1;
				}
			}
		}

		public void SetLooseHayLeftPrimaryItemOffset(bool firstPerson, Vector3 position, Vector3 euler, float scale)
		{
			if (UsesLooseHayLeftPrimaryPose)
			{
				if (firstPerson)
				{
					looseHayLeftFirstPersonItemOffsetPosition = position;
					looseHayLeftFirstPersonItemOffsetEuler = euler;
					looseHayLeftFirstPersonItemOffsetScale = NormalizeItemOffsetScale(scale);
				}
				else
				{
					looseHayLeftThirdPersonItemOffsetPosition = position;
					looseHayLeftThirdPersonItemOffsetEuler = euler;
					looseHayLeftThirdPersonItemOffsetScale = NormalizeItemOffsetScale(scale);
				}
			}
		}

		public Vector3 GetRightHandGrip(bool firstPerson)
		{
			if (!firstPerson || separatedViewHandPoseVersion < 1)
			{
				return rightHandGrip;
			}
			return firstPersonRightHandGrip;
		}

		public Vector3 GetLeftHandGrip(bool firstPerson)
		{
			if (!firstPerson || separatedViewHandPoseVersion < 1)
			{
				return leftHandGrip;
			}
			return firstPersonLeftHandGrip;
		}

		public Vector3 GetRightWristEuler(bool firstPerson)
		{
			if (!firstPerson || separatedViewHandPoseVersion < 1)
			{
				return rightWristEuler;
			}
			return firstPersonRightWristEuler;
		}

		public Vector3 GetLeftWristEuler(bool firstPerson)
		{
			if (!firstPerson || separatedViewHandPoseVersion < 1)
			{
				return leftWristEuler;
			}
			return firstPersonLeftWristEuler;
		}

		public bool GetUsesLeftHand(bool firstPerson)
		{
			if (!firstPerson)
			{
				return usesLeftHand;
			}
			if (separatedViewLeftHandUsageVersion < 1)
			{
				return InferLegacyFirstPersonUsesLeftHand();
			}
			return firstPersonUsesLeftHand;
		}

		public void SetUsesLeftHand(bool firstPerson, bool value)
		{
			EnsureSeparatedViewLeftHandUsage();
			if (firstPerson)
			{
				firstPersonUsesLeftHand = value;
			}
			else
			{
				usesLeftHand = value;
			}
		}

		public void SetRightHandGrip(bool firstPerson, Vector3 value)
		{
			EnsureSeparatedViewHandPose();
			if (firstPerson)
			{
				firstPersonRightHandGrip = value;
			}
			else
			{
				rightHandGrip = value;
			}
		}

		public void SetLeftHandGrip(bool firstPerson, Vector3 value)
		{
			EnsureSeparatedViewHandPose();
			if (firstPerson)
			{
				firstPersonLeftHandGrip = value;
			}
			else
			{
				leftHandGrip = value;
			}
		}

		public void SetRightWristEuler(bool firstPerson, Vector3 value)
		{
			EnsureSeparatedViewHandPose();
			if (firstPerson)
			{
				firstPersonRightWristEuler = value;
			}
			else
			{
				rightWristEuler = value;
			}
		}

		public void SetLeftWristEuler(bool firstPerson, Vector3 value)
		{
			EnsureSeparatedViewHandPose();
			if (firstPerson)
			{
				firstPersonLeftWristEuler = value;
			}
			else
			{
				leftWristEuler = value;
			}
		}

		public bool WristsUseItemLocalOrientation(bool firstPerson)
		{
			if (!firstPerson)
			{
				return thirdPersonWristOrientationVersion >= 1;
			}
			return firstPersonWristOrientationVersion >= 1;
		}

		public void SetItemLocalWristOrientations(bool firstPerson, Vector3 rightEuler, Vector3 leftEuler)
		{
			EnsureSeparatedViewHandPose();
			if (firstPerson)
			{
				firstPersonRightWristEuler = rightEuler;
				firstPersonLeftWristEuler = leftEuler;
				firstPersonWristOrientationVersion = 1;
			}
			else
			{
				rightWristEuler = rightEuler;
				leftWristEuler = leftEuler;
				thirdPersonWristOrientationVersion = 1;
			}
		}

		private HayPrimaryHandPoseVariant BuildLooseHayLeftPrimaryPose()
		{
			if (!UsesLooseHayLeftPrimaryPose)
			{
				return default;
			}
			return new HayPrimaryHandPoseVariant(enabled: true, looseHayLeftFirstPersonPosition, looseHayLeftFirstPersonEuler, looseHayLeftFirstPersonScale, looseHayLeftThirdPersonPosition, looseHayLeftThirdPersonEuler, looseHayLeftThirdPersonScale, looseHayLeftFirstPersonGrip, looseHayLeftThirdPersonGrip, looseHayLeftFirstPersonWristEuler, looseHayLeftThirdPersonWristEuler, looseHayLeftFirstPersonWristOrientationVersion >= 1, looseHayLeftThirdPersonWristOrientationVersion >= 1, looseHayLeftFirstPersonItemOffsetPosition, looseHayLeftFirstPersonItemOffsetEuler, looseHayLeftFirstPersonItemOffsetScale, looseHayLeftThirdPersonItemOffsetPosition, looseHayLeftThirdPersonItemOffsetEuler, looseHayLeftThirdPersonItemOffsetScale);
		}

		private void CopyLooseHayLeftPrimaryPose(HayPrimaryHandPoseVariant pose)
		{
			looseHayLeftFirstPersonPosition = pose.OwnerPosition;
			looseHayLeftFirstPersonEuler = pose.OwnerEuler;
			looseHayLeftFirstPersonScale = pose.OwnerScale;
			looseHayLeftThirdPersonPosition = pose.ObserverPosition;
			looseHayLeftThirdPersonEuler = pose.ObserverEuler;
			looseHayLeftThirdPersonScale = pose.ObserverScale;
			looseHayLeftFirstPersonGrip = pose.OwnerPrimaryGripLocalPosition;
			looseHayLeftThirdPersonGrip = pose.ObserverPrimaryGripLocalPosition;
			looseHayLeftFirstPersonWristEuler = pose.OwnerPrimaryWristEuler;
			looseHayLeftThirdPersonWristEuler = pose.ObserverPrimaryWristEuler;
			looseHayLeftFirstPersonWristOrientationVersion = (pose.OwnerWristUsesItemLocalOrientation ? 1 : 0);
			looseHayLeftThirdPersonWristOrientationVersion = (pose.ObserverWristUsesItemLocalOrientation ? 1 : 0);
			looseHayLeftFirstPersonItemOffsetPosition = pose.OwnerItemOffsetPosition;
			looseHayLeftFirstPersonItemOffsetEuler = pose.OwnerItemOffsetEuler;
			looseHayLeftFirstPersonItemOffsetScale = pose.OwnerItemOffsetScale;
			looseHayLeftThirdPersonItemOffsetPosition = pose.ObserverItemOffsetPosition;
			looseHayLeftThirdPersonItemOffsetEuler = pose.ObserverItemOffsetEuler;
			looseHayLeftThirdPersonItemOffsetScale = pose.ObserverItemOffsetScale;
		}

		private void InitializeLooseHayLeftPrimaryPoseFromMirroredRight()
		{
			InitializeLooseHayLeftPrimaryView(firstPerson: true);
			InitializeLooseHayLeftPrimaryView(firstPerson: false);
		}

		private void InitializeLooseHayLeftPrimaryView(bool firstPerson)
		{
			Vector3 localPosition = (firstPerson ? firstPersonPosition : thirdPersonPosition);
			Quaternion localRotation = Quaternion.Euler(firstPerson ? firstPersonEuler : thirdPersonEuler);
			HayHeldPresentationMath.MirrorPoseAcrossLocalX(ref localPosition, ref localRotation);
			Vector3 vector = GetRightHandGrip(firstPerson);
			vector.x = 0f - vector.x;
			Quaternion rotation = Quaternion.Euler(GetRightWristEuler(firstPerson));
			if (WristsUseItemLocalOrientation(firstPerson))
			{
				rotation = HayHeldPresentationMath.MirrorRotationAcrossLocalX(rotation);
			}
			Vector3 vector2 = (firstPerson ? firstPersonItemOffsetPosition : thirdPersonItemOffsetPosition);
			Vector3 vector3 = (firstPerson ? firstPersonItemOffsetEuler : thirdPersonItemOffsetEuler);
			float scale = (firstPerson ? firstPersonItemOffsetScale : thirdPersonItemOffsetScale);
			float scale2 = (firstPerson ? firstPersonScale : thirdPersonScale);
			if (firstPerson)
			{
				looseHayLeftFirstPersonPosition = localPosition;
				looseHayLeftFirstPersonEuler = localRotation.eulerAngles;
				looseHayLeftFirstPersonScale = NormalizeItemOffsetScale(scale2);
				looseHayLeftFirstPersonGrip = vector;
				looseHayLeftFirstPersonWristEuler = rotation.eulerAngles;
				looseHayLeftFirstPersonWristOrientationVersion = (WristsUseItemLocalOrientation(firstPerson: true) ? 1 : 0);
				looseHayLeftFirstPersonItemOffsetPosition = vector2;
				looseHayLeftFirstPersonItemOffsetEuler = vector3;
				looseHayLeftFirstPersonItemOffsetScale = NormalizeItemOffsetScale(scale);
			}
			else
			{
				looseHayLeftThirdPersonPosition = localPosition;
				looseHayLeftThirdPersonEuler = localRotation.eulerAngles;
				looseHayLeftThirdPersonScale = NormalizeItemOffsetScale(scale2);
				looseHayLeftThirdPersonGrip = vector;
				looseHayLeftThirdPersonWristEuler = rotation.eulerAngles;
				looseHayLeftThirdPersonWristOrientationVersion = (WristsUseItemLocalOrientation(firstPerson: false) ? 1 : 0);
				looseHayLeftThirdPersonItemOffsetPosition = vector2;
				looseHayLeftThirdPersonItemOffsetEuler = vector3;
				looseHayLeftThirdPersonItemOffsetScale = NormalizeItemOffsetScale(scale);
			}
		}

		private void EnsureSeparatedViewHandPose()
		{
			if (separatedViewHandPoseVersion < 1)
			{
				firstPersonRightHandGrip = rightHandGrip;
				firstPersonLeftHandGrip = leftHandGrip;
				firstPersonRightWristEuler = rightWristEuler;
				firstPersonLeftWristEuler = leftWristEuler;
				separatedViewHandPoseVersion = 1;
			}
		}

		private void EnsureSeparatedViewLeftHandUsage()
		{
			if (separatedViewLeftHandUsageVersion < 1)
			{
				firstPersonUsesLeftHand = InferLegacyFirstPersonUsesLeftHand();
				separatedViewLeftHandUsageVersion = 1;
			}
		}

		private bool InferLegacyFirstPersonUsesLeftHand()
		{
			if (!usesLeftHand)
			{
				return false;
			}
			if (separatedViewHandPoseVersion < 1)
			{
				return true;
			}
			if (firstPersonWristOrientationVersion < 1 && !(firstPersonLeftHandGrip.sqrMagnitude > 1E-06f))
			{
				return firstPersonLeftWristEuler.sqrMagnitude > 1E-06f;
			}
			return true;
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
