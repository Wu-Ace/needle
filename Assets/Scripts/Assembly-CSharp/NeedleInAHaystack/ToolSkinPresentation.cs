using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class ToolSkinPresentation : MonoBehaviour
	{
		private sealed class Slot
		{
			public Renderer renderer;

			public int index;

			public Material original;

			public Matrix4x4 coordinates;
		}

		private readonly List<Slot> slots = new List<Slot>();

		private MaterialPropertyBlock block;

		private CrewSuitColor owner;

		private SkinTarget target;

		private uint applied = uint.MaxValue;

		private bool configured;

		public int AccentSlotCount => slots.Count;

		public uint Style
		{
			get
			{
				if (applied != uint.MaxValue)
				{
					return applied;
				}
				return 0u;
			}
		}

		public void Configure(SkinTarget value)
		{
			if (configured && target == value)
			{
				return;
			}
			if (configured)
			{
				Apply(0u);
			}
			target = value;
			configured = true;
			slots.Clear();
			if (block == null)
			{
				block = new MaterialPropertyBlock();
			}
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					if (SkinPresentation.IsAccent(target, renderer, sharedMaterials[j]))
					{
						slots.Add(new Slot
						{
							renderer = renderer,
							index = j,
							original = sharedMaterials[j]
						});
					}
				}
			}
			Bounds bounds = default;
			bool flag = false;
			foreach (Slot slot in slots)
			{
				Matrix4x4 matrix4x = base.transform.worldToLocalMatrix * slot.renderer.localToWorldMatrix;
				Bounds localBounds = slot.renderer.localBounds;
				for (int k = 0; k < 8; k++)
				{
					Vector3 b = new Vector3(((k & 1) != 0) ? 1 : (-1), ((k & 2) != 0) ? 1 : (-1), ((k & 4) != 0) ? 1 : (-1));
					Vector3 vector = matrix4x.MultiplyPoint3x4(localBounds.center + Vector3.Scale(localBounds.extents, b));
					if (!flag)
					{
						bounds = new Bounds(vector, Vector3.zero);
						flag = true;
					}
					else
					{
						bounds.Encapsulate(vector);
					}
				}
			}
			float num = 1f / Mathf.Max(0.001f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)));
			Matrix4x4 matrix4x2 = Matrix4x4.Scale(Vector3.one * num) * Matrix4x4.Translate(-bounds.center);
			foreach (Slot slot2 in slots)
			{
				slot2.coordinates = matrix4x2 * base.transform.worldToLocalMatrix * slot2.renderer.localToWorldMatrix;
			}
			applied = uint.MaxValue;
		}

		public void Bind(CrewSuitColor suit)
		{
			if (owner != suit)
			{
				if (owner != null)
				{
					owner.AppearanceChanged -= Refresh;
				}
				owner = suit;
				if (owner != null)
				{
					owner.AppearanceChanged += Refresh;
				}
			}
			Refresh();
		}

		private void Refresh()
		{
			if (owner != null)
			{
				Apply(owner.CurrentAppearance.Skins.Get(target));
			}
		}

		public void Apply(uint style)
		{
			if (!SkinCatalog.IsValidStyle(style))
			{
				style = 0u;
			}
			if (applied == style || !configured)
			{
				return;
			}
			foreach (Slot slot in slots)
			{
				if (!(slot.renderer == null))
				{
					Material[] sharedMaterials = slot.renderer.sharedMaterials;
					if (slot.index < sharedMaterials.Length)
					{
						sharedMaterials[slot.index] = ((style == 0) ? slot.original : SkinPresentation.Finish(slot.original));
						slot.renderer.sharedMaterials = sharedMaterials;
						block.Clear();
						slot.renderer.GetPropertyBlock(block, slot.index);
						block.SetVector(SkinPresentation.ToolId, SkinCatalog.Parameters(style));
						block.SetFloat("_SkinSurfaceMode", (target == SkinTarget.Bucket) ? 1 : ((target == SkinTarget.Vacuum) ? 2 : 0));
						block.SetMatrix("_SkinObjectToPattern", slot.coordinates);
						slot.renderer.SetPropertyBlock(block, slot.index);
					}
				}
			}
			applied = style;
		}

		private void OnEnable()
		{
			Refresh();
		}

		private void OnDestroy()
		{
			if (owner != null)
			{
				owner.AppearanceChanged -= Refresh;
			}
		}
	}
}
