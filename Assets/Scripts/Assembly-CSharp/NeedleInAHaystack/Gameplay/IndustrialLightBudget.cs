using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class IndustrialLightBudget
	{
		private static readonly List<IndustrialLightLamp> Lamps = new List<IndustrialLightLamp>();

		private static readonly List<float> Distances = new List<float>();

		private static readonly List<int> Chosen = new List<int>();

		private static int tickedFrame = -1;

		private static float nextRankAt;

		internal static int Count => Lamps.Count;

		internal static int EnabledLights
		{
			get
			{
				int num = 0;
				foreach (IndustrialLightLamp lamp in Lamps)
				{
					if (lamp != null && lamp.Lamp != null && lamp.Lamp.enabled)
					{
						num++;
					}
				}
				return num;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Lamps.Clear();
			Distances.Clear();
			Chosen.Clear();
			tickedFrame = -1;
			nextRankAt = 0f;
		}

		internal static void Register(IndustrialLightLamp lamp)
		{
			if (!(lamp == null) && !Lamps.Contains(lamp))
			{
				Lamps.Add(lamp);
				nextRankAt = 0f;
			}
		}

		internal static void Unregister(IndustrialLightLamp lamp)
		{
			Lamps.Remove(lamp);
		}

		internal static void Tick()
		{
			if (!Application.isPlaying || tickedFrame == Time.frameCount)
			{
				return;
			}
			tickedFrame = Time.frameCount;
			for (int num = Lamps.Count - 1; num >= 0; num--)
			{
				if (Lamps[num] == null)
				{
					Lamps.RemoveAt(num);
				}
			}
			float currentNightAmount = ProceduralCampaignLevel.CurrentNightAmount;
			if (Time.unscaledTime >= nextRankAt)
			{
				nextRankAt = Time.unscaledTime + 0.25f;
				Rank(currentNightAmount);
			}
			Apply(IndustrialLightPolicy.LightScale(currentNightAmount), Time.unscaledDeltaTime);
		}

		private static void Rank(float night)
		{
			Camera main = Camera.main;
			Vector3 vector = ((main != null) ? main.transform.position : Vector3.zero);
			Distances.Clear();
			foreach (IndustrialLightLamp lamp in Lamps)
			{
				Distances.Add((!lamp.Powered) ? float.PositiveInfinity : ((main != null) ? (lamp.LightPosition - vector).sqrMagnitude : 0f));
			}
			IndustrialLightPolicy.ChooseLit(Distances, night, Chosen);
			for (int i = 0; i < Lamps.Count; i++)
			{
				Lamps[i].WantsLight = Chosen.Contains(i);
			}
		}

		private static void Apply(float strength, float deltaTime)
		{
			float num = deltaTime / 0.25f;
			int num2 = 0;
			foreach (IndustrialLightLamp lamp3 in Lamps)
			{
				Light lamp = lamp3.Lamp;
				if (lamp == null)
				{
					continue;
				}
				if (!lamp3.WantsLight || !lamp3.Powered || !(strength > 0f))
				{
					lamp3.LightLevel = Mathf.Max(0f, lamp3.LightLevel - num);
					if (lamp3.LightLevel <= 0f && lamp.enabled)
					{
						lamp.enabled = false;
					}
				}
				if (lamp.enabled)
				{
					num2++;
				}
			}
			foreach (IndustrialLightLamp lamp4 in Lamps)
			{
				Light lamp2 = lamp4.Lamp;
				if (lamp2 == null)
				{
					continue;
				}
				if (lamp4.WantsLight && lamp4.Powered && strength > 0f)
				{
					if (!lamp2.enabled)
					{
						if (num2 >= 8)
						{
							continue;
						}
						lamp2.enabled = true;
						num2++;
					}
					lamp4.LightLevel = Mathf.Min(1f, lamp4.LightLevel + num);
				}
				if (lamp2.enabled)
				{
					lamp4.ApplyLight(strength * lamp4.LightLevel);
				}
			}
		}
	}
}
