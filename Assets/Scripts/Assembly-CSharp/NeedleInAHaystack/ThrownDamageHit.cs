using UnityEngine;

namespace NeedleInAHaystack
{
	public readonly struct ThrownDamageHit
	{
		public Component Source { get; }

		public uint ThrowSequence { get; }

		public ThrownDamageKind Kind { get; }

		public Vector3 Point { get; }

		public float RelativeSpeed { get; }

		public Vector3 Origin { get; }

		public bool IsValid
		{
			get
			{
				if (Source != null && ThrowSequence != 0)
				{
					return RelativeSpeed >= 0f;
				}
				return false;
			}
		}

		public ThrownDamageHit(Component source, uint throwSequence, ThrownDamageKind kind, Vector3 point, float relativeSpeed)
			: this(source, throwSequence, kind, point, relativeSpeed, point)
		{
		}

		public ThrownDamageHit(Component source, uint throwSequence, ThrownDamageKind kind, Vector3 point, float relativeSpeed, Vector3 origin)
		{
			Source = source;
			ThrowSequence = throwSequence;
			Kind = kind;
			Point = point;
			RelativeSpeed = relativeSpeed;
			Origin = origin;
		}
	}
}
