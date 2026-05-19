using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GameEnums;

public class ResourceUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI goldText;
    [SerializeField] private TextMeshProUGUI foodText;
    [SerializeField] private TextMeshProUGUI woodText;
    [SerializeField] private TextMeshProUGUI stoneText;
    [SerializeField] private TextMeshProUGUI ironText;
    [SerializeField] private TextMeshProUGUI gemsText;
    [SerializeField] private TextMeshProUGUI researchText;
    [SerializeField] private TextMeshProUGUI productionText;
    [SerializeField] private TextMeshProUGUI cultureText;
    [SerializeField] private TextMeshProUGUI populationText;
    [SerializeField] private TextMeshProUGUI happinessText;

    private void Start()
    {
        if (ResourceManager.Instance != null)
        {
            ResourceManager.Instance.OnResourceChanged += HandleResourceChanged;
            ResourceManager.Instance.OnTurnResourcesGenerated += HandleDeltasGenerated;
        }
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnEnd += HandleTurnEndDelta;
        }
        UpdateResourceDisplay();
    }

    private void OnDestroy()
    {
        if (ResourceManager.Instance != null)
        {
            ResourceManager.Instance.OnResourceChanged -= HandleResourceChanged;
            ResourceManager.Instance.OnTurnResourcesGenerated -= HandleDeltasGenerated;
        }
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnEnd -= HandleTurnEndDelta;
        }
    }

    private void HandleTurnEndDelta()
    {
        // Capture before values from current labels by querying manager pre-update is tricky; instead, compute deltas by snapshotting before calling UpdateResourceDisplay.
        // Since OnTurnEnd has already applied changes, we simply refresh labels without inline deltas here to avoid stale math.
        UpdateResourceDisplay();
    }

    public void ShowDeltas(System.Collections.Generic.Dictionary<ResourceType, float> deltas)
    {
        // Append (+X) for all resources that changed
        if (deltas == null) return;
        if (goldText != null && deltas.TryGetValue(ResourceType.Gold, out var dGold) && dGold != 0) goldText.text += $"  ({FormatDelta(dGold)})";
        if (foodText != null && deltas.TryGetValue(ResourceType.Food, out var dFood) && dFood != 0) foodText.text += $"  ({FormatDelta(dFood)})";
        if (woodText != null && deltas.TryGetValue(ResourceType.Wood, out var dWood) && dWood != 0) woodText.text += $"  ({FormatDelta(dWood)})";
        if (stoneText != null && deltas.TryGetValue(ResourceType.Stone, out var dStone) && dStone != 0) stoneText.text += $"  ({FormatDelta(dStone)})";
        if (ironText != null && deltas.TryGetValue(ResourceType.Iron, out var dIron) && dIron != 0) ironText.text += $"  ({FormatDelta(dIron)})";
        if (gemsText != null && deltas.TryGetValue(ResourceType.Gems, out var dGems) && dGems != 0) gemsText.text += $"  ({FormatDelta(dGems)})";
        if (researchText != null && deltas.TryGetValue(ResourceType.Research, out var dResearch) && dResearch != 0) researchText.text += $"  ({FormatDelta(dResearch)})";
        if (productionText != null && deltas.TryGetValue(ResourceType.Production, out var dProd) && dProd != 0) productionText.text += $"  ({FormatDelta(dProd)})";
        if (cultureText != null && deltas.TryGetValue(ResourceType.Culture, out var dCult) && dCult != 0) cultureText.text += $"  ({FormatDelta(dCult)})";
        if (populationText != null && deltas.TryGetValue(ResourceType.Population, out var dPop) && dPop != 0) populationText.text += $"  ({FormatDelta(dPop)})";
        if (happinessText != null && deltas.TryGetValue(ResourceType.Happiness, out var dHap) && dHap != 0) happinessText.text += $"  ({FormatDelta(dHap)})";
    }

    private void HandleDeltasGenerated(int playerId, System.Collections.Generic.Dictionary<ResourceType, float> deltas)
    {
        if (playerId != 1) return;
        // Refresh labels first, then append deltas
        UpdateResourceDisplay();
        ShowDeltas(deltas);
    }

    private string FormatDelta(float value)
    {
        return value > 0 ? $"+{value}" : value.ToString();
    }

    private void HandleResourceChanged(int playerId, ResourceType resourceType, float amount)
    {
        if (playerId == 1) // Only update for human player
        {
            UpdateAmount(resourceType, amount);
        }
    }

    public void UpdateAmount(ResourceType resourceType, float amount)
    {
        switch (resourceType)
        {
            case ResourceType.Gold:
                goldText.text = $"Gold: {amount}";
                break;
            case ResourceType.Food:
                foodText.text = $"Food: {amount}";
                break;
            case ResourceType.Wood:
                woodText.text = $"Wood: {amount}";
                break;
            case ResourceType.Stone:
                stoneText.text = $"Stone: {amount}";
                break;
            case ResourceType.Iron:
                ironText.text = $"Iron: {amount}";
                break;
            case ResourceType.Gems:
                gemsText.text = $"Gems: {amount}";
                break;
            case ResourceType.Research:
                researchText.text = $"Research: {amount}";
                break;
            case ResourceType.Production:
                productionText.text = $"Production: {amount}";
                break;
            case ResourceType.Culture:
                cultureText.text = $"Culture: {amount}";
                break;
            case ResourceType.Population:
                populationText.text = $"Population: {amount}";
                break;
            case ResourceType.Happiness:
                happinessText.text = $"Happiness: {amount}";
                break;
        }
    }

    public void UpdateResourceDisplay()
    {
        if (ResourceManager.Instance == null) return;

        int playerId = 1; // Player ID is 1
        goldText.text = $"Gold: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Gold)}";
        foodText.text = $"Food: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Food)}";
        woodText.text = $"Wood: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Wood)}";
        stoneText.text = $"Stone: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Stone)}";
        ironText.text = $"Iron: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Iron)}";
        gemsText.text = $"Gems: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Gems)}";
        researchText.text = $"Research: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Research)}";
        productionText.text = $"Production: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Production)}";
        cultureText.text = $"Culture: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Culture)}";
        populationText.text = $"Population: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Population)}";
        happinessText.text = $"Happiness: {ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Happiness)}";
    }
} 