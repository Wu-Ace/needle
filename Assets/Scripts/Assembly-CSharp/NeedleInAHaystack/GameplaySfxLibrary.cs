using System;
using UnityEngine;
using UnityEngine.Audio;

namespace NeedleInAHaystack
{
	[CreateAssetMenu(fileName = "GameplaySfxLibrary", menuName = "Needle in a Haystack/Audio/Gameplay SFX Library")]
	public sealed class GameplaySfxLibrary : ScriptableObject
	{
		private const int MaximumSelectableClipsPerBank = 256;

		[NonSerialized]
		private AudioClip[] duckImpacts;

		[NonSerialized]
		private AudioClip[] duckHandling;

		[NonSerialized]
		private AudioClip[] clawCoinInsert;

		[NonSerialized]
		private AudioClip[] clawButtonPress;

		[NonSerialized]
		private AudioClip[] clawJoystickMove;

		[NonSerialized]
		private AudioClip[] hotbarSwitch;

		[NonSerialized]
		private AudioClip[] guideEquip;

		[NonSerialized]
		private AudioClip[] guideDrop;

		[NonSerialized]
		private AudioClip[] lakeFootsteps;

		[Header("Player footsteps")]
		[Tooltip("Current natural-ground bank: grass, dirt, mud and every other Terrain surface.")]
		[SerializeField]
		private AudioClip[] footNatural = Array.Empty<AudioClip>();

		[Tooltip("Current hard-ground bank: van floors, wood, props and every non-Terrain collider.")]
		[SerializeField]
		private AudioClip[] footHard = Array.Empty<AudioClip>();

		[Tooltip("Legacy fallback retained so older generated content does not become silent.")]
		[SerializeField]
		private AudioClip[] footWalkSoft = Array.Empty<AudioClip>();

		[Tooltip("Legacy fallback retained so older generated content does not become silent.")]
		[SerializeField]
		private AudioClip[] footCrouchHard = Array.Empty<AudioClip>();

		[Tooltip("Legacy grass fallback retained for saves/prefabs authored before the natural bank.")]
		[SerializeField]
		private AudioClip[] footGrass = Array.Empty<AudioClip>();

		[Tooltip("Distant/resonant step variants used for players who are not locally owned.")]
		[SerializeField]
		private AudioClip[] resStepFar = Array.Empty<AudioClip>();

		[Header("Hands")]
		[SerializeField]
		private AudioClip[] handGrab = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] handRelease = Array.Empty<AudioClip>();

