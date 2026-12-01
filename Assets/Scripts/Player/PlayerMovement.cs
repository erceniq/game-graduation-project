using Unity.Cinemachine;
using UnityEngine;

public enum MovementState
{
    Grounded,
    Airborne,
}

public class PlayerMovement : MonoBehaviour
{
    [Header("Essentials")]
    private PlayerInputHandler inputHandler;
    private CharacterController controller;
    private PlayerEnergy playerEnergy;
    public MovementState currentState = MovementState.Grounded;

    [Header("Upgrades")]
    private PlayerUpgrades playerUpgrades;

    [Header("Gun")]
    public Guns guns;
    private PlayerGun playerGun;

    [Header("Animation")]
    private Animator playerAnimator;
    private AnimatorStateInfo currentAnimation;

    [Header("Camera")]
    public CinemachineCamera playerCamera;

    [Header("LayerMasks")]
    public LayerMask ground;

    [Header("Move")]
    public bool canMove = true;
    public float moveSpeedMax = 15f;
    public float speedMultiplier = 1f;
    public float airSpeedMax = 7f;
    private float currentMaxSpeed;
    private float currentSmoothTime;
    private Vector3 smoothMoveVelocity;
    private Vector3 movementHorizontal;
    public float smoothTime = 0.15f;
    public float airSmoothTime = 1f;
    private Vector3 finalMovement;

    [Header("Gravity")]
    public float playerVerticalVelocity;
    public float gravitationalAcceleration;
    public float gravityMax;
    public float groundedVerticalVelocity;
    public Vector3 sphereCastOffsetCeiling;
    public float sphereCastHeightCeiling;

    [Header("Jump")]
    public float jumpPower;
    public int jumpRemaining = 2;
    public float jumpPowerModifier = 70f;
    public float jumpMultiplier = 1f;
    public bool jumpTimerGoing;
    private float jumpBufferTimer;
    private float coyoteTimer;
    private const float JUMP_BUFFER_DURATION = 0.2f;
    private const float COYOTE_TIME_DURATION = 0.15f;
    public bool hitHead;
    public float rayCastDistance = 1f;

    [Header("Sprint")]
    public float sprintSpeedMultiplier = 1.6f;
    public bool isSprinting;

    [Header("Unlocks")]
    public PlayerAbilityUnlocks doubleJump;
    public PlayerAbilityUnlocks sprint;

    public SaveStation sst;

    private float zPositionLock;

    public float FacingDirection => transform.forward.x >= 0f ? 1f : -1f;

    private void Awake()
    {
        playerUpgrades = GetComponent<PlayerUpgrades>();
        playerAnimator = GetComponentInChildren<Animator>();
        playerGun = GetComponentInChildren<PlayerGun>();
        inputHandler = GetComponent<PlayerInputHandler>();
        controller = GetComponent<CharacterController>();
        playerEnergy = GetComponent<PlayerEnergy>();
        zPositionLock = transform.position.z;
    }

    private void Start()
    {
        if (playerAnimator == null) playerAnimator = GetComponentInChildren<Animator>();
        if (playerGun == null) playerGun = GetComponentInChildren<PlayerGun>();
        if (inputHandler == null) inputHandler = GetComponent<PlayerInputHandler>();
        if (controller == null) controller = GetComponent<CharacterController>();
        if (playerEnergy == null) playerEnergy = GetComponent<PlayerEnergy>();
        sst = FindAnyObjectByType<SaveStation>();
    }

    private void FixedUpdate()
    {
        if (Time.timeScale <= 0f || !canMove) return;
        if (UIManager.Instance != null && UIManager.Instance.currentGameState == GameState.UI) return;
        if (inputHandler == null || controller == null) return;

        if (inputHandler.jumpPressed)
        {
            inputHandler.ConsumeJumpPress();
            jumpBufferTimer = JUMP_BUFFER_DURATION;
            jumpTimerGoing = true;
        }
        Timers();
        StateHandler();
    }

    private void Update()
    {
        if (playerAnimator != null)
        {
            currentAnimation = playerAnimator.GetCurrentAnimatorStateInfo(0);
        }
    }

