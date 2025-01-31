using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RandomiseBuilding : MonoBehaviour
{
    [SerializeField]
    public Sprite[] oneTimesBuildings;
    public Sprite[] twoTimesBuildings;
    public Sprite[] threeTimesBuildings;

    public int choices;
    public int chosenType;

    public void Start()
    {
        ChooseBuildingType();
    }

    private void ChooseBuildingType()
    {
        gameObject.GetComponent<SpriteRenderer>().sprite = chosenType switch
        {
            1 => oneTimesBuildings[Random.Range(0, oneTimesBuildings.Length)],
            2 => twoTimesBuildings[Random.Range(0, twoTimesBuildings.Length)],
            3 => threeTimesBuildings[Random.Range(0, threeTimesBuildings.Length)],
            _ => gameObject.GetComponent<SpriteRenderer>().sprite
        };

        gameObject.GetComponent<BoxCollider2D>().size = new Vector2(.16f * chosenType, .16f * chosenType);
        gameObject.GetComponent<SpriteRenderer>().flipX = TrueOrFalse();
    }

    private static bool TrueOrFalse()
    {
        return (Random.value > 0.5f);
    } 
}
