using UnityEngine;
using System.Collections;

public class Swing : MonoBehaviour
{
    // ─────────────────────────────────────────
    // REFERENCES
    // ─────────────────────────────────────────
    [Header("References")]
    public Transform    cam;
    public Transform    gunTipRight;
    public Transform    gunTipLeft;
    public LayerMask    whatIsSwingable;
    public LineRenderer lrRight;
    public LineRenderer lrLeft;
    public LayerMask    groundLayer;
    private Rigidbody   rb;
    private PlayerMovement pm;

    // ─────────────────────────────────────────
    // SWING PHYSICS
    // ─────────────────────────────────────────
    [Header("Swing Physics")]
    public float maxSwingDistance    = 40f;
    public float ropeSpring          = 8f;
    public float ropeDamper          = 6f;
    public float ropeMassScale       = 4f;

    [Header("Swing Feel")]
    public float initialPullForce    = 30f;
    public float pullUpwardBias      = 1.2f;
    public float airControlForce     = 14f;
    public float maxSwingSpeed       = 30f;
    // Counter gravity saat swing — 0 = gravity penuh, 1 = tidak ada gravity
    public float swingGravityCounter = 0.6f;

    // ─────────────────────────────────────────
    // WEB PREDICTION
    // ─────────────────────────────────────────
    [Header("Web Prediction")]
    public float predictionRadius    = 2.5f;
    public Transform predictionDot;
    private RaycastHit predictionHit;

    // ─────────────────────────────────────────
    // WEB LENGTH CONTROL
    // ─────────────────────────────────────────
    [Header("Web Length")]
    public float webChangeSpeed      = 10f;
    public float minWebLength        = 3f;
    public KeyCode shortenWebKey     = KeyCode.F;
    public KeyCode lengthenWebKey    = KeyCode.V;

    // ─────────────────────────────────────────
    // RELEASE
    // ─────────────────────────────────────────
    [Header("Release")]
    public float releaseBoostForce   = 16f;
    public float releaseUpwardBias   = 1.0f;

    // ─────────────────────────────────────────
    // GROUNDED
    // ─────────────────────────────────────────
    [Header("Grounded")]
    public float groundCheckDist     = 1.2f;
    public float minHeightToSwing    = 0.3f;

    // ─────────────────────────────────────────
    // CAMERA EFFECTS
    // ─────────────────────────────────────────
    [Header("Camera Effects")]
    public float swingFov             = 88f;
    public float normalFov            = 70f;
    public float fovSmoothSpeed       = 4f;
    public float swingTiltAmount      = 7f;
    public float tiltSmoothSpeed      = 4f;
    public float cameraShakeIntensity = 0.025f;
    public float cameraShakeDuration  = 0.08f;
    private Camera playerCam;
    private float  currentTilt        = 0f;
    private bool   isShaking          = false;

    // ─────────────────────────────────────────
    // WEB VISUAL
    // ─────────────────────────────────────────
    [Header("Web Visual")]
    public int   webSegments         = 24;
    public float webWaveAmplitude    = 0.35f;
    public float webWaveFrequency    = 3f;
    public float webSettleTime       = 0.2f;
    private float webSettleTimerR    = 0f;
    private float webSettleTimerL    = 0f;

    // ─────────────────────────────────────────
    // INPUT
    // ─────────────────────────────────────────
    [Header("Input")]
    public KeyCode rightWebKey       = KeyCode.R;
    public KeyCode leftWebKey        = KeyCode.T;

    // ─────────────────────────────────────────
    // COOLDOWN
    // ─────────────────────────────────────────
    [Header("Cooldown")]
    public float swingCd             = 0.2f;
    private float cdRight            = 0f;
    private float cdLeft             = 0f;

    // ─────────────────────────────────────────
    // INTERNAL STATE
    // ─────────────────────────────────────────
    private SpringJoint jointRight;
    private SpringJoint jointLeft;
    private Vector3     swingPointRight;
    private Vector3     swingPointLeft;
    private bool        swingingRight   = false;
    private bool        swingingLeft    = false;
    private float       webLenRight;
    private float       webLenLeft;

