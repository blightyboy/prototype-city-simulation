using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu]
public class TileData : ScriptableObject
{
    public TileBase[] tiles;

    public bool isWater;
    public bool isWalkable;
    public bool isBuildable;
     
    public enum Types
    {
        Water,
        Grass,
        Sand
    }

    public Types Type;

    public int neighbours = 0;
}