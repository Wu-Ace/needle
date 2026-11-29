using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public readonly struct HayPrimaryHandPoseVariant
	{
		public bool Enabled { get; }

		public Vector3 OwnerPosition { get; }

		public Vector3 OwnerEuler { get; }

		public float OwnerScale { get; }

		public Vector3 ObserverPosition { get; }

		public Vector3 ObserverEuler { get; }

		public float ObserverScale { get; }

		public Vector3 OwnerPrimaryGripLocalPosition { get; }

		public Vector3 ObserverPrimaryGripLocalPosition { get; }

		public Vector3 OwnerPrimaryWristEuler { get; }

		public Vector3 ObserverPrimaryWristEuler { get; }

		public bool OwnerWristUsesItemLocalOrientation { get; }

		public bool ObserverWristUsesItemLocalOrientation { get; }

		public Vector3 OwnerItemOffsetPosition { get; }

		public Vector3 OwnerItemOffsetEuler { get; }

		public float OwnerItemOffsetScale { get; }

		public Vector3 ObserverItemOffsetPosition { get; }

		public Vector3 ObserverItemOffsetEuler { get; }

		public float ObserverItemOffsetScale { get; }

		public HayPrimaryHandPoseVariant(bool enabled, Vector3 ownerPosition, Vector3 ownerEuler, float ownerScale, Vector3 observerPosition, Vector3 observerEuler, float observerScale, Vector3 ownerPrimaryGripLocalPosition, Vector3 observerPrimaryGripLocalPosition, Vector3 ownerPrimaryWristEuler, Vector3 observerPrimaryWristEuler, bool ownerWristUsesItemLocalOrientation, bool observerWristUsesItemLocalOrientation, Vector3 ownerItemOffsetPosition, Vector3 ownerItemOffsetEuler, float ownerItemOffsetScale, Vector3 observerItemOffsetPosition, Vector3 observerItemOffsetEuler, float observerItemOffsetScale)
		{
			Enabled = enabled;
			OwnerPosition = ownerPosition;
			OwnerEuler = ownerEuler;
			OwnerScale = NormalizeScale(ownerScale);
			ObserverPosition = observerPosition;
			ObserverEuler = observerEuler;
			ObserverScale = NormalizeScale(observerScale);
			OwnerPrimaryGripLocalPosition = ownerPrimaryGripLocalPosition;
			ObserverPrimaryGripLocalPosition = observerPrimaryGripLocalPosition;
			OwnerPrimaryWristEuler = ownerPrimaryWristEuler;
			ObserverPrimaryWristEuler = observerPrimaryWristEuler;
			OwnerWristUsesItemLocalOrientation = ownerWristUsesItemLocalOrientation;
			ObserverWristUsesItemLocalOrientation = observerWristUsesItemLocalOrientation;
			OwnerItemOffsetPosition = ownerItemOffsetPosition;
			OwnerItemOffsetEuler = ownerItemOffsetEuler;
			OwnerItemOffsetScale = NormalizeScale(ownerItemOffsetScale);
			ObserverItemOffsetPosition = observerItemOffsetPosition;
			ObserverItemOffsetEuler = observerItemOffsetEuler;
			ObserverItemOffsetScale = NormalizeScale(observerItemOffsetScale);
		}

		private static float NormalizeScale(float scale)
		{
			if (!(scale <= 0.0001f))
			{
				return Mathf.Max(0.01f, scale);
			}
			return 1f;
		}
	}
}