    // ─────────────────────────────────────────
    void Start()
    {
        rb        = GetComponent<Rigidbody>();
        pm        = GetComponent<PlayerMovement>();
        playerCam = cam.GetComponent<Camera>();

        if (playerCam != null) playerCam.fieldOfView = normalFov;

        SetupLR(lrRight, webSegments);
        SetupLR(lrLeft,  webSegments);

        if (predictionDot != null)
            predictionDot.gameObject.SetActive(false);
    }

    void SetupLR(LineRenderer lr, int segments)
    {
        if (lr == null) return;
        lr.positionCount = segments;
        lr.enabled       = false;
    }

    void Update()
    {
        if (cdRight > 0f) cdRight -= Time.deltaTime;
        if (cdLeft  > 0f) cdLeft  -= Time.deltaTime;

        HandleInput();
        HandleWebLength();
        UpdatePrediction();
        HandleCameraEffects();
    }

    void FixedUpdate()
    {
        if (swingingRight || swingingLeft)
        {
            ApplySwingControl();
            ClampSpeed();
            CounterGravity();
        }
        else
        {
            // ✅ Saat tidak swing tapi masih di udara
            // tahan sedikit supaya player punya waktu tembak swing berikutnya
            if (!IsGrounded() && rb.linearVelocity.y < 0)
            {
                rb.AddForce(Vector3.up * Mathf.Abs(Physics.gravity.y) * 0.4f,
                    ForceMode.Acceleration);
            }
        }
    }

    void LateUpdate()
    {
        if (swingingRight && lrRight != null)
            DrawWeb(lrRight, gunTipRight, swingPointRight, ref webSettleTimerR);
        if (swingingLeft && lrLeft != null)
            DrawWeb(lrLeft, gunTipLeft, swingPointLeft, ref webSettleTimerL);
    }

    // ─────────────────────────────────────────
    // GROUNDED CHECK
    // ─────────────────────────────────────────
    bool IsGrounded()
    {
        return Physics.CheckSphere(
            transform.position + Vector3.down * (groundCheckDist - 0.1f),
            0.2f, groundLayer);
    }

    bool IsHighEnough()
    {
        bool grounded         = IsGrounded();
        bool movingVertically = Mathf.Abs(rb.linearVelocity.y) > 0.5f;
        return !grounded || movingVertically;
    }

    // ─────────────────────────────────────────
    // INPUT
    // ─────────────────────────────────────────
    void HandleInput()
    {
        bool canSwing = IsHighEnough();

        if (Input.GetKeyDown(rightWebKey) && cdRight <= 0f && canSwing && !swingingRight)
            StartSwing(ref swingingRight, ref jointRight, ref swingPointRight,
                ref webLenRight, lrRight, gunTipRight, true);

        if (Input.GetKeyUp(rightWebKey) && swingingRight)
            StopSwing(ref swingingRight, ref jointRight, lrRight, ref cdRight);

        if (Input.GetKeyDown(leftWebKey) && cdLeft <= 0f && canSwing && !swingingLeft)
            StartSwing(ref swingingLeft, ref jointLeft, ref swingPointLeft,
                ref webLenLeft, lrLeft, gunTipLeft, false);

        if (Input.GetKeyUp(leftWebKey) && swingingLeft)
            StopSwing(ref swingingLeft, ref jointLeft, lrLeft, ref cdLeft);
    }

