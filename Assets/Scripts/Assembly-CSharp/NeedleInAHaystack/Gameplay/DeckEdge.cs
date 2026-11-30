using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public readonly struct DeckEdge
	{
		public readonly Vector3 Center;

		public readonly Vector3 Outward;

		public readonly Vector3 Tangent;

		public readonly float HalfLength;

		public readonly int Deck;

		public DeckEdge(Vector3 center, Vector3 outward, Vector3 tangent, float halfLength, int deck)
		{
			Center = center;
			Outward = outward;
			Tangent = tangent;
			HalfLength = halfLength;
			Deck = deck;
		}
	}
}
