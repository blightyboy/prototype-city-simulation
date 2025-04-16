using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Tilemaps;
using System.Collections;

public class GridData : MonoBehaviour
{
    private Tilemap _map;
    private List<TileData> TileDataList { get; set; }
    private TileBase[] _allTiles;
    private Dictionary<TileBase, TileData> DataFromTiles { get; set; } = new();
    public List<Vector3Int> BuildableTiles { get; private set; } = new();
    
    [HideInInspector] public bool isBuildableTilesGenerated;
    
    public IEnumerator Initialize(List<TileData> tileDatas, Tilemap map)
    {
        _map = map; 
        TileDataList = tileDatas;

        if (TileDataList == null || TileDataList.Count == 0)
        {
            Debug.LogError("No TileData provided for initialization!");
            yield return false;
        }

        foreach (var tileData in TileDataList!)
        {
            if (!tileData)
            {
                Debug.LogError("Null TileData found in initialization list!");
                continue;
            }

            if (tileData.tiles == null)
            {
                Debug.LogError($"Tiles array is null in TileData {tileData.name}!");
                continue;
            }

            foreach (var tile in tileData.tiles)
            {
                if (tile)
                {
                    DataFromTiles.TryAdd(tile, tileData);
                }
            }
        }

        if (DataFromTiles.Count == 0)
        {
            Debug.LogError("No valid tile mappings created during initialization!");
            yield return false; 
        }

        yield return true;
        Debug.Log($"GridData initialized with {DataFromTiles.Count} tile mappings");
    }

    public IEnumerator GenerateBuildableTilesAsync()
    {
        isBuildableTilesGenerated = false;
        BuildableTiles.Clear();

        // Wait a few frames to ensure tilemap is ready
        for (var i = 0; i < 3; i++) 
        {
            yield return new WaitForEndOfFrame();
        }
        
        var tempBuildableTiles = new List<Vector3Int>();
        
        // Ensure the tilemap is still valid
        if (!_map)
        {
            Debug.LogError("Tilemap reference was lost during generation!");
            isBuildableTilesGenerated = true; // Set to true even on error to prevent infinite waiting
            yield break;
        }
        
        yield return new WaitForEndOfFrame();

        // Check if tilemap has any tiles
        if (_map.GetUsedTilesCount() == 0)
        {
            // Wait up to 2 seconds for tiles to be populated
            const float timeout = 2f;
            var elapsed = 0f;
            while (_map.GetUsedTilesCount() == 0 && elapsed < timeout)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            
            if (_map.GetUsedTilesCount() == 0)
            {
                Debug.LogError("Timeout waiting for tiles to be populated!");
                isBuildableTilesGenerated = true; // Set to true even on error to prevent infinite waiting
                yield break;
            }
        }

        Debug.Log($"Found {_map.GetUsedTilesCount()} tiles in tilemap");

        BoundsInt tileBounds;
        TileBase[] allTiles;

        try
        {
            _map.CompressBounds();
            tileBounds = _map.cellBounds;
            allTiles = _map.GetTilesBlock(tileBounds);

            if (allTiles == null || allTiles.Length == 0)
            {
                Debug.LogError("No tiles found in tilemap! Make sure the tilemap is properly populated.");
                isBuildableTilesGenerated = true; // Set to true even on error to prevent infinite waiting
                yield break;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Error during tilemap initialization: {e}");
            isBuildableTilesGenerated = true; // Set to true even on error to prevent infinite waiting
            yield break;
        }

        Debug.Log($"Grid bounds: {tileBounds.size}, Total tiles: {allTiles.Length}");
        
        var processedTiles = 0;
        var totalTiles = tileBounds.size.x * tileBounds.size.y;
        var buildableTilesFound = 0;

        // Process tiles in columns
        for (var x = 0; x < tileBounds.size.x; x++)
        {
            var columnTiles = new List<Vector3Int>();
            
            try
            {
                for (var y = 0; y < tileBounds.size.y; y++)
                {
                    var tileIndex = x + y * tileBounds.size.x;
                    if (tileIndex >= allTiles.Length) continue;

                    var tile = allTiles[tileIndex];
                    if (!tile) continue;

                    var tilePosition = new Vector3Int(x + tileBounds.xMin, y + tileBounds.yMin, tileBounds.z);
                    var chosenTile = _map.GetTile(tilePosition);
                    if (!chosenTile) continue;

                    if (DataFromTiles.TryGetValue(chosenTile, out var tileData) && tileData.isBuildable)
                    {
                        columnTiles.Add(tilePosition);
                        buildableTilesFound++;
                    }

                    processedTiles++;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Error processing tiles at x={x}: {e}");
                continue;
            }

            // Add column results to main list
            tempBuildableTiles.AddRange(columnTiles);

            // Yield after processing each column
            if (x % 10 != 0) continue;
            Debug.Log($"Processed {processedTiles}/{totalTiles} tiles. Found {buildableTilesFound} buildable tiles so far.");
            yield return null;
        }

        // Process final results
        if (tempBuildableTiles.Count > 0)
        {
            BuildableTiles = new List<Vector3Int>(tempBuildableTiles);
            Debug.Log($"Successfully generated {BuildableTiles.Count} buildable tiles.");
        }
        else
        {
            Debug.LogError("No buildable tiles found! Check that some tiles are marked as buildable in their TileData.");
        }

        isBuildableTilesGenerated = true;
        Debug.Log("Buildable tiles generation complete");
    }

    public bool AreBuildableTilesReady()
    {
        return isBuildableTilesGenerated && BuildableTiles is { Count: > 0 };
    }

    public void SetTileColor(Vector3Int position, Color color)
    {
        if (!_map) return;
        _map.SetTileFlags(position, TileFlags.None);
        _map.SetColor(position, color);
    }

    public Vector3 CellToWorld(Vector3Int position)
    {
        return _map ? _map.CellToWorld(position) : Vector3.zero;
    }
} 