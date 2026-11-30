using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack
{
	internal sealed class GameplayHapticsHost : MonoBehaviour
	{
		private Gamepad activePad;

		private float lowMotor;

		private float highMotor;

		private float stopAt = float.NegativeInfinity;

		public void Play(float low, float high, float duration)
		{
			Gamepad current = Gamepad.current;
			if (current != null)
			{
				if (activePad != null && activePad != current)
				{
					activePad.ResetHaptics();
				}
				activePad = current;
				lowMotor = Mathf.Max(lowMotor, Mathf.Clamp01(low));
				highMotor = Mathf.Max(highMotor, Mathf.Clamp01(high));
				stopAt = Mathf.Max(stopAt, Time.unscaledTime + Mathf.Max(0.02f, duration));
				activePad.SetMotorSpeeds(lowMotor, highMotor);
			}
		}

		private void Update()
		{
			if (activePad != null && !(Time.unscaledTime < stopAt))
			{
				StopImmediately();
			}
		}

		private void OnApplicationFocus(bool focused)
		{
			if (!focused)
			{
				StopImmediately();
			}
		}

		private void OnDisable()
		{
			StopImmediately();
		}

		public void StopImmediately()
		{
			activePad?.ResetHaptics();
			activePad = null;
			lowMotor = (highMotor = 0f);
			stopAt = float.NegativeInfinity;
		}
	}
}
