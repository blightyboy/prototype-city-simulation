using System.Collections.Generic;
using TMPro;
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
        capitalSize = Random.Range(1, 4);
        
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
        GetComponent<CircleCollider2D>().radius = capitalSize * 0.8f;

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

            buildingData.choices = Utils.GetNeighborCount(tilePosition, settlementBuildableTilesInRadius);

            var chosenType = Random.Range(1, buildingData.choices); 
 
            buildingData.chosenType = chosenType;
            settlementBuildableTilesInRadius = Utils.RemoveBuiltTiles(tilePosition, chosenType, settlementBuildableTilesInRadius, map);

            var lastCreated = Instantiate(building, map.CellToWorld(tilePosition), Quaternion.identity);

            map.SetTileFlags(tilePosition, TileFlags.None);
            map.SetColor(tilePosition, Color.green);

            lastCreated.transform.parent = gameObject.transform;
            lastCreated.name = "Building " + i + " of size " + chosenType + " of " + buildingsToSpawn;
            
            lastCreated.transform.GetComponentInChildren<TextMeshProUGUI>().text = lastCreated.name; 

            switch (chosenType)
            {
                case 1:
                case 3:  
                    lastCreated.transform.position += new Vector3(0.5f, 0.5f, 0f);
                    break;
            }
        }
    }
}
