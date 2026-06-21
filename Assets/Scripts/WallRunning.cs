using UnityEngine;

public class WallRunning : MonoBehaviour
{
    [Header("Wall Running")]
    public LayerMask whatIsWall;
    public LayerMask whatIsGround;
    public float wallRunForce   = 80f;
    public float wallStickForce = 30f;
    public float wallRunSpeed   = 6f;
    public float maxWallRunTime = 2f;

    [Header("Wall Stay")]
    public float wallStayTime  = 1.5f;
    private float wallStayTimer;
    private bool isWallStaying = false;

    [Header("Vertical Control (Lihat Kamera)")]
    public float verticalWallSpeed  = 5f;     // kecepatan max naik/turun di tembok
    public float pitchDeadzone      = 10f;    // derajat toleransi sebelum mulai naik/turun
    public bool  invertVerticalLook = false;  // centang ini kalau arahnya kebalik
    public playerCam cam;                     // auto-assign di Start()

    [Header("Wall Jump")]
    public float wallJumpUpForce   = 7f;
    public float wallJumpSideForce = 14f;
    public float wallAttachDelay   = 0.2f;
    private float wallAttachTimer  = 0f;
    private bool readyToWallJump   = true;

    [Header("Vault")]
    public float vaultUpperRayOffset   = 0.8f;
    public float vaultLowerRayOffset   = 0.1f;
    public float vaultCheckDistance    = 0.9f;
    public float vaultUpForce          = 8f;
    public float vaultForwardForce     = 5f;
    public float vaultSphereCastRadius = 0.3f;
    public float vaultSphereCastHeight = 1.5f;
    private bool isVaulting            = false;
    private float vaultTimer           = 0f;
    public float vaultDuration         = 0.3f;

    [Header("Ledge Climb (Mantle Otomatis)")]
    public float ledgeUpperCheckHeight   = 1.6f;  // tinggi cek dari kaki untuk cari celah di atas tembok
    public float ledgeForwardDistance    = 0.6f;
    public float ledgeSurfaceSearchRange = 1.5f;
    public float ledgeClimbSpeed         = 8f;
    private bool isClimbingLedge         = false;
    private Vector3 ledgeTargetPos;

    [Header("Stick & Corner")]
    public float wallCheckDistance = 0.8f;
    public float cornerSnapDistance = 1.2f;
    public float cornerGraceTime   = 0.15f;
    private float cornerGraceTimer = 0f;
    public float normalBlendSpeed  = 12f;

    [Header("Detection")]
    public float minJumpHeight = 1.5f;

    private RaycastHit leftWallHit, rightWallHit;
    private RaycastHit frontWallHit, frontLeftWallHit, frontRightWallHit;
    private RaycastHit backLeftWallHit, backRightWallHit;
    private bool wallLeft, wallRight, wallFront;
    private bool wallFrontLeft, wallFrontRight;
    private bool wallBackLeft, wallBackRight;

    public bool WallRight { get { return wallRight; } }
    public bool WallLeft  { get { return wallLeft;  } }

    private Vector3 currentWallNormal = Vector3.zero;
    private Vector3 rawWallNormal     = Vector3.zero;

    [Header("References")]
    public Transform orientation;
    public PlayerMovement pm;
    private Rigidbody rb;

    private float wallRunTimer;

    void Start()
    {
        rb  = GetComponent<Rigidbody>();
        pm  = GetComponent<PlayerMovement>();
        if (cam == null) cam = GetComponentInChildren<playerCam>();
    }

    void Update()
    {
        CheckForWall();
        StateMachine();
        CheckVault();
        CheckLedge();

        if (wallAttachTimer > 0f)
            wallAttachTimer -= Time.deltaTime;
    }

    void FixedUpdate()
    {
        if (pm.wallrunning)  WallRunningMovement();
        if (isWallStaying)   WallStayMovement();
        if (isVaulting)      VaultMovement();
        if (isClimbingLedge) LedgeClimbMovement();

        if (rawWallNormal != Vector3.zero)
            currentWallNormal = Vector3.Lerp(currentWallNormal, rawWallNormal, Time.fixedDeltaTime * normalBlendSpeed);

        // ✅ Beritahu PlayerMovement supaya tidak fight saat WallRunning kontrol penuh
        pm.isBusyOnWall = pm.wallrunning || isWallStaying || isVaulting || isClimbingLedge;
    }

    // ─────────────────────────────────────────
    // VERTICAL CONTROL VIA CAMERA PITCH
    // ─────────────────────────────────────────
    float GetVerticalInputFromCamera()
    {
        if (cam == null) return 0f;

        float pitch = cam.GetPitch(); // negatif = lihat atas, positif = lihat bawah
        if (invertVerticalLook) pitch = -pitch;

        if (Mathf.Abs(pitch) <= pitchDeadzone) return 0f;

        float magnitude = (Mathf.Abs(pitch) - pitchDeadzone) / (90f - pitchDeadzone);
        float sign = pitch < 0 ? 1f : -1f; // lihat atas (negatif) = naik

        return sign * Mathf.Clamp01(magnitude);
    }

