using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class BlueprintShelfPresentation : MonoBehaviour
	{
		private readonly HayTool[] tools = new HayTool[24];

		private readonly int[] states = new int[24];

		private readonly int[] counts = new int[24];

		private readonly int[] pending = new int[24];

		private readonly HayTool[] shownTools = new HayTool[24];

		private readonly int[] shownRolls = new int[24];

		private readonly Dictionary<HayTool, Sprite> icons = new Dictionary<HayTool, Sprite>();

		private Transform[] places;

		private HayInventoryWorldItem owner;

		private float nextRead;

		private void Awake()
		{
			Transform transform = base.transform.Find("Blueprint places");
			if (!(transform == null))
			{
				places = new Transform[transform.childCount];
				for (int i = 0; i < places.Length; i++)
				{
					places[i] = transform.GetChild(i);
				}
				for (int j = 0; j < shownTools.Length; j++)
				{
					shownTools[j] = HayTool.None;
				}
			}
		}

		private void Update()
		{
			if (places == null || Time.unscaledTime < nextRead)
			{
				return;
			}
			nextRead = Time.unscaledTime + 0.5f;
			if (owner == null)
			{
				owner = GetComponentInParent<HayInventoryWorldItem>();
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			bool flag = owner != null && owner.IsSpawned && owner.ToolActive && !owner.IsHeld && activeLocalDirector != null;
			if (flag)
			{
				activeLocalDirector.ReadBlueprintShelfSlots(owner.DropId, tools, states, counts, pending);
			}
			int num = Mathf.Min(places.Length, 24);
			for (int i = 0; i < num; i++)
			{
				int num2 = (flag ? counts[i] : 0);
				int num3 = ((num2 > 0) ? ((num2 < 5) ? 1 : ((num2 < 20) ? 2 : 3)) : 0);
				HayTool hayTool = ((num3 > 0) ? tools[i] : HayTool.None);
				if (hayTool == shownTools[i] && num3 == shownRolls[i])
				{
					continue;
				}
				shownTools[i] = hayTool;
				shownRolls[i] = num3;
				Transform transform = places[i];
				transform.gameObject.SetActive(num3 > 0);
				if (num3 <= 0)
				{
					continue;
				}
				int num4 = 0;
				foreach (Transform item in transform)
				{
					SpriteRenderer component;
					if (item.name == "Blueprint roll")
					{
						item.gameObject.SetActive(num4++ < num3);
					}
					else if (item.name == "Label icon" && item.TryGetComponent<SpriteRenderer>(out component))
					{
						component.sprite = Icon(hayTool);
						if (component.sprite != null)
						{
							Vector2 vector = component.sprite.bounds.size;
							float num5 = 0.18f / Mathf.Max(0.0001f, Mathf.Max(vector.x, vector.y));
							component.transform.localScale = new Vector3(num5, num5, 1f);
						}
					}
				}
			}
		}

		private Sprite Icon(HayTool tool)
		{
			if (!icons.TryGetValue(tool, out var value))
			{
				Dictionary<HayTool, Sprite> dictionary = icons;
				HayTool key = tool;
				Sprite obj = global::RecoveryArt.LoadSprite("NeedleInAHaystack/ToolIcons/" + tool) ?? CrewUpgradeMenu.ShopIcon(tool);
				value = obj;
				dictionary[key] = obj;
			}
			return value;
		}
	}
}
