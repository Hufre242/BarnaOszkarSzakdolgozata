using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GameEnums;
using System.Collections;
using System;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("UI Components")]
    [SerializeField] private ResourceUI resourceUI;
    [SerializeField] private CityUI cityUI;
    [SerializeField] private TileInfoUI tileInfoUI;
    [SerializeField] private Button endTurnButton;
    [SerializeField] private Button marketButton;
    [SerializeField] private Button buildCityButton;
    [SerializeField] private Button buildSawmillButton;
    [SerializeField] private Button buildFarmButton;
    [SerializeField] private Button buildMineButton;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private TextMeshProUGUI turnCounterText;
    [SerializeField] private TextMeshProUGUI gameOverText;
    
    private HexCell lastSelectedCell = null; // Utolsó kiválasztott cell nyomon követése

    private void Awake()
    {
        Debug.Log("UIManager: Awake called!");
        if (Instance == null)
        {
            Instance = this;
            // DontDestroyOnLoad(gameObject); // Removed to allow reset on scene reload
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (ResourceManager.Instance != null)
        {
            ResourceManager.Instance.OnResourceChanged += HandleResourceChanged;
        }

        // Wait for TurnManager to be initialized
        StartCoroutine(WaitForTurnManager());
    }

    private System.Collections.IEnumerator WaitForTurnManager()
    {
        while (TurnManager.Instance == null)
        {
            yield return null;
        }

        // Now that TurnManager exists, set up the event handlers
        TurnManager.Instance.OnTurnStart += HandleTurnStart;
        TurnManager.Instance.OnTurnEnd += HandleTurnEnd;
        TurnManager.Instance.OnGameStart += HandleGameStart;
        TurnManager.Instance.OnGameEnd += HandleGameEnd;

        if (endTurnButton != null)
        {
            endTurnButton.onClick.RemoveAllListeners();
            endTurnButton.onClick.AddListener(OnEndTurnButtonClicked);
        }
        else
        {
            Debug.LogWarning("UIManager: endTurnButton is null!");
        }

        if (marketButton != null)
        {
            marketButton.onClick.RemoveAllListeners();
            marketButton.onClick.AddListener(OnMarketButtonClicked);
        }
        else
        {
            Debug.LogWarning("UIManager: marketButton is null!");
        }

        // Wire builder action buttons to the click handler
        var clickHandler = FindAnyObjectByType<HexCellClickHandler>();
        if (clickHandler != null)
        {
            if (buildSawmillButton != null)
            {
                buildSawmillButton.onClick.RemoveAllListeners();
                buildSawmillButton.onClick.AddListener(clickHandler.TryBuildSawmillWithSelectedBuilder);
            }
            else
            {
                Debug.LogWarning("UIManager: buildSawmillButton is null!");
            }
            
            if (buildFarmButton != null)
            {
                buildFarmButton.onClick.RemoveAllListeners();
                buildFarmButton.onClick.AddListener(clickHandler.TryBuildFarmWithSelectedBuilder);
            }
            else
            {
                Debug.LogWarning("UIManager: buildFarmButton is null!");
            }
            
            if (buildMineButton != null)
            {
                buildMineButton.onClick.RemoveAllListeners();
                buildMineButton.onClick.AddListener(clickHandler.TryBuildMineWithSelectedBuilder);
            }
            else
            {
                Debug.LogWarning("UIManager: buildMineButton is null!");
            }
            
            if (buildCityButton != null)
            {
                buildCityButton.onClick.RemoveAllListeners();
                buildCityButton.onClick.AddListener(clickHandler.TryBuildCityWithSelectedSettler);
            }
            else
            {
                Debug.LogWarning("UIManager: buildCityButton is null!");
            }
        }
        else
        {
            Debug.LogWarning("HexCellClickHandler not found; build buttons will be disabled.");
            if (buildSawmillButton != null) buildSawmillButton.interactable = false;
            if (buildFarmButton != null) buildFarmButton.interactable = false;
            if (buildMineButton != null) buildMineButton.interactable = false;
            if (buildCityButton != null) buildCityButton.interactable = false;
        }

        UpdateTurnCounter();
        UpdateResourceDisplay();
    }

    private void OnDestroy()
    {
        if (ResourceManager.Instance != null)
        {
            ResourceManager.Instance.OnResourceChanged -= HandleResourceChanged;
        }

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnStart -= HandleTurnStart;
            TurnManager.Instance.OnTurnEnd -= HandleTurnEnd;
            TurnManager.Instance.OnGameStart -= HandleGameStart;
            TurnManager.Instance.OnGameEnd -= HandleGameEnd;
        }
    }

    private void HandleResourceChanged(int playerId, ResourceType resourceType, float amount)
    {
        if (playerId == 1) // Only update for human player
        {
            UpdateResourceDisplay();
        }
    }

    private void HandleTurnStart()
    {
        Debug.Log("[UIManager] HandleTurnStart called");
        UpdateTurnCounter();
        if (endTurnButton != null)
        {
            bool enable = TurnManager.Instance.IsPlayerTurn();
            Debug.Log($"[UIManager] HandleTurnStart: Setting EndTurnButton interactable to {enable}");
            endTurnButton.interactable = enable;
        }
    }

    private void HandleTurnEnd()
    {
        Debug.Log("[UIManager] HandleTurnEnd called");
        if (endTurnButton != null)
        {
            Debug.Log("[UIManager] HandleTurnEnd: Disabling EndTurnButton");
            endTurnButton.interactable = false;
        }
        // Compute per-turn deltas by diffing before/after if needed. Here, we refresh and then pass a computed delta map.
        if (resourceUI != null)
        {
            var types = (ResourceType[])System.Enum.GetValues(typeof(ResourceType));
            var deltas = new System.Collections.Generic.Dictionary<ResourceType, float>();
            // Take a snapshot after changes and compare to a pre-stored snapshot would be better;
            // for now, we just skip delta computation here since ResourceUI updates on change.
            resourceUI.ShowDeltas(deltas);
        }
    }

    private void HandleGameStart()
    {
        Debug.Log("[UIManager] HandleGameStart called");
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }
        if (endTurnButton != null)
        {
            endTurnButton.interactable = true;
        }
        UpdateTurnCounter();
    }

    private void HandleGameEnd()
    {
        Debug.Log("[UIManager] HandleGameEnd called");
        if (endTurnButton != null)
        {
            endTurnButton.interactable = false;
        }
    }

    public void UpdateResourceDisplay()
    {
        if (resourceUI != null)
        {
            resourceUI.UpdateResourceDisplay();
        }
    }

    public void ShowCityInfo(string cityName, int population, int production, int food, int gold, int culture, HexCell cityCell)
    {
        Debug.Log($"[UIManager] ShowCityInfo called - CityUI null? {cityUI == null}");
        if (cityUI != null)
        {
            cityUI.ShowCityInfo(cityName, population, production, food, gold, culture, cityCell);
        }
        else
        {
            Debug.LogError("[UIManager] CityUI reference is null!");
        }
    }

    public void HideCityInfo()
    {
        // Csak akkor rejtsük el, ha valóban látható volt
        if (cityUI != null && cityUI.gameObject.activeSelf)
        {
            cityUI.HideCityInfo();
        }
        // Frissítsük az utolsó kiválasztott cell-t
        lastSelectedCell = null;
    }

    private void UpdateTurnCounter()
    {
        if (turnCounterText != null && TurnManager.Instance != null)
        {
            int currentTurn = TurnManager.Instance.GetCurrentTurn();
            Debug.Log($"[UIManager] UpdateTurnCounter: Setting turn counter to {currentTurn}");
            turnCounterText.text = $"Turn: {currentTurn}";
        }
    }

    public void ShowGameOver(bool isVictory)
    {
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            if (gameOverText != null)
            {
                gameOverText.text = isVictory ? "Victory!" : "Defeat!";
            }
        }
    }

    public void OnEndTurnButtonClicked()
    {
        Debug.Log("End Turn button clicked!");
        
        // Close all open UI panels before ending turn
        CloseAllUIPanels();
        
        if (TurnManager.Instance != null && TurnManager.Instance.IsPlayerTurn())
        {
            TurnManager.Instance.EndPlayerTurn();
        }
    }

    /// <summary>
    /// Bezárja az összes nyitott UI panelt (város UI, tile info, market, stb.)
    /// </summary>
    public void CloseAllUIPanels()
    {
        Debug.Log("[UIManager] Closing all UI panels");
        
        // Close City UI
        HideCityInfo();
        
        // Close Tile Info UI
        if (tileInfoUI != null)
        {
            tileInfoUI.HideTileInfo();
        }
        
        // Close Market UI
        if (MarketUI.Instance != null)
        {
            MarketUI.Instance.CloseMarket();
        }
        
        // Hide build buttons
        SetBuildCityButtonVisible(false);
        SetBuildSawmillButtonVisible(false);
        SetBuildFarmButtonVisible(false);
        SetBuildMineButtonVisible(false);
    }

    public void OnMarketButtonClicked()
    {
        Debug.Log("Market button clicked!");
        if (MarketUI.Instance != null)
        {
            // Use player ID 1 (human player) for market access
            MarketUI.Instance.SetCurrentPlayer(1);
            MarketUI.Instance.OpenMarket();
        }
        else
        {
            Debug.LogError("MarketUI not found!");
        }
    }

    public void OnCellSelected(HexCell cell)
    {
        // Ellenőrizzük, hogy valóban változott-e a kiválasztás
        bool cellChanged = (lastSelectedCell != cell);
        bool wasCitySelected = (lastSelectedCell != null && lastSelectedCell.hasCity);
        bool isCitySelected = (cell != null && cell.hasCity);
        
        if (cell == null)
        {
            // Csak akkor rejtsük el, ha korábban valami volt kiválasztva
            if (wasCitySelected || cellChanged)
            {
                Debug.Log("[UIManager] Cell is null, hiding UI");
                HideCityInfo();
            }
            if (tileInfoUI != null)
            {
                tileInfoUI.HideTileInfo();
            }
            lastSelectedCell = null;
            return;
        }

        // Csak akkor frissítsük, ha valóban változott a kiválasztás
        if (!cellChanged && lastSelectedCell == cell)
        {
            // Ugyanaz a cell van kiválasztva, ne csináljunk semmit
            return;
        }

        Debug.Log($"[UIManager] Cell selected at ({cell.gridPosition.x}, {cell.gridPosition.z}) - HasCity: {cell.hasCity}");

        // Show tile information - csak felfedezett területekre
        if (tileInfoUI != null)
        {
            // Ellenőrizzük, hogy felfedezett-e a cella (fog of war)
            bool isExplored = true;
            if (FogOfWarManager.Instance != null)
            {
                isExplored = FogOfWarManager.Instance.IsCellExploredForPlayer(cell.gridPosition, 1); // Player ID = 1
            }
            
            if (isExplored)
            {
                tileInfoUI.ShowTileInfo(cell);
            }
            else
            {
                tileInfoUI.HideTileInfo();
            }
        }

        if (cell.hasCity)
        {
            // Csak saját városoknak mutatjuk a CityUI-t (player ID = 1)
            if (cell.cityOwnerID == 1)
            {
                Debug.Log("[UIManager] Showing city info for player city");
                // Populate with actual player resources for display
                int playerId = cell.cityOwnerID;
                int pop = cell.population != null ? cell.population.count : 1;
                // Show Production on the City panel (general manufacturing capacity)
                int production = Mathf.RoundToInt(ResourceManager.Instance != null ? ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Production) : 0);
                int food = Mathf.RoundToInt(ResourceManager.Instance != null ? ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Food) : 0);
                int gold = Mathf.RoundToInt(ResourceManager.Instance != null ? ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Gold) : 0);
                int culture = Mathf.RoundToInt(ResourceManager.Instance != null ? ResourceManager.Instance.GetPlayerResource(playerId, ResourceType.Culture) : 0);
                ShowCityInfo($"City ({cell.gridPosition.x},{cell.gridPosition.z})", pop, production, food, gold, culture, cell);
            }
            else
            {
                // AI város - ne mutassuk a CityUI-t
                Debug.Log($"[UIManager] AI city (Owner {cell.cityOwnerID}) selected - hiding city info");
                if (wasCitySelected)
                {
                    HideCityInfo();
                }
            }
        }
        else
        {
            // Csak akkor rejtsük el, ha korábban város volt kiválasztva
            if (wasCitySelected)
            {
                Debug.Log("[UIManager] No city on cell, hiding city info");
                HideCityInfo();
            }
        }
        
        // Frissítsük az utolsó kiválasztott cell-t
        lastSelectedCell = cell;
    }

    public void OnSaveGameButtonClicked(string saveName)
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SaveGame(saveName);
        }
    }

    public void OnLoadGameButtonClicked(string saveName)
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.LoadGame(saveName);
        }
    }

    // Show or hide the Build City button
    public void SetBuildCityButtonVisible(bool visible)
    {
        if (buildCityButton != null)
        {
            try
            {
                buildCityButton.gameObject.SetActive(visible);
                
                // Try to fix TextMeshPro font material issue if present
                var textComponents = buildCityButton.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
                foreach (var text in textComponents)
                {
                    if (text != null && text.font != null && text.fontSharedMaterial == null)
                    {
                        // Try to set default material if missing
                        try
                        {
                            if (text.font.material != null)
                            {
                                text.fontSharedMaterial = text.font.material;
                            }
                        }
                        catch
                        {
                            // Ignore font material errors - this is just a warning
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                // Log only if it's not a font material warning
                if (!e.Message.Contains("font") && !e.Message.Contains("material"))
                {
                    Debug.LogWarning($"Error setting Build City button visibility: {e.Message}");
                }
            }
        }
    }

    public void SetBuildSawmillButtonVisible(bool visible)
    {
        if (buildSawmillButton != null)
            buildSawmillButton.gameObject.SetActive(visible);
    }

    public void SetBuildFarmButtonVisible(bool visible)
    {
        if (buildFarmButton != null)
            buildFarmButton.gameObject.SetActive(visible);
    }

    public void SetBuildMineButtonVisible(bool visible)
    {
        if (buildMineButton != null)
            buildMineButton.gameObject.SetActive(visible);
    }
} 