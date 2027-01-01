using System;
using System.Collections;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using static UnityEngine.Rendering.DebugUI;
using static UnityEngine.UI.Image;

[RequireComponent(typeof(Rigidbody2D), typeof(HealthSystem), typeof(PlayerDamageReceiver))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 12f;
    public float acceleration = 60f;
    public float deceleration = 80f;
    public float jumpForce = 18f;
    public float jetpackForce = 12.5f;

    [Header("Shooting")]
    public GameObject bulletPrefab;
    public GameObject flarePrefab;
    public Transform firePoint;
    public float fireRate = 0.25f;

    [Header("Flare Ammo")]
    [SerializeField, Min(0)] private int maxFlareAmmo = 10;
    [SerializeField, Min(0)] private int flareAmmo = 10;

    public int FlareAmmo => flareAmmo;
    public int MaxFlareAmmo => maxFlareAmmo;
    private GameObject activeFlare = null;

    [Header("Ground Check")]
    public Transform groundCheck;
    public float groundCheckDistance = 0.1f;
    public LayerMask groundLayer;

    [Header("Slope Handling")]
    [Tooltip("Max angle (degrees) considered walkable ground vs. a wall.")]
    public float maxSlopeAngle = 60f;
    [Tooltip("Extra downward push while grounded on a slope, keeps the player from bouncing on descents.")]
    public float slopeStickForce = 8f;

    // Raycast-based grounding (fast, predictive, decides isGrounded)
    private Vector2 raycastNormal = Vector2.up;

    private ContactPoint2D[] contactBuffer = new ContactPoint2D[8];
    private Vector2 contactNormal = Vector2.up;
    private bool hasFreshContact = false;
    private int framesSinceLastContact = 0;

    // Slope state, updated each ground check in HandleGroundAndSlope()
    private Vector2 groundNormal = Vector2.up;
    private float currentSlopeAngle;
    public bool isGrounded;
    private bool onSlope;

    private Rigidbody2D rb;
    private float defaultGravityScale;
    private float fireCooldown;
    private bool facingLeft = true;

    // ?? New Input System: cached input values read from callbacks ??
    private float targetLightAngle;
    [SerializeField] private float sharpness = 15f; // ~95% of the way in 0.2s
    [SerializeField] private GameObject flashlight;
    [SerializeField] private GameObject bodyLight;
    [SerializeField] private GameObject jets;

    private Vector2 moveInput;
    private SaveStation nearbySaveStation;
    private Vector2 EffectiveMoveInput
    {
        get
        {
            Vector2 input = moveInput;
            if (nearbySaveStation != null && Keyboard.current != null &&
                Keyboard.current.wKey.isPressed)
                input.y = 0f;

            return input;
        }
    }
    [SerializeField] private AudioClip stepA, stepB;
    [SerializeField, Range(0,1)] private float stepVolume = 0.08f;
    [SerializeField, Min(0.1f)] private float stepDistance = 4f;
    private AudioSource stepSource;
    [SerializeField] private AudioClip jumpClip, thrustClip;
    [SerializeField, Range(0,1)] private float thrustVolume = 0.1f;
    private AudioSource thrustSource;
    private bool thrustActive;
    private float stepProgress;
    private bool secondStep;
    private bool jumpPressed;
    private bool jumpHeld;
    private bool jumpPeaked;
    private bool flarePressed;
    private bool firePressed;
    private bool toggleLightPressed;
    private bool toggleLightHeld;
    private bool aimHeld;
    private bool jetpackHeld;

    public bool isStunned = false;

    private SpriteRenderer spriteRenderer;

    [SerializeField] private int fuel = 90;
    [SerializeField] private int maxFuel = 90;

    [SerializeField] private LightningBeam lightningBeam;
    
    private bool controlsEnabled = true;
    public bool ControlsEnabled => controlsEnabled;



    void Awake()
    {   
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        defaultGravityScale = rb.gravityScale;  
        maxFlareAmmo = Mathf.Max(0, maxFlareAmmo);
        flareAmmo = Mathf.Clamp(flareAmmo, 0, maxFlareAmmo);

        if (GetComponent<PlayerAnimationDriver>() == null)
            gameObject.AddComponent<PlayerAnimationDriver>();

        if (GetComponent<HealthSystem>() == null)
            gameObject.AddComponent<HealthSystem>();

        if (GetComponent<PlayerDamageReceiver>() == null)
            gameObject.AddComponent<PlayerDamageReceiver>();
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (((1 << collision.gameObject.layer) & groundLayer) == 0)
            return;

        int count = collision.GetContacts(contactBuffer);
        float bestDot = -1f;
        Vector2 bestNormal = Vector2.zero;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            Vector2 normal = contactBuffer[i].normal;
            float dot = Vector2.Dot(normal, Vector2.up);

            // Ignore contacts that are basically walls (near-horizontal normal)
            if (dot > bestDot && dot > 0.1f)
            {
                bestDot = dot;
                bestNormal = normal;
                found = true;
            }
        }

        if (found)
        {
            contactNormal = bestNormal;
            framesSinceLastContact = 0;
        }
    }

    // ?? Input System callbacks (wire these up in the Player Input component) ??
    // Set the Player Input component's Behavior to "Send Messages" and it will
    // call these automatically, or call them from an InputActionAsset directly.

    /// <summary>Called by PlayerInput when the Move action fires.</summary>
    public void OnMove(InputValue value)
    {
        moveInput = value.Get<Vector2>();
    }

    public void OnInteract(InputValue value)
    {
        if (value.isPressed && !isStunned)
            nearbySaveStation?.Interact(this);
    }

    private void Update()
    {
        if (isStunned || nearbySaveStation == null || Keyboard.current == null ||
            !Keyboard.current.wKey.wasPressedThisFrame)
            return;

        nearbySaveStation.Interact(this);
    }

    public void SetNearbySaveStation(SaveStation station)
    {
        nearbySaveStation = station;
    }

    public void ClearNearbySaveStation(SaveStation station)
    {
        if (nearbySaveStation == station)
            nearbySaveStation = null;
    }

    /// <summary>Called by PlayerInput when the Jump action fires.</summary>
    public void OnJump(InputValue value)
    {
        // GetButtonDown equivalent: only flag true on the press phase
        jumpPressed = jumpHeld = !isStunned && value.isPressed;
    }

    public void OnFlare(InputValue value)
    {
        flarePressed = !isStunned && value.isPressed;
    }

    /// <summary>Called by PlayerInput when the Fire action fires.</summary>
    public void OnFire(InputValue value)
    {
        // GetButton equivalent: track held state
        firePressed = !isStunned && value.isPressed;
    }

    public void OnAim(InputValue value)
    {
        aimHeld = !isStunned && value.isPressed;
    }

    public void OnLook(InputValue value)
    {
        /*Vector2 lightScreenPos = UnityEngine.Camera.main.WorldToScreenPoint(flashlight.transform.position);
        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();

        Vector2 lookDirection = (mouseScreenPos - lightScreenPos).normalized;
        float angle = Mathf.Atan2(lookDirection.y, lookDirection.x) * Mathf.Rad2Deg;
        flashlight.transform.rotation = Quaternion.Euler(0, 0, angle - 90);*/
    }

    public void OnJetpack(InputValue value)
    {
        jetpackHeld = !isStunned && value.isPressed;
    }

    public void OnToggleLight(InputValue value)
    {
        toggleLightPressed = toggleLightHeld = !isStunned && value.isPressed;
    }
    
    void FixedUpdate()
    {
        //if (isStunned) return;

        HandleAim();
        HandleGroundAndSlope();

        if (!isStunned)
            HandleMovement();

        HandleJetpack();
        HandleJump();
        HandleFootsteps();
        HandleFlare();
        HandleShooting();
        HandleToggleLight();
        HandleLight();

        fireCooldown -= Time.deltaTime;

        // Reset the one-frame jump flag after it has been consumed
        jumpPressed = false;
        firePressed = false;
        flarePressed = false;
        toggleLightPressed = false;
    }

    private void HandleFootsteps()
    {
        if (!rb.simulated || !controlsEnabled || isStunned || !isGrounded || jetpackHeld ||
            aimHeld || Mathf.Abs(moveInput.x) < 0.1f || Mathf.Abs(rb.linearVelocity.x) < 0.2f)
        {
            stepProgress = 0f;
            return;
        }
        stepProgress += Mathf.Abs(rb.linearVelocity.x) * Time.fixedDeltaTime;
        if (stepProgress < stepDistance) return;
        stepProgress = 0f;
        var clip = secondStep ? stepB : stepA;
        secondStep = !secondStep;
        PlayMovementSound(clip, stepVolume);
    }

    private void PlayMovementSound(AudioClip clip, float volume)
    {
        if (!clip) return;
        if (!stepSource)
        {
            stepSource = gameObject.AddComponent<AudioSource>();
            stepSource.playOnAwake = false;
        }
        stepSource.PlayOneShot(clip, volume);
    }

    public void PlayWalkedExit()
    {
        if (isGrounded && !isStunned && !jetpackHeld && Mathf.Abs(moveInput.x) > 0.1f && Mathf.Abs(rb.linearVelocity.x) > 0.2f)
            StartCoroutine(ExitSteps());
    }

    private System.Collections.IEnumerator ExitSteps()
    {
        PlayMovementSound(stepA, 0.06f);
        yield return new WaitForSeconds(0.85f * stepDistance / Mathf.Max(1f, moveSpeed));
        PlayMovementSound(stepB, 0.06f);
    }

    private void StopThrustSound()
    {
        if (thrustSource && thrustActive) thrustSource.Stop();
        thrustActive = false;
    }

    /// <summary>
    /// Casts ground rays and boxcasts to evaluate isGrounded and surface normal
    /// so movement/jumping can account for slopes.
    /// Runs once per FixedUpdate, before movement and jump logic use the result.
    /// </summary>
    void HandleGroundAndSlope()
    {
        float dynamicCheckDistance = groundCheckDistance + Mathf.Abs(rb.linearVelocity.x) * Time.fixedDeltaTime;

        Bounds b = GetComponent<Collider2D>().bounds;
        float checkDistance = 0.05f;
        float widthShrink = 0.02f; // avoids catching walls

        Vector2 size = new Vector2(b.size.x - widthShrink, b.size.y);
        RaycastHit2D hit = Physics2D.BoxCast(
            b.center,
            size,
            0f,
            Vector2.down,
            checkDistance,
            groundLayer
        );

        // Ground raycasts aligned with collider bounds
        float halfWidth = (b.size.x - widthShrink) * 0.5f;
        Vector2 rayOriginLeft = new Vector2(b.center.x - halfWidth, b.min.y + 0.02f);
        Vector2 rayOriginRight = new Vector2(b.center.x + halfWidth, b.min.y + 0.02f);

        RaycastHit2D hitLeft = Physics2D.Raycast(rayOriginLeft, Vector2.down, dynamicCheckDistance, groundLayer);
        RaycastHit2D hitRight = Physics2D.Raycast(rayOriginRight, Vector2.down, dynamicCheckDistance, groundLayer);

        bool hitAny = hit.collider != null || hitLeft.collider != null || hitRight.collider != null;

        if (hitAny)
        {
            // Prefer the closer hit's normal; if both hit, average them for a
            // smoother result across tile/curve boundaries.
            Vector2 normal;
            if (hitLeft.collider != null && hitRight.collider != null)
                normal = (hitLeft.normal + hitRight.normal).normalized;
            else if (hitLeft.collider != null)
                normal = hitLeft.normal;
            else if (hitRight.collider != null)
                normal = hitRight.normal;
            else
                normal = hit.normal;

            raycastNormal = normal;
            float raycastAngle = Vector2.Angle(raycastNormal, Vector2.up);

            // raycastAngle <= maxSlopeAngle is useful for slopes that are too steep to stand on
            bool isValidAngle = raycastAngle <= maxSlopeAngle;
            bool isJumpingUp = rb.linearVelocity.y > 0.1f && !onSlope && EffectiveMoveInput.x == 0;

            isGrounded = isValidAngle && !isJumpingUp;
        }
        else
        {
            isGrounded = false;
        }

        // --- Pick which normal to trust ---
        // Contacts are more accurate but a frame stale; only trust them if they
        // arrived recently (last 1-2 physics steps) so a contact from an old
        // collision doesn't linger after the player has left the ground.
        if (isGrounded && hasFreshContact && framesSinceLastContact <= 1)
        {
            groundNormal = contactNormal;
        }
        else if (isGrounded)
        {
            groundNormal = raycastNormal;
        }
        else
        {
            groundNormal = Vector2.up;
        }

        currentSlopeAngle = isGrounded ? Vector2.Angle(groundNormal, Vector2.up) : 0f;
        onSlope = isGrounded && currentSlopeAngle > 2f;

        // Age out the contact data; OnCollisionStay2D will refresh this to 0
        // if we're still actually touching something this physics step.
        framesSinceLastContact++;
        hasFreshContact = framesSinceLastContact <= 1;
    }

    public void SetControlsEnabled(bool enabled)
    {
        controlsEnabled = enabled;

        if (enabled)
            return;
        StopThrustSound();

        jumpHeld = false;
        aimHeld = false;
        jetpackHeld = false;

        if (jets != null)
            jets.SetActive(false);

        if (lightningBeam != null)
            lightningBeam.StopFiring();
    }

    void HandleJetpack()
    {
        // while jetpacking, increase change in x and/or y velocity based on input, and reduce fuel
        Vector2 input = EffectiveMoveInput;
        if (rb.simulated && jetpackHeld && input != Vector2.zero && fuel > 0)
        {
            if (!thrustActive && thrustClip)
            {
                if (!thrustSource) thrustSource = gameObject.AddComponent<AudioSource>();
                thrustSource.clip = thrustClip;
                thrustSource.volume = thrustVolume;
                thrustSource.loop = false;
                thrustSource.Play();
                thrustActive = true;
            }
            rb.gravityScale = defaultGravityScale;
            float angle = Mathf.Atan2(-input.y, -input.x) * Mathf.Rad2Deg;
            if (facingLeft)
                angle -= 180;

            jets.transform.rotation = Quaternion.Euler(0, 0, angle);
            jets.SetActive(true);

            rb.AddForce(input * jetpackForce);
            fuel -= 1;
        }
        else
        {
            StopThrustSound();
            jets.SetActive(false);
        }
    }

    void HandleAim()
    {
        if (aimHeld && isGrounded)
        {
            if (EffectiveMoveInput.x > 0 && facingLeft) Flip();
            else if (EffectiveMoveInput.x < 0 && !facingLeft) Flip();

            // TODO: gun and eyes should follow aim direction
        }
    }

    void HandleMovement()
    {
        Vector2 input = EffectiveMoveInput;

        // moveInput.x replaces Input.GetAxisRaw("Horizontal")
        if (isGrounded)
        {
            float maxSpeed = (jetpackHeld && fuel > 0) ? moveSpeed * 2f : moveSpeed;

            if (onSlope && !jumpHeld)
            {
                rb.gravityScale = 0f;

                // Redirect horizontal input along the slope surface so the
                // player accelerates parallel to the ground instead of
                // straight sideways, which would fight the collider on
                // steeper curves/ramps.
                Vector2 slopeDir = new Vector2(groundNormal.y, -groundNormal.x);
                Vector2 targetDir = slopeDir * input.x;

                if (!aimHeld && input.x != 0)
                {
                    Vector2 targetVelocity = targetDir * maxSpeed;
                    rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, targetVelocity, acceleration * Time.fixedDeltaTime);

                    // Keep the player stuck to descending slopes instead of momentarily
                    // going airborne over convex bumps.
                    if (rb.linearVelocity.y <= 0f)
                        rb.linearVelocityY -= slopeStickForce * Time.fixedDeltaTime;
                }
                else
                {
                    rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, Vector2.zero, deceleration * Time.fixedDeltaTime);
                }
            }
            else
            {
                rb.gravityScale = defaultGravityScale;

                if (!aimHeld && input.x != 0)
                {
                    float targetX = input.x * maxSpeed;
                    float newX = Mathf.MoveTowards(rb.linearVelocity.x, targetX, acceleration * Time.fixedDeltaTime);
                    rb.linearVelocity = new Vector2(newX, rb.linearVelocity.y);
                }
                else
                {
                    // simple friction when no input
                    float newX = Mathf.MoveTowards(rb.linearVelocity.x, 0f, deceleration * Time.fixedDeltaTime);
                    rb.linearVelocity = new Vector2(newX, rb.linearVelocity.y);
                }
            }

            if (!onSlope && !jumpHeld && rb.linearVelocity.y > 0f)
            {
                rb.linearVelocityY = 0;
            }

            // TODO: potential for increased fuel regen when standing still
            /*if (fuel < maxFuel)
                fuel = Mathf.Min(fuel + 5, maxFuel);*/

            // fuel should regen when grounded and not jetpacking
            if (fuel < maxFuel && !jetpackHeld)
                fuel = Mathf.Min(fuel + 5, maxFuel);
        }
        else
        {
            rb.gravityScale = defaultGravityScale;

            if (!aimHeld && input.x != 0)
            {
                float maxSpeed = (jetpackHeld && fuel > 0) ? moveSpeed * 2f : moveSpeed;
                float targetX = input.x * maxSpeed;
                float newX = Mathf.MoveTowards(rb.linearVelocity.x, targetX, acceleration * Time.fixedDeltaTime);
                rb.linearVelocity = new Vector2(newX, rb.linearVelocity.y);
            }
        }

        if ((input.x > 0 && facingLeft) || input.x < 0 && !facingLeft)
            Flip();

        SetLightAngle();
    }

    void HandleLight()
    {
        float current = flashlight.transform.eulerAngles.z;
        if (Mathf.Abs(Mathf.DeltaAngle(current, targetLightAngle)) < 0.1f)
        {
            flashlight.transform.rotation = Quaternion.Euler(0f, 0f, targetLightAngle); // snap when close
            return;
        }
        float blend = 1f - Mathf.Exp(-sharpness * Time.deltaTime);
        float angle = Mathf.LerpAngle(current, targetLightAngle, blend);
        flashlight.transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    void SetLightAngle()
    {
        Vector2 input = EffectiveMoveInput;
        if (input != Vector2.zero)
        {
            float angle = Mathf.Atan2(input.y, input.x) * Mathf.Rad2Deg;
            targetLightAngle = angle - 90;
        }
        else
            targetLightAngle = facingLeft ? 90 : -90;
    }

    void HandleJump()
    {
        // Ground/slope state is now computed once per frame in HandleGroundAndSlope(),
        // called earlier in FixedUpdate, so isGrounded is already up to date here.

        // Blend jump direction toward the ground normal so jumping off a
        // slope gives a natural push instead of always firing straight up.
        //Vector2 jumpDir = onSlope ? Vector2.Lerp(Vector2.up, groundNormal, 0.5f).normalized : Vector2.up; 

        if (jumpPressed && isGrounded)
        {
            if (rb.simulated) PlayMovementSound(jumpClip, 0.08f);
            jumpPeaked = false;
            isGrounded = false;
            rb.gravityScale = defaultGravityScale;

            Vector2 jumpDir = Vector2.up;
            Vector2 launchVelocity = jumpDir * jumpForce;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x + launchVelocity.x, launchVelocity.y);
            //AudioManager.Instance.PlayJump();
        }
        if (!jumpPeaked)
        {
            if ((!jumpHeld && !jetpackHeld) && rb.linearVelocity.y > 0)
            {
                rb.linearVelocityY = 0;
                jumpPeaked = true;
            }
        }
    }

    void HandleShooting()
    {
        if (firePressed && fireCooldown <= 0f)
        {
            //lightningBeam.StartFiring();
            fireCooldown = fireRate;
            // Spawn from firePoint if assigned, otherwise fall back to transform
            Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
            Vector2 input = EffectiveMoveInput;
            Vector2 spawnDir = input != Vector2.zero ? input : (facingLeft ? Vector3.left : Vector3.right);
            Instantiate(bulletPrefab, spawnPos, Quaternion.identity)
                .GetComponent<Bullet>().SetDirection(spawnDir);
            //AudioManager.Instance.PlayShoot();
        }
    }

    void HandleFlare()
    {
        if (!flarePressed || fireCooldown > 0f || flareAmmo <= 0 || flarePrefab == null || activeFlare)
            return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Vector2 input = EffectiveMoveInput;
        Vector2 spawnDir = input != Vector2.zero ? input : (facingLeft ? Vector3.left : Vector3.right);
        activeFlare = Instantiate(flarePrefab, spawnPos, Quaternion.identity);
        Flare flare = activeFlare.GetComponent<Flare>();

        flare.SetDirection(spawnDir);
        flareAmmo--;
        fireCooldown = fireRate * 2f;
    }

    public bool AddFlareAmmo(int amount)
    {
        if (amount <= 0 || flareAmmo >= maxFlareAmmo)
            return false;

        flareAmmo = Mathf.Min(maxFlareAmmo, flareAmmo + amount);
        return true;
    }

    void HandleToggleLight()
    {
        if (!toggleLightPressed)
            return;

        StartCoroutine(ToggleLight());
    }

    // turn off the light that is on first, then turn on the other light after a short delay
    IEnumerator ToggleLight()
    {
        // switch between flashlight and body light
        GameObject firstLight = flashlight.activeSelf ? flashlight : bodyLight;

        if (firstLight == flashlight)
        {
            flashlight.SetActive(!flashlight.activeSelf);
            while (toggleLightHeld)
                yield return null;

            bodyLight.GetComponent<Light2D>().intensity = 1f;
        }
        else
        {
            // body light should always be on, but its intensity will be reduced when flashlight is on
            bodyLight.GetComponent<Light2D>().intensity = 0.05f;
            while (toggleLightHeld)
                yield return null;

            flashlight.SetActive(!flashlight.activeSelf);
        }
    }

    void Flip()
    {
        facingLeft = !facingLeft;
        transform.localScale = new Vector3(
            -transform.localScale.x,
            transform.localScale.y,
            transform.localScale.z);
    }
}
