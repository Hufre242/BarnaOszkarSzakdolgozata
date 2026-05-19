using UnityEngine;
using System;
using System.Collections.Generic;

public class TurnManager : MonoBehaviour
{
    public static TurnManager Instance { get; private set; }

    public event Action OnTurnStart;
    public event Action OnTurnEnd;
    public event Action OnGameStart;
    public event Action OnGameEnd;

    [SerializeField] private int maxTurns = 100;
    [SerializeField] private float turnDelay = 1f; // Delay between turns in seconds

    private int currentTurn = 0;
    private bool isPlayerTurn = true;
    private bool isGameActive = false;
    private List<ITurnBased> turnBasedSystems = new List<ITurnBased>();
    private List<int> aiPlayerQueue = new List<int>(); // Sorban az AI játékosok
    private int currentAIPlayerIndex = 0; // Jelenlegi AI játékos indexe
    private bool isProcessingAITurns = false; // Flag hogy AI turn folyamatban van-e

    private void Awake()
    {
        Debug.Log("TurnManager: Awake called!");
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
        // Register systems that need to be updated each turn
        RegisterTurnBasedSystem(ResourceManager.Instance);
        if (TerritoryManager.Instance != null)
        {
            RegisterTurnBasedSystem(TerritoryManager.Instance);
        }
    }

    public void StartGame(int startTurn = 1)
    {
        Debug.Log($"TurnManager: StartGame called with startTurn {startTurn}!");
        currentTurn = startTurn;
        isGameActive = true;
        isPlayerTurn = true;
        OnGameStart?.Invoke();
        StartPlayerTurn();
    }

    public void EndGame(bool isVictory)
    {
        Debug.Log("TurnManager: EndGame called!");
        isGameActive = false;
        OnGameEnd?.Invoke();
        UIManager.Instance.ShowGameOver(isVictory);
    }

    public void StartPlayerTurn()
    {
        Debug.Log("TurnManager: StartPlayerTurn called!");
        if (!isGameActive) return;

        isPlayerTurn = true;
        // Notify turn-based systems
        foreach (var sys in turnBasedSystems)
        {
            try { sys.OnTurnStart(); } catch (Exception e) { Debug.LogError($"OnTurnStart error: {e.Message}"); }
        }
        // Reset unit movement for player units
        UnitManager.Instance.StartTurn(1);
        OnTurnStart?.Invoke();
        Debug.Log($"TurnManager: Starting Player Turn {currentTurn}");
    }

    public void EndPlayerTurn()
    {
        Debug.Log("TurnManager: EndPlayerTurn called!");
        if (!isGameActive) return;

        // Turn end for systems (e.g., resource generation)
        foreach (var sys in turnBasedSystems)
        {
            try { sys.OnTurnEnd(); } catch (Exception e) { Debug.LogError($"OnTurnEnd error: {e.Message}"); }
        }

        // Advance unit production after resources are generated
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        foreach (var cell in allCells)
        {
            if (cell.hasCity && cell.cityOwnerID == 1 && cell.IsProducingUnit())
            {
                Debug.Log($"Advancing unit production for city at {cell.gridPosition}");
                cell.AdvanceUnitProduction();
            }
        }

        isPlayerTurn = false;
        OnTurnEnd?.Invoke();
        Debug.Log($"TurnManager: Ending Player Turn {currentTurn}");

        // Készítsük elő az AI játékosok sorát
        PrepareAIPlayerQueue();
        
        // Kezdjük az AI turn folyamatot
        isProcessingAITurns = true;
        currentAIPlayerIndex = 0;
        
        // Start first AI turn after a short delay
        Invoke(nameof(StartNextAITurn), turnDelay);
    }
    
    private void PrepareAIPlayerQueue()
    {
        aiPlayerQueue.Clear();
        var allAIPlayers = GetAllAIPlayers();
        aiPlayerQueue.AddRange(allAIPlayers);
        aiPlayerQueue.Sort(); // Rendezzük sorrendbe (2, 3, 4, stb.)
        Debug.Log($"TurnManager: Prepared AI player queue with {aiPlayerQueue.Count} players: {string.Join(", ", aiPlayerQueue)}");
    }

