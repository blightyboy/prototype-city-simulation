using UnityEngine;
using UnityEngine.Tilemaps;
using Random = UnityEngine.Random;
using Unity.Mathematics;
using System.Collections;
using Settlements;

public class GridScript : MonoBehaviour
{
    [Header("Map Generation Settings")]
    public int textureSize = 250;
    
    public float noiseScale = 50f;
    [Range(1, 20)] public int noiseOctaves = 4;
    public int seed = 0;
    public float islandSize = 16f;  // For falloff map
    
    
    [Header("Terrain Levels")]
    public float[] waterLevels = { -0.2f, -0.1f, 0f };  // Multiple water depth levels
    
    public float[] groundLevels = { 0.2f, 0.4f, 0.6f }; // Multiple ground height levels
    
    [Header("References")]
    [SerializeField] public Tilemap groundTilemap;    // Ground tiles
    
    [SerializeField] public Tilemap waterTilemap;     // Water tiles
    [SerializeField] public Tilemap debugTilemap;     // Debug overlay 
    [SerializeField] public Tilemap highwayTilemap;   // Main roads between settlements

    [Header("Grid Settings")]
    public RuleTile[] waterTiles;
    
    public RuleTile[] groundTiles;
    public RuleTile[] debugTiles;

    private SettlementManager _settlementManager;
    private GridData _gridData;
    private GridDebugUI _debugUI;

    private CellScript[,] _grid;
    private float[,] _noiseMap; 
    private Vector2 _noiseOrigin;

    private void Awake()
    {
        if (seed == 0)
        {
            seed = Random.Range(0, 100000000);
        }
        
        _noiseOrigin = new Vector2(Mathf.Sqrt(seed), Mathf.Sqrt(seed));
        _noiseMap = new float[textureSize, textureSize];
        
        // Initialize tilemaps with proper sorting order
        InitializeTilemap(groundTilemap, 0);  // Base ground layer
        InitializeTilemap(waterTilemap, 1);   // Water above ground
        InitializeTilemap(debugTilemap, 2);   // Debug overlay
        InitializeTilemap(highwayTilemap, 3); // Highways
    }

    private static void InitializeTilemap(Tilemap map, int sortingOrder)
    {
        if (map == null) return;
        var tilemapRenderer = map.GetComponent<TilemapRenderer>();
        if (tilemapRenderer != null)
        {
            tilemapRenderer.sortingOrder = sortingOrder;
            tilemapRenderer.enabled = true;
        }
            
        map.ClearAllTiles();
    }

    public IEnumerator Initialize(GridData gridData, SettlementManager settlementManager)
    {
        _gridData = gridData;
        _settlementManager = settlementManager;
        yield return StartCoroutine(GenerateTerrainAsync()); 
    }

    private IEnumerator GenerateTerrainAsync()
    {
        _debugUI = GridDebugUI.GetInstance();
        
        yield return StartCoroutine(GenerateNoiseMapAsync());
        
        // Create grid cells from noise map
        if (LoadingScreen.Instance)
        {
            LoadingScreen.Instance.UpdateState(LoadingScreen.LoadingState.CreatingTerrain);
            LoadingScreen.Instance.UpdateProgress(0.3f);
        }
        
        yield return StartCoroutine(CreateGridCellsAsync());
        
        // Draw tiles based on height values
        if (LoadingScreen.Instance)
        {
            LoadingScreen.Instance.UpdateState(LoadingScreen.LoadingState.PlacingTerrain);
            LoadingScreen.Instance.UpdateProgress(0.5f);
        }
        
        yield return StartCoroutine(DrawTilesetAsync(_grid));
        
        // Force refresh all tilemaps one final time
        yield return new WaitForSeconds(0.1f); // Small delay to ensure loading screen is hidden
        
        if (groundTilemap)
        {
            groundTilemap.RefreshAllTiles();
            groundTilemap.CompressBounds();
        }
        
        if (waterTilemap)
        { 
            waterTilemap.RefreshAllTiles();
            waterTilemap.CompressBounds();
        }
        
        if (highwayTilemap)
        {
            highwayTilemap.RefreshAllTiles();
            highwayTilemap.CompressBounds();
        }

        if (!debugTilemap) yield break;
        
        debugTilemap.RefreshAllTiles();
        debugTilemap.CompressBounds();
    }

