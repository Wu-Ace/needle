using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal interface IAnimalToolTarget
	{
		bool CanReceiveToolStrike { get; }

		bool ReceiveToolStrikeServer(HayTool tool, Vector3 point, Vector3 direction, Vector3 origin);
	}
}
