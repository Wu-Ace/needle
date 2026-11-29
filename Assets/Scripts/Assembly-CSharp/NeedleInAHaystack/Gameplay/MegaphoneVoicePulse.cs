using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class MegaphoneVoicePulse : MonoBehaviour
	{
		private ProximityVoiceChat voice;

		private Vector3 restScale;

		private float level;

		private bool captured;

		public void Bind(ProximityVoiceChat source)
		{
			voice = source;
		}

		private void OnEnable()
		{
			restScale = base.transform.localScale;
			captured = true;
		}

		internal static float ScaleForLevel(float amplitude)
		{
			return 1f + 0.14f * Mathf.Pow(Mathf.Clamp01(amplitude * 8.5f), 0.72f);
		}

		private void LateUpdate()
		{
			float num = ((voice != null && (voice.IsTransmitting || voice.IsReceiving)) ? voice.InstantPresentationVoiceLevel : 0f);
			level = ((num >= level) ? num : Mathf.MoveTowards(level, num, Time.unscaledDeltaTime * 2f));
			base.transform.localScale = restScale * ScaleForLevel(level);
		}

		private void OnDisable()
		{
			if (captured)
			{
				base.transform.localScale = restScale;
			}
			level = 0f;
		}
	}
}
