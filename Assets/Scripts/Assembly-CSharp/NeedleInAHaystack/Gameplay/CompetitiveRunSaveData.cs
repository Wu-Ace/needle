using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public sealed class CompetitiveRunSaveData
	{
		public int version = 1;

		public int playerSlots = 2;

		public bool radialLayout;

		public int radialMask;

		public Vector3 radialCenter;

		public float radialRadius;

		public float radialStartAngle;

		public bool started;

		public int winnerSlot = -1;

		public double elapsedSeconds;

		public string recapPayload = string.Empty;

		public List<CompetitiveRacerSaveData> racers = new List<CompetitiveRacerSaveData>();

		public CompetitiveRunSaveData CloneManaged()
		{
			CompetitiveRunSaveData competitiveRunSaveData = (CompetitiveRunSaveData)MemberwiseClone();
			competitiveRunSaveData.racers = new List<CompetitiveRacerSaveData>(racers?.Count ?? 0);
			if (racers != null)
			{
				foreach (CompetitiveRacerSaveData racer in racers)
				{
					competitiveRunSaveData.racers.Add(racer?.CloneManaged());
				}
			}
			return competitiveRunSaveData;
		}

		public bool IsValid(out string failure)
		{
			failure = null;
			if (version != 1 || playerSlots < 1 || playerSlots > 6 || !double.IsFinite(elapsedSeconds) || elapsedSeconds < 0.0 || winnerSlot < -1 || winnerSlot >= playerSlots || racers == null || racers.Count > playerSlots || (recapPayload?.Length ?? 0) > 16384)
			{
				failure = "Invalid competitive save state.";
				return false;
			}
			if (radialLayout && (radialMask < 0 || radialMask >= 64 || !float.IsFinite(radialRadius) || radialRadius < 0f || !float.IsFinite(radialStartAngle) || !float.IsFinite(radialCenter.x) || !float.IsFinite(radialCenter.y) || !float.IsFinite(radialCenter.z)))
			{
				failure = "Invalid competitive layout.";
				return false;
			}
			HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
			HashSet<int> hashSet2 = new HashSet<int>();
			foreach (CompetitiveRacerSaveData racer in racers)
			{
				if (racer == null || racer.slot < 0 || racer.slot >= playerSlots || !hashSet2.Add(racer.slot) || string.IsNullOrWhiteSpace(racer.playerId) || !hashSet.Add(racer.playerId) || racer.itemsTaken < 0 || racer.knockdowns < 0 || racer.earnedMoney < 0)
				{
					failure = "Invalid competitive racer state.";
					return false;
				}
			}
			if (winnerSlot >= 0 && (!started || !hashSet2.Contains(winnerSlot)))
			{
				failure = "Invalid competitive winner state.";
				return false;
			}
			return true;
		}
	}
}
