using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class SearchPileModes
	{
		public const int YellowDuckCount = 100000;

		public const int DuckLevelPieceCount = 100001;

		public const int NeedleLevelPieceCount = 1000001;

		public const int SaltLevelPieceCount = 2000001;

		public const int ModeCount = 4;

		public static bool IsDuckLevel => HaystackDirector.ActiveLocalDirector?.IsDuckLevel ?? false;

		public static SearchPileMode ActiveMode => HaystackDirector.ActiveLocalDirector?.PileMode ?? SearchPileMode.NeedleInHay;

		public static bool IsMeshLevel => UsesMeshPile(ActiveMode);

		public static NeedleDifficultyProfile BaseProfile(SearchPileMode mode, NeedleRunDifficulty difficulty)
		{
			if (!UsesMeshPile(mode))
			{
				return NeedleRunDifficultyCatalog.Get(difficulty);
			}
			return new NeedleDifficultyProfile(difficulty, (mode == SearchPileMode.SugarInSalt) ? 10f : 12f, (mode == SearchPileMode.SugarInSalt) ? 7f : 9f, PieceCount(mode), 1f);
		}

		public static byte ResolvePlayerScaleVersion(SearchPileMode mode, NeedleRunDifficulty difficulty, int players, NeedleRunSaveData saved)
		{
			NeedleDifficultyProfile profile = BaseProfile(mode, difficulty);
			if (!UsesMeshPile(mode))
			{
				return NeedleHaystackPlayerScale.ResolveSavedScaleVersion(profile, players, saved);
			}
			if (saved != null && saved.initialized && saved.totalHayPieces == profile.HayPieces && Mathf.Approximately(saved.radius, profile.Radius) && Mathf.Approximately(saved.height, profile.Height))
			{
				return 1;
			}
			return 2;
		}

		public static NeedleDifficultyProfile ScaledProfile(SearchPileMode mode, NeedleRunDifficulty difficulty, int players, byte version)
		{
			if (mode == SearchPileMode.NeedleInHay && version == 11)
            {
                var original = ScaledProfile(mode, difficulty, players, 3);
                var economy = ScaledProfile(mode, difficulty, players, 10);
                return new NeedleDifficultyProfile(difficulty, original.Radius, original.Height, economy.HayPieces, original.StrandScale);
            }
            if (mode == SearchPileMode.NeedleInHay && version == 10)
			{
				var previous = ScaledProfile(mode, difficulty, players, 9);
				const float widthScale = 1.1f;
				return new NeedleDifficultyProfile(difficulty, previous.Radius * widthScale,
					previous.Height * (3f / (widthScale * widthScale)), previous.HayPieces * 3, previous.StrandScale);
			}
			if (mode == SearchPileMode.NeedleInHay && version == 9)
			{
				var previous = ScaledProfile(mode, difficulty, players, 3);
				const float dimensionScale = 1.259921f;
				return new NeedleDifficultyProfile(difficulty, previous.Radius * dimensionScale,
					previous.Height * dimensionScale, Mathf.Min(50000000, previous.HayPieces * 2), previous.StrandScale);
			}
			if (!UsesMeshPile(mode) && NeedleHaystackPlayerScale.Normalize(players) == 8 && NeedleHaystackPlayerScale.UsesNewRunCurve(version) && !NeedleHaystackPlayerScale.IsMultiHaystackVersion(version))
			{
				return NeedleHaystackPlayerScale.ScaleTitan(BaseProfile(mode, difficulty));
			}
			return NeedleHaystackPlayerScale.CapPreTitan(ScaledPreTitanProfile(mode, difficulty, NeedleHaystackPlayerScale.IsMultiHaystackVersion(version) ? Mathf.Min(players, 7) : players, version));
		}

		private static NeedleDifficultyProfile ScaledPreTitanProfile(SearchPileMode mode, NeedleRunDifficulty difficulty, int players, byte version)
		{
			NeedleDifficultyProfile needleDifficultyProfile = BaseProfile(mode, difficulty);
			if (UsesMeshPile(mode) && version < 2)
			{
				return needleDifficultyProfile;
			}
			if (!UsesMeshPile(mode) && version == 4)
			{
				return NeedleHaystackPlayerScale.ScaleImpossibleRun();
			}
			if (!UsesMeshPile(mode) && version == 8 && NeedleHaystackPlayerScale.Normalize(players) == 7)
			{
				return NeedleHaystackPlayerScale.ScaleTallColossal(needleDifficultyProfile);
			}
			if (!UsesMeshPile(mode) && NeedleHaystackPlayerScale.UsesNewRunCurve(version))
			{
				return NeedleHaystackPlayerScale.ScaleNewRun(needleDifficultyProfile, players);
			}
			if (!UsesMeshPile(mode) && version == 2)
			{
				return NeedleHaystackPlayerScale.ScaleProgression(needleDifficultyProfile, players);
			}
			if (version != 0)
			{
				return NeedleHaystackPlayerScale.Scale(needleDifficultyProfile, players);
			}
			return NeedleHaystackPlayerScale.ScaleLegacy(needleDifficultyProfile, players);
		}

		public static bool IsEnabled(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => true, 
				SearchPileMode.NeedleInHay => true, 
				_ => mode == SearchPileMode.HayInNeedles, 
			};
		}

		public static bool CanAccessLevel(SearchPileMode mode, bool needleVictoryUnlocked, bool isAdmin)
		{
			if (IsEnabled(mode))
			{
				return (mode == SearchPileMode.NeedleInHay) | needleVictoryUnlocked | isAdmin;
			}
			return false;
		}

		public static SearchPileMode Normalize(int value)
		{
			if (value < 0 || value >= 4)
			{
				return SearchPileMode.NeedleInHay;
			}
			return (SearchPileMode)value;
		}

		public static bool UsesMeshPile(SearchPileMode mode)
		{
			return Normalize((int)mode) != SearchPileMode.NeedleInHay;
		}

		public static SearchPileMode Cycle(SearchPileMode mode, int direction)
		{
			int num = (int)Normalize((int)mode);
			for (int i = 0; i < 4; i++)
			{
				num = (num + ((direction >= 0) ? 1 : 3)) % 4;
				if (IsEnabled((SearchPileMode)num))
				{
					return (SearchPileMode)num;
				}
			}
			return SearchPileMode.NeedleInHay;
		}

		public static int PieceCount(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => 100001, 
				SearchPileMode.HayInNeedles => 1000001, 
				SearchPileMode.SugarInSalt => 2000001, 
				_ => 0, 
			};
		}

		public static string Title(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => "GOOSE IN THE DUCKS", 
				SearchPileMode.HayInNeedles => "HAY IN THE NEEDLES", 
				SearchPileMode.SugarInSalt => "SUGAR IN THE SALT", 
				_ => "NEEDLE IN A HAYSTACK", 
			};
		}

		public static string Objective(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => "goose", 
				SearchPileMode.HayInNeedles => "hay piece", 
				SearchPileMode.SugarInSalt => "sugar cube", 
				_ => "needle", 
			};
		}

		public static string ObjectiveDisplayName(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => "White Goose", 
				SearchPileMode.HayInNeedles => "Hay Piece", 
				SearchPileMode.SugarInSalt => "Sugar Cube", 
				_ => "Needle", 
			};
		}

		public static string PieceDisplayName(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => "Rubber Duck", 
				SearchPileMode.HayInNeedles => "Needle", 
				SearchPileMode.SugarInSalt => "Salt Crystal", 
				_ => "Hay Piece", 
			};
		}

		public static string Pieces(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => "ducks", 
				SearchPileMode.HayInNeedles => "needles", 
				SearchPileMode.SugarInSalt => "salt crystals", 
				_ => "hay", 
			};
		}

		public static string SearchPhrase(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => "a goose in a pile of ducks", 
				SearchPileMode.HayInNeedles => "a piece of hay in a pile of needles", 
				SearchPileMode.SugarInSalt => "a sugar cube in a pile of salt", 
				_ => "a needle in a haystack", 
			};
		}

		public static string Description(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => "100,000 yellow ducks. One white goose. Find the impostor.", 
				SearchPileMode.HayInNeedles => "1,000,000 needles. One piece of hay. Mind the sharp bits.", 
				SearchPileMode.SugarInSalt => "2,000,000 salt crystals. One sugar cube. Find the sweet one.", 
				_ => "Dig out the needle with your crew.", 
			};
		}

		public static float PieceLength(SearchPileMode mode, bool goal, float variation)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => Mathf.Lerp(0.55f, 0.72f, variation), 
				SearchPileMode.HayInNeedles => goal ? 0.65f : Mathf.Lerp(0.5f, 0.74f, variation), 
				SearchPileMode.SugarInSalt => goal ? 0.3f : Mathf.Lerp(0.15f, 0.22f, variation), 
				_ => 0.6f, 
			};
		}

		public static string GoalIconResource(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => "DuckPile/GooseIcon", 
				SearchPileMode.HayInNeedles => "SearchModes/HayIcon", 
				SearchPileMode.SugarInSalt => "SearchModes/SugarIcon", 
				_ => string.Empty, 
			};
		}
	}
}
