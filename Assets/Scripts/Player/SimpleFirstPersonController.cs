using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentWorld.Player
{
    using SilentWorld.Audio;
    using SilentWorld.UI;

    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class SimpleFirstPersonController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float walkSpeed = 2.0f;
        [SerializeField] private float sprintSpeed = 6.5f;
        [SerializeField] private float crouchSpeed = 2.0f;
        [SerializeField] private float jumpHeight = 1.3f;
        [SerializeField] private float gravity = -18f;

        [Header("Footstep Noise Settings")]
        [SerializeField] private float walkNoiseRadius = 0.0f;
        [SerializeField] private float sprintNoiseRadius = 12.0f;
        [SerializeField] private float crouchNoiseRadius = 0.0f;
        [SerializeField] private float footstepIntervalWalk = 0.55f;
        [SerializeField] private float footstepIntervalSprint = 0.34f;

        [Header("Crouch & Height Configuration")]
        [SerializeField] private float standingHeight = 1.50f;
        [SerializeField] private float crouchingHeight = 0.85f;
        [SerializeField] private float crouchTransitionSpeed = 10f;

        [Header("Look Settings")]
        [SerializeField] private float mouseSensitivity = 0.15f;
        [SerializeField] private float cameraSensitivity = 1.0f;
        [SerializeField] private float maxPitch = 75.0f;
        [SerializeField] private float minPitch = -75.0f;

        [Header("Camera Switching Settings")]
        [SerializeField] private Transform playerCamera;
        [SerializeField] private bool isThirdPerson = false;
        [SerializeField] private Vector3 thirdPersonOffset = new Vector3(0.42f, 0.25f, -2.15f);
        [SerializeField] private float cameraTransitionSpeed = 14f;
        [SerializeField] private float thirdPersonCollisionRadius = 0.20f;
        [SerializeField] private float thirdPersonMinDistance = 0.28f;
        [SerializeField] private LayerMask cameraObstacleLayers = ~0;

        [Header("Player Visual & Animator (Visible in Third-Person)")]
        [SerializeField] private GameObject playerVisual;
        [SerializeField] private GameObject playerBody;
        [SerializeField] private Animator playerAnimator;

        [Header("System References")]
        [SerializeField] private PlayerStamina staminaSystem;

        private static readonly int AnimSpeedHash = Animator.StringToHash("Speed");
        private static readonly int AnimIsCrouchingHash = Animator.StringToHash("IsCrouching");
        private static readonly int AnimIsGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int AnimJumpHash = Animator.StringToHash("Jump");
        private static readonly int AnimInteractHash = Animator.StringToHash("Interact");

        private CharacterController characterController;
        private PlayerFeedbackAndAudio feedbackAudio;
        private Renderer[] visualRenderers;
        private Quaternion visualBaseLocalRotation = Quaternion.identity;
        private Vector2 lastMoveInput = Vector2.zero;
        private bool wasGrounded = true;
        private float lastAirborneVerticalVelocity = 0f;
        private float pitch = 0f;
        private float verticalVelocity = 0f;
        private bool isSprinting = false;
        private bool isCrouching = false;
        private float footstepTimer = 0f;
        private float noiseMaskMultiplier = 1.0f;
        private bool isHidden = false;
        private float hiddenYawCenter = 0f;

        public bool IsThirdPerson => isThirdPerson;
        public bool IsSprinting => isSprinting;
        public bool IsCrouching => isCrouching;
        public bool IsHidden => isHidden;
        public float WalkSpeed => walkSpeed;
        public float SprintSpeed => sprintSpeed;
        public Animator PlayerAnimator => playerAnimator;

        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set
            {
                mouseSensitivity = Mathf.Clamp(value, 0.03f, 0.60f);
                PlayerPrefs.SetFloat("SW_MouseSensitivity", mouseSensitivity);
            }
        }

        public float CameraSensitivity
        {
            get => cameraSensitivity;
            set
            {
                cameraSensitivity = Mathf.Clamp(value, 0.4f, 2.5f);
                PlayerPrefs.SetFloat("SW_CameraSensitivity", cameraSensitivity);
            }
        }

        public void SetNoiseMaskMultiplier(float multiplier)
        {
            noiseMaskMultiplier = Mathf.Clamp(multiplier, 0.1f, 2.0f);
        }

        public void SetHidden(bool hidden, Vector3 targetWorldPos, float facingYaw = 0f)
        {
            isHidden = hidden;
            isSprinting = false;
            verticalVelocity = 0f;

            if (characterController != null)
            {
                characterController.enabled = false;
                transform.position = targetWorldPos;
                if (hidden)
                {
                    hiddenYawCenter = facingYaw;
                    transform.rotation = Quaternion.Euler(0f, facingYaw, 0f);
                    characterController.height = crouchingHeight;
                    characterController.center = new Vector3(0f, crouchingHeight * 0.5f, 0f);
                    characterController.detectCollisions = false;
                }
                else
                {
                    characterController.detectCollisions = true;
                    characterController.height = isCrouching ? crouchingHeight : standingHeight;
                    characterController.center = new Vector3(0f, characterController.height * 0.5f, 0f);
                }
                characterController.enabled = true;
            }
            else
            {
                transform.position = targetWorldPos;
            }
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            if (characterController != null)
            {
                characterController.height = standingHeight;
                characterController.center = new Vector3(0f, standingHeight * 0.5f, 0f);
                characterController.slopeLimit = 50f;
                characterController.stepOffset = 0.40f;
                characterController.skinWidth = 0.04f;
            }
            if (staminaSystem == null) staminaSystem = GetComponent<PlayerStamina>();
            feedbackAudio = GetComponent<PlayerFeedbackAndAudio>();
            if (feedbackAudio == null) feedbackAudio = gameObject.AddComponent<PlayerFeedbackAndAudio>();

            if (playerCamera == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) playerCamera = cam.transform;
            }

            mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("SW_MouseSensitivity", mouseSensitivity), 0.03f, 0.60f);
            cameraSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("SW_CameraSensitivity", cameraSensitivity), 0.4f, 2.5f);
            if (PlayerPrefs.HasKey("SW_MasterVolume"))
            {
                AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("SW_MasterVolume", 1f));
            }

            ResolvePlayerVisualAndAnimator();
            if (playerVisual != null)
            {
                visualBaseLocalRotation = playerVisual.transform.localRotation;
            }
        }

        private void ResolvePlayerVisualAndAnimator()
        {
            if (playerVisual == null)
            {
                Transform visT = transform.Find("PlayerVisual");
                if (visT != null)
                {
                    playerVisual = visT.gameObject;
                }
                else if (playerBody != null)
                {
                    playerVisual = playerBody;
                }
            }

            if (playerBody == null)
            {
                playerBody = playerVisual;
            }

            if (playerVisual != null)
            {
                // Keep PlayerVisual GameObject active so Animator state stays synchronized in 1st-Person
                if (!playerVisual.activeSelf)
                {
                    playerVisual.SetActive(true);
                }
                visualRenderers = playerVisual.GetComponentsInChildren<Renderer>(true);
                if (playerAnimator == null)
                {
                    playerAnimator = playerVisual.GetComponentInChildren<Animator>(true);
                }
            }

            if (playerAnimator == null)
            {
                playerAnimator = GetComponentInChildren<Animator>(true);
            }

            if (playerAnimator != null)
            {
                playerAnimator.applyRootMotion = false;
                playerAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        private void Start()
        {
            SetCursorLock(true);
            UpdateBodyVisibility();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || PauseMenuController.IsPaused)
            {
                return;
            }

            HandleCameraToggle();
            if (isHidden)
            {
                HandleLook();
                UpdateAnimator();
                return;
            }
            HandleCrouch();
            HandleLook();
            HandleMovement();
            UpdateAnimator();
        }

        private void LateUpdate()
        {
            UpdateCameraPosition();
        }

        public void SetCursorLock(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void TriggerInteractAnimation()
        {
            if (playerAnimator != null && playerAnimator.runtimeAnimatorController != null)
            {
                playerAnimator.SetTrigger(AnimInteractHash);
            }
        }

        private void HandleCameraToggle()
        {
            if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
            {
                isThirdPerson = !isThirdPerson;
                UpdateBodyVisibility();
            }
        }

        private void UpdateBodyVisibility()
        {
            if (playerVisual == null) ResolvePlayerVisualAndAnimator();

            bool showVisual = isThirdPerson && !isHidden;
            if (playerVisual != null)
            {
                if (!playerVisual.activeSelf) playerVisual.SetActive(true);
                if (visualRenderers == null || visualRenderers.Length == 0)
                {
                    visualRenderers = playerVisual.GetComponentsInChildren<Renderer>(true);
                }

                foreach (Renderer r in visualRenderers)
                {
                    if (r != null) r.enabled = showVisual;
                }
            }

            if (playerBody != null && playerBody != playerVisual)
            {
                playerBody.SetActive(false);
            }
        }

        private void UpdateAnimator()
        {
            if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null) return;

            float normalizedSpeed = 0f;
            bool grounded = characterController == null || characterController.isGrounded;

            if (!isHidden && characterController != null)
            {
                Vector3 vel = characterController.velocity;
                vel.y = 0f;
                float planarSpeed = vel.magnitude;

                float stealthWalkSpeed = Mathf.Min(walkSpeed, crouchSpeed > 0.1f ? crouchSpeed : 2.0f);
                if (planarSpeed > 0.08f)
                {
                    if (isSprinting && planarSpeed > stealthWalkSpeed * 0.85f)
                    {
                        float t = Mathf.InverseLerp(stealthWalkSpeed, Mathf.Max(stealthWalkSpeed + 0.1f, sprintSpeed), planarSpeed);
                        normalizedSpeed = Mathf.Lerp(0.5f, 1.0f, t);
                    }
                    else
                    {
                        normalizedSpeed = Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, stealthWalkSpeed)) * 0.5f;
                    }
                }
            }

            playerAnimator.SetFloat(AnimSpeedHash, normalizedSpeed, 0.1f, Time.deltaTime);
            playerAnimator.SetBool(AnimIsCrouchingHash, isCrouching || isHidden);
            playerAnimator.SetBool(AnimIsGroundedHash, grounded);

            // Smoothly orient PlayerVisual toward movement direction in 3rd-Person without affecting WASD controls
            if (playerVisual != null && isThirdPerson && !isHidden)
            {
                Quaternion targetLocalRot = visualBaseLocalRotation;
                if (lastMoveInput.sqrMagnitude > 0.01f)
                {
                    float moveYaw = Mathf.Atan2(lastMoveInput.x, lastMoveInput.y) * Mathf.Rad2Deg;
                    targetLocalRot = visualBaseLocalRotation * Quaternion.Euler(0f, moveYaw, 0f);
                }
                playerVisual.transform.localRotation = Quaternion.Slerp(
                    playerVisual.transform.localRotation,
                    targetLocalRot,
                    Time.deltaTime * 12f);
            }
            else if (playerVisual != null)
            {
                playerVisual.transform.localRotation = visualBaseLocalRotation;
            }
        }

        private void HandleLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked || Mouse.current == null) return;

            Vector2 mouseDelta = Mouse.current.delta.ReadValue() * (mouseSensitivity * cameraSensitivity);
            transform.Rotate(Vector3.up * mouseDelta.x);

            pitch -= mouseDelta.y;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        private void UpdateCameraPosition()
        {
            if (playerCamera == null) return;

            // Compute eye height relative to the bottom of the CharacterController capsule
            float bottomOffset = characterController.center.y - (characterController.height * 0.5f);
            float headHeight = bottomOffset + (characterController.height * 0.88f);
            Vector3 headPivot = transform.position + (Vector3.up * headHeight);
            Quaternion lookRotation = Quaternion.Euler(pitch, transform.eulerAngles.y, 0f);

            Vector3 targetCamPos;

            if (!isThirdPerson)
            {
                targetCamPos = headPivot;
                float t = 1f - Mathf.Exp(-(cameraTransitionSpeed * 2.5f) * Time.deltaTime);
                playerCamera.position = Vector3.Lerp(playerCamera.position, targetCamPos, t);
                playerCamera.rotation = lookRotation;
            }
            else
            {
                int obstacleMask = cameraObstacleLayers & ~(1 << gameObject.layer);
                int playerLayer = LayerMask.NameToLayer("Player");
                if (playerLayer >= 0) obstacleMask &= ~(1 << playerLayer);

                // First guard the lateral shoulder offset against narrow doorway jambs/walls
                Vector3 shoulderOffset = lookRotation * new Vector3(thirdPersonOffset.x, thirdPersonOffset.y, 0f);
                Vector3 shoulderPivot = headPivot + shoulderOffset;
                Vector3 shoulderVec = shoulderPivot - headPivot;
                float shoulderDist = shoulderVec.magnitude;
                if (shoulderDist > 0.01f && Physics.SphereCast(headPivot, thirdPersonCollisionRadius * 0.75f, shoulderVec.normalized, out RaycastHit shoulderHit, shoulderDist, obstacleMask, QueryTriggerInteraction.Ignore))
                {
                    float safeShoulderDist = Mathf.Max(0f, shoulderHit.distance - 0.1f);
                    shoulderPivot = headPivot + (shoulderVec.normalized * safeShoulderDist);
                }

                // Then SphereCast backward along camera boom so hallways/doorways pull the camera forward cleanly
                Vector3 backOffset = lookRotation * new Vector3(0f, 0f, thirdPersonOffset.z);
                targetCamPos = shoulderPivot + backOffset;
                Vector3 toCam = targetCamPos - shoulderPivot;
                float desiredDist = toCam.magnitude;

                bool hitObstacle = false;
                if (desiredDist > 0.01f)
                {
                    Vector3 dir = toCam / desiredDist;
                    if (Physics.SphereCast(shoulderPivot, thirdPersonCollisionRadius, dir, out RaycastHit hit, desiredDist, obstacleMask, QueryTriggerInteraction.Ignore))
                    {
                        float safeDist = Mathf.Max(thirdPersonMinDistance, hit.distance - 0.12f);
                        targetCamPos = shoulderPivot + (dir * safeDist);
                        hitObstacle = true;
                    }
                }

                // Frame-rate-independent exponential smoothing (pulls forward rapidly when obstructed to prevent doorway clipping)
                float rate = hitObstacle ? cameraTransitionSpeed * 3.0f : cameraTransitionSpeed;
                float t = 1f - Mathf.Exp(-rate * Time.deltaTime);
                playerCamera.position = Vector3.Lerp(playerCamera.position, targetCamPos, t);
                playerCamera.rotation = lookRotation;
            }

            if (feedbackAudio != null)
            {
                feedbackAudio.GetCameraShakeOffset(out Vector3 shakePos, out Quaternion shakeRot);
                if (shakePos.sqrMagnitude > 0f)
                {
                    playerCamera.position += playerCamera.rotation * shakePos;
                    playerCamera.rotation *= shakeRot;
                }
            }
        }

        private void HandleCrouch()
        {
            // Ctrl crouch disabled for WebGL safety (prevents Ctrl+W closing the browser tab).
            // Normal WASD walking now serves as slow, 100% silent movement; Left Shift sprints and emits sound.
            isCrouching = false;

            float targetHeight = standingHeight;
            if (Mathf.Abs(characterController.height - targetHeight) > 0.01f)
            {
                float newHeight = Mathf.Lerp(characterController.height, targetHeight, Time.deltaTime * crouchTransitionSpeed);
                characterController.height = newHeight;
                characterController.center = new Vector3(0f, newHeight * 0.5f, 0f);
            }
        }

        private void HandleMovement()
        {
            Vector2 inputDir = Vector2.zero;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed) inputDir.y += 1f;
                if (Keyboard.current.sKey.isPressed) inputDir.y -= 1f;
                if (Keyboard.current.aKey.isPressed) inputDir.x -= 1f;
                if (Keyboard.current.dKey.isPressed) inputDir.x += 1f;
            }

            inputDir.Normalize();
            lastMoveInput = inputDir;

            bool wantsToSprint = false;
            if (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed))
            {
                wantsToSprint = true;
            }
            if (Gamepad.current != null && Gamepad.current.leftStickButton.isPressed)
            {
                wantsToSprint = true;
            }

            bool hasMovementInput = inputDir.sqrMagnitude > 0.01f;
            // Normal WASD walk uses slow stealth speed (same as former crouch speed) and makes zero sound
            float stealthWalkSpeed = Mathf.Min(walkSpeed, crouchSpeed > 0.1f ? crouchSpeed : 2.0f);
            float currentSpeed = stealthWalkSpeed;

            if (wantsToSprint && hasMovementInput && (staminaSystem == null || staminaSystem.CanSprint))
            {
                isSprinting = true;
                currentSpeed = sprintSpeed;

                if (staminaSystem != null)
                {
                    staminaSystem.ConsumeStamina(staminaSystem.SprintDrainRate * Time.deltaTime);
                }
            }
            else
            {
                isSprinting = false;
            }

            Vector3 move = (transform.forward * inputDir.y) + (transform.right * inputDir.x);

            if (characterController.isGrounded)
            {
                if (!wasGrounded && lastAirborneVerticalVelocity < -3.5f && feedbackAudio != null)
                {
                    feedbackAudio.PlayLandImpact(lastAirborneVerticalVelocity);
                }
                wasGrounded = true;
                lastAirborneVerticalVelocity = 0f;

                if (verticalVelocity < 0f)
                {
                    verticalVelocity = -2f;
                }

                if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && !isCrouching)
                {
                    verticalVelocity = Mathf.Sqrt(2f * -gravity * jumpHeight);
                    if (playerAnimator != null && playerAnimator.runtimeAnimatorController != null)
                    {
                        playerAnimator.SetTrigger(AnimJumpHash);
                    }
                }

                // Normal walking (WASD) is slow and 100% silent (no footstep sound, enemies hear nothing).
                // Holding Shift (sprinting) plays audible footsteps and emits noise that alerts nearby enemies.
                if (hasMovementInput && isSprinting)
                {
                    footstepTimer += Time.deltaTime;
                    if (footstepTimer >= footstepIntervalSprint)
                    {
                        footstepTimer = 0f;
                        float radius = sprintNoiseRadius * noiseMaskMultiplier;
                        SoundEmitter.Emit(transform.position, radius, 0.9f, SoundCategory.FootstepSprint, gameObject);
                        if (feedbackAudio != null) feedbackAudio.PlayFootstep(true, false);
                    }
                }
                else
                {
                    footstepTimer = 0.25f;
                }
            }
            else
            {
                wasGrounded = false;
                verticalVelocity += gravity * Time.deltaTime;
                lastAirborneVerticalVelocity = verticalVelocity;
            }

            Vector3 velocity = (move * currentSpeed) + (Vector3.up * verticalVelocity);
            characterController.Move(velocity * Time.deltaTime);
        }
    }
}
