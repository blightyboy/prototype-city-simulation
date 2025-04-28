using Buildings;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Core
{
    public class InteractionManager : MonoBehaviour
    {
        [SerializeField] private SettlementDisplayUI settlementDisplayPanel; // Assign in Inspector
        [SerializeField] private Camera mainCamera;
        
        private readonly RaycastHit2D[] _raycastHits = new RaycastHit2D[10];

        private void Start()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            if (settlementDisplayPanel == null)
            {
                Debug.LogError("SettlementDisplayUI panel is not assigned in InteractionManager!");
            }
        
            if (EventSystem.current == null)
            {
                Debug.LogError("No EventSystem found in the scene. UI interactions might not work correctly.");
                // Consider adding one: new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)); 
            }
        }

        private void Update()
        {
            // Check for left mouse button click
            if (!Input.GetMouseButtonDown(0)) return;

            // Cast a ray from the camera to the mouse position
            var worldPoint = mainCamera.ScreenToWorldPoint(Input.mousePosition);

            // Use NonAlloc raycast
            var hitCount = Physics2D.RaycastNonAlloc(worldPoint, Vector2.zero, _raycastHits);

            var foundRadius = false;
            if (hitCount > 0)
            {
                for (var i = 0; i < hitCount; i++)
                {
                    var hit = _raycastHits[i];

                    // Check if the hit colliders GameObject has a SpawnBuilding component
                    if (!hit.collider.gameObject.TryGetComponent<SpawnBuilding>(out var spawner)) continue;

                    // Check if the collider we hit IS the settlement radius collider
                    if (!spawner.SettlementRadiusCollider ||
                        hit.collider != spawner.SettlementRadiusCollider) continue;

                    // Found the target collider!
                    foundRadius = true;

                    // Check if it's associated with a valid Settlement
                    if (spawner.ParentSettlement != null && settlementDisplayPanel)
                    {
                        // Display the settlement info
                        settlementDisplayPanel.DisplaySettlement(spawner.ParentSettlement);
                    }

                    break; // Stop checking other hits once we found the radius
                }
            } 

            // If we iterated through all hits and didn't find a SettlementRadiusCollider
            // OR if there were no hits at all, consider hiding the panel.
            if (foundRadius) return;

            // Optional: If we clicked something else OR empty space, hide the panel
            if (settlementDisplayPanel && settlementDisplayPanel.gameObject.activeSelf)
            {
                settlementDisplayPanel.Hide();
            }
        }
    }
}
