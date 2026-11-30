using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class JoinerConveyorPath
	{
		public static void Sample(Vector3 local, int side, out Vector3 direction, out Vector3 offset)
		{
			YConveyorPath.Sample(new Vector3(0f - local.x, local.y, 0f - local.z), -side, out var direction2, out var offset2);
			direction = new Vector3(direction2.x, direction2.y, direction2.z);
			offset = new Vector3(0f - offset2.x, offset2.y, 0f - offset2.z);
		}
	}
}
