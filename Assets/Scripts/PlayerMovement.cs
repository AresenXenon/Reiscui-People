using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 5f;
    public float runSpeed = 10f;
    public float crouchSpeed = 2.5f;
    public float groundDrag = 5f;
    public float airDrag = 0.5f;

    [Header("Jump")]
    public float jumpForce = 7f;
    public float jumpCooldown = 0.3f;

    [Header("Crouch")]
    public float crouchYScale = 0.5f;
    public float crouchTransitionSpeed = 10f;
    private float originalYScale;
    private bool isCrouching = false;

    [Header("Slope")]
    public float maxSlopeAngle = 45f;
    private RaycastHit slopeHit;
    private bool exitingSlope = false;

    [Header("Custom Gravity")]
    public float gravityScale = 2.5f;
    public float fallMultiplier = 2.5f;
    public float lowJumpMultiplier = 2f;

    [Header("Ground Check")]
    public float playerHeight = 2f;
    public LayerMask groundLayer;

    [Header("Reference")]
    public Transform orientation;

    // ✅ Flag yang dikontrol WallRunning.cs
    [HideInInspector] public bool wallrunning;
    [HideInInspector] public bool isBusyOnWall; // true saat wallrun/stay/vault/ledge climb aktif

    float horizontalInput;
    float verticalInput;

    Rigidbody rb;
    bool grounded;
    bool readyToJump = true;

    readonly float gravity = Physics.gravity.y;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true;
        rb.useGravity = false;
        originalYScale = transform.localScale.y;
    }

    void Update()
    {
        GetInput();
        CheckGround();
        HandleCrouch();

        // ✅ Drag tidak diatur saat WallRunning sedang kontrol penuh
        if (!isBusyOnWall) HandleDrag();

        if (Input.GetKey(KeyCode.Space) && readyToJump && grounded && !isBusyOnWall)
        {
            readyToJump = false;
            Jump();
            Invoke(nameof(ResetJump), jumpCooldown);
        }
    }

    void FixedUpdate()
    {
        // ✅ KUNCI FIX KAKU: kalau WallRunning sedang aktif, PlayerMovement diam total.
        // Tidak ada lagi force/gravity yang fight dengan WallRunning.
        if (isBusyOnWall) return;

        MovePlayer();
        ApplyCustomGravity();
    }

    void GetInput()
    {
        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput   = Input.GetAxisRaw("Vertical");
    }

    void CheckGround()
    {
        grounded = Physics.Raycast(transform.position, Vector3.down, playerHeight * 0.5f + 0.2f, groundLayer);
    }

    void HandleDrag()
    {
        rb.linearDamping = grounded ? groundDrag : airDrag;
    }

    void HandleCrouch()
    {
        if (Input.GetKeyDown(KeyCode.C)) isCrouching = true;
        if (Input.GetKeyUp(KeyCode.C))   isCrouching = false;

        if (Input.GetKeyDown(KeyCode.C))
            rb.AddForce(Vector3.down * 5f, ForceMode.Impulse);

        float targetY = isCrouching ? originalYScale * crouchYScale : originalYScale;
        transform.localScale = new Vector3(
            transform.localScale.x,
            Mathf.Lerp(transform.localScale.y, targetY, Time.deltaTime * crouchTransitionSpeed),
            transform.localScale.z
        );
    }

    void MovePlayer()
    {
        Vector3 moveDirection = orientation.forward * verticalInput + orientation.right * horizontalInput;

        float speed = isCrouching ? crouchSpeed
                    : Input.GetKey(KeyCode.LeftShift) ? runSpeed
                    : walkSpeed;

        if (OnSlope() && !exitingSlope)
        {
            Vector3 slopeMoveDir = GetSlopeMoveDirection(moveDirection);
            rb.AddForce(slopeMoveDir * speed * 10f, ForceMode.Force);

            if (rb.linearVelocity.y > 0)
                rb.AddForce(Vector3.down * 80f, ForceMode.Force);
        }
        else if (grounded)
        {
            rb.AddForce(moveDirection.normalized * speed * 10f, ForceMode.Force);
        }
        else
        {
            rb.AddForce(moveDirection.normalized * speed * 10f * 0.4f, ForceMode.Force);
        }

        rb.useGravity = !OnSlope();
        LimitSpeed(speed);
    }

    void LimitSpeed(float maxSpeed)
    {
        if (OnSlope() && !exitingSlope)
        {
            if (rb.linearVelocity.magnitude > maxSpeed)
                rb.linearVelocity = rb.linearVelocity.normalized * maxSpeed;
            return;
        }

        Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        if (flatVel.magnitude > maxSpeed)
        {
            Vector3 limitedVel = flatVel.normalized * maxSpeed;
            // ✅ Lerp halus, bukan snap instan — biar tidak terasa kaku/nyendat
            Vector3 smoothed = Vector3.Lerp(flatVel, limitedVel, Time.fixedDeltaTime * 10f);
            rb.linearVelocity = new Vector3(smoothed.x, rb.linearVelocity.y, smoothed.z);
        }
    }

    bool OnSlope()
    {
        if (Physics.Raycast(transform.position, Vector3.down, out slopeHit, playerHeight * 0.5f + 0.3f, groundLayer))
        {
            float angle = Vector3.Angle(Vector3.up, slopeHit.normal);
            return angle < maxSlopeAngle && angle != 0;
        }
        return false;
    }

    Vector3 GetSlopeMoveDirection(Vector3 direction)
    {
        return Vector3.ProjectOnPlane(direction, slopeHit.normal).normalized;
    }

    void Jump()
    {
        exitingSlope = true;
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
    }

    void ResetJump()
    {
        readyToJump = true;
        exitingSlope = false;
    }

    void ApplyCustomGravity()
    {
        if (OnSlope() && !exitingSlope) return;
        if (grounded && rb.linearVelocity.y < 0) return;

        if (rb.linearVelocity.y < 0)
            rb.AddForce(Vector3.up * gravity * (fallMultiplier - 1) * gravityScale, ForceMode.Acceleration);
        else if (rb.linearVelocity.y > 0 && !Input.GetKey(KeyCode.Space))
            rb.AddForce(Vector3.up * gravity * (lowJumpMultiplier - 1) * gravityScale, ForceMode.Acceleration);

        rb.AddForce(Vector3.up * gravity * (gravityScale - 1), ForceMode.Acceleration);
    }
}