    /// <summary>
    /// Következő AI játékos turn-jének kezdete (sorban végiglépkedünk)
    /// </summary>
    private void StartNextAITurn()
    {
        if (!isGameActive || !isProcessingAITurns) return;
        
        // Ellenőrizzük, hogy van-e még AI játékos
        if (currentAIPlayerIndex >= aiPlayerQueue.Count)
        {
            // Minden AI befejezte a turn-jét, lépjünk tovább
            EndAllAITurns();
            return;
        }
        
        int currentAIPlayerId = aiPlayerQueue[currentAIPlayerIndex];
        Debug.Log($"TurnManager: Starting AI Turn for player {currentAIPlayerId} (Turn {currentTurn}, AI {currentAIPlayerIndex + 1}/{aiPlayerQueue.Count})");
        
        // Reset unit movement points csak ennek az AI játékosnak
        UnitManager.Instance.StartTurn(currentAIPlayerId);
        
        // Execute AI turn for this specific player
        if (AIDecisionTree.Instance != null)
        {
            // Végrehajtjuk csak ennek az AI játékosnak a turn-jét
            AIDecisionTree.Instance.ExecuteAITurnForPlayer(currentAIPlayerId);
        }
        else
        {
            Debug.LogWarning("AIDecisionTree not found! Falling back to simple AI.");
            // Fallback to simple AI if decision tree is not available
            TryAIMovesForPlayer(currentAIPlayerId);
        }
        
        // Advance unit production for this AI player's cities
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        foreach (var cell in allCells)
        {
            if (cell.hasCity && cell.cityOwnerID == currentAIPlayerId && cell.IsProducingUnit())
            {
                Debug.Log($"Advancing unit production for AI {currentAIPlayerId} city at {cell.gridPosition}");
                cell.AdvanceUnitProduction();
            }
        }
        
        // Várunk egy kicsit, majd továbblépünk a következő AI játékoshoz
        currentAIPlayerIndex++;
        Invoke(nameof(StartNextAITurn), turnDelay);
    }
    
    /// <summary>
    /// Amikor minden AI befejezte a turn-jét
    /// </summary>
    private void EndAllAITurns()
    {
        Debug.Log("TurnManager: All AI turns completed!");
        isProcessingAITurns = false;
        currentAIPlayerIndex = 0;
        aiPlayerQueue.Clear();
        
        Debug.Log($"TurnManager: Ending AI Turn phase for Turn {currentTurn}");
        currentTurn++;
        Debug.Log($"TurnManager: Turn incremented to {currentTurn}");

        // Check for game end conditions
        if (currentTurn > maxTurns)
        {
            EndGame(false); // Game ends in defeat if max turns reached
            return;
        }

        // Start next player turn
        StartPlayerTurn();
    }
    
    /// <summary>
    /// Régi metódus - deprecated, de megtartjuk kompatibilitásért
    /// </summary>
    private void StartAITurn()
    {
        // Ez már nem használatos, de megtartjuk kompatibilitásért
        Debug.LogWarning("StartAITurn() called but should use StartNextAITurn() instead!");
    }

    private List<int> GetAllAIPlayers()
    {
        var aiPlayers = new List<int>();
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        
        foreach (var cell in allCells)
        {
            if (cell != null && cell.hasCity && cell.cityOwnerID > 1)
            {
                if (!aiPlayers.Contains(cell.cityOwnerID))
                {
                    aiPlayers.Add(cell.cityOwnerID);
                }
            }
        }

        // If no AI cities found, default to AI player 2
        if (aiPlayers.Count == 0)
        {
            aiPlayers.Add(2);
        }

        return aiPlayers;
    }

