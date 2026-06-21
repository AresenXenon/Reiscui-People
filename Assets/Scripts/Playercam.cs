using UnityEngine;

public class playerCam : MonoBehaviour
{
    [Header("Sensitivity")]
    public float sensX = 200f;
    public float sensY = 200f;

    [Header("Clamp")]
    public float minY = -90f;
    public float maxY =  90f;

    [Header("Wall Run Tilt")]
    public float wallTiltAmount   = 8f;
    public float tiltSmoothSpeed  = 8f;
    private float currentTilt     = 0f;

    [Header("Reference")]
    public Transform orientation;
    private WallRunning wr;

    [Header("Mode")]
    public bool isFirstPerson = true;
    public Transform renderCameraTransform;

    float xRotation = 0f;
    float yRotation = 0f;

    public float GetPitch() => xRotation;

    void Start()
    {
        LockCursor();
        wr = GetComponentInParent<WallRunning>();
        xRotation = 0f;
        yRotation = 0f;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
            UnlockCursor();
        if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
            LockCursor();

        if (Cursor.lockState != CursorLockMode.Locked) return;

        if (isFirstPerson)
            HandleMouseLook();
        else
            SyncOrientationToActiveCamera();

        HandleWallTilt();
    }

    void HandleMouseLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * sensX * 0.01f;
        float mouseY = Input.GetAxis("Mouse Y") * sensY * 0.01f;

        yRotation += mouseX;
        xRotation -= mouseY;
        xRotation  = Mathf.Clamp(xRotation, minY, maxY);

        transform.rotation    = Quaternion.Euler(xRotation, yRotation, currentTilt);
        orientation.rotation  = Quaternion.Euler(0f, yRotation, 0f);
    }

    void SyncOrientationToActiveCamera()
    {
        Transform camT = renderCameraTransform != null
            ? renderCameraTransform
            : (Camera.main != null ? Camera.main.transform : null);

        if (camT == null) return;

        float camYaw = camT.eulerAngles.y;
        yRotation = camYaw;
        orientation.rotation = Quaternion.Euler(0f, camYaw, 0f);

        float camPitch = camT.eulerAngles.x;
        if (camPitch > 180f) camPitch -= 360f;
        xRotation = camPitch;
    }

    void HandleWallTilt()
    {
        float targetTilt = 0f;

        if (wr != null && wr.pm != null && wr.pm.wallrunning)
        {
            if (wr.WallRight) targetTilt = -wallTiltAmount;
            if (wr.WallLeft)  targetTilt =  wallTiltAmount;
        }

        currentTilt = Mathf.Lerp(currentTilt, targetTilt, Time.deltaTime * tiltSmoothSpeed);
    }

    public void SetFirstPerson(bool value)
    {
        isFirstPerson = value;
    }

    void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
    }

    void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }
}