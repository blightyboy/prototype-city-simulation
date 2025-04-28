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
            var spriteArray = buildingSize switch
            {
                1 => oneTimesBuildings,
                2 => twoTimesBuildings,
                3 => threeTimesBuildings,
                _ => oneTimesBuildings
            };

            // Update sprite
            _spriteRenderer.sprite = spriteArray[Random.Range(0, spriteArray.Length)];

            // Update collider size to match the building size
            if (_collider)
            {
                _collider.size = new Vector2(TileSize, TileSize); 
                _collider.offset = Vector2.zero;
            }
            
            var scaleSize = Random.Range(1.25f, 1.75f); 

            var scale = buildingSize switch
            {
                1 =>  new Vector3(scaleSize, scaleSize, 1),
                2 =>  new Vector3(scaleSize, scaleSize, 1),
                3 =>  new Vector3(scaleSize, scaleSize, 1),
                _ =>  new Vector3(1f, 1f, 1) 
            }; 
            
            transform.localScale = scale;

            // Randomly flip the sprite
            _spriteRenderer.flipX = Random.value > 0.5f;
        }
    }
} 