using UnityEngine;

public class Grappling : MonoBehaviour
{
    [Header("References")]
    public Transform cam;
    public Transform gunTip;
    public LayerMask whatIsGrappleable;
    private PlayerMovement pm;
    private Rigidbody rb;
    private LineRenderer lr;

    [Header("Grappling")]
    public float maxGrappleDistance = 25f;
    public float grappleDelayTime   = 0.05f;

    [Header("Swing")]
    public float swingForce         = 12f;   // gaya ayun horizontal (A/D)
    public float ropeSpring         = 8f;    // kekakuan tali
    public float ropeDamper         = 4f;    // peredam getaran tali
    public float ropeMassScale      = 4.5f;  // mass scale SpringJoint
    // Kecepatan minimum horizontal ke depan sebelum auto release
    public float launchThreshold    = 6f;
    // Seberapa jauh player bisa swing sebelum auto release (derajat dari vertikal)
    public float autoReleaseAngle   = 70f;

    [Header("Launch")]
    public float launchUpForce      = 5f;    // bonus gaya ke atas saat release
    public float launchForwardForce = 8f;    // bonus gaya ke depan saat release

    [Header("Cooldown")]
    public float grapplingCd        = 0.5f;
    private float grapplingCdTimer  = 0f;

    [Header("Input")]
    public KeyCode grappleKey       = KeyCode.Mouse0;
    public KeyCode releaseKey       = KeyCode.Mouse1;

    [Header("Visual")]
    public int   lineSegments       = 18;
    public float ropeWobble         = 0.08f;

    private Vector3 grapplePoint;
    private bool    grappling       = false;
    private float   grappleTimer    = 0f;
    private SpringJoint joint;

    // Simpan panjang tali awal untuk deteksi swing penuh
    private float ropeLength;

    // ─────────────────────────────────────────
    void Start()
    {
        pm = GetComponent<PlayerMovement>();
        rb = GetComponent<Rigidbody>();
        lr = GetComponent<LineRenderer>();

        if (lr != null)
        {
            lr.positionCount = lineSegments;
            lr.enabled       = false;
        }
    }

    void Update()
    {
        if (grapplingCdTimer > 0f)
            grapplingCdTimer -= Time.deltaTime;

        if (Input.GetKeyDown(grappleKey) && grapplingCdTimer <= 0f && !grappling)
            StartGrapple();

        // Lepas manual
        if (Input.GetKeyDown(releaseKey) && grappling)
            ReleaseGrapple(true);

        if (grappling && lr != null)
            DrawRope();
    }

    void FixedUpdate()
    {
        if (!grappling) return;

        grappleTimer += Time.fixedDeltaTime;
        if (grappleTimer < grappleDelayTime) return;

        ApplySwingControl();
        CheckAutoRelease();
    }

    // ─────────────────────────────────────────
    // START GRAPPLE
    // ─────────────────────────────────────────
    void StartGrapple()
    {
        RaycastHit hit;
        if (!Physics.Raycast(cam.position, cam.forward, out hit,
            maxGrappleDistance, whatIsGrappleable)) return;

        grappling    = true;
        grappleTimer = 0f;
        grapplePoint = hit.point;
        ropeLength   = Vector3.Distance(transform.position, grapplePoint);

        // ✅ SpringJoint — ini yang mensimulasikan fisika tali sebenarnya
        // Unity akan otomatis hitung ayunan, gravitasi, dan momentum
        joint = gameObject.AddComponent<SpringJoint>();
        joint.autoConfigureConnectedAnchor = false;
        joint.connectedAnchor = grapplePoint;

        // Panjang tali = jarak saat ini, supaya player langsung bisa swing
        // tidak ditarik dulu
        joint.maxDistance   = ropeLength * 0.8f;  // sedikit lebih pendek → tarikan awal
        joint.minDistance   = ropeLength * 0.1f;

        // Sifat fisika tali
        joint.spring    = ropeSpring;
        joint.damper    = ropeDamper;
        joint.massScale = ropeMassScale;

        if (lr != null) lr.enabled = true;
    }

    // ─────────────────────────────────────────
    // SWING CONTROL — input A/D untuk ayun
    // ─────────────────────────────────────────
    void ApplySwingControl()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        // Arah kanan-kiri relatif ke kamera
        Vector3 right   = cam.right;
        right.y         = 0f;
        right.Normalize();

        // Arah depan relatif ke kamera (untuk boost W)
        Vector3 forward = cam.forward;
        forward.y       = 0f;
        forward.Normalize();

        // ✅ A/D untuk ayun ke kiri/kanan
        if (Mathf.Abs(h) > 0.1f)
            rb.AddForce(right * h * swingForce, ForceMode.Force);

        // ✅ W untuk boost ke depan saat swing
        if (v > 0.1f)
            rb.AddForce(forward * swingForce * 0.6f, ForceMode.Force);
    }

    // ─────────────────────────────────────────
    // AUTO RELEASE — lepas otomatis saat momentum ke depan cukup
    // ─────────────────────────────────────────
    void CheckAutoRelease()
    {
        // Hitung sudut antara tali dan vertikal
        Vector3 ropeDir   = (grapplePoint - transform.position).normalized;
        float   angle     = Vector3.Angle(Vector3.up, -ropeDir); // sudut dari bawah

        // Hitung kecepatan ke arah depan kamera
        Vector3 flatVel   = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        Vector3 camForward = cam.forward;
        camForward.y      = 0f;
        camForward.Normalize();
        float forwardSpeed = Vector3.Dot(flatVel, camForward);

        // ✅ Auto release: player sudah swing melewati titik tertinggi ke depan
        // dan punya kecepatan horizontal ke depan yang cukup
        if (angle > autoReleaseAngle && forwardSpeed > launchThreshold)
            ReleaseGrapple(true);
    }

    // ─────────────────────────────────────────
    // RELEASE — lepas tali + launch ke depan
    // ─────────────────────────────────────────
    void ReleaseGrapple(bool addLaunchForce)
    {
        grappling        = false;
        grapplingCdTimer = grapplingCd;

        // ✅ Hancurkan SpringJoint
        if (joint != null)
        {
            Destroy(joint);
            joint = null;
        }

        // ✅ Launch ke depan + sedikit ke atas saat lepas
        if (addLaunchForce)
        {
            Vector3 launchDir = cam.forward;
            launchDir.y       = Mathf.Max(launchDir.y, 0.2f); // minimal sedikit ke atas

            rb.AddForce(launchDir  * launchForwardForce, ForceMode.Impulse);
            rb.AddForce(Vector3.up * launchUpForce,      ForceMode.Impulse);
        }

        if (lr != null) lr.enabled = false;
    }

    // ─────────────────────────────────────────
    // ROPE VISUAL
    // ─────────────────────────────────────────
    void DrawRope()
    {
        for (int i = 0; i < lineSegments; i++)
        {
            float   t     = i / (float)(lineSegments - 1);
            Vector3 point = Vector3.Lerp(gunTip.position, grapplePoint, t);

            // Efek sag — tali melengkung ke bawah
            float dist = Vector3.Distance(gunTip.position, grapplePoint);
            float sag  = Mathf.Sin(t * Mathf.PI) * ropeWobble * dist * 0.15f;
            point     += Vector3.down * sag;

            lr.SetPosition(i, point);
        }
    }

    public bool IsGrappling()     { return grappling; }
    public Vector3 GrapplePoint() { return grapplePoint; }
}