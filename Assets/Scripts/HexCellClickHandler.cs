using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.EventSystems;

public class HexCellClickHandler : MonoBehaviour
{
    private Camera mainCamera;
    private HexGrid hexGrid;
    private Unit selectedUnit;
    private UIManager uiManager;
    private System.Collections.Generic.List<HexCell> highlightedCells = new System.Collections.Generic.List<HexCell>();
    private System.Collections.Generic.List<HexCell> attackHighlightedCells = new System.Collections.Generic.List<HexCell>();
    [Header("Cursors")]
    public Texture2D attackCursor;
    public Texture2D moveCursor;
    private Vector2 cursorHotspot = Vector2.zero;
    private System.Collections.Generic.List<HexCell> cachedReachable = new System.Collections.Generic.List<HexCell>();
    private HexCell cachedStartCell;
    private LineRenderer pathPreview;
    private HexCell[] cachedAllCells; // Cache all cells to avoid repeated FindObjectsByType calls
    private bool inputSystemError = false; // Flag az Input rendszer hibájának jelzésére
    private float inputErrorCooldown = 0f; // Cooldown idő az Input rendszer újrapróbálásához

    private void Start()
    {
        mainCamera = Camera.main;
        hexGrid = FindAnyObjectByType<HexGrid>();
        uiManager = FindAnyObjectByType<UIManager>();

        if (uiManager == null)
        {
            Debug.LogError("UIManager not found in scene!");
        }
        
        if (hexGrid == null)
        {
            Debug.LogError("HexGrid not found in scene!");
        }
        
        if (mainCamera == null)
        {
            Debug.LogError("Main camera not found in scene!");
        }
        var lrObj = new GameObject("PathPreview");
        lrObj.transform.SetParent(transform);
        pathPreview = lrObj.AddComponent<LineRenderer>();
        pathPreview.startWidth = 0.1f;
        pathPreview.endWidth = 0.1f;
        pathPreview.material = new Material(Shader.Find("Sprites/Default"));
        pathPreview.startColor = new Color(0.0f, 1.0f, 1.0f, 1.0f); // Bright cyan
        pathPreview.endColor = new Color(0.0f, 1.0f, 1.0f, 1.0f); // Bright cyan
        pathPreview.sortingOrder = 10; // Render above everything else
        pathPreview.positionCount = 0;
        pathPreview.enabled = false;
    }

