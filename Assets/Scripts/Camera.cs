
using UnityEngine;

public class DynamicCamera : MonoBehaviour
{
    [Header("Players")]
    public Transform player1;
    public Transform player2;

    [Header("Camera Settings")]
    public float minZoom = 5f;
    public float maxZoom = 12f;
    public float zoomLimiter = 10f;

    [Header("Smoothness")]
    public float zoomSpeed = 3f;
    public float moveSpeed = 5f;

    [Header("Camera Position")]
    public float cameraHeight = 0f;

    private Camera cam;

    void Start()
    {
        cam = GetComponent<Camera>();
    }

    void LateUpdate()
    {
        if (player1 == null || player2 == null)
            return;

        // Find the midpoint between players
        Vector3 midpoint = (player1.position + player2.position) / 2f;

        // Move camera towards midpoint
        Vector3 targetPosition = new Vector3(
            midpoint.x,
            midpoint.y + cameraHeight,
            transform.position.z
        );

        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            moveSpeed * Time.deltaTime
        );

        // Calculate distance between players
        float distance = Vector2.Distance(
            player1.position,
            player2.position
        );

        // Calculate target zoom
        float targetZoom = Mathf.Clamp(
            minZoom + distance / zoomLimiter,
            minZoom,
            maxZoom
        );

        // Smoothly change camera zoom
        cam.orthographicSize = Mathf.Lerp(
            cam.orthographicSize,
            targetZoom,
            zoomSpeed * Time.deltaTime
        );
    }
}
