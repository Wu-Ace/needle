using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public static class MinimalUiIcons
	{
		private static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

		private static Material inkMaterial;

		private static readonly string[] RoyaleSheets = new string[6] { "RoyaleSupplyDrop", "RoyalePlayers", "RoyaleLeaderboard", "RoyaleKnockout", "RoyaleRespawn", "RoyaleWinner" };

		public static Material Material
		{
			get
			{
				if (global::RecoveryArt.Ready) return null;
				if (!(inkMaterial != null))
				{
					return inkMaterial = global::RecoveryArt.LoadMaterial("UI/MinimalIcons/HandPaintedIcon");
				}
				return inkMaterial;
			}
		}

		public static Sprite Get(string name)
		{
            if (name == "MoneySign") return null;
			if (icons.Count == 0)
			{
				Sprite[] array = Resources.LoadAll<Sprite>("UI/MinimalIcons/HandPaintedIcons");
				foreach (Sprite sprite in array)
				{
					icons[sprite.name] = sprite;
				}
				array = Resources.LoadAll<Sprite>("UI/MinimalIcons/ToolIcons");
				foreach (Sprite sprite2 in array)
				{
					icons[sprite2.name] = sprite2;
				}
				array = Resources.LoadAll<Sprite>("UI/MinimalIcons/KickPlayer");
				foreach (Sprite sprite3 in array)
				{
					icons[sprite3.name] = sprite3;
				}
				array = Resources.LoadAll<Sprite>("UI/MinimalIcons/MoneySign");
				foreach (Sprite sprite4 in array)
				{
					icons[sprite4.name] = sprite4;
				}
				string[] royaleSheets = RoyaleSheets;
				foreach (string text in royaleSheets)
				{
					array = Resources.LoadAll<Sprite>("UI/MinimalIcons/" + text);
					foreach (Sprite sprite5 in array)
					{
						icons[sprite5.name] = sprite5;
					}
				}
			}
			if (!icons.TryGetValue(name, out var value))
			{
				return null;
			}
			return global::RecoveryArt.ResolveSprite(value);
		}

		public static bool IsInk(Sprite sprite)
		{
			if (sprite == null || sprite.texture == null)
			{
				return false;
			}
			string name = sprite.texture.name;
			if (!(name == "HandPaintedIcons"))
			{
				return Array.IndexOf(RoyaleSheets, name) >= 0;
			}
			return true;
		}

		public static void Set(Image image, string name)
		{
			image.sprite = Get(name);
			image.material = Material;
			image.preserveAspect = true;
			image.raycastTarget = false;
		}
	}
}
