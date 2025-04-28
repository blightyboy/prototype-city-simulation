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
        
        private IEnumerator _gridDataEnumerator;
        private IEnumerator _gridScriptEnumerator;
        private IEnumerator _generateBuildableEnumerator;

        private void Start()
        {
            _generateBuildableEnumerator = gridData.GenerateBuildableTilesAsync();
            _gridScriptEnumerator = gridScript.Initialize(gridData, settlementManager);
            _gridDataEnumerator = gridData.Initialize(tileDatas, map);
            StartCoroutine(InitializeGameAsync());
        }

        private IEnumerator InitializeGameAsync()
        {
            yield return StartCoroutine(settlementManager.Initialize(gridData, gridScript, buildingManager));
        
            yield return StartCoroutine(_gridDataEnumerator);
        
            yield return StartCoroutine(_gridScriptEnumerator);
        
            yield return StartCoroutine(_generateBuildableEnumerator);
        }
    }
} 