    private void Update()
    {
        // Ha az Input rendszer hibás állapotban van, várjunk egy kicsit
        if (inputSystemError)
        {
            inputErrorCooldown -= Time.deltaTime;
            if (inputErrorCooldown <= 0f)
            {
                inputSystemError = false; // Próbáljuk újra
            }
            else
            {
                return; // Ne próbáljuk meg használni az Input rendszert
            }
        }
        
        // Prevent map clicks when clicking on UI, and clear preview
        // Ha az Input rendszer hibás, ne ellenőrizzük az EventSystem-t sem
        bool isOverUI = false;
        if (!inputSystemError)
        {
            try
            {
                if (EventSystem.current != null)
                {
                    isOverUI = EventSystem.current.IsPointerOverGameObject();
                }
            }
            catch (System.Exception e)
            {
                // EventSystem hiba esetén letiltjuk az Input kezelést
                inputSystemError = true;
                inputErrorCooldown = 1f;
                if (DebugSettings.VerboseLogs)
                    Debug.LogWarning($"EventSystem check failed: {e.Message}");
                isOverUI = false;
            }
        }
        
        if (isOverUI)
        {
            if (pathPreview != null)
            {
                pathPreview.positionCount = 0;
                pathPreview.enabled = false;
            }
            return;
        }

        // Test methods disabled - removed for production
        // if (Input.GetKeyDown(KeyCode.B))
        // {
        //     TestBuildImprovement();
        // }
        // if (Input.GetKeyDown(KeyCode.C))
        // {
        //     TestCombat();
        // }
        // if (Input.GetKeyDown(KeyCode.A))
        // {
        //     CreateAITestUnits();
        // }

        // Path preview and cursor updates - csak akkor, ha az Input rendszer rendben van
        if (!inputSystemError)
        {
            try
            {
                Vector3 hoverMousePos = Vector3.zero;
                try
                {
                    if (Input.mousePresent)
                    {
                        hoverMousePos = Input.mousePosition;
                    }
                }
                catch
                {
                    // Ha a mousePosition olvasás hibát ad, letiltjuk az Input kezelést
                    inputSystemError = true;
                    inputErrorCooldown = 1f;
                    return;
                }
                
                Ray hoverRay = mainCamera != null ? mainCamera.ScreenPointToRay(hoverMousePos) : new Ray();
            RaycastHit hoverHit;
            if (mainCamera != null && Physics.Raycast(hoverRay, out hoverHit))
            {
                var hoverCell = hoverHit.collider.GetComponent<HexCell>();
                
                // Update path preview if unit is selected and hovering over a reachable cell
                if (selectedUnit != null && hoverCell != null && highlightedCells.Contains(hoverCell))
                {
                    UpdatePathPreview(selectedUnit, hoverCell);
                    Cursor.SetCursor(moveCursor != null ? moveCursor : null, cursorHotspot, CursorMode.Auto);
                }
                else if (hoverCell != null && attackHighlightedCells.Contains(hoverCell))
                {
                    // Show red path preview to attack target
                    if (selectedUnit != null)
                    {
                        UpdateAttackPathPreview(selectedUnit, hoverCell);
                    }
                    Cursor.SetCursor(attackCursor != null ? attackCursor : null, cursorHotspot, CursorMode.Auto);
                }
                else
                {
                    ClearPathPreview();
                    Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                }
            }
            else
            {
                ClearPathPreview();
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }
            }
            catch (System.Exception e)
            {
                // Raycast hiba esetén letiltjuk az Input kezelést
                inputSystemError = true;
                inputErrorCooldown = 1f;
                if (DebugSettings.VerboseLogs)
                    Debug.LogWarning($"Raycast failed: {e.Message}");
            }
        }

        // Biztonságos egér gomb ellenőrzés
        try
        {
            // Ellenőrizzük, hogy az Input rendszer rendben van-e
            if (!Input.mousePresent)
            {
                inputSystemError = true;
                inputErrorCooldown = 1f; // Várjunk 1 másodpercet
                return;
            }
            
            // További ellenőrzés: biztosítjuk, hogy az Input rendszer elérhető
            try
            {
                var testPos = Input.mousePosition;
                if (float.IsNaN(testPos.x) || float.IsNaN(testPos.y) || float.IsNaN(testPos.z))
                {
                    inputSystemError = true;
                    inputErrorCooldown = 1f; // Várjunk 1 másodpercet
                    return;
                }
            }
            catch
            {
                inputSystemError = true;
                inputErrorCooldown = 1f; // Várjunk 1 másodpercet
                return;
            }
            
            // Csak akkor feldolgozzuk, ha nincs UI felett
            if (isOverUI) return;
            
            // Csak akkor dolgozzuk fel, ha valóban kattintás történt
            bool mouseButtonDown = false;
            try
            {
                mouseButtonDown = Input.GetMouseButtonDown(0); // Left mouse button
            }
            catch
            {
                // Ha az Input.GetMouseButtonDown hibát ad, ne csináljunk semmit
                inputSystemError = true;
                inputErrorCooldown = 1f; // Várjunk 1 másodpercet
                return;
            }
            
            if (mouseButtonDown)
            {
                if (mainCamera == null)
                {
                    Debug.LogError("Main camera not found!");
                    return;
                }

                Vector3 mousePos = Vector3.zero;
                try
                {
                    mousePos = Input.mousePosition;
                }
                catch
                {
                    // Ha a mousePosition olvasás hibát ad, ne csináljunk semmit
                    return;
                }

                Ray ray = mainCamera.ScreenPointToRay(mousePos);
                RaycastHit hit;

                if (Physics.Raycast(ray, out hit))
                {
                    HexCell cell = hit.collider.GetComponent<HexCell>();
                    if (cell != null)
                    {
                        // Check for unit on this cell
                        Unit unit = UnitManager.Instance?.GetUnitAtPosition(cell.gridPosition);
                        if (unit != null && unit.ownerId == 1)
                        {
                            selectedUnit = unit;
                            Debug.Log($"Selected unit at {cell.gridPosition}");
                            ClearHighlights();
                            var startCell = hexGrid.GetCell(selectedUnit.gridPosition);
                            cachedStartCell = startCell;
                            // Disable expensive pathfinding to prevent freezing
                            // cachedReachable = Pathfinding.GetReachableCells(startCell, selectedUnit.movementPoints);
                            // cachedCameFrom = Pathfinding.ComputePredecessors(startCell, selectedUnit.movementPoints);
                            // Fast highlighting: only check immediate neighbors + pathfinding for distant cells
                            var reachableCells = Pathfinding.GetReachableCells(startCell, selectedUnit.movementPoints);
                            int highlightedCount = 0;
                            
                            foreach (var reachableCell in reachableCells)
                            {
                                // Check if cell is occupied by friendly unit (can't move there)
                                var unitAtCell = UnitManager.Instance != null ? UnitManager.Instance.GetUnitAtPosition(reachableCell.gridPosition) : null;
                                if (unitAtCell != null && unitAtCell.ownerId == selectedUnit.ownerId)
                                    continue;
                                
                                reachableCell.SetHighlightType(HexCell.HighlightType.Move);
                                highlightedCells.Add(reachableCell);
                                highlightedCount++;
                            }
                            
                            // Find attackable cells (enemy units and cities within attack range)
                            // Attack range is 1 hex (adjacent cells)
                            // Note: For cities, highlight the city cell itself (but unit won't step on it)
                            if (selectedUnit.CanAttack())
                            {
                                int attackRange = 1; // Adjacent cells only
                                var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
                                int attackHighlightCount = 0;
                                
                                foreach (var attackCell in allCells)
                                {
                                    if (attackCell == null) continue;
                                    
                                    // Check if cell is within attack range
                                    int distance = HexDistance(selectedUnit.gridPosition, attackCell.gridPosition);
                                    if (distance > attackRange) continue;
                                    
                                    bool isAttackable = false;
                                    
                                    // Check if there's an enemy unit on this cell
                                    var enemyUnit = UnitManager.Instance != null ? UnitManager.Instance.GetUnitAtPosition(attackCell.gridPosition) : null;
                                    if (enemyUnit != null && enemyUnit.ownerId != selectedUnit.ownerId)
                                    {
                                        isAttackable = true;
                                    }
                                    
                                    // Check if there's an enemy city on this cell (only warriors can attack cities)
                                    // Highlight the city cell itself, but unit will stay adjacent
                                    if (!isAttackable && selectedUnit.unitType == Unit.UnitType.Warrior && 
                                        attackCell.hasCity && attackCell.cityOwnerID != selectedUnit.ownerId && attackCell.cityOwnerID > 0)
                                    {
                                        isAttackable = true;
                                    }
                                    
                                    if (isAttackable)
                                    {
                                        attackCell.SetHighlightType(HexCell.HighlightType.Attack);
                                        attackHighlightedCells.Add(attackCell);
                                        attackHighlightCount++;
                                    }
                                }
                                
                                if (DebugSettings.VerboseLogs)
                                    Debug.Log($"Found {attackHighlightCount} attackable cells (units and cities)");
                            }
                            
                            // Update fog of war to show highlighting through fog
                            if (FogOfWarManager.Instance != null)
                            {
                                FogOfWarManager.Instance.OnHighlightingChanged();
                            }
                            Debug.Log($"Unit has {selectedUnit.movementPoints} movement points, highlighted {highlightedCount} cells");
                            // Show Build City button if settler
                            if (uiManager != null)
                            {
                                uiManager.SetBuildCityButtonVisible(selectedUnit.unitType == Unit.UnitType.Settler);
                                // Show building buttons if builder is on suitable terrain
                                bool showSawmill = false;
                                bool showFarm = false;
                                bool showMine = false;
                                if (selectedUnit.unitType == Unit.UnitType.Builder)
                                {
                                    HexCell builderCell = hexGrid.GetCell(selectedUnit.gridPosition);
                                    if (builderCell != null)
                                    {
                                        showSawmill = builderCell.CanBuildImprovement(HexCell.ImprovementType.Sawmill);
                                        showFarm = builderCell.CanBuildImprovement(HexCell.ImprovementType.Farm);
                                        showMine = builderCell.CanBuildImprovement(HexCell.ImprovementType.Mine);
                                    }
                                }
                                uiManager.SetBuildSawmillButtonVisible(showSawmill);
                                uiManager.SetBuildFarmButtonVisible(showFarm);
                                uiManager.SetBuildMineButtonVisible(showMine);
                            }
                            // TODO: Highlight possible moves
                        }
                        else
                        {
                            // If a unit is selected and this cell is in range, move the unit
                            // If attack highlight and enemy on cell, attack directly
                            if (selectedUnit != null && attackHighlightedCells.Contains(cell))
                            {
                                var enemy = UnitManager.Instance != null ? UnitManager.Instance.GetUnitAtPosition(cell.gridPosition) : null;
                                if (enemy != null && enemy.ownerId != selectedUnit.ownerId)
                                {
                                    // Attack enemy unit
                                    CombatManager.Instance.InitiateCombat(selectedUnit, enemy);
                                    selectedUnit.hasAttackedThisTurn = true;
                                    if (uiManager != null)
                                        uiManager.SetBuildCityButtonVisible(false);
                                    selectedUnit = null;
                                    ClearHighlights();
                                    return;
                                }
                                
                                // Check if there's an enemy city on this cell (only warriors can attack cities)
                                // Click on city to attack it (unit stays adjacent, doesn't move onto city)
                                if (selectedUnit.unitType == Unit.UnitType.Warrior && 
                                    cell.hasCity && cell.cityOwnerID != selectedUnit.ownerId && cell.cityOwnerID > 0)
                                {
                                    // Check if unit is adjacent to the city (distance == 1)
                                    int distance = HexDistance(selectedUnit.gridPosition, cell.gridPosition);
                                    if (distance == 1)
                                    {
                                        // Attack enemy city (unit stays in place, doesn't move onto city)
                                        AttackCity(selectedUnit, cell);
                                        selectedUnit.hasAttackedThisTurn = true;
                                        if (uiManager != null)
                                            uiManager.SetBuildCityButtonVisible(false);
                                        selectedUnit = null;
                                        ClearHighlights();
                                        return;
                                    }
                                    else
                                    {
                                        // Move adjacent to the city first, then attack if possible
                                        MoveAdjacentToCityAndAttack(selectedUnit, cell);
                                        selectedUnit = null;
                                        ClearHighlights();
                                        return;
                                    }
                                }
                            }

                            if (selectedUnit != null && IsCellInMoveRange(selectedUnit, cell))
                            {
                                // Allow movement to unexplored areas for exploration
                                // Only block movement to completely impassable terrain
                                if (cell.terrainType == HexCell.TerrainType.Water || cell.terrainType == HexCell.TerrainType.Mountain)
                                {
                                    Debug.Log("Cannot move to impassable terrain!");
                                    return;
                                }
                                
                                // Only move the unit, do NOT auto-build city for settlers
                                MoveUnitToCell(selectedUnit, cell);
                                // Hide Build City button after move
                                if (uiManager != null)
                                    uiManager.SetBuildCityButtonVisible(false);
                                selectedUnit = null;
                                ClearHighlights();
                                if (pathPreview != null)
                                {
                                    pathPreview.positionCount = 0;
                                    pathPreview.enabled = false;
                                }
                            }
                            else
                            {
                                // Deselect unit and hide all building buttons
                                selectedUnit = null;
                                if (uiManager != null)
                                {
                                    uiManager.SetBuildCityButtonVisible(false);
                                    uiManager.SetBuildSawmillButtonVisible(false);
                                    uiManager.SetBuildFarmButtonVisible(false);
                                    uiManager.SetBuildMineButtonVisible(false);
                                }
                                ClearHighlights();
                                if (pathPreview != null)
                                {
                                    pathPreview.positionCount = 0;
                                    pathPreview.enabled = false;
                                }
                                if (uiManager != null)
                                {
                                    uiManager.OnCellSelected(cell);
                                }
                                else
                                {
                                    Debug.LogError("UIManager is null when trying to select cell!");
                                }
                            }
                        }
                    }
                    else
                    {
                        // Raycast talált valamit, de nem HexCell
                        if (DebugSettings.VerboseLogs)
                            Debug.Log("Clicked on something that's not a hex cell");
                        if (uiManager != null)
                        {
                            uiManager.OnCellSelected(null);
                        }
                        // Clear selection and path preview on non-hex click
                        selectedUnit = null;
                        ClearHighlights();
                        if (pathPreview != null)
                        {
                            pathPreview.positionCount = 0;
                            pathPreview.enabled = false;
                        }
                    }
                }
                else
                {
                    // Raycast nem talált semmit - üres területre kattintottunk
                    if (DebugSettings.VerboseLogs)
                        Debug.Log("Clicked on empty space");
                    if (uiManager != null)
                    {
                        uiManager.OnCellSelected(null);
                    }
                    // Clear selection and path preview on empty click
                    selectedUnit = null;
                    ClearHighlights();
                    if (pathPreview != null)
                    {
                        pathPreview.positionCount = 0;
                        pathPreview.enabled = false;
                    }
                }
            }
            // Nincs else ág - csak akkor dolgozzuk fel, ha valóban kattintás történt
        }
        catch (System.Exception e)
        {
            // Input hiba esetén letiltjuk az Input kezelést egy rövid ideig
            inputSystemError = true;
            inputErrorCooldown = 2f; // Várjunk 2 másodpercet
            
            // Csak akkor logoljuk, ha nem egy ismert hiba
            if (!e.Message.Contains("ReleaseButton") && !e.Message.Contains("buttonId"))
            {
                if (DebugSettings.VerboseLogs)
                    Debug.LogWarning($"Input handling error: {e.Message}");
            }
        }
    }

