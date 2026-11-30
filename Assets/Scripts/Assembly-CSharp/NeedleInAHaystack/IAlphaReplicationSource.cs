using System.Collections.Generic;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	public interface IAlphaReplicationSource
	{
		void CollectCandidates(ulong clientId, List<AlphaCandidate> into);

		int Write(ref FastBufferWriter writer, AlphaCandidate c);

		void Read(ref FastBufferReader reader, int serverTick);
	}
}
