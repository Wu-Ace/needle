using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PigPlushFindItem : PigPlushFindItemBase
	{
		[SerializeField]
		private Material[] clawPrizeMaterials;

		private int presentedRarity = -1;

		public const int MrTidyStage = 24;

		public const int CashPrizeFirstStage = 16;

		private GameObject mrTidyVisual;

		private ulong redemptionClient;

		private string redemptionReceipt;

		private float redemptionExpiresAt;

		public override string DisplayName
		{
			get
			{
				if (!IsMrTidy(base.VariantStage))
				{
					if (!TryGetCashPrizeRarity(base.VariantStage, out var rarity))
					{
						if (!TryGetPrizeRarity(base.VariantStage, out var rarity2))
						{
							return "Pig Plushie";
						}
						return rarity2.ToString() + " Pig Plushie";
					}
					return rarity.ToString() + " Cash Plushie";
				}
				return "Mr. Tidy";
			}
		}

		public bool RedemptionPending
		{
			get
			{
				if (redemptionReceipt != null)
				{
					return Time.unscaledTime < redemptionExpiresAt;
				}
				return false;
			}
		}

		public static bool IsMrTidy(int stage)
		{
			return stage == 24;
		}

		public static int CashPrizeStage(ClawPrizeRarity rarity)
		{
			return (int)(16 + (rarity & ClawPrizeRarity.Exclusive));
		}

		public static void ApplyHotbarAppearance(Transform visual, int stage)
		{
			ClawPrizeAppearance clawPrizeAppearance = visual.GetComponent<ClawPrizeAppearance>();
			if (clawPrizeAppearance != null && clawPrizeAppearance.PresentedStage == stage)
			{
				return;
			}
			PigPlushFindItem pigPlushFindItem = global::RecoveryArt.LoadModel("BuriedFinds/PigPlush")?.GetComponent<PigPlushFindItem>();
			if (pigPlushFindItem == null || pigPlushFindItem.VisualRoot == null)
			{
				return;
			}
			bool flag = TryGetRedeemablePrize(stage, out var rarity, out var cash);
			if (flag && (pigPlushFindItem.clawPrizeMaterials == null || pigPlushFindItem.clawPrizeMaterials.Length != 16))
			{
				return;
			}
			Renderer[] componentsInChildren = visual.GetComponentsInChildren<Renderer>(includeInactive: true);
			Renderer[] componentsInChildren2 = pigPlushFindItem.VisualRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (flag)
				{
					componentsInChildren[i].sharedMaterial = pigPlushFindItem.clawPrizeMaterials[(int)rarity * 4 + i % 4];
				}
				else if (i < componentsInChildren2.Length)
				{
					componentsInChildren[i].sharedMaterials = componentsInChildren2[i].sharedMaterials;
				}
			}
			if (clawPrizeAppearance == null)
			{
				clawPrizeAppearance = visual.gameObject.AddComponent<ClawPrizeAppearance>();
			}
			clawPrizeAppearance.Configure(flag ? rarity : ClawPrizeRarity.Common, flag & cash);
			clawPrizeAppearance.PresentedStage = stage;
		}

		public static bool TryGetPrizeRarity(int stage, out ClawPrizeRarity rarity)
		{
			rarity = (ClawPrizeRarity)((stage - 8) & 3);
			if (stage >= 8)
			{
				return stage <= 15;
			}
			return false;
		}

		public static bool TryGetCashPrizeRarity(int stage, out ClawPrizeRarity rarity)
		{
			rarity = (ClawPrizeRarity)((stage - 16) & 3);
			if (stage >= 16)
			{
				return stage <= 19;
			}
			return false;
		}

		public static bool TryGetRedeemablePrize(int stage, out ClawPrizeRarity rarity, out bool cash)
		{
			cash = TryGetCashPrizeRarity(stage, out rarity);
			if (!cash)
			{
				return TryGetPrizeRarity(stage, out rarity);
			}
			return true;
		}

		internal void BeginRedemption(ulong client, string receipt)
		{
			redemptionClient = client;
			redemptionReceipt = receipt;
			redemptionExpiresAt = Time.unscaledTime + 20f;
		}

		internal bool MatchesRedemption(ulong client, string receipt)
		{
			if (redemptionReceipt != null && redemptionClient == client)
			{
				return redemptionReceipt == receipt;
			}
			return false;
		}

		internal void EndRedemption()
		{
			redemptionReceipt = null;
		}

		internal static int ResolvedPlushStage(int stage)
		{
			if (stage >= 8)
			{
				return stage;
			}
			return 32;
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (base.IsServer)
			{
				SetVariantStageServer(ResolvedPlushStage(base.VariantStage));
			}
			ApplyPrizeAppearance();
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			ApplyPrizeAppearance();
		}

		private void ApplyMrTidyAppearance()
		{
			if (mrTidyVisual != null || base.VisualRoot == null)
			{
				return;
			}
			bool flag = TryGetLocalMeshBounds(base.VisualRoot, base.VisualRoot, out var bounds);
			GameObject gameObject = DuckPileAssets.CreatePickupVisual(goose: false);
			if (!(gameObject == null))
			{
				Renderer[] componentsInChildren = base.VisualRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
				gameObject.name = "Mr. Tidy Model";
				gameObject.transform.SetParent(base.VisualRoot, worldPositionStays: false);
				if (flag && TryGetLocalMeshBounds(gameObject.transform, base.VisualRoot, out var bounds2) && bounds2.size.sqrMagnitude > 1E-06f && bounds.size.sqrMagnitude > 1E-06f)
				{
					float num = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) / Mathf.Max(bounds2.size.x, bounds2.size.y, bounds2.size.z);
					Vector3 localPosition = gameObject.transform.localPosition;
					gameObject.transform.localScale *= num;
					gameObject.transform.localPosition += bounds.center - (localPosition + (bounds2.center - localPosition) * num);
				}
				mrTidyVisual = gameObject;
			}
		}

		internal static bool TryGetLocalMeshBounds(Transform root, Transform space, out Bounds bounds)
		{
			bounds = default;
			bool flag = false;
			MeshFilter[] componentsInChildren = root.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				Mesh sharedMesh = meshFilter.sharedMesh;
				if (sharedMesh == null)
				{
					continue;
				}
				Bounds bounds2 = sharedMesh.bounds;
				Matrix4x4 matrix4x = space.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
				for (int j = 0; j < 8; j++)
				{
					Vector3 vector = matrix4x.MultiplyPoint3x4(bounds2.center + Vector3.Scale(bounds2.extents, new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1))));
					if (!flag)
					{
						bounds = new Bounds(vector, Vector3.zero);
						flag = true;
					}
					else
					{
						bounds.Encapsulate(vector);
					}
				}
			}
			return flag;
		}

		private void ApplyPrizeAppearance()
		{
			if (IsMrTidy(base.VariantStage))
			{
				ApplyMrTidyAppearance();
			}
			else
			{
				if (!TryGetRedeemablePrize(base.VariantStage, out var rarity, out var cash) || presentedRarity == (int)rarity + (cash ? 4 : 0) || base.VisualRoot == null || clawPrizeMaterials == null || clawPrizeMaterials.Length != 16)
				{
					return;
				}
				Renderer[] componentsInChildren = base.VisualRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
				foreach (Renderer renderer in componentsInChildren)
				{
					Material[] sharedMaterials = renderer.sharedMaterials;
					for (int j = 0; j < sharedMaterials.Length; j++)
					{
						string text = ((sharedMaterials[j] != null) ? sharedMaterials[j].name : string.Empty);
						int num = (text.EndsWith("01") ? 1 : (text.EndsWith("02") ? 2 : (text.EndsWith("03") ? 3 : 0)));
						sharedMaterials[j] = clawPrizeMaterials[(int)rarity * 4 + num];
					}
					renderer.sharedMaterials = sharedMaterials;
				}
				ClawPrizeAppearance clawPrizeAppearance = base.VisualRoot.GetComponent<ClawPrizeAppearance>();
				if (clawPrizeAppearance == null)
				{
					clawPrizeAppearance = base.VisualRoot.gameObject.AddComponent<ClawPrizeAppearance>();
				}
				clawPrizeAppearance.Configure(rarity, cash);
				presentedRarity = (int)rarity + (cash ? 4 : 0);
			}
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
			return "PigPlushFindItem";
		}
	}
}
