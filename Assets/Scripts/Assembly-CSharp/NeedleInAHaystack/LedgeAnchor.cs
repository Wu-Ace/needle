using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(BoxCollider))]
	public sealed class LedgeAnchor : MonoBehaviour
	{
		private struct Reservation
		{
			public bool Occupied;

			public ulong ClientId;

			public HandSide Hand;
		}

		private const int PointsPerSide = 3;

		private const int SideCount = 4;

		[SerializeField]
		private BoxCollider sourceCollider;

		[SerializeField]
		[Range(0.4f, 0.95f)]
		private float edgeSpan = 0.78f;

		[SerializeField]
		[Min(0f)]
		private float outwardOffset = 0.035f;

		[SerializeField]
		[Min(0f)]
		private float verticalOffset = 0.02f;

		private readonly Reservation[] reservations = new Reservation[12];

		public int PointCount => reservations.Length;

		private void Reset()
		{
			sourceCollider = GetComponent<BoxCollider>();
		}

		private void Awake()
		{
			if (sourceCollider == null)
			{
				sourceCollider = GetComponent<BoxCollider>();
			}
		}

		public Vector3 GetPointWorld(int index)
		{
			if (index < 0 || index >= PointCount)
			{
				throw new ArgumentOutOfRangeException("index");
			}
			Vector3 center = sourceCollider.center;
			Vector3 vector = sourceCollider.size * 0.5f;
			int num = index / 3;
			float num2 = (float)(index % 3 - 1) * edgeSpan;
			Vector3 position = num switch
			{
				0 => center + new Vector3(vector.x * num2, vector.y + verticalOffset, vector.z + outwardOffset), 
				1 => center + new Vector3((0f - vector.x) * num2, vector.y + verticalOffset, 0f - vector.z - outwardOffset), 
				2 => center + new Vector3(vector.x + outwardOffset, vector.y + verticalOffset, (0f - vector.z) * num2), 
				_ => center + new Vector3(0f - vector.x - outwardOffset, vector.y + verticalOffset, vector.z * num2), 
			};
			return base.transform.TransformPoint(position);
		}

		public Vector3 GetPointNormalWorld(int index)
		{
			if (index < 0 || index >= PointCount)
			{
				throw new ArgumentOutOfRangeException("index");
			}
			Vector3 direction = (index / 3) switch
			{
				0 => Vector3.forward, 
				1 => Vector3.back, 
				2 => Vector3.right, 
				_ => Vector3.left, 
			};
			return base.transform.TransformDirection(direction).normalized;
		}

		public bool TryReservePoint(ulong clientId, HandSide hand, int index)
		{
			if (index < 0 || index >= reservations.Length)
			{
				return false;
			}
			Reservation reservation = reservations[index];
			if (reservation.Occupied)
			{
				if (reservation.ClientId == clientId)
				{
					return reservation.Hand == hand;
				}
				return false;
			}
			for (int i = 0; i < reservations.Length; i++)
			{
				Reservation reservation2 = reservations[i];
				if (reservation2.Occupied && reservation2.ClientId == clientId && reservation2.Hand == hand)
				{
					return false;
				}
			}
			reservations[index] = new Reservation
			{
				Occupied = true,
				ClientId = clientId,
				Hand = hand
			};
			return true;
		}

		public bool IsReservedBy(ulong clientId, HandSide hand, int index)
		{
			if (index < 0 || index >= reservations.Length)
			{
				return false;
			}
			Reservation reservation = reservations[index];
			if (reservation.Occupied && reservation.ClientId == clientId)
			{
				return reservation.Hand == hand;
			}
			return false;
		}

		public bool IsPointAvailable(int index)
		{
			if (index >= 0 && index < reservations.Length)
			{
				return !reservations[index].Occupied;
			}
			return false;
		}

		public void ReleasePoint(ulong clientId, HandSide hand)
		{
			for (int i = 0; i < reservations.Length; i++)
			{
				if (IsReservedBy(clientId, hand, i))
				{
					reservations[i] = default;
					break;
				}
			}
		}

		public void ReleaseAllForClient(ulong clientId)
		{
			for (int i = 0; i < reservations.Length; i++)
			{
				if (reservations[i].Occupied && reservations[i].ClientId == clientId)
				{
					reservations[i] = default;
				}
			}
		}
	}
}
