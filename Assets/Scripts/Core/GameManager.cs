using System.Collections;
using System.Collections.Generic;
using Buildings;
using Settlements;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Core
{
    public class GameManager : MonoBehaviour
    {
        [Header("Components")]
        [SerializeField] private GridData gridData;
    
        [SerializeField] private GridScript gridScript;
        [SerializeField] private BuildingManager buildingManager;
        [SerializeField] private SettlementManager settlementManager;
        [SerializeField] private List<TileData> tileDatas;
        [SerializeField] private Tilemap map;

        private void Start()
        {
            StartCoroutine(InitializeGameAsync());
        }

        private IEnumerator InitializeGameAsync()
        {
            Debug.Log("Starting game initialization...");
            // Initialize managers
            buildingManager.Initialize(gridData);
            settlementManager.Initialize(gridData, gridScript, buildingManager);
        
            yield return StartCoroutine(gridData.Initialize(tileDatas, map));
        
            Debug.Log($"Initializing GridScript");
            yield return StartCoroutine(gridScript.Initialize(gridData, settlementManager));
        
            yield return StartCoroutine(gridData.GenerateBuildableTilesAsync());

            Debug.Log($"Generated {gridData.BuildableTiles.Count} buildable tiles. Proceeding with initialization.");
        
            Debug.Log("Game initialization complete!");
        }
    }
} 