    void CheckForWall()
    {
        float d  = wallCheckDistance;
        float cd = cornerSnapDistance;

        wallRight      = Physics.Raycast(transform.position,  orientation.right,                                   out rightWallHit,     d,  whatIsWall);
        wallLeft       = Physics.Raycast(transform.position, -orientation.right,                                   out leftWallHit,      d,  whatIsWall);
        wallFront      = Physics.Raycast(transform.position,  orientation.forward,                                 out frontWallHit,     d,  whatIsWall);
        wallFrontRight = Physics.Raycast(transform.position, (orientation.forward + orientation.right).normalized, out frontRightWallHit, cd, whatIsWall);
        wallFrontLeft  = Physics.Raycast(transform.position, (orientation.forward - orientation.right).normalized, out frontLeftWallHit,  cd, whatIsWall);
        wallBackRight  = Physics.Raycast(transform.position, (-orientation.forward + orientation.right).normalized, out backRightWallHit, cd, whatIsWall);
        wallBackLeft   = Physics.Raycast(transform.position, (-orientation.forward - orientation.right).normalized, out backLeftWallHit,  cd, whatIsWall);

        if      (wallRight)      rawWallNormal = rightWallHit.normal;
        else if (wallLeft)       rawWallNormal = leftWallHit.normal;
        else if (wallFrontRight) rawWallNormal = frontRightWallHit.normal;
        else if (wallFrontLeft)  rawWallNormal = frontLeftWallHit.normal;
        else if (wallFront)      rawWallNormal = frontWallHit.normal;
        else if (wallBackRight)  rawWallNormal = backRightWallHit.normal;
        else if (wallBackLeft)   rawWallNormal = backLeftWallHit.normal;
        else                     rawWallNormal = Vector3.zero;
    }

    void CheckVault()
    {
        if (!pm.wallrunning || isVaulting) return;

        Vector3 origin      = transform.position;
        Vector3 upperOrigin = origin + Vector3.up * vaultUpperRayOffset;
        Vector3 lowerOrigin = origin + Vector3.up * vaultLowerRayOffset;

        bool upperHit = Physics.Raycast(upperOrigin, orientation.forward, vaultCheckDistance, whatIsWall);
        bool lowerHit = Physics.Raycast(lowerOrigin, orientation.forward, vaultCheckDistance, whatIsWall);

        if (!upperHit && lowerHit)
        {
            bool roomAbove = !Physics.SphereCast(
                origin + Vector3.up * vaultLowerRayOffset,
                vaultSphereCastRadius, Vector3.up, out _,
                vaultSphereCastHeight, whatIsWall
            );
            if (roomAbove) StartVault();
        }
    }

    // ─────────────────────────────────────────
    // LEDGE CLIMB — otomatis, tanpa key
    // ─────────────────────────────────────────
    void CheckLedge()
    {
        if (isClimbingLedge) return;
        if (!(pm.wallrunning || isWallStaying)) return;

        Vector3 lowerOrigin = transform.position;
        Vector3 upperOrigin = transform.position + Vector3.up * ledgeUpperCheckHeight;

        bool blockedAtBody = Physics.Raycast(lowerOrigin, orientation.forward, ledgeForwardDistance, whatIsWall);
        bool blockedAtHead = Physics.Raycast(upperOrigin, orientation.forward, ledgeForwardDistance, whatIsWall);

        // ✅ Tembok berhenti sebelum tinggi kepala → ada ledge di atas
        if (blockedAtBody && !blockedAtHead)
        {
            Vector3 searchOrigin = upperOrigin + orientation.forward * ledgeForwardDistance;

            if (Physics.Raycast(searchOrigin, Vector3.down, out RaycastHit ledgeHit, ledgeSurfaceSearchRange, whatIsWall | whatIsGround))
            {
                StartLedgeClimb(ledgeHit.point);
            }
        }
    }

    void StartLedgeClimb(Vector3 ledgePoint)
    {
        isClimbingLedge = true;
        StopAll();

        rb.useGravity     = false;
        rb.linearVelocity = Vector3.zero;

        ledgeTargetPos = ledgePoint + Vector3.up * 0.1f + orientation.forward * 0.4f;
    }

    void LedgeClimbMovement()
    {
        Vector3 newPos = Vector3.MoveTowards(rb.position, ledgeTargetPos, ledgeClimbSpeed * Time.fixedDeltaTime);
        rb.MovePosition(newPos);

        if (Vector3.Distance(rb.position, ledgeTargetPos) < 0.05f)
        {
            isClimbingLedge   = false;
            rb.useGravity     = true;
            rb.linearVelocity = Vector3.zero;
        }
    }

    bool TouchingAnyWall()
    {
        return wallLeft || wallRight || wallFront ||
               wallFrontLeft || wallFrontRight ||
               wallBackLeft  || wallBackRight;
    }

    bool AboveGround()
    {
        return !Physics.Raycast(transform.position, Vector3.down, minJumpHeight, whatIsGround);
    }

