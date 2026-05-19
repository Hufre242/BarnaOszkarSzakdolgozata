using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GameEnums;

public class TileInfoUI : MonoBehaviour
{
    [Header("UI Components")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TextMeshProUGUI terrainTypeText;
    [SerializeField] private TextMeshProUGUI resourceTypeText;
    [SerializeField] private TextMeshProUGUI resourceAmountText;
    [SerializeField] private TextMeshProUGUI ownerText;
    [SerializeField] private TextMeshProUGUI coordinatesText;
    [SerializeField] private TextMeshProUGUI extractionText;

    private void Awake()
    {
        if (panel == null)
        {
            Debug.LogError("Panel reference is missing in TileInfoUI!");
            return;
        }

        // Ensure the panel starts hidden
        panel.SetActive(false);

        // Log the state of text components
        Debug.Log($"TileInfoUI initialized - Panel: {panel != null}, " +
                 $"TerrainText: {terrainTypeText != null}, " +
                 $"ResourceTypeText: {resourceTypeText != null}, " +
                 $"ResourceAmountText: {resourceAmountText != null}, " +
                 $"OwnerText: {ownerText != null}, " +
                 $"CoordinatesText: {coordinatesText != null}");
    }

    public void ShowTileInfo(HexCell cell)
    {
        if (cell == null)
        {
            Debug.Log("ShowTileInfo called with null cell");
            HideTileInfo();
            return;
        }

        if (panel == null)
        {
            Debug.LogError("Panel reference is missing!");
            return;
        }

        Debug.Log($"Showing tile info for cell at ({cell.gridPosition.x}, {cell.gridPosition.z}) - OwnerID: {cell.cityOwnerID}, HasCity: {cell.hasCity}");
        panel.SetActive(true);

        // Set terrain type
        if (terrainTypeText != null)
            terrainTypeText.text = $"Terrain: {cell.terrainType}";
        else
            Debug.LogError("TerrainTypeText reference is missing!");

        // Set resource information
        if (resourceTypeText != null && resourceAmountText != null)
        {
            if (cell.resourceType != ResourceType.None)
            {
                resourceTypeText.text = $"Resource: {cell.resourceType}";
                resourceAmountText.text = $"Yield: {cell.GetResourceYield()}";
                if (extractionText != null)
                {
                    string req = GetRequiredImprovementFor(cell.resourceType);
                    bool hasReq = HasRequiredImprovement(cell);
                    extractionText.text = hasReq ? $"Extracted by: {req}" : $"Requires: {req}";
                }
            }
            else
            {
                resourceTypeText.text = "Resource: None";
                resourceAmountText.text = "Yield: 0";
                if (extractionText != null) extractionText.text = "";
            }
        }
        else
        {
            Debug.LogError("Resource text references are missing!");
        }

        // Set owner information
        if (ownerText != null)
        {
            if (cell.hasCity)
            {
                // For cities, show the actual owner
                if (cell.cityOwnerID == 1)
                {
                    ownerText.text = "Owner: Player (City)";
                }
                else if (cell.cityOwnerID > 1)
                {
                    ownerText.text = $"Owner: AI {cell.cityOwnerID - 1} (City)";
                }
                else
                {
                    ownerText.text = "Owner: None (City)";
                }
            }
            else if (cell.cityOwnerID == 1)
            {
                // For player territory
                ownerText.text = "Owner: Player (Territory)";
            }
            else if (cell.cityOwnerID > 1)
            {
                // For AI territory
                ownerText.text = $"Owner: AI {cell.cityOwnerID - 1} (Territory)";
            }
            else
            {
                // For unclaimed territory
                ownerText.text = "Owner: None";
            }
        }
        else
        {
            Debug.LogError("OwnerText reference is missing!");
        }

        // Set coordinates
        if (coordinatesText != null)
        {
            coordinatesText.text = $"Coordinates: ({cell.gridPosition.x}, {cell.gridPosition.z})";
        }
        else
        {
            Debug.LogError("CoordinatesText reference is missing!");
        }
    }

    private string GetRequiredImprovementFor(ResourceType type)
    {
        switch (type)
        {
            case ResourceType.Wood: return "Sawmill";
            case ResourceType.Food: return "Farm";
            case ResourceType.Stone:
            case ResourceType.Iron:
            case ResourceType.Gold:
            case ResourceType.Gems: return "Mine";
            default: return "None";
        }
    }

    private bool HasRequiredImprovement(HexCell cell)
    {
        switch (cell.resourceType)
        {
            case ResourceType.Wood: return cell.improvement == HexCell.ImprovementType.Sawmill;
            case ResourceType.Food: return cell.improvement == HexCell.ImprovementType.Farm;
            case ResourceType.Stone:
            case ResourceType.Iron:
            case ResourceType.Gold:
            case ResourceType.Gems: return cell.improvement == HexCell.ImprovementType.Mine;
            default: return true;
        }
    }

    public void HideTileInfo()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
        else
        {
            Debug.LogError("Panel reference is missing!");
        }
    }
} 