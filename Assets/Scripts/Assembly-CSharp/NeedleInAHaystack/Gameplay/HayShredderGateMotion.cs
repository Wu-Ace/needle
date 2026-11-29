using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class HayShredderGateMotion : MonoBehaviour
	{
		private const float HoldAfterLastAcceptSeconds = 0.31f;

		private Transform target;

		private Vector3 basePosition;

		private Vector3 baseScale;

		private float startedAt;

		private float holdUntil;

		private bool active;

		public void Configure(Transform configuredTarget)
		{
			target = configuredTarget;
			if (!(target == null))
			{
				basePosition = target.localPosition;
				baseScale = target.localScale;
			}
		}

		public void Play()
		{
			if (!(target == null))
			{
				float unscaledTime = Time.unscaledTime;
				if (!active)
				{
					startedAt = unscaledTime;
					active = true;
				}
				holdUntil = Mathf.Max(holdUntil, unscaledTime + 0.31f);
			}
		}

		private void Update()
		{
			if (active && !(target == null))
			{
				float unscaledTime = Time.unscaledTime;
				HayShredderGatePose hayShredderGatePose = HayShredderGateMotionPolicy.Resolve(unscaledTime - startedAt, holdUntil - unscaledTime);
				target.localPosition = basePosition + Vector3.down * (0.055f * hayShredderGatePose.Dip);
				target.localScale = new Vector3(baseScale.x * (1f + hayShredderGatePose.Compression * 0.28f), baseScale.y * (1f - hayShredderGatePose.Compression), baseScale.z * (1f + hayShredderGatePose.Compression * 0.18f));
				if (!(unscaledTime < holdUntil + 0.18f))
				{
					target.localPosition = basePosition;
					target.localScale = baseScale;
					active = false;
				}
			}
		}
	}
}