    private void ClearHighlights()
    {
        if (highlightedCells != null && highlightedCells.Count > 0)
        {
            foreach (var c in highlightedCells)
            {
                if (c != null) c.SetHighlightType(HexCell.HighlightType.None);
            }
            highlightedCells.Clear();
        }
        if (attackHighlightedCells != null && attackHighlightedCells.Count > 0)
        {
            foreach (var c in attackHighlightedCells)
            {
                if (c != null) c.SetHighlightType(HexCell.HighlightType.None);
            }
            attackHighlightedCells.Clear();
        }
        
        // Update fog of war when highlights are cleared
        if (FogOfWarManager.Instance != null)
        {
            FogOfWarManager.Instance.OnHighlightingChanged();
        }
    }

    private bool IsCellInMoveRange(Unit unit, HexCell targetCell)
    {
        int dist = HexDistance(unit.gridPosition, targetCell.gridPosition);
        if (!(dist <= unit.movementPoints && unit.movementPoints > 0)) return false;
        
        // Block movement onto cells with cities (units cannot step on cities, only next to them)
        if (targetCell.hasCity) return false;
        
        // Block movement onto friendly-occupied tiles
        var occ = UnitManager.Instance != null ? UnitManager.Instance.GetUnitAtPosition(targetCell.gridPosition) : null;
        if (occ != null && occ.ownerId == unit.ownerId) return false;
        return true;
    }