    private float NoiseFunction(float x, float y, Vector2 origin)
    {
        float a = 0, noiseSize = noiseScale, opacity = 1;

        for (var octaves = 0; octaves < noiseOctaves; octaves++)
        {
            var xVal = (x / (noiseSize * textureSize)) + origin.x;
            var yVal = (y / (noiseSize * textureSize)) - origin.y;
            var z = noise.snoise(new float2(xVal, yVal));
            a += Mathf.InverseLerp(0, 1, z) / opacity;

            noiseSize /= 2f;
            opacity *= 2f;
        }

        return a - FallOffMap(x, y, textureSize, islandSize);
    }

    private static float FallOffMap(float x, float y, int size, float islandSizeFallOff)
    {
        float gradient = 1;
        gradient /= (x * y) / (size * size) * (1 - (x / size)) * (1 - (y / size));
        gradient -= 16;
        gradient /= islandSizeFallOff;
        return gradient;
    }

    private IEnumerator GenerateNoiseMapAsync()
    {
        const int chunkSize = 50;
        
        for (var y = 0; y < textureSize; y += chunkSize)
        {
            for (var x = 0; x < textureSize; x += chunkSize)
            {
                for (var cy = y; cy < Mathf.Min(y + chunkSize, textureSize); cy++)
                {
                    for (var cx = x; cx < Mathf.Min(x + chunkSize, textureSize); cx++)
                    {
                        _noiseMap[cx, cy] = NoiseFunction(cx, cy, _noiseOrigin);
                    }
                }
                
                yield return null;
            }
        }
        
        Debug.Log("Noise map generation complete");
    }
    
    private IEnumerator CreateGridCellsAsync()
    {
        const int chunkSize = 50;
        _grid = new CellScript[textureSize, textureSize];
        
        for (var y = 0; y < textureSize; y += chunkSize)
        {
            for (var x = 0; x < textureSize; x += chunkSize)
            {
                for (var cy = y; cy < Mathf.Min(y + chunkSize, textureSize); cy++)
                {
                    for (var cx = x; cx < Mathf.Min(x + chunkSize, textureSize); cx++)
                    {
                        _grid[cx, cy] = new CellScript(_noiseMap[cx, cy]);
                    }
                }
                
                yield return null;
            }
        }
    }
    
