namespace NeedleInAHaystack
{
	public sealed class CampaignSlotUxState
	{
		public const int NoPendingReplacement = -1;

		public int PendingReplacementSlotIndex { get; private set; } = -1;

		public string Feedback { get; private set; } = string.Empty;

		public bool IsReplacementPendingFor(int slotIndex)
		{
			if (slotIndex >= 0)
			{
				return PendingReplacementSlotIndex == slotIndex;
			}
			return false;
		}

		public bool ConfirmOrArmReplacement(int slotIndex, bool occupied)
		{
			if (slotIndex < 0)
			{
				SetFailure("Select a campaign slot first.");
				return false;
			}
			if (!occupied)
			{
				Reset();
				return true;
			}
			if (PendingReplacementSlotIndex != slotIndex)
			{
				PendingReplacementSlotIndex = slotIndex;
				Feedback = $"WARNING: SLOT {slotIndex + 1} WILL BE PERMANENTLY REPLACED. " + "PRESS CONFIRM ERASE & START OVER TO CONTINUE.";
				return false;
			}
			Reset();
			return true;
		}

		public void CancelReplacement(bool clearFeedback = false)
		{
			PendingReplacementSlotIndex = -1;
			if (clearFeedback)
			{
				Feedback = string.Empty;
			}
		}

		public void SetSuccess(string message)
		{
			PendingReplacementSlotIndex = -1;
			Feedback = message?.Trim() ?? string.Empty;
		}

		public void SetFailure(string message)
		{
			PendingReplacementSlotIndex = -1;
			Feedback = (string.IsNullOrWhiteSpace(message) ? "The campaign save operation failed." : message.Trim());
		}

		public void SetPersistenceFailure(CampaignProgressService service, string fallback)
		{
			string text = service?.LastPersistenceError;
			SetFailure(string.IsNullOrWhiteSpace(text) ? fallback : text);
		}

		public string GetVisibleFeedback(CampaignProgressService service, string fallback)
		{
			if (!string.IsNullOrWhiteSpace(Feedback))
			{
				return Feedback;
			}
			string text = service?.LastPersistenceError;
			string text2;
			if (string.IsNullOrWhiteSpace(text))
			{
				text2 = fallback;
				if (text2 == null)
				{
					return string.Empty;
				}
			}
			else
			{
				text2 = text;
			}
			return text2;
		}

		public void Reset()
		{
			PendingReplacementSlotIndex = -1;
			Feedback = string.Empty;
		}
	}
}
