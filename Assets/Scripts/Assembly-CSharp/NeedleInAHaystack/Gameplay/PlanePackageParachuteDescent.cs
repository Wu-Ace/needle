using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class PlanePackageParachuteDescent : MonoBehaviour
	{
		private Rigidbody body;

		private Vector3 target;

		private float startedAt;

		private float duration;

		private float authoredFallSpeed;

		private Quaternion uprightRotation;

		private RigidbodyConstraints originalConstraints;

		private bool configured;

		public void Configure(Vector3 landingTarget, float remainingSeconds)
		{
			body = GetComponent<Rigidbody>();
			target = landingTarget;
			startedAt = Time.time;
			duration = Mathf.Max(0.1f, remainingSeconds);
			if (!(body == null))
			{
				float num = Mathf.Max(0.5f, base.transform.position.y - target.y) / duration;
				float b = CampaignVanStockItem.CalculateParachuteMassMultiplier(body.mass);
				authoredFallSpeed = num / Mathf.Max(0.01f, b);
				uprightRotation = CampaignVanStockItem.CalculateUprightRotation(base.transform.rotation);
				originalConstraints = body.constraints;
				body.constraints = originalConstraints | RigidbodyConstraints.FreezeRotation;
				body.linearVelocity = Vector3.down * num;
				body.angularVelocity = Vector3.zero;
				body.isKinematic = false;
				body.useGravity = true;
				body.WakeUp();
				configured = true;
			}
		}

		private void FixedUpdate()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (configured && !(singleton == null) && singleton.IsServer && !(body == null))
			{
				CampaignVanStockItem.ApplyParachuteDescent(body, authoredFallSpeed, holdUpright: true, uprightRotation);
				if (!(Time.time - startedAt < duration))
				{
					CompleteDescent(snapToTarget: true);
				}
			}
		}

		private void OnCollisionEnter(Collision collision)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (configured && !(singleton == null) && singleton.IsServer && collision != null)
			{
				CompleteDescent(snapToTarget: false);
			}
		}

		private void CompleteDescent(bool snapToTarget)
		{
			configured = false;
			if (body == null)
			{
				Object.Destroy(this);
				return;
			}
			if (snapToTarget)
			{
				base.transform.SetPositionAndRotation(target, Quaternion.Euler(0f, base.transform.eulerAngles.y, 0f));
				body.position = target;
			}
			body.constraints = originalConstraints;
			body.linearVelocity = Vector3.zero;
			body.angularVelocity = Vector3.zero;
			body.isKinematic = false;
			body.useGravity = true;
			GetComponent<BuriedFindItem>()?.ReportStateServer(BuriedFindLifecycle.World, GetComponent<BuriedFindItem>()?.VariantStage ?? 0, 0uL);
			Object.Destroy(this);
		}

		private void OnDestroy()
		{
			if (configured && body != null)
			{
				body.constraints = originalConstraints;
			}
		}
	}
}
