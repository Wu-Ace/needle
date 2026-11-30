using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-19000)]
	[DisallowMultipleComponent]
	public sealed class VanRelativePlacement : MonoBehaviour
	{
		[SerializeField]
		private Transform vanRoot;

		[SerializeField]
		private Vector3 vanLocalPosition;

		[SerializeField]
		private Vector3 vanLocalEuler;

		public void Configure(Transform configuredVanRoot, Vector3 localPosition, Vector3 localEuler)
		{
			vanRoot = configuredVanRoot;
			vanLocalPosition = localPosition;
			vanLocalEuler = localEuler;
		}

		private void Awake()
		{
			if (!(vanRoot == null))
			{
				ProceduralCampaignLevel proceduralCampaignLevel = ProceduralCampaignLevel.FindForScene(this);
				if (!(proceduralCampaignLevel != null) || !proceduralCampaignLevel.UsesAuthoredSceneLayout)
				{
					ApplyVanRelativePose();
				}
			}
		}

		private void ApplyVanRelativePose()
		{
			base.transform.SetPositionAndRotation(vanRoot.TransformPoint(vanLocalPosition), vanRoot.rotation * Quaternion.Euler(vanLocalEuler));
		}
	}
}
