using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class UnlabeledPillsFindItem : ChargedBuriedFindItem
	{
		public const int PillCount = 6;

		public int PillsLeft => Mathf.Clamp(6 - base.VariantStage, 0, 6);

		internal bool TryTakePillServer()
		{
			if (!base.IsServer || PillsLeft <= 0)
			{
				return false;
			}
			SetVariantStageServer(base.VariantStage + 1);
			FlushPersistenceServer();
			return true;
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "UnlabeledPillsFindItem";
		}
	}
}
