using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UIElements;

public enum MovementState
{
    Grounded,
    Airborne,
    
}

public class PlayerMovement : MonoBehaviour
{
    [Header("Essentials")]
    PlayerEnergy playerEnergy;
    PlayerInputHandler inputHandler;
    CharacterController controller;
    public MovementState currentState = MovementState.Grounded;




    [Header("Upgrades")]
    PlayerUpgrades playerUpgrades;

    [Header("Gun")]
    Guns guns;
    PlayerGun playerGun;



    [Header("Animation")]
    Animator playerAnimator;
    AnimatorStateInfo currentAnimation;

    [Header("Camera")]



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
    public float jumpPowerMax = 0.1f;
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
    private bool releasedEarly = false;
    private bool reachedMaxCharge = false;



    [Header("Sprint")]
    public float sprintSpeedMultiplier = 1.6f;
    public bool isSprinting;


    [Header("Dodge")]
    public bool isDodging;
    bool dodgeTimerGoing;
    public float dodgeSpeed = 20f;
    public float dodgeTimer;
    public float invincibilityTime=1f;

    [Header("Strong Jump")]
    public float jumpDelay = 1f;
    public float jumpDelayTimer;
    bool isJumpDelayActive;
    public float strongJumpPowerMax = 0.15f;

    [Header("Unlocks")]
    public PlayerAbilityUnlocks doubleJump;
    public PlayerAbilityUnlocks sprint;
    public PlayerAbilityUnlocks dodge;
    public PlayerAbilityUnlocks strongJump;



    private void Start()
    {
        playerEnergy =GetComponent<PlayerEnergy>();
        playerUpgrades = GetComponent<PlayerUpgrades>();
        playerAnimator =GetComponentInChildren<Animator>();    
        playerGun=GetComponentInChildren<PlayerGun>();
        inputHandler = GetComponent<PlayerInputHandler>();
        controller = GetComponent<CharacterController>();
    }
    private void FixedUpdate()
    {
        if (UIManager.Instance != null && UIManager.Instance.currentGameState == GameState.UI) return;

        if (inputHandler.jumpPressed)
        {
            inputHandler.ConsumeJumpPress();
            jumpBufferTimer = JUMP_BUFFER_DURATION;
            jumpTimerGoing = true;
        }

        if (inputHandler.dodgePressed)
        {
            if(CanDodge()) playerEnergy.EnergyUsage(dodge.energyCost);

            inputHandler.ConsumeDodge();
            dodgeTimer = Time.time + invincibilityTime;
            dodgeTimerGoing = true;
        }
        Timers();
        StateHandler();

    }
    private void Update()
    {

        if (playerAnimator != null) currentAnimation = playerAnimator.GetCurrentAnimatorStateInfo(0);
    }

    public bool CanDoubleJump()
    {
        return doubleJump != null && doubleJump.isUnlocked && playerUpgrades.backUpgrade.abilityId==5;
    }

    public bool CanSprint()
    {
        return sprint != null && sprint.isUnlocked && playerUpgrades.legUpgrade.abilityId == 1 ;
    }

    public bool CanDodge()
    {
        return dodge != null && dodge.isUnlocked &&playerUpgrades.legUpgrade.abilityId == 2 ;
    }

    public bool CanStrongJump()
    {
        return strongJump != null && strongJump.isUnlocked && playerUpgrades.legUpgrade.abilityId == 3 ;
    }

