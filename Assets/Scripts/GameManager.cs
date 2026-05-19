using UnityEngine;
using System.Collections;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    private ResourceManager resourceManager;
    private TurnManager turnManager;
    private UIManager uiManager;
    private TerritoryManager territoryManager;
    private SaveGameManager saveGameManager;
    private UnitManager unitManager;
    private CombatManager combatManager;
    private FogOfWarManager fogOfWarManager;

    public GameObject unitManagerPrefab; // Assign this in the Inspector

    private void Awake()
    {
        Debug.Log("GameManager: Awake called!");
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        // Ensure all managers exist
        if (ResourceManager.Instance == null)
        {
            GameObject resourceManagerObj = new GameObject("ResourceManager");
            resourceManagerObj.AddComponent<ResourceManager>();
        }

        if (TurnManager.Instance == null)
        {
            GameObject turnManagerObj = new GameObject("TurnManager");
            turnManagerObj.AddComponent<TurnManager>();
        }

        if (UIManager.Instance == null)
        {
            GameObject uiManagerObj = new GameObject("UIManager");
            uiManagerObj.AddComponent<UIManager>();
        }

        if (TerritoryManager.Instance == null)
        {
            GameObject territoryManagerObj = new GameObject("TerritoryManager");
            var tm = territoryManagerObj.AddComponent<TerritoryManager>();
            tm.buildingMaterial = Resources.Load<Material>("BuildingMaterial");
        }

        if (SaveGameManager.Instance == null)
        {
            GameObject saveGameManagerObj = new GameObject("SaveGameManager");
            saveGameManagerObj.AddComponent<SaveGameManager>();
        }

        if (UnitManager.Instance == null)
        {
            if (unitManagerPrefab != null)
            {
                Instantiate(unitManagerPrefab);
            }
            else
            {
                Debug.LogError("UnitManager prefab not assigned in GameManager!");
            }
        }

        if (CombatManager.Instance == null)
        {
            GameObject combatManagerObj = new GameObject("CombatManager");
            combatManagerObj.AddComponent<CombatManager>();
        }

        if (FogOfWarManager.Instance == null)
        {
            GameObject fogOfWarManagerObj = new GameObject("FogOfWarManager");
            fogOfWarManagerObj.AddComponent<FogOfWarManager>();
        }

        if (AIDecisionTree.Instance == null)
        {
            GameObject aiDecisionTreeObj = new GameObject("AIDecisionTree");
            aiDecisionTreeObj.AddComponent<AIDecisionTree>();
        }
    }

    private void Start()
    {
        Debug.Log("GameManager: Start called");
        
        // Get references to all managers
        resourceManager = ResourceManager.Instance;
        turnManager = TurnManager.Instance;
        uiManager = UIManager.Instance;
        territoryManager = TerritoryManager.Instance;
        saveGameManager = SaveGameManager.Instance;
        unitManager = UnitManager.Instance;
        combatManager = CombatManager.Instance;
        fogOfWarManager = FogOfWarManager.Instance;

        // Verify all managers are present
        if (resourceManager == null || turnManager == null || uiManager == null || 
            territoryManager == null || saveGameManager == null || unitManager == null || 
            combatManager == null || fogOfWarManager == null)
        {
            Debug.LogError("One or more managers are missing! Please check the scene setup.");
            return;
        }

        // Check if we should load a saved game
        string loadGameName = PlayerPrefs.GetString("LoadGameOnStart", "");
        if (!string.IsNullOrEmpty(loadGameName))
        {
            Debug.Log($"GameManager: Loading saved game: {loadGameName}");
            PlayerPrefs.DeleteKey("LoadGameOnStart"); // Clear the flag
            
            // Wait for grid generation before loading
            if (HexGrid.Instance != null)
            {
                if (HexGrid.Instance.IsGridGenerated)
                {
                    Debug.Log("GameManager: Grid already generated, loading game immediately.");
                    LoadGame(loadGameName);
                }
                else
                {
                    Debug.Log("GameManager: Waiting for grid generation to load game...");
                    HexGrid.Instance.OnGridGenerationComplete += () => LoadGame(loadGameName);
                }
            }
            else
            {
                Debug.LogError("HexGrid instance not found! Cannot load game.");
            }
        }
        else
        {
            // Start new game automatically (for backward compatibility)
            // Wait for grid generation to complete before starting the game
            if (HexGrid.Instance != null)
            {
                Debug.Log("GameManager: Waiting for grid generation...");
                HexGrid.Instance.OnGridGenerationComplete += StartNewGame;
            }
            else
            {
                Debug.LogError("HexGrid instance not found! Cannot start game.");
            }
        }
    }
    
    private System.Collections.IEnumerator LoadGameAfterDelay(string saveName)
    {
        // Wait a frame to ensure all systems are initialized
        yield return null;
        LoadGame(saveName);
    }
    
    /// <summary>
    /// Starts a new game - called from StartScreenManager or automatically
    /// </summary>
    public void StartNewGame()
    {
        Debug.Log("GameManager: Starting new game");
        
        // Initialize players
        resourceManager.InitializePlayer(1, false); // Human player (ID 1)
        
        // Initialize all possible AI players (IDs 2-10) to ensure they have resources
        // The actual number of AI cities is determined by HexGrid.numberOfAIPlayers
        for (int aiId = 2; aiId <= 10; aiId++)
        {
            resourceManager.InitializePlayer(aiId, true);
            Debug.Log($"GameManager: Initialized AI player {aiId}");
        }

        Debug.Log("GameManager: Players initialized, starting game");
        
        // Start the game
        turnManager.StartGame();
        
        Debug.Log("GameManager: Game started");
    }

    public void OnTurnEnd()
    {
        // Generate resources for the new turn
        if (resourceManager != null)
        {
            resourceManager.OnTurnEnd();
        }
    }

    public void SaveGame(string saveName)
    {
        if (saveGameManager != null)
        {
            var saveData = new SaveGameData();
            turnManager.ExportTurnStateToSaveData(saveData);
            saveData.players = resourceManager.ExportPlayersToSaveData();
            saveData.units = unitManager.ExportUnitsToSaveData();
            saveData.fogStates = fogOfWarManager.ExportFogStates();
            saveGameManager.SaveGame(saveName, saveData);
        }
    }

    public void LoadGame(string saveName)
    {
        if (saveGameManager != null)
        {
            var saveData = saveGameManager.LoadGame(saveName);
            if (saveData != null)
            {
                // Initialize players first (in case they don't exist)
                resourceManager.InitializePlayer(1, false);
                for (int aiId = 2; aiId <= 10; aiId++)
                {
                    resourceManager.InitializePlayer(aiId, true);
                }
                
                // Import save data
                turnManager.ImportTurnStateFromSaveData(saveData);
                resourceManager.ImportPlayersFromSaveData(saveData.players);
                unitManager.ImportUnitsFromSaveData(saveData.units);
                fogOfWarManager.ImportFogStates(saveData.fogStates);
                
                // Restart the game with loaded state
                turnManager.StartGame(turnManager.GetCurrentTurn());
                
                Debug.Log($"GameManager: Game loaded from {saveName}");
            }
            else
            {
                Debug.LogError($"GameManager: Failed to load game {saveName}, starting new game instead");
                StartNewGame();
            }
        }
    }

    public void OnCityChanged()
    {
        // Only check conditions if the game has actually started (TurnManager is active)
        if (TurnManager.Instance != null && TurnManager.Instance.GetCurrentTurn() > 0)
        {
            CheckWinLossConditions();
        }
    }

    private void CheckWinLossConditions()
    {
        if (HexGrid.Instance == null) return;

        int playerCityCount = HexGrid.Instance.GetCityCount(1); // Player ID is 1
        int totalCityCount = HexGrid.Instance.GetTotalCityCount();
        
        // Loss Condition: Player has 0 cities
        if (playerCityCount == 0)
        {
            GameOver(false);
            return;
        }

        // Win Condition: Player owns all cities (or AI has 0 cities, assuming total > 0)
        // If there are no other cities owned by anyone else (AI IDs > 1)
        bool aiHasCities = false;
        for (int i = 2; i <= 10; i++)
        {
            if (HexGrid.Instance.GetCityCount(i) > 0)
            {
                aiHasCities = true;
                break;
            }
        }

        if (!aiHasCities && totalCityCount > 0)
        {
            GameOver(true);
        }
    }

    private void GameOver(bool isWin)
    {
        Debug.Log($"Game Over! Win: {isWin}");
        
        if (EndScreenManager.Instance != null)
        {
            if (isWin)
            {
                EndScreenManager.Instance.ShowWin();
            }
            else
            {
                EndScreenManager.Instance.ShowLoss();
            }
        }
        else
        {
            Debug.LogError("EndScreenManager instance not found!");
        }
    }
} 