    // ─────────────────────────────────────────
    // START SWING
    // ─────────────────────────────────────────
    void StartSwing(
        ref bool        isSwinging,
        ref SpringJoint joint,
        ref Vector3     point,
        ref float       webLen,
        LineRenderer    lr,
        Transform       gunTip,
        bool            isRight)
    {
        RaycastHit hit;
        bool       hitSomething;

        if (predictionHit.point != Vector3.zero)
        {
            hit          = predictionHit;
            hitSomething = true;
        }
        else
        {
            hitSomething = Physics.Raycast(cam.position, cam.forward,
                out hit, maxSwingDistance, whatIsSwingable);
        }

        if (!hitSomething) return;
        if (hit.point.y < transform.position.y) return;

        isSwinging = true;
        point      = hit.point;
        webLen     = Vector3.Distance(transform.position, point);

        if (isRight) webSettleTimerR = webSettleTime;
        else         webSettleTimerL = webSettleTime;

        joint = gameObject.AddComponent<SpringJoint>();
        joint.autoConfigureConnectedAnchor = false;
        joint.connectedAnchor = point;
        joint.maxDistance     = webLen * 0.9f;
        joint.minDistance     = webLen * 0.1f;
        joint.spring          = ropeSpring;
        joint.damper          = ropeDamper;
        joint.massScale       = ropeMassScale;

        // ✅ Reset velocity Y supaya pull tidak dilawan momentum jatuh
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        Vector3 dirToPoint = (point - transform.position).normalized;
        Vector3 pull       = dirToPoint + Vector3.up * pullUpwardBias;
        rb.AddForce(pull.normalized * initialPullForce, ForceMode.Impulse);

        if (lr != null) lr.enabled = true;
        if (!isShaking) StartCoroutine(CameraShake());
    }

    // ─────────────────────────────────────────
    // STOP SWING
    // ─────────────────────────────────────────
    void StopSwing(
        ref bool        isSwinging,
        ref SpringJoint joint,
        LineRenderer    lr,
        ref float       cd)
    {
        isSwinging = false;

        if (joint != null)
        {
            if (rb.linearVelocity.magnitude > 0.5f)
            {
                Vector3 vel = rb.linearVelocity.normalized;
                vel.y       = Mathf.Max(vel.y + releaseUpwardBias, releaseUpwardBias);
                rb.AddForce(vel * releaseBoostForce, ForceMode.Impulse);
            }

            Destroy(joint);
            joint = null;
        }

        if (lr != null) lr.enabled = false;
        cd = swingCd;
    }

    // ─────────────────────────────────────────
    // SWING CONTROL
    // ─────────────────────────────────────────
    void ApplySwingControl()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Mathf.Max(0f, Input.GetAxisRaw("Vertical"));

        Vector3 right   = cam.right;   right.y = 0f;   right.Normalize();
        Vector3 forward = cam.forward; forward.y = 0f; forward.Normalize();