    private void Timers()
    {
        if(coyoteTimer > 0f)
        {
            coyoteTimer -= Time.fixedDeltaTime;
        }

        if (jumpBufferTimer > 0)
        {
            jumpTimerGoing = true;
            jumpBufferTimer -= Time.fixedDeltaTime;
        }
        else if (jumpBufferTimer <= 0)
        {

            jumpBufferTimer = 0f;
            jumpTimerGoing = false;

        }
        if (Time.time > dodgeTimer)
        {
            dodgeTimerGoing=false;
            inputHandler.SetInputEnabled(true);
        }
    }
    private void StateHandler()
    {
        switch (currentState)
        {
            case MovementState.Grounded:
                bool isStrongJumping = CanStrongJump();

                currentMaxSpeed = moveSpeedMax;
                currentSmoothTime = smoothTime;

                jumpRemaining = 2;
                playerVerticalVelocity = groundedVerticalVelocity;
                //holding jump button determines the power
                


                if (!isStrongJumping)
                {
                    if (inputHandler.jumpHeld && jumpPower < jumpPowerMax)
                    {
                        jumpPower += Time.fixedDeltaTime;
                    }

                    releasedEarly = !inputHandler.jumpHeld && jumpPower > 0.001f;
                    reachedMaxCharge = jumpPower >= jumpPowerMax;
                    if (jumpTimerGoing && !inputHandler.jumpHeld && jumpPower < 0.001f)
                    {
                        //input buffer için

                        playerAnimator.CrossFade("Jump", 0, 0);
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
                        playerAnimator.CrossFade("Jump", 0, 0);
                        jumpBufferTimer = 0f;
                        jumpTimerGoing = false;
                        inputHandler.ConsumeJumpPress();
                        jumpRemaining = 1;
                        playerVerticalVelocity = (0.10f + jumpPower) * jumpPowerModifier * jumpMultiplier;
                        jumpPower = 0f;
                        currentState = MovementState.Airborne;
                        break;
                    }
                }
                else
                {
                    if (inputHandler.jumpHeld && jumpPower < strongJumpPowerMax)
                    {
                        jumpPower += Time.fixedDeltaTime;
                        

                    }
                    releasedEarly = !inputHandler.jumpHeld && jumpPower > 0.001f;
                    reachedMaxCharge = jumpPower >= strongJumpPowerMax;


                    if ((releasedEarly || reachedMaxCharge) && jumpTimerGoing && !isJumpDelayActive)
                    {
                        jumpDelayTimer = Time.time + jumpDelay;

                        isJumpDelayActive = true;
                    }
                    if(isJumpDelayActive) inputHandler.controls.Movement.Move.Disable();

                    if (isJumpDelayActive && Time.time >= jumpDelayTimer)
                    {
                        inputHandler.controls.Movement.Move.Enable();
                        isJumpDelayActive = false;
                        Debug.Log("jumoed");
                        playerAnimator.CrossFade("Jump", 0, 0);
                        jumpBufferTimer = 0f;
                        jumpTimerGoing = false;
                        inputHandler.ConsumeJumpPress();
                        jumpRemaining = 1;
                        playerVerticalVelocity = (0.10f + jumpPower) * jumpPowerModifier * jumpMultiplier;
                        jumpPower = 0f;
                        currentState = MovementState.Airborne;
                        break;
                    }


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
                if (inputMagnitude > 0.05f && !currentAnimation.IsName("Sprint") && isSprinting) { playerAnimator.CrossFade("Sprint", 0, 0); }
                if (inputMagnitude > 0.05f && !currentAnimation.IsName("Run")&&!isSprinting) { playerAnimator.CrossFade("Run", 0, 0); }

                bool facingRight = transform.rotation.y > 0f;

                if (inputMagnitude < 0.05f &&facingRight&& (!currentAnimation.IsName("Right Idle")&&!isDodging )) { playerAnimator.CrossFade("Right Idle", 0f, 0); }
                if (inputMagnitude < 0.05f &&!facingRight && (!currentAnimation.IsName("Left Idle")&& !isDodging)) { playerAnimator.CrossFade("Left Idle", 0f, 0); }

                    break;

            case MovementState.Airborne:
                currentMaxSpeed = airSpeedMax;
                currentSmoothTime = airSmoothTime;

                if(coyoteTimer>=0.03f && jumpTimerGoing)
                {
                    playerAnimator.CrossFade("Jump", 0, 0);
                    inputHandler.ConsumeJumpPress();
                    jumpBufferTimer = 0f;
                    jumpTimerGoing = false;

                    jumpRemaining = 1;
                    playerVerticalVelocity = 0.2f * jumpPowerModifier * jumpMultiplier;
                    jumpPower = 0f;
                }
                else if (jumpRemaining > 0 && jumpTimerGoing && (jumpRemaining == 1 ? CanDoubleJump() : true))
                {
                    playerAnimator.CrossFade("Double Jump", 0, 0);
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
            transform.rotation=Quaternion.Euler(0f, 90f, 0f);
        }
        else if(horizontalInput < -0.05f)
        {
            transform.rotation = Quaternion.Euler(0f, -90f, 0f);
        }

        Vector3 targetVelocity = Vector3.zero;

        if (inputMagnitude > 0.05f)
        {
            
            guns = playerGun.guns;
            float speed = playerGun.isSlowed ? currentMaxSpeed-guns.gunMovementPenalty :currentMaxSpeed;
            float finalSpeed = isSprinting ? speedMultiplier*(speed) * sprintSpeedMultiplier : speedMultiplier*(speed);
            targetVelocity = Vector3.right * Mathf.Sign(horizontalInput) * finalSpeed;
        }

        movementHorizontal = Vector3.SmoothDamp(movementHorizontal, targetVelocity, ref smoothMoveVelocity, currentSmoothTime, Mathf.Infinity, Time.fixedDeltaTime);
        movementHorizontal.z = 0f;
        DodgeCheck();
    }






    private void VerticalMovement()
    {
        if (currentState == MovementState.Airborne )
        {
            jumpPower = 0f;
            playerVerticalVelocity -= gravitationalAcceleration * Time.fixedDeltaTime;
            playerVerticalVelocity = Mathf.Max(playerVerticalVelocity, gravityMax);


        }
        Vector3 motion = new Vector3(0, playerVerticalVelocity, 0);

        if(isDodging) motion = Vector3.zero;
        finalMovement = movementHorizontal + motion;
        
        controller.Move(finalMovement * Time.fixedDeltaTime);
        jumpPower = Mathf.Clamp01(jumpPower);


        HeadHit();

    }


    
    

    private void DodgeCheck()
    {
        isDodging = dodgeTimerGoing && CanDodge();

        if (isDodging)
        {
            if(!currentAnimation.IsName("Dash")) playerAnimator.CrossFade("Dash", 0f, 0);

            inputHandler.SetInputEnabled(false);
            float direction = transform.rotation.y > 0f?1f:-1f;
            Vector3 targetVelocity = Vector3.right * direction *dodgeSpeed;
            movementHorizontal = Vector3.SmoothDamp(movementHorizontal, targetVelocity, ref smoothMoveVelocity, currentSmoothTime, Mathf.Infinity, Time.fixedDeltaTime);
        }
        
    }

    private void HeadHit()
    {
        Vector3 worldControllerCenter = transform.TransformPoint(controller.center);
        Vector3 castOrigin = worldControllerCenter + sphereCastOffsetCeiling;
        RaycastHit hitCeiling;
        RaycastHit hitCeiling2;
        hitHead = (Physics.SphereCast(castOrigin, controller.radius, transform.up, out hitCeiling, sphereCastHeightCeiling, ground)) 
            || (Physics.Raycast(castOrigin,  transform.up, out hitCeiling2,rayCastDistance , ground));
        if (hitHead) playerVerticalVelocity = groundedVerticalVelocity;
  
    }

    public void UIPose(int index)
    {
        if (index == 1 && !currentAnimation.IsName("FrontStand")) { playerAnimator.CrossFade("FrontStand", 0f, 0); }
        //if (index == 2 && !currentAnimation.IsName("Right Idle")) { playerAnimator.CrossFade("Right Idle", 0f, 0); }

    }


}