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
        chooseBuildingType(choices);

        if(chosenType == 1)
        {
            transform.position += new Vector3(0.08f, 0.08f, 0f);
        }
    }

    public void chooseBuildingType(int variationNumber)
    {
        switch(chosenType)
        {
            case 1:
                {
                    gameObject.GetComponent<SpriteRenderer>().sprite = oneTimesBuildings[Random.Range(0, oneTimesBuildings.Length)];
                } break;
            case 2:
                {
                    gameObject.GetComponent<SpriteRenderer>().sprite = twoTimesBuildings[Random.Range(0, twoTimesBuildings.Length)];
                } break;
            case 3:
                {
                    gameObject.GetComponent<SpriteRenderer>().sprite = threeTimesBuildings[Random.Range(0, threeTimesBuildings.Length)];
                } break;
        }

        gameObject.GetComponent<BoxCollider2D>().size = new Vector2(.16f * chosenType, .16f * chosenType);
        gameObject.GetComponent<SpriteRenderer>().flipX = trueOrFalse();
    }

    public bool trueOrFalse()
    {
        return (Random.value > 0.5f);
    } 
}