        if (Mathf.Abs(h) > 0.1f)
            rb.AddForce(right   * h * airControlForce, ForceMode.Force);
        if (v > 0.1f)
            rb.AddForce(forward * v * airControlForce * 0.6f, ForceMode.Force);
    }

    void ClampSpeed()
    {
        if (rb.linearVelocity.magnitude > maxSwingSpeed)
            rb.linearVelocity = rb.linearVelocity.normalized * maxSwingSpeed;
    }

    // ✅ Counter gravity — player tidak jatuh saat swing
    void CounterGravity()
    {
        float gravityMag = Mathf.Abs(Physics.gravity.y);

        if (rb.linearVelocity.y < 0)
        {
            // Turun — counter nyaris penuh
            rb.AddForce(Vector3.up * gravityMag * 0.95f, ForceMode.Acceleration);
        }
        else
        {
            // Naik — counter sebagian supaya arc terasa natural
            rb.AddForce(Vector3.up * gravityMag * swingGravityCounter,
                ForceMode.Acceleration);
        }
    }

    // ─────────────────────────────────────────
    // WEB LENGTH
    // ─────────────────────────────────────────
    void HandleWebLength()
    {
        if (swingingRight && jointRight != null)
            AdjustWeb(ref jointRight, ref webLenRight);
        if (swingingLeft && jointLeft != null)
            AdjustWeb(ref jointLeft, ref webLenLeft);
    }

    void AdjustWeb(ref SpringJoint joint, ref float webLen)
    {
        if (Input.GetKey(shortenWebKey))
        {
            webLen            = Mathf.Max(webLen - webChangeSpeed * Time.deltaTime, minWebLength);
            joint.maxDistance = webLen * 0.9f;
            joint.minDistance = webLen * 0.15f;
        }
        else if (Input.GetKey(lengthenWebKey))
        {
            webLen            = Mathf.Min(webLen + webChangeSpeed * Time.deltaTime, maxSwingDistance);
            joint.maxDistance = webLen * 0.9f;
            joint.minDistance = webLen * 0.15f;
        }
    }

    // ─────────────────────────────────────────
    // WEB PREDICTION
    // ─────────────────────────────────────────
    void UpdatePrediction()
    {
        predictionHit = new RaycastHit();
        RaycastHit hit;

        bool direct = Physics.Raycast(cam.position, cam.forward,
            out hit, maxSwingDistance, whatIsSwingable);

        if (!direct)
            Physics.SphereCast(cam.position, predictionRadius, cam.forward,
                out hit, maxSwingDistance, whatIsSwingable);

        bool validPoint = hit.point != Vector3.zero
                       && hit.point.y >= transform.position.y;

        if (validPoint)
        {
            predictionHit = hit;
            if (predictionDot != null)
            {
                predictionDot.gameObject.SetActive(true);
                predictionDot.position = hit.point;
            }
        }
        else
        {
            if (predictionDot != null)
                predictionDot.gameObject.SetActive(false);
        }
    }

    // ─────────────────────────────────────────
    // CAMERA EFFECTS
    // ─────────────────────────────────────────
    void HandleCameraEffects()
    {
        if (playerCam == null) return;

        bool  anySwinging = swingingRight || swingingLeft;
        float targetFov   = anySwinging ? swingFov : normalFov;
        playerCam.fieldOfView = Mathf.Lerp(
            playerCam.fieldOfView, targetFov, Time.deltaTime * fovSmoothSpeed);

        float h          = Input.GetAxisRaw("Horizontal");
        float targetTilt = anySwinging ? -h * swingTiltAmount : 0f;
        currentTilt      = Mathf.Lerp(currentTilt, targetTilt, Time.deltaTime * tiltSmoothSpeed);

        Vector3 euler        = cam.localEulerAngles;
        cam.localEulerAngles = new Vector3(euler.x, euler.y, currentTilt);
    }

    // ─────────────────────────────────────────
    // CAMERA SHAKE
    // ─────────────────────────────────────────
    IEnumerator CameraShake()
    {
        isShaking = true;
        Vector3 originalPos = cam.localPosition;
        float   elapsed     = 0f;

        while (elapsed < cameraShakeDuration)
        {
            float x = Random.Range(-1f, 1f) * cameraShakeIntensity;
            float y = Random.Range(-1f, 1f) * cameraShakeIntensity;
            cam.localPosition = new Vector3(originalPos.x + x, originalPos.y + y, originalPos.z);
            elapsed += Time.deltaTime;
            yield return null;
        }

        cam.localPosition = originalPos;
        isShaking         = false;
    }

    // ─────────────────────────────────────────
    // WEB VISUAL
    // ─────────────────────────────────────────
    void DrawWeb(LineRenderer lr, Transform gunTip, Vector3 target, ref float settleTimer)
    {
        settleTimer = Mathf.Max(0f, settleTimer - Time.deltaTime);
        float settleT = 1f - (settleTimer / webSettleTime);

        for (int i = 0; i < webSegments; i++)
        {
            float   t     = i / (float)(webSegments - 1);
            Vector3 point = Vector3.Lerp(gunTip.position, target, t);

            float wave = Mathf.Sin(t * webWaveFrequency * Mathf.PI)
                       * webWaveAmplitude * (1f - settleT)
                       * Mathf.Sin(t * Mathf.PI);

            float dist = Vector3.Distance(gunTip.position, target);
            float sag  = Mathf.Sin(t * Mathf.PI) * 0.05f * dist * settleT;

            point += cam.right    * wave;
            point += Vector3.down * sag;

            lr.SetPosition(i, point);
        }
    }

    // ─────────────────────────────────────────
    // PUBLIC
    // ─────────────────────────────────────────
    public bool IsSwinging() { return swingingRight || swingingLeft; }
}