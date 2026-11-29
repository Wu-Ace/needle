using UnityEngine;

namespace NeedleInAHaystack
{
	public interface IHandIkGoalSource
	{
		bool TryGetHandIkGoal(HandSide hand, out Pose goal);
	}
}
