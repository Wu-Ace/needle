namespace NeedleInAHaystack.Gameplay
{
	internal readonly struct DogFetchTarget
	{
		public readonly DogFetchKind Kind;

		public readonly HandheldItem Item;

		public readonly uint Identity;

		public bool IsValid
		{
			get
			{
				if (Kind != DogFetchKind.None && Item != null)
				{
					return Item.IsSpawned;
				}
				return false;
			}
		}

		public string Key => DogFetchPolicy.Key(Kind, Identity);

		public DogFetchTarget(DogFetchKind kind, HandheldItem item, uint identity)
		{
			Kind = kind;
			Item = item;
			Identity = identity;
		}
	}
}
