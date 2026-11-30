namespace NeedleInAHaystack
{
	public interface IIndoorStageObjective
	{
		int StageIndex { get; }

		IndoorStageObjectiveKind ObjectiveKind { get; }

		bool IsActiveForRecipe { get; }

		bool IsSatisfied { get; }

		void ApplyRecipe(IndoorStageRecipe recipe);

		void ResetObjectiveServer();
	}
}
