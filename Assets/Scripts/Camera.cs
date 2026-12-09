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

        PlayerDamage player1Damage = player1.GetComponent<PlayerDamage>();
        PlayerDamage player2Damage = player2.GetComponent<PlayerDamage>();

        bool player1Lost = player1Damage != null && player1Damage.GetStocks() <= 0;
        bool player2Lost = player2Damage != null && player2Damage.GetStocks() <= 0;

        Vector3 targetPosition;
        float targetZoom;

        if (player1Lost || player2Lost)
        {
            Transform winner = player1Lost ? player2 : player1;

            targetPosition = new Vector3(
                winner.position.x,
                winner.position.y + cameraHeight,
                transform.position.z
            );

            targetZoom = minZoom;
        }
        else
        {
            Vector3 midpoint = (player1.position + player2.position) / 2f;

            targetPosition = new Vector3(
                midpoint.x,
                midpoint.y + cameraHeight,
                transform.position.z
            );

            float distance = Vector2.Distance(player1.position, player2.position);

            targetZoom = Mathf.Clamp(
                minZoom + distance / zoomLimiter,
                minZoom,
                maxZoom
            );
        }

        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            moveSpeed * Time.deltaTime
        );

        cam.orthographicSize = Mathf.Lerp(
            cam.orthographicSize,
            targetZoom,
            zoomSpeed * Time.deltaTime
        );
    }
}