    private IEnumerator DrawTilesetAsync(CellScript[,] grid)
    {
        const int chunkSize = 50;
        var tilesPlaced = 0;
        
        for (var y = 0; y < textureSize; y += chunkSize)
        {
            for (var x = 0; x < textureSize; x += chunkSize)
            {
                for (var cy = y; cy < Mathf.Min(y + chunkSize, textureSize); cy++)
                {
                    for (var cx = x; cx < Mathf.Min(x + chunkSize, textureSize); cx++)
                    {
                        var cell = grid[cx, cy];
                        var pos = new Vector3Int(cx, cy, 0);
                        
                        // Clear existing tiles
                        groundTilemap.SetTile(pos, null);
                        waterTilemap.SetTile(pos, null);
                        debugTilemap.SetTile(pos, null);
                        
                        // Place debug tile first (shows height values)
                        if (debugTilemap && debugTiles is { Length: > 0 })
                        {
                            // Use first debug tile for values above threshold, second for below
                            var debugTile = cell.HeightLevel >= groundLevels[0] ? debugTiles[0] : debugTiles[1];
                            debugTilemap.SetTile(pos, debugTile);
                            
                            // Update debug UI if available
                            if (_debugUI)
                            {
                                _debugUI.DebugData[new Vector2Int(cx, cy)] = cell.HeightLevel;
                            }
                        }
                        
                        // Handle extreme cases
                        if (cell.HeightLevel < waterLevels[0])
                        {
                            waterTilemap.SetTile(pos, waterTiles[0]);
                            tilesPlaced++;
                            continue;
                        }
                        
                        if (cell.HeightLevel > groundLevels[^1])
                        {
                            groundTilemap.SetTile(pos, groundTiles[^1]);
                            tilesPlaced++;
                            continue;
                        }

                        // Place water tiles
                        for (var i = 0; i < waterLevels.Length; i++)
                        {
                            var nextLevel = i + 1 < waterLevels.Length ? waterLevels[i + 1] : groundLevels[0];
                            if (!(cell.HeightLevel >= waterLevels[i]) || !(cell.HeightLevel < nextLevel)) continue;
                            waterTilemap.SetTile(pos, waterTiles[Mathf.Min(i, waterTiles.Length - 1)]);
                            break;
                        }

                        // Place ground tiles
                        for (var i = 0; i < groundLevels.Length; i++)
                        {
                            var nextLevel = i + 1 < groundLevels.Length ? groundLevels[i + 1] : 1f;
                            if (!(cell.HeightLevel >= groundLevels[i]) || !(cell.HeightLevel < nextLevel)) continue;
                            groundTilemap.SetTile(pos, groundTiles[Mathf.Min(i, groundTiles.Length - 1)]);
                            break;
                        }
                        
                        tilesPlaced++;
                    }
                }
                
                yield return null;
            }
        }
        
        // Force refresh
        if (groundTilemap) groundTilemap.RefreshAllTiles();
        if (waterTilemap) waterTilemap.RefreshAllTiles();
        if (debugTilemap) debugTilemap.RefreshAllTiles();
        if (highwayTilemap) highwayTilemap.RefreshAllTiles();
        
        Debug.Log($"Placed {tilesPlaced} tiles"); 
        
        // Wait for tiles to be properly placed
        yield return new WaitForSeconds(0.5f);
        
        // Generate buildable tiles and wait for completion
        Debug.Log("Starting buildable tiles generation...");
        yield return StartCoroutine(_gridData.GenerateBuildableTilesAsync());
        
        // Wait for buildable tiles to be ready with timeout
        var waitStartTime = Time.time;
        const float maxWaitTime = 5f; // Maximum wait time in seconds
        
        while (!_gridData.AreBuildableTilesReady())
        {
            if (Time.time - waitStartTime > maxWaitTime)
            {
                Debug.LogWarning("Timeout waiting for buildable tiles generation!");
                break;
            }
            
            yield return null;
        }
        
        if (!_gridData.AreBuildableTilesReady())
        {
            Debug.LogError("Buildable tiles generation failed or timed out!");
            yield break;
        }
        
        Debug.Log($"Buildable tiles generation complete. Found {_gridData.BuildableTiles.Count} buildable tiles.");
        
        // Start settlement generation
        yield return StartCoroutine(_settlementManager.GenerateSettlementsAsync());
    }

    // Highway grid conversion methods
    public Vector3Int WorldToHighwayGrid(Vector3 worldPosition)
    {
        return highwayTilemap.WorldToCell(worldPosition);
    }
    
    public Vector3 HighwayGridToWorld(Vector3Int gridPosition)
    {
        return highwayTilemap.CellToWorld(gridPosition);
    }
    
    public bool IsValidHighwayPosition(Vector3Int position)
    {
        // Check if the position is within bounds
        if (!IsWithinBounds(position)) return false;

        // Get the corresponding ground tile position
        var groundPos = groundTilemap.WorldToCell(highwayTilemap.CellToWorld(position));
        
        // Check if there's a ground tile (not water) at this position
        var groundTile = groundTilemap.GetTile(groundPos);
        return groundTile && !IsWaterTile(groundTile);
    }

    private bool IsWithinBounds(Vector3Int position)
    {
        return position.x >= 0 && position.x < textureSize &&
               position.y >= 0 && position.y < textureSize;
    }

    private static bool IsWaterTile(TileBase tile)
    {
        return !tile || tile is RuleTile { name: "Water" };
    }
}

