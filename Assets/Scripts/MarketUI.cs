using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using GameEnums;

public class MarketUI : MonoBehaviour
{
    public static MarketUI Instance { get; private set; }

    [Header("Market Window")]
    [SerializeField] private GameObject marketWindow;
    [SerializeField] private Button closeButton;

    [Header("Resource Trading")]
    [SerializeField] private Transform resourceListParent;
    [SerializeField] private GameObject resourceItemPrefab;

    [Header("Player Resources Display")]
    [SerializeField] private TextMeshProUGUI playerGoldText;
    [SerializeField] private TextMeshProUGUI playerFoodText;
    [SerializeField] private TextMeshProUGUI playerWoodText;
    [SerializeField] private TextMeshProUGUI playerStoneText;
    [SerializeField] private TextMeshProUGUI playerIronText;
    [SerializeField] private TextMeshProUGUI playerGemsText;

    [Header("Feedback")]
    [SerializeField] private TextMeshProUGUI feedbackText;

    private int currentPlayerId = 0;
    private List<GameObject> resourceItems = new List<GameObject>();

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

    private void Start()
    {
        // Fix Market Window Scaling
        if (marketWindow != null)
        {
            RectTransform rect = marketWindow.GetComponent<RectTransform>();
            if (rect != null)
            {
                // Set a fixed size that fits the content well
                // Using a fixed size ensures the background image aspect ratio is preserved
                // and prevents it from stretching too wide on ultrawide screens.
                // CanvasScaler will handle scaling this up/down for different resolutions.
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(1000, 700);
                rect.anchoredPosition = Vector2.zero;
            }
            marketWindow.SetActive(false);
        }

        // Set up button listeners
        if (closeButton != null)
            closeButton.onClick.AddListener(CloseMarket);

        // Subscribe to resource changes
        if (ResourceManager.Instance != null)
        {
            ResourceManager.Instance.OnResourceChanged += OnResourceChanged;
        }
    }

    private void OnDestroy()
    {
        // Unsubscribe from events
        if (ResourceManager.Instance != null)
        {
            ResourceManager.Instance.OnResourceChanged -= OnResourceChanged;
        }
    }

    public void OpenMarket()
    {
        if (marketWindow != null)
        {
            marketWindow.SetActive(true);
            UpdatePlayerResources();
            CreateResourceItems();
        }
    }

    public void CloseMarket()
    {
        if (marketWindow != null)
        {
            marketWindow.SetActive(false);
            ClearResourceItems();
        }
    }

    public void SetCurrentPlayer(int playerId)
    {
        currentPlayerId = playerId;
        if (marketWindow != null && marketWindow.activeInHierarchy)
        {
            UpdatePlayerResources();
            CreateResourceItems();
        }
    }

    private void UpdatePlayerResources()
    {
        if (ResourceManager.Instance == null) return;

        // Update all resource displays
        UpdateResourceText(playerGoldText, ResourceType.Gold);
        UpdateResourceText(playerFoodText, ResourceType.Food);
        UpdateResourceText(playerWoodText, ResourceType.Wood);
        UpdateResourceText(playerStoneText, ResourceType.Stone);
        UpdateResourceText(playerIronText, ResourceType.Iron);
        UpdateResourceText(playerGemsText, ResourceType.Gems);
    }

    private void UpdateResourceText(TextMeshProUGUI textComponent, ResourceType resourceType)
    {
        if (textComponent != null && ResourceManager.Instance != null)
        {
            float amount = ResourceManager.Instance.GetPlayerResource(currentPlayerId, resourceType);
            textComponent.text = $"{resourceType}: {Mathf.RoundToInt(amount)}";
        }
    }

    private void CreateResourceItems()
    {
        ClearResourceItems();

        Debug.Log($"[MarketUI] CreateResourceItems called");
        Debug.Log($"[MarketUI] MarketManager.Instance: {MarketManager.Instance != null}");
        Debug.Log($"[MarketUI] resourceListParent: {resourceListParent != null}");
        Debug.Log($"[MarketUI] resourceItemPrefab: {resourceItemPrefab != null}");

        if (MarketManager.Instance == null || resourceListParent == null || resourceItemPrefab == null)
        {
            Debug.LogError("[MarketUI] Missing required components for CreateResourceItems!");
            return;
        }

        var tradeableResources = MarketManager.Instance.GetTradeableResources();
        Debug.Log($"[MarketUI] Tradeable resources count: {tradeableResources.Count}");

        foreach (var resourceType in tradeableResources)
        {
            Debug.Log($"[MarketUI] Creating item for resource: {resourceType}");
            GameObject item = Instantiate(resourceItemPrefab, resourceListParent);
            SetupResourceItem(item, resourceType);
            resourceItems.Add(item);
        }
        
        Debug.Log($"[MarketUI] Created {resourceItems.Count} resource items");
    }

