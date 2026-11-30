using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class LocalStreamerExtraEvent
	{
		public int effect = -1;

		public string key = string.Empty;

		public int amount;

		public bool InUse => StreamerEffects.IsDefined(effect);

		public LocalStreamerExtraEvent Clone()
		{
			return (LocalStreamerExtraEvent)MemberwiseClone();
		}

		public void Normalize()
		{
			if (key == null)
			{
				key = string.Empty;
			}
			if (InUse)
			{
				amount = Math.Max(0, amount);
				return;
			}
			effect = -1;
			key = string.Empty;
			amount = 0;
		}
	}
}
