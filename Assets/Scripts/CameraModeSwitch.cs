using UnityEngine;

public class CameraModeSwitch : MonoBehaviour
{
    public GameObject thirdPersonCamera;

    public Transform playercam;
    public Transform camerapos;
    public playerCam playerCamScript; // ✅ drag komponen playerCam yang menempel di object "playercam"

    bool isFirstPerson = false;

    void Start()
    {
        if (playerCamScript == null)
            playerCamScript = playercam.GetComponent<playerCam>();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.V))
        {
            SwitchCamera();
        }
    }

    void SwitchCamera()
    {
        isFirstPerson = !isFirstPerson;

        if (isFirstPerson)
        {
            thirdPersonCamera.SetActive(false);

            playercam.position = camerapos.position;
            playercam.rotation = camerapos.rotation;

            playerCamScript.SetFirstPerson(true);
        }
        else
        {
            thirdPersonCamera.SetActive(true);

            playerCamScript.SetFirstPerson(false);
        }
    }
}   