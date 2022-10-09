using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using System.Linq;

public class SettlementBuilder : MonoBehaviour
{
    [SerializeField]
    public Tilemap map;

    [SerializeField]
    private List<TileData> tileDatas;

    [SerializeField]
    private Dictionary<TileBase, TileData> dataFromTiles;

    [SerializeField]
    private BoundsInt bounds;

    private TileBase[] allTiles;

    public List<Vector3Int> buildableTiles;

    public GameObject Settlement;
     
    public int SetlementsToBeGenerated = 12; 

    private void Awake()
    {
        dataFromTiles = new Dictionary<TileBase, TileData>();

        foreach (var tileData in tileDatas)
        {
            foreach (var tile in tileData.tiles)
            {
                dataFromTiles.Add(tile, tileData);
            }
        }
    }

    public void GenerateBuildableDictionary()
    {
        map.CompressBounds();
        bounds = map.cellBounds;
        allTiles = map.GetTilesBlock(bounds);

        for (int x = 0; x < bounds.size.x; x++)
        {
            for (int y = 0; y < bounds.size.y; y++)
            {
                TileBase tile = allTiles[x + y * bounds.size.x];

                if (tile != null)
                {
                    Vector3Int tilePosition = new Vector3Int(x + bounds.xMin, y + bounds.yMin, bounds.z);

                    TileBase chosenTile = map.GetTile(tilePosition);

                    if (chosenTile != null)
                    {
                        var tileType = dataFromTiles[chosenTile].isBuildable;

                        if (tileType)
                        {
                            buildableTiles.Add(tilePosition);
                        }
                    }
                }
            }
        }
    }

    public void GenerateSettlements()
    {
        for(int i = 0; i < SetlementsToBeGenerated; i++)
        { 
            GameObject lastCreated;
            //check if the selected tile can match the building type
            if (buildableTiles.Count != 0)
            {
                Vector3Int tilePosition = buildableTiles[Random.Range(0, buildableTiles.Count)];

                // checks neighbors and determines what shapes it can take
                int buildingTypeChoises = GetNeighborCount(tilePosition);

                // assignes number of shapes to the randomizer
                Settlement.GetComponent<RandomiseBuilding>().choices = buildingTypeChoises;

                // chooses a shape
                int chosenType = Random.Range(1, buildingTypeChoises);

                // sets capital size based on chosen shape
                Settlement.GetComponent<SpawnBuilding>().capitalSize = chosenType;
                Settlement.GetComponent<RandomiseBuilding>().chosenType = chosenType;
                RemoveBuiltTiles(tilePosition, chosenType, Settlement);

                Settlement.GetComponent<SpawnBuilding>().map = map;
                Settlement.GetComponent<SpawnBuilding>().buildableTiles = buildableTiles;
                Settlement.GetComponent<SpawnBuilding>().settlementTilePosition = tilePosition;

                lastCreated = Instantiate(Settlement, map.CellToWorld(tilePosition), Quaternion.identity);
                lastCreated.transform.parent = gameObject.transform;

                if (chosenType == 1)
                {
                    lastCreated.transform.position += new Vector3(0.08f, 0.08f, 0f);
                }

                if (chosenType == 3)
                {
                    lastCreated.transform.position += new Vector3(0.08f, 0.08f, 0f);
                }
            }
        }
    }

    private void RemoveBuiltTiles(Vector3Int tilePosition, int chosenType, GameObject Settlement)
    {
        buildableTiles.Remove(tilePosition);
        map.SetTileFlags(tilePosition, TileFlags.None);
        map.SetColor(tilePosition, Color.blue);

        if (chosenType == 2)
        {
            for (int x = -1; x <= 0; x++)
            {
                for (int y = -1; y <= 0; y++)
                {
                    if (x == 0 && y == 0) continue;

                    buildableTiles.Remove(tilePosition + new Vector3Int(x, y, 0));
                }
            }
        }
        else if (chosenType == 3)
        {
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    if (x == 0 && y == 0) continue;

                    buildableTiles.Remove(tilePosition + new Vector3Int(x, y, 0));
                }
            }
        }
    }

    private int GetNeighborCount(Vector3Int location)
    {
        int count = 0;

        for (int xd = -1; xd <= 1; xd++)
        {
            for (int yd = -1; yd <= 1; yd++)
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
            bool TopRight = false, Top = false, Right = false;
            int xd, yd;
            // we need to check top, top-right and right

            xd = -1;
            yd = -1;

            if (buildableTiles.Contains(location + new Vector3Int(xd, yd, 0)))
            {
                TopRight = true;
            }

            xd = 0;
            yd = -1;

            if (buildableTiles.Contains(location + new Vector3Int(xd, yd, 0)))
            {
                Top = true;
            }

            xd = -1;
            yd = 0;

            if (buildableTiles.Contains(location + new Vector3Int(xd, yd, 0)))
            {
                Right = true;
            }

            if (Top && Right && TopRight)
            {
                return 2;
            }
        }

        return 1;
    }
}