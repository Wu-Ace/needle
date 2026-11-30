using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public readonly struct DeckSurface
	{
		public readonly Vector3 Position;

		public readonly Quaternion Rotation;

		public readonly Vector2 Footprint;

		public readonly float TopHeight;

		public readonly bool IsFloor;

		public Vector3 Top => Position + Rotation * (Vector3.up * TopHeight);

		public DeckSurface(Vector3 position, Quaternion rotation, Vector2 footprint, float topHeight, bool isFloor)
		{
			Position = position;
			Rotation = rotation;
			Footprint = footprint;
			TopHeight = topHeight;
			IsFloor = isFloor;
		}

		public static DeckSurface Platform(Vector3 position, Quaternion rotation, Vector3 platformSize)
		{
			return new DeckSurface(position, rotation, new Vector2(platformSize.x, platformSize.z), platformSize.y + 0.025f, isFloor: false);
		}

		public static DeckSurface Floor(Vector3 position, Quaternion rotation)
		{
			return new DeckSurface(position, rotation, new Vector2(5f, 5f), 0.06f, isFloor: true);
		}
	}
}
