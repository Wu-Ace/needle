namespace NeedleInAHaystack
{
	public static class DemoNewGamePolicy
	{
		public static bool Allows(bool demo, bool freePlay, bool impossible, bool competitive)
		{
			if (demo)
			{
				return !(freePlay | impossible | competitive);
			}
			return true;
		}

		public static bool AllowsFreePlayContinuation(bool demo, bool alreadyFreePlay)
		{
			return !demo | alreadyFreePlay;
		}
	}
}
