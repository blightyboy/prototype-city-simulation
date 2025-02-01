using UnityEngine;
using UnityEngine.Tilemaps;
using Unity.Mathematics;

public class GridScript : MonoBehaviour
{
    public float[] waterLevels;
    public float[] groundLevels;

    public int textureSize;
    public float noiseScale;
    public float islandSize;
    [Range(1, 20)] public int noiseOctaves;
    [Range(0, 99999999)] public int seed;

    private CellScript[,] _grid;

    public Tilemap[] tilemap;

    public RuleTile[] waterTiles;
    public RuleTile[] groundTiles;

    private SettlementBuilder _builder;

    private void Awake()
    {
        seed = UnityEngine.Random.Range(0, 100000000);
    }

    private void Start()
    {
        _builder = SettlementBuilder.Instance;
        var org = new Vector2(Mathf.Sqrt(seed), Mathf.Sqrt(seed));

        // Generation of Perlin Noise for random terrain
        var noiseMap = new float[textureSize, textureSize];
        for (var y = 0; y < textureSize; y++)
        {
            for (var x = 0; x < textureSize; x++)
            {
                var noiseValue = NoiseFunction(x, y, org);
                noiseMap[x, y] = noiseValue;
            }
        }

        // Logic to determine what kind of land will be used (water/grass) 
        _grid = new CellScript[textureSize, textureSize];
        for(var y = 0; y < textureSize; y++)
        {
            for(var x = 0; x < textureSize; x++)
            {
                var noiseValue = noiseMap[x, y];
                var cell = new CellScript(noiseValue);
                _grid[x, y] = cell;
            }
        }

        DrawTileset(_grid);
        AddTilesToBuild();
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

    private void DrawTileset(CellScript[,] grid)
    {
        for (var y = 0; y < textureSize; y++)
        {
            for (var x = 0; x < textureSize; x++)
            {
                var cell = grid[x, y];

                // Ensure positions are snapped to integer grid coordinates
                Vector3Int snappedPos = new Vector3Int(Mathf.FloorToInt(x), Mathf.FloorToInt(y), 0);

                switch (cell.heightLevel)
                {
                    case < 0:
                        tilemap[1].SetTile(snappedPos, waterTiles[0]);
                        break;
                    case > 1:
                        tilemap[0].SetTile(snappedPos, groundTiles[groundLevels.Length - 1]);
                        break;
                }

                var waterIndex = 0;
                foreach (var tile in waterLevels)
                {
                    if (cell.heightLevel >= waterLevels[waterIndex] && cell.heightLevel <= NextLevel(waterLevels, waterIndex, true))
                    {
                        // logic for multiple water levels
                        tilemap[1].SetTile(snappedPos, waterTiles[waterIndex]);
                    }

                    waterIndex++;
                }

                var groundIndex = 0;
                foreach (var tile in groundLevels)  // Fixed typo in previous code ("waterLevels" was used instead of "groundLevels")
                {
                    if (cell.heightLevel >= groundLevels[groundIndex] && cell.heightLevel <= NextLevel(groundLevels, groundIndex, true))
                    {
                        // logic for multiple ground levels
                        tilemap[0].SetTile(snappedPos, groundTiles[groundIndex]);
                    }

                    groundIndex++;
                }
            }
        }
    }


    private void AddTilesToBuild()
    {
        _builder.GenerateBuildableDictionary();
        _builder.GenerateSettlements();
    }

    private float NextLevel(float[] array, int key, bool isWater = false)
    {
        var lastKey = array.Length;

        if (key + 1 != lastKey) return array[key + 1];
        if (isWater)
        {
            return groundLevels[0];  // Fixed: should return groundLevels if it's a water tile
        }

        return 1;
    }
}
