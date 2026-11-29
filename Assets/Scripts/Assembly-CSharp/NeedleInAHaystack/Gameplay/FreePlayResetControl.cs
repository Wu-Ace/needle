using System;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class FreePlayResetControl : MonoBehaviour
	{
		private Image fade;

		private int noticedVote;

		private GameObject fadeRoot;

		private static readonly RaycastHit[] Hits = new RaycastHit[48];

		public HaystackDirector Director { get; private set; }

		public string Action => "Reset haystack";

		public void Configure(HaystackDirector director)
		{
			Director = director;
		}

		private void Awake()
		{
			if (Application.isPlaying)
			{
				base.gameObject.SetActive(value: false);
			}
		}

		public static bool TryGetAimed(PhysicsPlayerController player, out FreePlayResetControl control)
		{
			control = null;
			if (player == null || !player.AcceptGameplayInput || player.ViewCamera == null)
			{
				return false;
			}
			Transform transform = player.ViewCamera.transform;
			if (TryGetAimed(new Ray(transform.position, transform.forward), player.transform, 3.5f, out control) && control.Director != null)
			{
				return control.Director.ShowsPileResetControl;
			}
			return false;
		}

		internal static bool TryGetAimed(Ray ray, Transform playerRoot, float distance, out FreePlayResetControl control)
		{
			control = null;
			int num = Physics.RaycastNonAlloc(ray, Hits, distance, -1, QueryTriggerInteraction.Ignore);
			if (num == Hits.Length)
			{
				return false;
			}
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = Hits[i];
				if (!(raycastHit.collider == null) && (!(playerRoot != null) || !raycastHit.collider.transform.IsChildOf(playerRoot)) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					control = raycastHit.collider.GetComponentInParent<FreePlayResetControl>();
				}
			}
			return control != null;
		}

		private void Update()
		{
			if (!(Director == null))
			{
				if (Director.PileResetVoteOpen && noticedVote != Director.PileResetVoteSequence)
				{
					noticedVote = Director.PileResetVoteSequence;
					UnityEngine.Object.FindFirstObjectByType<GameplayNotificationStack>()?.Show(GameLocalization.Text("Confirm the haystack reset at the button."), MinimalUiIcons.Get("CrewUpgrade"), "pile_reset_" + noticedVote);
				}
				float pileResetFade = Director.PileResetFade;
				if (pileResetFade > 0f && fade == null)
				{
					fadeRoot = new GameObject("Haystack reset fade", typeof(Canvas));
					Canvas component = fadeRoot.GetComponent<Canvas>();
					component.renderMode = RenderMode.ScreenSpaceOverlay;
					component.sortingOrder = 29950;
					GameObject gameObject = new GameObject("Black", typeof(RectTransform), typeof(Image));
					gameObject.transform.SetParent(fadeRoot.transform, worldPositionStays: false);
					RectTransform obj = (RectTransform)gameObject.transform;
					obj.anchorMin = Vector2.zero;
					obj.anchorMax = Vector2.one;
					Vector2 offsetMin = (obj.offsetMax = Vector2.zero);
					obj.offsetMin = offsetMin;
					fade = gameObject.GetComponent<Image>();
					fade.raycastTarget = false;
				}
				if (fade != null)
				{
					fade.color = new Color(0f, 0f, 0f, pileResetFade);
					fadeRoot.SetActive(pileResetFade > 0f);
				}
			}
		}

		public void PlayRefillDust()
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("VFX/Gameplay/PlacementDust");
			if (gameObject == null || Director == null)
			{
				return;
			}
			int pileCount = Director.PileCount;
			int num = ((pileCount > 1) ? 6 : 12);
			for (int i = 0; i < pileCount * num; i++)
			{
				float f = (float)(i % num) * MathF.PI * 2f / (float)num;
				Vector3 vector = Director.PileCenter(i / num) + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * Director.DomeRadius;
				if (HaystackDirector.TrySampleRescueTerrain(vector, out var ground, requireFlat: false))
				{
					vector = ground;
				}
				GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, vector, Quaternion.identity);
				(gameObject2.GetComponent<AuthoredParticleBurst>() ?? gameObject2.AddComponent<AuthoredParticleBurst>()).Play(vector, Vector3.up, 2.5f, 0.65f);
				UnityEngine.Object.Destroy(gameObject2, 7f);
			}
		}

		private void OnDestroy()
		{
			if (fadeRoot != null)
			{
				UnityEngine.Object.Destroy(fadeRoot);
			}
		}
	}
}
