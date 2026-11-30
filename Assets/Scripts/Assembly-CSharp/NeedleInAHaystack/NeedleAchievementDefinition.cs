namespace NeedleInAHaystack
{
	public readonly struct NeedleAchievementDefinition
	{
		public NeedleAchievement Id { get; }

		public string ApiName { get; }

		public string Title { get; }

		public string Description { get; }

		public bool Hidden { get; }

		public NeedleAchievementDefinition(NeedleAchievement id, string apiName, string title, string description, bool hidden = false)
		{
			Id = id;
			ApiName = apiName;
			Title = title;
			Description = description;
			Hidden = hidden;
		}
	}
}
