using System.Collections.Generic;
using UnityEngine;

namespace Buildings
{
    public class BuildingManager : MonoBehaviour
    {
        private GridData _gridData;
        private readonly List<GameObject> _buildings = new();

        public void Initialize(GridData gridData)
        {
            _gridData = gridData;
        }

        public void RegisterBuilding(GameObject building)
        {
            if (!building || _buildings.Contains(building)) return;
            _buildings.Add(building);
            Debug.Log($"Registered building: {building.name}");
        }

        public void UnregisterBuilding(GameObject building)
        {
            if (building == null || !_buildings.Contains(building)) return;
            _buildings.Remove(building);
            Debug.Log($"Unregistered building: {building.name}");
        }

        public List<GameObject> GetAllBuildings()
        {
            return new List<GameObject>(_buildings);
        }

        public int GetBuildingCount()
        {
            return _buildings.Count;
        }

        public void SetTileColor(Vector3Int position, Color color)
        {
            if (_gridData) _gridData.SetTileColor(position, color);
        }
    }
} 