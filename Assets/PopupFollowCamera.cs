using UnityEngine;

/// <summary>
/// Makes a popup UI element follow the player's XR camera.
/// Attach this script to the popup GameObject.
/// Works with XR Interaction Toolkit and standard VR setups.
/// </summary>
public class PopupFollowCamera : MonoBehaviour
{
    [Tooltip("Reference to the player's XR camera (usually Main Camera in XR Rig).")]
    public Transform playerCamera;

    [Tooltip("Distance in meters from the camera.")]
    public float followDistance = 0.5f;

    [Tooltip("Vertical offset in meters.")]
    public float verticalOffset = 0.2f;

    [Tooltip("How quickly the popup moves to the target position.")]
    public float followSpeed = 5f;

    [Tooltip("Whether the popup should always face the camera.")]
    public bool faceCamera = true;

    private void Start()
    {
        // Auto-find XR camera if not assigned
        if (playerCamera == null)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                playerCamera = cam.transform;
            }
            else
            {
                Debug.LogError("PopupFollowCamera: No camera found. Assign playerCamera manually.");
            }
        }
    }

    private void LateUpdate()
    {
        if (playerCamera == null) return;

        // Calculate target position in front of the camera
        Vector3 targetPos = playerCamera.position +
                            playerCamera.forward * followDistance +
                            playerCamera.up * verticalOffset;

        // Smoothly move popup toward target position
        transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * followSpeed);

        // Make popup face the camera if enabled
        if (faceCamera)
        {
            transform.rotation = Quaternion.LookRotation(transform.position - playerCamera.position);
        }
    }
}
