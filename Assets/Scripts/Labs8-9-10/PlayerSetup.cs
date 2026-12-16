using System;
using System.Collections;
using Fusion;
using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Activates only the local Shared Mode player's controls and camera.</summary>
public class PlayerSetup : NetworkBehaviour
{
    [SerializeField] private GameObject playerCameraRoot;

    private ThirdPersonController movement;
    private CharacterController characterController;
    private StarterAssetsInputs inputs;
    private PlayerInput playerInput;
    private Coroutine cameraRoutine;

    public override void Spawned()
    {
        // These references are optional until validated; a missing one must
        // never interrupt the initialization of the other network replicas.
        movement = GetComponentInChildren<ThirdPersonController>(true);
        characterController = GetComponentInChildren<CharacterController>(true);
        inputs = GetComponentInChildren<StarterAssetsInputs>(true);
        playerInput = GetComponentInChildren<PlayerInput>(true);

        bool isLocal = Object.HasStateAuthority;

        // Stop movement BEFORE switching off the CharacterController.
        if (movement != null)
            movement.enabled = false;

        if (characterController != null)
            characterController.enabled = isLocal;
        if (inputs != null)
            inputs.enabled = isLocal;
        if (playerInput != null)
            playerInput.enabled = isLocal;
        if (movement != null)
            movement.enabled = isLocal;

        if (movement == null || characterController == null ||
            inputs == null || playerInput == null)
        {
            Debug.LogWarning(
                "[PlayerSetup] Prefab component missing: movement=" + (movement != null) +
                ", controller=" + (characterController != null) +
                ", inputs=" + (inputs != null) +
                ", PlayerInput=" + (playerInput != null), this);
        }

        // Do not disable the GameObject, model, Animator, NetworkObject,
        // NetworkTransform or the scene's CinemachineCamera on remote copies.
        Debug.Log("[PlayerSetup] " + Object.StateAuthority +
            (isLocal ? " LOCAL player" : " REMOTE player"), this);

        if (!isLocal)
            return;

        if (playerInput != null && playerInput.actions != null)
        {
            playerInput.ActivateInput();
            if (playerInput.currentActionMap == null &&
                playerInput.actions.FindActionMap("Player", false) != null)
            {
                playerInput.SwitchCurrentActionMap("Player");
            }
        }

        ResolveCameraRoot();
        if (cameraRoutine != null)
            StopCoroutine(cameraRoutine);
        cameraRoutine = StartCoroutine(BindCameraWhenReady());
    }

    private void ResolveCameraRoot()
    {
        if (playerCameraRoot == null ||
            !playerCameraRoot.transform.IsChildOf(transform))
        {
            playerCameraRoot = movement != null
                ? movement.CinemachineCameraTarget
                : null;
        }

        if (playerCameraRoot == null ||
            !playerCameraRoot.transform.IsChildOf(transform))
        {
            playerCameraRoot = null;
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child != transform &&
                    (child.name == "PlayerCameraRoot" ||
                     child.name == "CinemachineCameraTarget"))
                {
                    playerCameraRoot = child.gameObject;
                    break;
                }
            }
        }

        if (playerCameraRoot != null)
        {
            playerCameraRoot.SetActive(true);
            if (movement != null)
                movement.CinemachineCameraTarget = playerCameraRoot;
        }
        else
        {
            Debug.LogWarning(
                "[PlayerSetup] Assign the prefab's PlayerCameraRoot child.", this);
        }
    }

    private IEnumerator BindCameraWhenReady()
    {
        // Fusion can attach a player while scene cameras are still initializing.
        float deadline = Time.realtimeSinceStartup + 8f;
        while (Time.realtimeSinceStartup < deadline)
        {
            if (Object == null || !Object.HasStateAuthority)
                yield break;

            CinemachineCamera selected = null;
            foreach (CinemachineCamera camera in FindObjectsByType<CinemachineCamera>())
            {
                if (camera == null || !camera.isActiveAndEnabled ||
                    camera.gameObject.scene != gameObject.scene)
                    continue;

                if (selected == null)
                    selected = camera;

                // The supplied screenshot has an active camera named
                // PlayerFollowCamera 3rdperson and an older first-person camera.
                if (camera.name.IndexOf("3rdperson", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    selected = camera;
                    break;
                }
            }

            if (selected != null)
            {
                Transform follow = playerCameraRoot != null
                    ? playerCameraRoot.transform : transform;

                CameraTarget target = selected.Target;
                target.TrackingTarget = follow;
                selected.Target = target;

                Debug.Log("[PlayerSetup] Camera " + selected.name +
                    " follows " + Object.StateAuthority, this);
                cameraRoutine = null;
                yield break;
            }

            yield return null;
        }

        Debug.LogWarning(
            "[PlayerSetup] No active CinemachineCamera found in the player scene. " +
            "Enable PlayerFollowCamera 3rdperson.", this);
        cameraRoutine = null;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (cameraRoutine != null)
            StopCoroutine(cameraRoutine);
        cameraRoutine = null;
    }
}
