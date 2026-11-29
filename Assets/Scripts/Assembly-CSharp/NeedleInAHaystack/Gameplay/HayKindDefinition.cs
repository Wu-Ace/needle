using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public readonly struct HayKindDefinition
	{
		public readonly string Name;

		public readonly HayKindLook Look;

		public readonly Color Base;

		public readonly Color Accent;

		public readonly Color Middle;

		public readonly float Glow;

		public HayKindDefinition(string name, HayKindLook look, Color baseColor, Color accent, float glow = 0f, Color? middle = null)
		{
			Name = name;
			Look = look;
			Base = baseColor;
			Accent = accent;
			Middle = middle ?? Color.Lerp(baseColor, accent, 0.5f);
			Glow = glow;
		}
	}
}
