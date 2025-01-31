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

    private Dictionary<int, int> _buildingsPerSize;

    public Vector3Int settlementTilePosition;

    [SerializeField]
    private int buildingsToSpawn;

    private void Awake()
    {
        int minBorderX, minBorderY, maxBorderX, maxBorderY;

        switch (capitalSize)
        {
            case 2:
            case 3:
            {
                minBorderX = settlementTilePosition.x - capitalSize * 2 - 1;
                maxBorderX = settlementTilePosition.x + capitalSize * 2;

                minBorderY = settlementTilePosition.y - capitalSize * 2 - 1;
                maxBorderY = settlementTilePosition.y + capitalSize * 2;
            }
                break;

            default:
            {
                minBorderX = settlementTilePosition.x - capitalSize * 2;
                maxBorderX = settlementTilePosition.x + capitalSize * 2;

                minBorderY = settlementTilePosition.y - capitalSize * 2;
                maxBorderY = settlementTilePosition.y + capitalSize * 2;
            }
                break;
        }


        for (var x = minBorderX; x <= maxBorderX; x++)
        {
            for (var y = minBorderY; y <= maxBorderY; y++)
            {
                var positionToCheck = new Vector3Int(x, y, 0);

                if (x == settlementTilePosition.x && y == settlementTilePosition.y) continue;

                if (!buildableTiles.Contains(positionToCheck)) continue;
                settlementBuildableTilesInRadius.Add(positionToCheck);

                map.SetTileFlags(positionToCheck, TileFlags.None);
                map.SetColor(positionToCheck, Color.red);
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
        _buildingsPerSize = new Dictionary<int, int>();

        for (var i = 1; i <= capitalSize; i++)
        {
            _buildingsPerSize.Add(i, i * 5);
        }

        SpawnBuildings();
    }

    private void SpawnBuildings()
    {
        buildingsToSpawn = _buildingsPerSize[capitalSize];
        for (var i = 0; i <= buildingsToSpawn; i++)
        {
            //check if the selected tile can match the building type
            if (settlementBuildableTilesInRadius.Count == 0) continue;
            var tilePosition = settlementBuildableTilesInRadius[Random.Range(0, settlementBuildableTilesInRadius.Count)];

            buildingData.choices = Utils.GetNeighborCount(tilePosition, buildableTiles);

            var chosenType = Random.Range(1, buildingData.choices);

            buildingData.chosenType = chosenType;
            RemoveBuiltTile(tilePosition, chosenType);

            var lastCreated = Instantiate(building, map.CellToWorld(tilePosition), Quaternion.identity);

            map.SetTileFlags(tilePosition, TileFlags.None);
            map.SetColor(tilePosition, Color.green);

            lastCreated.transform.parent = gameObject.transform;

            switch (chosenType)
            {
                case 1:
                case 3:
                    lastCreated.transform.position += new Vector3(0.08f, 0.08f, 0f);
                    break;
            }
        }
    }

    private void RemoveBuiltTile(Vector3Int tilePosition, int chosenType)
    {
        settlementBuildableTilesInRadius.Remove(tilePosition);
        buildableTiles.Remove(tilePosition);

        map.SetTileFlags(tilePosition, TileFlags.None);
        map.SetColor(tilePosition, Color.black);

        switch (chosenType)
        {
            case 2:
            {
                for (var x = -1; x <= 0; x++)
                {
                    for (var y = -1; y <= 0; y++)
                    {
                        if (x == 0 && y == 0) continue;

                        settlementBuildableTilesInRadius.Remove(tilePosition + new Vector3Int(x, y, 0));
                        buildableTiles.Remove(tilePosition + new Vector3Int(x, y, 0));

                        map.SetTileFlags(tilePosition + new Vector3Int(x, y, 0), TileFlags.None);
                        map.SetColor(tilePosition + new Vector3Int(x, y, 0), Color.black);
                    }
                }

                break;
            }
            case 3:
            {
                for (var x = -1; x <= 1; x++)
                {
                    for (var y = -1; y <= 1; y++)
                    {
                        if (x == 0 && y == 0) continue;

                        settlementBuildableTilesInRadius.Remove(tilePosition + new Vector3Int(x, y, 0));
                        buildableTiles.Remove(tilePosition + new Vector3Int(x, y, 0));

                        map.SetTileFlags(tilePosition + new Vector3Int(x, y, 0), TileFlags.None);
                        map.SetColor(tilePosition + new Vector3Int(x, y, 0), Color.black);
                    }
                }

                break;
            }
        }
    }
}
