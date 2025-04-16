using UnityEngine;

[RequireComponent(typeof(Camera))]
public class PixelPerfectCameraController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 20f; // Doubled base speed
    
    public float sprintMultiplier = 3f; // Increased sprint multiplier
    public float smoothTime = 0.05f; // Reduced smoothing time for snappier response
    public float edgeScrollThreshold = 20f;
    
    [Header("Zoom Settings")]
    public float zoomSpeed = 4f; // Doubled zoom speed
    
    public float minZoom = 2f; // Reduced min zoom for closer view
    public float maxZoom = 20f; // Increased max zoom for wider view
    public float zoomSmoothTime = 0.05f; // Reduced zoom smoothing time
    public bool zoomToMouse = true;
    public float zoomInertia = 0.85f; // New: adds slight inertia to zooming
    
    [Header("Mouse Drag Settings")]
    public float dragSpeed = 2f; // New: separate speed for dragging
    
    public bool invertDrag; // New: option to invert drag direction
    
    private Camera _cam;
    private Vector3 _velocity = Vector3.zero;
    private float _zoomVelocity;
    private float _targetZoom;
    private Vector3 _lastMousePosition;
    private bool _isDragging;
    private Vector3 _dragVelocity = Vector3.zero; // New: for drag smoothing
    private float _currentZoomInertia; // New: for zoom inertia
    
    private GridScript _gridScript;
    private float _minX, _maxX, _minY, _maxY;
    
    private void Start()
    {
        _cam = GetComponent<Camera>();
        _targetZoom = _cam.orthographicSize;
        
        // Find the GridScript
        _gridScript = FindObjectOfType<GridScript>();
        if (_gridScript)
        {
            // Set boundaries based on grid size
            float gridSize = _gridScript.textureSize;
            _minX = 0f;
            _maxX = gridSize;
            _minY = 0f;
            _maxY = gridSize;
            
            // Center the camera on the grid
            var transform1 = transform;
            transform1.position = new Vector3(
                gridSize * 0.5f,
                gridSize * 0.5f,
                transform1.position.z
            );
        }
        else
        {
            Debug.LogWarning("GridScript not found! Camera boundaries will not be set correctly.");
        }
    }
    
    private void Update()
    {
        HandleMovement();
        HandleZoom();
        HandleEdgeScrolling();
        HandleMouseDrag();
        ApplyBoundaries();
    }
    
    private void HandleMovement()
    {
        var moveX = Input.GetAxis("Horizontal");
        var moveY = Input.GetAxis("Vertical");
        var currentSpeed = moveSpeed;
        
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            currentSpeed *= sprintMultiplier;
        }
        
        // Scale movement speed with zoom level for consistent feel
        currentSpeed *= (_cam.orthographicSize / 5f);

        var position = transform.position;
        var targetPosition = position + new Vector3(moveX, moveY, 0) * (currentSpeed * Time.deltaTime);
        position = Vector3.SmoothDamp(position, targetPosition, ref _velocity, smoothTime);
        transform.position = position;
    }
    
    private void HandleZoom()
    {
        var scroll = Input.GetAxis("Mouse ScrollWheel");
        
        if (scroll != 0)
        {
            // Add to zoom inertia
            _currentZoomInertia = scroll * zoomSpeed;
        }
        else
        {
            // Apply inertia decay
            _currentZoomInertia *= zoomInertia;
        }
        
        if (Mathf.Abs(_currentZoomInertia) > 0.0001f)
        {
            var zoomChange = _currentZoomInertia;
            
            // Calculate zoom based on current size for more consistent feel
            var zoomFactor = _cam.orthographicSize / 5f;
            zoomChange *= Mathf.Max(1f, zoomFactor);
            
            _targetZoom = Mathf.Clamp(_cam.orthographicSize - zoomChange, minZoom, maxZoom);
            
            if (zoomToMouse && scroll != 0) // Only zoom to mouse on direct input
            {
                var mouseWorldPos = _cam.ScreenToWorldPoint(Input.mousePosition);
                var transform1 = transform;
                var position = transform1.position;
                var newPosition = position;
                var zoomRatio = _targetZoom / _cam.orthographicSize;
                
                newPosition.x = mouseWorldPos.x - (mouseWorldPos.x - position.x) * zoomRatio;
                newPosition.y = mouseWorldPos.y - (mouseWorldPos.y - position.y) * zoomRatio;
                
                position = newPosition;
                transform1.position = position;
            }
        }
        
        _cam.orthographicSize = Mathf.SmoothDamp(_cam.orthographicSize, _targetZoom, ref _zoomVelocity, zoomSmoothTime);
    }
    
    private void HandleEdgeScrolling()
    {
        if (_isDragging) return;
        
        var moveDirection = Vector3.zero;
        var edgeFactor = 1f;
        
        if (Input.mousePosition.x < edgeScrollThreshold)
        {
            moveDirection.x = -1;
            edgeFactor = 1f - (Input.mousePosition.x / edgeScrollThreshold);
        }
        else if (Input.mousePosition.x > Screen.width - edgeScrollThreshold)
        {
            moveDirection.x = 1;
            edgeFactor = 1f - ((Screen.width - Input.mousePosition.x) / edgeScrollThreshold);
        }
        
        if (Input.mousePosition.y < edgeScrollThreshold)
        {
            moveDirection.y = -1;
            edgeFactor = Mathf.Max(edgeFactor, 1f - (Input.mousePosition.y / edgeScrollThreshold));
        }
        else if (Input.mousePosition.y > Screen.height - edgeScrollThreshold)
        {
            moveDirection.y = 1;
            edgeFactor = Mathf.Max(edgeFactor, 1f - ((Screen.height - Input.mousePosition.y) / edgeScrollThreshold));
        }

        if (moveDirection == Vector3.zero) return;
        var currentSpeed = moveSpeed * edgeFactor * (_cam.orthographicSize / 5f);
        var position = transform.position;
        var targetPosition = position + moveDirection * (currentSpeed * Time.deltaTime);
        position = Vector3.SmoothDamp(position, targetPosition, ref _velocity, smoothTime);
        transform.position = position;
    }
    
    private void HandleMouseDrag()
    {
        if (Input.GetMouseButtonDown(2) || Input.GetMouseButtonDown(1)) // Middle or right mouse button
        {
            _isDragging = true;
            _lastMousePosition = Input.mousePosition;
            _dragVelocity = Vector3.zero;
        }
        else if (Input.GetMouseButtonUp(2) || Input.GetMouseButtonUp(1))
        {
            _isDragging = false;
        }

        if (!_isDragging) return;
        var mouseDelta = Input.mousePosition - _lastMousePosition;
            
        // Scale drag speed with zoom level and apply drag speed multiplier
        var orthographicSize = _cam.orthographicSize;
        var dragFactor = (orthographicSize / 5f) * dragSpeed;
        var worldDelta = new Vector3(
            mouseDelta.x * dragFactor / Screen.width,
            mouseDelta.y * dragFactor / Screen.height,
            0
        ) * (orthographicSize * 2f);
            
        if (invertDrag) worldDelta *= -1;

        var position = transform.position;
        var targetPosition = position - worldDelta;
        position = Vector3.SmoothDamp(position, targetPosition, ref _dragVelocity, smoothTime * 0.5f);
        transform.position = position;

        _lastMousePosition = Input.mousePosition;
    }
    
    private void ApplyBoundaries()
    {
        var vertExtent = _cam.orthographicSize;
        var horzExtent = vertExtent * Screen.width / Screen.height;
        
        // Clamp position to grid boundaries while accounting for camera size
        var position = transform.position;
        var clampedX = Mathf.Clamp(position.x, _minX + horzExtent, _maxX - horzExtent);
        var clampedY = Mathf.Clamp(position.y, _minY + vertExtent, _maxY - vertExtent);
        
        position = new Vector3(clampedX, clampedY, position.z);
        transform.position = position;
    }
}