    private void SetupResourceItem(GameObject item, ResourceType resourceType)
    {
        Debug.Log($"[MarketUI] SetupResourceItem for {resourceType}");
        
        // Get components from the prefab
        TextMeshProUGUI resourceNameText = item.transform.Find("ResourceName")?.GetComponent<TextMeshProUGUI>();
        TextMeshProUGUI buyPriceText = item.transform.Find("BuyPrice")?.GetComponent<TextMeshProUGUI>();
        TextMeshProUGUI sellPriceText = item.transform.Find("SellPrice")?.GetComponent<TextMeshProUGUI>();
        TextMeshProUGUI playerAmountText = item.transform.Find("PlayerAmount")?.GetComponent<TextMeshProUGUI>();
        Button buyButton = item.transform.Find("BuyButton")?.GetComponent<Button>();
        Button sellButton = item.transform.Find("SellButton")?.GetComponent<Button>();

        Debug.Log($"[MarketUI] Found components - ResourceName: {resourceNameText != null}, BuyPrice: {buyPriceText != null}, SellPrice: {sellPriceText != null}, PlayerAmount: {playerAmountText != null}, BuyButton: {buyButton != null}, SellButton: {sellButton != null}");

        if (resourceNameText != null)
            resourceNameText.text = resourceType.ToString();
        else
            Debug.LogWarning($"[MarketUI] ResourceName component not found in prefab for {resourceType}");

        if (buyPriceText != null)
        {
            float buyPrice = MarketManager.Instance.GetBuyPricePerUnit(resourceType);
            buyPriceText.text = $"Buy: {buyPrice:F1} Gold";
        }

        if (sellPriceText != null)
        {
            float sellPrice = MarketManager.Instance.GetSellPricePerUnit(resourceType);
            sellPriceText.text = $"Sell: {sellPrice:F1} Gold";
        }

        if (playerAmountText != null && ResourceManager.Instance != null)
        {
            float amount = ResourceManager.Instance.GetPlayerResource(currentPlayerId, resourceType);
            playerAmountText.text = $"Own: {Mathf.RoundToInt(amount)}";
        }

        // Set up buy button
        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() => BuyResource(resourceType, 1));
        }

        // Set up sell button
        if (sellButton != null)
        {
            sellButton.onClick.RemoveAllListeners();
            sellButton.onClick.AddListener(() => SellResource(resourceType, 1));
        }
    }

    private void BuyResource(ResourceType resourceType, int amount)
    {
        if (MarketManager.Instance == null) return;

        bool success = MarketManager.Instance.BuyResource(currentPlayerId, resourceType, amount);
        if (success)
        {
            ShowFeedback($"Bought {amount} {resourceType}!");
            UpdatePlayerResources();
            RefreshResourceItems();
        }
        else
        {
            ShowFeedback("Not enough gold!");
        }
    }

    private void SellResource(ResourceType resourceType, int amount)
    {
        if (MarketManager.Instance == null) return;

        bool success = MarketManager.Instance.SellResource(currentPlayerId, resourceType, amount);
        if (success)
        {
            ShowFeedback($"Sold {amount} {resourceType}!");
            UpdatePlayerResources();
            RefreshResourceItems();
        }
        else
        {
            ShowFeedback("Not enough resources!");
        }
    }

    private void RefreshResourceItems()
    {
        // Update player amounts in existing items
        for (int i = 0; i < resourceItems.Count; i++)
        {
            if (resourceItems[i] != null)
            {
                var tradeableResources = MarketManager.Instance.GetTradeableResources();
                if (i < tradeableResources.Count)
                {
                    var resourceType = tradeableResources[i];
                    var playerAmountText = resourceItems[i].transform.Find("PlayerAmount")?.GetComponent<TextMeshProUGUI>();
                    if (playerAmountText != null && ResourceManager.Instance != null)
                    {
                        float amount = ResourceManager.Instance.GetPlayerResource(currentPlayerId, resourceType);
                        playerAmountText.text = $"Own: {Mathf.RoundToInt(amount)}";
                    }
                }
            }
        }
    }

    private void ClearResourceItems()
    {
        foreach (var item in resourceItems)
        {
            if (item != null)
                Destroy(item);
        }
        resourceItems.Clear();
    }

    private void ShowFeedback(string message)
    {
        if (feedbackText != null)
        {
            feedbackText.text = message;
            feedbackText.gameObject.SetActive(true);
            CancelInvoke(nameof(HideFeedback));
            Invoke(nameof(HideFeedback), 2f);
        }
    }

    private void HideFeedback()
    {
        if (feedbackText != null)
        {
            feedbackText.gameObject.SetActive(false);
        }
    }

    private void OnResourceChanged(int playerId, ResourceType resourceType, float amount)
    {
        if (playerId == currentPlayerId && marketWindow != null && marketWindow.activeInHierarchy)
        {
            UpdatePlayerResources();
            RefreshResourceItems();
        }
    }
}
