using UnityEngine;
using Random = UnityEngine.Random;

public class RandomiseBuilding : MonoBehaviour
{
    [SerializeField]
    public Sprite[] oneTimesBuildings;
    public Sprite[] twoTimesBuildings;
    public Sprite[] threeTimesBuildings;

    public int choices;
    public int chosenType;
    
    private SpriteRenderer _sr;
    private BoxCollider2D _col;

    private void Awake()
    {
        _col = GetComponent<BoxCollider2D>();
        _sr = GetComponent<SpriteRenderer>(); 
    }

    private void Start() 
    { 
        ChooseBuildingType();
    }

    private void ChooseBuildingType()
    {
        _sr.sprite = chosenType switch
        {
            1 => oneTimesBuildings[Random.Range(0, oneTimesBuildings.Length)],
            2 => twoTimesBuildings[Random.Range(0, twoTimesBuildings.Length)],
            3 => threeTimesBuildings[Random.Range(0, threeTimesBuildings.Length)],
            _ => _sr.sprite 
        };

        _col.size = new Vector2(.16f * chosenType, .16f * chosenType);
        _col.offset = chosenType == 2 ? new Vector2(0, 0) : new Vector2(-0.08f, -0.08f);
        _sr.flipX = TrueOrFalse();
    }

    private static bool TrueOrFalse()
    {
        return (Random.value > 0.5f);
    } 
}
