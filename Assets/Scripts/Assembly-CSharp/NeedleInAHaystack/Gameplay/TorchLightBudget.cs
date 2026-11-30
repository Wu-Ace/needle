using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class TorchLightBudget
	{
		private static readonly List<TorchFlame> Torches = new List<TorchFlame>();

		private static readonly List<float> Distances = new List<float>();

		private static readonly List<int> Chosen = new List<int>();

		private static int tickedFrame = -1;

		private static float nextRankAt;

		private static TorchFlame crackling;

		internal static int Count => Torches.Count;

		internal static int EnabledLights
		{
			get
			{
				int num = 0;
				foreach (TorchFlame torch in Torches)
				{
					if (torch != null && torch.FireLight != null && torch.FireLight.enabled)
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
			Torches.Clear();
			Distances.Clear();
			Chosen.Clear();
			tickedFrame = -1;
			nextRankAt = 0f;
			crackling = null;
		}

		internal static void Register(TorchFlame torch)
		{
			if (!(torch == null) && !Torches.Contains(torch))
			{
				Torches.Add(torch);
				nextRankAt = 0f;
			}
		}

		internal static void Unregister(TorchFlame torch)
		{
			Torches.Remove(torch);
			if (crackling == torch)
			{
				StopCrackle();
			}
		}

		internal static void Tick()
		{
			if (!Application.isPlaying || tickedFrame == Time.frameCount)
			{
				return;
			}
			tickedFrame = Time.frameCount;
			for (int num = Torches.Count - 1; num >= 0; num--)
			{
				if (Torches[num] == null)
				{
					Torches.RemoveAt(num);
				}
			}
			float currentNightAmount = ProceduralCampaignLevel.CurrentNightAmount;
			if (Time.unscaledTime >= nextRankAt)
			{
				nextRankAt = Time.unscaledTime + 0.25f;
				Rank(currentNightAmount);
			}
			Apply(TorchPolicy.LightScale(currentNightAmount), Time.unscaledDeltaTime, Time.time);
			if (crackling != null)
			{
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.CampfireAmbience, crackling.SoundAnchor, playing: true, 0.35f);
			}
		}

		private static void Rank(float night)
		{
			Camera main = Camera.main;
			Vector3 vector = ((main != null) ? main.transform.position : Vector3.zero);
			Distances.Clear();
			foreach (TorchFlame torch in Torches)
			{
				Distances.Add((main != null) ? (torch.FlamePosition - vector).sqrMagnitude : 0f);
			}
			TorchPolicy.ChooseFlames(Distances, Chosen);
			for (int i = 0; i < Torches.Count; i++)
			{
				Torches[i].SetFlames(Chosen.Contains(i));
			}
			TorchPolicy.ChooseLit(Distances, night, Chosen);
			for (int j = 0; j < Torches.Count; j++)
			{
				Torches[j].WantsLight = Chosen.Contains(j);
			}
			TorchPolicy.ChooseNearest(Distances, 1, 10f, Chosen);
			TorchFlame torchFlame = ((main != null && Chosen.Count > 0) ? Torches[Chosen[0]] : null);
			if (!(torchFlame == crackling))
			{
				StopCrackle();
				crackling = torchFlame;
			}
		}

		private static void Apply(float strength, float deltaTime, float time)
		{
			float num = deltaTime / 0.4f;
			int num2 = 0;
			foreach (TorchFlame torch in Torches)
			{
				Light fireLight = torch.FireLight;
				if (fireLight == null)
				{
					continue;
				}
				if (!torch.WantsLight || !(strength > 0f))
				{
					torch.LightLevel = Mathf.Max(0f, torch.LightLevel - num);
					if (torch.LightLevel <= 0f && fireLight.enabled)
					{
						fireLight.enabled = false;
					}
				}
				if (fireLight.enabled)
				{
					num2++;
				}
			}
			foreach (TorchFlame torch2 in Torches)
			{
				Light fireLight2 = torch2.FireLight;
				if (fireLight2 == null)
				{
					continue;
				}
				if (torch2.WantsLight && strength > 0f)
				{
					if (!fireLight2.enabled)
					{
						if (num2 >= 8)
						{
							continue;
						}
						fireLight2.enabled = true;
						num2++;
					}
					torch2.LightLevel = Mathf.Min(1f, torch2.LightLevel + num);
				}
				if (fireLight2.enabled)
				{
					torch2.ApplyLight(strength * torch2.LightLevel, time);
				}
			}
		}

		private static void StopCrackle()
		{
			if (crackling != null)
			{
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.CampfireAmbience, crackling.SoundAnchor, playing: false, 0f);
			}
			crackling = null;
		}
	}
}
