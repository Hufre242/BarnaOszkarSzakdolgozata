using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class FogOfWarManager : MonoBehaviour, ITurnBased
{
    public static FogOfWarManager Instance { get; private set; }

    [Header("Fog of War Settings")]
    [SerializeField] private Material fogOfWarMaterial;
    [SerializeField] private Color exploredColor = new Color(0.3f, 0.3f, 0.3f, 0.7f);
    [SerializeField] private Color unexploredColor = new Color(0.0f, 0.0f, 0.0f, 0.9f);
    [SerializeField] private int cityVisionRange = 2;
    [SerializeField] private int unitVisionRange = 1;

    // Fog of war states for each cell per player (playerId -> cell position -> fog state)
    private Dictionary<int, Dictionary<Vector3Int, FogState>> playerFogStates = new Dictionary<int, Dictionary<Vector3Int, FogState>>();
    private Dictionary<Vector3Int, GameObject> fogVisuals = new Dictionary<Vector3Int, GameObject>();
    
    public enum FogState
    {
        Unexplored,    // Never seen
        Explored,      // Previously seen, but not currently visible
        Visible        // Currently visible
    }

    private HexGrid hexGrid;
    private TerritoryManager territoryManager;

    private void Awake()
    {
        Debug.Log("FogOfWarManager: Awake called!");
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
        territoryManager = FindFirstObjectByType<TerritoryManager>();
        
        if (hexGrid == null)
        {
            Debug.LogError("FogOfWarManager: HexGrid not found!");
        }

        // Initialize fog material if not set
        if (fogOfWarMaterial == null)
        {
            CreateDefaultFogMaterial();
        }

        // Register with TurnManager
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.RegisterTurnBasedSystem(this);
        }

        // Start coroutine to initialize fog of war after a delay
        StartCoroutine(InitializeFogOfWarDelayed());
    }

    private System.Collections.IEnumerator InitializeFogOfWarDelayed()
    {
        // Wait for the grid to be fully generated
        yield return new WaitForSeconds(3f);
        
        Debug.Log("FogOfWarManager: Starting delayed fog of war initialization");
        InitializeFogOfWar();
    }

    private void CreateDefaultFogMaterial()
    {
        fogOfWarMaterial = new Material(Shader.Find("Sprites/Default"));
        fogOfWarMaterial.color = unexploredColor;
        fogOfWarMaterial.SetFloat("_Mode", 3); // Transparent mode
        fogOfWarMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        fogOfWarMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        fogOfWarMaterial.SetInt("_ZWrite", 0);
        fogOfWarMaterial.DisableKeyword("_ALPHATEST_ON");
        fogOfWarMaterial.EnableKeyword("_ALPHABLEND_ON");
        fogOfWarMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        fogOfWarMaterial.renderQueue = 3000;
    }

    public void OnTurnStart()
    {
        // Update fog of war at the start of each turn
        UpdateFogOfWar();
    }

    public void OnTurnEnd()
    {
        // Nothing specific needed at turn end
    }

    public void InitializeFogOfWar()
    {
        if (hexGrid == null) 
        {
            Debug.LogError("FogOfWarManager: HexGrid is null!");
            return;
        }

        Debug.Log("FogOfWarManager: Initializing fog of war for all cells");

        // Clear existing fog visuals
        foreach (var fogObject in fogVisuals.Values)
        {
            if (fogObject != null)
            {
                Destroy(fogObject);
            }
        }
        fogVisuals.Clear();
        playerFogStates.Clear();

        // Get all cells and initialize them as unexplored for all players
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        Debug.Log($"FogOfWarManager: Found {allCells.Length} cells to initialize");
        
        if (allCells.Length == 0)
        {
            Debug.LogError("FogOfWarManager: No HexCell objects found! Make sure the grid is generated first.");
            return;
        }
        
        // Initialize fog states for all players (1 = player, 2-10 = AI players)
        for (int playerId = 1; playerId <= 10; playerId++)
        {
            playerFogStates[playerId] = new Dictionary<Vector3Int, FogState>();
            foreach (var cell in allCells)
            {
                if (cell != null)
                {
                    playerFogStates[playerId][cell.gridPosition] = FogState.Unexplored;
                }
            }
        }
        
        // First, create fog visuals on ALL cells (only for player visualization)
        foreach (var cell in allCells)
        {
            if (cell != null)
            {
                CreateFogVisual(cell);
            }
        }

        Debug.Log($"FogOfWarManager: Created {fogVisuals.Count} fog visuals on all cells");

        // Then reveal starting areas around player cities
        RevealStartingAreas();
        
        // Update visuals to show initial state
        UpdateFogVisuals();
        
        Debug.Log($"FogOfWarManager: Fog of war initialization complete. {fogVisuals.Count} fog visuals created.");
    }

    private void RevealStartingAreas()
    {
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        foreach (var cell in allCells)
        {
            if (cell != null && cell.hasCity && cell.cityOwnerID > 0)
            {
                int ownerId = cell.cityOwnerID;
                Debug.Log($"FogOfWarManager: Revealing area around city at {cell.gridPosition} for player {ownerId}");
                RevealAreaForPlayer(cell.gridPosition, cityVisionRange, ownerId, true);
            }
        }
    }

    public void UpdateFogOfWar()
    {
        if (hexGrid == null) return;

        Debug.Log("FogOfWarManager: Updating fog of war");

        // First, mark all currently visible cells as explored for all players
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        foreach (var playerId in playerFogStates.Keys)
        {
            foreach (var cell in allCells)
            {
                if (cell != null && playerFogStates[playerId].ContainsKey(cell.gridPosition))
                {
                    if (playerFogStates[playerId][cell.gridPosition] == FogState.Visible)
                    {
                        playerFogStates[playerId][cell.gridPosition] = FogState.Explored;
                    }
                }
            }
        }

        // Reveal areas around all units and cities for their respective owners
        RevealVisionForAllPlayers();
        
        // Update visual representation (only for player 1)
        UpdateFogVisuals();
    }

    private void RevealVisionForAllPlayers()
    {
        // Reveal around all cities
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        foreach (var cell in allCells)
        {
            if (cell != null && cell.hasCity && cell.cityOwnerID > 0)
            {
                RevealAreaForPlayer(cell.gridPosition, cityVisionRange, cell.cityOwnerID, true);
            }
        }

        // Reveal around all units
        if (UnitManager.Instance != null)
        {
            var allUnits = FindObjectsByType<Unit>(FindObjectsSortMode.None);
            foreach (var unit in allUnits)
            {
                if (unit != null && unit.IsAlive() && unit.ownerId > 0)
                {
                    RevealAreaForPlayer(unit.gridPosition, unitVisionRange, unit.ownerId, true);
                }
            }
        }
    }

    // Legacy method for backward compatibility (only for player 1)
    public void RevealArea(Vector3Int center, int range, bool isVisible)
    {
        RevealAreaForPlayer(center, range, 1, isVisible);
    }

    // New method that reveals area for a specific player
    public void RevealAreaForPlayer(Vector3Int center, int range, int playerId, bool isVisible)
    {
        if (hexGrid == null) return;
        
        if (!playerFogStates.ContainsKey(playerId))
        {
            playerFogStates[playerId] = new Dictionary<Vector3Int, FogState>();
        }

        var centerCell = hexGrid.GetCell(center);
        if (centerCell == null) 
        {
            Debug.LogWarning($"FogOfWarManager: Center cell not found at {center}");
            return;
        }

        // Use BFS to find all cells within range
        var queue = new Queue<(HexCell cell, int distance)>();
        var visited = new HashSet<HexCell>();
        
        queue.Enqueue((centerCell, 0));
        visited.Add(centerCell);

        int revealedCount = 0;
        while (queue.Count > 0)
        {
            var (current, distance) = queue.Dequeue();
            
            // Update fog state for this player
            FogState newState = isVisible ? FogState.Visible : FogState.Explored;
            playerFogStates[playerId][current.gridPosition] = newState;
            revealedCount++;
            
            if (distance >= range) continue;
            
            // Check all neighbors
            for (int i = 0; i < 6; i++)
            {
                var neighbor = current.neighbors[i];
                if (neighbor == null) continue;
                if (visited.Contains(neighbor)) continue;
                
                visited.Add(neighbor);
                queue.Enqueue((neighbor, distance + 1));
            }
        }
    }

    private void CreateFogVisual(HexCell cell)
    {
        if (cell == null) return;

        // Create fog visual object
        GameObject fogObject = new GameObject($"Fog_{cell.gridPosition.x}_{cell.gridPosition.z}");
        fogObject.transform.SetParent(cell.transform);
        fogObject.transform.localPosition = Vector3.up * 0.05f; // Lower above the cell
        fogObject.transform.localRotation = Quaternion.identity;
        fogObject.transform.localScale = Vector3.one * 2.5f; // Much larger to ensure full coverage

        // Add mesh components
        MeshFilter meshFilter = fogObject.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = fogObject.AddComponent<MeshRenderer>();

        // Create a proper hexagon mesh that covers the entire cell
        Mesh mesh = new Mesh();
        Vector3[] vertices = new Vector3[]
        {
            new Vector3(0f, 0, 0.5f),        // Top (standard hex size)
            new Vector3(0.433f, 0, 0.25f),   // Top right (standard hex size)
            new Vector3(0.433f, 0, -0.25f),  // Bottom right (standard hex size)
            new Vector3(0f, 0, -0.5f),       // Bottom (standard hex size)
            new Vector3(-0.433f, 0, -0.25f), // Bottom left (standard hex size)
            new Vector3(-0.433f, 0, 0.25f)   // Top left (standard hex size)
        };
        int[] triangles = new int[]
        {
            0, 1, 2,
            0, 2, 3,
            0, 3, 4,
            0, 4, 5,
            0, 5, 1
        };
        Vector2[] uv = new Vector2[]
        {
            new Vector2(0.5f, 1f),    // Top
            new Vector2(1f, 0.75f),   // Top right
            new Vector2(1f, 0.25f),   // Bottom right
            new Vector2(0.5f, 0f),    // Bottom
            new Vector2(0f, 0.25f),   // Bottom left
            new Vector2(0f, 0.75f)    // Top left
        };

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uv;
        mesh.RecalculateNormals();

        meshFilter.mesh = mesh;
        
        // Create a new material instance for each fog visual
        Material fogMaterial = new Material(fogOfWarMaterial);
        fogMaterial.color = unexploredColor;
        meshRenderer.material = fogMaterial;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.sortingOrder = 10; // Render above cities and markers

        fogVisuals[cell.gridPosition] = fogObject;
    }

    public void UpdateFogVisuals()
    {
        foreach (var kvp in fogVisuals)
        {
            Vector3Int position = kvp.Key;
            GameObject fogObject = kvp.Value;

            if (fogObject == null) continue;

            // For visualization, use player 1's fog state
            FogState state = GetFogStateForPlayer(position, 1);
            
            // Check if this cell is highlighted and what type of highlight
            bool isHighlighted = false;
            bool isAttackHighlight = false;
            if (hexGrid != null)
            {
                var cell = hexGrid.GetCell(position);
                if (cell != null && cell.highlightType != HexCell.HighlightType.None)
                {
                    isHighlighted = true;
                    isAttackHighlight = (cell.highlightType == HexCell.HighlightType.Attack);
                }
            }
            
            // Update visibility and color based on fog state
            switch (state)
            {
                case FogState.Visible:
                    fogObject.SetActive(false); // Hide fog for visible areas
                    break;
                case FogState.Explored:
                    fogObject.SetActive(true);
                    // If attack highlight, make fog almost completely transparent to show red highlight
                    // If move highlight, make fog more transparent
                    float alpha = isAttackHighlight ? 0.1f : (isHighlighted ? 0.3f : exploredColor.a);
                    Color color = new Color(exploredColor.r, exploredColor.g, exploredColor.b, alpha);
                    UpdateFogColor(fogObject, color);
                    break;
                case FogState.Unexplored:
                    fogObject.SetActive(true);
                    // If attack highlight, make fog almost completely transparent to show red highlight
                    // If move highlight, make fog more transparent
                    float unexploredAlpha = isAttackHighlight ? 0.15f : (isHighlighted ? 0.4f : this.unexploredColor.a);
                    Color unexploredColor = new Color(this.unexploredColor.r, this.unexploredColor.g, this.unexploredColor.b, unexploredAlpha);
                    UpdateFogColor(fogObject, unexploredColor);
                    break;
            }
        }
    }

    // Method to update fog visuals when highlighting changes
    public void OnHighlightingChanged()
    {
        UpdateFogVisuals();
    }

    private void UpdateFogColor(GameObject fogObject, Color color)
    {
        MeshRenderer renderer = fogObject.GetComponent<MeshRenderer>();
        if (renderer != null && renderer.material != null)
        {
            renderer.material.color = color;
        }
    }

    // Legacy method for backward compatibility (only for player 1)
    public FogState GetFogState(Vector3Int position)
    {
        return GetFogStateForPlayer(position, 1);
    }

    // New method that gets fog state for a specific player
    public FogState GetFogStateForPlayer(Vector3Int position, int playerId)
    {
        if (!playerFogStates.ContainsKey(playerId))
        {
            return FogState.Unexplored;
        }
        return playerFogStates[playerId].ContainsKey(position) ? playerFogStates[playerId][position] : FogState.Unexplored;
    }

    public bool IsCellVisible(Vector3Int position)
    {
        return GetFogState(position) == FogState.Visible;
    }

    // New method to check if a cell is visible for a specific player
    public bool IsCellVisibleForPlayer(Vector3Int position, int playerId)
    {
        return GetFogStateForPlayer(position, playerId) == FogState.Visible;
    }

    // New method to check if a cell is explored (visible or explored) for a specific player
    public bool IsCellExploredForPlayer(Vector3Int position, int playerId)
    {
        FogState state = GetFogStateForPlayer(position, playerId);
        return state == FogState.Visible || state == FogState.Explored;
    }

    public bool IsCellExplored(Vector3Int position)
    {
        FogState state = GetFogState(position);
        return state == FogState.Visible || state == FogState.Explored;
    }

    // Called when a unit moves to update fog of war immediately
    public void OnUnitMoved(Vector3Int oldPosition, Vector3Int newPosition, int ownerId)
    {
        // Reveal area around new position for the unit's owner
        RevealAreaForPlayer(newPosition, unitVisionRange, ownerId, true);
        
        // Update visuals (only for player 1)
        if (ownerId == 1)
        {
            UpdateFogVisuals();
        }
    }

    // Called when a city is built to reveal area immediately
    public void OnCityBuilt(Vector3Int cityPosition, int ownerId)
    {
        RevealAreaForPlayer(cityPosition, cityVisionRange, ownerId, true);
        if (ownerId == 1)
        {
            UpdateFogVisuals();
        }
    }

    // Save/Load support (legacy - only for player 1)
    public List<FogSaveData> ExportFogStates()
    {
        var list = new List<FogSaveData>();
        if (playerFogStates.ContainsKey(1))
        {
            foreach (var kvp in playerFogStates[1])
            {
                list.Add(new FogSaveData { position = kvp.Key, state = kvp.Value });
            }
        }
        return list;
    }

    public void ImportFogStates(List<FogSaveData> fogStates)
    {
        if (!playerFogStates.ContainsKey(1))
        {
            playerFogStates[1] = new Dictionary<Vector3Int, FogState>();
        }
        playerFogStates[1].Clear();
        foreach (var data in fogStates)
        {
            playerFogStates[1][data.position] = data.state;
        }
        UpdateFogVisuals();
    }

    // Debug method to manually initialize fog of war
    [ContextMenu("Initialize Fog of War")]
    public void DebugInitializeFogOfWar()
    {
        InitializeFogOfWar();
    }

    // Debug method to force create fog on all cells
    [ContextMenu("Force Create Fog on All Cells")]
    public void DebugForceCreateFogOnAllCells()
    {
        Debug.Log("FogOfWarManager: Force creating fog on all cells");
        
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        Debug.Log($"FogOfWarManager: Found {allCells.Length} cells");
        
        int createdCount = 0;
        foreach (var cell in allCells)
        {
            if (cell != null)
            {
                // Always create fog visual, even if it already exists
                if (fogVisuals.ContainsKey(cell.gridPosition))
                {
                    // Destroy existing fog visual
                    if (fogVisuals[cell.gridPosition] != null)
                    {
                        Destroy(fogVisuals[cell.gridPosition]);
                    }
                    fogVisuals.Remove(cell.gridPosition);
                }
                
                // Initialize fog state for player 1 (for visualization)
                if (!playerFogStates.ContainsKey(1))
                {
                    playerFogStates[1] = new Dictionary<Vector3Int, FogState>();
                }
                playerFogStates[1][cell.gridPosition] = FogState.Unexplored;
                CreateFogVisual(cell);
                createdCount++;
            }
        }
        
        Debug.Log($"FogOfWarManager: Force created fog on {createdCount} cells. Total fog visuals: {fogVisuals.Count}");
        
        // Reveal starting areas after creating all fog
        RevealStartingAreas();
        UpdateFogVisuals();
    }

    // Debug method to recreate fog with new size
    [ContextMenu("Recreate Fog with New Size")]
    public void DebugRecreateFogWithNewSize()
    {
        Debug.Log("FogOfWarManager: Recreating fog with new size to cover entire hexagons");
        
        // Clear existing fog visuals
        foreach (var fogObject in fogVisuals.Values)
        {
            if (fogObject != null)
            {
                Destroy(fogObject);
            }
        }
        fogVisuals.Clear();
        
        // Recreate all fog visuals with new size
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        int recreatedCount = 0;
        
        foreach (var cell in allCells)
        {
            if (cell != null)
            {
                CreateFogVisual(cell);
                recreatedCount++;
            }
        }
        
        Debug.Log($"FogOfWarManager: Recreated {recreatedCount} fog visuals with new size");
        
        // Restore fog states and update visuals
        RevealStartingAreas();
        UpdateFogVisuals();
    }

    // Debug method to create extra large fog
    [ContextMenu("Create Extra Large Fog")]
    public void DebugCreateExtraLargeFog()
    {
        Debug.Log("FogOfWarManager: Creating extra large fog to ensure complete coverage");
        
        // Clear existing fog visuals
        foreach (var fogObject in fogVisuals.Values)
        {
            if (fogObject != null)
            {
                Destroy(fogObject);
            }
        }
        fogVisuals.Clear();
        
        // Create fog with extra large size
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        int createdCount = 0;
        
        foreach (var cell in allCells)
        {
            if (cell != null)
            {
                // Create fog visual object
                GameObject fogObject = new GameObject($"Fog_{cell.gridPosition.x}_{cell.gridPosition.z}");
                fogObject.transform.SetParent(cell.transform);
                fogObject.transform.localPosition = Vector3.up * 0.05f;
                fogObject.transform.localRotation = Quaternion.identity;
                fogObject.transform.localScale = Vector3.one * 2.0f; // Very large scale

                // Add mesh components
                MeshFilter meshFilter = fogObject.AddComponent<MeshFilter>();
                MeshRenderer meshRenderer = fogObject.AddComponent<MeshRenderer>();

                // Create a standard hexagon mesh (let scale handle the size)
                Mesh mesh = new Mesh();
                Vector3[] vertices = new Vector3[]
                {
                    new Vector3(0f, 0, 0.5f),        // Top (standard hex size)
                    new Vector3(0.433f, 0, 0.25f),   // Top right (standard hex size)
                    new Vector3(0.433f, 0, -0.25f),  // Bottom right (standard hex size)
                    new Vector3(0f, 0, -0.5f),       // Bottom (standard hex size)
                    new Vector3(-0.433f, 0, -0.25f), // Bottom left (standard hex size)
                    new Vector3(-0.433f, 0, 0.25f)   // Top left (standard hex size)
                };
                int[] triangles = new int[]
                {
                    0, 1, 2,
                    0, 2, 3,
                    0, 3, 4,
                    0, 4, 5,
                    0, 5, 1
                };
                Vector2[] uv = new Vector2[]
                {
                    new Vector2(0.5f, 1f),    // Top
                    new Vector2(1f, 0.75f),   // Top right
                    new Vector2(1f, 0.25f),   // Bottom right
                    new Vector2(0.5f, 0f),    // Bottom
                    new Vector2(0f, 0.25f),   // Bottom left
                    new Vector2(0f, 0.75f)    // Top left
                };

                mesh.vertices = vertices;
                mesh.triangles = triangles;
                mesh.uv = uv;
                mesh.RecalculateNormals();

                meshFilter.mesh = mesh;
                
                // Create material
                Material fogMaterial = new Material(fogOfWarMaterial);
                fogMaterial.color = unexploredColor;
                meshRenderer.material = fogMaterial;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.sortingOrder = 10;

                fogVisuals[cell.gridPosition] = fogObject;
                // Initialize fog state for player 1 (for visualization)
                if (!playerFogStates.ContainsKey(1))
                {
                    playerFogStates[1] = new Dictionary<Vector3Int, FogState>();
                }
                playerFogStates[1][cell.gridPosition] = FogState.Unexplored;
                createdCount++;
            }
        }
        
        Debug.Log($"FogOfWarManager: Created {createdCount} extra large fog visuals with 2.0x scale");
        
        // Restore fog states and update visuals
        RevealStartingAreas();
        UpdateFogVisuals();
    }

    // Debug method to create massive fog
    [ContextMenu("Create Massive Fog")]
    public void DebugCreateMassiveFog()
    {
        Debug.Log("FogOfWarManager: Creating massive fog to ensure complete coverage");
        
        // Clear existing fog visuals
        foreach (var fogObject in fogVisuals.Values)
        {
            if (fogObject != null)
            {
                Destroy(fogObject);
            }
        }
        fogVisuals.Clear();
        
        // Create fog with massive size
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        int createdCount = 0;
        
        foreach (var cell in allCells)
        {
            if (cell != null)
            {
                // Create fog visual object
                GameObject fogObject = new GameObject($"Fog_{cell.gridPosition.x}_{cell.gridPosition.z}");
                fogObject.transform.SetParent(cell.transform);
                fogObject.transform.localPosition = Vector3.up * 0.05f;
                fogObject.transform.localRotation = Quaternion.identity;
                fogObject.transform.localScale = Vector3.one * 4.0f; // Even more massive scale

                // Add mesh components
                MeshFilter meshFilter = fogObject.AddComponent<MeshFilter>();
                MeshRenderer meshRenderer = fogObject.AddComponent<MeshRenderer>();

                // Create a standard hexagon mesh (let scale handle the size)
                Mesh mesh = new Mesh();
                Vector3[] vertices = new Vector3[]
                {
                    new Vector3(0f, 0, 0.5f),        // Top (standard hex size)
                    new Vector3(0.433f, 0, 0.25f),   // Top right (standard hex size)
                    new Vector3(0.433f, 0, -0.25f),  // Bottom right (standard hex size)
                    new Vector3(0f, 0, -0.5f),       // Bottom (standard hex size)
                    new Vector3(-0.433f, 0, -0.25f), // Bottom left (standard hex size)
                    new Vector3(-0.433f, 0, 0.25f)   // Top left (standard hex size)
                };
                int[] triangles = new int[]
                {
                    0, 1, 2,
                    0, 2, 3,
                    0, 3, 4,
                    0, 4, 5,
                    0, 5, 1
                };
                Vector2[] uv = new Vector2[]
                {
                    new Vector2(0.5f, 1f),    // Top
                    new Vector2(1f, 0.75f),   // Top right
                    new Vector2(1f, 0.25f),   // Bottom right
                    new Vector2(0.5f, 0f),    // Bottom
                    new Vector2(0f, 0.25f),   // Bottom left
                    new Vector2(0f, 0.75f)    // Top left
                };

                mesh.vertices = vertices;
                mesh.triangles = triangles;
                mesh.uv = uv;
                mesh.RecalculateNormals();

                meshFilter.mesh = mesh;
                
                // Create material
                Material fogMaterial = new Material(fogOfWarMaterial);
                fogMaterial.color = unexploredColor;
                meshRenderer.material = fogMaterial;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.sortingOrder = 10;

                fogVisuals[cell.gridPosition] = fogObject;
                // Initialize fog state for player 1 (for visualization)
                if (!playerFogStates.ContainsKey(1))
                {
                    playerFogStates[1] = new Dictionary<Vector3Int, FogState>();
                }
                playerFogStates[1][cell.gridPosition] = FogState.Unexplored;
                createdCount++;
            }
        }
        
        Debug.Log($"FogOfWarManager: Created {createdCount} massive fog visuals with 4.0x scale");
        
        // Restore fog states and update visuals
        RevealStartingAreas();
        UpdateFogVisuals();
    }

    // Debug method to create enormous fog
    [ContextMenu("Create Enormous Fog")]
    public void DebugCreateEnormousFog()
    {
        Debug.Log("FogOfWarManager: Creating enormous fog to ensure complete coverage");
        
        // Clear existing fog visuals
        foreach (var fogObject in fogVisuals.Values)
        {
            if (fogObject != null)
            {
                Destroy(fogObject);
            }
        }
        fogVisuals.Clear();
        
        // Create fog with enormous size
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        int createdCount = 0;
        
        foreach (var cell in allCells)
        {
            if (cell != null)
            {
                // Create fog visual object
                GameObject fogObject = new GameObject($"Fog_{cell.gridPosition.x}_{cell.gridPosition.z}");
                fogObject.transform.SetParent(cell.transform);
                fogObject.transform.localPosition = Vector3.up * 0.05f;
                fogObject.transform.localRotation = Quaternion.identity;
                fogObject.transform.localScale = Vector3.one * 5.0f; // Enormous scale

                // Add mesh components
                MeshFilter meshFilter = fogObject.AddComponent<MeshFilter>();
                MeshRenderer meshRenderer = fogObject.AddComponent<MeshRenderer>();

                // Create a standard hexagon mesh (let scale handle the size)
                Mesh mesh = new Mesh();
                Vector3[] vertices = new Vector3[]
                {
                    new Vector3(0f, 0, 0.5f),        // Top (standard hex size)
                    new Vector3(0.433f, 0, 0.25f),   // Top right (standard hex size)
                    new Vector3(0.433f, 0, -0.25f),  // Bottom right (standard hex size)
                    new Vector3(0f, 0, -0.5f),       // Bottom (standard hex size)
                    new Vector3(-0.433f, 0, -0.25f), // Bottom left (standard hex size)
                    new Vector3(-0.433f, 0, 0.25f)   // Top left (standard hex size)
                };
                int[] triangles = new int[]
                {
                    0, 1, 2,
                    0, 2, 3,
                    0, 3, 4,
                    0, 4, 5,
                    0, 5, 1
                };
                Vector2[] uv = new Vector2[]
                {
                    new Vector2(0.5f, 1f),    // Top
                    new Vector2(1f, 0.75f),   // Top right
                    new Vector2(1f, 0.25f),   // Bottom right
                    new Vector2(0.5f, 0f),    // Bottom
                    new Vector2(0f, 0.25f),   // Bottom left
                    new Vector2(0f, 0.75f)    // Top left
                };

                mesh.vertices = vertices;
                mesh.triangles = triangles;
                mesh.uv = uv;
                mesh.RecalculateNormals();

                meshFilter.mesh = mesh;
                
                // Create material
                Material fogMaterial = new Material(fogOfWarMaterial);
                fogMaterial.color = unexploredColor;
                meshRenderer.material = fogMaterial;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.sortingOrder = 10;

                fogVisuals[cell.gridPosition] = fogObject;
                // Initialize fog state for player 1 (for visualization)
                if (!playerFogStates.ContainsKey(1))
                {
                    playerFogStates[1] = new Dictionary<Vector3Int, FogState>();
                }
                playerFogStates[1][cell.gridPosition] = FogState.Unexplored;
                createdCount++;
            }
        }
        
        Debug.Log($"FogOfWarManager: Created {createdCount} enormous fog visuals with 5.0x scale");
        
        // Restore fog states and update visuals
        RevealStartingAreas();
        UpdateFogVisuals();
    }

    // Debug method to create fog with very low height
    [ContextMenu("Create Low Height Fog")]
    public void DebugCreateLowHeightFog()
    {
        Debug.Log("FogOfWarManager: Creating fog with very low height for better unit selection");
        
        // Clear existing fog visuals
        foreach (var fogObject in fogVisuals.Values)
        {
            if (fogObject != null)
            {
                Destroy(fogObject);
            }
        }
        fogVisuals.Clear();
        
        // Create fog with very low height
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        int createdCount = 0;
        
        foreach (var cell in allCells)
        {
            if (cell != null)
            {
                // Create fog visual object
                GameObject fogObject = new GameObject($"Fog_{cell.gridPosition.x}_{cell.gridPosition.z}");
                fogObject.transform.SetParent(cell.transform);
                fogObject.transform.localPosition = Vector3.up * 0.01f; // Very low height
                fogObject.transform.localRotation = Quaternion.identity;
                fogObject.transform.localScale = Vector3.one * 2.5f; // Keep large scale

                // Add mesh components
                MeshFilter meshFilter = fogObject.AddComponent<MeshFilter>();
                MeshRenderer meshRenderer = fogObject.AddComponent<MeshRenderer>();

                // Create a standard hexagon mesh (let scale handle the size)
                Mesh mesh = new Mesh();
                Vector3[] vertices = new Vector3[]
                {
                    new Vector3(0f, 0, 0.5f),        // Top (standard hex size)
                    new Vector3(0.433f, 0, 0.25f),   // Top right (standard hex size)
                    new Vector3(0.433f, 0, -0.25f),  // Bottom right (standard hex size)
                    new Vector3(0f, 0, -0.5f),       // Bottom (standard hex size)
                    new Vector3(-0.433f, 0, -0.25f), // Bottom left (standard hex size)
                    new Vector3(-0.433f, 0, 0.25f)   // Top left (standard hex size)
                };
                int[] triangles = new int[]
                {
                    0, 1, 2,
                    0, 2, 3,
                    0, 3, 4,
                    0, 4, 5,
                    0, 5, 1
                };
                Vector2[] uv = new Vector2[]
                {
                    new Vector2(0.5f, 1f),    // Top
                    new Vector2(1f, 0.75f),   // Top right
                    new Vector2(1f, 0.25f),   // Bottom right
                    new Vector2(0.5f, 0f),    // Bottom
                    new Vector2(0f, 0.25f),   // Bottom left
                    new Vector2(0f, 0.75f)    // Top left
                };

                mesh.vertices = vertices;
                mesh.triangles = triangles;
                mesh.uv = uv;
                mesh.RecalculateNormals();

                meshFilter.mesh = mesh;
                
                // Create material
                Material fogMaterial = new Material(fogOfWarMaterial);
                fogMaterial.color = unexploredColor;
                meshRenderer.material = fogMaterial;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.sortingOrder = 10;

                fogVisuals[cell.gridPosition] = fogObject;
                // Initialize fog state for player 1 (for visualization)
                if (!playerFogStates.ContainsKey(1))
                {
                    playerFogStates[1] = new Dictionary<Vector3Int, FogState>();
                }
                playerFogStates[1][cell.gridPosition] = FogState.Unexplored;
                createdCount++;
            }
        }
        
        Debug.Log($"FogOfWarManager: Created {createdCount} low height fog visuals");
        
        // Restore fog states and update visuals
        RevealStartingAreas();
        UpdateFogVisuals();
    }

    // Debug method to test sorting order
    [ContextMenu("Test Sorting Order")]
    public void DebugTestSortingOrder()
    {
        Debug.Log("FogOfWarManager: Testing sorting order - fog should be below movement highlights");
        
        // Find a player unit and highlight its movement
        var allUnits = FindObjectsByType<Unit>(FindObjectsSortMode.None);
        Unit playerUnit = null;
        
        foreach (var unit in allUnits)
        {
            if (unit != null && unit.ownerId == 1)
            {
                playerUnit = unit;
                break;
            }
        }
        
        if (playerUnit != null && hexGrid != null)
        {
            var startCell = hexGrid.GetCell(playerUnit.gridPosition);
            var reachableCells = Pathfinding.GetReachableCells(startCell, playerUnit.movementPoints);
            
            Debug.Log($"FogOfWarManager: Found {reachableCells.Count} reachable cells for unit at {playerUnit.gridPosition}");
            
            // Highlight a few cells to test visibility
            int highlightedCount = 0;
            foreach (var cell in reachableCells)
            {
                if (highlightedCount >= 3) break; // Only highlight first 3 for testing
                
                cell.SetHighlightType(HexCell.HighlightType.Move);
                highlightedCount++;
            }
            
            Debug.Log($"FogOfWarManager: Highlighted {highlightedCount} cells for testing. Check if highlights are visible above fog.");
        }
        else
        {
            Debug.Log("FogOfWarManager: No player unit found for testing");
        }
    }

    // Debug method to create transparent fog
    [ContextMenu("Create Transparent Fog")]
    public void DebugCreateTransparentFog()
    {
        Debug.Log("FogOfWarManager: Creating transparent fog to test highlighting visibility");
        
        // Clear existing fog visuals
        foreach (var fogObject in fogVisuals.Values)
        {
            if (fogObject != null)
            {
                Destroy(fogObject);
            }
        }
        fogVisuals.Clear();
        
        // Create fog with very transparent colors
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        int createdCount = 0;
        
        foreach (var cell in allCells)
        {
            if (cell != null)
            {
                // Create fog visual object
                GameObject fogObject = new GameObject($"Fog_{cell.gridPosition.x}_{cell.gridPosition.z}");
                fogObject.transform.SetParent(cell.transform);
                fogObject.transform.localPosition = Vector3.up * 0.05f;
                fogObject.transform.localRotation = Quaternion.identity;
                fogObject.transform.localScale = Vector3.one * 2.5f;

                // Add mesh components
                MeshFilter meshFilter = fogObject.AddComponent<MeshFilter>();
                MeshRenderer meshRenderer = fogObject.AddComponent<MeshRenderer>();

                // Create a standard hexagon mesh
                Mesh mesh = new Mesh();
                Vector3[] vertices = new Vector3[]
                {
                    new Vector3(0f, 0, 0.5f),        // Top (standard hex size)
                    new Vector3(0.433f, 0, 0.25f),   // Top right (standard hex size)
                    new Vector3(0.433f, 0, -0.25f),  // Bottom right (standard hex size)
                    new Vector3(0f, 0, -0.5f),       // Bottom (standard hex size)
                    new Vector3(-0.433f, 0, -0.25f), // Bottom left (standard hex size)
                    new Vector3(-0.433f, 0, 0.25f)   // Top left (standard hex size)
                };
                int[] triangles = new int[]
                {
                    0, 1, 2,
                    0, 2, 3,
                    0, 3, 4,
                    0, 4, 5,
                    0, 5, 1
                };
                Vector2[] uv = new Vector2[]
                {
                    new Vector2(0.5f, 1f),    // Top
                    new Vector2(1f, 0.75f),   // Top right
                    new Vector2(1f, 0.25f),   // Bottom right
                    new Vector2(0.5f, 0f),    // Bottom
                    new Vector2(0f, 0.25f),   // Bottom left
                    new Vector2(0f, 0.75f)    // Top left
                };

                mesh.vertices = vertices;
                mesh.triangles = triangles;
                mesh.uv = uv;
                mesh.RecalculateNormals();

                meshFilter.mesh = mesh;
                
                // Create very transparent material
                Material fogMaterial = new Material(fogOfWarMaterial);
                fogMaterial.color = new Color(0.0f, 0.0f, 0.0f, 0.2f); // Very transparent
                meshRenderer.material = fogMaterial;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.sortingOrder = 10;

                fogVisuals[cell.gridPosition] = fogObject;
                // Initialize fog state for player 1 (for visualization)
                if (!playerFogStates.ContainsKey(1))
                {
                    playerFogStates[1] = new Dictionary<Vector3Int, FogState>();
                }
                playerFogStates[1][cell.gridPosition] = FogState.Unexplored;
                createdCount++;
            }
        }
        
        Debug.Log($"FogOfWarManager: Created {createdCount} transparent fog visuals");
        
        // Restore fog states and update visuals
        RevealStartingAreas();
        UpdateFogVisuals();
    }

    // Debug method to clear all fog
    [ContextMenu("Clear All Fog")]
    public void DebugClearAllFog()
    {
        foreach (var kvp in fogVisuals)
        {
            if (kvp.Value != null)
            {
                kvp.Value.SetActive(false);
            }
        }
    }

    // Debug method to show all fog
    [ContextMenu("Show All Fog")]
    public void DebugShowAllFog()
    {
        foreach (var kvp in fogVisuals)
        {
            if (kvp.Value != null)
            {
                kvp.Value.SetActive(true);
                MeshRenderer renderer = kvp.Value.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.material.color = unexploredColor;
                }
            }
        }
    }

    // Debug method to test fog positioning
    [ContextMenu("Test Fog Positioning")]
    public void DebugTestFogPositioning()
    {
        Debug.Log($"FogOfWarManager: Testing fog positioning. Total fog visuals: {fogVisuals.Count}");
        
        int visibleCount = 0;
        foreach (var kvp in fogVisuals)
        {
            if (kvp.Value != null && kvp.Value.activeInHierarchy)
            {
                visibleCount++;
                Debug.Log($"Fog at {kvp.Key}: Position = {kvp.Value.transform.position}, Local Position = {kvp.Value.transform.localPosition}");
            }
        }
        
        Debug.Log($"FogOfWarManager: {visibleCount} fog visuals are currently visible");
    }

    // Debug method to check fog states
    [ContextMenu("Check Fog States")]
    public void DebugCheckFogStates()
    {
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        Debug.Log($"FogOfWarManager: Checking fog states for {allCells.Length} cells");
        
        int unexploredCount = 0;
        int exploredCount = 0;
        int visibleCount = 0;
        int noFogCount = 0;
        
        foreach (var cell in allCells)
        {
            if (cell != null)
            {
                // Check fog state for player 1 (for visualization)
                if (playerFogStates.ContainsKey(1) && playerFogStates[1].ContainsKey(cell.gridPosition))
                {
                    FogState state = playerFogStates[1][cell.gridPosition];
                    switch (state)
                    {
                        case FogState.Unexplored:
                            unexploredCount++;
                            break;
                        case FogState.Explored:
                            exploredCount++;
                            break;
                        case FogState.Visible:
                            visibleCount++;
                            break;
                    }
                }
                else
                {
                    noFogCount++;
                }
            }
        }
        
        Debug.Log($"FogOfWarManager: Fog states - Unexplored: {unexploredCount}, Explored: {exploredCount}, Visible: {visibleCount}, No Fog: {noFogCount}");
    }

    // Debug method to manually reveal all player cities
    [ContextMenu("Reveal All Player Cities")]
    public void DebugRevealAllPlayerCities()
    {
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        int citiesFound = 0;
        
        foreach (var cell in allCells)
        {
            if (cell != null && cell.hasCity && cell.cityOwnerID == 1)
            {
                Debug.Log($"FogOfWarManager: Found player city at {cell.gridPosition}");
                RevealArea(cell.gridPosition, cityVisionRange, true);
                citiesFound++;
            }
        }
        
        Debug.Log($"FogOfWarManager: Revealed {citiesFound} player cities");
        UpdateFogVisuals();
    }

    // Debug method to set all cells to unexplored
    [ContextMenu("Set All Cells Unexplored")]
    public void DebugSetAllCellsUnexplored()
    {
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        
        // Initialize fog state for player 1 (for visualization)
        if (!playerFogStates.ContainsKey(1))
        {
            playerFogStates[1] = new Dictionary<Vector3Int, FogState>();
        }
        
        foreach (var cell in allCells)
        {
            if (cell != null)
            {
                playerFogStates[1][cell.gridPosition] = FogState.Unexplored;
            }
        }
        
        Debug.Log($"FogOfWarManager: Set {allCells.Length} cells to unexplored");
        UpdateFogVisuals();
    }

    // Debug method to completely reset and reinitialize fog of war
    [ContextMenu("Complete Fog Reset")]
    public void DebugCompleteFogReset()
    {
        Debug.Log("FogOfWarManager: Starting complete fog reset");
        
        // Clear everything
        foreach (var fogObject in fogVisuals.Values)
        {
            if (fogObject != null)
            {
                Destroy(fogObject);
            }
        }
        fogVisuals.Clear();
        playerFogStates.Clear();
        
        // Wait a frame then reinitialize
        StartCoroutine(CompleteFogResetCoroutine());
    }

    private IEnumerator CompleteFogResetCoroutine()
    {
        yield return new WaitForSeconds(0.1f);
        InitializeFogOfWar();
    }

    // Debug method to test path-based revelation
    [ContextMenu("Test Path Revelation")]
    public void DebugTestPathRevelation()
    {
        Debug.Log("FogOfWarManager: Testing path-based revelation");
        
        // Find a player unit
        var allUnits = FindObjectsByType<Unit>(FindObjectsSortMode.None);
        Unit playerUnit = null;
        
        foreach (var unit in allUnits)
        {
            if (unit != null && unit.ownerId == 1)
            {
                playerUnit = unit;
                break;
            }
        }
        
        if (playerUnit != null)
        {
            Debug.Log($"FogOfWarManager: Found player unit at {playerUnit.gridPosition}");
            RevealArea(playerUnit.gridPosition, 2, true);
            UpdateFogVisuals();
        }
        else
        {
            Debug.Log("FogOfWarManager: No player unit found for testing");
        }
    }

    // Debug method to test path revelation between two points
    [ContextMenu("Test Path Between Points")]
    public void DebugTestPathBetweenPoints()
    {
        Debug.Log("FogOfWarManager: Testing path revelation between two points");
        
        // Find a player unit
        var allUnits = FindObjectsByType<Unit>(FindObjectsSortMode.None);
        Unit playerUnit = null;
        
        foreach (var unit in allUnits)
        {
            if (unit != null && unit.ownerId == 1)
            {
                playerUnit = unit;
                break;
            }
        }
        
        if (playerUnit != null && hexGrid != null)
        {
            var startCell = hexGrid.GetCell(playerUnit.gridPosition);
            // Find a distant cell to test pathfinding
            var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
            HexCell targetCell = null;
            
            foreach (var cell in allCells)
            {
                if (cell != null && cell != startCell)
                {
                    int distance = HexDistance(startCell.gridPosition, cell.gridPosition);
                    if (distance > 3) // Find a cell that's at least 3 hexes away
                    {
                        targetCell = cell;
                        break;
                    }
                }
            }
            
            if (targetCell != null)
            {
                Debug.Log($"FogOfWarManager: Testing path from {startCell.gridPosition} to {targetCell.gridPosition}");
                var path = Pathfinding.FindPath(startCell, targetCell);
                
                if (path != null && path.Count > 0)
                {
                    Debug.Log($"FogOfWarManager: Path found with {path.Count} cells");
                    foreach (var pathCell in path)
                    {
                        if (pathCell != null)
                        {
                            RevealArea(pathCell.gridPosition, 1, true);
                        }
                    }
                    UpdateFogVisuals();
                }
                else
                {
                    Debug.Log("FogOfWarManager: No path found between points");
                }
            }
            else
            {
                Debug.Log("FogOfWarManager: No suitable target cell found for testing");
            }
        }
        else
        {
            Debug.Log("FogOfWarManager: No player unit or hexGrid found for testing");
        }
    }
    
    private int HexDistance(Vector3Int a, Vector3Int b)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dy = Mathf.Abs(a.y - b.y);
        int dz = Mathf.Abs(a.z - b.z);
        return (dx + dy + dz) / 2;
    }

    private void OnDestroy()
    {
        // Clean up fog visuals
        foreach (var fogObject in fogVisuals.Values)
        {
            if (fogObject != null)
            {
                Destroy(fogObject);
            }
        }
        fogVisuals.Clear();
        playerFogStates.Clear();
    }
}