    public bool CanDoubleJump()
    {
        return doubleJump != null && doubleJump.isUnlocked
            && playerUpgrades != null && playerUpgrades.backUpgrade != null
            && playerUpgrades.backUpgrade.abilityId == 5;
    }

    public bool CanSprint()
    {
        bool hasEnergy = playerEnergy == null || playerEnergy.currentEnergy > 0.5f;
        return hasEnergy
            && sprint != null && sprint.isUnlocked
            && playerUpgrades != null && playerUpgrades.legUpgrade != null
            && playerUpgrades.legUpgrade.abilityId == 1;
    }

    private void Timers()
    {
        if (coyoteTimer > 0f)
        {
            coyoteTimer -= Time.fixedDeltaTime;
        }

        if (jumpBufferTimer > 0f)
        {
            jumpTimerGoing = true;
            jumpBufferTimer -= Time.fixedDeltaTime;
        }
        else
        {
            jumpBufferTimer = 0f;
            jumpTimerGoing = false;
        }
    }

    private void SafeCrossFade(string stateName, float transitionDuration = 0f)
    {
        if (playerAnimator != null && playerAnimator.isActiveAndEnabled)
        {
            playerAnimator.CrossFade(stateName, transitionDuration, 0);
        }
    }

    private void StateHandler()
    {
        switch (currentState)
        {
            case MovementState.Grounded:
                currentMaxSpeed = moveSpeedMax;
                currentSmoothTime = smoothTime;

                jumpRemaining = 2;
                playerVerticalVelocity = groundedVerticalVelocity;

                if (inputHandler.jumpHeld && jumpPower < 0.1f)
                {
                    jumpPower += Time.fixedDeltaTime;
                }

                bool releasedEarly = !inputHandler.jumpHeld && jumpPower > 0.001f;
                bool reachedMaxCharge = jumpPower >= 0.1f;

                if (jumpTimerGoing && !inputHandler.jumpHeld && jumpPower < 0.001f)
                {
                    SafeCrossFade("Jump", 0f);
                    inputHandler.ConsumeJumpPress();
                    jumpRemaining = 1;
                    playerVerticalVelocity = 0.20f * jumpPowerModifier * jumpMultiplier;
                    jumpPower = 0f;
                    currentState = MovementState.Airborne;
                    jumpBufferTimer = 0f;
                    jumpTimerGoing = false;
                    break;
                }
                else if ((releasedEarly || reachedMaxCharge) && jumpTimerGoing)
                {
                    SafeCrossFade("Jump", 0f);
                    jumpBufferTimer = 0f;
                    jumpTimerGoing = false;
                    inputHandler.ConsumeJumpPress();
                    jumpRemaining = 1;
                    playerVerticalVelocity = (0.10f + jumpPower) * jumpPowerModifier * jumpMultiplier;
                    jumpPower = 0f;
                    currentState = MovementState.Airborne;
                    break;
                }

                HorizontalMovement();
                VerticalMovement();

                if (!controller.isGrounded)
                {
                    if (jumpRemaining == 2)
                    {
                        coyoteTimer = COYOTE_TIME_DURATION;
                    }
                    currentState = MovementState.Airborne;
                }

                float inputMagnitude = Mathf.Abs(inputHandler.moveInput.x);
                if (inputMagnitude > 0.05f && !currentAnimation.IsName("Sprint") && isSprinting) { SafeCrossFade("Sprint", 0f); }
                if (inputMagnitude > 0.05f && !currentAnimation.IsName("Run") && !isSprinting) { SafeCrossFade("Run", 0f); }

                bool facingRight = transform.forward.x >= 0f;
                if (inputMagnitude < 0.05f && facingRight && !currentAnimation.IsName("Right Idle")) { SafeCrossFade("Right Idle", 0f); }
                if (inputMagnitude < 0.05f && !facingRight && !currentAnimation.IsName("Left Idle")) { SafeCrossFade("Left Idle", 0f); }
                break;

            case MovementState.Airborne:
                currentMaxSpeed = airSpeedMax;
                currentSmoothTime = airSmoothTime;

                if (coyoteTimer >= 0.03f && jumpTimerGoing)
                {
                    SafeCrossFade("Jump", 0f);
                    inputHandler.ConsumeJumpPress();
                    jumpBufferTimer = 0f;
                    jumpTimerGoing = false;

                    jumpRemaining = 1;
                    playerVerticalVelocity = 0.2f * jumpPowerModifier * jumpMultiplier;
                    jumpPower = 0f;
                }
                else if (jumpRemaining > 0 && jumpTimerGoing && (jumpRemaining == 1 ? CanDoubleJump() : true))
                {
                    SafeCrossFade("Double Jump", 0f);
                    inputHandler.ConsumeJumpPress();
                    jumpBufferTimer = 0f;
                    jumpTimerGoing = false;
                    jumpRemaining = 0;
                    playerVerticalVelocity = 0.17f * jumpPowerModifier * jumpMultiplier;
                    jumpPower = 0f;
                }

                HorizontalMovement();
                VerticalMovement();

                if (controller.isGrounded) currentState = MovementState.Grounded;
                break;
        }
    }

