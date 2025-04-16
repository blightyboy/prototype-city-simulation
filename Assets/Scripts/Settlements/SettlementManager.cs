using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Buildings;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Tilemaps;
using Random = UnityEngine.Random;

namespace Settlements
{
    public class SettlementManager : MonoBehaviour
    {
        [Header("Settlement Configuration")]
        [SerializeField] private float minSettlementDistance = 35f;
        
        [SerializeField] private int textureSize = 250;
        [SerializeField] private int settlementsToGenerate = 12;
        [SerializeField] private GameObject settlementPrefab;
    
        [Header("Highway Configuration")]
        [SerializeField] private TileBase highwayTile;  // Changed from roadTile
    
        [SerializeField] private Color highwayColor = new(0.4f, 0.4f, 0.4f, 1f);  // Dark gray for highways
        [SerializeField] private TileBase cliffTile;  // Add cliff tile reference
    
        [Header("Building Configuration")]
        [SerializeField] public Transform settlements;
        
        private GridScript _gridScript;
        private GridData _gridData;
        private BuildingManager _buildingManager;
    
        private readonly List<Settlement> _activeSettlements = new();

        public void Initialize(GridData gridData, GridScript gridScript, BuildingManager buildingManager)
        {
            _gridData = gridData;
            _buildingManager = buildingManager;
            _gridScript = gridScript;
        }

        public IEnumerator GenerateSettlementsAsync()
        {
            Debug.Log("Starting GenerateSettlementsAsync...");
            
            if (!_gridData || !_gridData.AreBuildableTilesReady())
            {
                Debug.LogError($"Cannot generate settlements - Buildable tiles not ready! BuildableTiles is {(_gridData.BuildableTiles == null ? "null" : "empty")}");
                yield break;
            }

            Debug.Log($"Starting settlement generation with {_gridData.BuildableTiles.Count} buildable tiles");
            var buildableTiles = new List<Vector3Int>(_gridData.BuildableTiles);
            const int maxAttempts = 1000;
            var settlementsPlaced = 0;
            var totalAttempts = 0;

            // Shuffle the buildable tiles list for random access
            for (var i = buildableTiles.Count - 1; i > 0; i--)
            {
                var j = Random.Range(0, i + 1);
                (buildableTiles[i], buildableTiles[j]) = (buildableTiles[j], buildableTiles[i]);
            }

            Debug.Log($"Starting settlement placement with {buildableTiles.Count} shuffled buildable tiles");

            while (settlementsPlaced < settlementsToGenerate && buildableTiles.Count > 0 && totalAttempts < maxAttempts)
            {
                var validPosition = false;
                var tilePosition = Vector3Int.zero;
                var attempts = 0;

                while (!validPosition && attempts < 100 && buildableTiles.Count > 0)
                {
                    // Take a tile from our shuffled list
                    var index = Random.Range(0, buildableTiles.Count);
                    tilePosition = buildableTiles[index];
                    
                    // Check if this position is valid for a settlement
                    validPosition = IsValidSettlementPosition(tilePosition);
                    
                    if (!validPosition)
                    {
                        // Remove the invalid tile and try another
                        buildableTiles.RemoveAt(index);
                    }
                    
                    attempts++;
                }

                if (!validPosition)
                {
                    Debug.LogWarning($"Failed to find valid position after {attempts} attempts. Remaining tiles: {buildableTiles.Count}");
                    totalAttempts += attempts;
                    continue;
                }

                // Create settlement with size based on available space
                var settlementSize = DetermineSettlementSize(tilePosition, buildableTiles);
                Debug.Log($"Attempting to create settlement of size {settlementSize} at {tilePosition}");
                
                var settlement = CreateSettlement(tilePosition, settlementSize, buildableTiles);
                
                if (settlement != null)
                {
                    _activeSettlements.Add(settlement);
                    settlementsPlaced++;
                    
                    // Remove tiles within minimum settlement distance to prevent clustering
                    buildableTiles.RemoveAll(tile => 
                        Vector3.Distance(_gridData.CellToWorld(tile), _gridData.CellToWorld(tilePosition)) <= minSettlementDistance
                    );
                    
                    Debug.Log($"Created settlement {settlementsPlaced}/{settlementsToGenerate} at {tilePosition}. Remaining buildable tiles: {buildableTiles.Count}");
                }
                else
                {
                    Debug.LogError($"Failed to create settlement at {tilePosition}");
                    // Remove the failed position from buildable tiles
                    buildableTiles.Remove(tilePosition);
                }

                totalAttempts += attempts;
                yield return null;
            }

            if (settlementsPlaced < settlementsToGenerate)
            {
                Debug.LogWarning($"Could only place {settlementsPlaced} out of {settlementsToGenerate} settlements. " +
                                 $"Total attempts: {totalAttempts}, Remaining buildable tiles: {buildableTiles.Count}");
            }

            Debug.Log($"Settlement generation complete. Created {_activeSettlements.Count} settlements");
        
            // Clear and prepare highway tilemap
            if (_gridScript && _gridScript.highwayTilemap)
            {
                _gridScript.highwayTilemap.ClearAllTiles();
                var tilemapRenderer = _gridScript.highwayTilemap.GetComponent<TilemapRenderer>();
                if (tilemapRenderer)
                {
                    tilemapRenderer.sortingOrder = 3;
                    tilemapRenderer.enabled = true;
                }
            }
            else
            {
                Debug.LogError("Highway tilemap or GridScript is null!");
            }
        
            Debug.Log("About to start highway generation...");
            yield return StartCoroutine(GenerateRoadsAsync());
            Debug.Log("Highway generation completed");
        }

