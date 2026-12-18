using System;
using System.Collections;
using UnityEngine;
using cowsins;

public class GrapplingHookBehaviour
{
	private MovementContext context;

	private Rigidbody rb;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerControlProvider playerControl;

	private IPlayerMovementEventsProvider playerEvents;

	private IWeaponReferenceProvider weaponReference;

	public bool grappleEnabled = true;

	public SpringJoint joint;

	public Vector3 grapplePoint;

	public LineRenderer grappleRenderer;

	private LayerMask whatIsGround;

	private PlayerMovementSettings playerSettings;

	private Transform playerCam;

	private float elapsedTime;

	private bool grappleImpacted;

	private float currentWaveAmplitude;

	private Coroutine cooldownCoroutine;

	private MonoBehaviour CoroutineRunner;

	private bool isGrappling;

	private float _initialDistance;

	private float _currentRopeLength;

	private PlayerOrientation orientation => playerMovement.Orientation;

	public GrapplingHookBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerControl = context.Dependencies.PlayerControl;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		weaponReference = context.Dependencies.WeaponReference;
		playerSettings = context.Settings;
		grappleRenderer = context.Transform.GetComponent<LineRenderer>();
		whatIsGround = context.WhatIsGround;
		CoroutineRunner = context.Transform.GetComponent<MonoBehaviour>();
		playerCam = context.Camera;
		if (!playerSettings.allowGrapple)
		{
			UnityEngine.Object.Destroy(grappleRenderer);
		}
	}

	public void Enter()
	{
		if (!grappleEnabled || isGrappling || !playerControl.IsControllable || !playerControl.IsMovementControllable || weaponReference.MainCamera == null || !Physics.Raycast(weaponReference.MainCamera.transform.position, weaponReference.MainCamera.transform.forward, out var hitInfo, playerSettings.maxGrappleDistance, whatIsGround))
		{
			return;
		}
		isGrappling = true;
		grapplePoint = hitInfo.point;
		float num = Vector3.Distance(context.Transform.position, grapplePoint);
		if (playerSettings.grapplingHookMethod != PlayerMovementSettings.GrapplingHookMethod.Combined)
		{
			joint = context.Transform.gameObject.AddComponent<SpringJoint>();
			joint.autoConfigureConnectedAnchor = false;
			joint.connectedAnchor = grapplePoint;
			if (playerSettings.grapplingHookMethod == PlayerMovementSettings.GrapplingHookMethod.Linear)
			{
				joint.maxDistance = playerSettings.grappleRopeLength;
				joint.minDistance = playerSettings.grappleRopeLength * 0.25f;
			}
			else
			{
				joint.maxDistance = num;
				joint.minDistance = 0f;
			}
			joint.spring = playerSettings.grappleSpringForce;
			joint.damper = playerSettings.grappleDamper;
			joint.massScale = 4.5f;
		}
		else
		{
			joint = null;
			_currentRopeLength = num;
			_initialDistance = num;
		}
		playerSettings.events.OnStartGrapple?.Invoke();
		if ((bool)playerSettings.sounds.startGrappleSFX)
		{
			SoundManager.Instance.PlaySound(playerSettings.sounds.startGrappleSFX, 0f, 0f, randomPitch: false);
		}
		playerEvents.Events.OnGrappleStart?.Invoke();
	}

	public void Tick()
	{
		UpdateGrappleRenderer();
		if (!isGrappling)
		{
			return;
		}
		Vector3 vector = grapplePoint - context.Transform.position;
		float magnitude = vector.magnitude;
		if (magnitude < playerSettings.distanceToBreakGrapple)
		{
			Exit();
			return;
		}
		Vector3 normalized = vector.normalized;
		Vector3 force = normalized * playerSettings.grappleForce;
		if (playerSettings.grapplingHookMethod == PlayerMovementSettings.GrapplingHookMethod.Linear)
		{
			float num = Mathf.Clamp(magnitude, 1f, 10f);
			force *= num;
			Vector3 linearVelocity = rb.GetLinearVelocity();
			linearVelocity.y = 0f;
			rb.SetLinearVelocity(linearVelocity);
			rb.AddForce(force, ForceMode.Force);
		}
		else
		{
			if (playerSettings.grapplingHookMethod != PlayerMovementSettings.GrapplingHookMethod.Combined)
			{
				return;
			}
			_currentRopeLength = Mathf.Max(_currentRopeLength - playerSettings.combinedGrappleReelSpeed * Time.deltaTime, playerSettings.distanceToBreakGrapple);
			if (magnitude >= _currentRopeLength)
			{
				float num2 = Vector3.Dot(rb.GetLinearVelocity(), -normalized);
				if (num2 > 0f)
				{
					rb.SetLinearVelocity(rb.GetLinearVelocity() + normalized * num2);
				}
			}
			float num3 = Mathf.Clamp01((magnitude - playerSettings.distanceToBreakGrapple * 2f) / 6f);
			rb.AddForce(normalized * playerSettings.combinedGrapplePullForce * num3, ForceMode.Acceleration);
			if (playerSettings.cameraInfluence > 0f && num3 > 0f)
			{
				Vector3 vector2 = Vector3.ProjectOnPlane(playerCam.forward, normalized);
				if (vector2.sqrMagnitude > 0.001f)
				{
					rb.AddForce(vector2.normalized * playerSettings.cameraInfluence, ForceMode.Acceleration);
				}
			}
			float combinedGrappleMaxSpeed = playerSettings.combinedGrappleMaxSpeed;
			if (rb.GetLinearVelocity().magnitude > combinedGrappleMaxSpeed)
			{
				rb.SetLinearVelocity(Vector3.Lerp(rb.GetLinearVelocity(), rb.GetLinearVelocity().normalized * combinedGrappleMaxSpeed, Time.deltaTime * 4f));
			}
		}
	}

	public void Exit()
	{
		if (isGrappling)
		{
			isGrappling = false;
			grappleEnabled = false;
			if (cooldownCoroutine != null)
			{
				CoroutineRunner.StopCoroutine(cooldownCoroutine);
				cooldownCoroutine = null;
			}
			cooldownCoroutine = CoroutineRunner.StartCoroutine(GrappleCooldownRoutine());
			grappleRenderer.positionCount = 0;
			if (joint != null)
			{
				UnityEngine.Object.Destroy(joint);
			}
			playerSettings.events.OnStopGrapple?.Invoke();
		}
	}

	public void UpdateGrappleRenderer()
	{
		if (isGrappling)
		{
			playerSettings.events.OnGrappling?.Invoke();
			int ropeResolution = playerSettings.ropeResolution;
			if (grappleRenderer.positionCount == 0)
			{
				grappleRenderer.positionCount = ropeResolution;
				for (int i = 0; i < ropeResolution; i++)
				{
					grappleRenderer.SetPosition(i, context.Transform.position);
					currentWaveAmplitude = playerSettings.waveAmplitude;
				}
				elapsedTime = 0f;
				grappleImpacted = false;
			}
			elapsedTime += Time.deltaTime;
			if (elapsedTime >= playerSettings.drawDuration && !grappleImpacted)
			{
				if ((bool)playerSettings.sounds.grappleImpactSFX)
				{
					SoundManager.Instance.PlaySound(playerSettings.sounds.grappleImpactSFX, 0f, 0f, randomPitch: false);
				}
				playerSettings.events.OnGrappleImpacted?.Invoke();
				grappleImpacted = true;
			}
			float t = Mathf.Clamp01(elapsedTime / playerSettings.drawDuration);
			currentWaveAmplitude -= Time.deltaTime * playerSettings.waveAmplitudeMitigation;
			currentWaveAmplitude = Mathf.Clamp(currentWaveAmplitude, 0f, 1.4f);
			Vector3 vector = ((weaponReference.Id != null && weaponReference.Weapon != null && weaponReference.Weapon.grapplesFromTip) ? weaponReference.Id.FirePoint[0].position : context.Transform.position);
			Vector3 vector2 = Vector3.Lerp(context.Transform.position, grapplePoint, t);
			Vector3[] array = new Vector3[ropeResolution];
			array[0] = vector;
			array[ropeResolution - 1] = vector2;
			for (int j = 1; j < ropeResolution - 1; j++)
			{
				float num = (float)j / (float)(ropeResolution - 1);
				float num2 = Mathf.Sin(Time.time * 60f + num * MathF.PI * 2f) * currentWaveAmplitude;
				Vector3 vector3 = Vector3.Lerp(vector, vector2, num);
				vector3.y += num2;
				array[j] = vector3;
			}
			grappleRenderer.SetPositions(array);
		}
		else
		{
			grappleRenderer.positionCount = 0;
		}
	}

	private void EnableGrapple()
	{
		grappleEnabled = true;
		playerSettings.events.OnGrappleEnabled?.Invoke();
	}

	private IEnumerator GrappleCooldownRoutine()
	{
		yield return new WaitForSeconds(playerSettings.grappleCooldown);
		EnableGrapple();
	}
}
