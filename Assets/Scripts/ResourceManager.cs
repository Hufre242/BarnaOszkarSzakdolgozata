using UnityEngine;
using System.Collections.Generic;
using GameEnums;
using System;

public class ResourceManager : MonoBehaviour, ITurnBased
{
    public static ResourceManager Instance { get; private set; }

    // Event for resource changes
    public event Action<int, ResourceType, float> OnResourceChanged;
    // Event fired once per turn with aggregated per-resource deltas for a player
    public event Action<int, Dictionary<ResourceType, float>> OnTurnResourcesGenerated;

    [System.Serializable]
    public class PlayerResources
    {
        [SerializeField] private Dictionary<ResourceType, float> resources = new Dictionary<ResourceType, float>();
        public int playerId;
        public bool isAI;

        public PlayerResources(int id, bool ai)
        {
            playerId = id;
            isAI = ai;
            // Initialize all resources to 0
            foreach (ResourceType resource in System.Enum.GetValues(typeof(ResourceType)))
            {
                if (resource != ResourceType.None)
                {
                    resources[resource] = 0f;
                }
            }
        }

        public void AddResource(ResourceType type, float amount)
        {
            if (type != ResourceType.None)
            {
                if (!resources.ContainsKey(type))
                {
                    resources[type] = 0f;
                }
                resources[type] += amount;
            }
        }

        public float GetResource(ResourceType type)
        {
            return resources.ContainsKey(type) ? resources[type] : 0f;
        }

        public Dictionary<ResourceType, float> GetAllResources()
        {
            return new Dictionary<ResourceType, float>(resources);
        }
    }

    [SerializeField] private List<PlayerResources> serializedPlayerResources = new List<PlayerResources>();
    private Dictionary<int, PlayerResources> playerResources = new Dictionary<int, PlayerResources>();
    private TerritoryManager territoryManager;
    // Unit costs configuration
    private readonly Dictionary<Unit.UnitType, Dictionary<ResourceType, float>> unitCosts = new Dictionary<Unit.UnitType, Dictionary<ResourceType, float>>
    {
        { Unit.UnitType.Scout,   new Dictionary<ResourceType, float> { { ResourceType.Production, 25f } } },
        { Unit.UnitType.Warrior, new Dictionary<ResourceType, float> { { ResourceType.Production, 35f } } },
        { Unit.UnitType.Settler, new Dictionary<ResourceType, float> { { ResourceType.Food, 50f } } },
        { Unit.UnitType.Builder, new Dictionary<ResourceType, float> { { ResourceType.Wood, 25f } } },
    };

