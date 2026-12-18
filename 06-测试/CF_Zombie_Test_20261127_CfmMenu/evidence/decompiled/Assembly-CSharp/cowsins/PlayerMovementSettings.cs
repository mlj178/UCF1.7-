using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

[Serializable]
public class PlayerMovementSettings
{
	[Serializable]
	public class Events
	{
		public UnityEvent OnIdle;

		public UnityEvent OnMoving;

		public UnityEvent OnSprint;

		public UnityEvent OnLand;

		public UnityEvent OnSpawn;

		public UnityEvent OnCrouch;

		public UnityEvent OnStopCrouch;

		public UnityEvent OnSlideStart;

		public UnityEvent OnJump;

		public UnityEvent OnStartWallRun;

		public UnityEvent OnStopWallRun;

		public UnityEvent OnWallBounce;

		public UnityEvent OnStartDash;

		public UnityEvent OnDashing;

		public UnityEvent OnEndDash;

		public UnityEvent OnStartGrapple;

		public UnityEvent OnGrappling;

		public UnityEvent OnGrappleImpacted;

		public UnityEvent OnStopGrapple;

		public UnityEvent OnGrappleEnabled;

		public UnityEvent OnStartClimb;

		public UnityEvent OnClimbing;

		public UnityEvent OnEndClimb;
	}

	[Serializable]
	public enum DirectionalJumpMethod
	{
		None,
		InputBased,
		ForwardMovement
	}

	[Serializable]
	public enum CancelWallRunMethod
	{
		None,
		Timer
	}

	[Serializable]
	public enum DashMethod
	{
		ForwardAlways,
		InputBased,
		Free
	}

	[Serializable]
	public enum GrapplingHookMethod
	{
		Linear,
		Swing,
		Combined
	}

	public enum LadderMovementMode
	{
		WSOnly,
		LookBased,
		Combined
	}

	[Serializable]
	public class Sounds
	{
		public AudioClip jumpSFX;

		public AudioClip landSFX;

		public AudioClip startGrappleSFX;

		public AudioClip grappleImpactSFX;

		public AudioClip startCrouchSFX;

		public AudioClip stopCrouchSFX;

		public AudioClip slideSFX;

		public AudioClip dashSFX;
	}

	[Serializable]
	public class FootstepSoundEntry
	{
		public string layerName;

		public AudioClip[] sounds;

		[HideInInspector]
		public int cachedLayerIndex = -1;
	}

	[Serializable]
	public class FootStepsSounds
	{
		public AudioClip[] defaultStep;

		public List<FootstepSoundEntry> surfaceSounds = new List<FootstepSoundEntry>();
	}

	[Tooltip("This is where the parent of your camera should be attached.")]
	public Transform playerCam;

	[Tooltip("Handles the field of view of the camera.")]
	public CameraFOVManager cameraFOVManager;

	[Tooltip("Displays speed lines effects at certain speed")]
	public bool useSpeedLines;

	[Tooltip("Speed lines particle system.")]
	public ParticleSystem speedLines;

	[Min(0f)]
	[Tooltip("Speed Lines will only be shown above this speed.")]
	public float minSpeedToUseSpeedLines;

	[Range(0.1f, 2f)]
	[Tooltip("Being 1 = default, amount of speed lines displayed.")]
	public float speedLinesAmount = 1f;

	[Tooltip("Enable this to instantly run without needing to press the sprint button down.")]
	public bool autoRun;

	[Tooltip("If false, hold to sprint, and release to stop sprinting.")]
	public bool alternateSprint;

	[Tooltip("If false, hold to crouch, and release to uncrouch.")]
	public bool alternateCrouch;

	[Tooltip("If true: Speed while running backwards = runSpeed.       if false: Speed while running backwards = walkSpeed")]
	public bool canRunBackwards;

	[Tooltip("If true: Speed while running sideways = runSpeed.       if false: Speed while running sideways = walkSpeed")]
	public bool canRunSideways;