    void StateMachine()
    {
        if (isVaulting || isClimbingLedge) return;

        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        float forwardV = Mathf.Max(0f, v);

        bool pressingIntoWall = (wallRight && h > 0.1f) || (wallLeft && h < -0.1f);
        bool canAttach        = wallAttachTimer <= 0f;
        bool anyWall          = TouchingAnyWall();

        if (anyWall && AboveGround() && canAttach)
        {
            cornerGraceTimer = cornerGraceTime;

            if (pressingIntoWall && forwardV < 0.1f)
            {
                if (!isWallStaying) StartWallStay();
            }
            else if (forwardV > 0.1f || (!pressingIntoWall && Mathf.Abs(h) > 0.1f))
            {
                if (isWallStaying)   StopWallStay();
                if (!pm.wallrunning) StartWallRun();
            }
            else
            {
                StopAll();
            }

            if (Input.GetKeyDown(KeyCode.Space) && readyToWallJump)
                WallJump();
        }
        else if (pm.wallrunning || isWallStaying)
        {
            cornerGraceTimer -= Time.deltaTime;

            if (cornerGraceTimer > 0f && canAttach)
            {
                rb.useGravity = false;
                rb.AddForce(-currentWallNormal * wallStickForce, ForceMode.Force);
            }
            else
            {
                StopAll();
            }
        }
    }

    void StartWallRun()
    {
        pm.wallrunning    = true;
        rb.useGravity     = false;
        wallRunTimer      = maxWallRunTime;
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
    }

    void StopWallRun()
    {
        pm.wallrunning = false;
        rb.useGravity  = true;
    }

    void WallRunningMovement()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Mathf.Max(0f, Input.GetAxisRaw("Vertical"));

        Vector3 inputDir      = (orientation.forward * v + orientation.right * h).normalized;
        Vector3 moveAlongWall = Vector3.ProjectOnPlane(inputDir, currentWallNormal).normalized;

        if (moveAlongWall.magnitude > 0.1f)
            rb.AddForce(moveAlongWall * wallRunForce, ForceMode.Force);

        // ✅ Vertikal dikontrol via arah kamera, bukan key
        float vertical = GetVerticalInputFromCamera() * verticalWallSpeed;
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, vertical, rb.linearVelocity.z);

        rb.AddForce(-currentWallNormal * wallStickForce, ForceMode.Force);

        if (wallFront && !wallRight && !wallLeft)
        {
            Vector3 steerDir = Vector3.Cross(Vector3.up, frontWallHit.normal);
            if (h < 0) steerDir = -steerDir;
            rb.AddForce(steerDir * 40f, ForceMode.Force);
        }

        Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        if (flatVel.magnitude > wallRunSpeed)
        {
            Vector3 limited   = flatVel.normalized * wallRunSpeed;
            rb.linearVelocity = new Vector3(limited.x, rb.linearVelocity.y, limited.z);
        }

        wallRunTimer -= Time.fixedDeltaTime;
        if (wallRunTimer <= 0) StopWallRun();
    }

    void StartWallStay()
    {
        isWallStaying     = true;
        rb.useGravity     = false;
        wallStayTimer     = wallStayTime;
        rb.linearVelocity = Vector3.zero;
    }

    void StopWallStay()
    {
        isWallStaying = false;
        rb.useGravity = true;
    }

    void WallStayMovement()
    {
        float vertical = GetVerticalInputFromCamera() * verticalWallSpeed;
        rb.linearVelocity = new Vector3(0f, vertical, 0f);

        rb.AddForce(-currentWallNormal * wallStickForce, ForceMode.Force);

        wallStayTimer -= Time.fixedDeltaTime;
        if (wallStayTimer <= 0)
        {
            StopWallStay();
            rb.AddForce(Vector3.down * 3f, ForceMode.Impulse);
        }
    }

    void StartVault()
    {
        isVaulting        = true;
        vaultTimer        = vaultDuration;
        StopAll();
        rb.linearVelocity = Vector3.zero;
        rb.useGravity     = false;

        Vector3 vaultForce = Vector3.up * vaultUpForce + orientation.forward * vaultForwardForce;
        rb.AddForce(vaultForce, ForceMode.Impulse);
    }

    void VaultMovement()
    {
        vaultTimer -= Time.fixedDeltaTime;

        if (vaultTimer <= 0f)
        {
            isVaulting    = false;
            rb.useGravity = true;
        }
        else
        {
            rb.useGravity = false;
        }
    }

    void WallJump()
    {
        readyToWallJump = false;

        Vector3 forceToApply = currentWallNormal * wallJumpSideForce + Vector3.up * wallJumpUpForce;

        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        rb.AddForce(forceToApply, ForceMode.Impulse);

        StopAll();
        wallAttachTimer = wallAttachDelay;
        Invoke(nameof(ResetWallJump), wallAttachDelay + 0.05f);
    }

    void ResetWallJump()
    {
        readyToWallJump = true;
    }

    void StopAll()
    {
        if (pm.wallrunning) StopWallRun();
        if (isWallStaying)  StopWallStay();
    }
}