    private int HexDistance(Vector3Int a, Vector3Int b)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dy = Mathf.Abs(a.y - b.y);
        int dz = Mathf.Abs(a.z - b.z);
        return (dx + dy + dz) / 2;
    }

    /// <summary>
    /// Mozgás város mellé (nem rá) és támadás, ha lehetséges
    /// </summary>
    private void MoveAdjacentToCityAndAttack(Unit unit, HexCell cityCell)
    {
        if (unit == null || cityCell == null || !cityCell.hasCity) return;
        
        // Ha már szomszédos vagyunk, támadjuk meg
        int currentDistance = HexDistance(unit.gridPosition, cityCell.gridPosition);
        if (currentDistance == 1 && unit.CanAttack())
        {
            AttackCity(unit, cityCell);
            return;
        }
        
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
                var unitAtPos = UnitManager.Instance != null ? UnitManager.Instance.GetUnitAtPosition(neighbor.gridPosition) : null;
                if (unitAtPos != null && unitAtPos.ownerId == unit.ownerId) continue; // Friendly unit
                
                int distance = HexDistance(unit.gridPosition, neighbor.gridPosition);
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
            Vector3Int oldPosition = unit.gridPosition;
            MoveUnitToCell(unit, bestAdjacentCell);
            
            // Ha mozgás után szomszédos vagyunk és tudunk támadni, támadjuk meg
            int newDistance = HexDistance(unit.gridPosition, cityCell.gridPosition);
            if (newDistance == 1 && unit.CanAttack() && unit.movementPoints > 0)
            {
                AttackCity(unit, cityCell);
            }
        }
        else
        {
            Debug.Log($"Cannot find adjacent cell to city at {cityCell.gridPosition} for unit at {unit.gridPosition}");
        }
    }

    /// <summary>
    /// Város támadása játékos által
    /// </summary>
    private void AttackCity(Unit warrior, HexCell enemyCity)
    {
        if (warrior == null || enemyCity == null || !enemyCity.hasCity) return;
        if (enemyCity.cityOwnerID == warrior.ownerId) return; // Saját város
        if (!warrior.CanAttack()) return; // Nem tud támadni ebben a körben
        
        // Ellenőrizzük, hogy szomszédos-e a városhoz (nem rálépve)
        int distance = HexDistance(warrior.gridPosition, enemyCity.gridPosition);
        if (distance != 1)
        {
            Debug.LogWarning($"Warrior at {warrior.gridPosition} is not adjacent to city at {enemyCity.gridPosition} (distance: {distance})");
            return;
        }
        
        int oldOwnerId = enemyCity.cityOwnerID;
        
        // Város támadása - csökkentjük az életet
        int damage = warrior.GetAttackPower();
        enemyCity.TakeCityDamage(damage);
        warrior.hasAttackedThisTurn = true;
        
        Debug.Log($"Player Warrior at {warrior.gridPosition} attacked city at {enemyCity.gridPosition} (Owner {oldOwnerId}) for {damage} damage. City health: {enemyCity.cityCurrentHealth}/{enemyCity.cityMaxHealth}");
        
        // Ha a város élete 0-ra megy, akkor elfoglaljuk
        if (enemyCity.IsCityDestroyed())
        {
            Debug.Log($"Player Warrior at {warrior.gridPosition} capturing city at {enemyCity.gridPosition} from player {oldOwnerId}");
            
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
            var territoryManager = TerritoryManager.Instance;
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
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        var playerCities = allCells.Where(c => c != null && c.hasCity && c.cityOwnerID == playerId).ToList();
        
        // Ha nincs város, töröljük az egységeit
        if (playerCities.Count == 0)
        {
            Debug.Log($"Player {playerId} has no cities left! Removing all units.");
            
            if (UnitManager.Instance != null)
            {
                var playerUnits = UnitManager.Instance.GetUnitsForOwner(playerId);
                if (playerUnits != null && playerUnits.Count > 0)
                {
                    // Töröljük az egységeket (másolatot készítünk, mert a lista módosulhat)
                    var unitsToRemove = new List<Unit>(playerUnits);
                    foreach (var unit in unitsToRemove)
                    {
                        if (unit != null)
                        {
                            UnitManager.Instance.RemoveUnit(unit);
                        }
                    }
                    Debug.Log($"Removed {unitsToRemove.Count} units from defeated player {playerId}");
                }
            }
        }
    }

    private void MoveUnitToCell(Unit unit, HexCell cell)
    {
        if (unit != null && cell != null)
        {
            int dist = HexDistance(unit.gridPosition, cell.gridPosition);
            if (dist <= unit.movementPoints)
            {
                // Check if there's an enemy unit on the target cell
                Unit enemyUnit = UnitManager.Instance != null ? UnitManager.Instance.GetUnitAtPosition(cell.gridPosition) : null;
                if (enemyUnit != null && enemyUnit.ownerId != unit.ownerId)
                {
                    // Combat initiated!
                    Debug.Log($"Unit from civilization {unit.ownerId} is attacking unit from civilization {enemyUnit.ownerId}!");
                    CombatManager.Instance.AutoResolveCombat(unit, enemyUnit);
                    return; // Don't move if combat occurs
                }
                
                // Block moving onto cells with cities (units cannot step on cities, only next to them)
                if (cell.hasCity)
                {
                    Debug.Log("Cannot move onto a tile with a city!");
                    return;
                }
                
                // Block moving onto friendly unit
                if (enemyUnit != null && enemyUnit.ownerId == unit.ownerId)
                {
                    Debug.Log("Cannot move onto a tile occupied by a friendly unit");
                    return;
                }

                Vector3Int oldPosition = unit.gridPosition;
                
                // Find path and reveal areas along the path
                if (FogOfWarManager.Instance != null && unit.ownerId == 1) // Only for player units
                {
                    var startCell = hexGrid.GetCell(oldPosition);
                    var path = Pathfinding.FindPath(startCell, cell);
                    
                    if (path != null && path.Count > 0)
                    {
                        // Reveal area around each cell in the path
                        foreach (var pathCell in path)
                        {
                            if (pathCell != null)
                            {
                                FogOfWarManager.Instance.RevealArea(pathCell.gridPosition, 1, true);
                            }
                        }
                    }
                    else
                    {
                        // Fallback: reveal area around start and end positions
                        FogOfWarManager.Instance.RevealArea(oldPosition, 1, true);
                        FogOfWarManager.Instance.RevealArea(cell.gridPosition, 1, true);
                    }
                    
                    // Update fog visuals after revealing areas
                    FogOfWarManager.Instance.UpdateFogVisuals();
                }
                
                unit.gridPosition = cell.gridPosition;
                unit.transform.position = cell.transform.position + new Vector3(0, 0.2f, 0);
                unit.movementPoints -= dist;
                unit.hasMovedThisTurn = true;
                Debug.Log($"Unit moved to {cell.gridPosition}");
                
                // Hide all building buttons after unit moves
                if (uiManager != null)
                {
                    uiManager.SetBuildCityButtonVisible(false);
                    uiManager.SetBuildSawmillButtonVisible(false);
                    uiManager.SetBuildFarmButtonVisible(false);
                    uiManager.SetBuildMineButtonVisible(false);
                }
            }
            else
            {
                Debug.Log($"Cannot move unit: distance {dist} exceeds movement points {unit.movementPoints}");
            }
        }
    }

    // Call this from the Build City button in the UI when a settler is selected
    public void TryBuildCityWithSelectedSettler()
    {
        if (selectedUnit != null && selectedUnit.unitType == Unit.UnitType.Settler)
        {
            // Get the cell the settler is currently on
            HexCell cell = hexGrid.GetCell(selectedUnit.gridPosition);
            if (cell != null && !cell.hasCity &&
                cell.terrainType != HexCell.TerrainType.Water &&
                cell.terrainType != HexCell.TerrainType.Mountain)
            {
                cell.SetCity(true, 1);
                
                // Update fog of war when city is built (player ID = 1)
                if (FogOfWarManager.Instance != null)
                {
                    FogOfWarManager.Instance.OnCityBuilt(cell.gridPosition, 1);
                }
                
                UnitManager.Instance.RemoveUnit(selectedUnit);
                selectedUnit = null;
                // Hide Build City button after building
                if (uiManager != null)
                    uiManager.SetBuildCityButtonVisible(false);
            }
            else
            {
                Debug.Log("Cannot build city here: invalid terrain or already a city.");
            }
        }
    }

    // Call this from the Build Sawmill button in the UI when a builder is selected
    public void TryBuildSawmillWithSelectedBuilder()
    {
        if (selectedUnit != null && selectedUnit.unitType == Unit.UnitType.Builder)
        {
            HexCell cell = hexGrid.GetCell(selectedUnit.gridPosition);
            if (cell != null && cell.CanBuildImprovement(HexCell.ImprovementType.Sawmill))
            {
                cell.BuildImprovement(HexCell.ImprovementType.Sawmill);
                // Consume the builder unit
                UnitManager.Instance.RemoveUnit(selectedUnit);
                selectedUnit = null;
                if (uiManager != null)
                    uiManager.SetBuildSawmillButtonVisible(false);
            }
            else
            {
                Debug.Log("Cannot build sawmill here: invalid terrain or already improved.");
            }
        }
    }

    // Call this from the Build Farm button in the UI when a builder is selected
    public void TryBuildFarmWithSelectedBuilder()
    {
        if (selectedUnit != null && selectedUnit.unitType == Unit.UnitType.Builder)
        {
            HexCell cell = hexGrid.GetCell(selectedUnit.gridPosition);
            if (cell != null && cell.CanBuildImprovement(HexCell.ImprovementType.Farm))
            {
                cell.BuildImprovement(HexCell.ImprovementType.Farm);
                // Consume the builder unit
                UnitManager.Instance.RemoveUnit(selectedUnit);
                selectedUnit = null;
                if (uiManager != null)
                    uiManager.SetBuildFarmButtonVisible(false);
            }
            else
            {
                Debug.Log("Cannot build farm here: invalid terrain or already improved.");
            }
        }
    }

    // Call this from the Build Mine button in the UI when a builder is selected
    public void TryBuildMineWithSelectedBuilder()
    {
        if (selectedUnit != null && selectedUnit.unitType == Unit.UnitType.Builder)
        {
            HexCell cell = hexGrid.GetCell(selectedUnit.gridPosition);
            if (cell != null && cell.CanBuildImprovement(HexCell.ImprovementType.Mine))
            {
                cell.BuildImprovement(HexCell.ImprovementType.Mine);
                // Consume the builder unit
                UnitManager.Instance.RemoveUnit(selectedUnit);
                selectedUnit = null;
                if (uiManager != null)
                    uiManager.SetBuildMineButtonVisible(false);
            }
            else
            {
                Debug.Log("Cannot build mine here: invalid terrain or already improved.");
            }
        }
    }

    // Temporary test method - call this from console or add a test button
    public void TestBuildImprovement()
    {
        if (selectedUnit != null && selectedUnit.unitType == Unit.UnitType.Builder)
        {
            HexCell cell = hexGrid.GetCell(selectedUnit.gridPosition);
            if (cell != null)
            {
                // Try to build sawmill first, then farm, then mine
                if (cell.CanBuildImprovement(HexCell.ImprovementType.Sawmill))
                {
                    TryBuildSawmillWithSelectedBuilder();
                }
                else if (cell.CanBuildImprovement(HexCell.ImprovementType.Farm))
                {
                    TryBuildFarmWithSelectedBuilder();
                }
                else if (cell.CanBuildImprovement(HexCell.ImprovementType.Mine))
                {
                    TryBuildMineWithSelectedBuilder();
                }
                else
                {
                    Debug.Log("Cannot build any improvement on this tile");
                }
            }
        }
        else
        {
            Debug.Log("No builder unit selected");
        }
    }

    // Test methods removed - no longer needed for production
    // public void CreateAITestUnits() { ... }
    // public void TestCombat() { ... }

    // Path preview methods
    private void UpdatePathPreview(Unit unit, HexCell targetCell)
    {
        if (pathPreview == null) return;
        
        // Find path from unit to target
        var startCell = hexGrid.GetCell(unit.gridPosition);
        var path = Pathfinding.FindPath(startCell, targetCell);
        
        if (path != null && path.Count > 0)
        {
            pathPreview.positionCount = path.Count;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 worldPos = path[i].transform.position + new Vector3(0, 0.5f, 0); // Much higher above hexagons
                pathPreview.SetPosition(i, worldPos);
            }
            // Set cyan color for movement
            pathPreview.startColor = new Color(0.0f, 1.0f, 1.0f, 1.0f); // Bright cyan
            pathPreview.endColor = new Color(0.0f, 1.0f, 1.0f, 1.0f); // Bright cyan
            pathPreview.enabled = true;
        }
        else
        {
            ClearPathPreview();
        }
    }
    
    private void UpdateAttackPathPreview(Unit unit, HexCell targetCell)
    {
        if (pathPreview == null) return;
        
        // For attack, show direct line from unit to target (attack range is 1, so it's adjacent)
        var startCell = hexGrid.GetCell(unit.gridPosition);
        
        if (startCell != null && targetCell != null)
        {
            pathPreview.positionCount = 2;
            Vector3 startPos = startCell.transform.position + new Vector3(0, 0.5f, 0);
            Vector3 endPos = targetCell.transform.position + new Vector3(0, 0.5f, 0);
            pathPreview.SetPosition(0, startPos);
            pathPreview.SetPosition(1, endPos);
            // Set red color for attack
            pathPreview.startColor = Color.red;
            pathPreview.endColor = Color.red;
            pathPreview.enabled = true;
        }
        else
        {
            ClearPathPreview();
        }
    }
    
    private void ClearPathPreview()
    {
        if (pathPreview != null)
        {
            pathPreview.positionCount = 0;
            pathPreview.enabled = false;
        }
    }

} 