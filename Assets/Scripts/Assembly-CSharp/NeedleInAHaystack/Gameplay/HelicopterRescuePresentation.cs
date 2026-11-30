using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(-600)]
	public sealed class HelicopterRescuePresentation : MonoBehaviour
	{
		private HaystackDirector director;

		private HelicopterRescueSettings settings;

		private Transform helicopter;

		private Transform rotor;

		private LineRenderer rope;

		private float objectiveShownAt = -1f;

		private ParticleSystem[] downwash;

		private Transform downwashRoot;

		private Material ropeMaterial;

		private readonly RescueRopePhysics cable = new RescueRopePhysics();

		private GameObject ui;

		private GameObject stage;

		private TMP_Text objective;

		private TMP_Text subtitle;

		private Image objectiveIcon;

		private Image blackout;

		private Image blastFlash;

		private AudioSource radio;

		private AudioSource rotorAudio;

		private const float WorldRotorVolume = 0.767f;

		private const float CinematicRotorVolume = 0.531f;

		private AudioSource tensionMusic;

		private float tensionStartedAt;

		private Camera cinemaCamera;

		private PhysicsPlayerController localPlayer;

		private readonly List<RescueCrewHangMotion> crewMotion = new List<RescueCrewHangMotion>();

		private readonly List<Transform> crewCopies = new List<Transform>();

		private readonly List<int> crewSlots = new List<int>();

		private readonly RescueRopePhysics skyCable = new RescueRopePhysics();

		private LineRenderer skyLine;

		private RescueForestLoop forest;

		private RescueFinaleBlast finale;

		private bool blastBoomPlayed;

		private bool blastRumblePlayed;

		private Vector3 approachStart;

		private bool approachResolved;

		private int spokenLine = -1;

		private float ropeLength;

		private HelicopterRescuePhase previousPhase;

		private bool departureStarted;

		private bool leaving;

		private float leftAt;

		private float leaveRopeLength;

		private float leaveRotorVolume;

		private float leaveMusicVolume;

		private Vector3 leaveFrom;

		private Vector3 leaveTo;

		private Vector3 lastGround;

		private float leaveFromYaw;

		private float leaveToYaw;

		private float lastYaw;

		internal const float LeaveSeconds = 10f;

		internal const float LeaveRopeSeconds = 2.2f;

		private static int activeCinematics;

		private const float ObjectiveTop = 130f;

		private const float ObjectiveWidth = 900f;

		private static bool departurePrewarmed;

		internal const float TensionPeakVolume = 0.8f;

		internal bool IsLeaving => leaving;

		internal Vector3 HelicopterPosition
		{
			get
			{
				if (!(helicopter != null))
				{
					return Vector3.zero;
				}
				return helicopter.position;
			}
		}

		public static bool IsCinematicPlaying => activeCinematics > 0;

		internal void Configure(HaystackDirector owner)
		{
			director = owner;
			settings = owner.RescueSettings;
			if (settings == null || settings.HelicopterPrefab == null)
			{
				return;
			}
			if (!departureStarted)
			{
				StartCoroutine(PrewarmDepartureStage());
			}
			if (settings.TensionMusic != null)
			{
				tensionMusic = base.gameObject.AddComponent<AudioSource>();
				tensionMusic.clip = global::RecoveryAudio.Resolve(settings.TensionMusic);
				tensionMusic.playOnAwake = false;
				tensionMusic.loop = true;
				tensionMusic.spatialBlend = 0f;
				tensionMusic.ignoreListenerPause = true;
				tensionMusic.ignoreListenerVolume = true;
				tensionMusic.priority = 0;
				tensionMusic.volume = 0f;
				tensionStartedAt = Time.unscaledTime;
				tensionMusic.Play();
			}
			helicopter = UnityEngine.Object.Instantiate(settings.HelicopterPrefab, base.transform).transform;
			rotor = helicopter.Find("Main rotor");
			GameObject gameObject = new GameObject("Black rescue rope", typeof(LineRenderer));
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			rope = gameObject.GetComponent<LineRenderer>();
			rope.positionCount = 33;
			rope.useWorldSpace = true;
			LineRenderer lineRenderer = rope;
			float startWidth = (rope.endWidth = 0.055f);
			lineRenderer.startWidth = startWidth;
			rope.numCornerVertices = 2;
			rope.numCapVertices = 2;
			rope.shadowCastingMode = ShadowCastingMode.On;
			rope.receiveShadows = false;
			ropeMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
			ropeMaterial.SetColor("_BaseColor", Color.black);
			rope.sharedMaterial = ropeMaterial;
			LineRenderer lineRenderer2 = rope;
			Color startColor = (rope.endColor = Color.black);
			lineRenderer2.startColor = startColor;
			GameObject gameObject2 = new GameObject("Walkie-talkie comms");
			gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
			radio = gameObject2.AddComponent<AudioSource>();
			radio.spatialBlend = 1f;
			radio.playOnAwake = false;
			radio.minDistance = 1f;
			radio.maxDistance = 18f;
			radio.dopplerLevel = 0f;
			radio.volume = 0.85f;
			radio.ignoreListenerPause = true;
			radio.priority = 0;
			AudioHighPassFilter audioHighPassFilter = gameObject2.AddComponent<AudioHighPassFilter>();
			audioHighPassFilter.cutoffFrequency = settings.RadioHighPass;
			audioHighPassFilter.highpassResonanceQ = 1f;
			gameObject2.AddComponent<AudioDistortionFilter>().distortionLevel = settings.RadioDistortion;
			AudioLowPassFilter audioLowPassFilter = gameObject2.AddComponent<AudioLowPassFilter>();
			audioLowPassFilter.cutoffFrequency = settings.RadioLowPass;
			audioLowPassFilter.lowpassResonanceQ = 1f;
			gameObject2.AddComponent<RescueRadioTreatment>().Configure(radio, settings);
			if (settings.DownwashPrefab != null)
			{
				downwashRoot = UnityEngine.Object.Instantiate(settings.DownwashPrefab, base.transform).transform;
				downwash = downwashRoot.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
				ParticleSystem[] array = downwash;
				for (int i = 0; i < array.Length; i++)
				{
					array[i].Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				}
			}
			if (settings.RotorLoop != null)
			{
				GameObject gameObject3 = new GameObject("Helicopter rotor audio");
				gameObject3.transform.SetParent(base.transform, worldPositionStays: false);
				rotorAudio = gameObject3.AddComponent<AudioSource>();
				rotorAudio.clip = global::RecoveryAudio.Resolve(settings.RotorLoop);
				rotorAudio.loop = true;
				rotorAudio.spatialBlend = 1f;
				rotorAudio.minDistance = 8f;
				rotorAudio.maxDistance = 180f;
				rotorAudio.rolloffMode = AudioRolloffMode.Logarithmic;
				rotorAudio.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.1f, 0.65f), new Keyframe(0.35f, 0.2f), new Keyframe(1f, 0f)));
				rotorAudio.rolloffMode = AudioRolloffMode.Custom;
				rotorAudio.volume = 0f;
				rotorAudio.playOnAwake = false;
			}
			BuildUi();
			ropeLength = settings.HoverHeight + settings.RopeAnchorHeight - 2.6f;
			cable.Reset(owner.Rescue.Ground + Vector3.up * (settings.HoverHeight + settings.RopeAnchorHeight), ropeLength);
		}

		private void BuildUi()
		{
			ui = new GameObject("Rescue objective and radio", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
			ui.transform.SetParent(base.transform, worldPositionStays: false);
			Canvas component = ui.GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.sortingOrder = 240;
			CanvasScaler component2 = ui.GetComponent<CanvasScaler>();
			component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component2.referenceResolution = new Vector2(1920f, 1080f);
			component2.matchWidthOrHeight = 0.5f;
			objective = Label("Rescue objective", 28f, TextAlignmentOptions.Top, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(900f, 110f));
			objective.text = GameLocalization.Text("Get to the helicopter with the needle.");
			objectiveIcon = NewImage("Crew icon");
			MinimalUiIcons.Set(objectiveIcon, "CrewUpgrade");
			HudOutline.Icon(objectiveIcon);
			TMP_Text tMP_Text = objective;
			Color color = (objectiveIcon.color = new Color(1f, 1f, 1f, 0f));
			tMP_Text.color = color;
			subtitle = Label("Radio subtitle", 30f, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(1150f, 110f));
			blastFlash = NewImage("Finale blast flash");
			RectTransform rectTransform = blastFlash.rectTransform;
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			blastFlash.color = Color.clear;
			blackout = NewImage("Departure fade");
			RectTransform rectTransform2 = blackout.rectTransform;
			rectTransform2.anchorMin = Vector2.zero;
			rectTransform2.anchorMax = Vector2.one;
			offsetMin = (rectTransform2.offsetMax = Vector2.zero);
			rectTransform2.offsetMin = offsetMin;
			blackout.color = Color.clear;
		}

		private TMP_Text Label(string name, float size, TextAlignmentOptions alignment, Vector2 anchor, Vector2 offset, Vector2 dimensions)
		{
			GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
			obj.transform.SetParent(ui.transform, worldPositionStays: false);
			TextMeshProUGUI component = obj.GetComponent<TextMeshProUGUI>();
			ProductionCanvasView productionCanvasView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
			component.font = ((productionCanvasView != null) ? productionCanvasView.MainMenuFont : TMP_Settings.defaultFontAsset);
			component.fontSize = size;
			component.color = Color.white;
			component.alignment = alignment;
			component.raycastTarget = false;
			component.textWrappingMode = TextWrappingModes.Normal;
			component.richText = false;
			RectTransform rectTransform = component.rectTransform;
			Vector2 vector = (rectTransform.pivot = anchor);
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = offset;
			rectTransform.sizeDelta = dimensions;
			GameLocalization.KeepOriginal(component);
			PlainTextOutline.ApplyWidthInUnits(component, HudOutline.Stroke, 2.4f);
			return component;
		}

		private Image NewImage(string name)
		{
			GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
			obj.transform.SetParent(ui.transform, worldPositionStays: false);
			Image component = obj.GetComponent<Image>();
			component.raycastTarget = false;
			return component;
		}

		private void Update()
		{
			if (leaving)
			{
				AnimateLeave();
			}
			else
			{
				if (director == null || !director.IsSpawned || helicopter == null || settings == null)
				{
					return;
				}
				HelicopterRescueState rescue = director.Rescue;
				if (departureStarted || rescue.Phase == HelicopterRescuePhase.None)
				{
					return;
				}
				if ((int)rescue.Phase >= 2)
				{
					lastYaw = rescue.Yaw;
					lastGround = rescue.Ground;
				}
				if (tensionMusic != null)
				{
					tensionMusic.volume = MusicVolumePlayback.ResolveStoryVolume(TensionVolume(Time.unscaledTime - tensionStartedAt, 0f));
				}
				bool flag = (int)rescue.Phase >= 2;
				helicopter.gameObject.SetActive(flag);
				if (((rotorAudio != null) & flag) && !rotorAudio.isPlaying)
				{
					rotorAudio.Play();
				}
				double num = director.RescueNow - rescue.StartedAt;
				Vector3 vector = rescue.Ground + Vector3.up * settings.HoverHeight;
				if (rescue.Phase == HelicopterRescuePhase.Approaching)
				{
					if (!approachResolved)
					{
						approachResolved = true;
						WildlifePlayArea wildlifePlayArea = WildlifePlayArea.Capture(director.DomeCenterWorld, 110f);
						Vector3 vector2 = Quaternion.Euler(0f, rescue.Yaw, 0f) * Vector3.back;
						approachStart = wildlifePlayArea.Center + vector2 * (wildlifePlayArea.Radius + 100f);
						approachStart.y = Mathf.Max(vector.y + 45f, director.DomeCenterWorld.y + director.DomeHeight + 35f);
					}
					float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)num / settings.ApproachSeconds));
					vector = Vector3.Lerp(approachStart, vector, t);
				}
				float num2 = (float)(director.RescueNow % 10000.0);
				vector += new Vector3(Mathf.Sin(num2 * 0.63f), Mathf.Sin(num2 * 0.87f) * 0.7f, Mathf.Sin(num2 * 0.48f + 1.1f)) * settings.HoverDrift;
				float num3 = ((rescue.Phase == HelicopterRescuePhase.Approaching) ? (-5f * Mathf.Sin(Mathf.Clamp01((float)num / settings.ApproachSeconds) * MathF.PI)) : 0f);
				helicopter.SetPositionAndRotation(vector, Quaternion.Euler(Mathf.Sin(num2 * 0.57f) * settings.HoverTilt * 0.7f + num3, rescue.Yaw + Mathf.Sin(num2 * 0.31f) * settings.HoverTilt, Mathf.Sin(num2 * 0.71f) * settings.HoverTilt));
				UpdateDownwash(flag && Vector3.ProjectOnPlane(vector - rescue.Ground, Vector3.up).sqrMagnitude < 625f);
				if (rotorAudio != null)
				{
					rotorAudio.transform.position = vector;
					rotorAudio.volume = Mathf.MoveTowards(rotorAudio.volume, flag ? 0.767f : 0f, Time.unscaledDeltaTime * 0.5f);
				}
				AnimateRotor();
				bool flag2 = (int)rescue.Phase >= 3;
				rope.enabled = flag2;
				float num4 = ((rescue.Phase == HelicopterRescuePhase.LoweringRope) ? Mathf.SmoothStep(0f, 1f, (float)num / settings.RopeLowerSeconds) : 1f);
				Vector3 anchor = helicopter.TransformPoint(Vector3.up * settings.RopeAnchorHeight);
				ropeLength = Mathf.Max(0.15f, (settings.HoverHeight + settings.RopeAnchorHeight - 2.6f) * num4);
				if (rescue.Phase != previousPhase)
				{
					cable.Reset(anchor, ropeLength);
					previousPhase = rescue.Phase;
				}
				cable.MaximumSway = settings.HoverRopeSway;
				cable.WindAcceleration = 0.65f;
				cable.Step(anchor, ropeLength, Time.unscaledDeltaTime, director.RescueNow);
				rope.SetPositions(cable.Points);
				bool flag3 = !DevAdminPanel.HideGameplayHud && HelicopterRescuePolicy.ShowsObjective(rescue.Phase, num);
				if (!flag3)
				{
					objectiveShownAt = -1f;
				}
				else if (objectiveShownAt < 0f)
				{
					objectiveShownAt = Time.unscaledTime;
				}
				float a = (flag3 ? GameplayNotificationStack.FadeInAlpha(Time.unscaledTime - objectiveShownAt) : 0f);
				TMP_Text tMP_Text = objective;
				Color color = (objectiveIcon.color = new Color(1f, 1f, 1f, a));
				tMP_Text.color = color;
				objective.gameObject.SetActive(flag3);
				objective.text = GameLocalization.Text("Get to the helicopter with the needle.");
				float num5 = Mathf.Clamp(objective.GetPreferredValues(objective.text, 900f, 0f).x + 4f, 1f, 900f);
				objective.rectTransform.sizeDelta = new Vector2(num5, 110f);
				RectTransform rectTransform = objectiveIcon.rectTransform;
				Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 1f));
				rectTransform.anchorMin = anchorMin;
				rectTransform.pivot = new Vector2(1f, 1f);
				rectTransform.anchoredPosition = new Vector2((0f - num5) * 0.5f - 12f, -132f);
				rectTransform.sizeDelta = new Vector2(34f, 34f);
				objectiveIcon.gameObject.SetActive(objective.gameObject.activeSelf);
				radio.transform.position = director.LocalWalkieSpeakerPosition();
				UpdateRadio((rescue.Phase == HelicopterRescuePhase.Radio) ? director.RescueRadioAge : (-1f));
			}
		}

		internal bool TryFlyAway()
		{
			if (leaving)
			{
				return true;
			}
			if (departureStarted || helicopter == null || !helicopter.gameObject.activeSelf || settings == null)
			{
				return false;
			}
			leaving = true;
			leftAt = Time.unscaledTime;
			leaveFrom = helicopter.position;
			leaveFromYaw = helicopter.eulerAngles.y;
			leaveRopeLength = ((rope != null && rope.enabled) ? ropeLength : 0f);
			leaveRotorVolume = ((rotorAudio != null) ? rotorAudio.volume : 0f);
			leaveMusicVolume = ((tensionMusic != null) ? tensionMusic.volume : 0f);
			WildlifePlayArea wildlifePlayArea = WildlifePlayArea.Capture((director != null) ? director.DomeCenterWorld : lastGround, 110f);
			Vector3 vector = Quaternion.Euler(0f, lastYaw, 0f) * Vector3.back;
			leaveTo = wildlifePlayArea.Center + vector * (wildlifePlayArea.Radius + 160f);
			leaveTo.y = leaveFrom.y + 70f;
			Vector3 forward = Vector3.ProjectOnPlane(leaveTo - leaveFrom, Vector3.up);
			leaveToYaw = ((forward.sqrMagnitude > 0.01f) ? Quaternion.LookRotation(forward).eulerAngles.y : leaveFromYaw);
			if (objective != null)
			{
				objective.gameObject.SetActive(value: false);
			}
			if (objectiveIcon != null)
			{
				objectiveIcon.gameObject.SetActive(value: false);
			}
			if (subtitle != null)
			{
				subtitle.text = string.Empty;
			}
			if (radio != null)
			{
				radio.Stop();
			}
			objectiveShownAt = -1f;
			UpdateDownwash(emit: false);
			return true;
		}

		private void AnimateLeave()
		{
			float num = Time.unscaledTime - leftAt;
			if (num >= 10f || helicopter == null)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			float t = Mathf.Clamp01(num / 2.2f);
			float num2 = Mathf.Clamp01((num - 1.32f) / 8.68f);
			float t2 = num2 * num2 * (3f - 2f * num2);
			float num3 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(num2 * 3f));
			Vector3 position = Vector3.Lerp(leaveFrom, leaveTo, t2);
			position.y += Mathf.Sin(num2 * MathF.PI * 0.5f) * 12f;
			float y = Mathf.LerpAngle(leaveFromYaw, leaveToYaw, num3);
			float x = 9f * Mathf.Sin(Mathf.Clamp01(num2 * 1.4f) * MathF.PI);
			float z = -14f * Mathf.Sin(num3 * MathF.PI) * Mathf.Sign(Mathf.DeltaAngle(leaveFromYaw, leaveToYaw));
			helicopter.SetPositionAndRotation(position, Quaternion.Euler(x, y, z));
			AnimateRotor();
			if (rope != null)
			{
				float num4 = Mathf.Lerp(leaveRopeLength, 0.15f, Mathf.SmoothStep(0f, 1f, t));
				rope.enabled = leaveRopeLength > 0.2f && num4 > 0.2f;
				if (rope.enabled)
				{
					Vector3 anchor = helicopter.TransformPoint(Vector3.up * settings.RopeAnchorHeight);
					cable.Step(anchor, num4, Time.unscaledDeltaTime, Time.unscaledTimeAsDouble);
					rope.SetPositions(cable.Points);
				}
			}
			float num5 = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((num - 3.5f) / 6.5f));
			if (rotorAudio != null)
			{
				rotorAudio.transform.position = position;
				rotorAudio.volume = leaveRotorVolume * num5;
			}
			if (tensionMusic != null)
			{
				tensionMusic.volume = leaveMusicVolume * Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(num / 3f));
			}
		}

		private void UpdateDownwash(bool emit)
		{
			if (downwashRoot == null || downwash == null)
			{
				return;
			}
			downwashRoot.position = director.Rescue.Ground + Vector3.up * 0.12f;
			ParticleSystem[] array = downwash;
			foreach (ParticleSystem particleSystem in array)
			{
				if (emit && !particleSystem.isPlaying)
				{
					particleSystem.Play();
				}
				if (!emit && particleSystem.isEmitting)
				{
					particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
				}
			}
		}

		private void UpdateRadio(float age)
		{
			float pickupDelay = settings.PickupDelay;
			float num = pickupDelay + ((settings.Call != null) ? settings.Call.length : 1.5f);
			float num2 = num + settings.ReplyGap;
			float num3 = num2 + ((settings.Reply != null) ? settings.Reply.length : 0.9f);
			float num4 = num3 + 0.35f;
			int num5 = ((!(age >= pickupDelay) || !(age < num)) ? ((age >= num2 && age < num3) ? 1 : ((age >= num4 && age < settings.RadioSeconds) ? 2 : (-1))) : 0);
			subtitle.text = num5 switch
			{
				2 => AgentSubtitle("We have confirmation on the needle. Sending in recon to get you out of there."), 
				1 => AgentSubtitle(settings.ReplyIncludesConfirmation ? "Affirmative. We have confirmation on the needle. We're sending in recon to get you out of there." : "Affirmative."), 
				0 => AgentSubtitle("Baylor, do you copy?"), 
				_ => string.Empty, 
			};
			if (num5 >= 0 && spokenLine != num5)
			{
				spokenLine = num5;
				AudioClip audioClip = num5 switch
				{
					1 => settings.Reply, 
					0 => settings.Call, 
					_ => settings.Confirmation, 
				};
				if (!(audioClip == null))
				{
					radio.clip = global::RecoveryAudio.Resolve(audioClip);
					radio.time = Mathf.Clamp(age - num5 switch
					{
						1 => num2, 
						0 => pickupDelay, 
						_ => num4, 
					}, 0f, Mathf.Max(0f, audioClip.length - 0.01f));
					radio.Play();
				}
			}
		}

		internal static string AgentSubtitle(string source)
		{
			if (!string.IsNullOrEmpty(source))
			{
				return GameLocalization.Format("Agent: {0}", GameLocalization.Text(source));
			}
			return string.Empty;
		}

		internal Vector3 GripPosition(int slot)
		{
			return cable.At(1f - (float)Mathf.Clamp(slot, 0, 5) * 2.35f / Mathf.Max(1f, ropeLength));
		}

		private void AnimateRotor()
		{
			if (rotor != null)
			{
				rotor.Rotate(Vector3.up, 1550f * Time.unscaledDeltaTime, Space.Self);
			}
		}

		internal void BeginDeparture(string finder, string payload, double completed, double started)
		{
			if (!departureStarted)
			{
				departureStarted = true;
				activeCinematics++;
				UpdateDownwash(emit: false);
				UnityEngine.Object.FindFirstObjectByType<ProductionCanvasHud>()?.PrepareForRescueCinematic();
				StartCoroutine(Departure(finder, payload, completed, started));
			}
		}

		private IEnumerator Departure(string finder, string payload, double completed, double started)
		{
			objective.gameObject.SetActive(value: false);
			objectiveIcon.gameObject.SetActive(value: false);
			subtitle.text = string.Empty;
			localPlayer = NetworkManager.Singleton?.LocalClient?.PlayerObject?.GetComponent<PhysicsPlayerController>();
			while (director != null && director.RescueNow - started < 1.0)
			{
				blackout.color = new Color(0f, 0f, 0f, Mathf.Clamp01((float)(director.RescueNow - started)));
				yield return null;
			}
			if (director == null)
			{
				yield break;
			}
			blackout.color = Color.black;
			localPlayer?.SetFilmModeLocal(active: true);
			yield return null;
			BuildSkyStage();
			radio.spatialBlend = 0f;
			bool departureLinePlayed = false;
			bool dropCued = false;
			while (director != null && director.RescueNow - started < (double)settings.DepartureSeconds)
			{
				float num = (float)(director.RescueNow - started);
				if (!departureLinePlayed && num >= 2.8f)
				{
					departureLinePlayed = true;
					if (settings.DepartureLine != null && num - 2.8f < settings.DepartureLine.length)
					{
						radio.clip = global::RecoveryAudio.Resolve(settings.DepartureLine);
						radio.time = Mathf.Max(0f, num - 2.8f);
						radio.Play();
					}
				}
				subtitle.text = ((settings.DepartureLine != null && num >= 2.8f && num < 2.8f + settings.DepartureLine.length) ? AgentSubtitle("Good job, comrades. Now let's get this needle out of here.") : string.Empty);
				float num2 = Mathf.Clamp01((num - 1.2f) / 1.1f);
				float num3 = Mathf.Clamp01((num - (settings.DepartureSeconds - 1.3f)) / 1.3f);
				bool flag = RescueFinaleBlast.Reached(settings, num);
				bool flag2 = flag && num >= RescueFinaleBlast.BlackAge(settings);
				if (flag)
				{
					num3 = 1f;
					subtitle.text = string.Empty;
					if (radio.isPlaying)
					{
						radio.Stop();
					}
				}
				if (flag && !dropCued)
				{
					dropCued = true;
					CueFinaleDrop(num);
				}
				PlayBlastSounds(num);
				if (tensionMusic != null)
				{
					tensionMusic.volume = MusicVolumePlayback.ResolveStoryVolume(TensionVolume(Time.unscaledTime - tensionStartedAt, flag ? FinaleMusicFade(settings, num) : num3));
				}
				if (rotorAudio != null)
				{
					rotorAudio.volume = 0.531f * (1f - num3);
				}
				blackout.color = new Color(0f, 0f, 0f, flag ? ((float)(flag2 ? 1 : 0)) : Mathf.Max(1f - num2, num3));
				blastFlash.color = new Color(1f, 1f, 1f, flag ? ((float)((!flag2) ? 1 : 0)) : RescueFinaleBlast.ScreenFlash(settings, num));
				AnimateSkyStage(num);
				yield return null;
			}
			subtitle.text = string.Empty;
			bool finale = RescueFinaleBlast.Reached(settings, settings.DepartureSeconds);
			if (!finale)
			{
				blackout.color = Color.black;
				blastFlash.color = Color.clear;
				if (tensionMusic != null)
				{
					tensionMusic.volume = 0f;
					tensionMusic.Stop();
				}
			}
			if (rotorAudio != null)
			{
				rotorAudio.Stop();
			}
			if (radio != null)
			{
				radio.Stop();
			}
			double recapStartsAt = started + (double)settings.DepartureSeconds + (double)HelicopterRescuePolicy.CreditsBlackHold(settings);
			while (director != null && director.RescueNow < recapStartsAt)
			{
				if (finale)
				{
					float num4 = (float)(director.RescueNow - started);
					bool flag3 = num4 >= RescueFinaleBlast.BlackAge(settings);
					blackout.color = new Color(0f, 0f, 0f, flag3 ? 1 : 0);
					blastFlash.color = new Color(1f, 1f, 1f, (!flag3) ? 1 : 0);
					if (tensionMusic != null)
					{
						tensionMusic.volume = MusicVolumePlayback.ResolveStoryVolume(TensionVolume(Time.unscaledTime - tensionStartedAt, FinaleMusicFade(settings, num4)));
					}
				}
				yield return null;
			}
			blackout.color = Color.black;
			blastFlash.color = Color.clear;
			if (tensionMusic != null)
			{
				tensionMusic.volume = 0f;
				tensionMusic.Stop();
			}
			if (director == null)
			{
				yield break;
			}
			if (cinemaCamera != null)
			{
				cinemaCamera.enabled = false;
			}
			NeedleVictoryCinematic.ShowSynchronized(finder, payload, Mathf.Max(0f, (float)(director.RescueNow - recapStartsAt)), fromBlack: true);
			CampaignProgressService.Instance?.UnlockDuckLevelFromVictory();
			SteamLeaderboardService.FindOrCreate()?.RecordModeMetric(director, LeaderboardMetric.NeedleTime, completed);
			if (stage != null)
			{
				Renderer[] componentsInChildren = stage.GetComponentsInChildren<Renderer>();
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
				ParticleSystem[] componentsInChildren2 = stage.GetComponentsInChildren<ParticleSystem>();
				for (int i = 0; i < componentsInChildren2.Length; i++)
				{
					componentsInChildren2[i].Stop();
				}
			}
			ui.SetActive(value: false);
		}

		private IEnumerator PrewarmDepartureStage()
		{
			if (departurePrewarmed)
			{
				yield break;
			}
			yield return null;
			yield return null;
			if (departureStarted || settings == null || settings.HelicopterPrefab == null)
			{
				yield break;
			}
			departurePrewarmed = true;
			GameObject gameObject = new GameObject("Rescue departure prewarm");
			gameObject.transform.position = new Vector3(-8000f, 2000f, -8000f);
			RescueForestLoop rescueForestLoop = null;
			RescueFinaleBlast rescueFinaleBlast = null;
			RenderTexture renderTexture = null;
			try
			{
				rescueForestLoop = new RescueForestLoop(gameObject.transform, settings);
				rescueFinaleBlast = new RescueFinaleBlast(gameObject.transform, settings);
				GameObject obj = UnityEngine.Object.Instantiate(settings.HelicopterPrefab, gameObject.transform);
				obj.transform.localPosition = Vector3.up * settings.HoverHeight;
				MonoBehaviour[] componentsInChildren = obj.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
				GameObject gameObject2 = new GameObject("Prewarm camera", typeof(Camera));
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				Camera component = gameObject2.GetComponent<Camera>();
				Camera main = Camera.main;
				if (main != null)
				{
					component.CopyFrom(main);
				}
				component.enabled = false;
				component.depth = -100f;
				component.clearFlags = CameraClearFlags.Skybox;
				component.nearClipPlane = 0.1f;
				component.farClipPlane = 1000f;
				component.fieldOfView = settings.DepartureFieldOfView;
				gameObject2.transform.localPosition = new Vector3(-24f, settings.HoverHeight, -24f);
				gameObject2.transform.LookAt(gameObject.transform.position + Vector3.up * settings.HoverHeight * 0.6f);
				renderTexture = (component.targetTexture = RenderTexture.GetTemporary(320, 180, 24));
				rescueForestLoop.Sample(settings, 1f);
				component.Render();
				float age = settings.FinaleBlastAt + RescueFinaleBlast.BlastSeconds(settings) * 0.5f;
				rescueFinaleBlast.Sample(settings, age, gameObject2.transform.position);
				component.Render();
				component.targetTexture = null;
			}
			finally
			{
				if (renderTexture != null)
				{
					RenderTexture.ReleaseTemporary(renderTexture);
				}
				rescueFinaleBlast?.Dispose();
				rescueForestLoop?.Dispose();
				UnityEngine.Object.Destroy(gameObject);
			}
		}

		private void BuildSkyStage()
		{
			Vector3 position = new Vector3(8000f, 2000f, 8000f);
			stage = new GameObject("Rescue departure sky stage");
			stage.transform.position = position;
			forest = new RescueForestLoop(stage.transform, settings);
			finale = new RescueFinaleBlast(stage.transform, settings);
			GameObject obj = UnityEngine.Object.Instantiate(settings.HelicopterPrefab, stage.transform);
			obj.transform.localPosition = Vector3.up * settings.HoverHeight;
			obj.name = "Departure helicopter";
			GameObject obj2 = new GameObject("Departure black rope", typeof(LineRenderer));
			obj2.transform.SetParent(stage.transform, worldPositionStays: false);
			LineRenderer component = obj2.GetComponent<LineRenderer>();
			component.sharedMaterial = ropeMaterial;
			component.positionCount = 33;
			skyLine = component;
			component.useWorldSpace = false;
			float startWidth = (component.endWidth = 0.055f);
			component.startWidth = startWidth;
			component.numCornerVertices = 2;
			for (int i = 0; i < 33; i++)
			{
				component.SetPosition(i, Vector3.up * Mathf.Lerp(settings.HoverHeight, 2.6f, (float)i / 32f));
			}
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				int num2 = director.RescueSlot(physicsPlayerController.OwnerClientId);
				if (num2 >= 0)
				{
					GameObject gameObject = new GameObject("Departing crew " + num2);
					gameObject.transform.SetParent(stage.transform, worldPositionStays: false);
					Vector3 localPosition = Vector3.up * (2.6f + (float)num2 * 2.35f - 1.9f) - Vector3.right * 0.24f;
					gameObject.transform.localPosition = localPosition;
					crewMotion.Add(RescueCrewVisual.Copy(physicsPlayerController.transform, gameObject.transform));
					crewCopies.Add(gameObject.transform);
					crewSlots.Add(num2);
				}
			}
			GameObject gameObject2 = new GameObject("Rescue cinematic camera", typeof(Camera), typeof(AudioListener));
			gameObject2.transform.SetParent(stage.transform, worldPositionStays: false);
			cinemaCamera = gameObject2.GetComponent<Camera>();
			if (localPlayer?.ViewCamera != null)
			{
				cinemaCamera.CopyFrom(localPlayer.ViewCamera);
			}
			cinemaCamera.ResetAspect();
			cinemaCamera.enabled = true;
			cinemaCamera.clearFlags = CameraClearFlags.Skybox;
			cinemaCamera.backgroundColor = new Color(0.52f, 0.73f, 0.86f);
			cinemaCamera.nearClipPlane = 0.1f;
			cinemaCamera.farClipPlane = 1000f;
			cinemaCamera.fieldOfView = settings.DepartureFieldOfView;
			cinemaCamera.depth = 100f;
			cinemaCamera.cullingMask = -1;
			gameObject2.AddComponent<RescueCameraEnvironment>().Initialize(localPlayer?.ViewCamera);
			if (rotorAudio != null)
			{
				rotorAudio.spatialBlend = 0f;
				rotorAudio.volume = 0.531f;
				if (!rotorAudio.isPlaying)
				{
					rotorAudio.Play();
				}
			}
			GameObject obj3 = new GameObject("Departure wind", typeof(ParticleSystem));
			obj3.transform.SetParent(stage.transform, worldPositionStays: false);
			obj3.transform.localPosition = new Vector3(-12f, 11f, 0f);
			ParticleSystem component2 = obj3.GetComponent<ParticleSystem>();
			component2.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = component2.main;
			main.startLifetime = 0.7f;
			main.startSpeed = 22f;
			main.startSize = 0.035f;
			main.startColor = new Color(1f, 1f, 1f, 0.2f);
			main.maxParticles = 35;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			ParticleSystem.ShapeModule shape = component2.shape;
			shape.shapeType = ParticleSystemShapeType.Box;
			shape.scale = new Vector3(1f, 18f, 14f);
			shape.rotation = new Vector3(0f, 90f, 0f);
			ParticleSystem.EmissionModule emission = component2.emission;
			emission.rateOverTime = 18f;
			ParticleSystemRenderer component3 = component2.GetComponent<ParticleSystemRenderer>();
			component3.renderMode = ParticleSystemRenderMode.Stretch;
			component3.lengthScale = 2f;
			component3.sharedMaterial = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/RoughParticles");
			component2.Play();
			helicopter.gameObject.SetActive(value: false);
			rope.enabled = false;
		}

		private void AnimateSkyStage(float age)
		{
			if (stage == null || cinemaCamera == null)
			{
				return;
			}
			Transform transform = stage.transform.Find("Departure helicopter");
			Pose pose = RescueDepartureMotion.Helicopter(settings, age);
			transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
			transform.Find("Main rotor")?.Rotate(Vector3.up, 1550f * Time.unscaledDeltaTime, Space.Self);
			float length = RescueDepartureMotion.RopeLength(crewCopies.Count);
			skyCable.MaximumSway = settings.DepartureRopeSway;
			skyCable.WindAcceleration = settings.DepartureWind;
			Vector3 anchor = transform.localPosition + transform.localRotation * Vector3.up * settings.RopeAnchorHeight;
			skyCable.Step(anchor, length, Time.unscaledDeltaTime, age * settings.DepartureMotionSpeed);
			skyLine.SetPositions(skyCable.Points);
			for (int i = 0; i < crewCopies.Count; i++)
			{
				Transform transform2 = crewCopies[i];
				int num = 0;
				for (int j = 0; j < crewSlots.Count; j++)
				{
					if (crewSlots[j] < crewSlots[i])
					{
						num++;
					}
				}
				Pose pose2 = RescueDepartureMotion.RiderBody(settings, skyCable, length, age, num, crewSlots[i], HayHeldPresentationProfiles.RescueRope);
				transform2.SetLocalPositionAndRotation(pose2.position, pose2.rotation);
				crewMotion[i].Sample(Time.unscaledDeltaTime, age, crewSlots[i], settings.CrewLimbMotion, HayHeldPresentationProfiles.RescueRope.ObserverUsesLeftGrip);
			}
			forest?.Sample(settings, age);
			RescueDepartureMotion.ApplyCamera(cinemaCamera, settings, crewCopies.Count, age, cinemaCamera.aspect);
			if (finale != null)
			{
				Vector3 position = RescueDepartureMotion.Camera(settings, crewCopies.Count, RescueFinaleBlast.ContactAge(settings), cinemaCamera.aspect).position;
				finale.Sample(settings, age, position);
				cinemaCamera.transform.localRotation *= RescueFinaleBlast.CameraShake(settings, age);
			}
		}

		private void PlayBlastSounds(float age)
		{
			if (!settings.FinaleExplosion || cinemaCamera == null)
			{
				return;
			}
			float finaleBlastAt = settings.FinaleBlastAt;
			float num = RescueFinaleBlast.ContactAge(settings) - 1.1f;
			if (!blastBoomPlayed && age >= finaleBlastAt)
			{
				blastBoomPlayed = true;
				if (age - finaleBlastAt < 0.5f)
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.Explosion, cinemaCamera.transform.position, 0.55f);
				}
			}
			if (!blastRumblePlayed && age >= num)
			{
				blastRumblePlayed = true;
				if (age - num < 0.5f)
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.Explosion, cinemaCamera.transform.position, 0.4f);
				}
			}
		}

		private void OnDestroy()
		{
			if (tensionMusic != null)
			{
				tensionMusic.Stop();
			}
			forest?.Dispose();
			finale?.Dispose();
			foreach (RescueCrewHangMotion item in crewMotion)
			{
				item.Dispose();
			}
			crewMotion.Clear();
			if (departureStarted)
			{
				activeCinematics = Mathf.Max(0, activeCinematics - 1);
			}
			if (cinemaCamera != null && cinemaCamera.TryGetComponent<AudioListener>(out var component))
			{
				component.enabled = false;
			}
			if (localPlayer != null)
			{
				localPlayer.SetFilmModeLocal(active: false);
			}
			if (ui != null)
			{
				UnityEngine.Object.Destroy(ui);
			}
			if (stage != null)
			{
				UnityEngine.Object.Destroy(stage);
			}
			if (ropeMaterial != null)
			{
				UnityEngine.Object.Destroy(ropeMaterial);
			}
		}

		internal static float FinaleMusicFade(HelicopterRescueSettings settings, float age)
		{
			return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - RescueFinaleBlast.BlackAge(settings)) / Mathf.Max(0.1f, settings.FinaleMusicTailSeconds)));
		}

		private void CueFinaleDrop(float age)
		{
			if (tensionMusic == null || tensionMusic.clip == null)
			{
				return;
			}
			float num = settings.FinaleMusicDropTime - (RescueFinaleBlast.BlackAge(settings) - age);
			if (!(num < 0f) && !(num >= tensionMusic.clip.length))
			{
				tensionMusic.time = num;
				if (!tensionMusic.isPlaying)
				{
					tensionMusic.Play();
				}
			}
		}

		internal static float TensionVolume(float elapsed, float endFade)
		{
			return 0.8f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 2f)) * (1f - Mathf.Clamp01(endFade));
		}
	}
}
