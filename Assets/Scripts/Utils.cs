using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

internal abstract class Utils
{
    public static int GetNeighborCount(Vector3Int location, List<Vector3Int> buildableTiles)
    {
        var count = 0;

        for (var xd = -1; xd <= 1; xd++)
        {
            for (var yd = -1; yd <= 1; yd++)
            {
                //don't count this tile
                if (yd == 0 && xd == 0) continue;

                //check if tile is in the array
                if (buildableTiles.Contains(location + new Vector3Int(xd, yd, 0)))
                {
                    count++;
                }
            }
        }

        if (count == 8)
        {
            return 3;
        }
        else
        {
            bool topRight = false, top = false, right = false;
            // we need to check top, top-right and right

            var xd = -1;
            var yd = -1;

            if (buildableTiles.Contains(location + new Vector3Int(xd, yd, 0)))
            {
                topRight = true;
            }

            xd = 0;
            yd = -1;

            if (buildableTiles.Contains(location + new Vector3Int(xd, yd, 0)))
            {
                top = true;
            }

            xd = -1;
            yd = 0;

            if (buildableTiles.Contains(location + new Vector3Int(xd, yd, 0)))
            {
                right = true;
            }

            if (top && right && topRight) 
            {
                return 2;
            }
        }

        return 1;
    }
    
    public static List<Vector3Int> RemoveBuiltTiles(Vector3Int tilePosition, int buildingSize, List<Vector3Int> buildableTiles, Tilemap map, bool isCapital = false)
    {
        buildableTiles.Remove(tilePosition);
        map.SetTileFlags(tilePosition, TileFlags.None);
        map.SetColor(tilePosition, Color.blue);

        switch (buildingSize)
        {
            case 2:
            {
                for (var x = -1; x <= 0; x++)
                {
                    for (var y = -1; y <= 0; y++)
                    {
                        if (x == 0 && y == 0) continue;

                        buildableTiles.Remove(tilePosition + new Vector3Int(x, y, 0));
                        map.SetColor(tilePosition + new Vector3Int(x, y, 0), !isCapital ? Color.green : Color.blue);
                    }
                }

                break;
            }
            case 3:
            {
                for (int x = -1; x <= 1; x++)
                {
                    for (int y = -1; y <= 1; y++)
                    {
                        if (x == 0 && y == 0) continue; 

                        buildableTiles.Remove(tilePosition + new Vector3Int(x, y, 0));
                        map.SetColor(tilePosition + new Vector3Int(x, y, 0), !isCapital ? Color.green : Color.blue);
                    }
                }

                break;
            }
        }

        return buildableTiles;
    }
}