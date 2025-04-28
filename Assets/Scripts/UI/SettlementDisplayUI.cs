using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Settlements; // Add this using directive

public class SettlementDisplayUI : MonoBehaviour
{
    [Header("Text Fields")]
    [SerializeField] private TMP_Text nameText;
    
    [SerializeField] private TMP_Text typeText;
    [SerializeField] private TMP_Text populationText;
    [SerializeField] private TMP_Text wealthText;
    [SerializeField] private TMP_Text defenseText;
    [SerializeField] private TMP_Text alignmentText;
    [SerializeField] private TMP_Text ageText;

    [Header("Controls")]
    [SerializeField] private Button closeButton;

    private void Awake()
    {
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Hide);
        }
        else
        {
            Debug.LogError("Close Button is not assigned in SettlementDisplayUI!");
        }
        
        // Start hidden
        gameObject.SetActive(false);
    }

    public void DisplaySettlement(Settlement settlement)
    {
        if (settlement == null) 
        {
            Debug.LogWarning("Attempted to display a null settlement.");
            Hide();
            return;
        }

        nameText.text = settlement.Name;
        typeText.text = settlement.Type.ToString();
        populationText.text = settlement.Population.ToString("N0"); // Format with commas
        wealthText.text = settlement.Wealth.ToString("N0"); // Format with commas
        defenseText.text = settlement.DefenseLevel.ToString();
        alignmentText.text = settlement.Alignment.ToString();
        ageText.text = settlement.Age.ToString() + " years";

        gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}