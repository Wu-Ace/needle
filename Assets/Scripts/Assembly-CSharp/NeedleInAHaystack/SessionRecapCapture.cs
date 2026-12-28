using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class SessionRecapCapture : MonoBehaviour
	{
		private readonly struct CaptureRequest
		{
			internal SessionRecapMomentKind Kind { get; }

			internal Vector3 Focus { get; }

			internal ulong PrimaryClientId { get; }

			internal ulong SecondaryClientId { get; }

			internal int Priority { get; }

			internal float RequestedAt { get; }

			internal CaptureRequest(SessionRecapMomentKind kind, Vector3 focus, ulong primaryClientId, ulong secondaryClientId, int priority)
			{
				Kind = kind;
				Focus = focus;
				PrimaryClientId = primaryClientId;
				SecondaryClientId = secondaryClientId;
				Priority = Mathf.Clamp(priority, 0, 100);
				RequestedAt = Time.unscaledTime;
			}
		}

		private sealed class Photo
		{
			internal int Id;

			internal SessionRecapMomentKind Kind;

			internal int Priority;

			internal float CapturedAt;

			internal Texture2D Texture;

			internal ulong PrimaryClientId;

			internal ulong SecondaryClientId;

			internal int VisiblePlayers;

			internal bool FirstPerson;

			internal double RetentionKey;

			internal EpilogueScene Scene;
		}

		private const int PortraitPriority = 100;

		private readonly List<GameObject> staged = new List<GameObject>();

		private GameObject anchorObject;

		private float anchorHeight = 1f;

		private const int CaptureWidth = 960;

		private const int CaptureHeight = 540;

		private const int MaximumPhotos = 50;

		private const int MaximumQueuedRequests = 5;

		private const float MinimumRequestSpacingSeconds = 0.8f;

		private const float SafetyCaptureMinimumSeconds = 28f;

		private const float SafetyCaptureMaximumSeconds = 42f;

		private const float PlayerStackScanSeconds = 0.8f;

		private const float PlayerStackCooldownSeconds = 24f;

		private static SessionRecapCapture instance;

		private readonly List<CaptureRequest> requests = new List<CaptureRequest>(5);

		private readonly List<Photo> photos = new List<Photo>(50);

		private readonly List<PhysicsPlayerController> players = new List<PhysicsPlayerController>(8);

		private readonly Dictionary<SessionRecapMomentKind, float> lastRequestAt = new Dictionary<SessionRecapMomentKind, float>();

		private int safetySubjectCursor;

		private Camera captureCamera;

		private bool captureInFlight;

		private bool runActive;

		private float nextRequestAllowedAt;

		private float nextSafetyCaptureAt;

		private float nextPlayerStackScanAt;

		private float nextPlayerStackCaptureAt;

		private int nextPhotoId = 1;

		private int captureGeneration;

		private int capturedVisiblePlayers;

		private bool capturedFirstPerson;

		private static bool photoPipelineWarmed;

		public static int PhotoCount
		{
			get
			{
				if (!(instance != null))
				{
					return 0;
				}
				return instance.photos.Count;
			}
		}

		internal static bool IsBusy
		{
			get
			{
				if (instance != null)
				{
					if (!instance.captureInFlight)
					{
						return instance.requests.Count > 0;
					}
					return true;
				}
				return false;
			}
		}

		internal static int StagePortraits(IReadOnlyList<SessionRecapCard> cards)
		{
			if (!Application.isPlaying || cards == null || cards.Count == 0)
			{
				return 0;
			}
			EnsureInstance();
			return instance.StageAll(cards);
		}

		private int StageAll(IReadOnlyList<SessionRecapCard> cards)
		{
			Camera camera = ResolveSourceCamera();
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (camera == null || activeLocalDirector == null)
			{
				return 0;
			}
			EnsureCaptureCamera(camera);
			PhysicsPlayerController.CopySpawnedPlayers(players);
			int num = 0;
			foreach (SessionRecapCard card in cards)
			{
				if (card.Scene == EpilogueScene.None || card.ActorClientId == ulong.MaxValue)
				{
					continue;
				}
				PhysicsPlayerController physicsPlayerController = null;
				foreach (PhysicsPlayerController player in players)
				{
					if (player != null && player.OwnerClientId == card.ActorClientId)
					{
						physicsPlayerController = player;
						break;
					}
				}
				if (physicsPlayerController == null)
				{
					continue;
				}
				try
				{
					if (TryStage(card, physicsPlayerController, activeLocalDirector, out var texture))
					{
						AddPortrait(card, texture);
						num++;
					}
				}
				catch (Exception ex)
				{
					UnityEngine.Debug.LogWarning("Could not stage a credits portrait: " + ex.Message, this);
				}
				finally
				{
					foreach (GameObject item in staged)
					{
						if (item != null)
						{
							UnityEngine.Object.DestroyImmediate(item);
						}
					}
					staged.Clear();
				}
			}
			return num;
		}

		private bool TryStage(SessionRecapCard card, PhysicsPlayerController actor, HaystackDirector director, out Texture2D texture)
		{
			texture = null;
			if (!TryResolveSceneAnchor(card.Scene, director, card.ActorClientId, out var point, out var radius))
			{
				return false;
			}
			GameObject gameObject = anchorObject;
			GameObject gameObject2 = actor.CreatePortraitDouble();
			if (gameObject2 == null)
			{
				return false;
			}
			staged.Add(gameObject2);
			float num = (float)(card.ActorClientId * 37 % 360) + (float)(int)card.Scene * 53f;
			if (gameObject != null && HasFront(card.Scene))
			{
				Vector3 vector = gameObject.transform.forward * FrontSign(card.Scene);
				num = Mathf.Atan2(vector.x, vector.z) * 57.29578f + 20f;
			}
			for (int i = 0; i < 8; i++)
			{
				float y = num + (float)i * 45f;
				Vector3 vector2 = Quaternion.Euler(0f, y, 0f) * Vector3.forward;
				Vector3 vector3 = Vector3.Cross(Vector3.up, vector2);
				bool flag = radius < 0.5f && anchorHeight < 1f;
				Vector3 ground = point + vector3 * (radius + (flag ? 0.55f : 0.75f)) + vector2 * 0.35f;
				if (Ground(ground, out ground))
				{
					Vector3 vector4 = Vector3.Slerp(vector2, (point - ground).normalized, 0.25f);
					vector4.y = 0f;
					if (vector4.sqrMagnitude < 0.01f)
					{
						vector4 = vector2;
					}
					gameObject2.transform.SetPositionAndRotation(ground, Quaternion.LookRotation(vector4.normalized, Vector3.up));
					float num2 = Mathf.Clamp(anchorHeight * 0.45f, 0.3f, 3f);
					Vector3 vector5 = Vector3.Lerp(ground + Vector3.up * 1.05f, point + Vector3.up * num2, flag ? 0.45f : 0.42f);
					float num3 = Vector3.Distance(ground, point) + radius;
					float num4 = Mathf.Clamp(1.4f + num3 * 0.95f + Mathf.Max(0f, anchorHeight - 2f) * 0.85f, flag ? 2.7f : 2.4f, 16f);
					Vector3 vector6 = vector5 + vector2 * num4 + Vector3.up * (0.4f + Mathf.Max(0f, anchorHeight - 2f) * 0.15f);
					if (!Physics.CheckSphere(vector6, 0.25f, -5, QueryTriggerInteraction.Ignore) && !HayBlocks(ground + Vector3.up * 1.8f, ground + Vector3.up * 0.1f) && !HayBlocks(vector6, ground + Vector3.up * 1.2f) && !HayBlocks(vector6, point + Vector3.up * 0.8f) && !Blocked(vector6, ground + Vector3.up * 1.2f, gameObject) && !Blocked(vector6, point + Vector3.up * 0.8f, gameObject))
					{
						captureCamera.transform.SetPositionAndRotation(vector6, Quaternion.LookRotation(vector5 - vector6, Vector3.up));
						texture = RenderStill();
						return texture != null;
					}
				}
			}
			return false;
		}

		private float PropRadius(GameObject prop, float fallback)
		{
			anchorObject = prop;
			Bounds bounds = default;
			bool flag = false;
			Renderer[] componentsInChildren = prop.GetComponentsInChildren<Renderer>();
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer.enabled && !(renderer is ParticleSystemRenderer))
				{
					if (!flag)
					{
						bounds = renderer.bounds;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(renderer.bounds);
					}
				}
			}
			if (flag)
			{
				anchorHeight = bounds.size.y;
			}
			if (!flag)
			{
				return fallback;
			}
			return Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), 0.25f, 2.5f);
		}

		private static bool HasFront(EpilogueScene scene)
		{
			if (scene != EpilogueScene.Radio && scene != EpilogueScene.ShopComputer && scene != EpilogueScene.NeedleBoard)
			{
				return scene == EpilogueScene.SewingMachine;
			}
			return true;
		}

		internal static float FrontSign(EpilogueScene scene)
		{
			if (scene != EpilogueScene.NeedleBoard)
			{
				return 1f;
			}
			return -1f;
		}

		private static bool Blocked(Vector3 from, Vector3 to, GameObject prop)
		{
			Vector3 vector = to - from;
			if (Physics.Raycast(from, vector.normalized, out var hitInfo, vector.magnitude, -5, QueryTriggerInteraction.Ignore) && hitInfo.distance < vector.magnitude - 0.9f && hitInfo.collider.GetComponentInParent<PhysicsPlayerController>() == null)
			{
				if (!(prop == null))
				{
					return !hitInfo.collider.transform.IsChildOf(prop.transform);
				}
				return true;
			}
			return false;
		}

		private static bool Ground(Vector3 point, out Vector3 ground)
		{
			ground = point;
			RaycastHit[] array = Physics.RaycastAll(point + Vector3.up * 6f, Vector3.down, 14f, -5, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < array.Length; i++)
			{
				RaycastHit raycastHit = array[i];
				if (raycastHit.collider is TerrainCollider && !(raycastHit.normal.y <= 0.6f))
				{
					ground = raycastHit.point;
					return !Physics.CheckCapsule(ground + Vector3.up * 0.45f, ground + Vector3.up * 1.5f, 0.3f, -5, QueryTriggerInteraction.Ignore);
				}
			}
			return false;
		}

		private Texture2D RenderStill()
		{
			RenderTexture renderTexture = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
			{
				name = "Credits portrait",
				antiAliasing = 1,
				hideFlags = HideFlags.HideAndDontSave
			};
			RenderTexture active = RenderTexture.active;
			try
			{
				captureCamera.targetTexture = renderTexture;
				RenderPhotoCamera();
				RenderTexture.active = renderTexture;
				Texture2D texture2D = new Texture2D(960, 540, TextureFormat.RGBA32, mipChain: false, linear: false);
				texture2D.name = "Credits portrait";
				texture2D.hideFlags = HideFlags.HideAndDontSave;
				texture2D.wrapMode = TextureWrapMode.Clamp;
				texture2D.filterMode = FilterMode.Bilinear;
				texture2D.ReadPixels(new Rect(0f, 0f, 960f, 540f), 0, 0, recalculateMipMaps: false);
				texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: false);
				return texture2D;
			}
			finally
			{
				RenderTexture.active = active;
				captureCamera.targetTexture = null;
				renderTexture.Release();
				UnityEngine.Object.Destroy(renderTexture);
			}
		}

		private void AddPortrait(SessionRecapCard card, Texture2D texture)
		{
			if (photos.Count >= 50)
			{
				Photo photo = photos[0];
				foreach (Photo photo2 in photos)
				{
					if (photo2.Scene == EpilogueScene.None && photo2.RetentionKey < photo.RetentionKey)
					{
						photo = photo2;
					}
				}
				RemovePhoto(photo);
			}
			photos.Add(new Photo
			{
				Id = nextPhotoId++,
				Kind = SessionRecapMomentKind.FinalCrew,
				Priority = 100,
				CapturedAt = Time.unscaledTime,
				Texture = texture,
				PrimaryClientId = card.ActorClientId,
				SecondaryClientId = ulong.MaxValue,
				VisiblePlayers = 1,
				Scene = card.Scene,
				RetentionKey = double.MaxValue
			});
		}

		private bool TryResolveSceneAnchor(EpilogueScene scene, HaystackDirector director, ulong actor, out Vector3 point, out float radius)
		{
			point = default;
			radius = 0.6f;
			anchorObject = null;
			anchorHeight = 1f;
			switch (scene)
			{
			case EpilogueScene.Radio:
			{
				RadioItem[] array2 = UnityEngine.Object.FindObjectsByType<RadioItem>(FindObjectsSortMode.None);
				foreach (RadioItem radioItem in array2)
				{
					if (radioItem != null && radioItem.isActiveAndEnabled)
					{
						point = radioItem.transform.position;
						radius = PropRadius(radioItem.gameObject, 0.4f);
						return true;
					}
				}
				break;
			}
			case EpilogueScene.SewingMachine:
				if (TryStageSewingTable(director, out point))
				{
					radius = 1f;
					return true;
				}
				break;
			case EpilogueScene.Gnome:
			{
				GnomeTributeStatue gnomeTributeStatue = UnityEngine.Object.FindFirstObjectByType<GnomeTributeStatue>();
				if (gnomeTributeStatue != null)
				{
					point = gnomeTributeStatue.transform.position;
					radius = PropRadius(gnomeTributeStatue.gameObject, 1.4f);
					return true;
				}
				break;
			}
			case EpilogueScene.NeedleBoard:
			{
				NeedleCollectionBoard needleCollectionBoard = UnityEngine.Object.FindFirstObjectByType<NeedleCollectionBoard>();
				if (needleCollectionBoard != null && needleCollectionBoard.GetComponentInChildren<Renderer>() != null && needleCollectionBoard.GetComponentInChildren<Renderer>().isVisible)
				{
					point = needleCollectionBoard.transform.position;
					radius = PropRadius(needleCollectionBoard.gameObject, 1.2f);
					return true;
				}
				return TryResolveSceneAnchor(EpilogueScene.Campfire, director, actor, out point, out radius);
			}
			case EpilogueScene.ShopComputer:
			{
				CrewUpgradeTerminal crewUpgradeTerminal = UnityEngine.Object.FindFirstObjectByType<CrewUpgradeTerminal>();
				if (crewUpgradeTerminal != null)
				{
					point = crewUpgradeTerminal.transform.position;
					radius = PropRadius(crewUpgradeTerminal.gameObject, 0.6f);
					return true;
				}
				break;
			}
			case EpilogueScene.Campfire:
			{
				GameObject gameObject2 = GameObject.Find("Campfire Area");
				if (gameObject2 != null)
				{
					point = gameObject2.transform.position;
					radius = Mathf.Min(PropRadius(gameObject2, 1.2f), 2f);
					return true;
				}
				break;
			}
			case EpilogueScene.Van:
				if (CampaignVanHub.Active != null)
				{
					point = CampaignVanHub.Active.transform.position;
					radius = PropRadius(CampaignVanHub.Active.gameObject, 3f);
					return true;
				}
				break;
			case EpilogueScene.Helipad:
				if (director.Rescue.Ground != Vector3.zero)
				{
					point = director.Rescue.Ground;
					radius = 2.5f;
					return true;
				}
				break;
			case EpilogueScene.PigPen:
			{
				PigNpcItem[] array = UnityEngine.Object.FindObjectsByType<PigNpcItem>(FindObjectsSortMode.None);
				foreach (PigNpcItem pigNpcItem in array)
				{
					if (pigNpcItem != null && pigNpcItem.isActiveAndEnabled)
					{
						point = pigNpcItem.transform.position;
						radius = 0.7f;
						return true;
					}
				}
				break;
			}
			case EpilogueScene.Market:
			{
				GameObject gameObject = GameObject.Find("Tool Market");
				if (gameObject != null)
				{
					point = gameObject.transform.position;
					radius = PropRadius(gameObject, 1.6f);
					return true;
				}
				break;
			}
			}
			if (scene == EpilogueScene.Haystack || scene != EpilogueScene.Campfire)
			{
				float y = actor * 47 % 360;
				Vector3 vector = Quaternion.Euler(0f, y, 0f) * Vector3.forward;
				point = director.DomeCenterWorld + vector * (director.DomeRadius + 0.5f);
				radius = 1f;
				return Ground(point, out point);
			}
			return false;
		}

		private bool TryStageSewingTable(HaystackDirector director, out Vector3 point)
		{
			point = default;
			Transform transform = null;
			Transform[] array = Resources.FindObjectsOfTypeAll<Transform>();
			foreach (Transform transform2 in array)
			{
				if (transform2.name == "Camp Table" && transform2.gameObject.scene == director.gameObject.scene)
				{
					transform = transform2;
					break;
				}
			}
			if (transform == null)
			{
				return false;
			}
			if (!transform.gameObject.activeInHierarchy)
			{
				GameObject gameObject = UnityEngine.Object.Instantiate(transform.gameObject, transform.position, transform.rotation);
				MonoBehaviour[] componentsInChildren = gameObject.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					UnityEngine.Object.DestroyImmediate(componentsInChildren[i]);
				}
				Collider[] componentsInChildren2 = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren2.Length; i++)
				{
					UnityEngine.Object.DestroyImmediate(componentsInChildren2[i]);
				}
				array = gameObject.GetComponentsInChildren<Transform>(includeInactive: true);
				for (int i = 0; i < array.Length; i++)
				{
					array[i].gameObject.SetActive(value: true);
				}
				staged.Add(gameObject);
				anchorObject = gameObject;
			}
			else
			{
				anchorObject = transform.gameObject;
			}
			point = transform.position;
			return true;
		}

		public static void BeginRun(bool clearExisting = true)
		{
			EnsureInstance();
			instance.captureGeneration++;
			if (clearExisting)
			{
				instance.ClearPhotos();
			}
			instance.requests.Clear();
			instance.runActive = true;
			instance.nextRequestAllowedAt = Time.unscaledTime + 1f;
			instance.nextSafetyCaptureAt = Time.unscaledTime + 7f;
			instance.nextPlayerStackScanAt = Time.unscaledTime + 3f;
			instance.nextPlayerStackCaptureAt = Time.unscaledTime + 6f;
		}

		public static void StopRunCapture()
		{
			if (!(instance == null))
			{
				instance.runActive = false;
			}
		}

		public static void ResetRoll()
		{
			EnsureInstance();
			instance.captureGeneration++;
			instance.runActive = false;
			instance.ClearPhotos();
			instance.requests.Clear();
		}

		public static void RequestMoment(SessionRecapMomentKind kind, Vector3 focus, ulong primaryClientId = ulong.MaxValue, ulong secondaryClientId = ulong.MaxValue, int priority = 70)
		{
			EnsureInstance();
			instance.Enqueue(new CaptureRequest(kind, IsFinite(focus) ? focus : Vector3.zero, primaryClientId, secondaryClientId, priority));
		}

		internal static Texture2D SelectPhoto(SessionRecapMomentKind requestedKind, ISet<int> usedPhotoIds, out int photoId)
		{
			return SelectCardPhoto(new SessionRecapCard(requestedKind, string.Empty), usedPhotoIds, out photoId);
		}

		internal static Texture2D SelectCardPhoto(SessionRecapCard card, ISet<int> usedPhotoIds, out int photoId)
		{
			Photo photo = null;
			int num = int.MinValue;
			bool flag = false;
			if (instance != null && usedPhotoIds != null)
			{
				foreach (Photo photo2 in instance.photos)
				{
					if (usedPhotoIds.Contains(photo2.Id))
					{
						flag = photo2.FirstPerson;
					}
				}
			}
			if (instance != null)
			{
				foreach (Photo photo3 in instance.photos)
				{
					if (photo3?.Texture == null || (usedPhotoIds != null && usedPhotoIds.Contains(photo3.Id)) || (photo3.Scene != EpilogueScene.None && photo3.Scene != card.Scene))
					{
						continue;
					}
					int num2 = ScorePhoto(card, photo3.Kind, photo3.PrimaryClientId, photo3.SecondaryClientId, photo3.VisiblePlayers, photo3.Priority);
					if (num2 != int.MinValue)
					{
						if (card.Scene != EpilogueScene.None && photo3.Scene == card.Scene)
						{
							num2 += 50000;
						}
						if (photo3.FirstPerson != flag)
						{
							num2 += 3;
						}
						if (num2 > num)
						{
							photo = photo3;
							num = num2;
						}
					}
				}
			}
			if (photo == null && instance != null)
			{
				foreach (Photo photo4 in instance.photos)
				{
					if (!(photo4?.Texture == null) && (photo4.Scene == EpilogueScene.None || photo4.Scene == card.Scene))
					{
						int num3 = ScorePhoto(card, photo4.Kind, photo4.PrimaryClientId, photo4.SecondaryClientId, photo4.VisiblePlayers, photo4.Priority);
						if (num3 > num)
						{
							photo = photo4;
							num = num3;
						}
					}
				}
			}
			if (photo == null && instance != null)
			{
				for (int i = 0; i < 2; i++)
				{
					if (photo != null)
					{
						break;
					}
					int num4 = int.MinValue;
					foreach (Photo photo5 in instance.photos)
					{
						if (!(photo5?.Texture == null) && (photo5.Scene == EpilogueScene.None || photo5.Scene == card.Scene) && (i != 0 || usedPhotoIds == null || !usedPhotoIds.Contains(photo5.Id)) && photo5.Priority > num4)
						{
							photo = photo5;
							num4 = photo5.Priority;
						}
					}
				}
			}
			if (photo != null)
			{
				photoId = photo.Id;
				return photo.Texture;
			}
			return SessionRecapStock.Select(card.Moment, usedPhotoIds, out photoId);
		}

		internal static int ScorePhoto(SessionRecapCard card, SessionRecapMomentKind kind, ulong primary, ulong secondary, int visiblePlayers, int priority)
		{
			if (kind != card.Moment && !IsRelated(kind, card.Moment))
			{
				return int.MinValue;
			}
			if (card.ActorClientId != ulong.MaxValue && card.ActorClientId != primary && card.ActorClientId != secondary)
			{
				return int.MinValue;
			}
			return ((kind == card.Moment) ? 10000 : 5000) + Mathf.Clamp(visiblePlayers, 0, 6) * 100 + Mathf.Clamp(priority, 0, 100);
		}

		internal static void SaveRollForExport()
		{
			if (!(instance == null) && instance.photos.Count != 0)
			{
				instance.StartCoroutine(instance.SaveRollRoutine());
			}
		}

		private static void EnsureInstance()
		{
			if (!(instance != null))
			{
				instance = UnityEngine.Object.FindFirstObjectByType<SessionRecapCapture>(FindObjectsInactive.Include);
				if (!(instance != null))
				{
					GameObject obj = new GameObject("Session Recap Photo Roll");
					UnityEngine.Object.DontDestroyOnLoad(obj);
					instance = obj.AddComponent<SessionRecapCapture>();
				}
			}
		}

		private void Awake()
		{
			if (instance != null && instance != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			instance = this;
			if (Application.isPlaying)
			{
				UnityEngine.Object.DontDestroyOnLoad(base.gameObject);
			}
			SceneManager.sceneLoaded += HandleSceneLoaded;
		}

		private void OnDestroy()
		{
			SceneManager.sceneLoaded -= HandleSceneLoaded;
			captureGeneration++;
			ClearPhotos();
			if (captureCamera != null)
			{
				ReleaseOwned(captureCamera.gameObject);
			}
			if ((object)instance == this)
			{
				instance = null;
			}
		}

		private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			captureGeneration++;
			requests.Clear();
		}

		private void Update()
		{
			// Leave periodic photos due until the starship finishes its sweep.
			if (runActive && !NeedleVictoryCinematic.IsPlaying && !RecoveryMeteorLasso.Active)
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if (activeLocalDirector != null && activeLocalDirector.IsServer && Time.unscaledTime >= nextSafetyCaptureAt)
				{
					QueueSafetyPhoto(activeLocalDirector);
					nextSafetyCaptureAt = Time.unscaledTime + UnityEngine.Random.Range(28f, 42f);
				}
				if (activeLocalDirector != null && activeLocalDirector.IsServer && Time.unscaledTime >= nextPlayerStackScanAt)
				{
					ScanForPlayerStack(activeLocalDirector);
					nextPlayerStackScanAt = Time.unscaledTime + 0.8f;
				}
			}
			if (!captureInFlight && requests.Count > 0 && Time.unscaledTime >= nextRequestAllowedAt)
			{
				StartCoroutine(CaptureRoutine(TakeNextRequest()));
			}
		}

		private CaptureRequest TakeNextRequest()
		{
			int index = 0;
			for (int i = 1; i < requests.Count; i++)
			{
				if (requests[i].Priority > requests[index].Priority)
				{
					index = i;
				}
			}
			CaptureRequest result = requests[index];
			requests.RemoveAt(index);
			return result;
		}

		private void Enqueue(CaptureRequest request)
		{
			if (NeedleVictoryCinematic.IsPlaying || request.Kind == SessionRecapMomentKind.Unknown || (lastRequestAt.TryGetValue(request.Kind, out var value) && Time.unscaledTime - value < ResolveKindCooldown(request.Kind)))
			{
				return;
			}
			if (requests.Count >= 5)
			{
				int index = 0;
				for (int i = 1; i < requests.Count; i++)
				{
					if (requests[i].Priority < requests[index].Priority)
					{
						index = i;
					}
				}
				if (requests[index].Priority > request.Priority)
				{
					return;
				}
				requests.RemoveAt(index);
			}
			lastRequestAt[request.Kind] = Time.unscaledTime;
			requests.Add(request);
		}

		private void QueueSafetyPhoto(HaystackDirector director)
		{
			if (director == null || !director.isActiveAndEnabled || !director.IsSpawned)
			{
				return;
			}
			PhysicsPlayerController.CopySpawnedPlayers(players);
			Vector3 focus = director.DomeCenterWorld;
			ulong primaryClientId = ulong.MaxValue;
			for (int i = 0; i < players.Count; i++)
			{
				PhysicsPlayerController physicsPlayerController = players[safetySubjectCursor++ % players.Count];
				if (!(physicsPlayerController == null) && !physicsPlayerController.IsDeveloperSpectator)
				{
					focus = physicsPlayerController.transform.position + Vector3.up * 0.9f;
					primaryClientId = physicsPlayerController.OwnerClientId;
					break;
				}
			}
			SessionRecapMomentKind sessionRecapMomentKind = ((photos.Count == 0) ? SessionRecapMomentKind.OpeningCrew : SessionRecapMomentKind.Gameplay);
			director.CaptureRecapMomentServer(sessionRecapMomentKind, focus, primaryClientId, ulong.MaxValue, (sessionRecapMomentKind == SessionRecapMomentKind.OpeningCrew) ? 52 : 34);
		}

		private void ScanForPlayerStack(HaystackDirector director)
		{
			if (Time.unscaledTime < nextPlayerStackCaptureAt)
			{
				return;
			}
			PhysicsPlayerController.CopySpawnedPlayers(players);
			for (int i = 0; i < players.Count; i++)
			{
				PhysicsPlayerController physicsPlayerController = players[i];
				if (physicsPlayerController == null || physicsPlayerController.IsCollapsed || physicsPlayerController.IsRagdollActive)
				{
					continue;
				}
				for (int j = i + 1; j < players.Count; j++)
				{
					PhysicsPlayerController physicsPlayerController2 = players[j];
					if (!(physicsPlayerController2 == null) && !physicsPlayerController2.IsCollapsed && !physicsPlayerController2.IsRagdollActive)
					{
						Vector3 vector = physicsPlayerController.transform.position - physicsPlayerController2.transform.position;
						if (!(new Vector2(vector.x, vector.z).magnitude > 1.05f) && !(Mathf.Abs(vector.y) < 0.75f) && !(Mathf.Abs(vector.y) > 2.8f))
						{
							nextPlayerStackCaptureAt = Time.unscaledTime + 24f;
							director.CaptureRecapMomentServer(SessionRecapMomentKind.PlayerStack, Vector3.Lerp(physicsPlayerController.transform.position, physicsPlayerController2.transform.position, 0.5f), physicsPlayerController.OwnerClientId, physicsPlayerController2.OwnerClientId, 84);
							return;
						}
					}
				}
			}
		}

		private IEnumerator CaptureRoutine(CaptureRequest request)
		{
			captureInFlight = true;
			int generation = captureGeneration;
			if (request.Kind == SessionRecapMomentKind.Throw && Time.unscaledTime - request.RequestedAt > 0.65f)
			{
				captureInFlight = false;
				yield break;
			}
			capturedVisiblePlayers = 0;
			capturedFirstPerson = false;
			nextRequestAllowedAt = Time.unscaledTime + 0.8f;
			yield return new WaitForSecondsRealtime(0.1f);
			if (generation != captureGeneration || !SystemInfo.supportsAsyncGPUReadback)
			{
				captureInFlight = false;
				yield break;
			}
			LatePhotoRender.Schedule(() =>
			{
				RenderCapture(request, generation);
			});
		}

		private void RenderCapture(CaptureRequest request, int generation)
		{
			if (this == null)
			{
				return;
			}
			// A gift can start during the capture delay. Skip transient snapshots at
			// render time so they never force a second camera pass or capture a stale pose.
			bool ending = request.Kind == SessionRecapMomentKind.NeedleFound ||
				request.Kind == SessionRecapMomentKind.FinalCrew || request.Kind == SessionRecapMomentKind.ArenaWinner;
			if (generation != captureGeneration || (RecoveryMeteorLasso.Active && !ending))
			{
				captureInFlight = false;
				return;
			}
			RenderTexture renderTexture = null;
			bool flag = false;
			PhysicsPlayerController physicsPlayerController = null;
			bool filmBackgroundBodyVisibleLocal = false;
			try
			{
				Camera camera = ResolveSourceCamera();
				Pose pose = default;
				bool flag2 = false;
				if (!(camera != null) || !TryResolveCameraPose(request, camera, out pose))
				{
					return;
				}
				capturedFirstPerson = flag2;
				EnsureCaptureCamera(camera);
				captureCamera.transform.SetPositionAndRotation(pose.position, pose.rotation);
				renderTexture = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
				{
					name = "Session Recap Async Frame",
					antiAliasing = 1,
					useMipMap = false,
					autoGenerateMips = false,
					hideFlags = HideFlags.HideAndDontSave
				};
				if (!renderTexture.Create())
				{
					throw new InvalidOperationException("Photo render target allocation failed.");
				}
				captureCamera.targetTexture = renderTexture;
				physicsPlayerController = ResolveLocalOwnerPlayer();
				if (physicsPlayerController != null)
				{
					filmBackgroundBodyVisibleLocal = physicsPlayerController.FilmBackgroundBodyVisible;
					if (!flag2 && !physicsPlayerController.IsRagdollActive)
					{
						physicsPlayerController.SetFilmBackgroundBodyVisibleLocal(visible: true);
					}
				}
				RenderPhotoCamera();
				RenderTexture pendingTarget = renderTexture;
				AsyncGPUReadback.Request(renderTexture, 0, TextureFormat.RGBA32, (AsyncGPUReadbackRequest readback) =>
				{
					CompleteReadback(request, generation, pendingTarget, readback);
				});
				flag = true;
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("Could not capture a session photo: " + ex.Message, this);
			}
			finally
			{
				if (physicsPlayerController != null)
				{
					physicsPlayerController.SetFilmBackgroundBodyVisibleLocal(filmBackgroundBodyVisibleLocal);
				}
				if (captureCamera != null)
				{
					captureCamera.targetTexture = null;
				}
				if (!flag)
				{
					ReleaseTarget(renderTexture);
					captureInFlight = false;
				}
			}
		}

		private void CompleteReadback(CaptureRequest request, int generation, RenderTexture target, AsyncGPUReadbackRequest readback)
		{
			Texture2D texture2D = null;
			try
			{
				if (!readback.hasError && this != null && (object)instance == this && generation == captureGeneration)
				{
					texture2D = new Texture2D(960, 540, TextureFormat.RGBA32, mipChain: false, linear: false)
					{
						name = $"Recap {request.Kind} {nextPhotoId}",
						hideFlags = HideFlags.HideAndDontSave,
						wrapMode = TextureWrapMode.Clamp,
						filterMode = FilterMode.Bilinear
					};
					texture2D.LoadRawTextureData(readback.GetData<byte>());
					texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: false);
					StorePhoto(request, texture2D);
					texture2D = null;
				}
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("Could not read a session photo: " + ex.Message);
			}
			finally
			{
				if (texture2D != null)
				{
					UnityEngine.Object.Destroy(texture2D);
				}
				ReleaseTarget(target);
				if (this != null && (object)instance == this)
				{
					captureInFlight = false;
				}
			}
		}

		private static void ReleaseTarget(RenderTexture target)
		{
			if (!(target == null))
			{
				target.Release();
				UnityEngine.Object.Destroy(target);
			}
		}

		internal static void WarmUpPhotoPipelineOnce()
		{
			if (!photoPipelineWarmed && Application.isPlaying)
			{
				Camera camera = ResolveSourceCamera();
				if (!(camera == null))
				{
					photoPipelineWarmed = true;
					EnsureInstance();
					instance.RenderWarmUp(camera);
				}
			}
		}

		private void RenderWarmUp(Camera source)
		{
			RenderTexture renderTexture = null;
			Stopwatch stopwatch = Stopwatch.StartNew();
			try
			{
				EnsureCaptureCamera(source);
				captureCamera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
				renderTexture = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
				{
					name = "Session Recap Warm-up Frame",
					antiAliasing = 1,
					useMipMap = false,
					autoGenerateMips = false,
					hideFlags = HideFlags.HideAndDontSave
				};
				if (renderTexture.Create())
				{
					captureCamera.targetTexture = renderTexture;
					RenderPhotoCamera();
					UnityEngine.Debug.Log($"[SessionRecap] Photo camera warmed up behind the loading cover in {stopwatch.Elapsed.TotalMilliseconds:0} ms.");
				}
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("Could not warm up the session photo camera: " + ex.Message, this);
			}
			finally
			{
				if (captureCamera != null)
				{
					captureCamera.targetTexture = null;
				}
				ReleaseTarget(renderTexture);
			}
		}

		private void RenderPhotoCamera()
		{
			ProceduralNatureRenderer[] array = UnityEngine.Object.FindObjectsByType<ProceduralNatureRenderer>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				array[i].DrawCaptureView(captureCamera);
			}
			PreparePhotoVolume();
			captureCamera.Render();
		}

		private void PreparePhotoVolume()
		{
			if (!VolumeManager.instance.isInitialized)
			{
				return;
			}
			UniversalAdditionalCameraData universalAdditionalCameraData = captureCamera.GetUniversalAdditionalCameraData();
			captureCamera.SetVolumeFrameworkUpdateMode(VolumeFrameworkUpdateMode.ViaScripting);
			captureCamera.UpdateVolumeStack();
			if (universalAdditionalCameraData.volumeStack != null)
			{
				MotionBlur component = universalAdditionalCameraData.volumeStack.GetComponent<MotionBlur>();
				DepthOfField component2 = universalAdditionalCameraData.volumeStack.GetComponent<DepthOfField>();
				if (component != null)
				{
					component.active = false;
					component.intensity.value = 0f;
				}
				if (component2 != null)
				{
					component2.active = false;
					component2.mode.value = DepthOfFieldMode.Off;
				}
			}
		}

		private void EnsureCaptureCamera(Camera source)
		{
			if (captureCamera == null)
			{
				GameObject gameObject = new GameObject("Hidden Session Recap Camera")
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				captureCamera = gameObject.AddComponent<Camera>();
			}
			captureCamera.CopyFrom(source);
			captureCamera.enabled = false;
			captureCamera.depth = -100f;
			if (GraphicsSettings.currentRenderPipeline == null)
			{
				captureCamera.stereoTargetEye = StereoTargetEyeMask.None;
			}
			captureCamera.allowMSAA = false;
			captureCamera.allowDynamicResolution = false;
			captureCamera.fieldOfView = 52f;
			captureCamera.aspect = 1.7777778f;
			int num = LayerMask.NameToLayer("OwnerViewmodel");
			if (num >= 0)
			{
				captureCamera.cullingMask &= ~(1 << num);
			}
			int num2 = LayerMask.NameToLayer("OwnerFirstPerson");
			if (num2 >= 0)
			{
				captureCamera.cullingMask &= ~(1 << num2);
			}
			int num3 = LayerMask.NameToLayer("OwnerFirstPersonFeet");
			if (num3 >= 0)
			{
				captureCamera.cullingMask &= ~(1 << num3);
			}
			int num4 = LayerMask.NameToLayer("UI");
			if (num4 >= 0)
			{
				captureCamera.cullingMask &= ~(1 << num4);
			}
			int num5 = LayerMask.NameToLayer("OwnerBodyFilmed");
			if (num5 >= 0)
			{
				captureCamera.cullingMask |= 1 << num5;
			}
			UniversalAdditionalCameraData universalAdditionalCameraData = source.GetUniversalAdditionalCameraData();
			UniversalAdditionalCameraData universalAdditionalCameraData2 = captureCamera.GetUniversalAdditionalCameraData();
			if (universalAdditionalCameraData != null && universalAdditionalCameraData2 != null)
			{
				universalAdditionalCameraData2.renderPostProcessing = universalAdditionalCameraData.renderPostProcessing;
				universalAdditionalCameraData2.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
				universalAdditionalCameraData2.antialiasingQuality = AntialiasingQuality.High;
				universalAdditionalCameraData2.renderShadows = universalAdditionalCameraData.renderShadows;
				universalAdditionalCameraData2.volumeLayerMask = universalAdditionalCameraData.volumeLayerMask;
				universalAdditionalCameraData2.volumeTrigger = ((universalAdditionalCameraData.volumeTrigger != null) ? universalAdditionalCameraData.volumeTrigger : source.transform);
			}
		}

		private bool TryResolveCameraPose(CaptureRequest request, Camera source, out Pose pose)
		{
			PhysicsPlayerController.CopySpawnedPlayers(players);
			List<Vector3> list = new List<Vector3>(4);
			bool flag = IsWorldSubject(request.Kind);
			if (flag && IsFinite(request.Focus))
			{
				list.Add(request.Focus);
			}
			int count = list.Count;
			TryAddPlayerSubject(request.PrimaryClientId, list);
			bool flag2 = list.Count > count;
			TryAddPlayerSubject(request.SecondaryClientId, list);
			if (list.Count == 0 && IsFinite(request.Focus))
			{
				list.Add(request.Focus);
			}
			for (int i = 0; i < players.Count; i++)
			{
				if (list.Count >= 4)
				{
					break;
				}
				PhysicsPlayerController physicsPlayerController = players[i];
				if (!(physicsPlayerController == null) && !physicsPlayerController.IsDeveloperSpectator && physicsPlayerController.OwnerClientId != request.PrimaryClientId && physicsPlayerController.OwnerClientId != request.SecondaryClientId)
				{
					Vector3 vector = physicsPlayerController.transform.position + Vector3.up * 0.85f;
					if ((vector - request.Focus).sqrMagnitude <= 64f)
					{
						list.Add(vector);
					}
				}
			}
			if (list.Count == 0)
			{
				pose = default;
				return false;
			}
			Vector3 zero = Vector3.zero;
			for (int j = 0; j < list.Count; j++)
			{
				zero += list[j];
			}
			zero /= (float)list.Count;
			zero.y += 0.28f;
			float num = 0.75f;
			for (int k = 0; k < list.Count; k++)
			{
				num = Mathf.Max(num, Vector3.Distance(zero, list[k]));
			}
			float f = 0.4537856f;
			float num2 = Mathf.Clamp((num + 0.7f) / Mathf.Sin(f) * 1.12f, 4.4f, 24f);
			float num3 = SharedCameraYaw(request.Kind, request.Focus, request.PrimaryClientId, request.SecondaryClientId, request.Priority);
			float[] array = new float[8] { 145f, -145f, 108f, -108f, 62f, -62f, 24f, -24f };
			float num4 = float.NegativeInfinity;
			pose = default;
			for (int l = 0; l < array.Length; l++)
			{
				float y = num3 + array[l];
				Vector3 vector2 = Quaternion.Euler(0f, y, 0f) * Vector3.back;
				Vector3 vector3 = zero + vector2 * num2 + Vector3.up * Mathf.Clamp(1.15f + num * 0.28f, 1.1f, 2.4f);
				Vector3 vector4 = zero + Vector3.up * Mathf.Clamp(num * 0.08f, 0f, 0.45f);
				if (Physics.CheckSphere(vector3, 0.24f, -5, QueryTriggerInteraction.Ignore) || HayBlocks(vector3, vector4))
				{
					continue;
				}
				Vector3 vector5 = vector4 - vector3;
				if (Physics.Raycast(vector3, vector5.normalized, out var hitInfo, vector5.magnitude, -5, QueryTriggerInteraction.Ignore) && hitInfo.distance < vector5.magnitude - Mathf.Max(0.8f, num * 0.55f))
				{
					continue;
				}
				int num5 = 0;
				bool flag3 = false;
				bool flag4 = !flag2;
				for (int m = 0; m < list.Count; m++)
				{
					Vector3 vector6 = list[m] - vector3;
					bool flag5 = (!Physics.Raycast(vector3, vector6.normalized, out var hitInfo2, vector6.magnitude, -5, QueryTriggerInteraction.Ignore) || hitInfo2.distance >= vector6.magnitude - 0.85f) && !HayBlocks(vector3, list[m]);
					if (flag5)
					{
						num5++;
					}
					if (m == 0)
					{
						flag3 = flag5;
					}
					if (flag2 && m == count)
					{
						flag4 = flag5;
					}
				}
				if (flag3 && flag4)
				{
					float num6 = (float)num5 * 10f - (float)l * 0.2f;
					if (!(num6 <= num4))
					{
						num4 = num6;
						capturedVisiblePlayers = Mathf.Max(0, num5 - (flag ? 1 : 0));
						pose = new Pose(vector3, Quaternion.LookRotation(vector5.normalized, Vector3.up));
					}
				}
			}
			if (!float.IsNegativeInfinity(num4))
			{
				return true;
			}
			pose = default;
			return false;
		}

		internal static bool HayBlocks(Vector3 camera, Vector3 target)
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector != null)
			{
				return activeLocalDirector.IsHayBetween(camera, target);
			}
			return false;
		}

		internal static float SharedCameraYaw(SessionRecapMomentKind kind, Vector3 focus, ulong primaryClientId, ulong secondaryClientId, int priority)
		{
			uint hash = 2166136261u;
			Mix((uint)kind);
			Mix((uint)priority);
			Mix((uint)BitConverter.SingleToInt32Bits(focus.x));
			Mix((uint)BitConverter.SingleToInt32Bits(focus.y));
			Mix((uint)BitConverter.SingleToInt32Bits(focus.z));
			Mix((uint)primaryClientId);
			Mix((uint)(primaryClientId >> 32));
			Mix((uint)secondaryClientId);
			Mix((uint)(secondaryClientId >> 32));
			return (float)(hash % 36000) / 100f;
			void Mix(uint value)
			{
				hash ^= value;
				hash *= 16777619u;
			}
		}

		private static bool IsWorldSubject(SessionRecapMomentKind kind)
		{
			if (kind != SessionRecapMomentKind.PigFed && kind != SessionRecapMomentKind.PigKilled && kind != SessionRecapMomentKind.GnomeFound && kind != SessionRecapMomentKind.GnomeThrown && kind != SessionRecapMomentKind.Fire && kind != SessionRecapMomentKind.Conveyor)
			{
				return kind == SessionRecapMomentKind.Sales;
			}
			return true;
		}

		private bool TryResolveFirstPersonPose(CaptureRequest request, Camera source, out Pose pose)
		{
			pose = default;
			PhysicsPlayerController physicsPlayerController = ResolveLocalOwnerPlayer();
			if (physicsPlayerController == null || physicsPlayerController.IsDeveloperSpectator || physicsPlayerController.IsCollapsed || physicsPlayerController.ViewCamera != source || request.PrimaryClientId != physicsPlayerController.OwnerClientId || nextPhotoId % 3 != 0)
			{
				return false;
			}
			if (request.Kind != SessionRecapMomentKind.Hay && request.Kind != SessionRecapMomentKind.PigFed && request.Kind != SessionRecapMomentKind.Sales && request.Kind != SessionRecapMomentKind.RareFind && request.Kind != SessionRecapMomentKind.Package)
			{
				return false;
			}
			Vector3 focus = request.Focus;
			Vector3 vector = source.WorldToViewportPoint(focus);
			if (vector.z < 0.25f || vector.x < 0.12f || vector.x > 0.88f || vector.y < 0.12f || vector.y > 0.88f)
			{
				return false;
			}
			Vector3 vector2 = focus - source.transform.position;
			if (Physics.Raycast(source.transform.position, vector2.normalized, out var hitInfo, vector2.magnitude, -5, QueryTriggerInteraction.Ignore) && hitInfo.distance < vector2.magnitude - 0.65f)
			{
				return false;
			}
			capturedVisiblePlayers = 0;
			PhysicsPlayerController.CopySpawnedPlayers(players);
			foreach (PhysicsPlayerController player in players)
			{
				if (player == null || player == physicsPlayerController || player.IsDeveloperSpectator)
				{
					continue;
				}
				Vector3 vector3 = player.transform.position + Vector3.up;
				Vector3 vector4 = source.WorldToViewportPoint(vector3);
				if (!(vector4.z <= 0f) && !(vector4.x < 0f) && !(vector4.x > 1f) && !(vector4.y < 0f) && !(vector4.y > 1f))
				{
					Vector3 vector5 = vector3 - source.transform.position;
					if (!Physics.Raycast(source.transform.position, vector5.normalized, out var hitInfo2, vector5.magnitude, -5, QueryTriggerInteraction.Ignore) || hitInfo2.distance >= vector5.magnitude - 0.6f)
					{
						capturedVisiblePlayers++;
					}
				}
			}
			pose = new Pose(source.transform.position, source.transform.rotation);
			return true;
		}

		private void TryAddPlayerSubject(ulong clientId, ICollection<Vector3> destination)
		{
			if (clientId == ulong.MaxValue)
			{
				return;
			}
			for (int i = 0; i < players.Count; i++)
			{
				PhysicsPlayerController physicsPlayerController = players[i];
				if (!(physicsPlayerController == null) && physicsPlayerController.OwnerClientId == clientId)
				{
					destination.Add(physicsPlayerController.transform.position + Vector3.up * 0.85f);
					break;
				}
			}
		}

		private static Camera ResolveSourceCamera()
		{
			PhysicsPlayerController physicsPlayerController = ResolveLocalOwnerPlayer();
			if (physicsPlayerController != null && physicsPlayerController.ViewCamera != null)
			{
				return physicsPlayerController.ViewCamera;
			}
			if (Camera.main != null)
			{
				return Camera.main;
			}
			Camera[] allCameras = Camera.allCameras;
			for (int i = 0; i < allCameras.Length; i++)
			{
				if (allCameras[i] != null && allCameras[i].cameraType == CameraType.Game)
				{
					return allCameras[i];
				}
			}
			return null;
		}

		private static PhysicsPlayerController ResolveLocalOwnerPlayer()
		{
			List<PhysicsPlayerController> list = new List<PhysicsPlayerController>(8);
			PhysicsPlayerController.CopySpawnedPlayers(list);
			for (int i = 0; i < list.Count; i++)
			{
				if (list[i] != null && list[i].IsOwner)
				{
					return list[i];
				}
			}
			return null;
		}

		private void StorePhoto(CaptureRequest request, Texture2D texture)
		{
			if (texture == null)
			{
				return;
			}
			double weight = 1.0 + (double)request.Priority / 25.0 + (double)Math.Min(6, capturedVisiblePlayers) * 2.0;
			double num = DeterministicRetentionKey(request, weight);
			if (photos.Count >= 50)
			{
				Photo photo = photos[0];
				foreach (Photo photo2 in photos)
				{
					if (photo2.RetentionKey < photo.RetentionKey)
					{
						photo = photo2;
					}
				}
				if (num <= photo.RetentionKey)
				{
					ReleaseOwned(texture);
					return;
				}
				RemovePhoto(photo);
			}
			photos.Add(new Photo
			{
				Id = nextPhotoId++,
				Kind = request.Kind,
				Priority = request.Priority,
				CapturedAt = Time.unscaledTime,
				Texture = texture,
				PrimaryClientId = request.PrimaryClientId,
				SecondaryClientId = request.SecondaryClientId,
				VisiblePlayers = capturedVisiblePlayers,
				FirstPerson = capturedFirstPerson,
				RetentionKey = num
			});
		}

		private static double DeterministicRetentionKey(CaptureRequest request, double weight)
		{
			double num = SharedCameraYaw(request.Kind, request.Focus, request.PrimaryClientId, request.SecondaryClientId, request.Priority);
			return Math.Pow(Math.Max(double.Epsilon, (num + 0.5) / 360.5), 1.0 / weight);
		}

		private void RemovePhoto(Photo photo)
		{
			if (photo != null)
			{
				photos.Remove(photo);
				if (photo.Texture != null)
				{
					ReleaseOwned(photo.Texture);
				}
			}
		}

		private void ClearPhotos()
		{
			for (int i = 0; i < photos.Count; i++)
			{
				if (photos[i]?.Texture != null)
				{
					ReleaseOwned(photos[i].Texture);
				}
			}
			photos.Clear();
			lastRequestAt.Clear();
			nextPhotoId = 1;
		}

		private IEnumerator SaveRollRoutine()
		{
			int generation = captureGeneration;
			Photo[] exportPhotos = photos.ToArray();
			string folder;
			try
			{
				folder = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "SessionRecaps", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
				Directory.CreateDirectory(folder);
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("Could not prepare the session recap export folder: " + ex.Message, this);
				yield break;
			}
			for (int index = 0; index < exportPhotos.Length; index++)
			{
				if (generation != captureGeneration)
				{
					break;
				}
				Photo photo = exportPhotos[index];
				if (!(photo?.Texture == null))
				{
					try
					{
						byte[] bytes = photo.Texture.EncodeToPNG();
						File.WriteAllBytes(Path.Combine(folder, $"{index + 1:00}_{photo.Kind}.png"), bytes);
					}
					catch (Exception ex2)
					{
						UnityEngine.Debug.LogWarning("Could not save a session recap still: " + ex2.Message, this);
					}
					yield return null;
				}
			}
		}

		private static bool IsRelated(SessionRecapMomentKind available, SessionRecapMomentKind requested)
		{
			switch (requested)
			{
			case SessionRecapMomentKind.Throw:
				return available == SessionRecapMomentKind.GnomeThrown;
			case SessionRecapMomentKind.Gameplay:
			case SessionRecapMomentKind.FinalCrew:
				if (available != SessionRecapMomentKind.OpeningCrew && available != SessionRecapMomentKind.FinalCrew)
				{
					return available == SessionRecapMomentKind.Gameplay;
				}
				return true;
			default:
				return false;
			}
		}

		private static float ResolveKindCooldown(SessionRecapMomentKind kind)
		{
			return kind switch
			{
				SessionRecapMomentKind.Gameplay => 22f, 
				SessionRecapMomentKind.PlayerStack => 24f, 
				SessionRecapMomentKind.TornadoRide => 7f, 
				SessionRecapMomentKind.Throw => 6f, 
				_ => 2f, 
			};
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		private static void ReleaseOwned(UnityEngine.Object value)
		{
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(value);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(value);
			}
		}
	}
}
