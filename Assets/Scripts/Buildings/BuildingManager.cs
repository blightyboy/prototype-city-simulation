using System;
using System.Collections.Generic;
using UnityEngine;

namespace Buildings
{
    public class BuildingManager : MonoBehaviour
    {
        // Store building information with position and size
        private readonly Dictionary<GameObject, (Vector3Int position, int size)> _buildingInfo = new();
        
        // Store buildings by settlement
        private readonly Dictionary<GameObject, List<GameObject>> _settlementBuildings = new();
        
        // Store settlement capitals
        private readonly Dictionary<GameObject, (Vector3Int position, int size)> _capitals = new();

        public void RegisterBuilding(GameObject building, Vector3Int position, int size, GameObject settlement = null)
        {
            if (!building || _buildingInfo.ContainsKey(building)) return;
            
            // Store building information
            _buildingInfo[building] = (position, size); 
            
            // If this is a settlement (capital building)
            if (building.name.StartsWith("Settlement"))
            { 
                _capitals[building] = (position, size);
                _settlementBuildings[building] = new List<GameObject> { building }; 
            }
            // If this is a regular building
            else if (settlement && _settlementBuildings.TryGetValue(settlement, out var settlementBuilding))
            {
                settlementBuilding.Add(building);
            }
        }

        public (Vector3Int position, int size) GetBuildingInfo(GameObject building)
        {
            return _buildingInfo.TryGetValue(building, out var info) ? info : (Vector3Int.zero, 0);
        }

        public List<GameObject> GetSettlementBuildings(GameObject settlement)
        {
            return new List<GameObject>(_settlementBuildings.TryGetValue(settlement, out var buildings) ? buildings : Array.Empty<GameObject>());
        }

        public (Vector3Int position, int size) GetCapitalInfo(GameObject settlement)
        {
            return _capitals.TryGetValue(settlement, out var info) ? info : (Vector3Int.zero, 0);
        }

        public int GetBuildingCount()
        {
            return _buildingInfo.Count;
        }
    }
} 