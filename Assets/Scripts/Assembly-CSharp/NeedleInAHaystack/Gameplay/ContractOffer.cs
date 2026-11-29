namespace NeedleInAHaystack.Gameplay
{
	public struct ContractOffer
	{
		public int Id;

		public int Target;

		public int Reward;

		public bool IsEmpty => Id <= 0;
	}
}
