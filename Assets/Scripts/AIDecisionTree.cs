using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System;
using GameEnums;
using Random = UnityEngine.Random;

/// <summary>
/// Döntési fa alapú AI rendszer a stratégiai játékhoz
/// </summary>
public class AIDecisionTree : MonoBehaviour
{
    public static AIDecisionTree Instance { get; private set; }

    [Header("AI Settings")]
    [SerializeField] private int maxDecisionsPerTurn = 100; // Limit decisions per turn to prevent freezing

    private HexGrid hexGrid;
    private ResourceManager resourceManager;
    private UnitManager unitManager;
    private TerritoryManager territoryManager;
    private CombatManager combatManager;
    
    // Log file for debugging
    private string logFilePath;
    private StreamWriter logWriter;
    private int decisionsMadeThisTurn = 0;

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
        hexGrid = FindFirstObjectByType<HexGrid>();
        resourceManager = ResourceManager.Instance;
        unitManager = UnitManager.Instance;
        territoryManager = TerritoryManager.Instance;
        combatManager = CombatManager.Instance;
        
        // Initialize log file
        string logDir = Path.Combine(Application.persistentDataPath, "Logs");
        if (!Directory.Exists(logDir))
        {
            Directory.CreateDirectory(logDir);
        }
        logFilePath = Path.Combine(logDir, $"AIDecisionTree_{DateTime.Now:yyyyMMdd_HHmmss}.log");
        logWriter = new StreamWriter(logFilePath, true);
        logWriter.WriteLine($"=== AI Decision Tree Log Started at {DateTime.Now} ===");
        logWriter.Flush();
        Debug.Log($"AIDecisionTree: Log file created at: {logFilePath}");
    }
    
    private void OnDestroy()
    {
        if (logWriter != null)
        {
            logWriter.WriteLine($"=== AI Decision Tree Log Ended at {DateTime.Now} ===");
            logWriter.Close();
            logWriter = null;
        }
    }
    
    private void WriteLog(string message)
    {
        if (logWriter != null)
        {
            logWriter.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {message}");
            logWriter.Flush();
        }
        Debug.Log(message);
    }

    /// <summary>
    /// Fő AI döntési folyamat egy játékos számára
    /// </summary>
    public void ExecuteAITurn(int playerId)
    {
        if (DebugSettings.VerboseLogs)
            Debug.Log($"AIDecisionTree: Starting AI turn for player {playerId}");

        // Reset decision counter for this turn
        decisionsMadeThisTurn = 0;

        // 1. Város akciók (prioritás: magas) - minden város saját döntéseket hoz
        ProcessCityActions(playerId);

        // 2. Egység akciók - minden város egységei saját stratégiát követnek
        ProcessUnitActions(playerId);

        if (DebugSettings.VerboseLogs)
            Debug.Log($"AIDecisionTree: Finished AI turn for player {playerId} (made {decisionsMadeThisTurn} decisions)");
    }
    
    /// <summary>
    /// Fő AI döntési folyamat egy specifikus játékos számára (turn-based)
    /// </summary>
    public void ExecuteAITurnForPlayer(int playerId)
    {
        Debug.Log($"AIDecisionTree: Starting AI turn for player {playerId}");

        // Reset decision counter for this turn
        decisionsMadeThisTurn = 0;

        // Keresünk minden várost ennek a játékosnak
        var playerCities = FindObjectsByType<HexCell>(FindObjectsSortMode.None)
            .Where(c => c != null && c.hasCity && c.cityOwnerID == playerId)
            .ToList();

        Debug.Log($"AIDecisionTree: Found {playerCities.Count} cities for player {playerId}");

        // Ellenőrizzük az unitokat is
        var playerUnits = unitManager.GetUnitsForOwner(playerId);
        Debug.Log($"AIDecisionTree: Found {playerUnits?.Count ?? 0} units for player {playerId}");

        // 1. Város-specifikus akciók - minden város saját döntéseket hoz
        foreach (var cityCell in playerCities)
        {
            if (cityCell == null || !cityCell.hasCity) continue;
            ProcessCitySpecificActions(cityCell, playerId);
        }

        // 2. Egység akciók - csak ennek a játékosnak az egységei
        // Fontos: még akkor is feldolgozzuk az unitokat, ha nincs város
        if (playerUnits != null && playerUnits.Count > 0)
        {
            ProcessUnitActionsForCityOwner(playerId, playerCities);
        }
        else
        {
            Debug.LogWarning($"AIDecisionTree: Player {playerId} has no units to process!");
        }

        Debug.Log($"AIDecisionTree: Finished AI turn for player {playerId} (made {decisionsMadeThisTurn} decisions)");
    }

    /// <summary>
    /// Fő AI döntési folyamat minden AI város számára (város-specifikus AI)
    /// </summary>
    public void ExecuteAITurnForAllCities()
    {
        if (DebugSettings.VerboseLogs)
            Debug.Log("AIDecisionTree: Starting AI turn for all cities");

        // Reset decision counter for this turn
        decisionsMadeThisTurn = 0;

        // Keresünk minden AI várost és mindegyiknek külön döntéseket hozunk
        var allCities = FindObjectsByType<HexCell>(FindObjectsSortMode.None)
            .Where(c => c != null && c.hasCity && c.cityOwnerID > 1) // AI városok (ID > 1)
            .ToList();

        // Csoportosítás város szerint (cityOwnerID alapján)
        var citiesByOwner = allCities.GroupBy(c => c.cityOwnerID).ToList();

        foreach (var cityGroup in citiesByOwner)
        {
            int cityOwnerId = cityGroup.Key;
            var cities = cityGroup.ToList();

            if (DebugSettings.VerboseLogs)
                Debug.Log($"AIDecisionTree: Processing {cities.Count} cities for owner {cityOwnerId}");

            // Minden város saját döntéseket hoz
            foreach (var cityCell in cities)
            {
                if (cityCell == null || !cityCell.hasCity) continue;

                // Város-specifikus döntések
                ProcessCitySpecificActions(cityCell, cityOwnerId);
            }

            // Egységek feldolgozása ezen városok tulajdonosának
            ProcessUnitActionsForCityOwner(cityOwnerId, cities);
        }

        if (DebugSettings.VerboseLogs)
            Debug.Log($"AIDecisionTree: Finished AI turn for all cities (made {decisionsMadeThisTurn} decisions)");
    }

    /// <summary>
    /// Város akciók feldolgozása
    /// </summary>
    private void ProcessCityActions(int playerId)
    {
        var aiCities = GetAllCitiesForPlayer(playerId);
        
        foreach (var cityCell in aiCities)
        {
            if (cityCell == null || !cityCell.hasCity) continue;

            // 1. Egység termelés döntés
            if (!cityCell.IsProducingUnit())
            {
                DecideUnitProduction(cityCell, playerId);
            }
            else
            {
                // Ha már termel, haladjunk a termeléssel
                cityCell.AdvanceUnitProduction();
            }

            // 2. Javítás építés döntés (ha van építő egység a területen)
            DecideImprovementBuilding(cityCell, playerId);
        }
    }

    /// <summary>
    /// Város-specifikus akciók feldolgozása (minden város saját AI-ja)
    /// </summary>
    private void ProcessCitySpecificActions(HexCell cityCell, int cityOwnerId)
    {
        if (cityCell == null || !cityCell.hasCity) return;

        // 1. Város gyógyítás döntés - ha nincs max életen és van elég kő, gyógyítsuk
        if (cityCell.cityCurrentHealth < cityCell.cityMaxHealth)
        {
            int stoneCost = 5; // Ugyanaz, mint a játékosnál
            int healAmount = 10;
            
            if (cityCell.CanHealCityWithStone(stoneCost))
            {
                if (cityCell.HealCityWithStone(stoneCost, healAmount))
                {
                    Debug.Log($"AI Player {cityOwnerId}: Healed city at {cityCell.gridPosition} using {stoneCost} stone. Health: {cityCell.cityCurrentHealth}/{cityCell.cityMaxHealth}");
                }
            }
        }

        // 2. Egység termelés döntés - város-specifikus stratégia
        if (!cityCell.IsProducingUnit())
        {
            DecideUnitProductionForCity(cityCell, cityOwnerId);
        }
        else
        {
            // Ha már termel, haladjunk a termeléssel
            cityCell.AdvanceUnitProduction();
        }

        // 3. Javítás építés döntés - város-specifikus prioritás
        DecideImprovementBuildingForCity(cityCell, cityOwnerId);
    }

    /// <summary>
    /// Egység akciók feldolgozása
    /// </summary>
    private void ProcessUnitActions(int playerId)
    {
        var aiUnits = unitManager.GetUnitsForOwner(playerId);
        if (aiUnits == null || aiUnits.Count == 0) return;

        // Rendezzük az egységeket prioritás szerint (Warrior > Builder > Settler > Scout)
        var sortedUnits = aiUnits.OrderByDescending(u => GetUnitPriority(u)).ToList();

        foreach (var unit in sortedUnits)
        {
            // Check decision limit to prevent freezing
            if (decisionsMadeThisTurn >= maxDecisionsPerTurn)
            {
                if (DebugSettings.VerboseLogs)
                    Debug.Log($"AIDecisionTree: Reached max decisions limit ({maxDecisionsPerTurn}), stopping unit processing");
                break;
            }

            if (unit == null || !unit.IsAlive()) continue;
            if (unit.movementPoints <= 0) continue;

            // Döntési fa: milyen akciót végezzen ez az egység?
            ExecuteUnitDecision(unit, playerId);
            decisionsMadeThisTurn++;
        }
    }

    /// <summary>
    /// Egység döntési fa végrehajtása
    /// </summary>
    private void ExecuteUnitDecision(Unit unit, int playerId)
    {
        if (unit == null || !unit.IsAlive()) return;

        // 1. Van-e támadható ellenség közelben? (legmagasabb prioritás)
        Unit enemyUnit = FindNearestEnemyUnit(unit, playerId, 3);
        if (enemyUnit != null && unit.CanAttack())
        {
            MoveAndAttack(unit, enemyUnit);
            return;
        }

        // 2. Van-e építhető város hely? (Settler esetén)
        if (unit.unitType == Unit.UnitType.Settler)
        {
            HexCell cityLocation = FindCityLocation(unit, playerId);
            if (cityLocation != null)
            {
                MoveAndBuildCity(unit, cityLocation);
                return;
            }
        }

        // 3. Van-e építhető javítás? (Builder esetén)
        if (unit.unitType == Unit.UnitType.Builder)
        {
            HexCell improvementLocation = FindImprovementLocation(unit, playerId);
            if (improvementLocation != null)
            {
                MoveAndBuildImprovement(unit, improvementLocation);
                return;
            }
        }

        // 4. Van-e felfedezendő terület? (Scout esetén)
        if (unit.unitType == Unit.UnitType.Scout)
        {
            HexCell explorationTarget = FindExplorationTarget(unit, playerId);
            if (explorationTarget != null)
            {
                MoveTowardsTarget(unit, explorationTarget);
                return;
            }
            
            // Ha nincs felfedezési cél, mozogjunk random irányba (scout mindig mozog)
            var currentCell = hexGrid.GetCell(unit.gridPosition);
            if (currentCell != null && currentCell.neighbors != null)
            {
                var availableNeighbors = currentCell.neighbors
                    .Where(n => n != null && 
                               n.terrainType != HexCell.TerrainType.Water &&
                               n.terrainType != HexCell.TerrainType.Mountain &&
                               unitManager.GetUnitAtPosition(n.gridPosition) == null)
                    .ToList();
                
                if (availableNeighbors.Count > 0)
                {
                    var randomNeighbor = availableNeighbors[Random.Range(0, availableNeighbors.Count)];
                    MoveTowardsTarget(unit, randomNeighbor);
                    return;
                }
            }
        }

        // 5. Mozgasd a cél felé (játékos város vagy egység)
        HexCell generalTarget = FindGeneralTarget(unit, playerId);
        if (generalTarget != null)
        {
            MoveTowardsTarget(unit, generalTarget);
        }
        else
        {
            // Ha nincs cél, próbáljuk meg egy saját várost találni
            var playerCities = GetAllCitiesForPlayer(playerId);
            if (playerCities.Count > 0)
            {
                var nearestCity = playerCities
                    .OrderBy(c => HexUtils.HexDistance(unit.gridPosition, c.gridPosition))
                    .FirstOrDefault();
                if (nearestCity != null)
                {
                    MoveTowardsTarget(unit, nearestCity);
                }
            }
        }
    }

    /// <summary>
    /// Döntés egység termelésről egy városban
    /// </summary>
    private void DecideUnitProduction(HexCell cityCell, int playerId)
    {
        if (cityCell == null || !cityCell.hasCity) return;

        // Prioritási sorrend: Scout prioritás, ha nincs felfedezett civilizáció
        bool hasDiscoveredEnemyCity = HasDiscoveredEnemyCity(playerId);
        Unit.UnitType[] unitPriorities;
        
        if (!hasDiscoveredEnemyCity)
        {
            // Ha nincs felfedezett civilizáció, Scout prioritás
            unitPriorities = new Unit.UnitType[] {
                Unit.UnitType.Scout,      // Először felfedezés
                Unit.UnitType.Builder,    // Közben építkezés
                Unit.UnitType.Settler,    // Expanzió
                Unit.UnitType.Warrior     // Csak ha felfedeztük az ellenséget
            };
        }
        else
        {
            // Ha már felfedeztük az ellenséget, Warrior prioritás
            unitPriorities = new Unit.UnitType[] {
                Unit.UnitType.Warrior,    // Támadás
                Unit.UnitType.Settler,    // Expanzió (max 2 új város)
                Unit.UnitType.Builder,    // Építkezés
                Unit.UnitType.Scout       // További felfedezés
            };
        }

        foreach (var unitType in unitPriorities)
        {
            if (resourceManager.CanAffordUnit(playerId, unitType))
            {
                cityCell.StartUnitProduction(unitType);
                if (DebugSettings.VerboseLogs)
                    Debug.Log($"AI Player {playerId}: Starting production of {unitType} in city at {cityCell.gridPosition}");
                return;
            }
        }
    }

    /// <summary>
    /// Döntés javítás építésről
    /// </summary>
    private void DecideImprovementBuilding(HexCell cityCell, int playerId)
    {
        // Keresünk egy építő egységet a város területén
        var territory = territoryManager.GetTerritoriesByOwner(playerId);
        var builders = unitManager.GetUnitsForOwner(playerId)
            .Where(u => u.unitType == Unit.UnitType.Builder && u.movementPoints > 0)
            .ToList();

        if (builders.Count == 0) return;

        // Keresünk építhető helyet a területen
        foreach (var cell in territory)
        {
            if (cell == null || cell.improvement != HexCell.ImprovementType.None) continue;
            
            // FONTOS: Ne építsünk városra!
            if (cell.hasCity) continue;

            // Prioritás: Farm > Sawmill > Mine
            HexCell.ImprovementType[] improvementPriorities = {
                HexCell.ImprovementType.Farm,
                HexCell.ImprovementType.Sawmill,
                HexCell.ImprovementType.Mine
            };

            foreach (var improvementType in improvementPriorities)
            {
                if (cell.CanBuildImprovement(improvementType))
                {
                    // Mozgassuk a legközelebbi építőt ide
                    Unit nearestBuilder = FindNearestUnitToCell(builders, cell);
                    if (nearestBuilder != null)
                    {
                        MoveAndBuildImprovement(nearestBuilder, cell);
                        return;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Legközelebbi ellenséges egység keresése (játékos ÉS más AI városok ellen is)
    /// Csak akkor adja vissza, ha az AI látja/felfedezte az ellenséget
    /// </summary>
    private Unit FindNearestEnemyUnit(Unit unit, int playerId, int maxRange)
    {
        var allUnits = FindObjectsByType<Unit>(FindObjectsSortMode.None);
        Unit nearestEnemy = null;
        int nearestDistance = int.MaxValue;

        foreach (var otherUnit in allUnits)
        {
            // Ellenség = bárki, aki nem ugyanaz az owner ID
            if (otherUnit == null || otherUnit.ownerId == playerId || !otherUnit.IsAlive()) continue;

            // Ellenőrizzük, hogy az AI látja-e az ellenséges egységet
            if (FogOfWarManager.Instance != null && 
                !FogOfWarManager.Instance.IsCellExploredForPlayer(otherUnit.gridPosition, playerId))
            {
                continue; // Nem látjuk, kihagyjuk
            }

            int distance = HexUtils.HexDistance(unit.gridPosition, otherUnit.gridPosition);
            if (distance <= maxRange && distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestEnemy = otherUnit;
            }
        }

        return nearestEnemy;
    }

    /// <summary>
    /// Legközelebbi ellenséges város keresése a saját város körül (területén)
    /// </summary>
    private HexCell FindNearestEnemyCityNearHomeCity(Unit unit, int playerId, HexCell homeCity)
    {
        if (unit == null || homeCity == null || !homeCity.hasCity) return null;
        
        // Lekérjük a saját város területét (2 hex sugarú kör)
        List<HexCell> homeTerritory = new List<HexCell>();
        homeTerritory.Add(homeCity);
        
        // Első kör: közvetlen szomszédok
        if (homeCity.neighbors != null)
        {
            foreach (var neighbor in homeCity.neighbors)
            {
                if (neighbor != null && !homeTerritory.Contains(neighbor))
                {
                    homeTerritory.Add(neighbor);
                }
            }
        }
        
        // Második kör: a szomszédok szomszédai
        foreach (var firstRingCell in homeTerritory.ToList())
        {
            if (firstRingCell.neighbors != null)
            {
                foreach (var secondRingNeighbor in firstRingCell.neighbors)
                {
                    if (secondRingNeighbor != null && !homeTerritory.Contains(secondRingNeighbor))
                    {
                        homeTerritory.Add(secondRingNeighbor);
                    }
                }
            }
        }
        
        // Keresünk ellenséges várost a területen vagy a terület közelében
        HexCell nearestEnemyCity = null;
        int nearestDistance = int.MaxValue;
        
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        foreach (var cell in allCells)
        {
            if (cell == null || !cell.hasCity) continue;
            if (cell.cityOwnerID == playerId || cell.cityOwnerID <= 0) continue; // Saját város vagy nincs tulaj
            
            // Ellenőrizzük, hogy felfedezett-e a város (fog of war)
            bool isCityDiscovered = false;
            if (FogOfWarManager.Instance != null)
            {
                isCityDiscovered = FogOfWarManager.Instance.IsCellExploredForPlayer(cell.gridPosition, playerId);
            }
            else
            {
                isCityDiscovered = true;
            }
            
            if (!isCityDiscovered) continue;
            
            // Kiszámoljuk a távolságot a saját várostól
            int distanceFromHome = HexUtils.HexDistance(homeCity.gridPosition, cell.gridPosition);
            
            // Nagyobb távolságban is keressük (nincs max korlát, de preferáljuk a közelebbit)
            if (distanceFromHome < nearestDistance)
            {
                nearestDistance = distanceFromHome;
                nearestEnemyCity = cell;
            }
        }
        
        return nearestEnemyCity;
    }

    /// <summary>
    /// Ellenséges egység keresése egy város területén
    /// </summary>
    private Unit FindEnemyUnitInCityTerritory(Unit unit, int playerId, HexCell cityCell)
    {
        if (unit == null || cityCell == null || !cityCell.hasCity) return null;
        
        // Lekérjük a város területét (2 hex sugarú kör a város körül)
        List<HexCell> territory = new List<HexCell>();
        
        // A város területe: maga a város + 2 hex sugarú kör
        territory.Add(cityCell);
        
        // Első kör: közvetlen szomszédok
        if (cityCell.neighbors != null)
        {
            foreach (var neighbor in cityCell.neighbors)
            {
                if (neighbor != null && !territory.Contains(neighbor))
                {
                    territory.Add(neighbor);
                }
            }
        }
        
        // Második kör: a szomszédok szomszédai
        foreach (var firstRingCell in territory.ToList())
        {
            if (firstRingCell.neighbors != null)
            {
                foreach (var secondRingNeighbor in firstRingCell.neighbors)
                {
                    if (secondRingNeighbor != null && !territory.Contains(secondRingNeighbor))
                    {
                        territory.Add(secondRingNeighbor);
                    }
                }
            }
        }
        
        // Keresünk ellenséges egységet a területen
        Unit nearestEnemy = null;
        int nearestDistance = int.MaxValue;
        
        var allUnits = FindObjectsByType<Unit>(FindObjectsSortMode.None);
        foreach (var otherUnit in allUnits)
        {
            if (otherUnit == null || otherUnit.ownerId == playerId || !otherUnit.IsAlive()) continue;
            
            // Ellenőrizzük, hogy a területen van-e
            bool isInTerritory = false;
            foreach (var territoryCell in territory)
            {
                if (territoryCell != null && otherUnit.gridPosition == territoryCell.gridPosition)
                {
                    isInTerritory = true;
                    break;
                }
            }
            
            if (!isInTerritory) continue;
            
            // Ellenőrizzük, hogy látjuk-e az ellenséget
            if (FogOfWarManager.Instance != null && 
                !FogOfWarManager.Instance.IsCellExploredForPlayer(otherUnit.gridPosition, playerId))
            {
                continue; // Nem látjuk, kihagyjuk
            }
            
            int distance = HexUtils.HexDistance(unit.gridPosition, otherUnit.gridPosition);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestEnemy = otherUnit;
            }
        }
        
        return nearestEnemy;
    }

    /// <summary>
    /// Legközelebbi ellenséges város keresése (játékos ÉS más AI városok ellen is)
    /// Csak akkor adja vissza, ha az AI látja/felfedezte az ellenséges várost
    /// </summary>
    private HexCell FindNearestEnemyCity(Unit unit, int playerId, int maxRange = 20)
    {
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        HexCell nearestEnemyCity = null;
        int nearestDistance = int.MaxValue;

        foreach (var cell in allCells)
        {
            if (cell == null || !cell.hasCity) continue;
            // Ellenséges város = bármely város, ami nem ugyanaz az owner ID
            if (cell.cityOwnerID == playerId || cell.cityOwnerID <= 0) continue;

            // WARRIOR AI: Tudja az összes város helyét, még akkor is, ha nem fedezték fel (cheat mode)
            // Ez biztosítja, hogy a warriorok mindig tudják, merre kell menniük

            int distance = HexUtils.HexDistance(unit.gridPosition, cell.gridPosition);
            if (maxRange <= 0 || distance <= maxRange)
            {
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestEnemyCity = cell;
                }
            }
        }

        return nearestEnemyCity;
    }
    
    /// <summary>
    /// Legközelebbi ellenséges város keresése (fog of war nélkül, AI cheat mode)
    /// </summary>
    private HexCell FindNearestEnemyCityAnywhere(Unit unit, int playerId)
    {
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        HexCell nearestEnemyCity = null;
        int nearestDistance = int.MaxValue;

        foreach (var cell in allCells)
        {
            if (cell == null || !cell.hasCity) continue;
            // Ellenséges város = bármely város, ami nem ugyanaz az owner ID
            if (cell.cityOwnerID == playerId || cell.cityOwnerID <= 0) continue;

            // AI tudja az összes város helyét (cheat mode)
            int distance = HexUtils.HexDistance(unit.gridPosition, cell.gridPosition);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestEnemyCity = cell;
            }
        }

        return nearestEnemyCity;
    }

    /// <summary>
    /// Város építési hely keresése
    /// </summary>
    private HexCell FindCityLocation(Unit settler, int playerId)
    {
        var currentCell = hexGrid.GetCell(settler.gridPosition);
        if (currentCell == null) return null;

        // Keresünk egy megfelelő helyet - először a saját városok közelében, de ne túl közel
        var playerCities = GetAllCitiesForPlayer(playerId);
        HexCell homeCity = playerCities.FirstOrDefault();
        
        if (homeCity != null)
        {
            // Használjuk a FindCityLocationNearHome metódust, ami jobban működik
            return FindCityLocationNearHome(settler, playerId, homeCity);
        }

        // Ha nincs saját város, akkor bárhol építhetünk (de ne túl közel más városhoz)
        if (!currentCell.hasCity &&
            currentCell.terrainType != HexCell.TerrainType.Water &&
            currentCell.terrainType != HexCell.TerrainType.Mountain &&
            !IsNearOwnCity(currentCell, playerId))
        {
            return currentCell;
        }

        // Keresünk egy megfelelő helyet a közelben
        var reachableCells = Pathfinding.GetReachableCells(currentCell, settler.movementPoints);
        
        // Rendezzük távolság szerint (preferáljuk a közepes távolságot)
        var sortedCells = reachableCells
            .Where(cell => cell != null && 
                          !cell.hasCity &&
                          cell.terrainType != HexCell.TerrainType.Water &&
                          cell.terrainType != HexCell.TerrainType.Mountain &&
                          !IsNearOwnCity(cell, playerId))
            .OrderBy(cell => 
            {
                // Preferáljuk a 4-8 hex távolságot a legközelebbi saját várostól
                if (playerCities.Count > 0)
                {
                    int minDist = playerCities.Min(c => HexUtils.HexDistance(cell.gridPosition, c.gridPosition));
                    if (minDist >= 4 && minDist <= 8) return minDist;
                    if (minDist < 4) return minDist + 100; // Túl közel
                    return minDist;
                }
                return 0;
            })
            .ToList();
        
        return sortedCells.FirstOrDefault();
    }

    /// <summary>
    /// Város építési hely keresése a saját város közelében (de ne túl közel)
    /// </summary>
    private HexCell FindCityLocationNearHome(Unit settler, int playerId, HexCell homeCity)
    {
        var currentCell = hexGrid.GetCell(settler.gridPosition);
        if (currentCell == null || homeCity == null) return null;

        // Keresünk egy megfelelő helyet a közelben, de ne túl közel a saját városhoz
        var reachableCells = Pathfinding.GetReachableCells(currentCell, settler.movementPoints);
        
        // Rendezzük távolság szerint (közepes távolságot preferáljuk: 4-8 hex)
        var sortedCells = reachableCells
            .Where(cell => cell != null && 
                          !cell.hasCity &&
                          cell.terrainType != HexCell.TerrainType.Water &&
                          cell.terrainType != HexCell.TerrainType.Mountain &&
                          !IsNearOwnCity(cell, playerId)) // Csak a saját városokra nézünk
            .OrderBy(cell => 
            {
                int dist = HexUtils.HexDistance(cell.gridPosition, homeCity.gridPosition);
                // Preferáljuk a 4-8 hex távolságot
                if (dist >= 4 && dist <= 8) return dist;
                if (dist < 4) return dist + 100; // Túl közel
                return dist; // Távolabb is oké
            })
            .ToList();
        
        return sortedCells.FirstOrDefault();
    }

    /// <summary>
    /// Javítás építési hely keresése
    /// </summary>
    private HexCell FindImprovementLocation(Unit builder, int playerId)
    {
        var territory = territoryManager.GetTerritoriesByOwner(playerId);
        var currentCell = hexGrid.GetCell(builder.gridPosition);

        // Ha a jelenlegi cellán építhető javítás, építsünk itt (de ne városra!)
        if (currentCell != null && currentCell.improvement == HexCell.ImprovementType.None && !currentCell.hasCity)
        {
            if (currentCell.CanBuildImprovement(HexCell.ImprovementType.Farm) ||
                currentCell.CanBuildImprovement(HexCell.ImprovementType.Sawmill) ||
                currentCell.CanBuildImprovement(HexCell.ImprovementType.Mine))
            {
                return currentCell;
            }
        }

        // Keresünk egy építhető helyet a területen
        foreach (var cell in territory)
        {
            if (cell == null || cell.improvement != HexCell.ImprovementType.None) continue;
            
            // FONTOS: Ne építsünk városra!
            if (cell.hasCity) continue;
            
            if (cell.CanBuildImprovement(HexCell.ImprovementType.Farm) ||
                cell.CanBuildImprovement(HexCell.ImprovementType.Sawmill) ||
                cell.CanBuildImprovement(HexCell.ImprovementType.Mine))
            {
                // Ellenőrizzük, hogy elérhető-e
                var reachableCells = Pathfinding.GetReachableCells(currentCell, builder.movementPoints);
                if (reachableCells.Contains(cell))
                {
                    return cell;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Felfedezési cél keresése
    /// </summary>
    private HexCell FindExplorationTarget(Unit scout, int playerId)
    {
        var currentCell = hexGrid.GetCell(scout.gridPosition);
        if (currentCell == null) return null;

        // Keresünk egy felfedezetlen cellát
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        var reachableCells = Pathfinding.GetReachableCells(currentCell, scout.movementPoints);

        // Prioritás: felfedezetlen területek
        foreach (var cell in reachableCells)
        {
            if (cell == null) continue;
            if (cell.terrainType == HexCell.TerrainType.Water || 
                cell.terrainType == HexCell.TerrainType.Mountain) continue;

            // Ha van fog of war, használjuk azt
            if (FogOfWarManager.Instance != null)
            {
                var fogState = FogOfWarManager.Instance.GetFogState(cell.gridPosition);
                if (fogState == FogOfWarManager.FogState.Unexplored)
                {
                    return cell;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Általános cél keresése (játékos város vagy egység)
    /// </summary>
    private HexCell FindGeneralTarget(Unit unit, int playerId)
    {
        // Keresünk játékos várost
        var playerCity = FindPlayerCityPosition();
        if (playerCity.HasValue)
        {
            return hexGrid.GetCell(playerCity.Value);
        }

        // Keresünk játékos egységet
        var playerUnits = unitManager.GetUnitsForOwner(1);
        if (playerUnits != null && playerUnits.Count > 0)
        {
            var nearestPlayerUnit = playerUnits
                .OrderBy(u => HexUtils.HexDistance(unit.gridPosition, u.gridPosition))
                .FirstOrDefault();
            
            if (nearestPlayerUnit != null)
            {
                return hexGrid.GetCell(nearestPlayerUnit.gridPosition);
            }
        }

        return null;
    }

    /// <summary>
    /// Mozgás és támadás
    /// </summary>
    private void MoveAndAttack(Unit unit, Unit enemy)
    {
        if (unit == null || enemy == null || !unit.CanAttack()) return;

        var enemyCell = hexGrid.GetCell(enemy.gridPosition);
        var currentCell = hexGrid.GetCell(unit.gridPosition);
        
        if (enemyCell == null || currentCell == null) return;

        // Ha szomszédos, támadjunk közvetlenül
        int distance = HexUtils.HexDistance(unit.gridPosition, enemy.gridPosition);
        if (distance == 1)
        {
            // AI vs AI esetén sync, játékos esetén async
            if (unit.ownerId > 1 && enemy.ownerId > 1)
            {
                combatManager.ResolveCombatSync(unit, enemy);
            }
            else
            {
                combatManager.InitiateCombat(unit, enemy);
            }
            unit.hasAttackedThisTurn = true;
            return;
        }

        // Ha nem szomszédos, közeledjünk
        MoveTowardsTarget(unit, enemyCell);
    }

    /// <summary>
    /// Mozgás város mellé (nem rá) - AI számára
    /// </summary>
    private void MoveAdjacentToCity(Unit unit, HexCell cityCell)
    {
        if (unit == null || cityCell == null || !cityCell.hasCity) 
        {
            Debug.LogWarning($"AIDecisionTree: MoveAdjacentToCity - invalid parameters. unit: {unit != null}, cityCell: {cityCell != null}, hasCity: {cityCell?.hasCity ?? false}");
            return;
        }
        
        // Ha már szomszédos vagyunk, ne mozogjunk
        int currentDistance = HexUtils.HexDistance(unit.gridPosition, cityCell.gridPosition);
        if (currentDistance == 1)
        {
            // Ha warrior és tud támadni, támadjuk meg a várost
            if (unit.unitType == Unit.UnitType.Warrior && unit.CanAttack())
            {
                Debug.Log($"AI Warrior {unit.ownerId}: Already adjacent to city at {cityCell.gridPosition}, attacking!");
                AttackAndCaptureCity(unit, cityCell);
            }
            return;
        }
        
        Debug.Log($"AI Warrior {unit.ownerId}: Moving adjacent to city at {cityCell.gridPosition} (current distance: {currentDistance}, MP: {unit.movementPoints})");
        
        // Keresünk egy szomszédos cellát a városhoz, ahova léphetünk
        HexCell bestAdjacentCell = null;
        int minDistance = int.MaxValue;
        
        if (cityCell.neighbors != null)
        {
            foreach (var neighbor in cityCell.neighbors)
            {
                if (neighbor == null) continue;
                if (neighbor.hasCity) continue; // Ne lépjünk másik városra
                if (neighbor.terrainType == HexCell.TerrainType.Water || neighbor.terrainType == HexCell.TerrainType.Mountain) continue;
                
                // Ellenőrizzük, hogy van-e ott egység
                var unitAtPos = unitManager.GetUnitAtPosition(neighbor.gridPosition);
                if (unitAtPos != null && unitAtPos.ownerId == unit.ownerId) continue; // Friendly unit
                
                int distance = HexUtils.HexDistance(unit.gridPosition, neighbor.gridPosition);
                if (distance <= unit.movementPoints && distance < minDistance)
                {
                    minDistance = distance;
                    bestAdjacentCell = neighbor;
                }
            }
        }
        
        if (bestAdjacentCell != null)
        {
            // Mozgás a legközelebbi szomszédos cellára
            Debug.Log($"AI Warrior {unit.ownerId}: Found adjacent cell at {bestAdjacentCell.gridPosition}, moving towards it");
            MoveTowardsTarget(unit, bestAdjacentCell);
        }
        else
        {
            // Ha nincs szomszédos cella, akkor próbáljuk meg a legközelebbi cellát a városhoz
            // (a MoveTowardsTarget nem fog rálépni a városra, mert van ellenőrzés)
            Debug.Log($"AI Warrior {unit.ownerId}: No adjacent cell found, moving towards city at {cityCell.gridPosition}");
            MoveTowardsTarget(unit, cityCell);
        }
    }

    /// <summary>
    /// Város támadása és elfoglalása
    /// </summary>
    private void AttackAndCaptureCity(Unit warrior, HexCell enemyCity)
    {
        if (warrior == null || enemyCity == null || !enemyCity.hasCity) return;
        if (enemyCity.cityOwnerID == warrior.ownerId) return; // Saját város
        if (!warrior.CanAttack()) return; // Nem tud támadni ebben a körben
        
        // Ellenőrizzük, hogy szomszédos-e a városhoz (nem rálépve)
        int distance = HexUtils.HexDistance(warrior.gridPosition, enemyCity.gridPosition);
        if (distance != 1)
        {
            Debug.LogWarning($"AI Warrior at {warrior.gridPosition} is not adjacent to city at {enemyCity.gridPosition} (distance: {distance})");
            return;
        }
        
        int oldOwnerId = enemyCity.cityOwnerID;
        
        // Város támadása - csökkentjük az életet
        int damage = warrior.GetAttackPower();
        enemyCity.TakeCityDamage(damage);
        warrior.hasAttackedThisTurn = true;
        
        Debug.Log($"AI Player {warrior.ownerId}: Warrior at {warrior.gridPosition} attacked city at {enemyCity.gridPosition} (Owner {oldOwnerId}) for {damage} damage. City health: {enemyCity.cityCurrentHealth}/{enemyCity.cityMaxHealth}");
        
        // Ha a város élete 0-ra megy, akkor elfoglaljuk
        if (enemyCity.IsCityDestroyed())
        {
            Debug.Log($"AI Player {warrior.ownerId}: Warrior at {warrior.gridPosition} capturing city at {enemyCity.gridPosition} from player {oldOwnerId}");
            
            // Város átadása az új tulajdonosnak
            bool isNewOwnerPlayer = (warrior.ownerId == 1);
            enemyCity.SetCity(isNewOwnerPlayer, warrior.ownerId);
            
            // Város élet visszaállítása az új tulajdonosnak
            enemyCity.ResetCityHealth();
            
            // Fog of War frissítése
            if (FogOfWarManager.Instance != null)
            {
                FogOfWarManager.Instance.OnCityBuilt(enemyCity.gridPosition, warrior.ownerId);
            }
            
            // Territory frissítése
            if (territoryManager != null)
            {
                territoryManager.UpdateTerritory(enemyCity);
            }
            
            Debug.Log($"City at {enemyCity.gridPosition} captured by player {warrior.ownerId}. Warrior remains at {warrior.gridPosition} (adjacent to city)");
            
            // Ellenőrizzük, hogy az eredeti tulajdonosnak van-e még városa
            CheckAndRemoveDefeatedPlayer(oldOwnerId);
        }
    }
    
    /// <summary>
    /// Ellenőrzi, hogy egy játékosnak van-e még városa, ha nincs, törli az egységeit
    /// </summary>
    private void CheckAndRemoveDefeatedPlayer(int playerId)
    {
        if (playerId <= 0) return; // Invalid player ID
        
        // Keresünk minden várost ennek a játékosnak
        var playerCities = GetAllCitiesForPlayer(playerId);
        
        // Ha nincs város, töröljük az egységeit
        if (playerCities.Count == 0)
        {
            Debug.Log($"AI Player {playerId} has no cities left! Removing all units.");
            
            if (unitManager != null)
            {
                var playerUnits = unitManager.GetUnitsForOwner(playerId);
                if (playerUnits != null && playerUnits.Count > 0)
                {
                    // Töröljük az egységeket (másolatot készítünk, mert a lista módosulhat)
                    var unitsToRemove = new List<Unit>(playerUnits);
                    foreach (var unit in unitsToRemove)
                    {
                        if (unit != null)
                        {
                            unitManager.RemoveUnit(unit);
                        }
                    }
                    Debug.Log($"Removed {unitsToRemove.Count} units from defeated AI player {playerId}");
                }
            }
        }
    }
    
    /// <summary>
    /// Mozgás és város építés
    /// </summary>
    private void MoveAndBuildCity(Unit settler, HexCell targetCell)
    {
        if (settler == null || targetCell == null) return;

        var currentCell = hexGrid.GetCell(settler.gridPosition);
        if (currentCell == null) return;

        // Ha már a cél cellán vagyunk, építsük a várost
        if (currentCell == targetCell)
        {
            // Ellenőrizzük, hogy még mindig nincs ott város (lehet, hogy közben épült)
            if (!targetCell.hasCity)
            {
                targetCell.SetCity(false, settler.ownerId);
                unitManager.RemoveUnit(settler);
                
                if (FogOfWarManager.Instance != null)
                {
                    FogOfWarManager.Instance.OnCityBuilt(targetCell.gridPosition, settler.ownerId);
                }
                
                Debug.Log($"AI Player {settler.ownerId}: Built city at {targetCell.gridPosition}");
            }
            return;
        }

        // Ellenőrizzük a távolságot - ha szomszédos vagyunk, menjünk oda
        int distance = HexUtils.HexDistance(settler.gridPosition, targetCell.gridPosition);
        if (distance == 1 && settler.movementPoints > 0)
        {
            // Szomszédos cella, menjünk oda
            var unitAtTarget = unitManager.GetUnitAtPosition(targetCell.gridPosition);
            if (unitAtTarget == null && !targetCell.hasCity)
            {
                settler.gridPosition = targetCell.gridPosition;
                settler.transform.position = targetCell.transform.position + new Vector3(0, 0.2f, 0);
                settler.movementPoints = Mathf.Max(0, settler.movementPoints - 1);
                settler.hasMovedThisTurn = true;
                
                // Most építsük meg a várost
                if (!targetCell.hasCity)
                {
                    targetCell.SetCity(false, settler.ownerId);
                    unitManager.RemoveUnit(settler);
                    
                    if (FogOfWarManager.Instance != null)
                    {
                        FogOfWarManager.Instance.OnCityBuilt(targetCell.gridPosition, settler.ownerId);
                    }
                    
                    Debug.Log($"AI Player {settler.ownerId}: Built city at {targetCell.gridPosition}");
                }
                return;
            }
        }

        // Mozgás a cél felé
        MoveTowardsTarget(settler, targetCell);
    }

    /// <summary>
    /// Mozgás és javítás építés
    /// </summary>
    private void MoveAndBuildImprovement(Unit builder, HexCell targetCell)
    {
        if (builder == null || targetCell == null)
        {
            Debug.LogWarning($"AIDecisionTree: MoveAndBuildImprovement - builder or targetCell is null");
            return;
        }

        var currentCell = hexGrid.GetCell(builder.gridPosition);
        if (currentCell == null)
        {
            Debug.LogWarning($"AIDecisionTree: MoveAndBuildImprovement - currentCell is null for builder at {builder.gridPosition}");
            return;
        }

        // Ha már a cél cellán vagyunk VAGY szomszédos cellán vagyunk, építsük a javítást
        int distance = HexUtils.HexDistance(builder.gridPosition, targetCell.gridPosition);
        if (distance <= 1)
        {
            // FONTOS: Ne építsünk városra!
            if (targetCell.hasCity)
            {
                Debug.LogWarning($"Builder at {builder.gridPosition} tried to build on city at {targetCell.gridPosition}! Skipping.");
                return;
            }
            
            // Döntsük el, milyen javítást építsünk
            HexCell.ImprovementType improvementType = HexCell.ImprovementType.None;
            
            if (targetCell.CanBuildImprovement(HexCell.ImprovementType.Farm))
                improvementType = HexCell.ImprovementType.Farm;
            else if (targetCell.CanBuildImprovement(HexCell.ImprovementType.Sawmill))
                improvementType = HexCell.ImprovementType.Sawmill;
            else if (targetCell.CanBuildImprovement(HexCell.ImprovementType.Mine))
                improvementType = HexCell.ImprovementType.Mine;

            if (improvementType != HexCell.ImprovementType.None)
            {
                Debug.Log($"AIDecisionTree: Builder at {builder.gridPosition} building {improvementType} at {targetCell.gridPosition} (distance: {distance})");
                targetCell.BuildImprovement(improvementType);
                unitManager.RemoveUnit(builder);
                
                Debug.Log($"AI Player {builder.ownerId}: Built {improvementType} at {targetCell.gridPosition}");
            }
            else
            {
                Debug.LogWarning($"AIDecisionTree: Builder at {builder.gridPosition} cannot build any improvement at {targetCell.gridPosition}");
            }
            return;
        }

        // Mozgás a cél felé
        Debug.Log($"AIDecisionTree: Builder at {builder.gridPosition} moving towards build location at {targetCell.gridPosition} (distance: {distance})");
        MoveTowardsTarget(builder, targetCell);
    }

    /// <summary>
    /// Mozgás egy cél felé
    /// </summary>
    private void MoveTowardsTarget(Unit unit, HexCell targetCell)
    {
        if (unit == null || targetCell == null || unit.movementPoints <= 0)
        {
            Debug.LogWarning($"AIDecisionTree: MoveTowardsTarget - unit is null: {unit == null}, targetCell is null: {targetCell == null}, MP: {unit?.movementPoints ?? 0}");
            return;
        }

        var currentCell = hexGrid.GetCell(unit.gridPosition);
        if (currentCell == null)
        {
            Debug.LogWarning($"AIDecisionTree: MoveTowardsTarget - currentCell is null for unit at {unit.gridPosition}");
            return;
        }

        string moveMsg = $"AIDecisionTree: MoveTowardsTarget - unit {unit.unitType} (Owner {unit.ownerId}) at {unit.gridPosition} moving towards {targetCell.gridPosition} with {unit.movementPoints} MP";
        if (unit.ownerId == 3 || unit.ownerId == 4)
            WriteLog(moveMsg);
        else
            Debug.Log(moveMsg);

        // Használjuk a pathfinding-ot a legrövidebb út megtalálásához
        var path = Pathfinding.FindPath(currentCell, targetCell);
        
        string pathMsg = $"AIDecisionTree: MoveTowardsTarget - path found: {path != null}, path count: {path?.Count ?? 0}";
        if (unit.ownerId == 3 || unit.ownerId == 4)
            WriteLog(pathMsg);
        else
            Debug.Log(pathMsg);
        
        if (path != null && path.Count > 1)
        {
            // Mozgás az útvonalon, amíg van movement point
            // Kezdjük az 1. indexről (0 = jelenlegi pozíció)
            for (int i = 1; i < path.Count && unit.movementPoints > 0; i++)
            {
                HexCell nextCell = path[i];
                
                // Ellenőrizzük, hogy elérhető-e
                if (nextCell == null || 
                    nextCell.terrainType == HexCell.TerrainType.Water ||
                    nextCell.terrainType == HexCell.TerrainType.Mountain ||
                    nextCell.hasCity) // Ne lépjünk rá városra
                {
                    break; // Nem lehet továbbmenni
                }
                
                // Ellenőrizzük, hogy nincs-e ott egység
                var unitAtCell = unitManager.GetUnitAtPosition(nextCell.gridPosition);
                if (unitAtCell != null && unitAtCell.ownerId == unit.ownerId)
                {
                    break; // Baráti egység van ott, nem megyünk tovább
                }
                
                // Mozgás
                int distance = HexUtils.HexDistance(unit.gridPosition, nextCell.gridPosition);
                if (distance <= unit.movementPoints)
                {
                    // Ha ellenséges egység van ott, támadjunk
                    if (unitAtCell != null && unitAtCell.ownerId != unit.ownerId)
                    {
                        if (unit.CanAttack())
                        {
                            // AI vs AI esetén sync, játékos esetén async
                            if (unit.ownerId > 1 && unitAtCell.ownerId > 1)
                            {
                                combatManager.ResolveCombatSync(unit, unitAtCell);
                            }
                            else
                            {
                                combatManager.InitiateCombat(unit, unitAtCell);
                            }
                            unit.hasAttackedThisTurn = true;
                        }
                        break; // Támadás után nem megyünk tovább
                    }

                    // Mozgás a következő cellára
                    Vector3 oldPosition = unit.transform.position;
                    unit.gridPosition = nextCell.gridPosition;
                    
                    if (nextCell.transform != null)
                    {
                        unit.transform.position = nextCell.transform.position + new Vector3(0, 0.2f, 0);
                        string movedMsg = $"AIDecisionTree: AI Unit {unit.unitType} (Owner {unit.ownerId}) moved from {oldPosition} to {unit.transform.position} (grid: {nextCell.gridPosition}, remaining MP: {unit.movementPoints - distance})";
                        if (unit.ownerId == 3 || unit.ownerId == 4)
                            WriteLog(movedMsg);
                        else
                            Debug.Log(movedMsg);
                    }
                    else
                    {
                        Debug.LogError($"AIDecisionTree: nextCell.transform is null for cell at {nextCell.gridPosition}!");
                    }
                    
                    unit.movementPoints = Mathf.Max(0, unit.movementPoints - distance);
                    unit.hasMovedThisTurn = true;
                    
                    // Frissítjük a fog of war-t (unit vision range = 1)
                    if (FogOfWarManager.Instance != null)
                    {
                        FogOfWarManager.Instance.RevealAreaForPlayer(nextCell.gridPosition, 1, unit.ownerId, true);
                    }
                    
                    string movedToMsg = $"AIDecisionTree: AI Unit {unit.unitType} (Owner {unit.ownerId}) moved to {nextCell.gridPosition} (remaining MP: {unit.movementPoints})";
                    if (unit.ownerId == 3 || unit.ownerId == 4)
                        WriteLog(movedToMsg);
                    else
                        Debug.Log(movedToMsg);
                }
                else
                {
                    Debug.Log($"AIDecisionTree: MoveTowardsTarget - not enough MP to move to {nextCell.gridPosition} (distance: {distance}, MP: {unit.movementPoints})");
                    break; // Nincs elég movement point
                }
            }
        }
        else
        {
            Debug.Log($"AIDecisionTree: MoveTowardsTarget - no path found, trying nearest neighbor");
            // Ha nincs útvonal, próbáljuk meg közvetlenül a legközelebbi szomszédot a cél felé
            if (currentCell.neighbors != null && unit.movementPoints > 0)
            {
                HexCell bestNeighbor = null;
                int bestDistance = int.MaxValue;
                
                foreach (var neighbor in currentCell.neighbors)
                {
                    if (neighbor == null || 
                        neighbor.terrainType == HexCell.TerrainType.Water ||
                        neighbor.terrainType == HexCell.TerrainType.Mountain) continue;
                    
                    var unitAtNeighbor = unitManager.GetUnitAtPosition(neighbor.gridPosition);
                    if (unitAtNeighbor != null && unitAtNeighbor.ownerId == unit.ownerId) continue;
                    
                    int distance = HexUtils.HexDistance(neighbor.gridPosition, targetCell.gridPosition);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestNeighbor = neighbor;
                    }
                }
                
                if (bestNeighbor != null && unit.movementPoints > 0)
                {
                    int moveDistance = HexUtils.HexDistance(unit.gridPosition, bestNeighbor.gridPosition);
                    if (moveDistance <= unit.movementPoints && moveDistance > 0)
                    {
                        Vector3 oldPosition = unit.transform.position;
                        unit.gridPosition = bestNeighbor.gridPosition;
                        
                        if (bestNeighbor.transform != null)
                        {
                            unit.transform.position = bestNeighbor.transform.position + new Vector3(0, 0.2f, 0);
                            Debug.Log($"AIDecisionTree: AI Unit {unit.unitType} (Owner {unit.ownerId}) moved from {oldPosition} to {unit.transform.position} (grid: {bestNeighbor.gridPosition}, no path found, using nearest neighbor, remaining MP: {unit.movementPoints - moveDistance})");
                        }
                        else
                        {
                            Debug.LogError($"AIDecisionTree: bestNeighbor.transform is null for cell at {bestNeighbor.gridPosition}!");
                        }
                        
                        unit.movementPoints = Mathf.Max(0, unit.movementPoints - moveDistance);
                        unit.hasMovedThisTurn = true;
                        
                        if (FogOfWarManager.Instance != null)
                        {
                            FogOfWarManager.Instance.RevealAreaForPlayer(bestNeighbor.gridPosition, 1, unit.ownerId, true);
                        }
                        
                        Debug.Log($"AIDecisionTree: AI Unit {unit.unitType} (Owner {unit.ownerId}) moved to {bestNeighbor.gridPosition} (no path found, using nearest neighbor, remaining MP: {unit.movementPoints})");
                    }
                }
            }
        }
    }

    /// <summary>
    /// Segédfüggvények
    /// </summary>
    private List<HexCell> GetAllCitiesForPlayer(int playerId)
    {
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        return allCells.Where(c => c != null && c.hasCity && c.cityOwnerID == playerId).ToList();
    }

    private bool IsNearCity(HexCell cell)
    {
        if (cell == null) return false;
        if (cell.hasCity) return true;

        foreach (var neighbor in cell.neighbors)
        {
            if (neighbor != null && neighbor.hasCity)
                return true;
        }

        return false;
    }
    
    /// <summary>
    /// Ellenőrzi, hogy a cella túl közel van-e a saját városokhoz (minimum 4 hex távolság)
    /// </summary>
    private bool IsNearOwnCity(HexCell cell, int playerId)
    {
        if (cell == null) return false;
        if (cell.hasCity && cell.cityOwnerID == playerId) return true; // Maga a város
        
        var playerCities = GetAllCitiesForPlayer(playerId);
        foreach (var city in playerCities)
        {
            int distance = HexUtils.HexDistance(cell.gridPosition, city.gridPosition);
            if (distance < 4) // Minimum 4 hex távolság a saját várostól
                return true;
        }
        
        return false;
    }

    private Unit FindNearestUnitToCell(List<Unit> units, HexCell targetCell)
    {
        if (units == null || units.Count == 0 || targetCell == null) return null;

        Unit nearest = null;
        int nearestDistance = int.MaxValue;

        foreach (var unit in units)
        {
            if (unit == null || !unit.IsAlive()) continue;

            int distance = HexUtils.HexDistance(unit.gridPosition, targetCell.gridPosition);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = unit;
            }
        }

        return nearest;
    }

    private Vector3Int? FindPlayerCityPosition()
    {
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        foreach (var cell in allCells)
        {
            if (cell != null && cell.hasCity && cell.cityOwnerID == 1)
                return cell.gridPosition;
        }
        return null;
    }

    private int GetUnitPriority(Unit unit)
    {
        if (unit == null) return 0;

        switch (unit.unitType)
        {
            case Unit.UnitType.Warrior: return 4;
            case Unit.UnitType.Builder: return 3;
            case Unit.UnitType.Settler: return 2;
            case Unit.UnitType.Scout: return 1;
            default: return 0;
        }
    }

    /// <summary>
    /// Város-specifikus egység termelés döntés (minden város saját stratégiát követ)
    /// Új logika: Scout prioritás, ha nincs felfedezett ellenséges város
    /// </summary>
    private void DecideUnitProductionForCity(HexCell cityCell, int cityOwnerId)
    {
        if (cityCell == null || !cityCell.hasCity) return;

        // Ellenőrizzük, hogy van-e már felfedezett ellenséges város
        bool hasDiscoveredEnemyCity = HasDiscoveredEnemyCity(cityOwnerId);
        
        Unit.UnitType[] unitPriorities;

        // Ha nincs felfedezett ellenséges város, Scout prioritás
        if (!hasDiscoveredEnemyCity)
        {
            unitPriorities = new Unit.UnitType[] {
                Unit.UnitType.Scout,      // Először felfedezés
                Unit.UnitType.Builder,    // Közben építkezés
                Unit.UnitType.Settler,    // Expanzió
                Unit.UnitType.Warrior     // Csak ha felfedeztük az ellenséget
            };
        }
        else
        {
            // Ha már felfedeztük az ellenséget, AGRESSZÍV Warrior prioritás - minden várost be kell venni!
            // Ellenőrizzük, hogy hány warrior van már
            var existingWarriors = unitManager.GetUnitsForOwner(cityOwnerId)
                .Where(u => u != null && u.IsAlive() && u.unitType == Unit.UnitType.Warrior)
                .Count();
            
            // Ellenőrizzük, hogy hány városa van már (max 3 összesen)
            var playerCities = GetAllCitiesForPlayer(cityOwnerId);
            bool canBuildMoreCities = playerCities.Count < 3;
            
            // Ellenőrizzük, hogy hány settler van már (max 2 settler)
            var existingSettlers = unitManager.GetUnitsForOwner(cityOwnerId)
                .Where(u => u != null && u.IsAlive() && u.unitType == Unit.UnitType.Settler)
                .Count();
            bool canBuildMoreSettlers = existingSettlers < 2 && canBuildMoreCities;
            
            // Ha van már legalább 1 warrior, akkor agresszíven warrior-t termelünk (nincs limit)
            // CÉL: Minden ellenséges város bevétele!
            if (existingWarriors >= 1)
            {
                // Agresszív támadás mód: FOLYAMATOSAN warrior-t termelünk, hogy bevegyük minden várost
                // Csak akkor termelünk mást, ha nincs elég erőforrás warrior-hoz
                if (canBuildMoreSettlers)
                {
                    unitPriorities = new Unit.UnitType[] {
                        Unit.UnitType.Warrior,    // TÁMADÁS - első prioritás! Folyamatosan warrior-t termelünk
                        Unit.UnitType.Builder,    // Építkezés (csak ha nincs elég erőforrás warrior-hoz)
                        Unit.UnitType.Settler,    // Expanzió (max 2 settler, max 2 új város)
                        Unit.UnitType.Scout       // További felfedezés
                    };
                }
                else
                {
                    // Ha már van 3 város vagy 2 settler, csak warrior-t és építőt termelünk
                    unitPriorities = new Unit.UnitType[] {
                        Unit.UnitType.Warrior,    // TÁMADÁS - első prioritás! Folyamatosan warrior-t termelünk
                        Unit.UnitType.Builder,    // Építkezés (csak ha nincs elég erőforrás warrior-hoz)
                        Unit.UnitType.Scout,      // További felfedezés
                        Unit.UnitType.Settler    // Ne építsünk több settlert
                    };
                }
            }
            else
            {
                // Ha még nincs warrior, először csináljunk egyet
                if (canBuildMoreSettlers)
                {
                    unitPriorities = new Unit.UnitType[] {
                        Unit.UnitType.Warrior,    // Először warrior-t, hogy elkezdhessük a támadást
                        Unit.UnitType.Settler,    // Expanzió (max 2 settler, max 2 új város)
                        Unit.UnitType.Builder,    // Építkezés
                        Unit.UnitType.Scout       // További felfedezés
                    };
                }
                else
                {
                    unitPriorities = new Unit.UnitType[] {
                        Unit.UnitType.Warrior,    // Először warrior-t, hogy elkezdhessük a támadást
                        Unit.UnitType.Builder,    // Építkezés
                        Unit.UnitType.Scout,      // További felfedezés
                        Unit.UnitType.Settler    // Ne építsünk több settlert
                    };
                }
            }
            
        }

        foreach (var unitType in unitPriorities)
        {
            // Scout limitálás: csak akkor termelünk scoutot, ha nincs még ÉLŐ scout
            // Ha meghal egy scout, lehet újabbat építeni
            if (unitType == Unit.UnitType.Scout)
            {
                var existingScouts = unitManager.GetUnitsForOwner(cityOwnerId)
                    .Where(u => u != null && u.IsAlive() && u.unitType == Unit.UnitType.Scout)
                    .Count();
                if (existingScouts >= 1)
                {
                    if (DebugSettings.VerboseLogs)
                        Debug.Log($"AI City {cityOwnerId} at {cityCell.gridPosition}: Already has {existingScouts} alive scout(s), skipping Scout production");
                    continue; // Már van élő scout, kihagyjuk
                }
            }
            
            // Settler limitálás: max 2 settler, és csak ha nincs még 3 város
            if (unitType == Unit.UnitType.Settler)
            {
                var existingSettlers = unitManager.GetUnitsForOwner(cityOwnerId)
                    .Where(u => u != null && u.IsAlive() && u.unitType == Unit.UnitType.Settler)
                    .Count();
                
                var playerCities = GetAllCitiesForPlayer(cityOwnerId);
                if (existingSettlers >= 2 || playerCities.Count >= 3)
                {
                    if (DebugSettings.VerboseLogs)
                        Debug.Log($"AI City {cityOwnerId} at {cityCell.gridPosition}: Already has {existingSettlers} settler(s) or {playerCities.Count} cities, skipping Settler production");
                    continue; // Már van 2 settler vagy 3 város, kihagyjuk
                }
            }
            
            // Warrior limitálás: NINCS LIMIT - ha felfedeztük az ellenséget, akkor agresszíven warrior-t termelünk
            // (A duplikált warrior prioritás miatt lehet, hogy többször is megpróbálja, de csak egyszer fog sikerülni)
            
            if (resourceManager.CanAffordUnit(cityOwnerId, unitType))
            {
                cityCell.StartUnitProduction(unitType);
                Debug.Log($"AI City {cityOwnerId} at {cityCell.gridPosition}: Starting production of {unitType} (Enemy discovered: {hasDiscoveredEnemyCity}, Warriors: {unitManager.GetUnitsForOwner(cityOwnerId).Where(u => u != null && u.IsAlive() && u.unitType == Unit.UnitType.Warrior).Count()})");
                return;
            }
            else
            {
                if (DebugSettings.VerboseLogs)
                    Debug.Log($"AI City {cityOwnerId} at {cityCell.gridPosition}: Cannot afford {unitType}");
            }
        }
        
        // Ha egyik egységet sem tudja megfizetni, logoljuk
        if (DebugSettings.VerboseLogs)
            Debug.Log($"AI City {cityOwnerId} at {cityCell.gridPosition}: Cannot afford any unit type");
    }

    /// <summary>
    /// Ellenőrzi, hogy az AI felfedezett-e már ellenséges várost
    /// </summary>
    private bool HasDiscoveredEnemyCity(int playerId)
    {
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        foreach (var cell in allCells)
        {
            if (cell != null && cell.hasCity && cell.cityOwnerID != playerId && cell.cityOwnerID > 0)
            {
                // Ha az AI látja vagy felfedezte ezt a cellát, akkor felfedezett ellenség
                if (FogOfWarManager.Instance != null && 
                    FogOfWarManager.Instance.IsCellExploredForPlayer(cell.gridPosition, playerId))
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Város-specifikus javítás építés döntés
    /// </summary>
    private void DecideImprovementBuildingForCity(HexCell cityCell, int cityOwnerId)
    {
        // Keresünk egy építő egységet a város területén
        var territory = territoryManager.GetTerritoriesByOwner(cityOwnerId);
        var builders = unitManager.GetUnitsForOwner(cityOwnerId)
            .Where(u => u.unitType == Unit.UnitType.Builder && u.movementPoints > 0)
            .ToList();

        Debug.Log($"AIDecisionTree: DecideImprovementBuildingForCity for player {cityOwnerId} - {builders.Count} builders, territory has {territory.Count} cells");

        if (builders.Count == 0) return;

        // Város-specifikus prioritás: a város pozíciója alapján
        int cityHash = cityCell.gridPosition.x * 1000 + cityCell.gridPosition.z;
        int improvementStrategy = cityHash % 3;

        HexCell.ImprovementType[] improvementPriorities;

        switch (improvementStrategy)
        {
            case 0: // Farm prioritás
                improvementPriorities = new HexCell.ImprovementType[] {
                    HexCell.ImprovementType.Farm,
                    HexCell.ImprovementType.Sawmill,
                    HexCell.ImprovementType.Mine
                };
                break;
            case 1: // Sawmill prioritás
                improvementPriorities = new HexCell.ImprovementType[] {
                    HexCell.ImprovementType.Sawmill,
                    HexCell.ImprovementType.Farm,
                    HexCell.ImprovementType.Mine
                };
                break;
            case 2: // Mine prioritás
                improvementPriorities = new HexCell.ImprovementType[] {
                    HexCell.ImprovementType.Mine,
                    HexCell.ImprovementType.Farm,
                    HexCell.ImprovementType.Sawmill
                };
                break;
            default:
                improvementPriorities = new HexCell.ImprovementType[] {
                    HexCell.ImprovementType.Farm,
                    HexCell.ImprovementType.Sawmill,
                    HexCell.ImprovementType.Mine
                };
                break;
        }

        // Keresünk építhető helyet a területen
        int checkedCells = 0;
        int buildableCells = 0;
        
        foreach (var cell in territory)
        {
            if (cell == null) continue;
            checkedCells++;
            
            if (cell.improvement != HexCell.ImprovementType.None) continue;
            
            // FONTOS: Ne építsünk városra!
            if (cell.hasCity) continue;

            foreach (var improvementType in improvementPriorities)
            {
                if (cell.CanBuildImprovement(improvementType))
                {
                    buildableCells++;
                    Debug.Log($"AIDecisionTree: Found buildable cell at {cell.gridPosition} for player {cityOwnerId} (improvement: {improvementType})");
                    
                    // Mozgassuk a legközelebbi építőt ide
                    Unit nearestBuilder = FindNearestUnitToCell(builders, cell);
                    if (nearestBuilder != null)
                    {
                        Debug.Log($"AIDecisionTree: Moving builder at {nearestBuilder.gridPosition} to build at {cell.gridPosition} for player {cityOwnerId}");
                        MoveAndBuildImprovement(nearestBuilder, cell);
                        return;
                    }
                    else
                    {
                        Debug.LogWarning($"AIDecisionTree: No builder found for cell at {cell.gridPosition} for player {cityOwnerId}");
                    }
                }
            }
        }
        
        Debug.LogWarning($"AIDecisionTree: No improvement built for player {cityOwnerId} - checked {checkedCells} cells, found {buildableCells} buildable cells");
    }

    /// <summary>
    /// Egység akciók feldolgozása egy adott város tulajdonosának
    /// </summary>
    private void ProcessUnitActionsForCityOwner(int cityOwnerId, List<HexCell> cities)
    {
        try
        {
            var aiUnits = unitManager.GetUnitsForOwner(cityOwnerId);
            if (aiUnits == null || aiUnits.Count == 0)
            {
                if (cityOwnerId == 3)
                    Debug.LogWarning($"AIDecisionTree [AI3]: No units found for player {cityOwnerId}");
                else
                    Debug.Log($"AIDecisionTree: No units found for player {cityOwnerId}");
                return;
            }

            if (cityOwnerId == 3 || cityOwnerId == 4)
            {
                string msg = $"AIDecisionTree [AI{cityOwnerId}]: Processing {aiUnits.Count} units for player {cityOwnerId} with {cities.Count} cities";
                WriteLog(msg);
            }
            else
                Debug.Log($"AIDecisionTree: Processing {aiUnits.Count} units for player {cityOwnerId} with {cities.Count} cities");

            // Rendezzük az egységeket prioritás szerint
            var sortedUnits = aiUnits.OrderByDescending(u => GetUnitPriority(u)).ToList();

            // Város-specifikus célok: minden város egységei a saját városukhoz közel maradnak
            // Csoportosítsuk az egységeket város szerint (melyik város a legközelebbi)
            foreach (var unit in sortedUnits)
            {
                if (unit == null || !unit.IsAlive())
                {
                    Debug.LogWarning($"AIDecisionTree: Unit is null or not alive for player {cityOwnerId}");
                    continue;
                }

                if (cityOwnerId == 3 || cityOwnerId == 4)
                {
                    string msg = $"AIDecisionTree [AI{cityOwnerId}]: Processing unit {unit.unitType} (Owner {unit.ownerId}) at {unit.gridPosition} with {unit.movementPoints} MP for player {cityOwnerId}";
                    WriteLog(msg);
                }
                else
                    Debug.Log($"AIDecisionTree: Processing unit {unit.unitType} (Owner {unit.ownerId}) at {unit.gridPosition} with {unit.movementPoints} MP for player {cityOwnerId}");

                // Amíg van movement point, addig mozogunk
                int maxMovesPerUnit = 10; // Maximum mozgások száma egységenként (biztonsági limit)
                int movesThisUnit = 0;
                
                while (unit.movementPoints > 0 && movesThisUnit < maxMovesPerUnit)
                {
                    // Check decision limit
                    if (decisionsMadeThisTurn >= maxDecisionsPerTurn)
                    {
                        if (DebugSettings.VerboseLogs)
                            Debug.Log($"AIDecisionTree: Reached max decisions limit ({maxDecisionsPerTurn}), stopping unit processing");
                        break;
                    }

                    // MENTJÜK EL a flag értékeket MINDEN reset előtt!
                    bool hadMovedBefore = unit.hasMovedThisTurn;
                    bool hadAttackedBefore = unit.hasAttackedThisTurn;
                    int movementPointsBefore = unit.movementPoints;
                    Vector3Int positionBefore = unit.gridPosition;
                    
                    // Reset flags - hogy újra tudjon mozogni/támadni
                    unit.hasMovedThisTurn = false;
                    unit.hasAttackedThisTurn = false;

                    // Város-specifikus döntés: melyik város a legközelebbi EBBEN AZ OWNER ID-BEN?
                    // Fontos: csak az ugyanazon owner ID-hoz tartozó városokat nézzük
                    HexCell nearestCity = null;
                    if (cities != null && cities.Count > 0)
                    {
                        nearestCity = FindNearestCityForUnit(unit, cities);
                        if (nearestCity != null)
                        {
                            Debug.Log($"AIDecisionTree: Unit {unit.unitType} (Owner {unit.ownerId}) nearest city at {nearestCity.gridPosition} with ownerID {nearestCity.cityOwnerID}");
                        }
                    }
                    
                    if (nearestCity != null && nearestCity.cityOwnerID == cityOwnerId)
                    {
                        // Döntési fa város-specifikus célokkal - CSAK a saját városukhoz
                        Debug.Log($"AIDecisionTree: Executing city-specific decision for unit {unit.unitType} (Owner {unit.ownerId})");
                        ExecuteUnitDecisionForCity(unit, cityOwnerId, nearestCity);
                    }
                    else if (cities != null && cities.Count > 0)
                    {
                        // Ha nincs saját város közelben, keressünk bármely saját várost
                        HexCell fallbackCity = cities
                            .Where(c => c != null && c.hasCity && c.cityOwnerID == cityOwnerId)
                            .OrderBy(c => HexUtils.HexDistance(unit.gridPosition, c.gridPosition))
                            .FirstOrDefault();
                        
                        if (fallbackCity != null)
                        {
                            Debug.Log($"AIDecisionTree: Using fallback city at {fallbackCity.gridPosition} for unit {unit.unitType} (Owner {unit.ownerId})");
                            ExecuteUnitDecisionForCity(unit, cityOwnerId, fallbackCity);
                        }
                        else
                        {
                            // Ha nincs város, használjuk az általános döntési fát
                            Debug.LogWarning($"AIDecisionTree: No matching city found for unit {unit.unitType} (Owner {unit.ownerId}), cities list has {cities.Count} cities but none match ownerID {cityOwnerId}");
                            ExecuteUnitDecision(unit, cityOwnerId);
                        }
                    }
                    else
                    {
                        // Ha nincs város, használjuk az általános döntési fát
                        Debug.LogWarning($"AIDecisionTree: No cities found for player {cityOwnerId}, using general decision tree for unit {unit.unitType} (Owner {unit.ownerId})");
                        ExecuteUnitDecision(unit, cityOwnerId);
                    }

                    decisionsMadeThisTurn++;
                    movesThisUnit++;
                    
                    // Ha nem történt változás (nem mozgott, nem támadott, nem épített), akkor próbáljuk meg még egyszer
                    bool positionChanged = unit.gridPosition != positionBefore;
                    bool movementPointsChanged = unit.movementPoints != movementPointsBefore;
                    bool moved = unit.hasMovedThisTurn != hadMovedBefore;
                    bool attacked = unit.hasAttackedThisTurn != hadAttackedBefore;
                    
                    if (cityOwnerId == 3 || cityOwnerId == 4)
                    {
                        string msg = $"AIDecisionTree [AI{cityOwnerId}]: After decision - position: {positionBefore} -> {unit.gridPosition} (changed: {positionChanged}), MP: {movementPointsBefore} -> {unit.movementPoints} (changed: {movementPointsChanged}), moved: {moved}, attacked: {attacked}, loop iteration: {movesThisUnit}";
                        WriteLog(msg);
                    }
                    
                    if (!positionChanged && !movementPointsChanged && !moved && !attacked)
                    {
                        if (cityOwnerId == 3 || cityOwnerId == 4)
                            Debug.LogWarning($"AIDecisionTree [AI{cityOwnerId}]: Unit {unit.unitType} at {unit.gridPosition} - No change detected (MP: {unit.movementPoints}, moved: {moved}, attacked: {attacked})");
                        
                        // Ha még van movement point, de nem történt semmi, próbáljuk meg egy másik stratégiát
                        if (unit.movementPoints > 0)
                        {
                            // Scout esetén mindig mozogjunk random irányba
                            if (unit.unitType == Unit.UnitType.Scout)
                            {
                                var currentCell = hexGrid.GetCell(unit.gridPosition);
                                if (currentCell != null && currentCell.neighbors != null)
                                {
                                    var availableNeighbors = currentCell.neighbors
                                        .Where(n => n != null && 
                                                   n.terrainType != HexCell.TerrainType.Water &&
                                                   n.terrainType != HexCell.TerrainType.Mountain &&
                                                   unitManager.GetUnitAtPosition(n.gridPosition) == null)
                                        .ToList();
                                    
                                    if (availableNeighbors.Count > 0)
                                    {
                                        var randomNeighbor = availableNeighbors[Random.Range(0, availableNeighbors.Count)];
                                        if (cityOwnerId == 3 || cityOwnerId == 4)
                                            Debug.Log($"AIDecisionTree [AI{cityOwnerId}]: Unit {unit.unitType} trying random neighbor at {randomNeighbor.gridPosition}");
                                        MoveTowardsTarget(unit, randomNeighbor);
                                        continue; // Folytassuk a loopot
                                    }
                                }
                            }
                            
                            // Ha még mindig nem történt semmi, és van movement point, akkor valami nem stimmel
                            if (cityOwnerId == 3 || cityOwnerId == 4)
                                Debug.LogWarning($"AIDecisionTree [AI{cityOwnerId}]: Unit {unit.unitType} at {unit.gridPosition}: No action taken but has {unit.movementPoints} MP, breaking to avoid infinite loop");
                        }
                        break;
                    }
                    else
                    {
                        if (cityOwnerId == 3 || cityOwnerId == 4)
                            Debug.Log($"AIDecisionTree [AI{cityOwnerId}]: Unit {unit.unitType} - Change detected: position {positionBefore} -> {unit.gridPosition}, MP {movementPointsBefore} -> {unit.movementPoints}, moved: {moved}, attacked: {attacked}. Continuing loop...");
                    }
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"AIDecisionTree: Exception in ProcessUnitActionsForCityOwner for player {cityOwnerId}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    /// <summary>
    /// Legközelebbi város keresése egy egységhez
    /// </summary>
    private HexCell FindNearestCityForUnit(Unit unit, List<HexCell> cities)
    {
        if (unit == null || cities == null || cities.Count == 0) return null;

        HexCell nearestCity = null;
        int nearestDistance = int.MaxValue;

        foreach (var city in cities)
        {
            if (city == null || !city.hasCity) continue;

            int distance = HexUtils.HexDistance(unit.gridPosition, city.gridPosition);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestCity = city;
            }
        }

        return nearestCity;
    }

    /// <summary>
    /// Egység döntési fa végrehajtása város-specifikus célokkal (saját város körül)
    /// </summary>
    private void ExecuteUnitDecisionForCity(Unit unit, int playerId, HexCell homeCity)
    {
        if (unit == null || !unit.IsAlive() || homeCity == null)
        {
            Debug.LogWarning($"AIDecisionTree: ExecuteUnitDecisionForCity called with invalid parameters - unit: {unit != null}, alive: {unit?.IsAlive()}, homeCity: {homeCity != null}");
            return;
        }
        
        Debug.Log($"AIDecisionTree: ExecuteUnitDecisionForCity for {unit.unitType} (Owner {unit.ownerId}) at {unit.gridPosition}, homeCity at {homeCity.gridPosition} (Owner {homeCity.cityOwnerID})");

        // 1. Van-e támadható ellenség közelben? (bármely ellenség: játékos VAGY más AI)
        // Csak akkor támadunk, ha már felfedeztük az ellenséget (fog of war)
        Unit enemyUnit = FindNearestEnemyUnit(unit, playerId, 5);
        if (enemyUnit != null && unit.CanAttack())
        {
            // Warrior csak akkor támad, ha felfedeztük az ellenséget
            if (unit.unitType == Unit.UnitType.Warrior)
            {
                // Ellenőrizzük, hogy látjuk-e az ellenséget
                if (FogOfWarManager.Instance != null && 
                    FogOfWarManager.Instance.IsCellExploredForPlayer(enemyUnit.gridPosition, playerId))
                {
                    MoveAndAttack(unit, enemyUnit);
                    return;
                }
            }
            else
            {
                // Scout és más egységek is támadhatnak, ha látják az ellenséget
                MoveAndAttack(unit, enemyUnit);
                return;
            }
        }
        
        // 1b. Van-e támadható ellenséges város? (Warrior esetén) - VÉDELEM ELŐSZÖR, aztán támadás
        // Prioritás: 1) Védjük a saját várost (ellenség a saját város területén)
        //           2) Támadjuk a legközelebbi ellenséges várost
        if (unit.unitType == Unit.UnitType.Warrior)
        {
            // VÉDELEM: Először ellenséges egységeket keresünk a SAJÁT város területén
            Unit enemyInHomeTerritory = FindEnemyUnitInCityTerritory(unit, playerId, homeCity);
            if (enemyInHomeTerritory != null && unit.CanAttack())
            {
                // Van ellenséges egység a saját város területén - VÉDJÜK A VÁROST!
                Debug.Log($"AI Warrior {unit.ownerId}: Found enemy unit {enemyInHomeTerritory.unitType} (Owner {enemyInHomeTerritory.ownerId}) in HOME territory at {homeCity.gridPosition}. Defending!");
                MoveAndAttack(unit, enemyInHomeTerritory);
                return;
            }
            
            // Ha nincs ellenség a saját város területén, akkor támadunk
            // WARRIOR AI: Tudja az összes város helyét (cheat mode), támadja a legközelebbit
            HexCell nearestEnemyCity = FindNearestEnemyCityAnywhere(unit, playerId);
            
            if (nearestEnemyCity != null)
            {
                // AGRESSZÍV LOGIKA: Először ellenséges egységeket keresünk a cél város területén
                Unit enemyInTargetTerritory = FindEnemyUnitInCityTerritory(unit, playerId, nearestEnemyCity);
                if (enemyInTargetTerritory != null && unit.CanAttack())
                {
                    // Van ellenséges egység a cél város területén - TÁMADJUK!
                    Debug.Log($"AI Warrior {unit.ownerId}: Found enemy unit {enemyInTargetTerritory.unitType} (Owner {enemyInTargetTerritory.ownerId}) in territory of target city at {nearestEnemyCity.gridPosition}. Attacking!");
                    MoveAndAttack(unit, enemyInTargetTerritory);
                    return;
                }
                
                // Ha nincs ellenséges egység a területen, akkor a várost támadjuk (csak sebezze, ne vegye be)
                // Ha szomszédos a városhoz, támadjuk meg
                int distance = HexUtils.HexDistance(unit.gridPosition, nearestEnemyCity.gridPosition);
                if (distance == 1)
                {
                    // Város támadása (csak sebezze, ne vegye be - a bevétele automatikusan történik, ha az élet 0-ra megy)
                    if (unit.CanAttack())
                    {
                        AttackAndCaptureCity(unit, nearestEnemyCity);
                        return;
                    }
                    // Ha nem tud támadni, mozogjunk, hogy ne ragadjunk meg
                    HexCell fallbackTarget = FindTargetForCityUnit(unit, playerId, homeCity);
                    if (fallbackTarget != null)
                    {
                        MoveTowardsTarget(unit, fallbackTarget);
                        return;
                    }
                }
                
                // Mozgás az ellenséges város felé - de ne rálépve, csak mellette
                Debug.Log($"AI Warrior {unit.ownerId}: Moving towards enemy city at {nearestEnemyCity.gridPosition} (distance: {HexUtils.HexDistance(unit.gridPosition, nearestEnemyCity.gridPosition)})");
                MoveAdjacentToCity(unit, nearestEnemyCity);
                
                // Ha a mozgás után még van MP és szomszédos vagyunk, támadjuk meg
                if (unit.movementPoints > 0)
                {
                    int newDistance = HexUtils.HexDistance(unit.gridPosition, nearestEnemyCity.gridPosition);
                    if (newDistance == 1 && unit.CanAttack())
                    {
                        Debug.Log($"AI Warrior {unit.ownerId}: After movement, adjacent to city. Attacking!");
                        AttackAndCaptureCity(unit, nearestEnemyCity);
                    }
                }
                return;
            }
            else
            {
                // Ha nincs ellenséges város (ez ritka, mert a FindNearestEnemyCityAnywhere mindig talál valamit, ha van)
                // Akkor is mozogjunk - keressünk ellenséges egységeket vagy felfedezési célokat
                Unit distantEnemy = FindNearestEnemyUnit(unit, playerId, 15); // Nagyobb távolság
                if (distantEnemy != null)
                {
                    // Mozgás az ellenséges egység felé
                    Debug.Log($"AI Warrior {unit.ownerId}: No enemy city found, but found distant enemy unit at {distantEnemy.gridPosition}. Moving towards it!");
                    var enemyCell = hexGrid.GetCell(distantEnemy.gridPosition);
                    if (enemyCell != null)
                    {
                        MoveTowardsTarget(unit, enemyCell);
                        return;
                    }
                }
                
                // Ha nincs ellenséges egység sem, akkor mozogjunk, hogy felfedezzük az ellenséges városokat
                HexCell explorationTarget = FindExplorationTargetNearCity(unit, playerId, homeCity);
                if (explorationTarget != null)
                {
                    Debug.Log($"AI Warrior {unit.ownerId}: No enemy city or unit found. Exploring to find enemies at {explorationTarget.gridPosition}!");
                    MoveTowardsTarget(unit, explorationTarget);
                    return;
                }
                
                // Ha még mindig nincs cél, mozogjunk a város körül, hogy ne ragadjunk meg
                HexCell fallbackTarget = FindTargetForCityUnit(unit, playerId, homeCity);
                if (fallbackTarget != null)
                {
                    Debug.Log($"AI Warrior {unit.ownerId}: No specific target found. Moving to fallback target at {fallbackTarget.gridPosition}!");
                    MoveTowardsTarget(unit, fallbackTarget);
                    return;
                }
            }
        }

        // 2. Van-e építhető város hely? (Settler esetén) - max 2 új város (összesen 3)
        if (unit.unitType == Unit.UnitType.Settler)
        {
            // Ellenőrizzük, hogy hány városa van már (max 3 összesen, azaz max 2 új)
            var playerCities = GetAllCitiesForPlayer(playerId);
            if (playerCities.Count >= 3)
            {
                if (DebugSettings.VerboseLogs)
                    Debug.Log($"AI Player {playerId}: Already has {playerCities.Count} cities, max is 3. Settler will not build new city.");
                // Mégis mozogjunk, hogy ne ragadjon meg
                HexCell fallbackTarget = FindTargetForCityUnit(unit, playerId, homeCity);
                if (fallbackTarget != null)
                {
                    MoveTowardsTarget(unit, fallbackTarget);
                }
                return;
            }
            
            HexCell cityLocation = FindCityLocationNearHome(unit, playerId, homeCity);
            if (cityLocation != null)
            {
                if (DebugSettings.VerboseLogs)
                    Debug.Log($"AI Player {playerId}: Settler at {unit.gridPosition} found city location at {cityLocation.gridPosition}");
                MoveAndBuildCity(unit, cityLocation);
                return;
            }
            else
            {
                if (DebugSettings.VerboseLogs)
                    Debug.Log($"AI Player {playerId}: Settler at {unit.gridPosition} could not find suitable city location, moving to explore");
                // Ha nem talál városépítési helyet, mozogjunk tovább, hogy találjunk egyet
                HexCell explorationTarget = FindExplorationTargetNearCity(unit, playerId, homeCity);
                if (explorationTarget != null)
                {
                    MoveTowardsTarget(unit, explorationTarget);
                    return;
                }
            }
        }

        // 3. Van-e építhető javítás? (Builder esetén) - CSAK a saját város területén
        if (unit.unitType == Unit.UnitType.Builder)
        {
            HexCell improvementLocation = FindImprovementLocationForCity(unit, playerId, homeCity);
            if (improvementLocation != null)
            {
                MoveAndBuildImprovement(unit, improvementLocation);
                return;
            }
            else
            {
                // Ha nincs építhető hely, mozogjunk a területen, hogy találjunk egyet
                if (DebugSettings.VerboseLogs)
                    Debug.Log($"AI Player {playerId}: Builder at {unit.gridPosition} could not find improvement location, moving to explore territory");
                HexCell fallbackTarget = FindTargetForCityUnit(unit, playerId, homeCity);
                if (fallbackTarget != null)
                {
                    MoveTowardsTarget(unit, fallbackTarget);
                    return;
                }
            }
        }

        // 4. Van-e felfedezendő terület? (Scout esetén) - civilizációk keresése
        if (unit.unitType == Unit.UnitType.Scout)
        {
            if (playerId == 3 || playerId == 4)
            {
                string msg = $"AIDecisionTree [AI{playerId}]: Scout decision for player {playerId} at {unit.gridPosition}, MP: {unit.movementPoints}, homeCity: {homeCity?.gridPosition}";
                WriteLog(msg);
            }
            
            var scoutCurrentCell = hexGrid.GetCell(unit.gridPosition);
            if (scoutCurrentCell == null)
            {
                if (playerId == 3 || playerId == 4)
                    Debug.LogError($"AIDecisionTree [AI{playerId}]: Scout currentCell is null!");
                return;
            }
            
            // SCOUT MINDIG MOZOG - egyszerűsített logika
            // Először próbáljuk meg közvetlenül egy szomszédra mozgatni (legtávolabbit a várostól)
            if (scoutCurrentCell.neighbors != null && unit.movementPoints > 0)
            {
                // Kizárjuk csak a jelenlegi cellát (a szomszédokra akarunk mozogni!)
                var excludedPositions = new HashSet<Vector3Int>();
                excludedPositions.Add(unit.gridPosition);
                
                var availableNeighbors = scoutCurrentCell.neighbors
                    .Where(n => n != null && 
                               !excludedPositions.Contains(n.gridPosition) &&
                               n.terrainType != HexCell.TerrainType.Water &&
                               n.terrainType != HexCell.TerrainType.Mountain &&
                               unitManager.GetUnitAtPosition(n.gridPosition) == null)
                    .OrderByDescending(n => homeCity != null ? HexUtils.HexDistance(n.gridPosition, homeCity.gridPosition) : 0)
                    .ToList();
                
                if (playerId == 3 || playerId == 4)
                {
                    string msg = $"AIDecisionTree [AI{playerId}]: Scout has {availableNeighbors.Count} available neighbors (excluding current position)";
                    WriteLog(msg);
                }
                
                if (availableNeighbors.Count > 0)
                {
                    var targetNeighbor = availableNeighbors.FirstOrDefault();
                    if (targetNeighbor != null)
                    {
                        if (playerId == 3 || playerId == 4)
                        {
                            string msg = $"AIDecisionTree [AI{playerId}]: Scout directly moving to neighbor at {targetNeighbor.gridPosition}";
                            WriteLog(msg);
                        }
                        
                        // Közvetlen mozgás (egyszerű, pathfinding nélkül)
                        int distance = HexUtils.HexDistance(unit.gridPosition, targetNeighbor.gridPosition);
                        if (distance > 0 && distance <= unit.movementPoints)
                        {
                            Vector3 oldPos = unit.transform != null ? unit.transform.position : Vector3.zero;
                            unit.gridPosition = targetNeighbor.gridPosition;
                            
                            if (targetNeighbor.transform != null && unit.transform != null)
                            {
                                unit.transform.position = targetNeighbor.transform.position + new Vector3(0, 0.2f, 0);
                            }
                            
                            unit.movementPoints = Mathf.Max(0, unit.movementPoints - distance);
                            unit.hasMovedThisTurn = true;
                            
                            if (FogOfWarManager.Instance != null)
                            {
                                FogOfWarManager.Instance.RevealAreaForPlayer(targetNeighbor.gridPosition, 1, unit.ownerId, true);
                            }
                            
                            if (playerId == 3 || playerId == 4)
                            {
                                string msg = $"AIDecisionTree [AI{playerId}]: Scout moved from {oldPos} to {unit.transform.position} (grid: {targetNeighbor.gridPosition}, MP: {unit.movementPoints})";
                                WriteLog(msg);
                            }
                            return;
                        }
                    }
                }
            }
            
            // Ha nincs elérhető szomszéd, próbáljuk meg a régi logikát
            if (playerId == 3 || playerId == 4)
                Debug.LogWarning($"AIDecisionTree [AI{playerId}]: Scout has no available neighbors, trying exploration target");
            
            // Először keressünk ellenséges várost vagy egységet
            HexCell enemyCity = FindNearestEnemyCity(unit, playerId, 20);
            if (enemyCity != null && 
                enemyCity.terrainType != HexCell.TerrainType.Water &&
                enemyCity.terrainType != HexCell.TerrainType.Mountain &&
                enemyCity.gridPosition != unit.gridPosition)
            {
                if (playerId == 3 || playerId == 4)
                    Debug.Log($"AIDecisionTree [AI{playerId}]: Scout found enemy city at {enemyCity.gridPosition}, moving towards it");
                MoveTowardsTarget(unit, enemyCity);
                return;
            }
            
            // Ha nincs ellenséges város, akkor általános felfedezés
            HexCell explorationTarget = FindExplorationTargetNearCity(unit, playerId, homeCity);
            if (explorationTarget != null && 
                explorationTarget.terrainType != HexCell.TerrainType.Water &&
                explorationTarget.terrainType != HexCell.TerrainType.Mountain &&
                explorationTarget.gridPosition != unit.gridPosition)
            {
                if (playerId == 3 || playerId == 4)
                    Debug.Log($"AIDecisionTree [AI{playerId}]: Scout found exploration target at {explorationTarget.gridPosition}, moving towards it");
                MoveTowardsTarget(unit, explorationTarget);
                return;
            }
            
            if (playerId == 3 || playerId == 4)
                Debug.LogWarning($"AIDecisionTree [AI{playerId}]: Scout found no valid targets, but should have moved to neighbor above");
            
            // SCOUT MINDIG MOZOG - még akkor is, ha nincs felfedezési cél
            // Keresünk bármilyen elérhető cellát, ami messzebb van a várostól
            var currentCell = hexGrid.GetCell(unit.gridPosition);
            if (currentCell != null && homeCity != null)
            {
                if (playerId == 3 || playerId == 4)
                    Debug.Log($"AIDecisionTree [AI{playerId}]: Current cell: {currentCell.gridPosition}, terrain: {currentCell.terrainType}, homeCity: {homeCity.gridPosition}, MP: {unit.movementPoints}");
                
                try
                {
                    // Először próbáljuk meg a reachable cells-eket
                    var reachableCells = Pathfinding.GetReachableCells(currentCell, unit.movementPoints);
                    if (playerId == 3 || playerId == 4)
                        Debug.Log($"AIDecisionTree [AI{playerId}]: Found {reachableCells?.Count ?? 0} reachable cells");
                    
                    if (reachableCells != null && reachableCells.Count > 0)
                    {
                        // Kizárjuk csak a jelenlegi cellát (ha több MP van, akkor távolabbi célokat keresünk)
                        var excludedPositions = new HashSet<Vector3Int>();
                        excludedPositions.Add(unit.gridPosition);
                        
                        // Csak akkor zárjuk ki a szomszédokat, ha több MP van és több elérhető cella van
                        // (ha csak 1 MP van, akkor csak a szomszédokra tud menni!)
                        if (unit.movementPoints > 1 && reachableCells.Count > 6)
                        {
                            if (currentCell.neighbors != null)
                            {
                                foreach (var neighbor in currentCell.neighbors)
                                {
                                    if (neighbor != null)
                                    {
                                        excludedPositions.Add(neighbor.gridPosition);
                                    }
                                }
                            }
                        }
                        
                        // Kiszűrjük a víz cellákat és azokat, amelyek víz szomszédokkal rendelkeznek
                        var candidates = reachableCells
                            .Where(cell => cell != null && 
                                          !excludedPositions.Contains(cell.gridPosition) &&
                                          cell.terrainType != HexCell.TerrainType.Water &&
                                          cell.terrainType != HexCell.TerrainType.Mountain &&
                                          !cell.hasCity &&
                                          unitManager.GetUnitAtPosition(cell.gridPosition) == null &&
                                          !HasWaterNeighbors(cell)) // Ne válasszunk cellát, aminek víz szomszédai vannak
                            .OrderByDescending(cell => HexUtils.HexDistance(cell.gridPosition, homeCity.gridPosition))
                            .ToList();
                        
                        if (playerId == 3 || playerId == 4)
                            Debug.Log($"AIDecisionTree [AI{playerId}]: Found {candidates.Count} candidates without water neighbors");
                        
                        if (candidates.Count > 0)
                        {
                            // Vegyük a legtávolabbit a várostól
                            var distantTarget = candidates.FirstOrDefault();
                            if (distantTarget != null)
                            {
                                if (playerId == 3 || playerId == 4)
                                    Debug.Log($"AIDecisionTree [AI{playerId}]: Scout moving to distant cell at {distantTarget.gridPosition} (distance from city: {HexUtils.HexDistance(distantTarget.gridPosition, homeCity.gridPosition)})");
                                MoveTowardsTarget(unit, distantTarget);
                                return;
                            }
                        }
                        else
                        {
                            if (playerId == 3 || playerId == 4)
                                Debug.Log($"AIDecisionTree [AI{playerId}]: No candidates without water neighbors, trying fallback");
                            
                            // Ha nincs víz-mentes cella, akkor is próbáljunk mozogni, de kerüljük a víz közelét
                            var fallbackCandidates = reachableCells
                                .Where(cell => cell != null && 
                                              !excludedPositions.Contains(cell.gridPosition) &&
                                              cell.terrainType != HexCell.TerrainType.Water &&
                                              cell.terrainType != HexCell.TerrainType.Mountain &&
                                              !cell.hasCity &&
                                              unitManager.GetUnitAtPosition(cell.gridPosition) == null)
                                .OrderByDescending(cell => HexUtils.HexDistance(cell.gridPosition, homeCity.gridPosition))
                                .ThenBy(cell => CountWaterNeighbors(cell)) // Kevesebb víz szomszéd = jobb (növekvő sorrend)
                                .ToList();
                            
                            if (playerId == 3 || playerId == 4)
                                Debug.Log($"AIDecisionTree [AI{playerId}]: Found {fallbackCandidates.Count} fallback candidates");
                            
                            if (fallbackCandidates.Count > 0)
                            {
                                var fallbackTarget = fallbackCandidates.FirstOrDefault();
                                if (playerId == 3 || playerId == 4)
                                    Debug.Log($"AIDecisionTree [AI{playerId}]: Scout using fallback target at {fallbackTarget.gridPosition} (water neighbors: {CountWaterNeighbors(fallbackTarget)})");
                                MoveTowardsTarget(unit, fallbackTarget);
                                return;
                            }
                        }
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"AIDecisionTree [AI{playerId}]: Exception in scout reachable cells calculation: {ex.Message}\n{ex.StackTrace}");
                }
                
                // Ha nincs reachable cell, próbáljuk meg a szomszédokat
                if (currentCell.neighbors != null)
                {
                    if (playerId == 3 || playerId == 4)
                    {
                        Debug.Log($"AIDecisionTree [AI{playerId}]: Checking neighbors, currentCell has {currentCell.neighbors.Length} neighbors");
                        // Debug: listázzuk a szomszédokat
                        for (int i = 0; i < currentCell.neighbors.Length; i++)
                        {
                            var n = currentCell.neighbors[i];
                            if (n != null)
                            {
                                Debug.Log($"AIDecisionTree [AI{playerId}]: Neighbor {i}: {n.gridPosition}, terrain: {n.terrainType}, hasUnit: {unitManager.GetUnitAtPosition(n.gridPosition) != null}");
                            }
                        }
                    }
                    
                    try
                    {
                        var availableNeighbors = currentCell.neighbors
                            .Where(n => n != null && 
                                       n.terrainType != HexCell.TerrainType.Water &&
                                       n.terrainType != HexCell.TerrainType.Mountain &&
                                       unitManager.GetUnitAtPosition(n.gridPosition) == null)
                            .OrderByDescending(n => HexUtils.HexDistance(n.gridPosition, homeCity.gridPosition))
                            .ToList();
                        
                        if (playerId == 3 || playerId == 4)
                            Debug.Log($"AIDecisionTree [AI{playerId}]: Scout has {availableNeighbors.Count} available neighbors");
                        
                        if (availableNeighbors.Count > 0)
                        {
                            // Vegyük a legtávolabbit a várostól (nem random, hogy biztosan mozogjon)
                            var targetNeighbor = availableNeighbors.FirstOrDefault();
                            if (targetNeighbor != null)
                            {
                                if (playerId == 3 || playerId == 4)
                                    Debug.Log($"AIDecisionTree [AI{playerId}]: Scout moving to farthest neighbor at {targetNeighbor.gridPosition} (distance from city: {HexUtils.HexDistance(targetNeighbor.gridPosition, homeCity.gridPosition)})");
                                MoveTowardsTarget(unit, targetNeighbor);
                                return;
                            }
                        }
                        else
                        {
                            if (playerId == 3 || playerId == 4)
                                Debug.LogWarning($"AIDecisionTree [AI{playerId}]: Scout has no available neighbors to move to!");
                        }
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogError($"AIDecisionTree [AI{playerId}]: Exception in scout neighbor calculation: {ex.Message}\n{ex.StackTrace}");
                    }
                }
                else
                {
                    if (playerId == 3 || playerId == 4)
                        Debug.LogWarning($"AIDecisionTree [AI{playerId}]: Current cell has no neighbors!");
                }
            }
            else
            {
                if (currentCell == null)
                    Debug.LogWarning($"AIDecisionTree: Scout currentCell is null for player {playerId}!");
                if (homeCity == null)
                    Debug.LogWarning($"AIDecisionTree: Scout homeCity is null for player {playerId}!");
            }
            
            // Utolsó esély: közvetlen szomszéd mozgatás (egyszerű, közvetlen mozgás)
            var finalCurrentCell = hexGrid.GetCell(unit.gridPosition);
            if (finalCurrentCell != null && finalCurrentCell.neighbors != null && unit.movementPoints > 0)
            {
                if (playerId == 3 || playerId == 4)
                    Debug.LogWarning($"AIDecisionTree [AI{playerId}]: Scout fallback - trying direct neighbor movement");
                
                try
                {
                    // Kizárjuk csak a jelenlegi cellát (a szomszédokra akarunk mozogni!)
                    var excludedPositions = new HashSet<Vector3Int>();
                    excludedPositions.Add(unit.gridPosition);
                    
                    var finalNeighbors = finalCurrentCell.neighbors
                        .Where(n => n != null && 
                                   !excludedPositions.Contains(n.gridPosition) && // Ne válasszuk ki a jelenlegi cellát!
                                   n.terrainType != HexCell.TerrainType.Water &&
                                   n.terrainType != HexCell.TerrainType.Mountain &&
                                   unitManager.GetUnitAtPosition(n.gridPosition) == null)
                        .ToList();
                    
                    if (playerId == 3 || playerId == 4)
                        Debug.Log($"AIDecisionTree [AI{playerId}]: Final fallback - found {finalNeighbors.Count} valid neighbors (excluding current position)");
                    
                    if (finalNeighbors.Count > 0)
                    {
                        // Vegyük a legtávolabbit a várostól (nem random, hogy biztosan mozogjon)
                        var targetNeighbor = finalNeighbors
                            .OrderByDescending(n => HexUtils.HexDistance(n.gridPosition, homeCity.gridPosition))
                            .FirstOrDefault();
                        
                        if (targetNeighbor != null)
                        {
                            if (playerId == 3 || playerId == 4)
                                Debug.Log($"AIDecisionTree [AI{playerId}]: Scout using final fallback - moving to farthest neighbor at {targetNeighbor.gridPosition}");
                            
                            // Közvetlen mozgás a szomszédra (egyszerű, nem pathfinding)
                            int distance = HexUtils.HexDistance(unit.gridPosition, targetNeighbor.gridPosition);
                            if (distance <= unit.movementPoints && distance > 0)
                            {
                                Vector3 oldPosition = unit.transform != null ? unit.transform.position : Vector3.zero;
                                unit.gridPosition = targetNeighbor.gridPosition;
                                
                                if (targetNeighbor.transform != null && unit.transform != null)
                                {
                                    unit.transform.position = targetNeighbor.transform.position + new Vector3(0, 0.2f, 0);
                                }
                                
                                unit.movementPoints = Mathf.Max(0, unit.movementPoints - distance);
                                unit.hasMovedThisTurn = true;
                                
                                if (FogOfWarManager.Instance != null)
                                {
                                    FogOfWarManager.Instance.RevealAreaForPlayer(targetNeighbor.gridPosition, 1, unit.ownerId, true);
                                }
                                
                                if (playerId == 3 || playerId == 4)
                                    Debug.Log($"AIDecisionTree [AI{playerId}]: Scout directly moved to {targetNeighbor.gridPosition} (remaining MP: {unit.movementPoints})");
                                return;
                            }
                        }
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"AIDecisionTree [AI{playerId}]: Exception in scout final fallback: {ex.Message}\n{ex.StackTrace}");
                }
            }
            
            // Ha még mindig semmi sem működött, ne csináljunk semmit (várjuk a következő körre)
            if (playerId == 3 || playerId == 4)
                Debug.LogError($"AIDecisionTree [AI{playerId}]: Scout for player {playerId} at {unit.gridPosition} could not move at all!");
            return;
        }

        // 5. Védjük a saját várost vagy támadjuk az ellenséget (bármely ellenség)
        HexCell target = FindTargetForCityUnit(unit, playerId, homeCity);
        if (target != null && target != homeCity)
        {
            MoveTowardsTarget(unit, target);
        }
        else
        {
            // Többi unit esetén: ha nincs cél, maradjunk a város közelében
            if (unit.unitType != Unit.UnitType.Scout)
            {
                int distanceFromHome = HexUtils.HexDistance(unit.gridPosition, homeCity.gridPosition);
                if (distanceFromHome > 2)
                {
                    // Ha túl messze vagyunk, menjünk vissza a városhoz
                    MoveTowardsTarget(unit, homeCity);
                }
                // Ha közel vagyunk és nincs más cél, ne mozogjunk (várjuk a következő körre)
            }
        }
    }

    /// <summary>
    /// Javítás hely keresése egy adott város területén
    /// </summary>
    private HexCell FindImprovementLocationForCity(Unit builder, int playerId, HexCell homeCity)
    {
        var territory = territoryManager.GetTerritoriesByOwner(playerId);
        var currentCell = hexGrid.GetCell(builder.gridPosition);
        
        if (currentCell == null || homeCity == null)
        {
            Debug.LogWarning($"AIDecisionTree: FindImprovementLocationForCity - currentCell or homeCity is null for player {playerId}");
            return null;
        }

        Debug.Log($"AIDecisionTree: FindImprovementLocationForCity for player {playerId} - territory has {territory.Count} cells, builder at {builder.gridPosition}, homeCity at {homeCity.gridPosition}");

        // Csak a területen belül keresünk építhető helyet
        var territoryCandidates = new List<HexCell>();
        
        foreach (var cell in territory)
        {
            if (cell == null) continue;
            if (cell.improvement != HexCell.ImprovementType.None) continue;
            if (cell.hasCity) continue; // Ne építsünk városra!
            
            bool canBuildFarm = cell.CanBuildImprovement(HexCell.ImprovementType.Farm);
            bool canBuildSawmill = cell.CanBuildImprovement(HexCell.ImprovementType.Sawmill);
            bool canBuildMine = cell.CanBuildImprovement(HexCell.ImprovementType.Mine);
            
            if (canBuildFarm || canBuildSawmill || canBuildMine)
            {
                // A builder szomszédos celláról is építhet (distance <= 1)
                int distance = HexUtils.HexDistance(builder.gridPosition, cell.gridPosition);
                if (distance <= 1)
                {
                    // Ha szomszédos, azonnal építhet
                    territoryCandidates.Add(cell);
                    Debug.Log($"AIDecisionTree: Found buildable location at {cell.gridPosition} for player {playerId} (adjacent, Farm: {canBuildFarm}, Sawmill: {canBuildSawmill}, Mine: {canBuildMine})");
                }
                else
                {
                    // Ha nem szomszédos, ellenőrizzük, hogy elérhető-e
                    var reachableCells = Pathfinding.GetReachableCells(currentCell, builder.movementPoints);
                    if (reachableCells != null && reachableCells.Contains(cell))
                    {
                        territoryCandidates.Add(cell);
                        Debug.Log($"AIDecisionTree: Found buildable location at {cell.gridPosition} for player {playerId} (reachable, Farm: {canBuildFarm}, Sawmill: {canBuildSawmill}, Mine: {canBuildMine})");
                    }
                    else
                    {
                        Debug.Log($"AIDecisionTree: Cell at {cell.gridPosition} is buildable but not reachable (distance: {distance}, MP: {builder.movementPoints})");
                    }
                }
            }
        }
        
        // Ha van építhető hely a területen belül, használjuk azt
        if (territoryCandidates.Count > 0)
        {
            var selected = territoryCandidates.OrderBy(c => HexUtils.HexDistance(builder.gridPosition, c.gridPosition)).FirstOrDefault();
            Debug.Log($"AIDecisionTree: Selected improvement location at {selected.gridPosition} for player {playerId}");
            return selected;
        }

        Debug.LogWarning($"AIDecisionTree: No buildable location found in territory for player {playerId} (territory size: {territory.Count})");
        return null;
    }

    /// <summary>
    /// Felfedezési cél keresése egy város közelében
    /// </summary>
    private HexCell FindExplorationTargetNearCity(Unit scout, int playerId, HexCell homeCity)
    {
        var currentCell = hexGrid.GetCell(scout.gridPosition);
        if (currentCell == null) return null;

        var reachableCells = Pathfinding.GetReachableCells(currentCell, scout.movementPoints);
        if (reachableCells == null || reachableCells.Count == 0) return null;

        // Szűrjük ki csak a jelenlegi cellát (ha több MP van, akkor távolabbi célokat keresünk)
        var excludedPositions = new HashSet<Vector3Int>();
        excludedPositions.Add(scout.gridPosition);
        
        // Csak akkor zárjuk ki a szomszédokat, ha több MP van és több elérhető cella van
        if (scout.movementPoints > 1 && reachableCells.Count > 6)
        {
            if (currentCell.neighbors != null)
            {
                foreach (var neighbor in currentCell.neighbors)
                {
                    if (neighbor != null)
                    {
                        excludedPositions.Add(neighbor.gridPosition);
                    }
                }
            }
        }

        // Először keressünk felfedezetlen területet (bárhol, nem csak a város körül)
        foreach (var cell in reachableCells)
        {
            if (cell == null) continue;
            if (excludedPositions.Contains(cell.gridPosition)) continue;
            if (cell.terrainType == HexCell.TerrainType.Water || 
                cell.terrainType == HexCell.TerrainType.Mountain) continue;

            // Nincs távolsági korlát - a scout bárhova mehet felfedezéshez
            if (FogOfWarManager.Instance != null)
            {
                var fogState = FogOfWarManager.Instance.GetFogState(cell.gridPosition);
                if (fogState == FogOfWarManager.FogState.Unexplored)
                {
                    return cell;
                }
            }
        }

        // Ha nincs felfedezetlen terület, keressünk bármilyen elérhető cellát, ami messzebb van a várostól
        var sortedCells = reachableCells
            .Where(cell => cell != null && 
                          !excludedPositions.Contains(cell.gridPosition) &&
                          cell.terrainType != HexCell.TerrainType.Water &&
                          cell.terrainType != HexCell.TerrainType.Mountain &&
                          !cell.hasCity)
            .OrderByDescending(cell => HexUtils.HexDistance(cell.gridPosition, homeCity.gridPosition))
            .ToList();
        
        // Vegyük a legtávolabbit (nincs felső korlát, csak a reachable cells korlátozza)
        if (sortedCells.Count > 0)
        {
            // Preferáljuk a távolabbi cellákat, de ne túl messzire (max 20 hex)
            foreach (var cell in sortedCells)
            {
                int distanceFromCity = HexUtils.HexDistance(cell.gridPosition, homeCity.gridPosition);
                if (distanceFromCity > 3) // Legalább 3 hex távolságban
                {
                    return cell;
                }
            }
            
            // Ha nincs ilyen, akkor is adjunk vissza valamit (legtávolabbit)
            return sortedCells.FirstOrDefault();
        }

        return null;
    }

    /// <summary>
    /// Ellenőrzi, hogy egy cellának van-e víz szomszédja
    /// </summary>
    private bool HasWaterNeighbors(HexCell cell)
    {
        if (cell == null || cell.neighbors == null) return false;
        
        foreach (var neighbor in cell.neighbors)
        {
            if (neighbor != null && neighbor.terrainType == HexCell.TerrainType.Water)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Megszámolja, hogy egy cellának hány víz szomszédja van
    /// </summary>
    private int CountWaterNeighbors(HexCell cell)
    {
        if (cell == null || cell.neighbors == null) return 0;
        
        int count = 0;
        foreach (var neighbor in cell.neighbors)
        {
            if (neighbor != null && neighbor.terrainType == HexCell.TerrainType.Water)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>
    /// Cél keresése egy város egységének (saját város körül, de ellenségeket is támad)
    /// </summary>
    private HexCell FindTargetForCityUnit(Unit unit, int playerId, HexCell homeCity)
    {
        if (unit == null || homeCity == null) return null;

        // Ha Warrior, keressünk ellenséges egységet vagy várost
        if (unit.unitType == Unit.UnitType.Warrior)
        {
            // Először ellenséges egységet keresünk
            Unit enemyUnit = FindNearestEnemyUnit(unit, playerId, 10);
            if (enemyUnit != null)
            {
                return hexGrid.GetCell(enemyUnit.gridPosition);
            }

            // Ha nincs ellenséges egység, keressünk ellenséges várost
            HexCell enemyCity = FindNearestEnemyCity(unit, playerId, 15);
            if (enemyCity != null)
            {
                return enemyCity;
            }
        }

        // Egyébként védjük a saját várost - maradjunk a közelében
        // De ha van ellenség közelben, támadjuk azt
        Unit nearbyEnemy = FindNearestEnemyUnit(unit, playerId, 5);
        if (nearbyEnemy != null)
        {
            return hexGrid.GetCell(nearbyEnemy.gridPosition);
        }

        // Ha nincs ellenség, maradjunk a saját város közelében
        return homeCity;
    }
}



