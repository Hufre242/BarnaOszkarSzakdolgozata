using System;
using System.Collections.Generic;
using UnityEngine;
using GameEnums;

[Serializable]
public class SaveGameData
{
    public int currentTurn;
    public int maxTurns;
    public bool isPlayerTurn;
    public List<PlayerSaveData> players = new List<PlayerSaveData>();
    public List<HexCellSaveData> cells = new List<HexCellSaveData>();
    public int gridWidth;
    public int gridHeight;
    public float hexSize;
    public List<UnitSaveData> units = new List<UnitSaveData>();
    public List<FogSaveData> fogStates = new List<FogSaveData>();
}

[Serializable]
public class PlayerSaveData
{
    public int playerId;
    public string name;
    public bool isAI;
    public List<ResourceSaveData> resources = new List<ResourceSaveData>();
    // Add more player-specific data as needed
}

[Serializable]
public class HexCellSaveData
{
    public Vector3Int gridPosition;
    public TerrainType terrainType;
    public ResourceType resourceType;
    public int resourceAmount;
    public int baseResourceYield;
    public bool hasCity;
    public bool isPlayerCity;
    public int cityOwnerID;
    public PopulationSaveData population;
    
    // City Health
    public int cityCurrentHealth;
    public int cityMaxHealth;
    
    // Unit Production
    public bool isProducingUnit;
    public string unitInProduction; // Stored as string to avoid enum versioning issues
    public int unitProductionProgress;
    public int unitProductionTime;
    
    // Improvements
    public HexCell.ImprovementType improvement;
}

[Serializable]
public class PopulationSaveData
{
    public int count;
    public int growthProgress;
    public int growthRate;
    public float happiness;
    public float productivity;
}

[Serializable]
public class UnitSaveData
{
    public string unitType;
    public int ownerId;
    public Vector3Int gridPosition;
    public int movementPoints;
    public int buildProgress;
    public bool hasMovedThisTurn;
    public int currentHealth;
    public int maxHealth;
    public int attackPower;
    public int defensePower;
    public bool hasAttackedThisTurn;
}

[Serializable]
public class ResourceSaveData
{
    public ResourceType type;
    public float amount;
}

[Serializable]
public class FogSaveData
{
    public Vector3Int position;
    public FogOfWarManager.FogState state;
} 