    // Fallback simple AI (kept for compatibility)
    private void TryAIMoves()
    {
        var unitManager = UnitManager.Instance;
        if (unitManager == null) return;
        var aiUnits = unitManager.GetUnitsForOwner(2); // Basic: only AI id 2
        if (aiUnits == null || aiUnits.Count == 0) return;

        // Find target: nearest player unit's position; fallback to player's city cell
        Vector3Int? playerCity = FindPlayerCityPosition();
        var playerUnits = unitManager.GetUnitsForOwner(1);

        foreach (var ai in aiUnits)
        {
            if (ai == null || ai.movementPoints <= 0) continue;
            Vector3Int target = ai.gridPosition;

            // Choose nearest player unit if any
            int bestDist = int.MaxValue;
            if (playerUnits != null)
            {
                foreach (var pu in playerUnits)
                {
                    int d = HexUtils.HexDistance(ai.gridPosition, pu.gridPosition);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        target = pu.gridPosition;
                    }
                }
            }

            // Otherwise use player city
            if (bestDist == int.MaxValue && playerCity.HasValue)
            {
                target = playerCity.Value;
            }

            // Move one step closer if a neighbor reduces distance
            var grid = FindFirstObjectByType<HexGrid>();
            if (grid == null) continue;
            var currentCell = grid.GetCell(ai.gridPosition);
            if (currentCell == null) continue;

            HexCell bestStep = null;
            int bestStepDist = HexUtils.HexDistance(ai.gridPosition, target);
            for (int i = 0; i < 6; i++)
            {
                var n = currentCell.neighbors[i];
                if (n == null) continue;
                if (n.terrainType == HexCell.TerrainType.Water || n.terrainType == HexCell.TerrainType.Mountain) continue;
                int nd = HexUtils.HexDistance(n.gridPosition, target);
                if (nd < bestStepDist)
                {
                    bestStepDist = nd;
                    bestStep = n;
                }
            }

            if (bestStep != null)
            {
                // If enemy unit on bestStep, initiate combat
                var occ = UnitManager.Instance.GetUnitAtPosition(bestStep.gridPosition);
                if (occ != null && occ.ownerId != ai.ownerId)
                {
                    CombatManager.Instance.AutoResolveCombat(ai, occ);
                }
                else if (occ == null)
                {
                    ai.gridPosition = bestStep.gridPosition;
                    ai.transform.position = bestStep.transform.position + new Vector3(0, 0.2f, 0);
                    ai.movementPoints = Mathf.Max(0, ai.movementPoints - 1);
                }
                // If friendly occupied, do nothing this step
            }
        }
    }

    private Vector3Int? FindPlayerCityPosition()
    {
        var cells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        foreach (var c in cells)
        {
            if (c.hasCity && c.cityOwnerID == 1)
                return c.gridPosition;
        }
        return null;
    }

    /// <summary>
    /// Régi metódus - deprecated, de megtartjuk kompatibilitásért
    /// </summary>
    private void EndAITurn()
    {
        // Ez már nem használatos, mert a StartNextAITurn() automatikusan kezeli
        Debug.LogWarning("EndAITurn() called but should use EndAllAITurns() instead!");
    }
    
    /// <summary>
    /// Fallback AI mozgatás egy specifikus játékosnak
    /// </summary>
    private void TryAIMovesForPlayer(int playerId)
    {
        var unitManager = UnitManager.Instance;
        if (unitManager == null) return;
        var aiUnits = unitManager.GetUnitsForOwner(playerId);
        if (aiUnits == null || aiUnits.Count == 0) return;

        // Find target: nearest player unit's position; fallback to player's city cell
        Vector3Int? playerCity = FindPlayerCityPosition();
        var playerUnits = unitManager.GetUnitsForOwner(1);

        foreach (var ai in aiUnits)
        {
            if (ai == null || ai.movementPoints <= 0) continue;
            Vector3Int target = ai.gridPosition;

            // Choose nearest player unit if any
            int bestDist = int.MaxValue;
            if (playerUnits != null)
            {
                foreach (var pu in playerUnits)
                {
                    int d = HexUtils.HexDistance(ai.gridPosition, pu.gridPosition);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        target = pu.gridPosition;
                    }
                }
            }

            // Otherwise use player city
            if (bestDist == int.MaxValue && playerCity.HasValue)
            {
                target = playerCity.Value;
            }

            // Move one step closer if a neighbor reduces distance
            var grid = FindFirstObjectByType<HexGrid>();
            if (grid == null) continue;
            var currentCell = grid.GetCell(ai.gridPosition);
            if (currentCell == null) continue;

            HexCell bestStep = null;
            int bestStepDist = HexUtils.HexDistance(ai.gridPosition, target);
            for (int i = 0; i < 6; i++)
            {
                var n = currentCell.neighbors[i];
                if (n == null) continue;
                if (n.terrainType == HexCell.TerrainType.Water || n.terrainType == HexCell.TerrainType.Mountain) continue;
                int nd = HexUtils.HexDistance(n.gridPosition, target);
                if (nd < bestStepDist)
                {
                    bestStepDist = nd;
                    bestStep = n;
                }
            }

            if (bestStep != null)
            {
                // If enemy unit on bestStep, initiate combat
                var occ = UnitManager.Instance.GetUnitAtPosition(bestStep.gridPosition);
                if (occ != null && occ.ownerId != ai.ownerId)
                {
                    CombatManager.Instance.AutoResolveCombat(ai, occ);
                }
                else if (occ == null)
                {
                    ai.gridPosition = bestStep.gridPosition;
                    ai.transform.position = bestStep.transform.position + new Vector3(0, 0.2f, 0);
                    ai.movementPoints = Mathf.Max(0, ai.movementPoints - 1);
                }
                // If friendly occupied, do nothing this step
            }
        }
    }

    public void RegisterTurnBasedSystem(ITurnBased system)
    {
        if (!turnBasedSystems.Contains(system))
        {
            turnBasedSystems.Add(system);
        }
    }

    public void UnregisterTurnBasedSystem(ITurnBased system)
    {
        turnBasedSystems.Remove(system);
    }

    public int GetCurrentTurn()
    {
        return currentTurn;
    }

    public bool IsPlayerTurn()
    {
        return isPlayerTurn;
    }

    public bool IsGameActive()
    {
        return isGameActive;
    }

    public void ExportTurnStateToSaveData(SaveGameData data)
    {
        data.currentTurn = currentTurn;
        data.maxTurns = maxTurns;
        data.isPlayerTurn = isPlayerTurn;
    }

    public void ImportTurnStateFromSaveData(SaveGameData data)
    {
        currentTurn = data.currentTurn;
        maxTurns = data.maxTurns;
        isPlayerTurn = data.isPlayerTurn;
    }
} 