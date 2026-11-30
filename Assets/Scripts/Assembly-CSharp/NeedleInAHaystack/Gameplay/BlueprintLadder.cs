using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BlueprintLadder : MonoBehaviour
	{
		private HayInventoryWorldItem machine;

		private static BlueprintLadder localLadder;

		private static PhysicsPlayerController localClimber;

		private static float noRegrabUntil;

		private static bool steppingOntoTop;

		private static readonly HashSet<BlueprintLadder> Active = new HashSet<BlueprintLadder>();

		private static readonly List<(Collider player, Collider step)> ignoredSteps = new List<(Collider, Collider)>();

		private Vector3 Bottom => base.transform.TransformPoint(LadderSpan.LocalBottom((machine != null) ? machine.PlatformSize : Vector3.zero));

		private Vector3 Top => base.transform.TransformPoint(LadderSpan.LocalTop((machine != null) ? machine.PlatformSize : Vector3.zero));

		public void Configure(HayInventoryWorldItem owner)
		{
			machine = owner;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Release();
			localLadder = null;
			localClimber = null;
			noRegrabUntil = 0f;
			steppingOntoTop = false;
			Active.Clear();
		}

		private void OnEnable()
		{
			Active.Add(this);
		}

		internal bool CanEnter(Vector3 position, Vector3 travel)
		{
			Vector3 vector = Top - Bottom;
			float magnitude = vector.magnitude;
			if (magnitude < 0.1f)
			{
				return false;
			}
			Vector3 vector2 = vector / magnitude;
			float num = Vector3.Dot(position - Bottom, vector2);
			Vector3 b = Bottom + vector2 * Mathf.Clamp(num, 0f, magnitude);
			if (Vector3.Distance(position, b) > 0.75f)
			{
				return false;
			}
			float num2 = Vector3.Dot(travel, -base.transform.right);
			if (num >= -0.2f && num < Mathf.Min(2.2f, magnitude * 0.6f))
			{
				return num2 > 0.2f;
			}
			return false;
		}

		private static Vector3 Travel(PhysicsPlayerController player, Vector2 movement)
		{
			Vector3 normalized = Vector3.ProjectOnPlane((player.ViewCamera != null) ? player.ViewCamera.transform.forward : player.transform.forward, Vector3.up).normalized;
			return normalized * movement.y + Vector3.Cross(Vector3.up, normalized) * movement.x;
		}

		public static bool TickOwner(PhysicsPlayerController player, Rigidbody body, Vector2 movement, bool jump)
		{
			if (localClimber != player && player.AcceptGameplayInput && !player.IsCollapsed && !player.IsExternallyDriven && !body.isKinematic && !jump && Time.unscaledTime >= noRegrabUntil && movement.sqrMagnitude > 0.1f)
			{
				Vector3 travel = Travel(player, movement);
				foreach (BlueprintLadder item in Active)
				{
					if (!(item.machine == null) && item.machine.IsSpawned && item.machine.ToolActive && item.CanEnter(body.position, travel))
					{
						localLadder = item;
						localClimber = player;
						steppingOntoTop = false;
						IgnoreClimbSteps(player, item);
						break;
					}
				}
			}
			if (localClimber != player || localLadder == null)
			{
				return false;
			}
			if (!player.AcceptGameplayInput || player.IsCollapsed || body.isKinematic || localLadder.machine == null || !localLadder.machine.IsSpawned || !localLadder.machine.ToolActive || player.IsExternallyDriven)
			{
				Release();
				return false;
			}
			return TickClimbMotion(player, body, movement, jump);
		}

		private static bool TickClimbMotion(PhysicsPlayerController player, Rigidbody body, Vector2 movement, bool jump)
		{
			if (localClimber != player || localLadder == null)
			{
				return false;
			}
			BlueprintLadder blueprintLadder = localLadder;
			Vector3 lhs = Travel(player, movement);
			float num = Vector3.Dot(lhs, -blueprintLadder.transform.right);
			if (jump)
			{
				body.linearVelocity = blueprintLadder.transform.right * 2.8f + Vector3.up * 4.5f;
				Release();
				return true;
			}
			if (!steppingOntoTop && num <= 0.1f)
			{
				Release();
				return false;
			}
			CapsuleCollider component = player.GetComponent<CapsuleCollider>();
			float num2 = ((component != null) ? (player.transform.position.y - component.bounds.min.y) : 1f);
			float num3 = body.position.y - num2;
			if (num >= -0.1f && num3 >= blueprintLadder.Top.y + 0.03f)
			{
				steppingOntoTop = true;
			}
			if (steppingOntoTop)
			{
				Vector3 vector = blueprintLadder.Top - blueprintLadder.transform.right * 1.04f + Vector3.up * (num2 + 0.06f) - body.position;
				if (Vector3.ProjectOnPlane(vector, Vector3.up).magnitude < 0.1f)
				{
					Release();
					return false;
				}
				body.AddForce(-Physics.gravity, ForceMode.Acceleration);
				body.linearVelocity = Vector3.ClampMagnitude(vector * 6f, 2.5f);
				return true;
			}
			if (num < -0.1f && num3 <= blueprintLadder.Bottom.y + 0.1f)
			{
				Release();
				return false;
			}
			float value = Mathf.Clamp(num3, blueprintLadder.Bottom.y, blueprintLadder.Top.y + 0.2f);
			float t = Mathf.InverseLerp(blueprintLadder.Bottom.y, blueprintLadder.Top.y, value);
			Vector3 vector2 = Vector3.ProjectOnPlane(Vector3.Lerp(blueprintLadder.Bottom, blueprintLadder.Top, t) + Vector3.up * num2 - body.position, Vector3.up);
			if (vector2.magnitude > 2.2f || Mathf.Abs(Vector3.Dot(lhs, blueprintLadder.transform.forward)) > 0.65f)
			{
				Release();
				return false;
			}
			body.AddForce(-Physics.gravity, ForceMode.Acceleration);
			Vector3 vector3 = (blueprintLadder.Top - blueprintLadder.Bottom).normalized * (num * 2.6f);
			body.linearVelocity = Vector3.ClampMagnitude(vector2 * 7f, 3.2f) + vector3;
			return true;
		}

		private static void IgnoreClimbSteps(PhysicsPlayerController player, BlueprintLadder ladder)
		{
			foreach (var ignoredStep in ignoredSteps)
			{
				if (ignoredStep.player != null && ignoredStep.step != null)
				{
					Physics.IgnoreCollision(ignoredStep.player, ignoredStep.step, ignore: false);
				}
			}
			ignoredSteps.Clear();
			CapsuleCollider component = player.GetComponent<CapsuleCollider>();
			if (component == null)
			{
				return;
			}
			Collider[] componentsInChildren = ladder.machine.GetComponentsInChildren<Collider>();
			foreach (Collider collider in componentsInChildren)
			{
				if (!collider.isTrigger && collider.enabled && !Physics.GetIgnoreCollision(component, collider))
				{
					Physics.IgnoreCollision(component, collider, ignore: true);
					ignoredSteps.Add((component, collider));
				}
			}
		}

		private static void Release()
		{
			foreach (var ignoredStep in ignoredSteps)
			{
				if (ignoredStep.player != null && ignoredStep.step != null)
				{
					Physics.IgnoreCollision(ignoredStep.player, ignoredStep.step, ignore: false);
				}
			}
			ignoredSteps.Clear();
			localLadder = null;
			localClimber = null;
			steppingOntoTop = false;
			noRegrabUntil = Time.unscaledTime + 0.4f;
		}

		private void OnDisable()
		{
			Active.Remove(this);
			if (localLadder == this)
			{
				Release();
			}
		}
	}
}