        private IEnumerator GenerateRoadsAsync()
        {
            if (_activeSettlements.Count < 2 || !highwayTile || !_gridScript || !_gridScript.highwayTilemap)
            {
                Debug.LogError($"Cannot generate highways. Settlements: {_activeSettlements.Count}, HighwayTile: {highwayTile}, GridScript: {_gridScript}, Tilemap: {_gridScript.highwayTilemap}");
                yield break;
            }

            Debug.Log("Starting highway generation...");
            
            var placedPaths = new HashSet<Vector3Int>();
            var connectedPairs = new HashSet<(Settlement, Settlement)>();
            var highwayTilemap = _gridScript.highwayTilemap;
            var groundTilemap = _gridScript.groundTilemap;
            var waterTilemap = _gridScript.waterTilemap;

            // First, connect nearest neighbors (primary roads)
            foreach (var settlement in _activeSettlements)
            {
                // Find the 2 closest settlements that aren't already connected
                var nearestSettlements = _activeSettlements
                    .Where(s => s != settlement && !connectedPairs.Contains((settlement, s)) && !connectedPairs.Contains((s, settlement)))
                    .OrderBy(s => Vector3Int.Distance(settlement.Position, s.Position))
                    .Take(2);

                foreach (var nearSettlement in nearestSettlements)
                {
                    var path = FindPathBetweenSettlements(settlement.Position, nearSettlement.Position);
                    if (path == null) continue;

                    yield return StartCoroutine(PlaceRoadPath(path, highwayTilemap, groundTilemap, waterTilemap, placedPaths));
                    connectedPairs.Add((settlement, nearSettlement));
                    Debug.Log($"Placed primary road between settlements at {settlement.Position} and {nearSettlement.Position}");
                    
                    // Give Unity a chance to process other things
                    if (connectedPairs.Count % 3 == 0) yield return null;
                }
            }

            // Then add a few strategic crossroads between unconnected settlements
            var processedSettlements = new HashSet<Settlement>();
            foreach (var settlement in _activeSettlements)
            {
                if (processedSettlements.Contains(settlement)) continue;
                
                // Find an unconnected settlement that would create a good crossroad
                var potentialConnections = _activeSettlements
                    .Where(s => s != settlement && 
                                !connectedPairs.Contains((settlement, s)) && 
                                !connectedPairs.Contains((s, settlement)) &&
                                !processedSettlements.Contains(s))
                    .OrderBy(s => Vector3Int.Distance(settlement.Position, s.Position))
                    .Take(1);

                foreach (var targetSettlement in potentialConnections)
                {
                    var path = FindPathBetweenSettlements(settlement.Position, targetSettlement.Position);
                    if (path == null) continue;

                    // Check if this path crosses near any existing road
                    var midPoint = path[path.Count / 2];
                    var createsCrossroad = placedPaths.Select(placedPos => Vector3Int.Distance(midPoint, placedPos)).Any(dist => dist is > 2 and < 5);

                    if (!createsCrossroad) continue;
                    yield return StartCoroutine(PlaceRoadPath(path, highwayTilemap, groundTilemap, waterTilemap, placedPaths));
                    connectedPairs.Add((settlement, targetSettlement));
                    Debug.Log($"Placed crossroad between settlements at {settlement.Position} and {targetSettlement.Position}");
                }
                
                processedSettlements.Add(settlement);
                yield return null;
            }

            // Final refresh of all tilemaps
            highwayTilemap.RefreshAllTiles();
            groundTilemap.RefreshAllTiles();
            waterTilemap.RefreshAllTiles();
            Debug.Log($"Highway generation complete. Created {connectedPairs.Count} road connections.");
        }

