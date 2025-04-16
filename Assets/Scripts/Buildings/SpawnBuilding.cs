using System.Collections.Generic;
using System.Linq;
using Settlements;
using UnityEngine;
using UnityEngine.Tilemaps;
using Random = UnityEngine.Random;

namespace Buildings
{
    public class SpawnBuilding : MonoBehaviour
    {
        [Header("Settlement Configuration")]
        [SerializeField] private GameObject[] oneTimeBuildings;  // Size 1 building
        
        [SerializeField] private GameObject[] twoTimeBuildings;  // Size 2 buildings
        [SerializeField] private GameObject[] threeTimeBuildings;  // Size 3 buildings
        [SerializeField] private int baseMaxBuildings = 3; // Base number of buildings for size 1 capital
        [SerializeField] private int buildingsPerSizeIncrease = 3; // Additional buildings per size increase
        [SerializeField] private int minCapitalSize = 1;
        [SerializeField] private int maxCapitalSize = 3;
        [SerializeField] private CircleCollider2D settlementRadius;
        [SerializeField] private int radiusMultiplier = 5; // Increased for better coverage
        [SerializeField] private float colliderBuffer = 1f; // Buffer for collider radius
        [SerializeField] private bool showDebugVisuals = true; // Toggle debug visualization

        [Header("Debug Visualization")]
        [SerializeField] private Color radiusGizmoColor = new(0, 1, 0, 0.2f);
        
        [SerializeField] private Color buildableAreaGizmoColor = new(1, 1, 0, 0.3f);

        [Header("Internal Road Configuration")]
        [SerializeField] private float internalRoadGridScale = 0.25f; // Roads at 1/4 the size of buildings
        
        [SerializeField] private Color roadColor = new Color(0.6f, 0.4f, 0.2f, 1f);
        private GameObject _roadGridObject;
        private Grid _roadGrid;
        private Tilemap _roadTilemap;
        private TileBase _roadTile; 

        private Settlement _settlement;
        private GridData _gridData;
        private BuildingManager _buildingManager;
        private List<Vector3Int> _buildableTiles;
        private readonly List<Vector3Int> _settlementBuildableTilesInRadius = new();
        private Dictionary<int, int> _buildingsPerSize;
        private Vector3Int _settlementTilePosition;
        private int _buildingCount;
        private int _capitalSize;
        private readonly List<(Vector3Int position, int size)> _placedBuildings = new();
        private RandomiseBuilding _randomiseBuilding;
        private int _maxBuildingsPerSettlement;

        private void Awake()
        {
            // Create the road tile first
            if (!_roadTile)
            {
                CreateRoadTile();
            }
        }

        public void Initialize(Vector3Int position, List<Vector3Int> buildableTiles, int size, GridData gridData, BuildingManager buildingManager)
        {
            _gridData = gridData;
            _buildingManager = buildingManager;
            _buildingCount = 0;
            _settlementTilePosition = position;
            _buildableTiles = buildableTiles;
        
            // Use the passed size parameter instead of random
            _capitalSize = Mathf.Clamp(size, minCapitalSize, maxCapitalSize);
            // Calculate max buildings based on capital size
            _maxBuildingsPerSettlement = baseMaxBuildings + ((_capitalSize - 1) * buildingsPerSizeIncrease);
            Debug.Log($"Initializing settlement with capital size: {_capitalSize}, max buildings: {_maxBuildingsPerSettlement}");
        
            _settlement = new Settlement();
            _settlement.Initialize(position, _capitalSize, buildableTiles, gridData, buildingManager);

            // Create the road grid after we have all required data
            if (_gridData)
            {
                CreateSettlementRoadGrid();
            }
            else
            {
                Debug.LogError("Cannot create road grid - GridData is null!");
                return;
            }

            // Calculate the center position for the capital with new anchor point
            var capitalWorldPos = _gridData.CellToWorld(position);
            var centerPosition = new Vector3(
                capitalWorldPos.x + (_capitalSize / 2f),
                capitalWorldPos.y + (_capitalSize / 2f),
                capitalWorldPos.z
            );

            // Set up the capital building with proper size
            _randomiseBuilding = GetComponent<RandomiseBuilding>();
            _randomiseBuilding.buildingSize = _capitalSize;
            _randomiseBuilding.UpdateBuildingType();

            gameObject.name = $"Capital_Size{_capitalSize}";
            transform.position = centerPosition;

            ColorCapitalTiles(position, _capitalSize, Color.blue);
            CalculateSettlementRadius();
            InitializeBuildingCounts();
            SpawnBuildings();
        
            Debug.Log($"Settlement initialized: Capital Size={_capitalSize}, Position={position}, " +
                      $"Buildable Tiles in Radius={_settlementBuildableTilesInRadius.Count}");
        }

