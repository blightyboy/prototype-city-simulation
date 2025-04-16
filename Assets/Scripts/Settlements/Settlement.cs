using UnityEngine;
using System.Collections.Generic;
using Buildings;

namespace Settlements
{
    public class Settlement
    {
        private List<Vector3Int> _buildableTiles;
        private SpawnBuilding _buildingSpawner;
        private GridData _gridData;
        private BuildingManager _buildingManager;

        public Vector3Int Position { get; private set; }

        private int Size { get; set; }

        public void Initialize(Vector3Int position, int size, List<Vector3Int> buildableTiles, GridData gridData, BuildingManager buildingManager)
        {
            Position = position;
            Size = size;
            _buildableTiles = new List<Vector3Int>(buildableTiles);
            _gridData = gridData;
            _buildingManager = buildingManager;
        }

        public void SetBuildingSpawner(SpawnBuilding spawner)
        {
            _buildingSpawner = spawner;
            _buildingSpawner.Initialize(Position, _buildableTiles, Size, _gridData, _buildingManager);
        }

        public List<Vector3Int> GetBuildableTiles()
        {
            return new List<Vector3Int>(_buildableTiles);
        }

        public bool HasBuildableTile(Vector3Int position)
        {
            return _buildableTiles.Contains(position);
        }

        public void RemoveBuildableTile(Vector3Int position)
        {
            _buildableTiles.Remove(position);
        }
    }
}