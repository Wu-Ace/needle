using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(-10000)]
	public sealed class VanInteriorLayoutRuntime : MonoBehaviour
	{
		[Serializable]
		private struct LocalPose
		{
			[SerializeField]
			private Vector3 position;

			[SerializeField]
			private Quaternion rotation;

			[SerializeField]
			private Vector3 scale;

			public Vector3 Position => position;

			public Quaternion Rotation => rotation;

			public Vector3 Scale => scale;

			public Matrix4x4 Matrix => Matrix4x4.TRS(position, rotation, scale);

			public static LocalPose Capture(Transform target)
			{
				if (!(target == null))
				{
					return new LocalPose
					{
						position = target.localPosition,
						rotation = target.localRotation,
						scale = target.localScale
					};
				}
				return default;
			}

			public bool Matches(Transform target)
			{
				if (target == null)
				{
					return false;
				}
				if ((target.localPosition - position).sqrMagnitude <= 1E-08f && Mathf.Abs(Quaternion.Dot(target.localRotation, rotation)) >= 0.999999f)
				{
					return (target.localScale - scale).sqrMagnitude <= 1E-08f;
				}
				return false;
			}

			public static Matrix4x4 MatrixOf(Transform target)
			{
				return Matrix4x4.TRS(target.localPosition, target.localRotation, target.localScale);
			}

			public static Vector3 SafeScaleRatio(Vector3 numerator, Vector3 denominator)
			{
				return new Vector3(SafeRatio(numerator.x, denominator.x), SafeRatio(numerator.y, denominator.y), SafeRatio(numerator.z, denominator.z));
			}

			private static float SafeRatio(float numerator, float denominator)
			{
				if (!(Mathf.Abs(denominator) <= 1E-06f))
				{
					return numerator / denominator;
				}
				return 1f;
			}
		}

		public const int CurrentLayoutVersion = 2;

		[SerializeField]
		[HideInInspector]
		private int layoutVersion;

		[SerializeField]
		[HideInInspector]
		private Transform frontBulkhead;

		[SerializeField]
		[HideInInspector]
		private Transform consoleRoot;

		[SerializeField]
		[HideInInspector]
		private Transform computerVisual;

		[SerializeField]
		[HideInInspector]
		private Transform computerPedestal;

		[SerializeField]
		[HideInInspector]
		private Transform computerCollider;

		[SerializeField]
		[HideInInspector]
		private Transform interactionPoint;

		[SerializeField]
		[HideInInspector]
		private LocalPose frontBulkheadPose;

		[SerializeField]
		[HideInInspector]
		private LocalPose consoleRootPose;

		[SerializeField]
		[HideInInspector]
		private LocalPose computerVisualPose;

		[SerializeField]
		[HideInInspector]
		private LocalPose computerPedestalPose;

		[SerializeField]
		[HideInInspector]
		private LocalPose computerColliderPose;

		[SerializeField]
		[HideInInspector]
		private LocalPose interactionPointPose;

		public bool IsCurrentLayout => layoutVersion == 2;

		private void Awake()
		{
			ApplyLayout();
		}

		public void Configure(Transform configuredFrontBulkhead, Transform configuredConsoleRoot, Transform configuredComputerVisual, Transform configuredComputerPedestal, Transform configuredComputerCollider, Transform configuredInteractionPoint)
		{
			frontBulkhead = configuredFrontBulkhead;
			consoleRoot = configuredConsoleRoot;
			computerVisual = configuredComputerVisual;
			computerPedestal = configuredComputerPedestal;
			computerCollider = configuredComputerCollider;
			interactionPoint = configuredInteractionPoint;
			frontBulkheadPose = LocalPose.Capture(frontBulkhead);
			consoleRootPose = LocalPose.Capture(consoleRoot);
			computerVisualPose = LocalPose.Capture(computerVisual);
			computerPedestalPose = LocalPose.Capture(computerPedestal);
			computerColliderPose = LocalPose.Capture(computerCollider);
			interactionPointPose = LocalPose.Capture(interactionPoint);
			layoutVersion = 2;
		}

		public void ApplyLayout()
		{
			if (IsCurrentLayout)
			{
				FollowAuthoredComputerVisual(computerCollider, computerColliderPose);
				FollowAuthoredComputerVisual(interactionPoint, interactionPointPose);
			}
		}

		private void FollowAuthoredComputerVisual(Transform anchor, LocalPose certifiedAnchorPose)
		{
			if (!(computerVisual == null) && !(anchor == null) && !(computerVisual.parent != anchor.parent) && !computerVisualPose.Matches(computerVisual) && certifiedAnchorPose.Matches(anchor))
			{
				Matrix4x4 matrix = computerVisualPose.Matrix;
				if (!(Mathf.Abs(matrix.determinant) <= 1E-06f))
				{
					Vector3 localPosition = (LocalPose.MatrixOf(computerVisual) * matrix.inverse).MultiplyPoint3x4(certifiedAnchorPose.Position);
					Quaternion localRotation = computerVisual.localRotation * Quaternion.Inverse(computerVisualPose.Rotation) * certifiedAnchorPose.Rotation;
					Vector3 localScale = Vector3.Scale(certifiedAnchorPose.Scale, LocalPose.SafeScaleRatio(computerVisual.localScale, computerVisualPose.Scale));
					anchor.SetLocalPositionAndRotation(localPosition, localRotation);
					anchor.localScale = localScale;
				}
			}
		}
	}
}
