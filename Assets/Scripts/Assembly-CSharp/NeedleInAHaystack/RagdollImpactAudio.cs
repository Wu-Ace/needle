using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class RagdollImpactAudio : MonoBehaviour
	{
		[SerializeField]
		[Min(0.1f)]
		private float minimumNormalSpeed = 3.8f;

		[SerializeField]
		[Min(0.1f)]
		private float fullVolumeNormalSpeed = 11.5f;

		[SerializeField]
		[Min(0.1f)]
		private float minimumImpulse = 2.8f;

		[SerializeField]
		[Min(0.05f)]
		private float sharedImpactCooldown = 0.46f;

		[SerializeField]
		[Min(0f)]
		private float activationSuppression = 0.12f;

		[Header("Authoritative impact damage")]
		[SerializeField]
		[Min(0.1f)]
		private float damageNormalSpeed = 7.5f;

		[SerializeField]
		[Min(0.1f)]
		private float fullDamageNormalSpeed = 18f;

		[SerializeField]
		[Min(0.1f)]
		private float damageImpulse = 5.5f;

		[SerializeField]
		[Min(0.1f)]
		private float damageCooldown = 0.9f;

		[SerializeField]
		[Min(1f)]
		private int minimumImpactDamage = 8;

		[SerializeField]
		[Min(1f)]
		private int maximumImpactDamage = 45;

		[SerializeField]
		[Range(1f, 3f)]
		private float impactDamageCurve = 1.35f;

		private CrewRagdoll ragdoll;

		private PlayerVitals vitals;

		private CannonRagdollHayImpact cannonHayImpact;

		private float nextImpactAt = float.NegativeInfinity;

		private float nextDamageAt = float.NegativeInfinity;

		private bool observedActive;

		private void Awake()
		{
			ragdoll = GetComponent<CrewRagdoll>();
			vitals = GetComponent<PlayerVitals>();
			InstallBoneRelays();
		}

		private void OnEnable()
		{
			InstallBoneRelays();
		}

		private void OnValidate()
		{
			minimumNormalSpeed = Mathf.Max(0.1f, minimumNormalSpeed);
			fullVolumeNormalSpeed = Mathf.Max(minimumNormalSpeed, fullVolumeNormalSpeed);
			minimumImpulse = Mathf.Max(0.1f, minimumImpulse);
			sharedImpactCooldown = Mathf.Max(0.05f, sharedImpactCooldown);
			activationSuppression = Mathf.Max(0f, activationSuppression);
			damageNormalSpeed = Mathf.Max(0.1f, damageNormalSpeed);
			fullDamageNormalSpeed = Mathf.Max(damageNormalSpeed, fullDamageNormalSpeed);
			damageImpulse = Mathf.Max(0.1f, damageImpulse);
			damageCooldown = Mathf.Max(0.1f, damageCooldown);
			minimumImpactDamage = Mathf.Max(1, minimumImpactDamage);
			maximumImpactDamage = Mathf.Max(minimumImpactDamage, maximumImpactDamage);
			impactDamageCurve = Mathf.Clamp(impactDamageCurve, 1f, 3f);
		}

		private void Update()
		{
			if (ragdoll == null)
			{
				ragdoll = GetComponent<CrewRagdoll>();
			}
			if (ragdoll == null || !ragdoll.IsRagdolling)
			{
				observedActive = false;
			}
			else if (!observedActive)
			{
				observedActive = true;
				nextImpactAt = Time.unscaledTime + activationSuppression;
				nextDamageAt = Mathf.Max(nextDamageAt, Time.unscaledTime + activationSuppression);
			}
		}

		internal void ReportBoneCollision(Collision collision)
		{
			if (collision == null || ragdoll == null || !ragdoll.IsRagdolling)
			{
				observedActive = false;
				return;
			}
			if (vitals != null && vitals.IsCannonFlightImmuneServer)
			{
				if (cannonHayImpact == null)
				{
					cannonHayImpact = GetComponent<CannonRagdollHayImpact>();
				}
				cannonHayImpact?.ReportCollision(collision);
			}
			float unscaledTime = Time.unscaledTime;
			if (!observedActive)
			{
				observedActive = true;
				nextImpactAt = unscaledTime + activationSuppression;
				return;
			}
			float num = ResolveStrongestNormalSpeed(collision, out var contactPoint);
			float magnitude = collision.impulse.magnitude;
			ApplyImpactDamageServer(num, magnitude, contactPoint, unscaledTime);
			if (!(unscaledTime < nextImpactAt) && IsMeaningfulHardImpact(num, magnitude, minimumNormalSpeed, minimumImpulse))
			{
				nextImpactAt = unscaledTime + sharedImpactCooldown;
				float t = Mathf.InverseLerp(minimumNormalSpeed, fullVolumeNormalSpeed, num);
				float pitchScale = Mathf.Lerp(0.88f, 0.98f, t);
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.BodyImpact, contactPoint, pitchScale, Mathf.Lerp(0.9f, 1.1f, t));
			}
		}

		private void ApplyImpactDamageServer(float normalSpeed, float impulse, Vector3 contactPoint, float now)
		{
			if (now < nextDamageAt)
			{
				return;
			}
			if (vitals == null)
			{
				vitals = GetComponent<PlayerVitals>();
			}
			if (!(vitals == null) && vitals.IsServer && vitals.IsSpawned && !vitals.IsCannonFlightImmuneServer)
			{
				int num = RagdollImpactDamagePolicy.ResolveDamage(normalSpeed, impulse, damageNormalSpeed, fullDamageNormalSpeed, damageImpulse, minimumImpactDamage, maximumImpactDamage, impactDamageCurve);
				if (num > 0)
				{
					nextDamageAt = now + damageCooldown;
					vitals.ApplyDamageServer(num, contactPoint);
				}
			}
		}

		internal static bool IsMeaningfulHardImpact(float normalSpeed, float impulse, float requiredNormalSpeed, float requiredImpulse)
		{
			if (float.IsFinite(normalSpeed) && float.IsFinite(impulse) && normalSpeed >= Mathf.Max(0f, requiredNormalSpeed))
			{
				return impulse >= Mathf.Max(0f, requiredImpulse);
			}
			return false;
		}

		private void InstallBoneRelays()
		{
			Rigidbody component = GetComponent<Rigidbody>();
			Rigidbody[] componentsInChildren = GetComponentsInChildren<Rigidbody>(includeInactive: true);
			foreach (Rigidbody rigidbody in componentsInChildren)
			{
				if (!(rigidbody == null) && !(rigidbody == component))
				{
					RagdollImpactRelay ragdollImpactRelay = rigidbody.GetComponent<RagdollImpactRelay>();
					if (ragdollImpactRelay == null)
					{
						ragdollImpactRelay = rigidbody.gameObject.AddComponent<RagdollImpactRelay>();
					}
					ragdollImpactRelay.Initialize(this);
				}
			}
		}

		internal static float ResolveStrongestNormalSpeed(Collision collision, out Vector3 contactPoint)
		{
			contactPoint = ((collision.collider != null) ? collision.collider.transform.position : Vector3.zero);
			Vector3 relativeVelocity = collision.relativeVelocity;
			if (collision.contactCount <= 0)
			{
				return relativeVelocity.magnitude;
			}
			float num = 0f;
			for (int i = 0; i < collision.contactCount; i++)
			{
				ContactPoint contact = collision.GetContact(i);
				float num2 = Mathf.Abs(Vector3.Dot(relativeVelocity, contact.normal));
				if (!(num2 <= num))
				{
					num = num2;
					contactPoint = contact.point;
				}
			}
			return num;
		}
	}
}
