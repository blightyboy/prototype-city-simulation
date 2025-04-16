using UnityEngine;
using Random = UnityEngine.Random;

namespace Buildings
{
    public class RandomiseBuilding : MonoBehaviour
    {
        [SerializeField] private Sprite[] oneTimesBuildings;
        [SerializeField] private Sprite[] twoTimesBuildings;
        [SerializeField] private Sprite[] threeTimesBuildings;

        public int buildingSize = 1;
    
        private SpriteRenderer _spriteRenderer;
        private BoxCollider2D _collider;

        private const float TileSize = 1f;

        private void Awake()
        {
            _collider = GetComponent<BoxCollider2D>();
            _spriteRenderer = GetComponent<SpriteRenderer>(); 
        }

        private void Start() 
        { 
            UpdateBuildingType();
        }

        public void UpdateBuildingType()
        {
            buildingSize = Mathf.Clamp(buildingSize, 1, 3);

            // Select sprite based on building size
            Sprite[] spriteArray = buildingSize switch
            {
                1 => oneTimesBuildings,
                2 => twoTimesBuildings,
                3 => threeTimesBuildings,
                _ => oneTimesBuildings
            };

            if (spriteArray == null || spriteArray.Length == 0)
            {
                Debug.LogError($"No sprites available for building size {buildingSize}!");
                return;
            }

            // Update sprite
            _spriteRenderer.sprite = spriteArray[Random.Range(0, spriteArray.Length)];

            // Keep transform scale at 1 since we're using size-appropriate sprites
            transform.localScale = Vector3.one;

            // Update collider size to match the building size
            if (_collider)
            {
                _collider.size = new Vector2(TileSize * buildingSize, TileSize * buildingSize);
                _collider.offset = Vector2.zero;
            }
        
            // Randomly flip the sprite
            _spriteRenderer.flipX = Random.value > 0.5f;

            Debug.Log($"Updated building to size {buildingSize} with appropriate sprite");
        }
    }
} 