    private void HorizontalMovement()
    {
        isSprinting = inputHandler.sprintHeld && inputHandler.moveInput.magnitude > 0.05f && CanSprint();

        float horizontalInput = inputHandler.moveInput.x;
        float inputMagnitude = Mathf.Abs(horizontalInput);

        if (horizontalInput > 0.05f)
        {
            transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        }
        else if (horizontalInput < -0.05f)
        {
            transform.rotation = Quaternion.Euler(0f, -90f, 0f);
        }

        Vector3 targetVelocity = Vector3.zero;

        if (inputMagnitude > 0.05f)
        {
            float speed = currentMaxSpeed;
            if (playerGun != null && playerGun.guns != null)
            {
                guns = playerGun.guns;
                speed = playerGun.isSlowed ? Mathf.Max(1f, currentMaxSpeed - guns.gunMovementPenalty) : currentMaxSpeed;
            }
            float finalSpeed = isSprinting ? speedMultiplier * speed * sprintSpeedMultiplier : speedMultiplier * speed;
            targetVelocity = Vector3.right * Mathf.Sign(horizontalInput) * finalSpeed;
        }

        movementHorizontal = Vector3.SmoothDamp(movementHorizontal, targetVelocity, ref smoothMoveVelocity, currentSmoothTime, Mathf.Infinity, Time.fixedDeltaTime);
        movementHorizontal.z = 0f;
    }

    private void VerticalMovement()
    {
        if (currentState == MovementState.Airborne)
        {
            jumpPower = 0f;
            playerVerticalVelocity -= gravitationalAcceleration * Time.fixedDeltaTime;
            playerVerticalVelocity = Mathf.Max(playerVerticalVelocity, gravityMax);
        }

        Vector3 motion = new Vector3(0f, playerVerticalVelocity, 0f);
        finalMovement = movementHorizontal + motion;

        // 2.5D Z-ekseni kayma duzeltmesi dogrudan CharacterController.Move icinde uygulanir (titreme yapmaz)
        float zCorrection = zPositionLock - transform.position.z;
        Vector3 frameMove = finalMovement * Time.fixedDeltaTime;
        frameMove.z = Mathf.Abs(zCorrection) > 0.0005f ? zCorrection : 0f;

        controller.Move(frameMove);
        jumpPower = Mathf.Clamp01(jumpPower);

        HeadHit();
    }

    private void HeadHit()
    {
        if (controller == null) return;
        Vector3 worldControllerCenter = transform.TransformPoint(controller.center);
        Vector3 castOrigin = worldControllerCenter + sphereCastOffsetCeiling;
        hitHead = Physics.SphereCast(castOrigin, controller.radius, transform.up, out _, sphereCastHeightCeiling, ground)
               || Physics.Raycast(castOrigin, transform.up, out _, rayCastDistance, ground);
        if (hitHead && playerVerticalVelocity > 0f)
        {
            playerVerticalVelocity = groundedVerticalVelocity;
        }
    }

    public void UIPose(int index)
    {
        if (playerAnimator == null) playerAnimator = GetComponentInChildren<Animator>();
        if (playerAnimator == null) return;

        if (index == 1 && !currentAnimation.IsName("FrontStand")) { SafeCrossFade("FrontStand", 0f); }
        else if (index == 2 && !currentAnimation.IsName("Right Idle")) { SafeCrossFade("Right Idle", 0f); }
    }
}
