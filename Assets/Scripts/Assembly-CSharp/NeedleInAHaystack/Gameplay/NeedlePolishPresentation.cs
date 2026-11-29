using System.Collections;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class NeedlePolishPresentation : MonoBehaviour
	{
		private const float RevealDuckSeconds = 0.68f;

		private const float SoldClinkDelaySeconds = 0.12f;

		private static NeedlePolishPresentation instance;

		private Coroutine revealRoutine;

		private Coroutine soldRoutine;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		public static void PlayDiscovery(Vector3 worldPosition, Vector3 outwardNormal)
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (((object)activeLocalDirector == null || !activeLocalDirector.IsImpossible) && Application.isPlaying)
			{
				NeedlePolishPresentation needlePolishPresentation = Ensure();
				if (needlePolishPresentation.revealRoutine != null)
				{
					needlePolishPresentation.StopCoroutine(needlePolishPresentation.revealRoutine);
				}
				needlePolishPresentation.revealRoutine = needlePolishPresentation.StartCoroutine(needlePolishPresentation.DiscoverySequence(worldPosition, outwardNormal));
			}
		}

		public static void BeginNeedleSold(Vector3 worldPosition)
		{
			if (Application.isPlaying)
			{
				NeedlePolishPresentation needlePolishPresentation = Ensure();
				if (needlePolishPresentation.revealRoutine != null)
				{
					needlePolishPresentation.StopCoroutine(needlePolishPresentation.revealRoutine);
					needlePolishPresentation.revealRoutine = null;
				}
				if (needlePolishPresentation.soldRoutine != null)
				{
					needlePolishPresentation.StopCoroutine(needlePolishPresentation.soldRoutine);
				}
				needlePolishPresentation.soldRoutine = needlePolishPresentation.StartCoroutine(needlePolishPresentation.SoldSequence(worldPosition));
			}
		}

		public static void EndNeedleSold()
		{
			if (!(instance == null))
			{
				if (instance.soldRoutine != null)
				{
					instance.StopCoroutine(instance.soldRoutine);
					instance.soldRoutine = null;
				}
				RestoreEnvironmentSnapshot(0.42f);
			}
		}

		private static NeedlePolishPresentation Ensure()
		{
			if (instance != null)
			{
				return instance;
			}
			GameObject obj = new GameObject("Needle Polish Presentation");
			Object.DontDestroyOnLoad(obj);
			instance = obj.AddComponent<NeedlePolishPresentation>();
			return instance;
		}

		private IEnumerator DiscoverySequence(Vector3 position, Vector3 outwardNormal)
		{
			GameplayEventSfx.TransitionSnapshot(AudioPresentationSnapshot.NeedleReveal, 0.08f);
			GameplayEventSfx.PlayWorld(GameplaySfxEvent.NeedleReveal, position);
			GameplayVfxRouter.Play(GameplayVfxEvent.NeedleRevealBurst, position, outwardNormal, 0.42f);
			NeedleSpecularFlashPool.Play(position, outwardNormal);
			yield return new WaitForSecondsRealtime(0.68f);
			revealRoutine = null;
			RestoreEnvironmentSnapshot(0.28f);
		}

		private IEnumerator SoldSequence(Vector3 position)
		{
			GameplayEventSfx.PlayWorld(GameplaySfxEvent.CashPaidOut, position);
			yield return new WaitForSecondsRealtime(0.12f);
			GameplayEventSfx.InterruptWorld(GameplaySfxEvent.CashPaidOut);
			GameplayEventSfx.PlayWorld(GameplaySfxEvent.NeedleLoss, position);
			GameplayEventSfx.TransitionSnapshot(AudioPresentationSnapshot.LossCinematic, 0.08f);
			soldRoutine = null;
		}

		private static void RestoreEnvironmentSnapshot(float transitionSeconds)
		{
			Camera main = Camera.main;
			Vector3 worldPoint = ((main != null) ? main.transform.position : Vector3.zero);
			bool num = TornadoAgent.ActiveTornado != null || (WeatherHazardDirector.Active != null && WeatherHazardDirector.Active.CombinedStormActive);
			CampaignVanHub active = CampaignVanHub.Active;
			bool flag = active != null && WorldAtmospherePolish.IsInsideVan(active.transform, worldPoint);
			GameplayEventSfx.TransitionSnapshot(num ? AudioPresentationSnapshot.Storm : (flag ? AudioPresentationSnapshot.VanInterior : AudioPresentationSnapshot.Exterior), transitionSeconds);
		}
	}
}
