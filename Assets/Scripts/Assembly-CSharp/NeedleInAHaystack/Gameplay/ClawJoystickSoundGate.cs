using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal struct ClawJoystickSoundGate
	{
		private Vector2 lastDirection;

		private float nextSoundAt;

		internal void Reset(Vector2 input)
		{
			lastDirection = input;
			nextSoundAt = float.NegativeInfinity;
		}

		internal bool TryMove(Vector2 input, float now)
		{
			if (input.sqrMagnitude < 0.04f)
			{
				lastDirection = Vector2.zero;
				return false;
			}
			if (!(lastDirection.sqrMagnitude < 0.04f) && !(Vector2.Angle(lastDirection, input) >= 40f))
			{
				return false;
			}
			lastDirection = input;
			if (now < nextSoundAt)
			{
				return false;
			}
			nextSoundAt = now + 0.12f;
			return true;
		}
	}
}