        private void CreateSettlementRoadGrid()
        {
            if (!_gridData)
            {
                Debug.LogError("Cannot create road grid - GridData is null!");
                return;
            }

            // Create a unique name for this settlement's road grid
            var roadGridName = $"RoadGrid_Settlement_{_settlementTilePosition}";
        
            // Create a new parent object for the road grid at the settlement's position
            _roadGridObject = new GameObject(roadGridName);
            _roadGridObject.transform.SetParent(transform);
            _roadGridObject.transform.localPosition = Vector3.zero;
        
            // Create the grid component
            _roadGrid = _roadGridObject.AddComponent<Grid>();
            _roadGrid.cellSize = new Vector3(internalRoadGridScale, internalRoadGridScale, 1f);
        
            // Create the tilemap
            var tilemapObj = new GameObject("RoadTilemap");
            tilemapObj.transform.SetParent(_roadGridObject.transform);
            tilemapObj.transform.localPosition = Vector3.zero;
        
            _roadTilemap = tilemapObj.AddComponent<Tilemap>();
            var tilemapRenderer = tilemapObj.AddComponent<TilemapRenderer>();
            tilemapRenderer.sortingOrder = 3; // Inner roads layer
            tilemapRenderer.enabled = true; // Ensure renderer is enabled
        
            // Position the road grid at the settlement's world position
            var settlementWorldPos = _gridData.CellToWorld(_settlementTilePosition);
            _roadGridObject.transform.position = settlementWorldPos;

            // Ensure we have a road tile
            if (!_roadTile)
            {
                CreateRoadTile();
            }

            // Force refresh the tilemap
            _roadTilemap.RefreshAllTiles();
        }

        private void CreateRoadTile()
        {
            var basicTile = ScriptableObject.CreateInstance<Tile>();
            basicTile.name = "RoadTile";
        
            var tex = new Texture2D(32, 32);
            for (var x = 0; x < 32; x++)
            {
                for (var y = 0; y < 32; y++)
                {
                    tex.SetPixel(x, y, roadColor);
                }
            }
            
            tex.Apply();
        
            // stop changing the new rect from (0, 0, 8, 8) to (0, 0, 32, 32) 
            var sprite = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 32);
            basicTile.sprite = sprite;
        
            _roadTile = basicTile;
        }

        private void ColorCapitalTiles(Vector3Int position, int size, Color? color)
        {
            // Make capital color more opaque blue
            var capitalColor = color ?? new Color(0f, 0f, 1f, 0.8f);
        
            // Color all tiles within the capital area
            for (var x = 0; x < size; x++)
            {
                for (var y = 0; y < size; y++) 
                {
                    var tilePos = position + new Vector3Int(x, y, 0);
                    _gridData.SetTileColor(tilePos, capitalColor);
                    // Remove capital tiles from buildable tiles 
                    _buildableTiles.Remove(tilePos);
                }
            }
        }

