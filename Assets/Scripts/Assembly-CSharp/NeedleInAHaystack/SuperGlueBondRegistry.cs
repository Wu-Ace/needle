using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class SuperGlueBondRegistry
	{
		public readonly struct Endpoint : IEquatable<Endpoint>
		{
			public ulong BodyId { get; }

			public int PointIndex { get; }

			public int FaceIndex { get; }

			public bool IsValid
			{
				get
				{
					if (PointIndex >= 0)
					{
						return FaceIndex >= 0;
					}
					return false;
				}
			}

			public Endpoint(ulong bodyId, int pointIndex, int faceIndex)
			{
				BodyId = bodyId;
				PointIndex = pointIndex;
				FaceIndex = faceIndex;
			}

			public bool Equals(Endpoint other)
			{
				if (BodyId == other.BodyId && PointIndex == other.PointIndex)
				{
					return FaceIndex == other.FaceIndex;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is Endpoint other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return (((BodyId.GetHashCode() * 397) ^ PointIndex) * 397) ^ FaceIndex;
			}
		}

		private readonly struct PointKey : IEquatable<PointKey>
		{
			private readonly ulong bodyId;

			private readonly int pointIndex;

			public PointKey(Endpoint endpoint)
			{
				bodyId = endpoint.BodyId;
				pointIndex = endpoint.PointIndex;
			}

			public bool Equals(PointKey other)
			{
				if (bodyId == other.bodyId)
				{
					return pointIndex == other.pointIndex;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is PointKey other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return (bodyId.GetHashCode() * 397) ^ pointIndex;
			}
		}

		private readonly struct FaceKey : IEquatable<FaceKey>
		{
			private readonly ulong bodyId;

			private readonly int faceIndex;

			public FaceKey(Endpoint endpoint)
			{
				bodyId = endpoint.BodyId;
				faceIndex = endpoint.FaceIndex;
			}

			public bool Equals(FaceKey other)
			{
				if (bodyId == other.bodyId)
				{
					return faceIndex == other.faceIndex;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is FaceKey other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return (bodyId.GetHashCode() * 397) ^ faceIndex;
			}
		}

		private sealed class Reservation
		{
			public Endpoint Coated;

			public Endpoint Bonded;

			public bool IsBonded;
		}

		private static readonly SuperGlueBondRegistry shared = new SuperGlueBondRegistry();

		private readonly Dictionary<int, Reservation> reservations = new Dictionary<int, Reservation>();

		private readonly Dictionary<PointKey, int> pointOwners = new Dictionary<PointKey, int>();

		private readonly Dictionary<FaceKey, int> faceOwners = new Dictionary<FaceKey, int>();

		private readonly Dictionary<ulong, HashSet<ulong>> graph = new Dictionary<ulong, HashSet<ulong>>();

		private readonly HashSet<ulong> visited = new HashSet<ulong>();

		private readonly Queue<ulong> search = new Queue<ulong>();

		public static SuperGlueBondRegistry Shared => shared;

		public int ReservationCount => reservations.Count;

		public int BondCount { get; private set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSharedForPlaySession()
		{
			shared.Clear();
		}

		public bool TryReserveCoating(int ownerToken, Endpoint coated)
		{
			if (!coated.IsValid || reservations.ContainsKey(ownerToken) || IsOccupiedByOther(ownerToken, coated))
			{
				return false;
			}
			Reservation value = new Reservation
			{
				Coated = coated,
				Bonded = default,
				IsBonded = false
			};
			reservations.Add(ownerToken, value);
			Occupy(ownerToken, coated);
			return true;
		}

		public bool CanCompleteBond(int ownerToken, Endpoint candidate)
		{
			if (reservations.TryGetValue(ownerToken, out var value) && !value.IsBonded && candidate.IsValid && candidate.BodyId != value.Coated.BodyId && !IsOccupiedByOther(ownerToken, candidate))
			{
				return !HasPath(value.Coated.BodyId, candidate.BodyId);
			}
			return false;
		}

		public bool TryCompleteBond(int ownerToken, Endpoint candidate)
		{
			if (!CanCompleteBond(ownerToken, candidate))
			{
				return false;
			}
			Reservation reservation = reservations[ownerToken];
			reservation.Bonded = candidate;
			reservation.IsBonded = true;
			Occupy(ownerToken, candidate);
			AddGraphEdge(reservation.Coated.BodyId, candidate.BodyId);
			BondCount++;
			return true;
		}

		public bool RevertCompletion(int ownerToken)
		{
			if (!reservations.TryGetValue(ownerToken, out var value) || !value.IsBonded)
			{
				return false;
			}
			Vacate(ownerToken, value.Bonded);
			RemoveGraphEdge(value.Coated.BodyId, value.Bonded.BodyId);
			value.Bonded = default;
			value.IsBonded = false;
			BondCount = Math.Max(0, BondCount - 1);
			return true;
		}

		public bool IsOccupied(Endpoint endpoint)
		{
			if (endpoint.IsValid)
			{
				if (!pointOwners.ContainsKey(new PointKey(endpoint)))
				{
					return faceOwners.ContainsKey(new FaceKey(endpoint));
				}
				return true;
			}
			return false;
		}

		public bool WouldCreateCycle(ulong firstBodyId, ulong secondBodyId)
		{
			if (firstBodyId != secondBodyId)
			{
				return HasPath(firstBodyId, secondBodyId);
			}
			return true;
		}

		public void Release(int ownerToken)
		{
			if (reservations.TryGetValue(ownerToken, out var value))
			{
				Vacate(ownerToken, value.Coated);
				if (value.IsBonded)
				{
					Vacate(ownerToken, value.Bonded);
					RemoveGraphEdge(value.Coated.BodyId, value.Bonded.BodyId);
					BondCount = Math.Max(0, BondCount - 1);
				}
				reservations.Remove(ownerToken);
			}
		}

		public void Clear()
		{
			reservations.Clear();
			pointOwners.Clear();
			faceOwners.Clear();
			graph.Clear();
			visited.Clear();
			search.Clear();
			BondCount = 0;
		}

		private bool IsOccupiedByOther(int ownerToken, Endpoint endpoint)
		{
			if (!IsOwnedByOther(pointOwners, new PointKey(endpoint), ownerToken))
			{
				return IsOwnedByOther(faceOwners, new FaceKey(endpoint), ownerToken);
			}
			return true;
		}

		private static bool IsOwnedByOther<TKey>(Dictionary<TKey, int> owners, TKey key, int ownerToken)
		{
			if (owners.TryGetValue(key, out var value))
			{
				return value != ownerToken;
			}
			return false;
		}

		private void Occupy(int ownerToken, Endpoint endpoint)
		{
			pointOwners[new PointKey(endpoint)] = ownerToken;
			faceOwners[new FaceKey(endpoint)] = ownerToken;
		}

		private void Vacate(int ownerToken, Endpoint endpoint)
		{
			PointKey key = new PointKey(endpoint);
			if (pointOwners.TryGetValue(key, out var value) && value == ownerToken)
			{
				pointOwners.Remove(key);
			}
			FaceKey key2 = new FaceKey(endpoint);
			if (faceOwners.TryGetValue(key2, out var value2) && value2 == ownerToken)
			{
				faceOwners.Remove(key2);
			}
		}

		private bool HasPath(ulong first, ulong second)
		{
			if (first == second)
			{
				return true;
			}
			if (!graph.ContainsKey(first) || !graph.ContainsKey(second))
			{
				return false;
			}
			visited.Clear();
			search.Clear();
			visited.Add(first);
			search.Enqueue(first);
			while (search.Count > 0)
			{
				ulong key = search.Dequeue();
				if (!graph.TryGetValue(key, out var value))
				{
					continue;
				}
				foreach (ulong item in value)
				{
					if (item == second)
					{
						return true;
					}
					if (visited.Add(item))
					{
						search.Enqueue(item);
					}
				}
			}
			return false;
		}

		private void AddGraphEdge(ulong first, ulong second)
		{
			GetOrCreateNeighbours(first).Add(second);
			GetOrCreateNeighbours(second).Add(first);
		}

		private void RemoveGraphEdge(ulong first, ulong second)
		{
			RemoveNeighbour(first, second);
			RemoveNeighbour(second, first);
		}

		private HashSet<ulong> GetOrCreateNeighbours(ulong bodyId)
		{
			if (!graph.TryGetValue(bodyId, out var value))
			{
				value = new HashSet<ulong>();
				graph.Add(bodyId, value);
			}
			return value;
		}

		private void RemoveNeighbour(ulong bodyId, ulong neighbour)
		{
			if (graph.TryGetValue(bodyId, out var value))
			{
				value.Remove(neighbour);
				if (value.Count == 0)
				{
					graph.Remove(bodyId);
				}
			}
		}
	}
}