	[Tooltip("If true: Speed while shooting = runSpeed.       if false: Speed while shooting = walkSpeed")]
	public bool canRunWhileShooting;

	[Tooltip("Player deceleration from running speed to walking")]
	public float loseSpeedDeceleration;

	[Tooltip("Capacity to gain speed.")]
	public float acceleration = 4500f;

	[Min(0.01f)]
	public float runSpeed;

	[Min(0.01f)]
	public float walkSpeed;

	[Min(0.01f)]
	[Tooltip("Max speed the player can reach. Velocity is clamped by this value.")]
	public float maxSpeedAllowed = 40f;

	[Tooltip("How much control you own while you are not grounded. Being 0 = no control of it, 1 = Full control.")]
	[Range(0f, 1f)]
	public float controlAirborne = 0.5f;

	[Tooltip("Every object with this layer will be detected as ground, so you will be able to walk on it")]
	public LayerMask whatIsGround;

	[Tooltip("Distance from the bottom of the player to detect ground")]
	[Min(0f)]
	public float groundCheckDistance;

	[Range(0f, 89.9f)]
	[Tooltip("Maximum angle to be considered as floor.")]
	public float maxSlopeAngle = 60f;

	[Range(0f, 1f)]
	[Tooltip("Previously named Friction Force Amount (<1.3.6). Controls the snappiness of the character. The higher, the more responsive.")]
	public float controlsResponsiveness = 0.175f;

	[Tooltip("Set to true to enable the player to crouch")]
	public bool allowCrouch;

	[Min(0.01f)]
	public float crouchSpeed;

	[Min(0.01f)]
	public float crouchTransitionSpeed;

	[Tooltip("Distance to detect a roof. If an obstacle is detected within this distance, the player will not be able to uncrouch")]
	public float roofCheckDistance = 3.5f;

	[Tooltip("Turn this on to allow the player to crouch while jumping")]
	public bool allowCrouchWhileJumping;

	[Tooltip("When true, player will be allowed to slide.")]
	public bool allowSliding;

	[Tooltip("Force added on sliding.")]
	public float slideForce = 400f;

	[Tooltip("If true, the player will be able to move while sliding.")]
	public bool allowMoveWhileSliding;

	[Tooltip("If false, the player slides without friction until the slide ends.")]
	public bool applyFrictionForceOnSliding;

	[Range(0f, 1f)]
	[Tooltip("Force applied to counter movement when sliding")]
	public float slideFrictionForceAmount;

	[Tooltip("Duration (seconds) of an automatic slide. Slide will also end when speed drops below stop threshold.")]
	public float slideDuration = 1f;

	[Tooltip("Minimum horizontal speed under which the slide ends.")]
	public float slideStopSpeed = 1.5f;

	[Range(0f, 1f)]
	[Tooltip("Multiplier applied to player steering (input influence) while sliding. 0 = no steering, 1 = full steering")]
	public float slideSteerMultiplier = 0.35f;

	[Tooltip("Duration (in seconds) over which the initial slide boost is applied. Use a small value like 0.08-0.18 for a responsive, non-teleporting start.")]
	public float slideBoostDuration = 0.12f;

	[Tooltip("Enable this if your player can jump.")]
	public bool allowJump;

	[Tooltip("Amount of jumps you can do without touching the ground")]
	[Min(1f)]
	public int maxJumps;

	[Tooltip("Gains jump amounts when wallrunning.")]
	public bool resetJumpsOnWallrun;

	[Tooltip("Gains jump amounts when wallrunning.")]
	public bool resetJumpsOnWallBounce;

	[Tooltip("Gains jump amounts when grapple starts.")]
	public bool resetJumpsOnGrapple;

	[Tooltip("Double jump will reset fall damage, only if your player controller is optable to take fall damage")]
	public bool doubleJumpResetsFallDamage;

	[Tooltip("Method to apply on jumping when the player is not grounded, related to the directional jump")]
	public DirectionalJumpMethod directionalJumpMethod;

