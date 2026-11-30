using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class ConveyorAmbientPresentation : MonoBehaviour
	{
		private bool active;

		public void SetActive(bool value)
		{
			if (active == value)
			{
				if (active && base.isActiveAndEnabled)
				{
					UpdateRegistration(playing: true);
				}
			}
			else
			{
				active = value;
				UpdateRegistration(active && base.isActiveAndEnabled);
			}
		}

		private void OnEnable()
		{
			if (active)
			{
				UpdateRegistration(playing: true);
			}
		}

		private void OnDisable()
		{
			UpdateRegistration(playing: false);
		}

		private void UpdateRegistration(bool playing)
		{
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ConveyorAmbience, base.transform, playing, playing ? 0.34f : 0f);
		}
	}
}
