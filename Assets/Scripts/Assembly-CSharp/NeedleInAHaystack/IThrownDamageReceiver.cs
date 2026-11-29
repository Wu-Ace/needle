namespace NeedleInAHaystack
{
	public interface IThrownDamageReceiver
	{
		bool TryApplyThrownDamageServer(in ThrownDamageHit hit);
	}
}