	[Tooltip("Force applied on an object in the direction of the directional jump")]
	public float directionalJumpForce;

	[Tooltip("The higher this value is, the higher you will get to jump.")]
	public float jumpForce = 550f;

	[Tooltip(" Allow the player to jump mid-air")]
	public bool canJumpWhileCrouching;

	[Tooltip("Interval between jumping")]
	[Min(0.25f)]
	public float jumpCooldown = 0.25f;

	public bool canCoyote;

	[Range(0f, 0.3f)]
	[Tooltip("Coyote jump allows users to perform more satisfactory and responsive jumps, especially when jumping off surfaces")]
	public float coyoteJumpTime;

	[Tooltip("Maximum Vertical Angle for the camera")]
	[Range(20f, 89.7f)]
	public float maxCameraAngle = 89.7f;

	[Tooltip("Horizontal sensitivity (X Axis)")]
	public float sensitivityX = 4f;

	[Tooltip("Vertical sensitivity (Y Axis)")]
	public float sensitivityY = 4f;

	public bool invertYSensitivity;

	[Tooltip("Horizontal sensitivity (X Axis) using controllers")]
	public float controllerSensitivityX = 35f;

	[Tooltip("Vertical sensitivity (Y Axis) using controllers")]
	public float controllerSensitivityY = 35f;

	public bool invertYControllerSensitivity;

	[Range(0.1f, 1f)]
	[Tooltip("Sensitivity will be multiplied by this value when aiming")]
	public float aimingSensitivityMultiplier = 0.4f;

	[Tooltip("Default field of view of your camera")]
	[Range(1f, 179f)]
	public float normalFOV;

	[Tooltip("Running field of view of your camera")]
	[Range(1f, 179f)]
	public float runningFOV;

	[Tooltip("Wallrunning field of view of your camera")]
	[Range(1f, 179f)]
	public float wallrunningFOV;

	[Tooltip("Amount of field of view that will be added to your camera when dashing.")]
	[Range(-179f, 179f)]
	public float fovToAddOnDash;

	[Tooltip("Fade Speed - Start Transition for the field of view")]
	public float fadeFOVAmount;

	[Range(-30f, 30f)]
	[Tooltip("Rotation of the camera when sliding. The rotation direction is defined by the sign of the value.")]
	public float slidingCameraTiltAmount;

	[Range(0f, 30f)]
	[Tooltip("Rotation of the camera when wall running. The rotation direction gets automatically adjusted by FPS Engine.")]
	public float wallrunCameraTiltAmount;

	public bool allowVerticalLookWhileClimbing = true;

	[Tooltip("Speed of the tilt camera movement. This is essentially used for wall running")]
	public float cameraTiltTransitionSpeed;

	[Tooltip("Determine wether to apply aim assist or not.")]
	public bool applyAimAssist;

	[Min(0.1f)]
	public float maximumDistanceToAssistAim;

	[Tooltip("Snapping speed.")]
	public float aimAssistSpeed;

	[Tooltip("Only assist when aiming within this cone (degrees)")]
	public float aimAssistActivationAngle = 15f;

	[Tooltip("How long to stick to a target (in seconds)")]
	public float targetLockDuration = 0.3f;

	[Tooltip("Require Aiming Down Sights for aim assist")]
	public bool assistOnlyWhenAiming;

	[Tooltip("Require Weapon for aim assist")]
	public bool assistOnlyWithWeapons;

