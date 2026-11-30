using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public static class PaintingSaveRepair
	{
		public static void Normalize(NeedleRunSaveData run)
		{
			if (run == null)
			{
				return;
			}
			if (run.paintings == null)
			{
				run.paintings = new List<NeedlePaintingSaveData>();
			}
			HashSet<ulong> hashSet = new HashSet<ulong>();
			for (int i = 0; i < run.paintings.Count; i++)
			{
				NeedlePaintingSaveData needlePaintingSaveData = run.paintings[i];
				if (needlePaintingSaveData == null || needlePaintingSaveData.canvasId == 0L || !hashSet.Add(needlePaintingSaveData.canvasId))
				{
					run.paintings.RemoveAt(i--);
				}
			}
		}
	}
}
