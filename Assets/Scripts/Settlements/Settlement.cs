using UnityEngine;
using System.Collections.Generic;
using Buildings;

namespace Settlements
{
    // --- Enums for Settlement Stats (Consider moving to a separate file) ---
    public enum SettlementType { Hamlet, Village, Town, City, Metropolis }
    public enum SettlementDefense { None, Militia, WoodenWall, StoneWall, Fortified }
    public enum SettlementAlignment { LawfulGood, NeutralGood, ChaoticGood, LawfulNeutral, TrueNeutral, ChaoticNeutral, LawfulEvil, NeutralEvil, ChaoticEvil, Unaligned }
    // ---------------------------------------------------------------------

    public class Settlement
    {
        private List<Vector3Int> _buildableTiles;
        private GridData _gridData;
        private BuildingManager _buildingManager;
        private Transform _buildingsParent;

        public Vector3Int Position { get; private set; }

        private int Size { get; set; }

        public SpawnBuilding BuildingSpawner { get; private set; }

        // --- New Settlement Stats --- 
        public string Name { get; private set; }
        public SettlementType Type { get; private set; }
        public int Population { get; private set; }
        public int Wealth { get; private set; } // Could be float if needed
        public SettlementDefense DefenseLevel { get; private set; }
        public SettlementAlignment Alignment { get; private set; }
        public int Age { get; private set; } // e.g., in years or game ticks
        // ---------------------------

        public void Initialize(
            Vector3Int position, 
            int size, 
            List<Vector3Int> buildableTiles, 
            GridData gridData, 
            BuildingManager buildingManager, 
            Transform buildingsParent,
            string name, 
            SettlementType type, 
            int population, 
            int wealth, 
            SettlementDefense defenseLevel, 
            SettlementAlignment alignment, 
            int age
            )
        {
            Position = position;
            Size = size;
            _buildableTiles = new List<Vector3Int>(buildableTiles);
            _gridData = gridData;
            _buildingManager = buildingManager;
            _buildingsParent = buildingsParent;

            Name = name;
            Type = type;
            Population = population;
            Wealth = wealth;
            DefenseLevel = defenseLevel;
            Alignment = alignment;
            Age = age;
        }

        public void SetBuildingSpawner(SpawnBuilding spawner)
        {
            BuildingSpawner = spawner;
            BuildingSpawner.Initialize(this, Position, _buildableTiles, Size, _gridData, _buildingManager, _buildingsParent);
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