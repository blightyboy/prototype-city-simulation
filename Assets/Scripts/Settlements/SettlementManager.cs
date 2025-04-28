using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Buildings;
using UnityEngine;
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
        
        [SerializeField] private TileBase cliffTile;  // Add cliff tile reference

        [Header("Road Configuration")]
        [SerializeField] private TileBase roadTile;
        
        [SerializeField] private Tilemap roadTilemap;
        [SerializeField] private Grid roadGrid;

        private const int RoadGridScale = 9; // Each ground cell is 9x9 in road grid

        [Header("Building Configuration")]
        [SerializeField] public Transform settlements;
        
        [SerializeField] public Transform buildings;
        
        private GridScript _gridScript;
        private GridData _gridData;
        private BuildingManager _buildingManager;
    
        private readonly List<Settlement> _activeSettlements = new(); 

        public IEnumerator Initialize(GridData gridData, GridScript gridScript, BuildingManager buildingManager)
        {
            _gridData = gridData;
            _buildingManager = buildingManager;
            _gridScript = gridScript;

            yield return null;
        }

        public IEnumerator GenerateSettlementsAsync()
        {
            if (!_gridData || !_gridData.AreBuildableTilesReady())
            {
                yield break;
            }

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
                    totalAttempts += attempts;
                    continue;
                }

                // Create settlement with size based on available space
                var settlementSize = DetermineSettlementSize(tilePosition, buildableTiles);
                
                var settlement = CreateSettlement(tilePosition, settlementSize, buildableTiles);
                
                if (settlement != null)
                {
                    _activeSettlements.Add(settlement);
                    settlementsPlaced++;
                    
                    // Remove tiles within minimum settlement distance to prevent clustering
                    buildableTiles.RemoveAll(tile => 
                        Vector3.Distance(_gridData.CellToWorld(tile), _gridData.CellToWorld(tilePosition)) <= minSettlementDistance
                    );
                }
                else
                {
                    // Remove the failed position from buildable tiles
                    buildableTiles.Remove(tilePosition);
                }

                totalAttempts += attempts;
                yield return null;
            }
            
            // Clear and prepare highway tilemap
            if (_gridScript && _gridScript.highwayTilemap)
            {
                _gridScript.highwayTilemap.ClearAllTiles();
                var tilemapRenderer = _gridScript.highwayTilemap.GetComponent<TilemapRenderer>();
                if (tilemapRenderer)
                {
                    tilemapRenderer.sortingOrder = 4; 
                    tilemapRenderer.enabled = true;
                }
            }
        
            yield return StartCoroutine(GenerateHighwaysAsync());

            // After settlements are placed and highways are generated
            foreach (var settlement in _activeSettlements)
            {
                yield return StartCoroutine(GenerateSettlementRoadsAsync(settlement));
            }

            // Refresh road tilemap
            roadTilemap.RefreshAllTiles();
        }

        private IEnumerator GenerateHighwaysAsync()
        {
            if (_activeSettlements.Count < 2 || !highwayTile || !_gridScript || !_gridScript.highwayTilemap)
            {
                yield break;
            }
            
            var placedPaths = new HashSet<Vector3Int>();
            var connectedPairs = new HashSet<(Settlement, Settlement)>();
            var highwayTilemap = _gridScript.highwayTilemap;
            var groundTilemap = _gridScript.groundTilemap;
            var waterTilemap = _gridScript.waterTilemap;

            // Create edges for minimum spanning tree
            var edges = new List<(Settlement, Settlement, float)>();
            for (var i = 0; i < _activeSettlements.Count; i++)
            {
                for (var j = i + 1; j < _activeSettlements.Count; j++)
                {
                    var dist = Vector3Int.Distance(_activeSettlements[i].Position, _activeSettlements[j].Position);
                    edges.Add((_activeSettlements[i], _activeSettlements[j], dist));
                }
            }

            edges.Sort((a, b) => a.Item3.CompareTo(b.Item3));

            // Create disjoint set for Kruskal's algorithm
            var disjointSet = new Dictionary<Settlement, Settlement>();
            foreach (var settlement in _activeSettlements)
            {
                disjointSet[settlement] = settlement;
            }

            // Kruskal's algorithm to create minimum spanning tree
            foreach (var (settlement1, settlement2, _) in edges)
            {
                var root1 = FindSet(settlement1, disjointSet);
                var root2 = FindSet(settlement2, disjointSet);

                if (root1 == root2) continue;
                var path = FindPathBetweenSettlements(settlement1.Position, settlement2.Position);
                if (path == null) continue;

                yield return StartCoroutine(PlaceHighwayPath(path, highwayTilemap, groundTilemap, waterTilemap, placedPaths));
                connectedPairs.Add((settlement1, settlement2));
                disjointSet[root2] = root1;

                yield return null;
            }

            // Add a few strategic additional connections
            var additionalConnectionsCount = Mathf.Min(3, _activeSettlements.Count / 4);
            var attemptedPairs = new HashSet<(Settlement, Settlement)>();

            for (var i = 0; i < additionalConnectionsCount; i++)
            {
                var bestConnection = edges
                    .Where(e => !connectedPairs.Contains((e.Item1, e.Item2)) && 
                                !connectedPairs.Contains((e.Item2, e.Item1)) &&
                                !attemptedPairs.Contains((e.Item1, e.Item2)) &&
                                !attemptedPairs.Contains((e.Item2, e.Item1)))
                    .OrderBy(e => e.Item3)
                    .FirstOrDefault();

                if (bestConnection.Item1 == null) continue;

                var path = FindPathBetweenSettlements(bestConnection.Item1.Position, bestConnection.Item2.Position);
                if (path == null)
                {
                    attemptedPairs.Add((bestConnection.Item1, bestConnection.Item2));
                    continue;
                }

                // Check if this path would create an interesting intersection
                var createsCrossroad = path.Any(pos => placedPaths.Any(p => Vector3Int.Distance(pos, p) is > 2 and < 5));

                if (createsCrossroad)
                {
                    yield return StartCoroutine(PlaceHighwayPath(path, highwayTilemap, groundTilemap, waterTilemap, placedPaths));
                    connectedPairs.Add((bestConnection.Item1, bestConnection.Item2));
                }
                
                attemptedPairs.Add((bestConnection.Item1, bestConnection.Item2));
                yield return null;
            }

            // Final refresh of all tilemaps
            highwayTilemap.RefreshAllTiles();
            groundTilemap.RefreshAllTiles();
            waterTilemap.RefreshAllTiles();
        }

        private Settlement FindSet(Settlement settlement, Dictionary<Settlement, Settlement> disjointSet)
        {
            if (disjointSet[settlement] != settlement)
            {
                disjointSet[settlement] = FindSet(disjointSet[settlement], disjointSet);
            }
            
            return disjointSet[settlement];
        }

        private IEnumerator PlaceHighwayPath(List<Vector3Int> path, Tilemap highwayTilemap, Tilemap groundTilemap, Tilemap waterTilemap, HashSet<Vector3Int> placedPaths)
        {
            foreach (var pos in path.Where(pos => _gridScript.IsValidHighwayPosition(pos) && !placedPaths.Contains(pos)))
            {
                // Place the highway tile without coloration
                highwayTilemap.SetTile(pos, highwayTile);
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

            // Get buildable tiles within settlement radius
            var radius = size * 3; // Calculate radius for tile collection

            var settlementTiles = buildableTiles.Where(tile => Vector3Int.Distance(position, tile) <= radius && _gridData.BuildableTiles.Contains(tile)).ToList();

            // Only create settlement if we have enough buildable tiles
            var requiredTiles = size * size * 2; // Require more tiles based on size
            if (settlementTiles.Count < requiredTiles)
            {
                return null;
            }
            
            var settlement = new Settlement();

            // --- Generate Stats --- 
            var generatedName = GenerateSettlementName(); 
            var determinedType = DetermineSettlementType(size, settlementTiles.Count); 
            var generatedAge = Random.Range(50, 500); 
            var defenseLevel = DetermineDefenseLevel(determinedType, generatedAge);
            var alignment = DetermineAlignment();
            
            // Example Population/Wealth calculation (Refine as needed)
            var population = (int)(settlementTiles.Count * (2 + size) * Random.Range(0.8f, 1.2f)); // Base on tiles, size, randomness
            var wealth = (int)(population * (1 + (int)determinedType) * Random.Range(0.5f, 1.5f)); // Base on pop, type, randomness
            // ---------------------

            settlement.Initialize(
                position, size, settlementTiles, _gridData, _buildingManager, buildings,
                generatedName, determinedType,
                population, wealth,
                defenseLevel, alignment, generatedAge
            );

            // Adjust center position calculation
            var centerPosition = _gridData.CellToWorld(position);
            centerPosition.x += 0.5f;
            centerPosition.y += 0.5f;

            var settlementObject = Instantiate(settlementPrefab, centerPosition, Quaternion.identity, settlements);
            settlementObject.name = $"Settlement_{generatedName.Replace(" ", "_")}_{position.x}_{position.y}"; // Use generated name

            var buildingSpawner = settlementObject.GetComponent<SpawnBuilding>();
            if (buildingSpawner)
            {
                // Pass size instead of radius to Initialize
                settlement.SetBuildingSpawner(buildingSpawner);
            }
            else
            {
                Destroy(settlementObject); // Clean up if spawner missing
                return null;
            }

            return settlement;
        }

        // --- Settlement Stat Generation Helpers ---

        private static string GenerateSettlementName()
        {
            // Simple placeholder procedural name generator
            string[] prefixes = { "Oak", "Willow", "Stone", "Clear", "Iron", "Gold", "Fair", "North", "South", "East", "West", "Bright" };
            string[] suffixes = { "wood", "creek", "ford", "town", "vale", "ridge", "watch", "stead", "haven", "field", "bridge", "port" };
            string[] middles = { "en", "a", "i", "o", "u", "" }; // Optional middle vowel/connector

            var prefix = prefixes[Random.Range(0, prefixes.Length)];
            var middle = middles[Random.Range(0, middles.Length)];
            var suffix = suffixes[Random.Range(0, suffixes.Length)];

            // Avoid prefix == suffix (like Stonestone)
            if (prefix.ToLower().Contains(suffix.ToLower()) || suffix.ToLower().Contains(prefix.ToLower())) {
                suffix = suffixes[Random.Range(0, suffixes.Length)]; // Try suffix again
            }
            
            // Simple check for awkward vowel combos or empty middle
            if (middle == "" || (!IsVowel(prefix[^1]) && !IsVowel(suffix[0]))) {
                return prefix + suffix;
            }

            return prefix + middle + suffix;
        }

        private static bool IsVowel(char c) {
            return "aeiouAEIOU".Contains(c);
        }

        private SettlementType DetermineSettlementType(int size, int buildableTileCount)
        {
            return size switch
            {
                // Determine type based on capital size and maybe available space
                >= 3 when buildableTileCount > 40 => SettlementType.City,
                >= 2 when buildableTileCount > 25 => SettlementType.Town,
                >= 1 when buildableTileCount > 10 => SettlementType.Village,
                _ => SettlementType.Hamlet
            };
        }

        private static SettlementDefense DetermineDefenseLevel(SettlementType type, int age)
        {
            // Basic defense based on type and age
            var defenseChance = Random.value;
            switch (type)
            {
                case SettlementType.City:
                    return age switch
                    {
                        > 300 when defenseChance < 0.8f => SettlementDefense.Fortified,
                        > 150 when defenseChance < 0.6f => SettlementDefense.StoneWall,
                        _ => SettlementDefense.WoodenWall
                    };
                case SettlementType.Town:
                    return age switch
                    {
                        > 200 when defenseChance < 0.6f => SettlementDefense.StoneWall,
                        > 100 when defenseChance < 0.4f => SettlementDefense.WoodenWall,
                        _ => SettlementDefense.Militia
                    };
                case SettlementType.Village:
                    if (age > 100 && defenseChance < 0.3f) return SettlementDefense.WoodenWall;
                    return defenseChance < 0.5f ? SettlementDefense.Militia : SettlementDefense.None;
                case SettlementType.Hamlet:
                case SettlementType.Metropolis:
                default:
                    return SettlementDefense.None;
            }
        }

        private static SettlementAlignment DetermineAlignment()
        {            
            // Simple random alignment for now - Could be influenced by neighbors, events, etc.
            var values = System.Enum.GetValues(typeof(SettlementAlignment));
            // Exclude Unaligned for random assignment? Depends on game design.
            return (SettlementAlignment)values.GetValue(Random.Range(0, values.Length - 1)); 
        }

        // --- End Helpers ---

        private bool IsValidSettlementPosition(Vector3Int position)
        {
            // Check if position is too close to map edges
            var edgeBuffer = minSettlementDistance;
            if (position.x < edgeBuffer || position.x > textureSize - edgeBuffer ||
                position.y < edgeBuffer || position.y > textureSize - edgeBuffer)
            {
                return false;
            }

            // Check distance from other settlements
            if (_activeSettlements.Select(settlement => Vector3.Distance(
                    _gridData.CellToWorld(position),
                    _gridData.CellToWorld(settlement.Position)
                )).Any(distance => distance < minSettlementDistance))
            {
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
                    return true;
                }
            }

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

        private IEnumerator GenerateSettlementRoadsAsync(Settlement settlement)
        {
            if (!roadTilemap || !roadTile) yield break;

            var settlementObject = settlement.BuildingSpawner.gameObject;
            var settlementBuildings = _buildingManager.GetSettlementBuildings(settlementObject);
            if (settlementBuildings.Count < 1) yield break; // Need at least the capital

            // --- Step 1: Calculate Occupied Cells and Perimeters ---
            var occupiedBuildingCells = new HashSet<Vector3Int>();
            var buildingPerimeters = new Dictionary<GameObject, List<Vector3Int>>();

            foreach (var building in settlementBuildings)
            {
                var (buildingPos, buildingSize) = _buildingManager.GetBuildingInfo(building);
                var perimeter = new List<Vector3Int>();

                // Calculate occupied cells
                var bLeft = buildingPos.x * RoadGridScale;
                var bRight = (buildingPos.x + buildingSize) * RoadGridScale;
                var bBottom = buildingPos.y * RoadGridScale;
                var bTop = (buildingPos.y + buildingSize) * RoadGridScale;
                for (var x = bLeft; x < bRight; x++)
                {
                    for (var y = bBottom; y < bTop; y++)
                    {
                        occupiedBuildingCells.Add(new Vector3Int(x, y, 0));
                    }
                }

                // Calculate perimeter points
                var periLeft = buildingPos.x * RoadGridScale - 1;
                var periRight = (buildingPos.x + buildingSize) * RoadGridScale;
                var periBottom = buildingPos.y * RoadGridScale - 1;
                var periTop = (buildingPos.y + buildingSize) * RoadGridScale;

                for (var x = periLeft; x <= periRight; x++)
                {
                    perimeter.Add(new Vector3Int(x, periBottom, 0));
                    perimeter.Add(new Vector3Int(x, periTop, 0));
                }
                
                for (var y = periBottom + 1; y < periTop; y++)
                {
                    perimeter.Add(new Vector3Int(periLeft, y, 0));
                    perimeter.Add(new Vector3Int(periRight, y, 0));
                }
                
                buildingPerimeters[building] = perimeter;
            }
            
            yield return null; // Yield after calculations

            // --- Step 2: Draw Capital Perimeter (Priority) ---
            var placedRoads = new HashSet<Vector3Int>();
            var placementCount = 0;
            if (buildingPerimeters.TryGetValue(settlementObject, out var capitalPerimeter))
            {
                foreach (var point in capitalPerimeter.Where(point => !occupiedBuildingCells.Contains(point)))
                {
                    roadTilemap.SetTile(point, roadTile);
                    placedRoads.Add(point); // Track placed roads
                    placementCount++;
                }

                if (placementCount > 0) { yield return null; placementCount = 0; } // Yield if work was done
            }
            else
            {
                Debug.LogError("Capital perimeter not found during drawing phase!");
                yield break;
            }

            // --- Step 3: Draw Other Perimeters ---
            foreach (var building in settlementBuildings.Where(building => building != settlementObject))
            {
                if (!buildingPerimeters.TryGetValue(building, out var perimeter)) continue;
                placementCount += perimeter.Count(point => PlaceRoadTile(point, placedRoads, occupiedBuildingCells));
                if (placementCount <= 50) continue;
                yield return null; placementCount = 0; // Yield occasionally
            }
            
            yield return null; // Yield after all perimeters drawn

            // --- Step 4: Connect non-capital buildings to capital perimeter ---
            foreach (var building in settlementBuildings.Where(building => building != settlementObject))
            {
                if (!buildingPerimeters.TryGetValue(building, out var buildingPerimeter))
                    continue; // Should not happen

                // Find closest pair of points between this building's perimeter and capital's perimeter
                Vector3Int closestBuildingPoint = default;
                Vector3Int closestCapitalPoint = default;
                var minDistanceSq = float.MaxValue;

                // Ensure we only consider points *actually on the drawn road perimeters*
                var validBuildingPoints = buildingPerimeter.Where(p => placedRoads.Contains(p));
                var validCapitalPoints = capitalPerimeter.Where(p => placedRoads.Contains(p));
                var capitalPoints = validCapitalPoints as Vector3Int[] ?? validCapitalPoints.ToArray();

                foreach (var bp in validBuildingPoints)
                {
                    foreach (var cp in capitalPoints)
                    {
                        var distSq = (bp - cp).sqrMagnitude;
                        if (!(distSq < minDistanceSq)) continue;
                        minDistanceSq = distSq;
                        closestBuildingPoint = bp;
                        closestCapitalPoint = cp;
                    }
                }

                // If valid points found, draw the connecting line
                if (!Mathf.Approximately(minDistanceSq, float.MaxValue))
                {
                    placementCount += DrawRoadLine(closestBuildingPoint, closestCapitalPoint, placedRoads, occupiedBuildingCells);
                    // Yield occasionally
                    if (placementCount > 50) { yield return null; placementCount = 0; }
                }
                else
                {
                    // This is more likely now if buildings are very isolated
                    // Debug.LogWarning($"Could not find valid connection points between building {building.name} and capital.");
                }
                
                yield return null; // Yield after each building connection attempt
            }

            // Final refresh is done outside this coroutine
        }

        // Helper function to draw a straight road line using Manhattan steps
        private int DrawRoadLine(Vector3Int start, Vector3Int end, HashSet<Vector3Int> placedRoads, HashSet<Vector3Int> occupiedCells)
        {
            var current = start;
            var placedCount = 0;
            var steps = 0;
            var maxSteps = (Mathf.Abs(start.x - end.x) + Mathf.Abs(start.y - end.y)) * 2; // Safety limit

            while (current != end && steps < maxSteps)
            {
                var moved = false;
                // Try horizontal move first
                if (current.x != end.x)
                {
                    var nextX = current.x + (end.x > current.x ? 1 : -1);
                    var nextPos = new Vector3Int(nextX, current.y, 0);
                    if (PlaceRoadTile(nextPos, placedRoads, occupiedCells))
                    {
                        placedCount++;
                        current = nextPos;
                        moved = true;
                    }
                }
                
                // Then vertical move if horizontal didn't happen or isn't needed
                if (!moved && current.y != end.y)
                {
                    var nextY = current.y + (end.y > current.y ? 1 : -1);
                    var nextPos = new Vector3Int(current.x, nextY, 0);
                    if (PlaceRoadTile(nextPos, placedRoads, occupiedCells))
                    {
                        placedCount++;
                        current = nextPos;
                        moved = true;
                    }
                }
                
                // If neither move worked, path is blocked
                if (!moved) 
                { 
                    // Debug.LogWarning($"Road line blocked from {start} to {end} near {current}");
                    break; 
                }
                
                steps++;
            }
            
            return placedCount;
        }

        private bool PlaceRoadTile(Vector3Int position, HashSet<Vector3Int> placedRoads, HashSet<Vector3Int> occupiedBuildingCells)
        {
            // Don't place if already a road or under a building
            if (placedRoads.Contains(position) || occupiedBuildingCells.Contains(position))
            {
                return false;
            }
            
            roadTilemap.SetTile(position, roadTile);
            placedRoads.Add(position);
            return true;
        }
    }
} 