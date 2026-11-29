using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class PlanePackageParachuteLifetime : MonoBehaviour
	{
		private double fadeAt;

		private HaystackDirector clock;

		private Vector3 authoredScale;

		public void Configure(double fadeStart, HaystackDirector runClock)
		{
			fadeAt = fadeStart;
			clock = runClock;
			authoredScale = base.transform.localScale;
		}

		private void LateUpdate()
		{
			if (clock == null)
			{
				Object.Destroy(base.gameObject);
				return;
			}
			float num = Mathf.Clamp01((float)(((double)clock.ElapsedSeconds - fadeAt) / 1.1));
			base.transform.localScale = authoredScale * (1f - num);
			if (num >= 1f)
			{
				Object.Destroy(base.gameObject);
			}
		}
	}
}
