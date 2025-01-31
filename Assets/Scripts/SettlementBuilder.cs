using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using Random = UnityEngine.Random;

public class SettlementBuilder : MonoBehaviour
{
    [SerializeField]
    public Tilemap map;

    [SerializeField]
    private List<TileData> tileDatas;

    private Dictionary<TileBase, TileData> _dataFromTiles;

    [SerializeField]
    private BoundsInt bounds;

    private TileBase[] _allTiles;

    public List<Vector3Int> buildableTiles;

    public GameObject settlement;
     
    public int settlementsToBeGenerated = 12;

    private SpawnBuilding _spawnBuilding;

    private RandomiseBuilding _randomiseBuilding;

    public static SettlementBuilder Instance { get; private set; }
    
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject); // Prevent duplicate instances
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject); // Keep across scenes
        
        _dataFromTiles = new Dictionary<TileBase, TileData>();

        foreach (var tileData in tileDatas)
        {
            foreach (var tile in tileData.tiles)
            {
                _dataFromTiles.Add(tile, tileData);
            }
        }
    }

    public void Start()
    {
        _spawnBuilding = settlement.GetComponent<SpawnBuilding>();
        _randomiseBuilding = settlement.GetComponent<RandomiseBuilding>();
    }

    public void GenerateBuildableDictionary()
    {
        map.CompressBounds();
        bounds = map.cellBounds;
        _allTiles = map.GetTilesBlock(bounds);

        for (var x = 0; x < bounds.size.x; x++)
        {
            for (var y = 0; y < bounds.size.y; y++)
            {
                var tile = _allTiles[x + y * bounds.size.x];

                if (!tile) continue;
                var tilePosition = new Vector3Int(x + bounds.xMin, y + bounds.yMin, bounds.z);

                var chosenTile = map.GetTile(tilePosition);

                if (!chosenTile) continue;
                var tileType = _dataFromTiles[chosenTile].isBuildable;

                if (tileType)
                {
                    buildableTiles.Add(tilePosition);
                }
            }
        }
    }

    public void GenerateSettlements()
    {
        for(var i = 0; i < settlementsToBeGenerated; i++)
        {
            //check if the selected tile can match the building type
            if (buildableTiles.Count != 0)
            {
                var tilePosition = buildableTiles[Random.Range(0, buildableTiles.Count)];

                // checks neighbors and determines what shapes it can take
                var buildingTypeChoices = Utils.GetNeighborCount(tilePosition, buildableTiles);

                // assigned number of shapes to the randomizer
                _randomiseBuilding.choices = buildingTypeChoices;

                // chooses a shape
                var chosenType = Random.Range(1, buildingTypeChoices);

                // sets capital size based on chosen shape
                _spawnBuilding.capitalSize = chosenType;
                _randomiseBuilding.chosenType = chosenType;
                buildableTiles = Utils.RemoveBuiltTiles(tilePosition, chosenType, buildableTiles, map);

                _spawnBuilding.map = map;
                _spawnBuilding.buildableTiles = buildableTiles;
                _spawnBuilding.settlementTilePosition = tilePosition;

                var lastCreated = Instantiate(settlement, map.CellToWorld(tilePosition), Quaternion.identity);
                lastCreated.transform.parent = gameObject.transform;
                lastCreated.name = "Settlement " + i + " of size " + settlement.GetComponent<SpawnBuilding>().capitalSize;  

                switch (chosenType)
                {
                    case 1: 
                    case 3: 
                        lastCreated.transform.position += new Vector3(0.16f, 0.16f, 0f);
                        break;
                }
            }
        }
    }
}