    private void Awake()
    {
        Debug.Log("ResourceManager: Awake called!");
        if (Instance == null)
        {
            Instance = this;
            // DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        territoryManager = FindFirstObjectByType<TerritoryManager>();
        if (territoryManager == null)
        {
            Debug.LogError("TerritoryManager not found in scene!");
        }

        // Initialize from serialized data if any exists
        foreach (var resource in serializedPlayerResources)
        {
            playerResources[resource.playerId] = resource;
        }
    }

    public void InitializePlayer(int playerId, bool isAI)
    {
        if (!playerResources.ContainsKey(playerId))
        {
            var newResources = new PlayerResources(playerId, isAI);
            playerResources[playerId] = newResources;
            serializedPlayerResources.Add(newResources);
            // Grant starting resources so players can build initial units
            GrantStartingResources(newResources);
        }
    }

    private void GrantStartingResources(PlayerResources pr)
    {
        // Tunable starting package; generous enough for first units
        pr.AddResource(ResourceType.Food, 60f);        // Settler cost 50
        pr.AddResource(ResourceType.Wood, 40f);        // Builder cost 25
        pr.AddResource(ResourceType.Production, 50f);  // Scout/Warrior cost 25/35
        pr.AddResource(ResourceType.Gold, 20f);
        pr.AddResource(ResourceType.Stone, 10f);       // Starting stone for city healing
        // Trigger UI updates for human player
        TriggerResourceChanged(pr.playerId, ResourceType.Food, pr.GetResource(ResourceType.Food));
        TriggerResourceChanged(pr.playerId, ResourceType.Wood, pr.GetResource(ResourceType.Wood));
        TriggerResourceChanged(pr.playerId, ResourceType.Production, pr.GetResource(ResourceType.Production));
        TriggerResourceChanged(pr.playerId, ResourceType.Gold, pr.GetResource(ResourceType.Gold));
        TriggerResourceChanged(pr.playerId, ResourceType.Stone, pr.GetResource(ResourceType.Stone));
    }

    public void OnTurnStart()
    {
        // Reset any temporary modifiers or prepare for new turn
        Debug.Log("ResourceManager: Turn Start");
    }

    public void OnTurnEnd()
    {
        // Only generate resources from tiles that have improvements
        GenerateResourcesFromImprovements();
        if (DebugSettings.VerboseLogs)
        {
            LogResources();
        }
    }

    private void GenerateResourcesFromImprovements()
    {
        foreach (var player in playerResources)
        {
            int playerId = player.Key;
            List<HexCell> territories = territoryManager.GetTerritoriesByOwner(playerId);
            var deltas = new Dictionary<ResourceType, float>();

            foreach (HexCell cell in territories)
            {
                // Only generate resources if the tile has an improvement
                if (cell.improvement != HexCell.ImprovementType.None)
                {
                    int tileYield = cell.GetResourceYieldWithImprovements();
                    if (cell.resourceType != GameEnums.ResourceType.None && tileYield > 0)
                    {
                        AddResourceToPlayer(playerId, cell.resourceType, tileYield);
                        Accumulate(deltas, cell.resourceType, tileYield);
                    }
                }

                // City bonuses still apply - minden város körönként 10 gold-ot termel
                if (cell.hasCity)
                {
                    AddResourceToPlayer(playerId, ResourceType.Gold, 10f);
                    AddResourceToPlayer(playerId, ResourceType.Production, 3f);
                    AddResourceToPlayer(playerId, ResourceType.Culture, 2f);
                    Accumulate(deltas, ResourceType.Gold, 10f);
                    Accumulate(deltas, ResourceType.Production, 3f);
                    Accumulate(deltas, ResourceType.Culture, 2f);
                }
            }

            OnTurnResourcesGenerated?.Invoke(playerId, deltas);
        }
    }

    private void Accumulate(Dictionary<ResourceType, float> map, ResourceType type, float amount)
    {
        if (type == ResourceType.None) return;
        if (!map.ContainsKey(type)) map[type] = 0f;
        map[type] += amount;
    }

    private bool HasRequiredImprovementForResource(HexCell cell)
    {
        switch (cell.resourceType)
        {
            case ResourceType.Wood:
                return cell.improvement == HexCell.ImprovementType.Sawmill;
            case ResourceType.Food:
                return cell.improvement == HexCell.ImprovementType.Farm;
            case ResourceType.Stone:
            case ResourceType.Iron:
            case ResourceType.Gold:
            case ResourceType.Gems:
                return cell.improvement == HexCell.ImprovementType.Mine;
            default:
                return false;
        }
    }

    private void LogResources()
    {
        Debug.Log("=== Resource Report for Turn End ===");
        foreach (var player in playerResources)
        {
            string playerType = player.Value.isAI ? "AI" : "Human";
            Debug.Log($"Player {player.Key} ({playerType}) Resources:");
            foreach (var resource in player.Value.GetAllResources())
            {
                if (resource.Key != ResourceType.None)
                {
                    Debug.Log($"  {resource.Key}: {resource.Value}");
                }
            }
        }
        Debug.Log("===================================");
    }

    public float GetPlayerResource(int playerId, ResourceType resourceType)
    {
        if (playerResources.ContainsKey(playerId))
        {
            return playerResources[playerId].GetResource(resourceType);
        }
        return 0f;
    }

    public void AddResourceToPlayer(int playerId, ResourceType resourceType, float amount)
    {
        if (playerResources.ContainsKey(playerId))
        {
            playerResources[playerId].AddResource(resourceType, amount);
            TriggerResourceChanged(playerId, resourceType, playerResources[playerId].GetResource(resourceType));
        }
    }

    public bool SpendResource(int playerId, ResourceType resourceType, float amount)
    {
        if (!playerResources.ContainsKey(playerId)) return false;
        float current = playerResources[playerId].GetResource(resourceType);
        if (current < amount) return false;
        playerResources[playerId].AddResource(resourceType, -amount);
        TriggerResourceChanged(playerId, resourceType, playerResources[playerId].GetResource(resourceType));
        return true;
    }

    public bool CanAffordUnit(int playerId, Unit.UnitType type)
    {
        if (!unitCosts.ContainsKey(type)) return true;
        foreach (var kvp in unitCosts[type])
        {
            if (GetPlayerResource(playerId, kvp.Key) < kvp.Value) return false;
        }
        return true;
    }

    public bool TrySpendForUnit(int playerId, Unit.UnitType type)
    {
        if (!unitCosts.ContainsKey(type)) return true;
        if (!CanAffordUnit(playerId, type)) return false;
        foreach (var kvp in unitCosts[type])
        {
            SpendResource(playerId, kvp.Key, kvp.Value);
        }
        return true;
    }
    
    // Get unit cost as formatted string for UI display
    public string GetUnitCostString(Unit.UnitType type)
    {
        if (!unitCosts.ContainsKey(type)) return "Free";
        
        var costDict = unitCosts[type];
        if (costDict.Count == 0) return "Free";
        
        var costStrings = new List<string>();
        foreach (var kvp in costDict)
        {
            costStrings.Add($"{(int)kvp.Value} {kvp.Key}");
        }
        
        return string.Join(", ", costStrings);
    }

    private void TriggerResourceChanged(int playerId, ResourceType resourceType, float amount)
    {
        OnResourceChanged?.Invoke(playerId, resourceType, amount);
    }

    public List<PlayerSaveData> ExportPlayersToSaveData()
    {
        var list = new List<PlayerSaveData>();
        foreach (var kvp in playerResources)
        {
            var player = kvp.Value;
            var data = new PlayerSaveData
            {
                playerId = player.playerId,
                name = player.isAI ? $"AI {player.playerId}" : "Player",
                isAI = player.isAI,
                resources = new List<ResourceSaveData>()
            };
            foreach (var res in player.GetAllResources())
            {
                data.resources.Add(new ResourceSaveData { type = res.Key, amount = res.Value });
            }
            list.Add(data);
        }
        return list;
    }

    public void ImportPlayersFromSaveData(List<PlayerSaveData> playerDataList)
    {
        playerResources.Clear();
        serializedPlayerResources.Clear();
        foreach (var data in playerDataList)
        {
            var player = new PlayerResources(data.playerId, data.isAI);
            foreach (var res in data.resources)
            {
                player.AddResource(res.type, res.amount);
            }
            playerResources[data.playerId] = player;
            serializedPlayerResources.Add(player);

            // Trigger UI update for human player
            if (data.playerId == 1)
            {
                foreach (var res in data.resources)
                {
                    TriggerResourceChanged(data.playerId, res.type, res.amount);
                }
            }
        }
    }
} 