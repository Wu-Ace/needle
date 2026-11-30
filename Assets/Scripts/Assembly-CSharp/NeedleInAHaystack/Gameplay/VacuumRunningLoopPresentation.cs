using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class VacuumRunningLoopPresentation : MonoBehaviour
	{
		internal const float LoopGain = 0.304f;

		private Transform soundAnchor;

		private bool powered;

		private bool registered;

		public void SetPowered(Transform anchor, bool value)
		{
			if (soundAnchor == anchor && powered == value && ((value && registered) || (!value && !registered)))
			{
				return;
			}
			if (soundAnchor != anchor)
			{
				StopRegisteredLoop();
				soundAnchor = anchor;
			}
			powered = value;
			if (base.isActiveAndEnabled)
			{
				if (powered)
				{
					RegisterLoop();
				}
				else
				{
					StopRegisteredLoop();
				}
			}
		}

		private void OnEnable()
		{
			if (powered)
			{
				RegisterLoop();
			}
		}

		private void OnDisable()
		{
			StopRegisteredLoop();
		}

		private void OnDestroy()
		{
			StopRegisteredLoop();
		}

		private void RegisterLoop()
		{
			if (!(soundAnchor == null))
			{
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.VacuumRunning, soundAnchor, playing: true, 0.304f);
				registered = true;
			}
		}

		private void StopRegisteredLoop()
		{
			if (registered && !(soundAnchor == null))
			{
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.VacuumRunning, soundAnchor, playing: false, 0f);
				registered = false;
			}
		}
	}
}
