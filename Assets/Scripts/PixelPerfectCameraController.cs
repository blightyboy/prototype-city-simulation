using UnityEngine;

[RequireComponent(typeof(Camera))]
public class PixelPerfectCameraController : MonoBehaviour
{
    public float moveSpeed = 5f; // Speed of camera movement
    public float zoomSpeed = 1f; // Speed of zooming
    public float minZoom = 3f; // Minimum zoom level
    public float maxZoom = 10f; // Maximum zoom level

    private Camera _cam;

    private void Start()
    {
        _cam = GetComponent<Camera>();
    }

    private void Update()
    {
        HandleMovement();
        HandleZoom();
    }

    private void HandleMovement()
    {
        var moveX = Input.GetAxis("Horizontal"); // A/D or Left/Right Arrow
        var moveY = Input.GetAxis("Vertical");   // W/S or Up/Down Arrow
        
        var move = new Vector3(moveX, moveY, 0) * (moveSpeed * Time.deltaTime);
        transform.position += move;
    }

    private void HandleZoom()
    {
        var scroll = Input.GetAxis("Mouse ScrollWheel");
        _cam.orthographicSize -= scroll * zoomSpeed;
        _cam.orthographicSize = Mathf.Clamp(_cam.orthographicSize, minZoom, maxZoom);
    }
}