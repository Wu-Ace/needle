using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack.Prototypes
{
	[RequireComponent(typeof(CharacterController))]
	public sealed class HeightfieldHayPrototypePlayer : MonoBehaviour
	{
		[SerializeField]
		private HeightfieldHayPile pile;

		[SerializeField]
		private float walkSpeed = 4.5f;

		[SerializeField]
		private float sprintSpeed = 7.5f;

		[SerializeField]
		private float jumpSpeed = 5.2f;

		[SerializeField]
		private float lookSensitivity = 0.08f;

		private CharacterController body;

		private Camera view;

		private float pitch;

		private float verticalSpeed;

		private float nextHand;

		private float nextFork;

		private float fps;

		private double taken;

		private Transform needle;

		private bool needleFound;

		public void Configure(HeightfieldHayPile target)
		{
			pile = target;
		}

		private void Awake()
		{
			body = GetComponent<CharacterController>();
			body.height = 1.8f;
			body.radius = 0.35f;
			body.center = new Vector3(0f, 0.9f, 0f);
			body.slopeLimit = 60f;
			body.stepOffset = 0.45f;
			GameObject gameObject = new GameObject("Prototype camera");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject.transform.localPosition = new Vector3(0f, 1.65f, 0f);
			view = gameObject.AddComponent<Camera>();
			view.nearClipPlane = 0.05f;
			view.fieldOfView = 75f;
			gameObject.AddComponent<AudioListener>();
			gameObject.tag = "MainCamera";
		}

		private void Start()
		{
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
			System.Random random = new System.Random(11);
			float num = (float)(random.NextDouble() * 3.1415927410125732 * 2.0);
			float num2 = (float)(random.NextDouble() * 5.0);
			Vector3 vector = pile.transform.position + new Vector3(Mathf.Cos(num) * num2, 0f, Mathf.Sin(num) * num2);
			float num3 = pile.SampleHeightWorld(vector);
			vector.y = pile.transform.position.y + Mathf.Max(0.25f, num3 * 0.35f);
			needle = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
			needle.name = "Prototype needle";
			UnityEngine.Object.Destroy(needle.GetComponent<Collider>());
			needle.localScale = new Vector3(0.03f, 0.18f, 0.03f);
			needle.SetPositionAndRotation(vector, Quaternion.Euler(80f, num * 57.29578f, 0f));
			needle.GetComponent<Renderer>().material.color = new Color(0.75f, 0.78f, 0.82f);
			needle.gameObject.SetActive(value: false);
		}

		private void Update()
		{
			Keyboard current = Keyboard.current;
			Mouse current2 = Mouse.current;
			if (current == null || current2 == null || pile == null)
			{
				return;
			}
			fps = Mathf.Lerp(fps, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.05f);
			if (current.escapeKey.wasPressedThisFrame)
			{
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
			}
			if (current2.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
			{
				Cursor.lockState = CursorLockMode.Locked;
				Cursor.visible = false;
				return;
			}
			Vector2 vector = current2.delta.ReadValue() * lookSensitivity;
			base.transform.Rotate(0f, vector.x, 0f);
			pitch = Mathf.Clamp(pitch - vector.y, -85f, 85f);
			view.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
			Vector3 zero = Vector3.zero;
			if (current.wKey.isPressed)
			{
				zero += base.transform.forward;
			}
			if (current.sKey.isPressed)
			{
				zero -= base.transform.forward;
			}
			if (current.dKey.isPressed)
			{
				zero += base.transform.right;
			}
			if (current.aKey.isPressed)
			{
				zero -= base.transform.right;
			}
			float num = (current.leftShiftKey.isPressed ? sprintSpeed : walkSpeed);
			if (body.isGrounded)
			{
				verticalSpeed = -1f;
				if (current.spaceKey.wasPressedThisFrame)
				{
					verticalSpeed = jumpSpeed;
				}
			}
			else
			{
				verticalSpeed += Physics.gravity.y * Time.deltaTime;
			}
			body.Move((zero.normalized * num + Vector3.up * verticalSpeed) * Time.deltaTime);
			int num2;
			if (Physics.Raycast(view.ViewportPointToRay(new Vector3(0.5f, 0.5f)), out var hitInfo, 60f))
			{
				num2 = (hitInfo.collider.transform.IsChildOf(pile.transform) ? 1 : 0);
				if (num2 != 0 && hitInfo.distance <= 3.2f && current2.leftButton.isPressed && Time.time >= nextHand)
				{
					taken += pile.Take(hitInfo.point, 0.38f, 0.16f);
					nextHand = Time.time + 0.12f;
				}
			}
			else
			{
				num2 = 0;
			}
			if (num2 != 0 && hitInfo.distance <= 3.6f && current2.rightButton.isPressed && Time.time >= nextFork)
			{
				taken += pile.Take(hitInfo.point, 0.85f, 0.45f);
				nextFork = Time.time + 0.35f;
			}
			if (num2 != 0 && current.bKey.wasPressedThisFrame)
			{
				taken += pile.Take(hitInfo.point, 3.2f, 2.6f);
			}
			if (needle != null && !needle.gameObject.activeSelf && pile.SampleHeightWorld(needle.position) <= needle.position.y + 0.05f)
			{
				needle.gameObject.SetActive(value: true);
			}
			if (needle != null && needle.gameObject.activeSelf && !needleFound && (needle.position - base.transform.position).sqrMagnitude < 4f)
			{
				needleFound = true;
			}
		}

		private void OnGUI()
		{
        using var sahurUi = SahurImpactFeedback.OffsetGui();
			GUIStyle gUIStyle = new GUIStyle(GUI.skin.label)
			{
				fontSize = 18
			};
			gUIStyle.normal.textColor = Color.white;
			GUI.Label(new Rect(16f, 12f, 900f, 26f), string.Format("HAY LEFT {0:N0}   taken {1:N0}   {2}   {3:0} fps", pile.HayLeft, taken, pile.IsSettling ? "settling" : "settled", fps), gUIStyle);
			GUI.Label(new Rect(16f, 36f, 900f, 26f), "LMB hand   RMB pitchfork   B bomb   WASD / Shift / Space   Esc frees the mouse", gUIStyle);
			if (needle != null && needle.gameObject.activeSelf)
			{
				GUI.Label(new Rect(16f, 60f, 900f, 26f), needleFound ? "Needle found." : "A needle is showing somewhere.", gUIStyle);
			}
			GUI.Label(new Rect((float)Screen.width * 0.5f - 5f, (float)Screen.height * 0.5f - 12f, 20f, 24f), "+", gUIStyle);
		}
	}
}