        private void CalculateSettlementRadius()
        {
            // Calculate settlement bounds based on capital center
            var capitalCenter = _settlementTilePosition + new Vector3Int(_capitalSize / 2, _capitalSize / 2, 0);
        
            // Calculate base radius and apply scaling based on capital size
            var baseRadius = _capitalSize * radiusMultiplier;
            var sizeScaling = 1f + (_capitalSize - minCapitalSize) * 0.2f; // Larger capitals get bigger radius
            var gridRadius = baseRadius * sizeScaling;
        
            Debug.Log($"Calculating settlement radius: Capital Size={_capitalSize}, Base Radius={baseRadius}, " +
                      $"Size Scaling={sizeScaling}, Final Grid Radius={gridRadius}");
        
            // Clear previous tiles
            _settlementBuildableTilesInRadius.Clear();

            // Find buildable tiles within radius using a more natural circular pattern
            var searchRadius = Mathf.CeilToInt(gridRadius);
            for (var x = capitalCenter.x - searchRadius; x <= capitalCenter.x + searchRadius; x++)
            {
                for (var y = capitalCenter.y - searchRadius; y <= capitalCenter.y + searchRadius; y++)
                { 
                    var positionToCheck = new Vector3Int(x, y, 0);
                
                    // Calculate distance from capital center using actual world positions for more accuracy
                    var worldCenter = _gridData.CellToWorld(capitalCenter);
                    var worldPos = _gridData.CellToWorld(positionToCheck);
                    var distance = Vector2.Distance(
                        new Vector2(worldCenter.x, worldCenter.y),
                        new Vector2(worldPos.x, worldPos.y)
                    );

                    // Use a smoother falloff for tile selection
                    var normalizedDistance = distance / gridRadius;
                    if (!(normalizedDistance <= 1f)) continue;
                    // Skip tiles within the capital area
                    if (IsWithinCapital(positionToCheck)) continue;

                    // Add buildable tiles to settlement radius if they're valid
                    if (_buildableTiles.Contains(positionToCheck))
                    {
                        _settlementBuildableTilesInRadius.Add(positionToCheck);
                    }
                }
            }

            // Convert grid radius to world units for the collider with improved scaling
            var worldRadius = gridRadius + colliderBuffer;
        
            // Set collider radius in world units
            if (settlementRadius)
            {
                settlementRadius.radius = worldRadius;
                settlementRadius.enabled = true;
                Debug.Log($"Set settlement radius collider to {worldRadius} world units (grid radius: {gridRadius})");
            }
            else
            {
                Debug.LogError("Settlement radius collider is missing!");
            }

            // Color all buildable tiles
            RefreshBuildableAreaColors();
        
            Debug.Log($"Settlement area contains {_settlementBuildableTilesInRadius.Count} buildable tiles within radius {gridRadius}");
        }

        private bool IsWithinCapital(Vector3Int position)
        {
            return position.x >= _settlementTilePosition.x && 
                   position.x < _settlementTilePosition.x + _capitalSize &&
                   position.y >= _settlementTilePosition.y && 
                   position.y < _settlementTilePosition.y + _capitalSize;
        }

        private void InitializeBuildingCounts()
        {
            _buildingsPerSize = new Dictionary<int, int>();
        
            // Base the available building sizes on the capital size
            for (var i = 1; i <= _capitalSize; i++)
            {
                // Weight calculation - favor smaller buildings
                var weight = (_capitalSize - i + 1) * 3;
                _buildingsPerSize.Add(i, weight);
            }
        
            Debug.Log($"Initialized building weights for capital size {_capitalSize}: " + 
                      string.Join(", ", _buildingsPerSize.Select(kvp => $"Size {kvp.Key}: {kvp.Value}")));
        }

