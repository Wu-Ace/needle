using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public readonly struct BuriedFindStateChange
	{
		public readonly BuriedFindItem Item;

		public readonly uint FindId;

		public readonly BuriedFindType Type;

		public readonly BuriedFindLifecycle Lifecycle;

		public readonly int VariantStage;

		public readonly Vector3 Position;

		public readonly Quaternion Rotation;

		public readonly ulong AttachmentNetworkId;

		public readonly string AttachmentSocket;

		public readonly string AttachmentTargetPath;

		public BuriedFindStateChange(BuriedFindItem item, BuriedFindLifecycle lifecycle, int variantStage, ulong attachmentNetworkId, string attachmentSocket, string attachmentTargetPath)
		{
			Item = item;
			FindId = ((item != null) ? item.FindId : 0u);
			Type = ((item != null) ? item.FindType : BuriedFindType.BeeNest);
			Lifecycle = lifecycle;
			VariantStage = variantStage;
			Position = ((item != null) ? item.transform.position : Vector3.zero);
			Rotation = ((item != null) ? item.transform.rotation : Quaternion.identity);
			AttachmentNetworkId = attachmentNetworkId;
			AttachmentSocket = attachmentSocket ?? string.Empty;
			AttachmentTargetPath = attachmentTargetPath ?? string.Empty;
		}
	}
}
