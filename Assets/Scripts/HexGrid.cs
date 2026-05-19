using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using GameEnums;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class HexGrid : MonoBehaviour
{
    [SerializeField]  // Added SerializeField to ensure Unity inspector can modify these
    private int width = 20;
    [SerializeField]
    private int height = 20;
    
    // Public getters for grid dimensions
    public int Width => width;
    public int Height => height;
    
    [SerializeField]
    private float hexSize = 0.8f;
    [SerializeField]
    private GameObject hexPrefab;
    [SerializeField]
    private int numberOfAIPlayers = 3;
    [SerializeField]
    private HexCell.TerrainMaterials terrainMaterials;

    // Terrain generation parameters
    [Header("Terrain Generation")]
    [Range(0f, 1f)]
    [SerializeField]
    private float mountainPercent = 0.1f;
    [Range(0f, 1f)]
    [SerializeField]
    private float forestPercent = 0.2f;
    [Range(0f, 1f)]
    [SerializeField]
    private float desertPercent = 0.12f;
    [Range(0f, 1f)]
    [SerializeField]
    private float waterPercent = 0.18f;
    [Range(0f, 1f)]
    [SerializeField]
    private float plainPercent = 0.2f;

    private HexCell[] cells;
    private Dictionary<Vector3Int, HexCell> cellMap = new Dictionary<Vector3Int, HexCell>();
    private float innerRadius;
    private float outerRadius;
    private float horizontalSpacing;
    private float verticalSpacing;

    public static HexGrid Instance { get; private set; }
    public bool IsGridGenerated { get; private set; } = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
        // Load required assets if not set in inspector
        if (hexPrefab == null)
        {
            hexPrefab = Resources.Load<GameObject>("Prefabs/HexCell");
            if (hexPrefab == null)
            {
#if UNITY_EDITOR
                // Try loading from Assets/Prefabs if not found in Resources (Editor only)
                hexPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/HexCell.prefab");
                if (hexPrefab == null)
                {
                    Debug.LogError("HexCell prefab not found! Please ensure it exists in either Resources/Prefabs or Assets/Prefabs folder.");
                    return;
                }
#else
                Debug.LogError("HexCell prefab not found! Please ensure it exists in Resources/Prefabs folder.");
                return;
#endif
            }
        }

        if (terrainMaterials == null)
        {
            terrainMaterials = new HexCell.TerrainMaterials
            {
                plainMaterial = Resources.Load<Material>("Materials/PlainMaterial"),
                mountainMaterial = Resources.Load<Material>("Materials/MountainMaterial"),
                forestMaterial = Resources.Load<Material>("Materials/ForestMaterial"),
                desertMaterial = Resources.Load<Material>("Materials/DesertMaterial"),
                waterMaterial = Resources.Load<Material>("Materials/WaterMaterial")
            };

            if (terrainMaterials.plainMaterial == null || terrainMaterials.mountainMaterial == null ||
                terrainMaterials.forestMaterial == null || terrainMaterials.desertMaterial == null ||
                terrainMaterials.waterMaterial == null)
            {
                Debug.LogError("One or more terrain materials not found in Resources/Materials folder!");
                return;
            }
        }
    }

    void Start()
    {
        if (DebugSettings.VerboseLogs) Debug.Log("HexGrid: Starting grid generation");
        CalculateHexMetrics();
        CreateGrid();
    }

    // Add method to set size
    public void SetGridSize(int newWidth, int newHeight)
    {
        StopAllCoroutines(); // Stop any running coroutines before changing grid
        width = newWidth;
        height = newHeight;
        // If we're already initialized, recreate the grid
        if (cells != null)
        {
            // Clean up existing cells
            foreach (var cell in cells)
            {
                if (cell != null)
                {
                    Destroy(cell.gameObject);
                }
            }
            cellMap.Clear();
            // Recreate grid
            CalculateHexMetrics();
            CreateGrid();
        }
    }

    private void CalculateHexMetrics()
    {
        outerRadius = hexSize;
        innerRadius = outerRadius * 0.866025404f; // sqrt(3)/2
        
        // Calculate the spacing between hexes - adjusted for better visibility
        horizontalSpacing = innerRadius * 2f;
        verticalSpacing = outerRadius * 1.5f;

        // Log the grid dimensions for debugging
        if (DebugSettings.VerboseLogs) Debug.Log($"Creating hex grid with dimensions: {width}x{height}");
        if (DebugSettings.VerboseLogs) Debug.Log($"Grid world size will be approximately: {width * horizontalSpacing}x{height * verticalSpacing}");
    }

    private void CreateGrid()
    {
        if (DebugSettings.VerboseLogs) Debug.Log($"Starting grid creation with {width * height} cells");
        cells = new HexCell[height * width];

        // Create cells in batches to prevent freezing
        StartCoroutine(CreateGridCoroutine());
    }

    private System.Collections.IEnumerator CreateGridCoroutine()
    {
        int cellsPerFrame = 100; // Number of cells to create per frame
        int totalCells = width * height;
        int cellsCreated = 0;

        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                if (DebugSettings.VerboseLogs) Debug.Log($"HexGrid: About to create cell at ({x}, {z}), total created so far: {cellsCreated}");
                CreateCell(x, z, cellsCreated);
                cellsCreated++;

                // Yield every cellsPerFrame to prevent freezing
                if (cellsCreated % cellsPerFrame == 0)
                {
                    if (DebugSettings.VerboseLogs) Debug.Log($"HexGrid: Yielding after creating {cellsCreated} cells");
                    yield return null;
                }
            }
        }

        if (DebugSettings.VerboseLogs) Debug.Log($"HexGrid: Finished creating {cellsCreated} cells");

        // Set up neighbors after all cells are created
        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                SetupNeighbors(x, z);
            }
        }

        GenerateTerrain();
        PlaceCities();

        if (DebugSettings.VerboseLogs) Debug.Log("HexGrid: Grid generation complete");
        IsGridGenerated = true;
        OnGridGenerationComplete?.Invoke();
    }

    public event System.Action OnGridGenerationComplete;

    private void CreateCell(int x, int z, int i)
    {
        if (DebugSettings.VerboseLogs) Debug.Log($"HexGrid: Creating cell at ({x}, {z}), index {i}");
        if (hexPrefab == null)
        {
            Debug.LogError("HexGrid: hexPrefab is null at CreateCell!");
            return;
        }
        Vector3 position = CalculateHexPosition(x, z);
        GameObject cellObject = null;
        try {
            cellObject = Instantiate(hexPrefab, position, Quaternion.identity, transform);
        } catch (System.Exception e) {
            Debug.LogError($"HexGrid: Exception during Instantiate: {e.Message}");
            return;
        }
        if (cellObject == null)
        {
            Debug.LogError($"HexGrid: Instantiated cellObject is null at ({x}, {z})");
            return;
        }
        if (DebugSettings.VerboseLogs) Debug.Log($"HexGrid: Instantiated cellObject at ({x}, {z})");
        cellObject.name = $"Hex_Cell_{x}_{z}";

        HexCell cell = cellObject.GetComponent<HexCell>();
        if (cell == null)
        {
            Debug.LogError($"HexGrid: HexCell component missing on instantiated prefab at ({x}, {z})");
            return;
        }
        cells[i] = cell;

        // Convert offset coordinates to cube coordinates
        int cubeX = x - (z - (z & 1)) / 2;
        int cubeZ = z;
        int cubeY = -cubeX - cubeZ;
        cell.gridPosition = new Vector3Int(cubeX, cubeY, cubeZ);
        cellMap[cell.gridPosition] = cell;

        // Set terrain materials
        cell.materials = terrainMaterials;

        // Ensure the cell is active
        cellObject.SetActive(true);
    }

    Vector3 CalculateHexPosition(int x, int z)
    {
        float offset = z % 2 == 0 ? 0f : horizontalSpacing * 0.5f;
        float xPos = (x * horizontalSpacing) + offset;
        float zPos = z * verticalSpacing;

        return new Vector3(xPos, 0f, zPos);
    }

    void SetupNeighbors(int x, int z)
    {
        // Convert offset coordinates to cube coordinates
        int cubeX = x - (z - (z & 1)) / 2;
        int cubeZ = z;
        int cubeY = -cubeX - cubeZ;
        Vector3Int position = new Vector3Int(cubeX, cubeY, cubeZ);
        
        HexCell cell = GetCell(position);
        if (cell == null) return;

        // Cube coordinate neighbors (always the same pattern)
        Vector3Int[] cubeNeighbors = new Vector3Int[]
        {
            new Vector3Int(cubeX + 1, cubeY - 1, cubeZ),     // Right
            new Vector3Int(cubeX + 1, cubeY, cubeZ - 1),     // Upper right
            new Vector3Int(cubeX, cubeY + 1, cubeZ - 1),     // Upper left
            new Vector3Int(cubeX - 1, cubeY + 1, cubeZ),     // Left
            new Vector3Int(cubeX - 1, cubeY, cubeZ + 1),     // Lower left
            new Vector3Int(cubeX, cubeY - 1, cubeZ + 1)      // Lower right
        };

        for (int i = 0; i < 6; i++)
        {
            Vector3Int neighborPos = cubeNeighbors[i];
            // Check if neighbor exists in our grid
            if (IsValidCubeCoordinate(neighborPos))
            {
                cell.neighbors[i] = GetCell(neighborPos);
            }
        }
    }

    bool IsValidCoordinate(Vector3Int position)
    {
        return position.x >= 0 && position.x < width && 
               position.z >= 0 && position.z < height;
    }
    
    bool IsValidCubeCoordinate(Vector3Int cubePosition)
    {
        // Check if this cube coordinate exists in our cellMap
        return cellMap.ContainsKey(cubePosition);
    }

    public HexCell GetCell(Vector3Int position)
    {
        if (cellMap.TryGetValue(position, out HexCell cell))
        {
            return cell;
        }
        return null;
    }


    public HexCell GetCellAtWorldPosition(Vector3 worldPosition)
    {
        // Convert world position to hex grid coordinates
        float x = worldPosition.x;
        float z = worldPosition.z;

        // Adjust for hex grid offset
        float offset = Mathf.Floor(z / 0.866f) % 2 == 0 ? 0f : 0.5f;
        
        // Convert to grid coordinates
        int gridX = Mathf.RoundToInt(x - offset);
        int gridZ = Mathf.RoundToInt(z / 0.866f);

        return GetCell(new Vector3Int(gridX, 0, gridZ));
    }

    private void GenerateTerrain()
    {
        // Perlin noise parameters
        float noiseScale = 0.08f; // Lower = larger continents/oceans
        float noiseOffsetX = Random.Range(0f, 1000f);
        float noiseOffsetZ = Random.Range(0f, 1000f);

        // Normalize terrain percentages
        float total = waterPercent + desertPercent + forestPercent + mountainPercent + plainPercent;
        float w = waterPercent / total;
        float d = desertPercent / total;
        float f = forestPercent / total;
        float m = mountainPercent / total;
        float p = plainPercent / total;

        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                int index = x + z * width;
                HexCell cell = cells[index];
                float nx = (float)x / width;
                float nz = (float)z / height;
                float perlin = Mathf.PerlinNoise(noiseOffsetX + nx / noiseScale, noiseOffsetZ + nz / noiseScale);

                // Assign terrain based on normalized thresholds
                if (perlin < w)
                {
                    cell.SetTerrainType(HexCell.TerrainType.Water);
                }
                else if (perlin < w + d)
                {
                    cell.SetTerrainType(HexCell.TerrainType.Desert);
                }
                else if (perlin < w + d + p)
                {
                    cell.SetTerrainType(HexCell.TerrainType.Plain);
                }
                else if (perlin < w + d + p + f)
                {
                    cell.SetTerrainType(HexCell.TerrainType.Forest);
                }
                else
                {
                    cell.SetTerrainType(HexCell.TerrainType.Mountain);
                }
            }
        }

        // Generate resources after terrain
        GenerateResources();
    }

    private void GenerateResources()
    {
        foreach (var cell in cells)
        {
            if (cell != null && !cell.hasCity)
            {
                ResourceType resourceType = GetSuitableResource(cell.terrainType);
                cell.SetResource(resourceType);
            }
            else
            {
                cell.SetResource(ResourceType.None);
            }
        }
    }

    private ResourceType GetSuitableResource(HexCell.TerrainType terrain)
    {
        switch (terrain)
        {
            case HexCell.TerrainType.Mountain:
                return Random.value < 0.5f ? ResourceType.Iron : ResourceType.Stone;
            
            case HexCell.TerrainType.Forest:
                return Random.value < 0.7f ? ResourceType.Wood : ResourceType.Gems;
            
            case HexCell.TerrainType.Desert:
                return Random.value < 0.6f ? ResourceType.Gold : ResourceType.Gems;
            
            case HexCell.TerrainType.Plain:
                return Random.value < 0.8f ? ResourceType.Food : ResourceType.Gold;
            
            default:
                return ResourceType.None;
        }
    }

    private void PlaceCities()
    {
        if (DebugSettings.VerboseLogs) Debug.Log($"Starting city placement with {numberOfAIPlayers} AI players...");
        
        // Place player city in the center
        int centerX = width / 2;
        int centerZ = height / 2;
        int centerIndex = centerX + centerZ * width;
        
        // Make sure the center cell is suitable for a city
        if (cells[centerIndex].terrainType != HexCell.TerrainType.Water && 
            cells[centerIndex].terrainType != HexCell.TerrainType.Mountain)
        {
            cells[centerIndex].SetCity(true, 1); // Player ID is 1
            if (DebugSettings.VerboseLogs) Debug.Log("Player city placed in center");
        }
        else
        {
            // Find the nearest suitable cell for the player city
            HexCell playerCityCell = FindNearestSuitableCell(centerX, centerZ);
            if (playerCityCell != null)
            {
                playerCityCell.SetCity(true, 1); // Player ID is 1
                if (DebugSettings.VerboseLogs) Debug.Log($"Player city placed at alternate location: ({playerCityCell.gridPosition.x}, {playerCityCell.gridPosition.z})");
            }
            else
            {
                Debug.LogError("Could not find suitable location for player city!");
                return;
            }
        }

        // Place AI cities
        List<HexCell> availableCells = new List<HexCell>();
        
        // First, collect all potentially suitable cells
        for (int i = 0; i < cells.Length; i++)
        {
            HexCell cell = cells[i];
            if (cell != null && 
                cell.terrainType != HexCell.TerrainType.Water && 
                cell.terrainType != HexCell.TerrainType.Mountain &&
                !cell.hasCity &&
                !IsNearCity(cell))
            {
                availableCells.Add(cell);
            }
        }

        if (DebugSettings.VerboseLogs) Debug.Log($"Found {availableCells.Count} suitable locations for AI cities");

        if (availableCells.Count == 0)
        {
            Debug.LogError("No suitable locations found for AI cities!");
            return;
        }

        // Sort cells by hex distance from center to spread cities out
        availableCells.Sort((a, b) => 
        {
            int distB = HexDistance(b, cells[centerIndex]);
            int distA = HexDistance(a, cells[centerIndex]);
            return distB.CompareTo(distA); // Sort by descending distance to spread cities out
        });

        // Place AI cities at maximum distances from each other
        // Először helyezzük el az első AI várost, majd a következőket a legnagyobb távolságra
        int aiCitiesPlaced = 0;
        List<HexCell> placedAICities = new List<HexCell>();
        
        for (int i = 0; i < availableCells.Count && aiCitiesPlaced < numberOfAIPlayers; i++)
        {
            HexCell cell = availableCells[i];
            
            // Ellenőrizzük, hogy elég messze van-e a player várostól is
            bool tooCloseToPlayer = false;
            foreach (HexCell otherCell in cells)
            {
                if (otherCell.hasCity && otherCell.isPlayerCity)
                {
                    int distanceToPlayer = HexDistance(cell, otherCell);
                    if (distanceToPlayer < 8) // Minimum 8 hex távolság a player várostól
                    {
                        tooCloseToPlayer = true;
                        break;
                    }
                }
            }
            
            if (tooCloseToPlayer) continue;
            
            // Ellenőrizzük, hogy elég messze van-e a többi AI várostól
            if (!IsNearOtherAICities(cell))
            {
                int aiId = aiCitiesPlaced + 2; // AI IDs start at 2
                if (DebugSettings.VerboseLogs) Debug.Log($"Placing AI city {aiId - 1} at ({cell.gridPosition.x}, {cell.gridPosition.z}) with ID {aiId}");
                cell.SetCity(false, aiId);
                placedAICities.Add(cell);
                aiCitiesPlaced++;
            }
        }

        if (DebugSettings.VerboseLogs) Debug.Log($"Placed {aiCitiesPlaced} AI cities");
    }

    private bool IsNearOtherAICities(HexCell cell)
    {
        int minDistance = 10; // Minimum hex distance between AI cities (növelve a nagyobb távolságért)
        
        foreach (HexCell otherCell in cells)
        {
            if (otherCell.hasCity && !otherCell.isPlayerCity)
            {
                int distance = HexDistance(cell, otherCell);
                if (distance < minDistance)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private int HexDistance(HexCell a, HexCell b)
    {
        if (a == null || b == null) return int.MaxValue;
        
        int dx = Mathf.Abs(a.gridPosition.x - b.gridPosition.x);
        int dy = Mathf.Abs(a.gridPosition.y - b.gridPosition.y);
        int dz = Mathf.Abs(a.gridPosition.z - b.gridPosition.z);
        
        return (dx + dy + dz) / 2;
    }

    private HexCell FindNearestSuitableCell(int startX, int startZ)
    {
        // Search in expanding rings
        for (int radius = 1; radius < Mathf.Max(width, height); radius++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    int x = startX + dx;
                    int z = startZ + dz;
                    
                    if (x >= 0 && x < width && z >= 0 && z < height)
                    {
                        int index = x + z * width;
                        HexCell cell = cells[index];
                        if (cell.terrainType != HexCell.TerrainType.Water && 
                            cell.terrainType != HexCell.TerrainType.Mountain)
                        {
                            return cell;
                        }
                    }
                }
            }
        }
        return null;
    }

    private bool IsNearCity(HexCell cell)
    {
        // Check if there's a city within 3 hexes
        if (cell.hasCity) return true;
        
        // Check first ring (immediate neighbors)
        foreach (HexCell neighbor in cell.neighbors)
        {
            if (neighbor != null && neighbor.hasCity)
                return true;
        }

        // Check second ring of neighbors
        foreach (HexCell firstRingCell in cell.neighbors)
        {
            if (firstRingCell != null)
            {
                foreach (HexCell secondRingNeighbor in firstRingCell.neighbors)
                {
                    if (secondRingNeighbor != null && secondRingNeighbor.hasCity)
                        return true;
                }
            }
        }

        return false;
    }

    private void UpdateCellInfo(HexCell cell)
    {
        if (cell == null) return;

        if (cell.hasCity || cell.resourceType != ResourceType.None)
        {
            // ... existing code ...
        }
    }

    public List<HexCellSaveData> ExportCellsToSaveData()
    {
        var cellDataList = new List<HexCellSaveData>();
        foreach (var cell in cells)
        {
            var data = new HexCellSaveData
            {
                gridPosition = cell.gridPosition,
                terrainType = (GameEnums.TerrainType)cell.terrainType,
                resourceType = cell.resourceType,
                resourceAmount = cell.resourceAmount,
                baseResourceYield = cell.baseResourceYield,
                hasCity = cell.hasCity,
                isPlayerCity = cell.isPlayerCity,
                cityOwnerID = cell.cityOwnerID,
                population = cell.population != null ? new PopulationSaveData
                {
                    count = cell.population.count,
                    growthProgress = cell.population.growthProgress,
                    growthRate = cell.population.growthRate,
                    happiness = cell.population.happiness,
                    productivity = cell.population.productivity
                } : null,
                
                // City Health
                cityCurrentHealth = cell.cityCurrentHealth,
                cityMaxHealth = cell.cityMaxHealth,
                
                // Unit Production
                isProducingUnit = cell.isProducingUnit,
                unitInProduction = cell.unitInProduction.ToString(),
                unitProductionProgress = cell.unitProductionProgress,
                unitProductionTime = cell.unitProductionTime,
                
                // Improvements
                improvement = cell.improvement
            };
            cellDataList.Add(data);
        }
        return cellDataList;
    }

    public void ImportCellsFromSaveData(List<HexCellSaveData> cellDataList)
    {
        foreach (var data in cellDataList)
        {
            if (cellMap.TryGetValue(data.gridPosition, out var cell))
            {
                cell.terrainType = (HexCell.TerrainType)data.terrainType;
                cell.resourceType = data.resourceType;
                cell.resourceAmount = data.resourceAmount;
                cell.baseResourceYield = data.baseResourceYield;
                cell.hasCity = data.hasCity;
                cell.isPlayerCity = data.isPlayerCity;
                cell.cityOwnerID = data.cityOwnerID;
                if (data.population != null)
                {
                    cell.population = new Population
                    {
                        count = data.population.count,
                        growthProgress = data.population.growthProgress,
                        growthRate = data.population.growthRate,
                        happiness = data.population.happiness,
                        productivity = data.population.productivity
                    };
                }
                else
                {
                    cell.population = null;
                }
                
                // Restore City Health
                cell.cityCurrentHealth = data.cityCurrentHealth;
                cell.cityMaxHealth = data.cityMaxHealth;
                
                // Restore Unit Production
                cell.isProducingUnit = data.isProducingUnit;
                if (System.Enum.TryParse(data.unitInProduction, out Unit.UnitType unitType))
                {
                    cell.unitInProduction = unitType;
                }
                cell.unitProductionProgress = data.unitProductionProgress;
                cell.unitProductionTime = data.unitProductionTime;
                
                if (cell.isProducingUnit)
                {
                    Debug.Log($"[HexGrid] Loaded production for cell {cell.gridPosition}: {cell.unitInProduction}, Progress: {cell.unitProductionProgress}/{cell.unitProductionTime}");
                }
                
                // Restore Improvements
                cell.improvement = data.improvement;
                // Re-instantiate improvement visual if needed
                if (cell.improvement != HexCell.ImprovementType.None)
                {
                    cell.BuildImprovement(cell.improvement);
                }
                cell.UpdateVisuals();
            }
        }
    }

    public void StopAllGridCoroutines()
    {
        StopAllCoroutines();
    }

    public int GetCityCount(int ownerID)
    {
        int count = 0;
        if (cells != null)
        {
            foreach (var cell in cells)
            {
                if (cell != null && cell.hasCity && cell.cityOwnerID == ownerID)
                {
                    count++;
                }
            }
        }
        return count;
    }

    public int GetTotalCityCount()
    {
        int count = 0;
        if (cells != null)
        {
            foreach (var cell in cells)
            {
                if (cell != null && cell.hasCity)
                {
                    count++;
                }
            }
        }
        return count;
    }

    private void OnDestroy()
    {
        Debug.Log("HexGrid: OnDestroy called!");
    }
} 