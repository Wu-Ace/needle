using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class RoyaleCrateRest : MonoBehaviour
	{
		private const float SettleSeconds = 0.5f;

		private HandheldItem item;

		private Rigidbody body;

		private Vector3 from;

		private Vector3 landing;

		private float startedAt;

		private float duration;

		private float nextSettleAt;

		private Func<Vector3, float> restHeight;

		private Quaternion upright;

		private bool landed;

		private bool released;

		private string kind = "Supply crate";

		internal void Configure(HandheldItem crate, Vector3 landingPoint, float descentSeconds, Func<Vector3, float> surface, string what = null)
		{
			item = crate;
			if (!string.IsNullOrEmpty(what))
			{
				kind = what;
			}
			body = ((crate != null) ? crate.Body : null);
			from = base.transform.position;
			landing = landingPoint;
			duration = Mathf.Max(0.5f, descentSeconds);
			startedAt = Time.time;
			restHeight = surface;
			upright = base.transform.rotation;
			if (body != null)
			{
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
				body.isKinematic = true;
				body.useGravity = false;
			}
		}

		private void FixedUpdate()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsServer)
			{
				return;
			}
			if (item == null || body == null || !item.IsSpawned || item.IsHeld)
			{
				Release();
				return;
			}
			if (!body.isKinematic)
			{
				body.isKinematic = true;
				body.useGravity = false;
			}
			if (!landed)
			{
				float num = Mathf.Clamp01((Time.time - startedAt) / duration);
				body.MovePosition(Vector3.Lerp(from, landing, num));
				body.MoveRotation(upright);
				if (num >= 1f)
				{
					landed = true;
					nextSettleAt = Time.time + 0.5f;
				}
			}
			else if (!(Time.time < nextSettleAt) && restHeight != null)
			{
				nextSettleAt = Time.time + 0.5f;
				Vector3 position = body.position;
				float num2 = restHeight(position);
				if (float.IsFinite(num2) && Mathf.Abs(position.y - num2) > 0.05f)
				{
					body.MovePosition(new Vector3(position.x, num2, position.z));
				}
			}
		}

		private void Release()
		{
			if (!released)
			{
				released = true;
				if (body != null && item != null && item.IsSpawned && !item.IsHeld)
				{
					body.isKinematic = false;
					body.useGravity = true;
				}
				UnityEngine.Object.Destroy(this);
			}
		}
	}
}
