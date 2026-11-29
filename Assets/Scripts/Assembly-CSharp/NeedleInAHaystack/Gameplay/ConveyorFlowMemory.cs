namespace NeedleInAHaystack.Gameplay
{
	internal sealed class ConveyorFlowMemory
	{
		public HayInventoryWorldItem SplitterOwner;

		public int SplitterSide;

		public HayInventoryWorldItem JoinerOwner;

		public int JoinerSide;

		public HayInventoryWorldItem FilterOwner;

		public bool FilterDiverted;

		public HayInventoryWorldItem MergeOwner;

		public bool MergingFromStem;

		public void Clear()
		{
			SplitterOwner = (JoinerOwner = (FilterOwner = (MergeOwner = null)));
			SplitterSide = (JoinerSide = 0);
			FilterDiverted = (MergingFromStem = false);
		}
	}
}