        private IEnumerator PlaceRoadPath(List<Vector3Int> path, Tilemap highwayTilemap, Tilemap groundTilemap, Tilemap waterTilemap, HashSet<Vector3Int> placedPaths)
        {
            foreach (var pos in path.Where(pos => _gridScript.IsValidHighwayPosition(pos) && !placedPaths.Contains(pos)))
            {
                // Place the highway tile
                highwayTilemap.SetTile(pos, highwayTile);
                highwayTilemap.SetTileFlags(pos, TileFlags.None);
                highwayTilemap.SetColor(pos, highwayColor);
                placedPaths.Add(pos);

                // Check and replace water tiles around the highway with cliffs
                for (var x = -1; x <= 1; x++)
                {
                    for (var y = -1; y <= 1; y++)
                    {
                        if (x == 0 && y == 0) continue;
                        var surroundingPos = pos + new Vector3Int(x, y, 0);
                        if (!waterTilemap.HasTile(surroundingPos)) continue;
                        waterTilemap.SetTile(surroundingPos, null);
                        groundTilemap.SetTile(surroundingPos, cliffTile);
                    }
                }
            }
            
            yield return null;
        }

        private List<Vector3Int> FindPathBetweenSettlements(Vector3Int start, Vector3Int end)
        {
            var openSet = new List<PathNode>();
            var closedSet = new HashSet<Vector3Int>();
            var cameFrom = new Dictionary<Vector3Int, Vector3Int>();
            var gScore = new Dictionary<Vector3Int, float>();
            var fScore = new Dictionary<Vector3Int, float>();
            
            openSet.Add(new PathNode { Position = start, F = HeuristicCost(start, end) });
            gScore[start] = 0;
            fScore[start] = HeuristicCost(start, end);

            while (openSet.Count > 0)
            {
                var current = openSet.OrderBy(node => node.F).First();
                
                if (current.Position == end)
                {
                    return ReconstructPath(cameFrom, current.Position);
                }

                openSet.RemoveAll(node => node.Position == current.Position);
                closedSet.Add(current.Position);

                foreach (var neighbor in GetNeighbors(current.Position))
                {
                    if (closedSet.Contains(neighbor))
                        continue;

                    var tentativeGScore = gScore[current.Position] + 1;

                    // Higher cost for water tiles to prefer land paths
                    if (!_gridData.BuildableTiles.Contains(neighbor))
                    {
                        tentativeGScore += 50; // Increased penalty for water tiles
                    }

                    if (gScore.ContainsKey(neighbor) && tentativeGScore >= gScore[neighbor])
                        continue;

                    cameFrom[neighbor] = current.Position;
                    gScore[neighbor] = tentativeGScore;
                    fScore[neighbor] = tentativeGScore + HeuristicCost(neighbor, end);

                    var node = new PathNode { Position = neighbor, F = fScore[neighbor] };
                    if (openSet.All(n => n.Position != neighbor))
                    { 
                        openSet.Add(node);
                    }
                }
            }

            return null;
        }

        private static float HeuristicCost(Vector3Int a, Vector3Int b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        }

        private List<Vector3Int> GetNeighbors(Vector3Int pos)
        {
            var neighbors = new List<Vector3Int>();
        
            // Check all 8 directions for more natural paths
            for (var x = -1; x <= 1; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    if (x == 0 && y == 0) continue;
                
                    var neighbor = pos + new Vector3Int(x, y, 0);
                    if (neighbor.x >= 0 && neighbor.x < textureSize && 
                        neighbor.y >= 0 && neighbor.y < textureSize)
                    {
                        neighbors.Add(neighbor);
                    }
                }
            }

            return neighbors;
        }

        private static List<Vector3Int> ReconstructPath(Dictionary<Vector3Int, Vector3Int> cameFrom, Vector3Int current)
        {
            var path = new List<Vector3Int> { current };
            while (cameFrom.ContainsKey(current))
            {
                current = cameFrom[current];
                path.Add(current);
            }
        
            path.Reverse();
            return path;
        }

        private struct PathNode
        {
            public Vector3Int Position;
            public float F;
        }

