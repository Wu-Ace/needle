using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class ThrownDamageSource : MonoBehaviour, IThrownDamageSource
	{
		[SerializeField]
		private ThrownDamageKind damageKind;

		[SerializeField]
		[Min(0.1f)]
		private float armedSeconds = 1.4f;

		[SerializeField]
		[Min(0f)]
		private float minimumImpactSpeed = 1.25f;

		private uint serverThrowSequence;

		private float serverArmedUntil;

		private Vector3 serverThrowOrigin;

		public ThrownDamageKind DamageKind => damageKind;

		public uint ThrowSequence => serverThrowSequence;

		public void ConfigureServer(ThrownDamageKind kind)
		{
			if (HasServerAuthority())
			{
				damageKind = kind;
			}
		}

		public uint ArmThrownDamageServer()
		{
			return ArmThrownDamageServer(base.transform.position);
		}

		public uint ArmThrownDamageServer(Vector3 throwOrigin)
		{
			return ArmThrownDamageServer(throwOrigin, armedSeconds);
		}

		public uint ArmThrownDamageServer(Vector3 throwOrigin, float seconds)
		{
			if (!HasServerAuthority())
			{
				return 0u;
			}
			serverThrowSequence++;
			if (serverThrowSequence == 0)
			{
				serverThrowSequence = 1u;
			}
			serverThrowOrigin = throwOrigin;
			serverArmedUntil = Time.time + Mathf.Max(0.1f, seconds);
			return serverThrowSequence;
		}

		public void DisarmThrownDamageServer()
		{
			if (HasServerAuthority())
			{
				serverArmedUntil = 0f;
			}
		}

		public bool TryCreateThrownDamageHitServer(float relativeSpeed, Vector3 point, out ThrownDamageHit hit)
		{
			hit = default;
			if (!HasServerAuthority() || serverThrowSequence == 0 || Time.time > serverArmedUntil || relativeSpeed < minimumImpactSpeed)
			{
				return false;
			}
			hit = new ThrownDamageHit(this, serverThrowSequence, damageKind, point, relativeSpeed, serverThrowOrigin);
			return true;
		}

		private static bool HasServerAuthority()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton != null && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return false;
		}
	}
}
