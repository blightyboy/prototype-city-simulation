using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class SpawnBuilding : MonoBehaviour
{
    public int capitalSize;

    public GameObject building;

    public List<Vector3Int> buildableTiles;

    [SerializeField]
    private List<Vector3Int> settlementBuildableTilesInRadius;

    [SerializeField]
    private RandomiseBuilding buildingData;

    public Tilemap map;

    Dictionary<int, int> buildingsPerSize;

    public Vector3Int settlementTilePosition;

    [SerializeField]
    private int buildingsToSpawn;

    private void Awake()
    {
        int minBorderX, minBorderY, maxBorderX, maxBorderY;

        switch (capitalSize)
        {
            case 2:
                {
                    minBorderX = settlementTilePosition.x - capitalSize * 2 - 1;
                    maxBorderX = settlementTilePosition.x + capitalSize * 2;

                    minBorderY = settlementTilePosition.y - capitalSize * 2 - 1;
                    maxBorderY = settlementTilePosition.y + capitalSize * 2;
                }
                break;
            case 3:
                {
                    minBorderX = settlementTilePosition.x - capitalSize * 2 - 1;
                    maxBorderX = settlementTilePosition.x + capitalSize * 2;

                    minBorderY = settlementTilePosition.y - capitalSize * 2 - 1;
                    maxBorderY = settlementTilePosition.y + capitalSize * 2;
                }
                break;

            default: {
                    minBorderX = settlementTilePosition.x - capitalSize * 2;
                    maxBorderX = settlementTilePosition.x + capitalSize * 2;

                    minBorderY = settlementTilePosition.y - capitalSize * 2;
                    maxBorderY = settlementTilePosition.y + capitalSize * 2;
                } break;
        }


        for (int x = minBorderX; x <= maxBorderX; x++)
        {
            for (int y = minBorderY; y <= maxBorderY; y++)
            {
                Vector3Int positionToCheck = new Vector3Int(x, y, 0);

                if (x == settlementTilePosition.x && y == settlementTilePosition.y) continue;

                if (buildableTiles.Contains(positionToCheck))
                {
                    settlementBuildableTilesInRadius.Add(positionToCheck);

                    map.SetTileFlags(positionToCheck, TileFlags.None);
                    map.SetColor(positionToCheck, Color.red);
                }
            }
        }
    }


    private void Start()
    {
        // building data
        buildingData = building.GetComponent<RandomiseBuilding>();

        // change radius of trigger depending on capital size
        this.GetComponent<CircleCollider2D>().radius = capitalSize * 0.56f;

        // building the dictionary
        buildingsPerSize = new Dictionary<int, int>();

        for (int i = 1; i <= capitalSize; i++)
        {
            buildingsPerSize.Add(i, i * 5);
        }

        SpawnBuildings();
    }

    private void SpawnBuildings()
    {
        buildingsToSpawn = buildingsPerSize[capitalSize];
        for (int i = 0; i <= buildingsToSpawn; i++)
        { 
            //check if the selected tile can match the building type
            if (settlementBuildableTilesInRadius.Count != 0)
            {
                Vector3Int tilePosition = settlementBuildableTilesInRadius[Random.Range(0, settlementBuildableTilesInRadius.Count)];

                buildingData.choices = GetNeighborCount(tilePosition);

                int chosenType = Random.Range(1, buildingData.choices);

                buildingData.chosenType = chosenType;
                RemoveBuiltTile(tilePosition, chosenType);

                GameObject lastCreated = Instantiate(building, map.CellToWorld(tilePosition), Quaternion.identity);

                map.SetTileFlags(tilePosition, TileFlags.None);
                map.SetColor(tilePosition, Color.green);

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

    private void RemoveBuiltTile(Vector3Int tilePosition, int chosenType)
    {
        settlementBuildableTilesInRadius.Remove(tilePosition);
        buildableTiles.Remove(tilePosition);

        map.SetTileFlags(tilePosition, TileFlags.None);
        map.SetColor(tilePosition, Color.black);

        if (chosenType == 2)
        {
            for (int x = -1; x <= 0; x++)
            {
                for (int y = -1; y <= 0; y++)
                {
                    if (x == 0 && y == 0) continue;

                    settlementBuildableTilesInRadius.Remove(tilePosition + new Vector3Int(x, y, 0));
                    buildableTiles.Remove(tilePosition + new Vector3Int(x, y, 0));

                    map.SetTileFlags(tilePosition + new Vector3Int(x, y, 0), TileFlags.None);
                    map.SetColor(tilePosition + new Vector3Int(x, y, 0), Color.black);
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

                    settlementBuildableTilesInRadius.Remove(tilePosition + new Vector3Int(x, y, 0));
                    buildableTiles.Remove(tilePosition + new Vector3Int(x, y, 0));

                    map.SetTileFlags(tilePosition + new Vector3Int(x, y, 0), TileFlags.None);
                    map.SetColor(tilePosition + new Vector3Int(x, y, 0), Color.black);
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