        private void SpawnBuildings()
        {
            if (_settlement == null || !_gridData)
                return;

            _placedBuildings.Clear();
            var availableTiles = new List<Vector3Int>(_settlementBuildableTilesInRadius);
        
            // Add capital to placed buildings
            _placedBuildings.Add((_settlementTilePosition, _capitalSize));

            var spriteRenderer = gameObject.GetComponent<SpriteRenderer>();
            if (spriteRenderer)
            {
                spriteRenderer.sortingOrder = 5; 
            }
        
            while (_buildingCount < _maxBuildingsPerSettlement && availableTiles.Count > 0)
            {
                // Choose a random building size based on the weights in _buildingsPerSize
                var buildingSize = ChooseRandomBuildingSize();
            
                // Verify we have buildings of this size available
                var buildingsForSize = buildingSize switch
                {
                    1 => oneTimeBuildings,
                    2 => twoTimeBuildings,
                    3 => threeTimeBuildings,
                    _ => null
                };

                if (buildingsForSize == null || buildingsForSize.Length == 0)
                {
                    // Skip this size if no buildings available
                    if (_buildingsPerSize.ContainsKey(buildingSize))
                    {
                        _buildingsPerSize[buildingSize] = 0;
                    }
                    
                    continue;
                }

                // Try to find a suitable position for this building size
                var placed = false;
                var triedIndices = new List<int>();
            
                while (!placed && triedIndices.Count < availableTiles.Count)
                {
                    // Get a random index we haven't tried yet
                    int randomIndex;
                    do
                    {
                        randomIndex = Random.Range(0, availableTiles.Count);
                    } while (triedIndices.Contains(randomIndex));
                
                    triedIndices.Add(randomIndex);
                    var tilePosition = availableTiles[randomIndex];

                    if (!HasEnoughSpace(tilePosition, buildingSize)) continue;
                    // Spawn the building
                    var worldPosition = _gridData.CellToWorld(tilePosition);
                    var randomBuildingIndex = Random.Range(0, buildingsForSize.Length);
                    var buildingPrefab = buildingsForSize[randomBuildingIndex];

                    // Calculate the center position with new anchor point
                    var centerPosition = new Vector3(
                        worldPosition.x + (buildingSize / 2f),
                        worldPosition.y + (buildingSize / 2f),
                        worldPosition.z
                    );

                    var building = Instantiate(buildingPrefab, centerPosition, Quaternion.identity, transform);
                    // Set the building's sorting order to 5
                    var buildingRenderer = building.GetComponent<TilemapRenderer>();
                    if (buildingRenderer)
                    {
                        buildingRenderer.sortingOrder = 5;
                    } 
                    
                    building.name = $"Building_{_buildingCount}_Size{buildingSize}";
                    
                    var randomiseBuilding = building.GetComponent<RandomiseBuilding>();
                    if (randomiseBuilding != null)
                    {
                        randomiseBuilding.buildingSize = buildingSize;
                        randomiseBuilding.UpdateBuildingType();
                    }
                    else
                    {
                        Debug.LogError($"Building prefab is missing RandomiseBuilding component! Size {buildingSize} will not be applied.");
                    }
                    
                    if (_buildingManager)
                    {
                        _buildingManager.RegisterBuilding(building);
                    }

                    // Add the building to our placed buildings list
                    _placedBuildings.Add((tilePosition, buildingSize));
                    
                    // Remove the used tiles from available tiles and color them
                    RemoveBuildingTiles(tilePosition, buildingSize, availableTiles);
                    ColorBuiltTiles(tilePosition, buildingSize, new Color(0.8f, 0.2f, 0.2f, 0.5f));
                    
                    _buildingCount++;
                    placed = true;

                    // Connect this building to the nearest existing building with internal roads
                    if (_placedBuildings.Count > 1)
                    {
                        ConnectBuildingWithRoads(tilePosition, buildingSize);
                    }
                }

                // If we couldn't place this size building, reduce its weight for future attempts
                if (!placed && _buildingsPerSize.ContainsKey(buildingSize))
                {
                    _buildingsPerSize[buildingSize] = Mathf.Max(0, _buildingsPerSize[buildingSize] - 1);
                }
            }
        }

