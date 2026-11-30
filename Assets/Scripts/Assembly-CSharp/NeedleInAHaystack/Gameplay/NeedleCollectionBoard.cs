using System;
using TMPro;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class NeedleCollectionBoard : MonoBehaviour
	{
		private static readonly RaycastHit[] Hits = new RaycastHit[48];

		[SerializeField]
		private TMP_Text[] counts = new TMP_Text[4];

		[SerializeField]
		private GameObject[] displayNeedles = new GameObject[4];

		[SerializeField]
		private TMP_Text title;

		[SerializeField]
		private TMP_Text instruction;

		[SerializeField]
		private Transform presentationRoot;

		private float nextRefresh;

		private int[] displayedCounts = UnknownCounts();

		private NeedleDisplayCabinet cabinet;

		private int[] cabinetCounts = new int[0];

		private bool presentationVisible = true;

		[SerializeField]
		private GameObject[] lockedOutlines = new GameObject[0];

		private readonly Mesh[] collectionMeshes = new Mesh[4];

		private readonly GameObject[] physicalCollections = new GameObject[4];

		public HaystackDirector Director { get; private set; }

		private int CabinetTypes
		{
			get
			{
				if (!(Director != null) || !Director.IsSpawned || !Director.IsNeedleBoardExpanded)
				{
					return 47;
				}
				return NeedleTypeCatalog.Count;
			}
		}

		internal int ExpansionsPlayed { get; private set; }

		public static NeedleCollectionBoard Create(HaystackDirector director, Transform van)
		{
			NeedleCollectionBoard[] array = UnityEngine.Object.FindObjectsByType<NeedleCollectionBoard>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (NeedleCollectionBoard needleCollectionBoard in array)
			{
				if (needleCollectionBoard.gameObject.scene == director.gameObject.scene)
				{
					needleCollectionBoard.Director = director;
					needleCollectionBoard.SetPresentationVisible(director.CampaignBoardsAvailable);
					needleCollectionBoard.Refresh();
					return needleCollectionBoard;
				}
			}
			GameObject gameObject = new GameObject("Free Play Needle Collection Board");
			gameObject.transform.SetParent(director.transform, worldPositionStays: false);
			Vector3 vector = van.TransformPoint(-3.6f, 0f, 1.5f);
			if (HaystackDirector.TrySampleRescueTerrain(vector, out var ground, requireFlat: false))
			{
				vector = ground;
			}
			Vector3 normalized = Vector3.ProjectOnPlane(director.DomeCenterWorld - vector, Vector3.up).normalized;
			gameObject.transform.SetPositionAndRotation(vector, Quaternion.LookRotation(-normalized));
			NeedleCollectionBoard needleCollectionBoard2 = gameObject.AddComponent<NeedleCollectionBoard>();
			needleCollectionBoard2.Director = director;
			needleCollectionBoard2.presentationRoot = new GameObject("Board presentation").transform;
			needleCollectionBoard2.presentationRoot.SetParent(gameObject.transform, worldPositionStays: false);
			BuildFrame(needleCollectionBoard2.presentationRoot);
			needleCollectionBoard2.title = needleCollectionBoard2.Label("Collection title", new Vector3(0f, 1.99f, -0.072f), new Vector2(2.02f, 0.2f), 0.11f);
			needleCollectionBoard2.instruction = needleCollectionBoard2.Label("Collection instruction", new Vector3(0f, 1.04f, -0.072f), new Vector2(2.05f, 0.12f), 0.065f);
			needleCollectionBoard2.RebuildTypeSlots();
			needleCollectionBoard2.Refresh();
			return needleCollectionBoard2;
		}

		internal static void BuildFrame(Transform parent)
		{
			Material material = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Warm_Wood_Textured");
			Material material2 = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Dark_Wood_Textured");
			Part("Left post", new Vector3(-1.03f, 1.04f, 0.04f), new Vector3(0.13f, 2.08f, 0.16f), material);
			Part("Right post", new Vector3(1.03f, 1.04f, 0.04f), new Vector3(0.13f, 2.08f, 0.16f), material);
			Part("Collection backing", new Vector3(0f, 1.53f, 0f), new Vector3(2.14f, 1.18f, 0.12f), material2);
			Part("Top frame", new Vector3(0f, 2.16f, -0.01f), new Vector3(2.3f, 0.12f, 0.2f), material);
			Part("Bottom frame", new Vector3(0f, 0.9f, -0.01f), new Vector3(2.3f, 0.12f, 0.2f), material);
			void Part(string name, Vector3 position, Vector3 size, Material sharedMaterial)
			{
				GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
				obj.name = name;
				obj.transform.SetParent(parent, worldPositionStays: false);
				obj.transform.localPosition = position;
				obj.transform.localScale = size;
				obj.GetComponent<MeshRenderer>().sharedMaterial = sharedMaterial;
			}
		}

		private TMP_Text Label(string name, Vector3 position, Vector2 size, float fontSize)
		{
			return CreateLabel(presentationRoot, name, position, size, fontSize);
		}

		internal static TMP_Text CreateLabel(Transform parent, string name, Vector3 position, Vector2 size, float fontSize)
		{
			GameObject obj = new GameObject(name, typeof(RectTransform));
			obj.transform.SetParent(parent, worldPositionStays: false);
			obj.transform.localPosition = position;
			TextMeshPro textMeshPro = obj.AddComponent<TextMeshPro>();
			textMeshPro.font = GameUiTypography.MainFont;
			textMeshPro.rectTransform.sizeDelta = size;
			textMeshPro.fontSize = fontSize * 10f;
			textMeshPro.enableAutoSizing = true;
			textMeshPro.fontSizeMax = fontSize * 10f;
			textMeshPro.fontSizeMin = fontSize * 7f;
			textMeshPro.alignment = TextAlignmentOptions.Center;
			textMeshPro.color = Color.white;
			textMeshPro.textWrappingMode = TextWrappingModes.Normal;
			GameUiTypography.Apply(textMeshPro);
			return textMeshPro;
		}

		private void Awake()
		{
			if (Application.isPlaying)
			{
				SetPresentationVisible(visible: false);
			}
		}

		private void SetPresentationVisible(bool visible)
		{
			presentationVisible = visible;
			if (cabinet != null)
			{
				if (presentationRoot != null && presentationRoot.gameObject.activeSelf)
				{
					presentationRoot.gameObject.SetActive(value: false);
				}
				if (cabinet.gameObject.activeSelf != visible)
				{
					cabinet.gameObject.SetActive(visible);
				}
			}
			else if (presentationRoot != null && presentationRoot.gameObject.activeSelf != visible)
			{
				presentationRoot.gameObject.SetActive(visible);
			}
		}

		private void EnsureCabinet()
		{
			if (!Application.isPlaying)
			{
				return;
			}
			int cabinetTypes = CabinetTypes;
			if (!(cabinet != null) || cabinet.ShownTypes != cabinetTypes || cabinet.ShowsHay != HayKindCatalog.Presented)
			{
				if (cabinet != null)
				{
					Remove(cabinet.gameObject);
				}
				cabinet = NeedleDisplayCabinet.BuildFor(base.transform, cabinetTypes);
				SetPresentationVisible(presentationVisible);
			}
		}

		public void PlayExpansion()
		{
			ExpansionsPlayed++;
			Refresh();
			if (!(cabinet == null))
			{
				SoftPoofVfx.Play(cabinet.transform.TransformPoint(0f, 1.6f, -0.34f), -base.transform.forward);
			}
		}

		private void Update()
		{
			if (Director == null)
			{
				HaystackDirector[] array = UnityEngine.Object.FindObjectsByType<HaystackDirector>(FindObjectsSortMode.None);
				foreach (HaystackDirector haystackDirector in array)
				{
					if (haystackDirector.gameObject.scene == base.gameObject.scene)
					{
						Director = haystackDirector;
						break;
					}
				}
			}
			bool flag = Director != null && Director.IsSpawned && Director.CampaignBoardsAvailable;
			if (flag && cabinet == null)
			{
				EnsureCabinet();
			}
			SetPresentationVisible(flag);
			if (flag && !(Time.unscaledTime < nextRefresh))
			{
				nextRefresh = Time.unscaledTime + 0.2f;
				Refresh();
			}
		}

		public void RebuildTypeSlots()
		{
			TMP_Text[] array = counts;
			foreach (TMP_Text tMP_Text in array)
			{
				if (tMP_Text != null)
				{
					Remove(tMP_Text.gameObject);
				}
			}
			GameObject[] array2 = displayNeedles;
			foreach (GameObject gameObject in array2)
			{
				if (gameObject != null)
				{
					Remove(gameObject);
				}
			}
			array2 = lockedOutlines;
			foreach (GameObject gameObject2 in array2)
			{
				if (gameObject2 != null)
				{
					Remove(gameObject2);
				}
			}
			array2 = physicalCollections;
			foreach (GameObject gameObject3 in array2)
			{
				if (gameObject3 != null)
				{
					Remove(gameObject3);
				}
			}
			counts = new TMP_Text[NeedleTypeCatalog.Count];
			displayNeedles = new GameObject[NeedleTypeCatalog.Count];
			lockedOutlines = new GameObject[NeedleTypeCatalog.Count];
			displayedCounts = UnknownCounts();
			for (int j = 0; j < NeedleTypeCatalog.Count; j++)
			{
				float x = -0.84f + (float)j * 0.42f;
				GameObject gameObject4 = HayInventoryWorldItem.CreateNeedleModelVisual();
				gameObject4.name = "Collection type " + j;
				gameObject4.transform.SetParent(presentationRoot, worldPositionStays: false);
				gameObject4.transform.localPosition = new Vector3(x, 1.62f, -0.09f);
				gameObject4.transform.localRotation = Quaternion.Euler(-90f, 0f, -15f);
				gameObject4.transform.localScale *= 1.4f;
				NeedleRarityVisual.Set(gameObject4, NeedleTypeCatalog.Pack((byte)j, 0));
				displayNeedles[j] = gameObject4;
				GameObject gameObject5 = new GameObject("Locked needle outline " + j);
				gameObject5.transform.SetParent(presentationRoot, worldPositionStays: false);
				gameObject5.transform.localPosition = gameObject4.transform.localPosition;
				gameObject5.AddComponent<SpriteRenderer>().sprite = global::RecoveryArt.LoadSprite("NeedleTypes/CollectionOutline" + j);
				lockedOutlines[j] = gameObject5;
				counts[j] = Label("Collected count " + j, new Vector3(x, 1.23f, -0.075f), new Vector2(0.4f, 0.31f), 0.06f);
			}
		}

		private static void Remove(GameObject obj)
		{
			obj.SetActive(value: false);
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(obj);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(obj);
			}
		}

		private static int[] UnknownCounts()
		{
			int[] array = new int[NeedleTypeCatalog.Count];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = -1;
			}
			return array;
		}

		private void RefreshCabinet()
		{
			if (cabinetCounts.Length != NeedleTypeCatalog.Count)
			{
				cabinetCounts = new int[NeedleTypeCatalog.Count];
			}
			if (Director != null && Director.IsSpawned)
			{
				Director.CopyDepositedNeedleTypes(cabinetCounts);
			}
			else
			{
				Array.Clear(cabinetCounts, 0, cabinetCounts.Length);
			}
			cabinet.Refresh(cabinetCounts);
		}

		private void Refresh()
		{
			EnsureCabinet();
			if (cabinet != null)
			{
				RefreshCabinet();
				return;
			}
			if (counts.Length != NeedleTypeCatalog.Count || lockedOutlines.Length != NeedleTypeCatalog.Count)
			{
				RebuildTypeSlots();
			}
			if (title != null)
			{
				title.text = GameLocalization.Text("Needle collection");
			}
			if (instruction != null)
			{
				instruction.text = GameLocalization.Text("Bring your needles here.");
			}
			for (int i = 0; i < NeedleTypeCatalog.Count; i++)
			{
				int num = ((Director != null && Director.IsSpawned) ? Director.DepositedNeedleType(i) : 0);
				counts[i].text = ((num > 0) ? (NeedleTypeCatalog.Name(i) + "\n" + num) : GameLocalization.Text("???"));
				if (displayedCounts[i] != num)
				{
					displayedCounts[i] = num;
					if (displayNeedles[i] != null)
					{
						NeedleRarityVisual.Set(displayNeedles[i], NeedleTypeCatalog.Pack((byte)i, 0));
					}
					PlaceNeedleInFrontOfBacking(displayNeedles[i], presentationRoot);
					displayNeedles[i].SetActive(num > 0);
					if (lockedOutlines[i] != null)
					{
						lockedOutlines[i].SetActive(num == 0);
					}
				}
			}
		}

		internal static void PlaceNeedleInFrontOfBacking(GameObject needle, Transform board)
		{
			if (needle == null || board == null)
			{
				return;
			}
			float num = float.NegativeInfinity;
			MeshFilter[] componentsInChildren = needle.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (!(meshFilter.sharedMesh == null))
				{
					Bounds bounds = meshFilter.sharedMesh.bounds;
					Matrix4x4 matrix4x = board.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
					for (int j = 0; j < 8; j++)
					{
						Vector3 b = new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1));
						num = Mathf.Max(num, matrix4x.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, b)).z);
					}
				}
			}
			if (float.IsFinite(num) && num > -0.075f)
			{
				needle.transform.position += board.TransformVector(Vector3.back * (num + 0.075f));
			}
		}

		private void OnDestroy()
		{
			Mesh[] array = collectionMeshes;
			for (int i = 0; i < array.Length; i++)
			{
				ReleaseMesh(array[i]);
			}
		}

		private static void ReleaseMesh(Mesh mesh)
		{
			if (!(mesh == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(mesh);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(mesh);
				}
			}
		}

		public void PlayDeposit(byte type)
		{
			Refresh();
			Vector3 position = ((cabinet != null) ? cabinet.CompartmentWorldPoint(type) : base.transform.TransformPoint(-0.84f + (float)(int)type * 0.42f, 1.6f, -0.12f));
			SoftPoofVfx.Play(position, -base.transform.forward);
			AuthoredClipSfx.PlayAt(AuthoredClipSfx.Pick(AuthoredClipSfx.Bank("Audio/Feedback", "NewNeedlePlacedIntoBoard")), position, 0.9f, 1f, 2f);
		}

		public static bool TryGetAimed(PhysicsPlayerController player, out NeedleCollectionBoard board)
		{
			board = null;
			if (player != null && player.AcceptGameplayInput && player.ViewCamera != null && TryGetAimed(new Ray(player.ViewCamera.transform.position, player.ViewCamera.transform.forward), player.transform, 3.5f, out board) && board.Director != null)
			{
				return board.Director.IsFreePlay;
			}
			return false;
		}

		internal static bool TryGetAimed(Ray ray, Transform player, float distance, out NeedleCollectionBoard board)
		{
			board = null;
			int num = Physics.RaycastNonAlloc(ray, Hits, distance, -1, QueryTriggerInteraction.Ignore);
			if (num == Hits.Length)
			{
				return false;
			}
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = Hits[i];
				if (!(raycastHit.collider == null) && (!(player != null) || !raycastHit.collider.transform.IsChildOf(player)) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					board = raycastHit.collider.GetComponentInParent<NeedleCollectionBoard>();
				}
			}
			return board != null;
		}
	}
}
