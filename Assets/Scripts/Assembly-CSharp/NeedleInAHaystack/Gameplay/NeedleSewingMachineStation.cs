using System.Collections;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class NeedleSewingMachineStation : MonoBehaviour
	{
		private const float ColliderPadding = 0.018f;

		internal const string SupportTableName = "Camp Table";

		[SerializeField]
		private Collider interactionCollider;

		[SerializeField]
		private Transform outlineRoot;

		[SerializeField]
		[Min(0.5f)]
		private float completionSoundSeconds = 5.2f;

		private Coroutine completionSoundRoutine;

		public Collider InteractionCollider
		{
			get
			{
				if (!(interactionCollider != null))
				{
					return GetComponentInChildren<Collider>(includeInactive: true);
				}
				return interactionCollider;
			}
		}

		public Transform OutlineRoot
		{
			get
			{
				if (!(outlineRoot != null))
				{
					return base.transform;
				}
				return outlineRoot;
			}
		}

		public void Configure(Collider collider, Transform visualRoot)
		{
			interactionCollider = collider;
			outlineRoot = ((visualRoot != null) ? visualRoot : base.transform);
			FitSolidCollisionToVisual();
		}

		private void Awake()
		{
			if (!HideWhenUnused())
			{
				FitSolidCollisionToVisual();
			}
		}

		private void Start()
		{
			HideWhenUnused();
		}

		private bool HideWhenUnused()
		{
			if (!Application.isPlaying || !NeedleGameMode.IsGameplayScene(this) || SearchPileModes.IsMeshLevel)
			{
				return false;
			}
			Transform parent = base.transform.parent;
			if (parent != null && parent.name == "Camp Table")
			{
				parent.gameObject.SetActive(value: false);
			}
			base.gameObject.SetActive(value: false);
			return true;
		}

		public static void PlayCompletionAudioAt(Vector3 worldPosition)
		{
			NeedleSewingMachineStation[] array = Object.FindObjectsByType<NeedleSewingMachineStation>(FindObjectsSortMode.None);
			NeedleSewingMachineStation needleSewingMachineStation = null;
			float num = float.PositiveInfinity;
			foreach (NeedleSewingMachineStation needleSewingMachineStation2 in array)
			{
				if (!(needleSewingMachineStation2 == null))
				{
					float sqrMagnitude = (needleSewingMachineStation2.transform.position - worldPosition).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						num = sqrMagnitude;
						needleSewingMachineStation = needleSewingMachineStation2;
					}
				}
			}
			needleSewingMachineStation?.BeginCompletionAudio();
		}

		private void BeginCompletionAudio()
		{
			if (completionSoundRoutine != null)
			{
				StopCoroutine(completionSoundRoutine);
			}
			completionSoundRoutine = StartCoroutine(CompletionAudioRoutine());
		}

		private IEnumerator CompletionAudioRoutine()
		{
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.SewingMachineActive, base.transform, playing: true, 0f);
			yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, completionSoundSeconds));
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.SewingMachineActive, base.transform, playing: false, 0f);
			completionSoundRoutine = null;
		}

		private void OnDisable()
		{
			if (completionSoundRoutine != null)
			{
				StopCoroutine(completionSoundRoutine);
				completionSoundRoutine = null;
			}
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.SewingMachineActive, base.transform, playing: false, 0f);
		}

		public bool FitSolidCollisionToVisual()
		{
			BoxCollider boxCollider = interactionCollider as BoxCollider;
			if (boxCollider == null)
			{
				boxCollider = GetComponent<BoxCollider>();
			}
			if (boxCollider == null)
			{
				return false;
			}
			interactionCollider = boxCollider;
			boxCollider.enabled = true;
			boxCollider.isTrigger = false;
			Renderer[] componentsInChildren = OutlineRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
			bool flag = false;
			Vector3 vector = default;
			Vector3 vector2 = default;
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer == null || renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
				{
					continue;
				}
				Bounds localBounds = renderer.localBounds;
				Vector3 center = localBounds.center;
				Vector3 extents = localBounds.extents;
				for (int j = 0; j < 8; j++)
				{
					Vector3 position = center + Vector3.Scale(extents, new Vector3(((j & 1) == 0) ? (-1f) : 1f, ((j & 2) == 0) ? (-1f) : 1f, ((j & 4) == 0) ? (-1f) : 1f));
					Vector3 vector3 = boxCollider.transform.InverseTransformPoint(renderer.transform.TransformPoint(position));
					if (!flag)
					{
						vector = (vector2 = vector3);
						flag = true;
					}
					else
					{
						vector = Vector3.Min(vector, vector3);
						vector2 = Vector3.Max(vector2, vector3);
					}
				}
			}
			if (!flag)
			{
				return false;
			}
			boxCollider.center = (vector + vector2) * 0.5f;
			boxCollider.size = Vector3.Max(vector2 - vector + Vector3.one * 0.036f, Vector3.one * 0.02f);
			return true;
		}

		private void Reset()
		{
			interactionCollider = GetComponentInChildren<Collider>(includeInactive: true);
			outlineRoot = base.transform;
			FitSolidCollisionToVisual();
		}
	}
}
