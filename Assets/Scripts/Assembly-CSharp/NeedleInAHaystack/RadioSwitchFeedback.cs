using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class RadioSwitchFeedback
	{
		internal const float ChannelPitch = 1.12f;

		internal const float ChannelVolume = 0.85f;

		internal static RadioSwitchCue Resolve(bool wasPowered, bool nowPowered, bool channelCommand)
		{
			if (wasPowered != nowPowered)
			{
				if (!nowPowered)
				{
					return RadioSwitchCue.PowerOff;
				}
				return RadioSwitchCue.PowerOn;
			}
			if (!(channelCommand & nowPowered))
			{
				return RadioSwitchCue.None;
			}
			return RadioSwitchCue.Channel;
		}

		internal static void Play(RadioSwitchCue cue, Transform emitter)
		{
			if (cue != RadioSwitchCue.None && !(emitter == null))
			{
				bool flag = cue == RadioSwitchCue.Channel;
				GameplayEventSfx.PlayAttached((cue == RadioSwitchCue.PowerOff) ? GameplaySfxEvent.RadioSwitchOff : GameplaySfxEvent.RadioSwitchOn, emitter, flag ? 1.12f : 1f, flag ? 0.85f : 1f);
			}
		}
	}
}
