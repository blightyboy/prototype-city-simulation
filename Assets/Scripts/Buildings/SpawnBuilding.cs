using System.Collections.Generic;
using System.Linq;
using Settlements;
using UnityEngine;
using UnityEngine.Tilemaps;
using Random = UnityEngine.Random;
using UnityEngine.EventSystems;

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
        
        [SerializeField] private TileBase roadTile; // Tile to use for internal roads
        
        private Settlement _settlement;
        private GridData _gridData;
        private BuildingManager _buildingManager;
        private List<Vector3Int> _buildableTiles;
        private readonly List<Vector3Int> _settlementBuildableTilesInRadius = new();
        private Dictionary<int, int> _buildingsPerSize;
        private Vector3Int _settlementTilePosition;
        private int _buildingCount;
        private int _capitalSize;
        private RandomiseBuilding _randomiseBuilding;
        private int _maxBuildingsPerSettlement;
        private Transform _buildingsParent; // Toggle debug visualization

        // Expose the parent settlement for external access
        public Settlement ParentSettlement => _settlement;
        
        // Expose the radius collider for interaction checks
        public CircleCollider2D SettlementRadiusCollider => settlementRadius;

        public void Initialize(Settlement parentSettlement, Vector3Int position, List<Vector3Int> buildableTiles, int size, GridData gridData, BuildingManager buildingManager, Transform buildingsParent)
        {
            _settlement = parentSettlement; // Store reference to the parent settlement
            _gridData = gridData;
            _buildingManager = buildingManager;
            _buildingCount = 0;
            _settlementTilePosition = position;
            _buildableTiles = buildableTiles;
            _buildingsParent = buildingsParent;
        
            // Use the passed size parameter instead of random
            _capitalSize = Mathf.Clamp(size, minCapitalSize, maxCapitalSize);
            // Calculate max buildings based on capital size
            _maxBuildingsPerSettlement = baseMaxBuildings + ((_capitalSize - 1) * buildingsPerSizeIncrease);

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

            gameObject.name = $"{gameObject.name}_Size{_capitalSize}"; 
            transform.position = centerPosition;
            
            CalculateSettlementRadius();
            InitializeBuildingCounts();
            
            // Register the capital building
            if (_buildingManager)
            {
                _buildingManager.RegisterBuilding(gameObject, _settlementTilePosition, _capitalSize);
            }
            
            SpawnBuildings();
        }
        
        private void CalculateSettlementRadius()
        {
            // Calculate settlement bounds based on capital center
            var capitalCenter = _settlementTilePosition + new Vector3Int(_capitalSize / 2, _capitalSize / 2, 0);
        
            // Calculate base radius and apply scaling based on capital size
            var baseRadius = _capitalSize * radiusMultiplier;
            var sizeScaling = 1f + (_capitalSize - minCapitalSize) * 0.2f; // Larger capitals get bigger radius
            var gridRadius = baseRadius * sizeScaling;
        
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
            if (!settlementRadius) return;
            settlementRadius.radius = worldRadius;
            settlementRadius.enabled = true;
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
        }

        private void SpawnBuildings()
        {
            if (_settlement == null || !_gridData) return;
            
            var availableTiles = new List<Vector3Int>(_settlementBuildableTilesInRadius);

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

                    var building = Instantiate(buildingPrefab, centerPosition, Quaternion.identity, _buildingsParent);  
                    // Set the building's sorting order to 5
                    var buildingRenderer = building.GetComponent<TilemapRenderer>();
                    if (buildingRenderer)
                    {
                        buildingRenderer.sortingOrder = 5;
                    } 
                    
                    building.name = $"Building_{_buildingCount}_Size{buildingSize}";
                    
                    var randomiseBuilding = building.GetComponent<RandomiseBuilding>();
                    if (randomiseBuilding)
                    {
                        randomiseBuilding.buildingSize = buildingSize;
                        randomiseBuilding.UpdateBuildingType();
                    }
                    
                    if (_buildingManager)
                    {
                        _buildingManager.RegisterBuilding(building, tilePosition, buildingSize, gameObject);
                    }
                    
                    // Remove the used tiles from available tiles and color them
                    RemoveBuildingTiles(tilePosition, buildingSize, availableTiles);
                    
                    _buildingCount++;
                    placed = true;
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