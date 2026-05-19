using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using GameEnums;

public class MapManager : MonoBehaviour
{
    [Header("UI References")]
    public Button[] actionButtons;

    private HexCell selectedCell;
    private Dictionary<int, System.Action> buttonActions;
    private UIManager uiManager;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        uiManager = FindFirstObjectByType<UIManager>();
        InitializeButtonActions();
        // Wire up button clicks if actionButtons set in inspector
        if (actionButtons != null)
        {
            for (int i = 0; i < actionButtons.Length; i++)
            {
                int capturedIndex = i;
                if (actionButtons[i] != null)
                {
                    actionButtons[i].onClick.RemoveAllListeners();
                    actionButtons[i].onClick.AddListener(() => OnButtonClicked(capturedIndex));
                }
            }
        }
    }

    private void InitializeButtonActions()
    {
        buttonActions = new Dictionary<int, System.Action>
        {
            { 0, () => BuildCity() },
            { 1, () => BuildRoad() },
            { 2, () => BuildFarm() },
            { 3, () => BuildMine() },
            { 4, () => BuildLumberMill() }
        };
    }

    private void OnButtonClicked(int buttonId)
    {
        if (buttonActions.TryGetValue(buttonId, out System.Action action))
        {
            action.Invoke();
        }
        else
        {
            Debug.LogWarning($"No action defined for button ID: {buttonId}");
        }
    }

    public void OnCellSelected(HexCell cell)
    {
        selectedCell = cell;
        if (uiManager != null)
        {
            uiManager.OnCellSelected(cell);
        }
    }

    private void BuildCity()
    {
        if (selectedCell != null && !selectedCell.hasCity)
        {
            selectedCell.SetCity(true, 1); // 1 for player
        }
    }

    private void BuildRoad()
    {
        // Implement road building logic
    }

    private void BuildFarm()
    {
        if (selectedCell != null && !selectedCell.hasCity)
        {
            // Can build farm on plains or forest tiles
            if (selectedCell.terrainType == HexCell.TerrainType.Plain || 
                selectedCell.terrainType == HexCell.TerrainType.Forest)
            {
                if (selectedCell.improvement == HexCell.ImprovementType.None)
                {
                    selectedCell.BuildImprovement(HexCell.ImprovementType.Farm);
                    Debug.Log($"Farm built at {selectedCell.gridPosition}");
                }
                else
                {
                    Debug.Log("Cannot build farm: tile already has improvement");
                }
            }
            else
            {
                Debug.Log("Cannot build farm: invalid terrain type");
            }
        }
    }

    private void BuildMine()
    {
        if (selectedCell != null && !selectedCell.hasCity)
        {
            // Can build mine on mountain tiles or tiles with stone/iron resources
            if (selectedCell.terrainType == HexCell.TerrainType.Mountain ||
                selectedCell.resourceType == GameEnums.ResourceType.Stone ||
                selectedCell.resourceType == GameEnums.ResourceType.Iron)
            {
                if (selectedCell.improvement == HexCell.ImprovementType.None)
                {
                    selectedCell.BuildImprovement(HexCell.ImprovementType.Mine);
                    Debug.Log($"Mine built at {selectedCell.gridPosition}");
                }
                else
                {
                    Debug.Log("Cannot build mine: tile already has improvement");
                }
            }
            else
            {
                Debug.Log("Cannot build mine: invalid terrain or resource type");
            }
        }
    }

    private void BuildLumberMill()
    {
        if (selectedCell != null && !selectedCell.hasCity)
        {
            // Can build lumber mill on forest tiles or tiles with wood resource
            if (selectedCell.terrainType == HexCell.TerrainType.Forest ||
                selectedCell.resourceType == GameEnums.ResourceType.Wood)
            {
                if (selectedCell.improvement == HexCell.ImprovementType.None)
                {
                    selectedCell.BuildImprovement(HexCell.ImprovementType.Sawmill);
                    Debug.Log($"Lumber mill built at {selectedCell.gridPosition}");
                }
                else
                {
                    Debug.Log("Cannot build lumber mill: tile already has improvement");
                }
            }
            else
            {
                Debug.Log("Cannot build lumber mill: invalid terrain or resource type");
            }
        }
    }

    public List<HexCell> GetTerritoryCells(HexCell cityCell)
    {
        List<HexCell> territory = new List<HexCell>();
        if (cityCell == null || !cityCell.hasCity) return territory;

        HashSet<HexCell> processed = new HashSet<HexCell>();
        Queue<HexCell> toProcess = new Queue<HexCell>();

        processed.Add(cityCell);
        toProcess.Enqueue(cityCell);
        territory.Add(cityCell);

        int maxDistance = 2;
        int currentDistance = 0;

        while (toProcess.Count > 0 && currentDistance <= maxDistance)
        {
            int levelSize = toProcess.Count;
            for (int i = 0; i < levelSize; i++)
            {
                HexCell current = toProcess.Dequeue();

                if (currentDistance < maxDistance)
                {
                    foreach (HexCell neighbor in current.neighbors)
                    {
                        if (neighbor != null && !processed.Contains(neighbor))
                        {
                            processed.Add(neighbor);
                            toProcess.Enqueue(neighbor);
                            territory.Add(neighbor);
                        }
                    }
                }
            }
            currentDistance++;
        }

        return territory;
    }

    public HexCell GetOwningCity(HexCell cell)
    {
        if (cell == null) return null;

        // Check all neighboring cells within 2 distance for a city
        HashSet<HexCell> processed = new HashSet<HexCell>();
        Queue<HexCell> toProcess = new Queue<HexCell>();

        processed.Add(cell);
        toProcess.Enqueue(cell);

        int maxDistance = 2;
        int currentDistance = 0;

        while (toProcess.Count > 0 && currentDistance <= maxDistance)
        {
            int levelSize = toProcess.Count;
            for (int i = 0; i < levelSize; i++)
            {
                HexCell current = toProcess.Dequeue();
                
                // If we find a city, return it
                if (current.hasCity)
                {
                    return current;
                }

                if (currentDistance < maxDistance)
                {
                    foreach (HexCell neighbor in current.neighbors)
                    {
                        if (neighbor != null && !processed.Contains(neighbor))
                        {
                            processed.Add(neighbor);
                            toProcess.Enqueue(neighbor);
                        }
                    }
                }
            }
            currentDistance++;
        }

        return null; // No owning city found within range
    }

    public void ClearSelectedCell()
    {
        selectedCell = null;
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
