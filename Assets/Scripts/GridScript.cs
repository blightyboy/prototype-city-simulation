using UnityEngine;
using UnityEngine.Tilemaps;
using Unity.Mathematics;
using System;
using System.Linq;
using Random = UnityEngine.Random;

public class GridScript : MonoBehaviour
{
    public float[] waterLevels;
    public float[] groundLevels;

    public int TextureSize;
    public float NoiseScale, IslandSize;
    [Range(1, 20)] public int NoiseOctaves;
    [Range(0, 99999999)] public int Seed;

    CellScript[,] grid;

    public Tilemap[] tilemap;

    public RuleTile[] waterTiles;
    public RuleTile[] groundTiles;

    public GameObject SettlementBuilder;
    private SettlementBuilder Builder;

    private void Start() 
    {
        Builder = SettlementBuilder.GetComponent<SettlementBuilder>();
        Vector2 Org = new Vector2(Mathf.Sqrt(Seed), Mathf.Sqrt(Seed));

        // Generation of Perlin Noise for random terrain
        float[,] noiseMap = new float[TextureSize, TextureSize];
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float noiseValue = Noisefunction(x, y, Org);
                noiseMap[x, y] = noiseValue;
            }
        }

        // Logic to determine what kind of land will be used (water/grass) 
        grid = new CellScript[TextureSize, TextureSize];
        for(int y = 0; y < TextureSize; y++)
        {
            for(int x = 0; x < TextureSize; x++)
            {
                float noiseValue = noiseMap[x, y];
                CellScript cell = new CellScript(noiseValue);
                grid[x, y] = cell;
            }
        }

        DrawTileset(grid);
        AddTilesToBuild();
    }

    private float Noisefunction(float x, float y, Vector2 Origin)
    {
        float a = 0, noisesize = NoiseScale, opacity = 1;

        for (int octaves = 0; octaves < NoiseOctaves; octaves++)
        {
            float xVal = (x / (noisesize * TextureSize)) + Origin.x;
            float yVal = (y / (noisesize * TextureSize)) - Origin.y;
            float z = noise.snoise(new float2(xVal, yVal));
            a += Mathf.InverseLerp(0, 1, z) / opacity;

            noisesize /= 2f;
            opacity *= 2f;
        }

        return a -= FallOffMap(x, y, TextureSize, IslandSize);
    }

    private float FallOffMap(float x, float y, int size, float islandSize)
    {
        float gradient = 1;

        gradient /= (x * y) / (size * size) * (1 - (x / size)) * (1 - (y / size));
        gradient -= 16;
        gradient /= islandSize;


        return gradient;
    }

    private void DrawTileset(CellScript[,] grid)
    {
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                CellScript cell = grid[x, y];

                if(cell.heightLevel < 0)
                {
                    tilemap[0].SetTile(new Vector3Int(x, y, 0), waterTiles[0]);
                }

                if (cell.heightLevel > 1)
                {
                    tilemap[0].SetTile(new Vector3Int(x, y, 0), groundTiles[groundLevels.Length-1]);
                }

                var waterIndex = 0;
                foreach (var tile in waterLevels)
                {
                    if (cell.heightLevel >=  waterLevels[waterIndex] && cell.heightLevel <= NextLevel(waterLevels, waterIndex, true))
                    {
                        // logic for multiple water levels
                        tilemap[0].SetTile(new Vector3Int(x, y, 0), waterTiles[waterIndex]);
                    }

                    waterIndex++;
                }
                
                var groundIndex = 0;
                foreach (var tile in waterLevels)
                {
                    if (cell.heightLevel >=  groundLevels[groundIndex] && cell.heightLevel <= NextLevel(groundLevels, groundIndex, true))
                    {
                        // logic for multiple ground levels
                        tilemap[0].SetTile(new Vector3Int(x, y, 0), groundTiles[groundIndex]);
                    } 

                    groundIndex++;
                }
            }
        }
    }

    private void AddTilesToBuild()
    {
        Builder.GenerateBuildableDictionary();
        Builder.GenerateSettlements();
    }

    private float NextLevel(float[] array, int key, bool isWater = false)
    {
        int lastKey = array.Length;

        if (key + 1 == lastKey)
        {
            if(isWater)
            {
                return groundLevels[0];
            } else
            {
                return 1;
            }
        }

        return array[key + 1];
    }
}