		[Header("Physics impacts")]
		[SerializeField]
		private AudioClip[] impactDropFragileIntensity01 = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] impactDropFragileIntensity02 = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] impactWood = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] impactMetal = Array.Empty<AudioClip>();

		[Tooltip("Hay pieces and hay bales use only the supplied WoodItemHitsObject cue.")]
		[SerializeField]
		private AudioClip[] impactHay = Array.Empty<AudioClip>();

		[Tooltip("Hard ragdoll-body contacts. These are never used for resting or walking contacts.")]
		[SerializeField]
		private AudioClip[] bodyImpact = Array.Empty<AudioClip>();

		[Tooltip("Landing injuries. Kept separate from ragdoll contacts so one damaging landing plays one cue.")]
		[SerializeField]
		private AudioClip[] fallDamage = Array.Empty<AudioClip>();

		[Header("World gameplay events")]
		[SerializeField]
		private AudioClip[] hayPickup = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] constructiblePlace = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] cashPaidOut = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] hayGrinderRunning = Array.Empty<AudioClip>();

		[Header("Transactions and tools")]
		[SerializeField]
		private AudioClip[] purchaseAccepted = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] purchaseDenied = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] upgrade = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] bucketDeposit = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] bucketEmpty = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] conveyorSnap = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] conveyorRemove = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] gambleTick = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] gambleResult = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] radioSwitch = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] detectorPing = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] magnetEngage = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] revive = Array.Empty<AudioClip>();

		[Header("Buried finds and discoveries")]
		[SerializeField]
		private AudioClip[] buriedFindReveal = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] packageUnwrap = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] gnomeDisplay = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] plungerStick = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] plungerRemove = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] bowlingImpact = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] bowlingWhoosh = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] rareReveal = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] needleReveal = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] needleLoss = Array.Empty<AudioClip>();

		[Header("Weather and ambience")]
		[SerializeField]
		private AudioClip[] stormWind = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] stormRumble = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] tornadoRumble = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] tornadoAlarm = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] campfireAmbience = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] vanAmbience = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] conveyorAmbience = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] birdSnatch = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] hayCombine = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] toolFull = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] toolHayContact = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] wheelbarrowRoll = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] wheelbarrowCreak = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] wheelbarrowCreakLoaded = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] wheelbarrowCargoSettle = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] wheelbarrowTipRelease = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] vanLeverClunk = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] campfireHaySizzle = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] campfirePop = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] stormRattle = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] windLiftOff = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] rainWetStep = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] rainSplash = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] marketFabricRustle = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] forestAmbience = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] marketAmbience = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] machineAmbience = Array.Empty<AudioClip>();

		[Header("Filtered event additions")]
		[Tooltip("GnomeDiscovered and GnomeFound intentionally share one non-repeating bank.")]
		[SerializeField]
		private AudioClip[] gnomeDiscovery = Array.Empty<AudioClip>();

		[Tooltip("Reserved for player-on-player stacking; never used as a generic item-drop bank.")]
		[SerializeField]
		private AudioClip[] playerStackMount = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] hayBalePickup = Array.Empty<AudioClip>();

		[Tooltip("A shovel or pitchfork scooping hay off the pile.")]
		[SerializeField]
		private AudioClip[] toolHayScoop = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] radioSwitchOn = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] radioSwitchOff = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] bowlingRoll = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] plungerEquip = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] plungerDrop = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] itemPickup = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] interact = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] magnetPulledImpact = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] metalOnMetalImpact = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] metalItemDrop = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] smallMetalItemDrop = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] tinyObjectDrop = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] pigGrunt = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] pigShredded = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] sewingMachineActive = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] colorCustomizationNavigate = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] colorCustomizationSelect = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] beehiveAmbience = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] throwChargeStart = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] throwChargeBuildup = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] throwMaxTick = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] throwReleaseWhoosh = Array.Empty<AudioClip>();

		[Tooltip("Rare gnome-idle laughs; shuffled by the owning presentation before playback.")]
		[SerializeField]
		private AudioClip[] gnomeLaugh = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] planeFlybyEngine = Array.Empty<AudioClip>();

		[Tooltip("Continuous motor/suction bed while an equipped vacuum is switched on.")]
		[SerializeField]
		private AudioClip[] vacuumRunning = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] explosiveFuse = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] explosion = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] explosiveLight = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] pigDeath = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] snakeAlert = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] snakeAttack = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] snakeDamage = Array.Empty<AudioClip>();

		[Header("Filtered per-variant gain matching")]
		[Tooltip("Conservative runtime gain corrections. Values preserve transients and never edit source samples.")]
		[SerializeField]
		private float[] impactWoodVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] impactMetalVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] hayPickupVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] playerStackMountVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] plungerStickVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] itemPickupVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] metalItemDropVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] pigGruntVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] throwMaxTickVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] throwReleaseWhooshVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] explosionVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] explosiveLightVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] pigDeathVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] snakeAlertVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] snakeAttackVolumeScales = Array.Empty<float>();

		[SerializeField]
		private float[] snakeDamageVolumeScales = Array.Empty<float>();

		[Header("Mixer routing (optional)")]
		[SerializeField]
		private AudioMixerGroup worldOutput;

		[SerializeField]
		private AudioMixerGroup uiOutput;

		[SerializeField]
		private AudioMixerGroup ambienceOutput;

		[SerializeField]
		private AudioMixerSnapshot exteriorSnapshot;

		[SerializeField]
		private AudioMixerSnapshot vanInteriorSnapshot;

		[SerializeField]
		private AudioMixerSnapshot stormSnapshot;

		[SerializeField]
		private AudioMixerSnapshot downedSnapshot;

		[SerializeField]
		private AudioMixerSnapshot needleRevealSnapshot;

		[SerializeField]
		private AudioMixerSnapshot lossCinematicSnapshot;

		[Header("Interface")]
		[SerializeField]
		private AudioClip[] uiHover = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] uiPressed = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioClip[] uiDragBarTick = Array.Empty<AudioClip>();

		[Header("Van console")]
		[SerializeField]
		private AudioClip vanOrderConfirmed;

		[SerializeField]
		private AudioClip vanCartAdd;

		[Header("Equipment")]
		[SerializeField]
		private AudioClip shovelEquip;

		private AudioClip[] rocketLauncherFire;

		private AudioClip[] robotArmMovement;

		private AudioClip[] generatorStartup;

		private AudioClip[] generatorRunning;

		private AudioClip[] hayPresserSteamHiss;

		private AudioClip[] robotVacuumAction;

		private AudioClip[] powerLineConnected;

		private AudioClip[] confettiBurst;

		private AudioClip[] LakeFootsteps => lakeFootsteps ?? (lakeFootsteps = Resources.LoadAll<AudioClip>("Audio/Lake/Footsteps"));

		public bool HasFootstepClips
		{
			get
			{
				if (!(FindClip(footNatural, 0) != null) && !(FindClip(footHard, 0) != null) && !(FindClip(footWalkSoft, 0) != null) && !(FindClip(footCrouchHard, 0) != null) && !(FindClip(footGrass, 0) != null))
				{
					return FindClip(resStepFar, 0) != null;
				}
				return true;
			}
		}

		public bool HasGrabClips => FindClip(handGrab, 0) != null;

		public bool HasReleaseClips => FindClip(handRelease, 0) != null;

		public bool HasImpactClips
		{
			get
			{
				if (!(FindClip(impactWood, 0) != null) && !(FindClip(impactMetal, 0) != null) && !(FindClip(impactHay, 0) != null) && !(FindClip(impactDropFragileIntensity01, 0) != null))
				{
					return FindClip(impactDropFragileIntensity02, 0) != null;
				}
				return true;
			}
		}

		public bool HasUiClips
		{
			get
			{
				if (!(FindClip(uiHover, 0) != null) && !(FindClip(uiPressed, 0) != null) && !(FindClip(uiDragBarTick, 0) != null) && !(FindClip(colorCustomizationNavigate, 0) != null))
				{
					return FindClip(colorCustomizationSelect, 0) != null;
				}
				return true;
			}
		}

		public bool HasVanOrderConfirmed => vanOrderConfirmed != null;

		public bool HasVanCartAdd => vanCartAdd != null;

		public bool HasShovelEquip => shovelEquip != null;

		internal static int EventCount => 109;

		internal AudioMixerGroup WorldOutput => worldOutput;

		internal AudioMixerGroup UiOutput => uiOutput;

		internal AudioMixerGroup AmbienceOutput
		{
			get
			{
				if (!(ambienceOutput != null))
				{
					return worldOutput;
				}
				return ambienceOutput;
			}
		}

		public AudioClip GetLocalFootstep(FootstepSurface surface, bool crouched, byte variant)
		{
			if (surface == FootstepSurface.Water && HasAnyClip(LakeFootsteps))
			{
				return FindClip(LakeFootsteps, variant);
			}
			switch (surface)
			{
			case FootstepSurface.RubberDuck:
				return FindClip(GetEventBank(GameplaySfxEvent.DuckHandling), variant);
			case FootstepSurface.Grass:
			{
				AudioClip audioClip = FindClip(footNatural, variant);
				if (audioClip != null)
				{
					return audioClip;
				}
				AudioClip audioClip2 = FindClip(footGrass, variant);
				if (audioClip2 != null)
				{
					return audioClip2;
				}
				break;
			}
			}
			AudioClip audioClip3 = FindClip(footHard, variant);
			if (audioClip3 != null)
			{
				return audioClip3;
			}
			AudioClip audioClip4 = FindClip(crouched ? footCrouchHard : footWalkSoft, variant);
			if (audioClip4 != null)
			{
				return audioClip4;
			}
			return FindClip(crouched ? footWalkSoft : footCrouchHard, variant);
		}

		public AudioClip GetRemoteFootstep(FootstepSurface surface, bool crouched, byte variant)
		{
			if (surface == FootstepSurface.Water && HasAnyClip(LakeFootsteps))
			{
				return FindClip(LakeFootsteps, variant);
			}
			AudioClip[] clips;
			switch (surface)
			{
			case FootstepSurface.RubberDuck:
				return FindClip(GetEventBank(GameplaySfxEvent.DuckHandling), variant);
			default:
				clips = footHard;
				break;
			case FootstepSurface.Grass:
				clips = footNatural;
				break;
			}
			AudioClip audioClip = FindClip(clips, variant);
			if (audioClip != null)
			{
				return audioClip;
			}
			AudioClip audioClip2 = FindClip(resStepFar, variant);
			if (!(audioClip2 != null))
			{
				return GetLocalFootstep(surface, crouched, variant);
			}
			return audioClip2;
		}

		internal AudioClip[] GetFootstepBank(FootstepSurface surface, bool crouched, bool remoteAndFar)
		{
			if (surface == FootstepSurface.Water && HasAnyClip(LakeFootsteps))
			{
				return LakeFootsteps;
			}
			AudioClip[] array;
			switch (surface)
			{
			case FootstepSurface.RubberDuck:
				return GetEventBank(GameplaySfxEvent.DuckHandling);
			default:
				array = footHard;
				break;
			case FootstepSurface.Grass:
				array = footNatural;
				break;
			}
			AudioClip[] array2 = array;
			if (HasAnyClip(array2))
			{
				return array2;
			}
			if (remoteAndFar && HasAnyClip(resStepFar))
			{
				return resStepFar;
			}
			if (surface == FootstepSurface.Grass && HasAnyClip(footGrass))
			{
				return footGrass;
			}
			if (HasAnyClip(footHard))
			{
				return footHard;
			}
			AudioClip[] array3 = (crouched ? footCrouchHard : footWalkSoft);
			if (HasAnyClip(array3))
			{
				return array3;
			}
			AudioClip[] array4 = (crouched ? footWalkSoft : footCrouchHard);
			if (!HasAnyClip(array4))
			{
				return Array.Empty<AudioClip>();
			}
			return array4;
		}

		public AudioClip GetGrab(byte variant)
		{
			return FindClip(handGrab, variant);
		}

		public AudioClip GetRelease(byte variant)
		{
			return FindClip(handRelease, variant);
		}

		public AudioClip GetVanOrderConfirmed()
		{
			return vanOrderConfirmed;
		}

		public AudioClip GetVanCartAdd()
		{
			return vanCartAdd;
		}

		public AudioClip GetShovelEquip()
		{
			return shovelEquip;
		}

		public AudioClip GetImpact(bool strong, byte variant)
		{
			AudioClip audioClip = FindClip(strong ? impactDropFragileIntensity02 : impactDropFragileIntensity01, variant);
			if (audioClip != null)
			{
				return audioClip;
			}
			return FindClip(strong ? impactDropFragileIntensity01 : impactDropFragileIntensity02, variant);
		}

		internal AudioClip[] GetImpactBank(ImpactSoundMaterial material, bool strong)
		{
			AudioClip[] array = material switch
			{
				ImpactSoundMaterial.Wood => impactWood, 
				ImpactSoundMaterial.Metal => impactMetal, 
				ImpactSoundMaterial.Hay => impactHay, 
				_ => Array.Empty<AudioClip>(), 
			};
			if (HasAnyClip(array))
			{
				return array;
			}
			AudioClip[] array2 = (strong ? impactDropFragileIntensity02 : impactDropFragileIntensity01);
			if (HasAnyClip(array2))
			{
				return array2;
			}
			AudioClip[] array3 = (strong ? impactDropFragileIntensity01 : impactDropFragileIntensity02);
			if (!HasAnyClip(array3))
			{
				return Array.Empty<AudioClip>();
			}
			return array3;
		}

		internal AudioClip[] GetEventBank(GameplaySfxEvent eventType)
		{
			AudioClip[] array;
			switch (eventType)
			{
			case GameplaySfxEvent.ConfettiBurst:
			{
				AudioClip[] array2 = confettiBurst;
				array = ((array2 != null && array2.Length > 0) ? confettiBurst : (confettiBurst = Resources.LoadAll<AudioClip>("Audio/ConfettiBurst")));
				break;
			}
			case GameplaySfxEvent.RobotVacuumAction:
			{
				AudioClip[] array2 = robotVacuumAction;
				array = ((array2 != null && array2.Length > 0) ? robotVacuumAction : (robotVacuumAction = Resources.LoadAll<AudioClip>("FullGameTools/Audio/RobotVacuumAction")));
				break;
			}
			case GameplaySfxEvent.PowerLineConnected:
			{
				AudioClip[] array2 = powerLineConnected;
				array = ((array2 != null && array2.Length > 0) ? powerLineConnected : (powerLineConnected = Resources.LoadAll<AudioClip>("FullGameTools/Audio/PowerLineConnected")));
				break;
			}
			case GameplaySfxEvent.GeneratorStartup:
			{
				AudioClip[] array2 = generatorStartup;
				array = ((array2 != null && array2.Length > 0) ? generatorStartup : (generatorStartup = Resources.LoadAll<AudioClip>("FullGameTools/Audio/GeneratorStartup")));
				break;
			}
			case GameplaySfxEvent.GeneratorRunning:
			{
				AudioClip[] array2 = generatorRunning;
				array = ((array2 != null && array2.Length > 0) ? generatorRunning : (generatorRunning = Resources.LoadAll<AudioClip>("FullGameTools/Audio/GeneratorRunning")));
				break;
			}
			case GameplaySfxEvent.HayPresserSteamHiss:
			{
				AudioClip[] array2 = hayPresserSteamHiss;
				array = ((array2 != null && array2.Length > 0) ? hayPresserSteamHiss : (hayPresserSteamHiss = Resources.LoadAll<AudioClip>("FullGameTools/Audio/HayPresserSteamHiss")));
				break;
			}
			case GameplaySfxEvent.RocketLauncherFire:
			{
				AudioClip[] array2 = rocketLauncherFire;
				array = ((array2 != null && array2.Length > 0) ? rocketLauncherFire : (rocketLauncherFire = Resources.LoadAll<AudioClip>("FullGameTools/Audio/RocketLauncherFire")));
				break;
			}
			case GameplaySfxEvent.RobotArmMovement:
			{
				AudioClip[] array2 = robotArmMovement;
				array = ((array2 != null && array2.Length > 0) ? robotArmMovement : (robotArmMovement = Resources.LoadAll<AudioClip>("FullGameTools/Audio/RobotArmMovement")));
				break;
			}
			case GameplaySfxEvent.DuckImpact:
				array = duckImpacts ?? (duckImpacts = Resources.LoadAll<AudioClip>("Audio/Ducks/Impacts"));
				break;
			case GameplaySfxEvent.DuckHandling:
				array = duckHandling ?? (duckHandling = Resources.LoadAll<AudioClip>("Audio/Ducks/Handling"));
				break;
			case GameplaySfxEvent.ClawCoinInsert:
				array = clawCoinInsert ?? (clawCoinInsert = Resources.LoadAll<AudioClip>("Audio/ClawMachine/Payment"));
				break;
			case GameplaySfxEvent.ClawButtonPress:
				array = clawButtonPress ?? (clawButtonPress = Resources.LoadAll<AudioClip>("Audio/ClawMachine/Button"));
				break;
			case GameplaySfxEvent.ClawJoystickMove:
				array = clawJoystickMove ?? (clawJoystickMove = Resources.LoadAll<AudioClip>("Audio/ClawMachine/Joystick"));
				break;
			case GameplaySfxEvent.HotbarSwitch:
				array = hotbarSwitch ?? (hotbarSwitch = Resources.LoadAll<AudioClip>("Audio/Hotbar/Switch"));
				break;
			case GameplaySfxEvent.GuideEquip:
				array = guideEquip ?? (guideEquip = Resources.LoadAll<AudioClip>("Audio/Guide/Equip"));
				break;
			case GameplaySfxEvent.GuideDrop:
				array = guideDrop ?? (guideDrop = Resources.LoadAll<AudioClip>("Audio/Guide/Drop"));
				break;
			case GameplaySfxEvent.HayPickup:
				array = hayPickup;
				break;
			case GameplaySfxEvent.ConstructiblePlace:
				array = constructiblePlace;
				break;
			case GameplaySfxEvent.CashPaidOut:
				array = cashPaidOut;
				break;
			case GameplaySfxEvent.HayGrinder:
				array = hayGrinderRunning;
				break;
			case GameplaySfxEvent.PurchaseAccepted:
				array = purchaseAccepted;
				break;
			case GameplaySfxEvent.PurchaseDenied:
				array = purchaseDenied;
				break;
			case GameplaySfxEvent.Upgrade:
				array = upgrade;
				break;
			case GameplaySfxEvent.BucketDeposit:
				array = bucketDeposit;
				break;
			case GameplaySfxEvent.BucketEmpty:
				array = bucketEmpty;
				break;
			case GameplaySfxEvent.ConveyorSnap:
				array = conveyorSnap;
				break;
			case GameplaySfxEvent.ConveyorRemove:
				array = conveyorRemove;
				break;
			case GameplaySfxEvent.GambleTick:
				array = gambleTick;
				break;
			case GameplaySfxEvent.GambleResult:
				array = gambleResult;
				break;
			case GameplaySfxEvent.RadioSwitch:
				array = radioSwitch;
				break;
			case GameplaySfxEvent.DetectorPing:
				array = detectorPing;
				break;
			case GameplaySfxEvent.QuotaWarning:
				array = detectorPing;
				break;
			case GameplaySfxEvent.MagnetEngage:
				array = magnetEngage;
				break;
			case GameplaySfxEvent.Revive:
				array = revive;
				break;
			case GameplaySfxEvent.BuriedFindReveal:
				array = buriedFindReveal;
				break;
			case GameplaySfxEvent.PackageUnwrap:
				array = packageUnwrap;
				break;
			case GameplaySfxEvent.GnomeDisplay:
				array = gnomeDisplay;
				break;
			case GameplaySfxEvent.PlungerStick:
				array = plungerStick;
				break;
			case GameplaySfxEvent.PlungerRemove:
				array = plungerRemove;
				break;
			case GameplaySfxEvent.BowlingImpact:
				array = bowlingImpact;
				break;
			case GameplaySfxEvent.BowlingWhoosh:
				array = bowlingWhoosh;
				break;
			case GameplaySfxEvent.RareReveal:
				array = rareReveal;
				break;
			case GameplaySfxEvent.NeedleReveal:
				array = needleReveal;
				break;
			case GameplaySfxEvent.NeedleLoss:
				array = needleLoss;
				break;
			case GameplaySfxEvent.StormWind:
				array = stormWind;
				break;
			case GameplaySfxEvent.StormRumble:
				array = stormRumble;
				break;
			case GameplaySfxEvent.TornadoRumble:
				array = tornadoRumble;
				break;
			case GameplaySfxEvent.TornadoAlarm:
				array = tornadoAlarm;
				break;
			case GameplaySfxEvent.CampfireAmbience:
				array = campfireAmbience;
				break;
			case GameplaySfxEvent.VanAmbience:
				array = vanAmbience;
				break;
			case GameplaySfxEvent.ConveyorAmbience:
				array = conveyorAmbience;
				break;
			case GameplaySfxEvent.BirdSnatch:
				array = birdSnatch;
				break;
			case GameplaySfxEvent.HayCombine:
				array = hayCombine;
				break;
			case GameplaySfxEvent.ToolFull:
				array = toolFull;
				break;
			case GameplaySfxEvent.ToolHayContact:
				array = toolHayContact;
				break;
			case GameplaySfxEvent.WheelbarrowRoll:
				array = wheelbarrowRoll;
				break;
			case GameplaySfxEvent.WheelbarrowCreak:
				array = wheelbarrowCreak;
				break;
			case GameplaySfxEvent.WheelbarrowCreakLoaded:
				array = wheelbarrowCreakLoaded;
				break;
			case GameplaySfxEvent.WheelbarrowCargoSettle:
				array = wheelbarrowCargoSettle;
				break;
			case GameplaySfxEvent.WheelbarrowTipRelease:
				array = wheelbarrowTipRelease;
				break;
			case GameplaySfxEvent.VanLeverClunk:
				array = vanLeverClunk;
				break;
			case GameplaySfxEvent.CampfireHaySizzle:
				array = campfireHaySizzle;
				break;
			case GameplaySfxEvent.CampfirePop:
				array = campfirePop;
				break;
			case GameplaySfxEvent.StormRattle:
				array = stormRattle;
				break;
			case GameplaySfxEvent.WindLiftOff:
				array = windLiftOff;
				break;
			case GameplaySfxEvent.RainWetStep:
				array = rainWetStep;
				break;
			case GameplaySfxEvent.RainSplash:
				array = rainSplash;
				break;
			case GameplaySfxEvent.MarketFabricRustle:
				array = marketFabricRustle;
				break;
			case GameplaySfxEvent.ForestAmbience:
				array = forestAmbience;
				break;
			case GameplaySfxEvent.MarketAmbience:
				array = marketAmbience;
				break;
			case GameplaySfxEvent.MachineAmbience:
				array = machineAmbience;
				break;
			case GameplaySfxEvent.BodyImpact:
				array = bodyImpact;
				break;
			case GameplaySfxEvent.FallDamage:
				array = fallDamage;
				break;
			case GameplaySfxEvent.GnomeDiscovery:
				array = gnomeDiscovery;
				break;
			case GameplaySfxEvent.PlayerStackMount:
				array = playerStackMount;
				break;
			case GameplaySfxEvent.HayBalePickup:
				array = hayBalePickup;
				break;
			case GameplaySfxEvent.ToolHayScoop:
				array = toolHayScoop;
				break;
			case GameplaySfxEvent.RadioSwitchOn:
				array = radioSwitchOn;
				break;
			case GameplaySfxEvent.RadioSwitchOff:
				array = radioSwitchOff;
				break;
			case GameplaySfxEvent.BowlingRoll:
				array = bowlingRoll;
				break;
			case GameplaySfxEvent.PlungerEquip:
				array = plungerEquip;
				break;
			case GameplaySfxEvent.PlungerDrop:
				array = plungerDrop;
				break;
			case GameplaySfxEvent.ItemPickup:
				array = itemPickup;
				break;
			case GameplaySfxEvent.Interact:
				array = interact;
				break;
			case GameplaySfxEvent.MagnetPulledImpact:
				array = magnetPulledImpact;
				break;
			case GameplaySfxEvent.MetalOnMetalImpact:
				array = metalOnMetalImpact;
				break;
			case GameplaySfxEvent.MetalItemDrop:
				array = metalItemDrop;
				break;
			case GameplaySfxEvent.SmallMetalItemDrop:
				array = smallMetalItemDrop;
				break;
			case GameplaySfxEvent.TinyObjectDrop:
				array = tinyObjectDrop;
				break;
			case GameplaySfxEvent.PigGrunt:
				array = pigGrunt;
				break;
			case GameplaySfxEvent.PigShredded:
				array = pigShredded;
				break;
			case GameplaySfxEvent.SewingMachineActive:
				array = sewingMachineActive;
				break;
			case GameplaySfxEvent.ColorCustomizationNavigate:
				array = colorCustomizationNavigate;
				break;
			case GameplaySfxEvent.ColorCustomizationSelect:
				array = colorCustomizationSelect;
				break;
			case GameplaySfxEvent.BeehiveAmbience:
				array = beehiveAmbience;
				break;
			case GameplaySfxEvent.ThrowChargeStart:
				array = throwChargeStart;
				break;
			case GameplaySfxEvent.ThrowChargeBuildup:
				array = throwChargeBuildup;
				break;
			case GameplaySfxEvent.ThrowMaxTick:
				array = throwMaxTick;
				break;
			case GameplaySfxEvent.ThrowReleaseWhoosh:
				array = throwReleaseWhoosh;
				break;
			case GameplaySfxEvent.GnomeLaugh:
				array = gnomeLaugh;
				break;
			case GameplaySfxEvent.PlaneFlybyEngine:
				array = planeFlybyEngine;
				break;
			case GameplaySfxEvent.VacuumRunning:
				array = vacuumRunning;
				break;
			case GameplaySfxEvent.ExplosiveFuse:
				array = explosiveFuse;
				break;
			case GameplaySfxEvent.Explosion:
				array = explosion;
				break;
			case GameplaySfxEvent.ExplosiveLight:
				array = explosiveLight;
				break;
			case GameplaySfxEvent.PigDeath:
				array = pigDeath;
				break;
			case GameplaySfxEvent.SnakeAlert:
				array = snakeAlert;
				break;
			case GameplaySfxEvent.SnakeAttack:
				array = snakeAttack;
				break;
			case GameplaySfxEvent.SnakeDamage:
				array = snakeDamage;
				break;
			default:
				array = Array.Empty<AudioClip>();
				break;
			}
			return array ?? Array.Empty<AudioClip>();
		}

		internal float GetEventVolumeScale(GameplaySfxEvent eventType, int variant)
		{
			return FindScale(eventType switch
			{
				GameplaySfxEvent.HayPickup => hayPickupVolumeScales, 
				GameplaySfxEvent.PlayerStackMount => playerStackMountVolumeScales, 
				GameplaySfxEvent.PlungerStick => plungerStickVolumeScales, 
				GameplaySfxEvent.ItemPickup => itemPickupVolumeScales, 
				GameplaySfxEvent.MetalItemDrop => metalItemDropVolumeScales, 
				GameplaySfxEvent.PigGrunt => pigGruntVolumeScales, 
				GameplaySfxEvent.ThrowMaxTick => throwMaxTickVolumeScales, 
				GameplaySfxEvent.ThrowReleaseWhoosh => throwReleaseWhooshVolumeScales, 
				GameplaySfxEvent.Explosion => explosionVolumeScales, 
				GameplaySfxEvent.ExplosiveLight => explosiveLightVolumeScales, 
				GameplaySfxEvent.PigDeath => pigDeathVolumeScales, 
				GameplaySfxEvent.SnakeAlert => snakeAlertVolumeScales, 
				GameplaySfxEvent.SnakeAttack => snakeAttackVolumeScales, 
				GameplaySfxEvent.SnakeDamage => snakeDamageVolumeScales, 
				_ => Array.Empty<float>(), 
			}, variant);
		}

		internal float GetImpactVolumeScale(ImpactSoundMaterial material, int variant)
		{
			return FindScale(material switch
			{
				ImpactSoundMaterial.Wood => impactWoodVolumeScales, 
				ImpactSoundMaterial.Metal => impactMetalVolumeScales, 
				_ => Array.Empty<float>(), 
			}, variant);
		}

		internal static bool IsValidEvent(GameplaySfxEvent eventType)
		{
			if ((int)eventType >= 0)
			{
				return (int)eventType < EventCount;
			}
			return false;
		}

		internal static bool IsSustainedEvent(GameplaySfxEvent eventType)
		{
			if (eventType != GameplaySfxEvent.GeneratorRunning && eventType != GameplaySfxEvent.StormWind && eventType != GameplaySfxEvent.StormRumble && eventType != GameplaySfxEvent.TornadoRumble && eventType != GameplaySfxEvent.TornadoAlarm && eventType != GameplaySfxEvent.CampfireAmbience && eventType != GameplaySfxEvent.VanAmbience && eventType != GameplaySfxEvent.ConveyorAmbience && eventType != GameplaySfxEvent.WheelbarrowRoll && eventType != GameplaySfxEvent.StormRattle && eventType != GameplaySfxEvent.MarketFabricRustle && eventType != GameplaySfxEvent.ForestAmbience && eventType != GameplaySfxEvent.MarketAmbience && eventType != GameplaySfxEvent.MachineAmbience && eventType != GameplaySfxEvent.SewingMachineActive && eventType != GameplaySfxEvent.BeehiveAmbience && eventType != GameplaySfxEvent.PlaneFlybyEngine && eventType != GameplaySfxEvent.VacuumRunning)
			{
				return eventType == GameplaySfxEvent.ExplosiveFuse;
			}
			return true;
		}

		internal static bool IsUiEvent(GameplaySfxEvent eventType)
		{
			if (eventType != GameplaySfxEvent.QuotaWarning && eventType != GameplaySfxEvent.HotbarSwitch && eventType != GameplaySfxEvent.PurchaseDenied && eventType != GameplaySfxEvent.ColorCustomizationNavigate)
			{
				return eventType == GameplaySfxEvent.ColorCustomizationSelect;
			}
			return true;
		}

		internal static GameplaySfxLibrary ResolveActiveLibrary()
		{
			GameplaySfxLibrary[] array = Resources.FindObjectsOfTypeAll<GameplaySfxLibrary>();
			GameplaySfxLibrary result = null;
			int num = int.MinValue;
			int num2 = 0;
			while (array != null && num2 < array.Length)
			{
				GameplaySfxLibrary gameplaySfxLibrary = array[num2];
				if (!(gameplaySfxLibrary == null))
				{
					int resolutionScore = gameplaySfxLibrary.GetResolutionScore();
					if (resolutionScore > num)
					{
						result = gameplaySfxLibrary;
						num = resolutionScore;
					}
				}
				num2++;
			}
			return result;
		}

		internal AudioMixerSnapshot GetSnapshot(AudioPresentationSnapshot state)
		{
			return state switch
			{
				AudioPresentationSnapshot.Exterior => exteriorSnapshot, 
				AudioPresentationSnapshot.VanInterior => vanInteriorSnapshot, 
				AudioPresentationSnapshot.Storm => stormSnapshot, 
				AudioPresentationSnapshot.Downed => downedSnapshot, 
				AudioPresentationSnapshot.NeedleReveal => needleRevealSnapshot, 
				AudioPresentationSnapshot.LossCinematic => lossCinematicSnapshot, 
				_ => null, 
			};
		}

		internal AudioClip[] GetUiHoverBank()
		{
			return uiHover;
		}

		internal AudioClip[] GetUiPressedBank()
		{
			return uiPressed;
		}

		internal AudioClip[] GetUiDragBarTickBank()
		{
			return uiDragBarTick;
		}

		private static AudioClip FindClip(AudioClip[] clips, int variant)
		{
			if (clips == null || clips.Length == 0)
			{
				return null;
			}
			int num = Mathf.Min(clips.Length, 256);
			int num2 = (variant & 0xFF) % num;
			for (int i = 0; i < num; i++)
			{
				AudioClip audioClip = clips[(num2 + i) % num];
				if (audioClip != null)
				{
					return audioClip;
				}
			}
			return null;
		}

		internal static bool HasAnyClip(AudioClip[] clips)
		{
			return FindClip(clips, 0) != null;
		}

		private int GetResolutionScore()
		{
			int num = 0;
			if (string.Equals(base.name, "GameplaySfxLibrary", StringComparison.Ordinal))
			{
				num += 1000;
			}
			if (string.Equals(base.name, "CritterSfxLibrary", StringComparison.Ordinal))
			{
				num -= 1000;
			}
			if (HasFootstepClips)
			{
				num += 80;
			}
			if (HasImpactClips)
			{
				num += 60;
			}
			if (HasUiClips)
			{
				num += 50;
			}
			if (HasAnyClip(hayPickup))
			{
				num += 40;
			}
			if (HasAnyClip(purchaseAccepted) || HasAnyClip(purchaseDenied))
			{
				num += 20;
			}
			if (HasAnyClip(stormWind) || HasAnyClip(stormRumble))
			{
				num += 20;
			}
			if (worldOutput != null)
			{
				num += 20;
			}
			if (uiOutput != null)
			{
				num += 10;
			}
			if (ambienceOutput != null)
			{
				num += 10;
			}
			return num;
		}

		private static float FindScale(float[] scales, int variant)
		{
			if (scales == null || scales.Length == 0 || variant < 0)
			{
				return 1f;
			}
			float num = scales[variant % scales.Length];
			if (!(num > 0f) || float.IsNaN(num) || float.IsInfinity(num))
			{
				return 1f;
			}
			return num;
		}
	}
}