        private int ChooseRandomBuildingSize()
        {
            // Calculate total weight
            var totalWeight = _buildingsPerSize.Where(kvp => kvp.Key <= _capitalSize).Sum(kvp => kvp.Value);

            if (totalWeight <= 0) return 1; // Default to size 1 if no weights available

            // Choose random number between 0 and total weight
            var randomWeight = Random.Range(0, totalWeight);
        
            // Find the size that corresponds to this weight
            var currentWeight = 0;
            foreach (var kvp in _buildingsPerSize.OrderBy(k => k.Key)) // Order by size to ensure consistent selection
            {
                if (kvp.Key > _capitalSize) continue; // Skip sizes larger than capital
            
                currentWeight += kvp.Value;
                if (randomWeight < currentWeight)
                {
                    return kvp.Key;
                }
            }

            // Fallback to the largest allowed size (capital size)
            return Mathf.Min(_capitalSize, 3);
        }

        private void ColorBuiltTiles(Vector3Int position, int size, Color color)
        {
            // Color all tiles that the building occupies
            for (var x = 0; x < size; x++)
            {
                for (var y = 0; y < size; y++)
                {
                    var tilePos = position + new Vector3Int(x, y, 0);
                    _gridData.SetTileColor(tilePos, color);
                
                    // Remove this position from settlement buildable tiles
                    _settlementBuildableTilesInRadius.Remove(tilePos);
                }
            }
        
            // Refresh the buildable area colors
            RefreshBuildableAreaColors();
        }

        private void RefreshBuildableAreaColors()
        {
            // Clear and recolor all buildable tiles
            foreach (var tile in _settlementBuildableTilesInRadius.Where(tile => !IsWithinCapital(tile)))
            {
                // Color buildable tiles with semi-transparent red
                _gridData.SetTileColor(tile, new Color(1f, 0f, 0f, 0.3f));
            }
        }

        private bool HasEnoughSpace(Vector3Int position, int size)
        {
            // First check if the starting position is valid
            if (!_settlementBuildableTilesInRadius.Contains(position))
                return false;

            // Check if the entire building footprint is within the settlement radius and on buildable tiles
            for (var x = 0; x < size; x++)
            {
                for (var y = 0; y < size; y++)
                {
                    var checkPos = position + new Vector3Int(x, y, 0);
                
                    // Check three conditions:
                    // 1. Position is within settlement radius
                    // 2. Position is buildable
                    // 3. Position is not within capital
                    if (!_settlementBuildableTilesInRadius.Contains(checkPos) || 
                        !_settlement.HasBuildableTile(checkPos) ||
                        IsWithinCapital(checkPos))
                    {
                        return false;
                    }
                }
            }
            
            return true;
        }

        private void RemoveBuildingTiles(Vector3Int position, int size, List<Vector3Int> availableTiles)
        {
            for (var x = 0; x < size; x++)
            {
                for (var y = 0; y < size; y++)
                {
                    var tilePos = position + new Vector3Int(x, y, 0);
                    _settlement.RemoveBuildableTile(tilePos);
                    availableTiles.Remove(tilePos);
                }
            }
        }

        private void ConnectBuildingWithRoads(Vector3Int newBuildingPos, int newBuildingSize)
        {
            // Find the nearest existing building
            var minDistance = float.MaxValue;
            (Vector3Int pos, int size) nearestBuilding = (_settlementTilePosition, _capitalSize);

            foreach (var building in _placedBuildings)
            {
                if (building.position == newBuildingPos) continue;

                var center1 = newBuildingPos + new Vector3Int(newBuildingSize / 2, newBuildingSize / 2, 0);
                var center2 = building.position + new Vector3Int(building.size / 2, building.size / 2, 0);
            
                var distance = Vector3Int.Distance(center1, center2);
                if (!(distance < minDistance)) continue;
                minDistance = distance;
                nearestBuilding = building;
            }

            // Convert building positions to road grid coordinates
            var start = ConvertToRoadGrid(newBuildingPos + new Vector3Int(newBuildingSize / 2, newBuildingSize / 2, 0));
            var end = ConvertToRoadGrid(nearestBuilding.pos + new Vector3Int(nearestBuilding.size / 2, nearestBuilding.size / 2, 0));

            // Create path between buildings
            var path = GetRoadPath(start, end);
            foreach (var point in path)
            {
                PlaceInternalRoadTile(point);
            }
        }

