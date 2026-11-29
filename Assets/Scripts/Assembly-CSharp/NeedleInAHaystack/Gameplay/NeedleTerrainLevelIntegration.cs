using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(-31000)]
	[DisallowMultipleComponent]
	public sealed class NeedleTerrainLevelIntegration : MonoBehaviour
	{
		[SerializeField]
		private Transform generatedNeedleRoot;

		[SerializeField]
		private Transform hayBase;

		[SerializeField]
		[Min(2f)]
		private float distanceFromTower = 10.5f;

		[SerializeField]
		[Min(0f)]
		private float groundClearance = 0.04f;

		private ProceduralCampaignLevel environment;

		private uint lastContentSeed;

		private Vector2 lastTowerPosition;

		private bool hasPlacement;

		private bool authoredPlacementLocked;

		private float nextReconcileAt;

		private NeedleGameProfile gameplayProfile;

		public bool IsNeedleSearchLevel => true;

		public event Action PlacementChanged;

		public void EnsurePileClearance(float pileRadius)
		{
			distanceFromTower = Mathf.Max(distanceFromTower, Mathf.Max(2f, pileRadius) + 4f);
		}

		public void Configure(Transform configuredNeedleRoot, Transform configuredHayBase)
		{
			generatedNeedleRoot = ((configuredNeedleRoot != null) ? configuredNeedleRoot : base.transform);
			hayBase = configuredHayBase;
		}

		private void Awake()
		{
			gameplayProfile = GetComponent<NeedleGameProfile>();
			if (gameplayProfile == null)
			{
				gameplayProfile = base.gameObject.AddComponent<NeedleGameProfile>();
			}
			gameplayProfile.ApplyNow();
			ResolveReferences();
			ReconcilePlacement(force: true);
		}

		private void Start()
		{
			gameplayProfile?.ApplyNow();
			ReconcilePlacement(force: true);
		}

		private void Update()
		{
			if (!authoredPlacementLocked && !(Time.unscaledTime < nextReconcileAt))
			{
				nextReconcileAt = Time.unscaledTime + 0.5f;
				ReconcilePlacement(force: false);
			}
		}

		private void ResolveReferences()
		{
			if (generatedNeedleRoot == null)
			{
				generatedNeedleRoot = base.transform;
			}
			if (environment == null)
			{
				environment = ProceduralCampaignLevel.FindForScene(this);
			}
		}

		private void ReconcilePlacement(bool force)
		{
			ResolveReferences();
			if (environment == null || hayBase == null || generatedNeedleRoot == null)
			{
				return;
			}
			if (environment.UsesAuthoredSceneLayout)
			{
				authoredPlacementLocked = true;
				if (!hasPlacement | force)
				{
					hasPlacement = true;
					gameplayProfile?.ApplyNow();
					PlacementChanged?.Invoke();
				}
				return;
			}
			ProceduralLevelRecipe activeRecipe = environment.ActiveRecipe;
			if (force || !hasPlacement || activeRecipe.ContentSeed != lastContentSeed || !((activeRecipe.TowerPosition - lastTowerPosition).sqrMagnitude < 0.0001f))
			{
				Vector2 vector = activeRecipe.VanPosition - activeRecipe.TowerPosition;
				if (vector.sqrMagnitude < 0.01f)
				{
					vector = Vector2.right;
				}
				vector.Normalize();
				float num = (((activeRecipe.ContentSeed & 1) == 0) ? 1f : (-1f));
				Vector2 vector2 = new Vector2(0f - vector.y, vector.x) * num;
				Vector2 vector3 = activeRecipe.TowerPosition + vector2 * distanceFromTower;
				Vector3 vector4 = new Vector3(vector3.x, hayBase.position.y, vector3.y);
				if (environment.TrySampleTerrainSurface(vector4, out var surfaceY))
				{
					vector4.y = surfaceY + groundClearance;
					Vector3 vector5 = vector4 - hayBase.position;
					Quaternion rotation = Quaternion.LookRotation(-new Vector3(vector2.x, 0f, vector2.y), Vector3.up);
					generatedNeedleRoot.SetPositionAndRotation(generatedNeedleRoot.position + vector5, rotation);
					lastContentSeed = activeRecipe.ContentSeed;
					lastTowerPosition = activeRecipe.TowerPosition;
					hasPlacement = true;
					gameplayProfile?.ApplyNow();
					PlacementChanged?.Invoke();
				}
			}
		}
	}
}
