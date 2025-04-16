using UnityEngine;
using System.Collections.Generic;
using Buildings;
using Settlements;
using static UnityEngine.Screen;

public class GridDebugUI : MonoBehaviour
{
    public readonly Dictionary<Vector2Int, float> DebugData = new Dictionary<Vector2Int, float>();
    
    [Header("Debug Settings")]
    [SerializeField] private float displayRange = 20f;
    
    [SerializeField] private float updateInterval = 0.1f;
    [SerializeField] private float fpsUpdateInterval = 0.5f;
    
    private bool _showDebug = true;
    private Camera _mainCamera;
    private static GridDebugUI _instance;
    private GUIStyle _debugStyle;
    private float _displayRangeSquared;
    
    // Performance tracking
    private int _frameCount;
    private float _fps;
    private float _fpsTimer;
    
    // Optimization
    private readonly Dictionary<Vector2Int, Vector2> _cachedScreenPositions = new Dictionary<Vector2Int, Vector2>();
    private readonly HashSet<Vector2Int> _visibleTiles = new HashSet<Vector2Int>();
    private float _updateTimer;
    private Vector3 _lastCameraPosition;
    private bool _needsUpdate = true;
    
    private SettlementManager _settlementManager;
    private BuildingManager _buildingManager;

    private void Awake() 
    { 
        _instance = this;
        InitializeDebugStyle();
    }

    private void Start()
    {
        _mainCamera = Camera.main;
        _displayRangeSquared = displayRange * displayRange;
        if (_mainCamera) _lastCameraPosition = _mainCamera.transform.position;

        _settlementManager = FindObjectOfType<SettlementManager>();
        _buildingManager = FindObjectOfType<BuildingManager>();

        _needsUpdate = true;
        UpdateVisibleTiles();
    }

    private void InitializeDebugStyle()
    {
        _debugStyle = new GUIStyle
        {
            normal = { textColor = Color.white },
            fontSize = 12,
            alignment = TextAnchor.UpperLeft
        };
    }

    public static GridDebugUI GetInstance() => _instance;

    private void Update()
    {
        if (!_showDebug) return;

        HandleDebugToggle();
        UpdatePerformanceMetrics();
        CheckCameraMovement();
        UpdateTilesIfNeeded();
    }

    private void HandleDebugToggle()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            _showDebug = !_showDebug;
        }
    }

    private void UpdatePerformanceMetrics()
    {
        _frameCount++;
        _fpsTimer += Time.unscaledDeltaTime;

        if (!(_fpsTimer >= fpsUpdateInterval)) return;
        _fps = _frameCount / _fpsTimer;
        _frameCount = 0;
        _fpsTimer = 0;
    }

    private void CheckCameraMovement()
    {
        if (!(Vector3.Distance(_lastCameraPosition, _mainCamera.transform.position) > 0.1f)) return;
        _needsUpdate = true;
        _lastCameraPosition = _mainCamera.transform.position;
    }

    private void UpdateTilesIfNeeded()
    {
        _updateTimer += Time.deltaTime;
        if (!(_updateTimer >= updateInterval) && !_needsUpdate) return;
        UpdateVisibleTiles();
        _updateTimer = 0f;
        _needsUpdate = false;
    }

    private void UpdateVisibleTiles()
    {
        if (DebugData.Count == 0) return;

        _visibleTiles.Clear();
        _cachedScreenPositions.Clear();
        
        var cameraPos = _mainCamera.transform.position;
        var viewportBounds = new Bounds(
            new Vector3(cameraPos.x, cameraPos.y, 0), 
            new Vector3(displayRange * 2, displayRange * 2, 1)
        );

        foreach (var entry in DebugData)
        {
            var worldPos = new Vector3(entry.Key.x + 0.5f, entry.Key.y + 0.5f, 0);
            
            if (!IsPositionInRange(worldPos, cameraPos)) continue;
            if (!viewportBounds.Contains(worldPos)) continue;

            Vector2 screenPos = _mainCamera.WorldToScreenPoint(worldPos);
            screenPos.y = height - screenPos.y;

            if (!IsPositionOnScreen(screenPos)) continue;
            _visibleTiles.Add(entry.Key);
            _cachedScreenPositions[entry.Key] = screenPos;
        }
    }

    private bool IsPositionInRange(Vector3 worldPos, Vector3 cameraPos)
    {
        var deltaX = worldPos.x - cameraPos.x;
        var deltaY = worldPos.y - cameraPos.y;
        return (deltaX * deltaX + deltaY * deltaY) <= _displayRangeSquared;
    }

    private static bool IsPositionOnScreen(Vector2 screenPos)
    {
        const float padding = 100f;
        return screenPos.x >= -padding && screenPos.x <= width + padding &&
               screenPos.y >= -padding && screenPos.y <= height + padding;
    }

    private void OnGUI()
    {
        if (!_showDebug) return;

        DrawTileDebugInfo();
        DrawDebugStatsPanel();
        DrawScreenCenterMarker();
    }

    private void DrawTileDebugInfo()
    {
        foreach (var tilePos in _visibleTiles)
        {
            if (_cachedScreenPositions.TryGetValue(tilePos, out var screenPos))
            {
                GUI.Label(
                    new Rect(screenPos.x - 25f, screenPos.y - 10f, 50, 20),
                    $"{DebugData[tilePos]:F2}",
                    _debugStyle
                );
            }
        }
    }

    private void DrawDebugStatsPanel()
    {
        const float panelWidth = 200;
        const float panelHeight = 150;
        const float padding = 10;
        const float lineHeight = 20;
        
        GUI.Box(new Rect(padding, padding, panelWidth, panelHeight), "");
        var yPos = padding + 5;
        
        // Draw stats
        DrawStatLine(ref yPos, $"FPS: {_fps:F1}", padding, lineHeight);
        DrawStatLine(ref yPos, $"Visible Tiles: {_visibleTiles.Count}", padding, lineHeight);
        
        if (_settlementManager)
        {
            DrawStatLine(ref yPos, $"Settlements: {_settlementManager.GetActiveSettlements().Count}", padding, lineHeight);
        }
        
        if (_buildingManager)
        {
            DrawStatLine(ref yPos, $"Buildings: {_buildingManager.GetBuildingCount()}", padding, lineHeight);
        }
        
        DrawStatLine(ref yPos, $"Camera: {_mainCamera.transform.position:F2}", padding, lineHeight);
    }

    private void DrawStatLine(ref float yPos, string text, float padding, float lineHeight)
    {
        GUI.Label(new Rect(padding + 5, yPos, 190, lineHeight), text, _debugStyle);
        yPos += lineHeight;
    }

    private static void DrawScreenCenterMarker()
    {
        const float markerSize = 10f;
        GUI.Box(
            new Rect(
                (width/2 - markerSize/2),
                (height/2 - markerSize/2),
                markerSize,
                markerSize
            ),
            ""
        );
    }
} 