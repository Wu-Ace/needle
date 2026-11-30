using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(500)]
	[DisallowMultipleComponent]
	public sealed class ProceduralTerrainVerticalAlignment : MonoBehaviour
	{
		[SerializeField]
		private Transform surfaceReference;

		[SerializeField]
		private Transform[] rootsToShift = Array.Empty<Transform>();

		[SerializeField]
		private float surfaceOffset;

		private bool aligned;

		public Transform SurfaceReference => surfaceReference;

		public Transform[] RootsToShift => rootsToShift ?? Array.Empty<Transform>();

		public void Configure(Transform configuredSurfaceReference, params Transform[] configuredRootsToShift)
		{
			surfaceReference = configuredSurfaceReference;
			rootsToShift = configuredRootsToShift ?? Array.Empty<Transform>();
			aligned = false;
		}

		private void Start()
		{
			TryAlignNow();
		}

		private void LateUpdate()
		{
			if (!aligned)
			{
				TryAlignNow();
			}
		}

		public bool TryAlignNow()
		{
			if (aligned || surfaceReference == null)
			{
				return false;
			}
			ProceduralCampaignLevel proceduralCampaignLevel = ProceduralCampaignLevel.FindForScene(this);
			if (proceduralCampaignLevel == null || !proceduralCampaignLevel.TrySampleTerrainSurface(surfaceReference.position, out var surfaceY))
			{
				return false;
			}
			float num = CalculateVerticalDelta(surfaceY, surfaceReference.position.y, surfaceOffset);
			if (!float.IsFinite(num))
			{
				return false;
			}
			int num2 = 0;
			for (int i = 0; i < rootsToShift.Length; i++)
			{
				Transform transform = rootsToShift[i];
				if (transform == null)
				{
					continue;
				}
				bool flag = false;
				for (int j = 0; j < i; j++)
				{
					if (rootsToShift[j] == transform)
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					transform.position += Vector3.up * num;
					num2++;
				}
			}
			aligned = num2 > 0;
			return aligned;
		}

		internal static float CalculateVerticalDelta(float sampledSurfaceY, float authoredReferenceY, float offset)
		{
			return sampledSurfaceY + offset - authoredReferenceY;
		}
	}
}