        private Vector3Int ConvertToRoadGrid(Vector3Int buildingPos)
        {
            // Convert from world position to local road grid position
            var worldPos = _gridData.CellToWorld(buildingPos);
            var localPos = _roadGridObject.transform.InverseTransformPoint(worldPos);
            return new Vector3Int(
                Mathf.FloorToInt(localPos.x / internalRoadGridScale),
                Mathf.FloorToInt(localPos.y / internalRoadGridScale),
                0
            );
        }

        private static List<Vector3Int> GetRoadPath(Vector3Int start, Vector3Int end)
        {
            var path = new List<Vector3Int>();
        
            // Simple L-shaped path
            var x = start.x;
            var y = start.y;
        
            // Add start point
            path.Add(new Vector3Int(x, y, 0));
        
            // Move horizontally first
            while (x != end.x)
            {
                x += (end.x > x) ? 1 : -1;
                path.Add(new Vector3Int(x, y, 0));
            }
        
            // Then move vertically
            while (y != end.y)
            {
                y += (end.y > y) ? 1 : -1;
                path.Add(new Vector3Int(x, y, 0));
            }
        
            return path;
        }

        private void PlaceInternalRoadTile(Vector3Int roadGridPos)
        {
            if (!_roadTilemap || !_roadTile) return;
            
            // Ensure the position is within bounds
            if (roadGridPos.x < -100 || roadGridPos.x > 100 || 
                roadGridPos.y < -100 || roadGridPos.y > 100)
            {
                Debug.LogWarning($"Road position out of bounds: {roadGridPos}");
                return;
            }
            
            _roadTilemap.SetTile(roadGridPos, _roadTile);
            _roadTilemap.SetTileFlags(roadGridPos, TileFlags.None);
            _roadTilemap.SetColor(roadGridPos, roadColor);
            
            var tilemapRenderer = _roadTilemap.GetComponent<TilemapRenderer>();
            if (tilemapRenderer)
            { 
                tilemapRenderer.sortingOrder = 3;
            }
        }

        private void OnDestroy()
        {
            // Clean up the road grid when the settlement is destroyed
            if (_roadGridObject)
            {
                Destroy(_roadGridObject);
            }
            
            if (_roadTile)
            {
                Destroy(_roadTile);
            }
        }

        private void OnDrawGizmos()
        {
            if (!showDebugVisuals || !Application.isPlaying) return;

            // Draw settlement radius
            if (settlementRadius != null)
            {
                Gizmos.color = radiusGizmoColor;
                var center = transform.position;
                var radius = settlementRadius.radius;
            
                // Draw filled circle for radius
                UnityEditor.Handles.color = radiusGizmoColor;
                UnityEditor.Handles.DrawSolidDisc(center, Vector3.forward, radius);
            
                // Draw outline
                Gizmos.color = new Color(radiusGizmoColor.r, radiusGizmoColor.g, radiusGizmoColor.b, 1f);
                DrawCircle(center, radius, 32);
            }

            // Draw buildable area
            if (_settlementBuildableTilesInRadius == null || _gridData == null) return;
            Gizmos.color = buildableAreaGizmoColor;
            foreach (var worldPos in _settlementBuildableTilesInRadius.Select(tile => _gridData.CellToWorld(tile)))
            {
                Gizmos.DrawCube(worldPos + new Vector3(0.5f, 0.5f, 0), new Vector3(0.9f, 0.9f, 0.1f));
            }
        }

        private static void DrawCircle(Vector3 center, float radius, int segments)
        {
            var angle = 0f;
            var angleStep = 2f * Mathf.PI / segments;
            var previousPoint = center + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0);

            for (var i = 0; i <= segments; i++)
            {
                angle += angleStep;
                var nextPoint = center + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0);
                Gizmos.DrawLine(previousPoint, nextPoint);
                previousPoint = nextPoint;
            }
        }
    }
} 