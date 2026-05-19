using UnityEngine;
using System.Collections.Generic;
using GameEnums;

public class MarketManager : MonoBehaviour
{
    public static MarketManager Instance { get; private set; }

    [Header("Market Prices")]
    [SerializeField] private float goldToResourceRate = 1.0f; // 1 gold = 1 resource
    [SerializeField] private float resourceToGoldRate = 0.8f; // 1 resource = 0.8 gold (20% market fee)

    // Market prices for each resource type (Culture and Production are not tradeable)
    private readonly Dictionary<ResourceType, float> resourcePrices = new Dictionary<ResourceType, float>
    {
        { ResourceType.Food, 1.0f },
        { ResourceType.Wood, 1.0f },
        { ResourceType.Stone, 1.5f },
        { ResourceType.Iron, 2.0f },
        { ResourceType.Gold, 1.0f },
        { ResourceType.Gems, 3.0f }
        // Culture and Production are not tradeable - removed from market
    };

    private void Awake()
    {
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

    /// <summary>
    /// Buy resources with gold
    /// </summary>
    /// <param name="playerId">Player ID</param>
    /// <param name="resourceType">Resource to buy</param>
    /// <param name="amount">Amount to buy</param>
    /// <returns>True if successful, false if not enough gold</returns>
    public bool BuyResource(int playerId, ResourceType resourceType, int amount)
    {
        if (ResourceManager.Instance == null) return false;
        if (resourceType == ResourceType.None) return false;

        float goldCost = GetBuyPrice(resourceType, amount);
        float currentGold = ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Gold);

        if (currentGold < goldCost) return false;

        // Spend gold and add resource
        ResourceManager.Instance.SpendResource(playerId, ResourceType.Gold, goldCost);
        ResourceManager.Instance.AddResourceToPlayer(playerId, resourceType, amount);

        Debug.Log($"Player {playerId} bought {amount} {resourceType} for {goldCost} gold");
        return true;
    }

    /// <summary>
    /// Sell resources for gold
    /// </summary>
    /// <param name="playerId">Player ID</param>
    /// <param name="resourceType">Resource to sell</param>
    /// <param name="amount">Amount to sell</param>
    /// <returns>True if successful, false if not enough resource</returns>
    public bool SellResource(int playerId, ResourceType resourceType, int amount)
    {
        if (ResourceManager.Instance == null) return false;
        if (resourceType == ResourceType.None) return false;

        float currentResource = ResourceManager.Instance.GetPlayerResource(playerId, resourceType);

        if (currentResource < amount) return false;

        float goldGained = GetSellPrice(resourceType, amount);

        // Spend resource and add gold
        ResourceManager.Instance.SpendResource(playerId, resourceType, amount);
        ResourceManager.Instance.AddResourceToPlayer(playerId, ResourceType.Gold, goldGained);

        Debug.Log($"Player {playerId} sold {amount} {resourceType} for {goldGained} gold");
        return true;
    }

    /// <summary>
    /// Get the gold cost to buy a certain amount of a resource
    /// </summary>
    public float GetBuyPrice(ResourceType resourceType, int amount)
    {
        if (!resourcePrices.ContainsKey(resourceType)) return 0f;
        return resourcePrices[resourceType] * amount * goldToResourceRate;
    }

    /// <summary>
    /// Get the gold gained from selling a certain amount of a resource
    /// </summary>
    public float GetSellPrice(ResourceType resourceType, int amount)
    {
        if (!resourcePrices.ContainsKey(resourceType)) return 0f;
        return resourcePrices[resourceType] * amount * resourceToGoldRate;
    }

    /// <summary>
    /// Get the current buy price per unit for a resource
    /// </summary>
    public float GetBuyPricePerUnit(ResourceType resourceType)
    {
        if (!resourcePrices.ContainsKey(resourceType)) return 0f;
        return resourcePrices[resourceType] * goldToResourceRate;
    }

    /// <summary>
    /// Get the current sell price per unit for a resource
    /// </summary>
    public float GetSellPricePerUnit(ResourceType resourceType)
    {
        if (!resourcePrices.ContainsKey(resourceType)) return 0f;
        return resourcePrices[resourceType] * resourceToGoldRate;
    }

    /// <summary>
    /// Get all available resource types for trading
    /// </summary>
    public List<ResourceType> GetTradeableResources()
    {
        var tradeable = new List<ResourceType>();
        foreach (var kvp in resourcePrices)
        {
            if (kvp.Key != ResourceType.None)
            {
                tradeable.Add(kvp.Key);
            }
        }
        return tradeable;
    }

    /// <summary>
    /// Check if player can afford to buy a certain amount of a resource
    /// </summary>
    public bool CanAffordBuy(int playerId, ResourceType resourceType, int amount)
    {
        if (ResourceManager.Instance == null) return false;
        float goldCost = GetBuyPrice(resourceType, amount);
        float currentGold = ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Gold);
        return currentGold >= goldCost;
    }

    /// <summary>
    /// Check if player has enough of a resource to sell
    /// </summary>
    public bool CanAffordSell(int playerId, ResourceType resourceType, int amount)
    {
        if (ResourceManager.Instance == null) return false;
        float currentResource = ResourceManager.Instance.GetPlayerResource(playerId, resourceType);
        return currentResource >= amount;
    }
}
