using System.Collections.Generic;
using UnityEngine;
using System.Linq;

public class UnitManager : MonoBehaviour
{
    public static UnitManager Instance { get; private set; }

    [Header("Unit Prefabs & Sprites")]
    public GameObject unitPrefab; // Prefab with Unit + SpriteRenderer
    public Sprite scoutSprite;
    public Sprite warriorSprite;
    public Sprite settlerSprite;
    public Sprite builderSprite;

    private List<Unit> units = new List<Unit>();
    private HexGrid hexGrid;

    private void Awake()
    {
        Debug.Log("UnitManager: Awake called!");
        if (Instance == null)
        {
            Instance = this;
            // DontDestroyOnLoad(gameObject);
            hexGrid = FindFirstObjectByType<HexGrid>();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public Unit CreateUnit(Unit.UnitType type, int ownerId, Vector3Int gridPos)
    {
        // Check if there's already a unit at this position
        var existingUnit = GetUnitAtPosition(gridPos);
        if (existingUnit != null)
        {
            Debug.LogError($"Cannot create unit {type} at {gridPos}: position already occupied by {existingUnit.unitType} (Owner {existingUnit.ownerId})");
            return null; // Don't create the unit
        }
        
        GameObject go = Instantiate(unitPrefab);
        // Find the HexCell for the given gridPos
        if (hexGrid == null)
            hexGrid = FindFirstObjectByType<HexGrid>();
        HexCell cell = hexGrid != null ? hexGrid.GetCell(gridPos) : null;
        if (cell != null)
            go.transform.position = cell.transform.position + new Vector3(0, 0.2f, 0);
        else
            go.transform.position = new Vector3(gridPos.x, 0.2f, gridPos.z); // fallback
        Unit unit = go.GetComponent<Unit>();
        Sprite sprite = null;
        switch (type)
        {
            case Unit.UnitType.Scout:
                sprite = scoutSprite;
                break;
            case Unit.UnitType.Warrior:
                sprite = warriorSprite;
                break;
            case Unit.UnitType.Settler:
                sprite = settlerSprite;
                break;
            case Unit.UnitType.Builder:
                sprite = builderSprite;
                break;
        }
        unit.Initialize(type, ownerId, gridPos, sprite);
        
        // Add health bar component
        if (go.GetComponent<UnitHealthBar>() == null)
        {
            go.AddComponent<UnitHealthBar>();
        }
        
        units.Add(unit);
        Debug.Log($"Created unit {type} (Owner {ownerId}) at {gridPos}");
        return unit;
    }

    public void RemoveUnit(Unit unit)
    {
        if (units.Contains(unit))
        {
            units.Remove(unit);
            Destroy(unit.gameObject);
            Debug.Log($"Unit {unit.unitType} (Owner {unit.ownerId}) removed from UnitManager");
        }
    }

    // Method to create AI units for testing combat
    public void CreateAITestUnits()
    {
        // Create some AI warriors for testing combat
        Vector3Int[] aiPositions = {
            new Vector3Int(5, 0, 5),
            new Vector3Int(8, 0, 8),
            new Vector3Int(12, 0, 12)
        };

        foreach (var pos in aiPositions)
        {
            if (GetUnitAtPosition(pos) == null) // Only create if no unit exists
            {
                var unit = CreateUnit(Unit.UnitType.Warrior, 2, pos); // AI player ID 2
                if (unit == null)
                {
                    Debug.LogWarning($"Failed to create AI unit at {pos} - position occupied");
                }
            }
            else
            {
                Debug.Log($"Skipping AI unit creation at {pos} - position already occupied");
            }
        }
        
        Debug.Log("Created AI test units for combat testing");
    }

    public List<Unit> GetUnitsForOwner(int ownerId)
    {
        return units.Where(u => u.ownerId == ownerId).ToList();
    }

    public Unit GetUnitAtPosition(Vector3Int pos)
    {
        return units.FirstOrDefault(u => u.gridPosition == pos);
    }
    
    // Find a free position near the given position for unit spawning
    public Vector3Int? FindFreePositionNear(Vector3Int centerPos, int maxRadius = 3)
    {
        if (hexGrid == null) return null;
        
        // First check the center position
        if (GetUnitAtPosition(centerPos) == null)
        {
            return centerPos;
        }
        
        // Check neighbors in expanding rings
        for (int radius = 1; radius <= maxRadius; radius++)
        {
            // Get all positions at this radius (simplified - just check some common positions)
            Vector3Int[] positionsToCheck = {
                new Vector3Int(centerPos.x + radius, centerPos.y, centerPos.z),
                new Vector3Int(centerPos.x - radius, centerPos.y, centerPos.z),
                new Vector3Int(centerPos.x, centerPos.y + radius, centerPos.z),
                new Vector3Int(centerPos.x, centerPos.y - radius, centerPos.z),
                new Vector3Int(centerPos.x, centerPos.y, centerPos.z + radius),
                new Vector3Int(centerPos.x, centerPos.y, centerPos.z - radius)
            };
            
            foreach (var pos in positionsToCheck)
            {
                if (GetUnitAtPosition(pos) == null && hexGrid.GetCell(pos) != null)
                {
                    return pos;
                }
            }
        }
        
        return null; // No free position found
    }

    public void StartTurn(int ownerId)
    {
        foreach (var unit in GetUnitsForOwner(ownerId))
        {
            unit.StartTurn();
        }
    }

    public void EndTurn(int ownerId)
    {
        foreach (var unit in GetUnitsForOwner(ownerId))
        {
            unit.EndTurn();
        }
    }

    // Save/Load support
    public List<UnitSaveData> ExportUnitsToSaveData()
    {
        var list = new List<UnitSaveData>();
        foreach (var unit in units)
        {
            list.Add(new UnitSaveData
            {
                unitType = unit.unitType.ToString(),
                ownerId = unit.ownerId,
                gridPosition = unit.gridPosition,
                movementPoints = unit.movementPoints,
                buildProgress = unit.buildProgress,
                hasMovedThisTurn = unit.hasMovedThisTurn,
                currentHealth = unit.currentHealth,
                maxHealth = unit.maxHealth,
                attackPower = unit.attackPower,
                defensePower = unit.defensePower,
                hasAttackedThisTurn = unit.hasAttackedThisTurn
            });
        }
        return list;
    }

    public void ImportUnitsFromSaveData(List<UnitSaveData> unitDataList)
    {
        // Remove all existing units
        foreach (var unit in units.ToList())
        {
            RemoveUnit(unit);
        }
        // Recreate units from save data
        foreach (var data in unitDataList)
        {
            if (System.Enum.TryParse(data.unitType, out Unit.UnitType type))
            {
                var unit = CreateUnit(type, data.ownerId, data.gridPosition);
                unit.movementPoints = data.movementPoints;
                unit.buildProgress = data.buildProgress;
                unit.hasMovedThisTurn = data.hasMovedThisTurn;
                unit.currentHealth = data.currentHealth;
                unit.maxHealth = data.maxHealth;
                unit.attackPower = data.attackPower;
                unit.defensePower = data.defensePower;
                unit.hasAttackedThisTurn = data.hasAttackedThisTurn;
            }
        }
    }
} 