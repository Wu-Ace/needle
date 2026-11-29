using System;
using NeedleInAHaystack.Gameplay;

namespace NeedleInAHaystack
{
	internal static class HayBoardWording
	{
		internal static readonly string[] Lines = new string[68]
		{
			"Needle collection", "Hay collection", "Bring your needles here.", "Bring your special hay here.", "Place needle", "Place the hay", "Common needle", "Common special hay", "Rare needle", "Rare special hay",
			"Legendary needle", "Legendary special hay", "Exclusive needle", "Exclusive special hay", "Needle perks", "Hay perks", "Deposit needles to unlock permanent crew perks. Every needle grants one perk point.", "Put special hay on the hay board to unlock permanent crew perks. Every piece grants one perk point.", "Needle magnet", "Hay magnet",
			"Chance of an extra needle in each new haystack: +{0}% / +{1}%", "Chance of an extra piece of special hay in each new needle stack: +{0}% / +{1}%", "Chance of a needle kind not on the board: +{0}% / +{1}%", "Chance of a hay kind not on the board: +{0}% / +{1}%", "A needle perk at full rank can open its second tier. Mastery perks need several perks at full rank.", "A hay perk at full rank can open its second tier. Mastery perks need several perks at full rank.", "You have perk points to spend. Open the needle board without a needle in hand to choose perks.", "You have perk points to spend. Open the hay board without special hay in hand to choose perks.", "Pin every needle you find on the needle board to complete the collection.", "Put every kind of special hay you find on the hay board to complete the collection.",
			"Put {0} needles in the collection cabinet", "Put {0} pieces of special hay on the hay board", "Catch a needle or nail with a conveyor detector", "Catch special hay or a nail with a conveyor detector", "Find needles and bring them to the collection board.", "Find the special hay and bring it to the hay board.", "Build, upgrade and collect needles without quotas.", "Build, upgrade and collect special hay without quotas.", "A sorter pulls needles and rare hay out of mixed loads.", "A sorter pulls special hay and rare needles out of mixed loads.",
			"A conveyor detector stops needles and nails on a belt.", "A conveyor detector stops special hay and nails on a belt.", "The metal detector finds needles and rare hay, even inside bundles. Needles give a gold light and a louder alarm.", "The metal detector finds special hay and rare needles, even inside bundles. Special hay gives a gold light and a louder alarm.", "Separates needles and rare hay from mixed bundles. Ordinary hay uses the other output.", "Separates special hay and rare needles from mixed bundles. Ordinary needles use the other output.", "Detects needles and rare hay, even inside bundles. Needles trigger a gold light and a louder alarm.", "Detects special hay and rare needles, even inside bundles. Special hay triggers a gold light and a louder alarm.", "Stops needles and nails passing along a conveyor.", "Stops special hay and nails passing along a conveyor.",
			"Stops needles and nails, even inside bundles. Needles trigger a gold light and a louder alarm.", "Stops special hay and nails, even inside bundles. Special hay triggers a gold light and a louder alarm.", "Removes all loose hay, including hay on conveyors. Rare hay and needles are kept.", "Removes all loose needles, including needles on conveyors. Rare needles and special hay are kept.", "A tamed dog brings loose finds, needles and rare hay to the nearest Loot Locker with room.", "A tamed dog brings loose finds, special hay and rare needles to the nearest Loot Locker with room.", "You sold the needle. It has respawned.", "You sold the special hay. It has respawned.", "A needle was sold. It has respawned.", "Special hay was sold. It has respawned.",
			"{0} sold the needle. It has respawned.", "{0} sold the special hay. It has respawned.", "The generator destroyed a needle and broke! The needle has respawned.", "The generator burned special hay and broke! The special hay has respawned.", "The needle was lost. It is back in the middle of the haystack.", "Special hay was lost. It is back in the middle of the needle stack.", "The needle was lost. It is hidden in the haystack again.", "Special hay was lost. It is hidden in the needle stack again."
		};

		internal static readonly string[] Pieces = Build();

		private static string[] Build()
		{
			string[] array = new string[94 + Lines.Length];
			for (int i = 0; i < 47; i++)
			{
				array[i * 2] = NeedleTypeCatalog.Names[i];
				array[i * 2 + 1] = HayKindCatalog.Names[i];
			}
			Array.Copy(Lines, 0, array, 94, Lines.Length);
			return array;
		}
	}
}
