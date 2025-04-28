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
            yield return false;
        }

        foreach (var tileData in TileDataList!)
        {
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
            yield return false; 
        }

        yield return true;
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
                isBuildableTilesGenerated = true; // Set to true even on error to prevent infinite waiting
                yield break;
            }
        }

        BoundsInt tileBounds;
        TileBase[] allTiles;

        try
        {
            _map.CompressBounds();
            tileBounds = _map.cellBounds;
            allTiles = _map.GetTilesBlock(tileBounds);

            if (allTiles == null || allTiles.Length == 0)
            {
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
                    }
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
            yield return null;
        }

        // Process final results
        if (tempBuildableTiles.Count > 0)
        {
            BuildableTiles = new List<Vector3Int>(tempBuildableTiles);
        }

        isBuildableTilesGenerated = true;
    }

    public bool AreBuildableTilesReady()
    {
        return isBuildableTilesGenerated && BuildableTiles is { Count: > 0 };
    }

    public Vector3 CellToWorld(Vector3Int position)
    {
        return _map ? _map.CellToWorld(position) : Vector3.zero;
    }
    
    public Vector3Int WorldToCell(Vector3 position)
    {
        return _map ? _map.WorldToCell(position) : Vector3Int.zero; 
    }
} 