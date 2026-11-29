using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class VanDoorLever : MonoBehaviour
	{
		public enum LeverAction
		{
			None = 0,
			OpenDoors = 1,
			CloseDoors = 2,
			WaitingForCrew = 3,
			FinishJobFirst = 4
		}

		[SerializeField]
		private CampaignVanHub hub;

		[SerializeField]
		private Transform handlePivot;

		[Tooltip("Wall-switch handle tilt while the doors are shut - thrown UP.")]
		[SerializeField]
		private float closedTiltDegrees = -50f;

		[Tooltip("Wall-switch handle tilt while the doors are open - thrown DOWN.")]
		[SerializeField]
		private float openTiltDegrees = -130f;

		[SerializeField]
		[Min(0.5f)]
		private float interactRange = 4.5f;

		[Header("Mechanical feedback")]
		[SerializeField]
		[Range(1f, 14f)]
		private float overshootDegrees = 7f;

		[SerializeField]
		[Min(90f)]
		private float throwSpeedDegreesPerSecond = 300f;

		[SerializeField]
		[Min(45f)]
		private float settleSpeedDegreesPerSecond = 150f;

		[SerializeField]
		private Renderer stateIndicator;

		[SerializeField]
		private Color readyIndicatorColor = new Color(0.24f, 0.82f, 0.28f, 1f);

		[SerializeField]
		private Color lockedOpenIndicatorColor = new Color(1f, 0.48f, 0.08f, 1f);

		[SerializeField]
		private Color idleIndicatorColor = new Color(0.12f, 0.14f, 0.12f, 1f);

		private static readonly RaycastHit[] AimHits = new RaycastHit[16];

		private float currentTilt;

		private float overshootTarget;

		private bool overshooting;

		private bool leverStatePrimed;

		private bool lastDoorsShut;

		private MaterialPropertyBlock indicatorProperties;

		public static VanDoorLever Active { get; private set; }

		public bool IsLockedOpen { get; private set; }

		public CampaignVanHub Hub => hub;

		public void Configure(CampaignVanHub configuredHub, Transform configuredPivot)
		{
			hub = configuredHub;
			handlePivot = configuredPivot;
		}

		private void Awake()
		{
			if (hub == null)
			{
				hub = GetComponentInParent<CampaignVanHub>();
			}
			if (stateIndicator == null)
			{
				stateIndicator = FindNamedRenderer(base.transform, "Lever Indicator", "Indicator", "Lever Knob");
			}
			currentTilt = closedTiltDegrees;
			Active = this;
		}

		private void OnDestroy()
		{
			if (Active == this)
			{
				Active = null;
			}
		}

		private void Update()
		{
			if (!(handlePivot == null))
			{
				bool flag = hub == null || hub.Phase == VanDeparturePhase.ParkedClosed || hub.Phase == VanDeparturePhase.ClosingDoors || hub.Phase == VanDeparturePhase.LoadingNextJob || hub.Phase == VanDeparturePhase.ArrivedClosed;
				float num = (flag ? closedTiltDegrees : openTiltDegrees);
				if (!leverStatePrimed)
				{
					leverStatePrimed = true;
					lastDoorsShut = flag;
					currentTilt = num;
				}
				else if (flag != lastDoorsShut)
				{
					lastDoorsShut = flag;
					float num2 = Mathf.Sign(Mathf.DeltaAngle(currentTilt, num));
					overshootTarget = num + num2 * overshootDegrees;
					overshooting = true;
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.VanLeverClunk, base.transform);
				}
				float target = (overshooting ? overshootTarget : num);
				float num3 = (overshooting ? throwSpeedDegreesPerSecond : settleSpeedDegreesPerSecond);
				currentTilt = Mathf.MoveTowardsAngle(currentTilt, target, num3 * Time.deltaTime);
				if (overshooting && Mathf.Abs(Mathf.DeltaAngle(currentTilt, overshootTarget)) <= 0.35f)
				{
					overshooting = false;
				}
				handlePivot.localRotation = Quaternion.Euler(currentTilt, 0f, 0f);
				LeverAction leverAction = ResolveLocalAction();
				IsLockedOpen = !flag && leverAction == LeverAction.None;
				ApplyIndicator(leverAction, IsLockedOpen);
			}
		}

		public LeverAction ResolveLocalAction()
		{
			if (hub == null || !hub.IsSpawned)
			{
				return LeverAction.None;
			}
			if (hub.CanLocalPullLeverClose)
			{
				if (!hub.IsEveryoneAboard)
				{
					return LeverAction.WaitingForCrew;
				}
				return LeverAction.CloseDoors;
			}
			if (!hub.CanLocalPullLeverOpen)
			{
				return LeverAction.None;
			}
			return LeverAction.OpenDoors;
		}

		public bool TryUseOwner()
		{
			switch (ResolveLocalAction())
			{
			case LeverAction.OpenDoors:
				return hub.TryRequestLeverOpenOwner();
			case LeverAction.CloseDoors:
			case LeverAction.WaitingForCrew:
				return hub.TryRequestLeverCloseOwner();
			default:
				return false;
			}
		}

		public static bool TryHandleAimedLeverOwner(PhysicsPlayerController player)
		{
			VanDoorLever vanDoorLever = FindAimedLeverOwner(player);
			if (vanDoorLever != null)
			{
				return vanDoorLever.TryUseOwner();
			}
			return false;
		}

		public static VanDoorLever FindAimedLeverOwner(PhysicsPlayerController player)
		{
			VanDoorLever vanDoorLever = Active;
			if (vanDoorLever == null && CampaignVanHub.Active != null)
			{
				vanDoorLever = CampaignVanHub.Active.GetComponentInChildren<VanDoorLever>(includeInactive: true);
			}
			if (vanDoorLever == null || player == null || !player.IsOwner || !player.AcceptGameplayInput || player.ViewCamera == null)
			{
				return null;
			}
			Transform transform = player.ViewCamera.transform;
			int num = Physics.RaycastNonAlloc(new Ray(transform.position, transform.forward), AimHits, vanDoorLever.interactRange, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			Collider collider = null;
			for (int i = 0; i < num; i++)
			{
				Collider collider2 = AimHits[i].collider;
				if (!(collider2 == null) && !collider2.transform.IsChildOf(player.transform) && !(AimHits[i].distance >= num2))
				{
					num2 = AimHits[i].distance;
					collider = collider2;
				}
			}
			if (!(collider != null) || !collider.transform.IsChildOf(vanDoorLever.transform) || vanDoorLever.ResolveLocalAction() == LeverAction.None)
			{
				return null;
			}
			return vanDoorLever;
		}

		private void ApplyIndicator(LeverAction action, bool lockedOpen)
		{
			if (!(stateIndicator == null))
			{
				Color color = (lockedOpen ? lockedOpenIndicatorColor : ((action == LeverAction.OpenDoors || action == LeverAction.CloseDoors) ? readyIndicatorColor : idleIndicatorColor));
				if (indicatorProperties == null)
				{
					indicatorProperties = new MaterialPropertyBlock();
				}
				stateIndicator.GetPropertyBlock(indicatorProperties);
				indicatorProperties.SetColor("_BaseColor", color);
				indicatorProperties.SetColor("_Color", color);
				indicatorProperties.SetColor("_EmissionColor", (lockedOpen || action != LeverAction.None) ? (color * 0.55f) : Color.black);
				stateIndicator.SetPropertyBlock(indicatorProperties);
			}
		}

		private static Renderer FindNamedRenderer(Transform root, params string[] names)
		{
			if (root == null)
			{
				return null;
			}
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < names.Length; i++)
			{
				for (int j = 0; j < componentsInChildren.Length; j++)
				{
					if (string.Equals(componentsInChildren[j].name, names[i], StringComparison.OrdinalIgnoreCase))
					{
						return componentsInChildren[j];
					}
				}
			}
			return null;
		}
	}
}
