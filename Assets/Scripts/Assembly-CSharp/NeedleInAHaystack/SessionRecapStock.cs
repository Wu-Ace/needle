using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class SessionRecapStock
	{
		private static readonly string[] Names = new string[9] { "Haystack", "Meadow", "Market", "Lake", "Gnome", "Pigs", "Campfire", "Conveyor", "Tornado" };

		private static readonly Dictionary<int, Texture2D> Loaded = new Dictionary<int, Texture2D>();

		private static readonly int[] Scenery = new int[8] { 0, 1, 2, 3, 4, 6, 7, 5 };

		internal static bool IsStockAsset(Texture2D texture)
		{
			if (texture != null)
			{
				return Loaded.ContainsValue(texture);
			}
			return false;
		}

		internal static Texture2D Select(SessionRecapMomentKind kind, ISet<int> used, out int photoId)
		{
			int[] array;
			switch (kind)
			{
			case SessionRecapMomentKind.PigFed:
			case SessionRecapMomentKind.PigKilled:
				array = new int[1] { 5 };
				break;
			case SessionRecapMomentKind.GnomeFound:
			case SessionRecapMomentKind.GnomeThrown:
				array = new int[1] { 4 };
				break;
			case SessionRecapMomentKind.Sales:
				array = new int[1] { 2 };
				break;
			case SessionRecapMomentKind.Conveyor:
				array = new int[1] { 7 };
				break;
			case SessionRecapMomentKind.Fire:
				array = new int[1] { 6 };
				break;
			case SessionRecapMomentKind.Hay:
			case SessionRecapMomentKind.RareFind:
			case SessionRecapMomentKind.NeedleFound:
				array = new int[1];
				break;
			case SessionRecapMomentKind.TornadoRide:
				array = new int[1] { 8 };
				break;
			case SessionRecapMomentKind.Plunger:
			case SessionRecapMomentKind.Package:
			case SessionRecapMomentKind.Throw:
			case SessionRecapMomentKind.BowlingKnockout:
				array = new int[2] { 2, 1 };
				break;
			case SessionRecapMomentKind.Revive:
				array = new int[2] { 6, 1 };
				break;
			default:
				array = Scenery;
				break;
			}
			int[] array2 = array;
			for (int i = 0; i < 2; i++)
			{
				array = array2;
				foreach (int num in array)
				{
					int num2 = -num - 1;
					if (i == 0 && used != null && used.Contains(num2))
					{
						continue;
					}
					if (!Loaded.TryGetValue(num, out var value) || value == null)
					{
						value = Resources.Load<Texture2D>("RecapStock/" + Names[num]);
						if (value != null)
						{
							Loaded[num] = value;
						}
					}
					if (!(value == null))
					{
						photoId = num2;
						return value;
					}
				}
			}
			if (array2 != Scenery)
			{
				return Select(SessionRecapMomentKind.Unknown, used, out photoId);
			}
			photoId = 0;
			return null;
		}
	}
}