        private Settlement CreateSettlement(Vector3Int position, int size, List<Vector3Int> buildableTiles)
        {
            // First check if the position is actually buildable
            if (!_gridData.BuildableTiles.Contains(position) || !IsValidSettlementPosition(position))
                return null;

            // Increase base size for larger settlements
            Debug.Log($"Creating settlement with base size: {size}");

            // Get buildable tiles within settlement radius
            var radius = size * 3; // Calculate radius for tile collection

            var settlementTiles = buildableTiles.Where(tile => Vector3Int.Distance(position, tile) <= radius && _gridData.BuildableTiles.Contains(tile)).ToList();

            // Only create settlement if we have enough buildable tiles
            var requiredTiles = size * size * 2; // Require more tiles based on size
            if (settlementTiles.Count < requiredTiles)
            {
                Debug.LogWarning($"Not enough buildable tiles for settlement at {position}. Found {settlementTiles.Count}, needed {requiredTiles}");
                return null;
            }

            Debug.Log($"Creating settlement at {position} with size {size}. Found {settlementTiles.Count} buildable tiles");

            var settlement = new Settlement();
            settlement.Initialize(position, size, settlementTiles, _gridData, _buildingManager);

            // Adjust center position calculation
            var centerPosition = _gridData.CellToWorld(position);
            centerPosition.x += 0.5f;
            centerPosition.y += 0.5f;

            var settlementObject = Instantiate(settlementPrefab, centerPosition, Quaternion.identity, settlements);
            settlementObject.name = $"Settlement_{position.x}_{position.y}";
        
            var spriteRenderer = settlementObject.GetComponent<SpriteRenderer>(); 
            if (spriteRenderer)
            {
                spriteRenderer.sortingOrder = 5; // Set capital to sorting layer 5
            }

            var buildingSpawner = settlementObject.GetComponent<SpawnBuilding>();
            if (buildingSpawner)
            {
                // Pass size instead of radius to Initialize
                settlement.SetBuildingSpawner(buildingSpawner);
                Debug.Log($"Settlement initialized with size {size} at {position}");
            }
            else
            {
                Debug.LogError("Settlement prefab is missing SpawnBuilding component!");
                Destroy(settlementObject);
                return null;
            }

            return settlement;
        }

        private bool IsValidSettlementPosition(Vector3Int position)
        {
            // Check if position is too close to map edges
            var edgeBuffer = minSettlementDistance;
            if (position.x < edgeBuffer || position.x > textureSize - edgeBuffer ||
                position.y < edgeBuffer || position.y > textureSize - edgeBuffer)
            {
                Debug.Log($"Position {position} rejected: Too close to map edges");
                return false;
            }

            // Check distance from other settlements
            foreach (var settlement in _activeSettlements)
            {
                var distance = Vector3.Distance(
                    _gridData.CellToWorld(position),
                    _gridData.CellToWorld(settlement.Position)
                );
                if (!(distance < minSettlementDistance)) continue;
                Debug.Log($"Position {position} rejected: Too close to settlement at {settlement.Position} (distance: {distance:F2})");
                return false;
            }

            // Check if enough buildable tiles are available in the area
            const int requiredBuildableTiles = 16;
            var buildableTilesCount = 0;
            var checkRadius = (int)(minSettlementDistance * 0.5f); // Increased from 0.3f to 0.5f

            // Count buildable tiles in a more natural circular pattern
            for (var x = -checkRadius; x <= checkRadius; x++)
            {
                for (var y = -checkRadius; y <= checkRadius; y++)
                {
                    // Skip if outside the circular radius
                    if (x * x + y * y > checkRadius * checkRadius) continue;
                    
                    var checkPos = position + new Vector3Int(x, y, 0);
                    if (checkPos.x < 0 || checkPos.x >= textureSize ||
                        checkPos.y < 0 || checkPos.y >= textureSize ||
                        !_gridData.BuildableTiles.Contains(checkPos)) continue;
                    buildableTilesCount++;
                    if (buildableTilesCount < requiredBuildableTiles) continue;
                    Debug.Log($"Position {position} accepted: Found {buildableTilesCount} buildable tiles in radius {checkRadius}");
                    return true;
                }
            }

            Debug.Log($"Position {position} rejected: Only found {buildableTilesCount} buildable tiles (needed {requiredBuildableTiles})");
            return false;
        }

        private int DetermineSettlementSize(Vector3Int position, List<Vector3Int> buildableTiles)
        {
            const int radius = 3; // Base radius for size check
            var availableTiles = buildableTiles.Count(t => 
                Vector3Int.Distance(position, t) <= radius && 
                IsValidSettlementPosition(t)
            );

            return availableTiles switch
            {
                // Determine size based on available tiles
                >= 25 => 3,
                >= 16 => 2,
                _ => 1
            };
        }

        public List<Settlement> GetActiveSettlements()
        {
            return new List<Settlement>(_activeSettlements);
        }
    }
} 