	[Tooltip("Distance based strength falloff")]
	public AnimationCurve aimAssistFalloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);

	[Tooltip("0 = center of collider, 1 = top, 0.4 = upper chest")]
	public float aimAssistHeightMultiplier = 0.4f;

	[Tooltip("Fallback height offset when no collider found")]
	public float aimAssistDefaultHeightOffset = 1.4f;

	[Tooltip("You will lose stamina on performing actions when true.")]
	public bool usesStamina;

	[Tooltip("Minimum stamina required to being able to run again.")]
	public float minStaminaRequiredToRun;

	[Tooltip("Max amount of stamina.")]
	public float maxStamina;

	[Min(1f)]
	[Tooltip("Stamina Regeneration Speed")]
	public float staminaRegenMultiplier;

	[Tooltip("Amount of stamina lost on jumping.")]
	public float staminaLossOnJump;

	[Tooltip("Amount of stamina lost on sliding.")]
	public float staminaLossOnSlide;

	[Tooltip("Amount of stamina lost on dashing.")]
	public float staminaLossOnDash;

	[Tooltip("If enabled, camera look will influence movement while airborne. Recommended only for source-like movement styles")]
	public bool allowAirCameraInfluence;

	[Tooltip("Camera influence amount while airborne")]
	[Min(0f)]
	public float airCameraInfluenceAmount = 30f;

	[Tooltip("When enabled, it will allow the player to wallrun on walls")]
	public bool canWallRun;

	[Tooltip("Define wallrunnable wall layers. By default, this is set to the same as whatIsGround.")]
	public LayerMask whatIsWallRunWall;

	[Tooltip("When enabled, gravity will be applied on the player while wallrunning. If disabled, the player won\ufffdt lose height while wallrunning.")]
	public bool useGravity;

	[Min(0f)]
	[Tooltip("Since we do not want to apply all the gravity force directly to the player, we shall define the force that will counter gravity. This force goes in the opposite direction from gravity.")]
	public float wallrunGravityCounterForce;

	[Min(0f)]
	[Tooltip("Maximum speed reachable while wall running.")]
	public float maxWallRunSpeed;

	[Min(0f)]
	[Tooltip("When wall jumping, force applied on the X axis, relative to the normal of the wall.")]
	public float normalWallJumpForce;

	[Min(0f)]
	[Tooltip("When wall jumping, force applied on the Y axis.")]
	public float upwardsWallJumpForce;

	[Min(0f)]
	[Tooltip("Impulse applied on the player when wall run is cancelled. This results in a more satisfactory movement. Note that this force goes in the direction of the normal of the wall the player is wall running.")]
	public float stopWallRunningImpulse;

	[Min(0f)]
	[Tooltip("Minimum height above ground (in units) required to being able to start wall run. Wall run motion will be cancelled for heights below this.")]
	public float wallMinimumHeight;

	[Min(0.1f)]
	[Tooltip("Duration of wall run for cancelWallRunMethod = TIMER.")]
	public float wallRunDuration;

	[Tooltip("Method to determine length of wallRun.")]
	public CancelWallRunMethod cancelWallRunMethod;

	[Tooltip("When enabled, it will allow the player to wall bounce on walls.")]
	public bool canWallBounce;

	[Tooltip("Force applied to the player on wall bouncing. Note that this force is applied on the direction of the reflection of both the player movement and the wall normal.")]
	public float wallBounceForce;

	[Tooltip("Force applied on the player on wall bouncing ( Y axis \ufffd Vertical Force ).")]
	public float wallBounceUpwardsForce;

	[Range(0.1f, 2f)]
	[Tooltip("maximum Distance to detect a wall you can bounce on. This will use the same layer as wall run walls.")]
	public float oppositeWallDetectionDistance = 1f;

	[Tooltip("When enabled, it will allow the player to perform dashes.")]
	public bool canDash;

	[Tooltip("Method to determine how the dash will work")]
	public DashMethod dashMethod;

	[Tooltip("When enabled, it will allow the player to perform dashes.")]
	public bool infiniteDashes;

	[Min(1f)]
	[Tooltip("maximum ( initial ) amount of dashes. Dashes will be regenerated up to \ufffdamountOfDashes\ufffd, you won\ufffdt be able to gain more dashes than this value, check dash Cooldown.")]
	public int amountOfDashes = 3;

	[Min(0.1f)]
	[Tooltip("Time to regenerate a dash on performing a dash motion.")]
	public float dashCooldown;

	[Tooltip("When enabled, player will not receive damage.")]
	public bool damageProtectionWhileDashing;

	[Tooltip("force applied when dashing. Note that this is a constant force, not an impulse, so it is being applied while the dash lasts.")]
	public float dashForce;

	[Range(0.1f, 0.5f)]
	[Tooltip("Duration of the ability ( dash ).")]
	public float dashDuration;

	[Tooltip("When enabled, it will allow the player to shoot while dashing.")]
	public bool canShootWhileDashing;

	[Tooltip("If true, allows the player to use a customizable grappling hook.")]
	public bool allowGrapple;

	[Tooltip("Maximum distance allowed for the player to begin a grapple action")]
	public float maxGrappleDistance = 50f;

	[Tooltip("Defines the grappling hook's behavior: 'Linear' pulls the player directly to the point, while 'Swing' allows physics-based swinging.")]
	public GrapplingHookMethod grapplingHookMethod;

	[Tooltip("Length of the grapple rope once connected (used for swinging)")]
	public float grappleRopeLength = 10f;

	[Tooltip("Once the grapple has finished, time to enable it again.")]
	public float grappleCooldown = 1f;

	[Tooltip("If the distance between the grapple end point is equal or less than this value ( in Unity units ), the grapple will break.")]
	public float distanceToBreakGrapple = 2f;

	[Tooltip("Force applied to the player on grappling.")]
	public float grappleForce = 400f;

	[Tooltip("Grappling Hook only: influences player movement while swinging based on camera direction.")]
	public float cameraInfluence;

	[Tooltip("Combined mode only: gentle pull force toward the anchor. Keep this LOW (15-30) so gravity has time to build a swing arc. High values pull you straight in with no pendulum")]
	public float combinedGrapplePullForce = 20f;

	[Tooltip("Combined mode only: maximum speed during the grapple swing. Raise this to allow more slingshot momentum on release")]
	public float combinedGrappleMaxSpeed = 55f;

	[Tooltip("Combined mode only: speed in units/second at which the rope reels in toward the anchor.")]
	public float combinedGrappleReelSpeed = 6f;

	[Tooltip("Combined mode only: minimum lateral velocity guaranteed at grapple attachment. Ensures the arc forms immediately even when stationary or hooking a wall to the side")]
	public float combinedGrappleMinSwingSpeed = 10f;

	[Tooltip("Spring Force applied to the rope on grappling.")]
	public float grappleSpringForce = 4.5f;

	[Tooltip("Damper applied to reduce ropes\ufffd oscillation.")]
	public float grappleDamper = 7f;

	[Tooltip("Time that takes the rope to draw from start to end.")]
	[Header("Grapple Hook Effects")]
	public float drawDuration = 0.2f;

	[Tooltip("Amount of vertices the rope has. The bigger this value, the better it will look, but the less performant the effect will be.")]
	public int ropeResolution = 20;

	[Tooltip("Size of the wave effect on grappling. This effect is based on sine.")]
	public float waveAmplitude = 1.4f;

	[Tooltip("Speed to decrease the wave amplitude over time.")]
	public float waveAmplitudeMitigation = 6f;

	[Tooltip("If true, allows the player to use a customizable grappling hook.")]
	public bool canClimb = true;

	public LadderMovementMode ladderMovementMode = LadderMovementMode.Combined;

	[Min(0f)]
	public float maxLadderDetectionDistance = 1f;

	[Min(0f)]
	public float climbSpeed = 15f;

	[Min(0f)]
	public float topReachedUpperForce = 10f;

	[Min(0f)]
	public float topReachedForwardForce = 10f;

	public FootStepsSounds footstepSounds;

	[Tooltip("Volume of the AudioSource.")]
	public float footstepVolume;

	[Tooltip("Play speed of the footsteps.")]
	[Range(0.1f, 0.95f)]
	public float footstepSpeed;

	public Sounds sounds;

	public Events events;
}
