using System;
using UnityEngine;
using cowsins;

public class FootstepsBehaviour
{
	public static Action<Transform, int, int> OnFootstepPlayed;

	private MovementContext movementContext;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private float stepTimer;

	private PlayerMovementSettings playerSettings;

	private AudioSource audioSource;

	private float idleTimer;

	private Rigidbody rb => movementContext.Rigidbody;

	private PlayerOrientation orientation => playerMovement?.Orientation;

	public FootstepsBehaviour(MovementContext context)
	{
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		playerSettings = context.Settings;
		AudioSource[] components = context.Transform.GetComponents<AudioSource>();
		AudioSource component = context.Transform.GetComponent<AudioSource>();
		if (components.Length > 1)
		{
			audioSource = components[1];
		}
		else
		{
			audioSource = context.Transform.gameObject.AddComponent<AudioSource>();
			if (component != null)
			{
				audioSource.spatialBlend = component.spatialBlend;
				audioSource.outputAudioMixerGroup = component.outputAudioMixerGroup;
			}
		}
		movementContext = context;
		playerEvents.Events.OnWallRunStart.AddListener(ResetFootsteps);
		CacheLayerIndices();
	}

	public void Dispose()
	{
		playerEvents.Events.OnWallRunStart.RemoveListener(ResetFootsteps);
	}

	private void CacheLayerIndices()
	{
		foreach (PlayerMovementSettings.FootstepSoundEntry surfaceSound in playerSettings.footstepSounds.surfaceSounds)
		{
			if (surfaceSound.cachedLayerIndex == -1)
			{
				surfaceSound.cachedLayerIndex = LayerMask.NameToLayer(surfaceSound.layerName);
			}
		}
	}

	public bool CanExecute()
	{
		if ((!playerMovement.Grounded && !playerMovement.IsWallRunning) || playerMovement.IsIdle || playerMovement.IsSliding)
		{
			idleTimer += Time.deltaTime;
			if (idleTimer > 0.2f)
			{
				stepTimer = 0f;
			}
			return false;
		}
		idleTimer = 0f;
		return true;
	}

	public void FootSteps()
	{
		if (!CanExecute())
		{
			return;
		}
		stepTimer -= Time.deltaTime * playerMovement.CurrentSpeed / 15f;
		if (stepTimer <= 0f)
		{
			stepTimer = 1f - playerSettings.footstepSpeed;
			audioSource.pitch = UnityEngine.Random.Range(0.7f, 1.3f);
			Vector3 direction = ((!playerMovement.IsWallRunning) ? Vector3.down : ((movementContext.WallLeft ? (-orientation.Right) : orientation.Right) * 2f));
			if (Physics.Raycast(movementContext.Transform.position, direction, out var hitInfo, 2.5f, movementContext.WhatIsGround))
			{
				PlayFootstepSound(hitInfo.transform.gameObject.layer);
			}
		}
	}

	private void PlayFootstepSound(int layer)
	{
		AudioClip[] soundsForLayer = playerSettings.footstepSounds.GetSoundsForLayer(layer);
		if (soundsForLayer.Length != 0)
		{
			int num = UnityEngine.Random.Range(0, soundsForLayer.Length);
			audioSource.PlayOneShot(soundsForLayer[num], playerSettings.footstepVolume);
			OnFootstepPlayed?.Invoke(movementContext.Transform, layer, num);
		}
	}

	public void ResetFootsteps()
	{
		stepTimer = 0f;
	}
}
