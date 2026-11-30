using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayToolDropMarker : MonoBehaviour
	{
		public HaystackDirector Director { get; private set; }

		public uint DropId { get; private set; }

		public HayTool Tool { get; private set; }

		public void Configure(HaystackDirector director, uint dropId, HayTool tool)
		{
			Director = director;
			DropId = dropId;
			Tool = tool;
			base.gameObject.name = $"Dropped {HayToolNames.DisplayName(tool)} [{dropId}]";
		}
	}
}
