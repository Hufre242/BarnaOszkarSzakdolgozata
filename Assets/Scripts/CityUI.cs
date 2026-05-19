using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CityUI : MonoBehaviour
{
    [Header("City Info")]
    [SerializeField] private TextMeshProUGUI cityNameText;
    [SerializeField] private TextMeshProUGUI populationText;
    [SerializeField] private TextMeshProUGUI productionText;
    [SerializeField] private TextMeshProUGUI foodText;
    [SerializeField] private TextMeshProUGUI goldText;
    [SerializeField] private TextMeshProUGUI cultureText;
    [SerializeField] private TextMeshProUGUI woodText;
    [SerializeField] private TextMeshProUGUI stoneText;
    [SerializeField] private TextMeshProUGUI ironText;
    [SerializeField] private TextMeshProUGUI gemsText;

    [Header("Unit Production")]
    [SerializeField] private Button buildScoutButton;
    [SerializeField] private Button buildWarriorButton;
    [SerializeField] private Button buildSettlerButton;
    [SerializeField] private Button buildBuilderButton;
    [SerializeField] private TextMeshProUGUI unitProgressText;
    [SerializeField] private TextMeshProUGUI feedbackText;
    
    [Header("Unit Cost Display")]
    [SerializeField] private TextMeshProUGUI scoutCostText;
    [SerializeField] private TextMeshProUGUI warriorCostText;
    [SerializeField] private TextMeshProUGUI settlerCostText;
    [SerializeField] private TextMeshProUGUI builderCostText;

    [Header("City Healing")]
    [SerializeField] private Button healCityButton;
    [SerializeField] private TextMeshProUGUI healCityCostText;
    [SerializeField] private int stoneCostForHealing = 5;
    [SerializeField] private int healAmount = 10;

    private HexCell currentCityCell;

    private void Start()
    {
        // Hide the UI initially
        gameObject.SetActive(false);

        // Add click listeners to the build buttons
        if (buildScoutButton != null)
            buildScoutButton.onClick.AddListener(OnBuildScoutButtonClicked);
        else
            Debug.LogError("Build Scout Button not assigned in CityUI!");
        if (buildWarriorButton != null)
            buildWarriorButton.onClick.AddListener(OnBuildWarriorButtonClicked);
        else
            Debug.LogError("Build Warrior Button not assigned in CityUI!");
        if (buildSettlerButton != null)
            buildSettlerButton.onClick.AddListener(OnBuildSettlerButtonClicked);
        else
            Debug.LogError("Build Settler Button not assigned in CityUI!");
        if (buildBuilderButton != null)
            buildBuilderButton.onClick.AddListener(OnBuildBuilderButtonClicked);
        else
            Debug.LogError("Build Builder Button not assigned in CityUI!");
        
        // Add click listener to heal city button
        if (healCityButton != null)
            healCityButton.onClick.AddListener(OnHealCityButtonClicked);
        else
            Debug.LogWarning("Heal City Button not assigned in CityUI - healing feature will not be available!");
            
        // Set up unit cost displays
        UpdateUnitCostDisplays();
    }

    public void ShowCityInfo(string cityName, int population, int production, int food, int gold, int culture, HexCell cityCell)
    {
        Debug.Log("[CityUI] ShowCityInfo called");
        
        if (cityNameText != null) cityNameText.text = cityName;
        if (populationText != null) populationText.text = $"Population: {population}";
        if (productionText != null) productionText.text = $"Production: {production}";
        if (foodText != null) foodText.text = $"Food: {food}";
        if (goldText != null) goldText.text = $"Gold: {gold}";
        if (cultureText != null) cultureText.text = $"Culture: {culture}";
        
        // Show Wood resource if available
        if (woodText != null && ResourceManager.Instance != null)
        {
            int wood = Mathf.RoundToInt(ResourceManager.Instance.GetPlayerResource(cityCell.cityOwnerID, GameEnums.ResourceType.Wood));
            woodText.text = $"Wood: {wood}";
        }

        // Show Stone resource if available
        if (stoneText != null && ResourceManager.Instance != null)
        {
            int stone = Mathf.RoundToInt(ResourceManager.Instance.GetPlayerResource(cityCell.cityOwnerID, GameEnums.ResourceType.Stone));
            stoneText.text = $"Stone: {stone}";
        }

        // Show Iron resource if available
        if (ironText != null && ResourceManager.Instance != null)
        {
            int iron = Mathf.RoundToInt(ResourceManager.Instance.GetPlayerResource(cityCell.cityOwnerID, GameEnums.ResourceType.Iron));
            ironText.text = $"Iron: {iron}";
        }

        // Show Gems resource if available
        if (gemsText != null && ResourceManager.Instance != null)
        {
            int gems = Mathf.RoundToInt(ResourceManager.Instance.GetPlayerResource(cityCell.cityOwnerID, GameEnums.ResourceType.Gems));
            gemsText.text = $"Gems: {gems}";
        }

        currentCityCell = cityCell;

        // Update heal city button state
        UpdateHealCityButton();

        // Show/hide build buttons and progress
        if (cityCell != null && cityCell.hasCity)
        {
            Debug.Log("[CityUI] Cell has city, updating UI state");
            if (cityCell.IsProducingUnit())
            {
                Debug.Log("[CityUI] Cell is producing unit");
                if (buildScoutButton != null) buildScoutButton.interactable = false;
                if (buildWarriorButton != null) buildWarriorButton.interactable = false;
                if (buildSettlerButton != null) buildSettlerButton.interactable = false;
                if (buildBuilderButton != null) buildBuilderButton.interactable = false;
                if (unitProgressText != null)
                {
                    unitProgressText.gameObject.SetActive(true);
                    unitProgressText.gameObject.SetActive(true);
                    string unitName = cityCell.GetUnitInProduction().ToString();
                    int progress = cityCell.GetUnitProductionProgress();
                    int total = cityCell.GetUnitProductionTime();
                    int turnsLeft = Mathf.Max(0, total - progress);
                    unitProgressText.text = $"Building {unitName}: {progress} / {total}\n({turnsLeft} turns left)";
                }
            }
            else
            {
                Debug.Log("[CityUI] Cell is not producing unit");
                // Enable/disable buttons based on affordability
                if (ResourceManager.Instance != null)
                {
                    bool canScout = ResourceManager.Instance.CanAffordUnit(cityCell.cityOwnerID, Unit.UnitType.Scout);
                    bool canWarrior = ResourceManager.Instance.CanAffordUnit(cityCell.cityOwnerID, Unit.UnitType.Warrior);
                    bool canSettler = ResourceManager.Instance.CanAffordUnit(cityCell.cityOwnerID, Unit.UnitType.Settler);
                    bool canBuilder = ResourceManager.Instance.CanAffordUnit(cityCell.cityOwnerID, Unit.UnitType.Builder);

                    if (buildScoutButton != null) buildScoutButton.interactable = canScout;
                    if (buildWarriorButton != null) buildWarriorButton.interactable = canWarrior;
                    if (buildSettlerButton != null) buildSettlerButton.interactable = canSettler;
                    if (buildBuilderButton != null) buildBuilderButton.interactable = canBuilder;
                }
                else
                {
                    if (buildScoutButton != null) buildScoutButton.interactable = false;
                    if (buildWarriorButton != null) buildWarriorButton.interactable = false;
                    if (buildSettlerButton != null) buildSettlerButton.interactable = false;
                    if (buildBuilderButton != null) buildBuilderButton.interactable = false;
                }

                if (unitProgressText != null) unitProgressText.gameObject.SetActive(false);
            }
        }
        else
        {
            Debug.Log("[CityUI] Cell has no city");
            if (buildScoutButton != null) buildScoutButton.interactable = false;
            if (buildWarriorButton != null) buildWarriorButton.interactable = false;
            if (buildSettlerButton != null) buildSettlerButton.interactable = false;
            if (buildBuilderButton != null) buildBuilderButton.interactable = false;
            if (unitProgressText != null) unitProgressText.gameObject.SetActive(false);
        }

        Debug.Log("[CityUI] Setting gameObject active");
        gameObject.SetActive(true);
    }

    public void OnBuildScoutButtonClicked()
    {
        if (currentCityCell != null && currentCityCell.hasCity && !currentCityCell.IsProducingUnit())
        {
            currentCityCell.StartUnitProduction(Unit.UnitType.Scout);
            ShowFeedback("Production started. Completion waits if resources are missing.");
            RefreshCityInfo();
        }
    }

    public void OnBuildWarriorButtonClicked()
    {
        if (currentCityCell != null && currentCityCell.hasCity && !currentCityCell.IsProducingUnit())
        {
            currentCityCell.StartUnitProduction(Unit.UnitType.Warrior);
            ShowFeedback("Production started. Completion waits if resources are missing.");
            RefreshCityInfo();
        }
    }

    public void OnBuildSettlerButtonClicked()
    {
        if (currentCityCell != null && currentCityCell.hasCity && !currentCityCell.IsProducingUnit())
        {
            currentCityCell.StartUnitProduction(Unit.UnitType.Settler);
            ShowFeedback("Production started. Completion waits if resources are missing.");
            RefreshCityInfo();
        }
    }

    public void OnBuildBuilderButtonClicked()
    {
        if (currentCityCell != null && currentCityCell.hasCity && !currentCityCell.IsProducingUnit())
        {
            currentCityCell.StartUnitProduction(Unit.UnitType.Builder);
            ShowFeedback("Production started. Completion waits if resources are missing.");
            RefreshCityInfo();
        }
    }


    private void ShowFeedback(string message)
    {
        if (feedbackText == null) return;
        feedbackText.gameObject.SetActive(true);
        feedbackText.text = message;
        CancelInvoke(nameof(HideFeedback));
        Invoke(nameof(HideFeedback), 2f);
    }

    private void HideFeedback()
    {
        if (feedbackText != null)
        {
            feedbackText.gameObject.SetActive(false);
        }
    }

    private void RefreshCityInfo()
    {
        ShowCityInfo(cityNameText.text,
            int.Parse(populationText.text.Split(':')[1]),
            int.Parse(productionText.text.Split(':')[1]),
            int.Parse(foodText.text.Split(':')[1]),
            int.Parse(goldText.text.Split(':')[1]),
            int.Parse(cultureText.text.Split(':')[1]),
            currentCityCell);
        
        // Frissítjük a gyógyítás gomb állapotát is
        UpdateHealCityButton();
    }

    public void HideCityInfo()
    {
        Debug.Log("[CityUI] HideCityInfo called");
        gameObject.SetActive(false);
    }
    
    private void UpdateUnitCostDisplays()
    {
        // Show cost with resource type from ResourceManager
        if (ResourceManager.Instance != null)
        {
            if (scoutCostText != null)
                scoutCostText.text = ResourceManager.Instance.GetUnitCostString(Unit.UnitType.Scout);
                
            if (warriorCostText != null)
                warriorCostText.text = ResourceManager.Instance.GetUnitCostString(Unit.UnitType.Warrior);
                
            if (settlerCostText != null)
                settlerCostText.text = ResourceManager.Instance.GetUnitCostString(Unit.UnitType.Settler);
                
            if (builderCostText != null)
                builderCostText.text = ResourceManager.Instance.GetUnitCostString(Unit.UnitType.Builder);
        }
        else
        {
            // Fallback to hardcoded values if ResourceManager not available
            if (scoutCostText != null)
                scoutCostText.text = "25 Production";
                
            if (warriorCostText != null)
                warriorCostText.text = "35 Production";
                
            if (settlerCostText != null)
                settlerCostText.text = "50 Food";
                
            if (builderCostText != null)
                builderCostText.text = "25 Wood";
        }
    }

    /// <summary>
    /// Város gyógyítás gomb kattintás kezelése
    /// </summary>
    public void OnHealCityButtonClicked()
    {
        if (currentCityCell != null && currentCityCell.hasCity)
        {
            if (currentCityCell.HealCityWithStone(stoneCostForHealing, healAmount))
            {
                ShowFeedback($"City healed! Used {stoneCostForHealing} stone.");
                RefreshCityInfo();
            }
            else
            {
                if (currentCityCell.cityCurrentHealth >= currentCityCell.cityMaxHealth)
                {
                    ShowFeedback("City is already at full health!");
                }
                else
                {
                    ShowFeedback($"Not enough stone! Need {stoneCostForHealing} stone.");
                }
            }
        }
    }

    /// <summary>
    /// Frissíti a gyógyítás gomb állapotát
    /// </summary>
    private void UpdateHealCityButton()
    {
        if (healCityButton == null) return;
        
        if (currentCityCell != null && currentCityCell.hasCity)
        {
            // A gomb csak akkor aktív, ha nincs max életen és van elég kő
            bool canHeal = currentCityCell.CanHealCityWithStone(stoneCostForHealing);
            healCityButton.interactable = canHeal;
            
            // Frissítjük a költség szöveget
            if (healCityCostText != null)
            {
                healCityCostText.text = $"Heal City ({stoneCostForHealing} Stone)";
            }
        }
        else
        {
            healCityButton.interactable = false;
        }
    }
} 