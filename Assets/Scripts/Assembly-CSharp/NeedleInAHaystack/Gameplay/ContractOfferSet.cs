using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct ContractOfferSet : INetworkSerializable, IEquatable<ContractOfferSet>
	{
		public int Id0;

		public int Id1;

		public int Id2;

		public int Target0;

		public int Target1;

		public int Target2;

		public int Reward0;

		public int Reward1;

		public int Reward2;

		public ContractOffer Get(int slot)
		{
			return slot switch
			{
				0 => new ContractOffer
				{
					Id = Id0,
					Target = Target0,
					Reward = Reward0
				}, 
				1 => new ContractOffer
				{
					Id = Id1,
					Target = Target1,
					Reward = Reward1
				}, 
				2 => new ContractOffer
				{
					Id = Id2,
					Target = Target2,
					Reward = Reward2
				}, 
				_ => default, 
			};
		}

		public static ContractOfferSet From(ContractOffer[] offers)
		{
			return new ContractOfferSet
			{
				Id0 = offers[0].Id,
				Target0 = offers[0].Target,
				Reward0 = offers[0].Reward,
				Id1 = offers[1].Id,
				Target1 = offers[1].Target,
				Reward1 = offers[1].Reward,
				Id2 = offers[2].Id,
				Target2 = offers[2].Target,
				Reward2 = offers[2].Reward
			};
		}

		public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
		{
			s.SerializeValue(ref Id0, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Id1, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Id2, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Target0, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Target1, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Target2, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Reward0, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Reward1, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Reward2, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(ContractOfferSet o)
		{
			if (Id0 == o.Id0 && Id1 == o.Id1 && Id2 == o.Id2 && Target0 == o.Target0 && Target1 == o.Target1 && Target2 == o.Target2 && Reward0 == o.Reward0 && Reward1 == o.Reward1)
			{
				return Reward2 == o.Reward2;
			}
			return false;
		}
	}
}
