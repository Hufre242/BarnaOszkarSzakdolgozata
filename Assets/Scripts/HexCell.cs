using UnityEngine;
using System.Collections.Generic;
using GameEnums;
using System.Linq;

public class HexCell : MonoBehaviour
{
    public enum TerrainType
    {
        Plain,
        Mountain,
        Forest,
        Desert,
        Water
    }

    public enum ImprovementType
    {
        None,
        Sawmill,
        Farm,
        Mine
        // Add more as needed
    }

    [System.Serializable]
    public class TerrainMaterials
    {
        public Material plainMaterial;
        public Material mountainMaterial;
        public Material forestMaterial;
        public Material desertMaterial;
        public Material waterMaterial;
    }

    public Vector3Int gridPosition;
    public HexCell[] neighbors = new HexCell[6];
    public TerrainType terrainType;
    public ResourceType resourceType;
    public bool hasCity;
    public bool isPlayerCity;
    public int cityOwnerID = 0; // 0 for unowned, 1 for player, 2+ for AI
    public GameObject cityObject;
    public TerrainMaterials materials;

    [Header("City Properties")]
    public Population population;
    // City health for combat
    public int cityMaxHealth = 20;
    public int cityCurrentHealth = 20;
    // Unit production
    public bool isProducingUnit = false;
    public Unit.UnitType unitInProduction;
    public int unitProductionProgress = 0;
    public int unitProductionTime = 0;
    
    [Header("Resource Properties")]
    public int resourceAmount;
    public int baseResourceYield;
    private Dictionary<ResourceType, int> storedResources = new Dictionary<ResourceType, int>();

    private HexMesh hexMesh;
    private MeshRenderer meshRenderer;
    private CityManager cityManager;
    private TerritoryManager territoryManager;

    public ImprovementType improvement = ImprovementType.None;

    [Header("Improvement Prefabs")]
    public GameObject sawmillPrefab;
    public GameObject farmPrefab;
    public GameObject minePrefab;
    private GameObject improvementObject; // The current improvement visual
    public enum HighlightType { None, Move, Attack }
    public HighlightType highlightType = HighlightType.None;
    private Color originalColor = Color.white;
    private static readonly Color moveHighlightColor = new Color(0f, 1f, 0f, 1f); // Bright green
    private static readonly Color attackHighlightColor = new Color(1f, 0f, 0f, 1f); // Bright red
    
    // Fog of War properties
    public bool isVisible = false;
    public bool isExplored = false;

    private void Awake()
    {
        // Ensure we have all required components
        if (GetComponent<MeshFilter>() == null)
        {
            gameObject.AddComponent<MeshFilter>();
        }

        if (GetComponent<MeshRenderer>() == null)
        {
            meshRenderer = gameObject.AddComponent<MeshRenderer>();
        }
        else
        {
            meshRenderer = GetComponent<MeshRenderer>();
        }

        if (GetComponent<BoxCollider>() == null)
        {
            BoxCollider collider = gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(1.7f, 0.1f, 1.7f);
            collider.center = new Vector3(0, 0.05f, 0);
        }

        hexMesh = GetComponent<HexMesh>();
        if (hexMesh == null)
        {
            hexMesh = gameObject.AddComponent<HexMesh>();
        }

        cityManager = FindAnyObjectByType<CityManager>();
        territoryManager = FindAnyObjectByType<TerritoryManager>();

        if (territoryManager == null)
        {
            Debug.LogError("TerritoryManager not found!");
        }
    }

    private void Start()
    {
        if (hasCity)
        {
            population = new Population();
            // Initialize city health
            cityCurrentHealth = cityMaxHealth;
        }
        InitializeStoredResources();
        UpdateVisuals();
        if (hexMesh != null)
        {
            hexMesh.Triangulate(this);
        }
        if (meshRenderer != null && meshRenderer.material != null)
        {
            originalColor = meshRenderer.material.color;
        }
    }

    private void InitializeStoredResources()
    {
        foreach (ResourceType type in System.Enum.GetValues(typeof(ResourceType)))
        {
            storedResources[type] = 0;
        }
    }

    public void OnTurnEnd()
    {
        if (hasCity)
        {
            population.OnTurnEnd();
            GenerateResources();
        }
    }

    private void GenerateResources()
    {
        if (resourceType != ResourceType.None)
        {
            int yield = GetResourceYield();
            if (hasCity)
            {
                yield = Mathf.RoundToInt(yield * population.GetResourceMultiplier());
            }
            storedResources[resourceType] += yield;
        }
    }

    public int GetStoredResource(ResourceType type)
    {
        return storedResources.ContainsKey(type) ? storedResources[type] : 0;
    }

    public void ClearStoredResources()
    {
        foreach (ResourceType type in System.Enum.GetValues(typeof(ResourceType)))
        {
            storedResources[type] = 0;
        }
    }

    public void SetTerrainType(TerrainType type)
    {
        terrainType = type;
        UpdateVisuals();
    }

    public void SetResource(ResourceType type)
    {
        resourceType = type;
        // TODO: Add visual representation of resources
    }

    public void SetCity(bool isPlayer, int ownerID = -1)
    {
        // Remove existing city if any
        if (cityObject != null)
        {
            Destroy(cityObject);
            cityObject = null;
        }

        // Város élet inicializálása (új város vagy elfoglalás után)
        // Ha az élet 0 vagy kevesebb, vagy ha új város (ownerID változott), akkor reseteljük
        bool isNewCity = (cityOwnerID != ownerID);
        if (isNewCity || cityCurrentHealth <= 0)
        {
            cityCurrentHealth = cityMaxHealth;
        }
        
        hasCity = true;
        isPlayerCity = isPlayer;
        cityOwnerID = ownerID;

        Debug.Log($"Setting city at ({gridPosition.x}, {gridPosition.z}) - IsPlayer: {isPlayer}, OwnerID: {ownerID}, Health: {cityCurrentHealth}/{cityMaxHealth}");

        // Create new city object
        if (cityManager == null)
        {
            cityManager = FindAnyObjectByType<CityManager>();
        }
        
        if (cityManager != null)
        {
            cityManager.PlaceCity(this, isPlayer, ownerID);
        }
        else
        {
            Debug.LogError($"CityManager not found when trying to place city at {gridPosition}! IsPlayer: {isPlayer}, OwnerID: {ownerID}");
            // Fallback: create a simple city visual
            CreateFallbackCityVisual(isPlayer, ownerID);
        }

        // Update territory
        if (territoryManager != null)
        {
            Debug.Log("Updating territory for new city");
            territoryManager.UpdateTerritory(this);
        }

        // Add health bar component if not already present
        if (GetComponent<CityHealthBar>() == null)
        {
            gameObject.AddComponent<CityHealthBar>();
        }

        UpdateVisuals();
    }

    private void CreateFallbackCityVisual(bool isPlayer, int ownerID)
    {
        // Create a simple fallback city visual if CityManager is not available
        GameObject fallbackCity = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fallbackCity.name = isPlayer ? "PlayerCity_Fallback" : $"AICity_{ownerID}_Fallback";
        fallbackCity.transform.SetParent(transform);
        fallbackCity.transform.localPosition = Vector3.up * 0.2f;
        fallbackCity.transform.localScale = new Vector3(0.5f, 0.3f, 0.5f);
        
        MeshRenderer renderer = fallbackCity.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = isPlayer ? Color.blue : Color.red;
        }
        
        // Remove collider to prevent click issues
        Collider col = fallbackCity.GetComponent<Collider>();
        if (col != null)
        {
            Destroy(col);
        }
        
        cityObject = fallbackCity;
        Debug.LogWarning($"Created fallback city visual at {gridPosition} because CityManager was not found!");
    }

    public void UpdateVisuals()
    {
        if (meshRenderer != null && materials != null)
        {
            switch (terrainType)
            {
                case TerrainType.Plain:
                    meshRenderer.material = materials.plainMaterial;
                    break;
                case TerrainType.Mountain:
                    meshRenderer.material = materials.mountainMaterial;
                    break;
                case TerrainType.Forest:
                    meshRenderer.material = materials.forestMaterial;
                    break;
                case TerrainType.Desert:
                    meshRenderer.material = materials.desertMaterial;
                    break;
                case TerrainType.Water:
                    meshRenderer.material = materials.waterMaterial;
                    break;
            }
            // Apply highlight tint - always show highlights
            if (meshRenderer.material != null)
            {
                switch (highlightType)
                {
                    case HighlightType.Move:
                        meshRenderer.material.color = moveHighlightColor;
                        break;
                    case HighlightType.Attack:
                        meshRenderer.material.color = attackHighlightColor;
                        break;
                    default:
                        meshRenderer.material.color = originalColor;
                        break;
                }
            }
        }

        if (hexMesh != null)
        {
            hexMesh.Triangulate(this);
        }
    }

    public void SetHighlighted(bool highlighted)
    {
        highlightType = highlighted ? HighlightType.Move : HighlightType.None;
        UpdateVisuals();
    }

    public void SetHighlightType(HighlightType type)
    {
        highlightType = type;
        UpdateVisuals();
    }

    public int GetResourceYield()
    {
        if (resourceType == ResourceType.None) return 0;
        
        int baseYield = baseResourceYield;
        if (hasCity)
        {
            baseYield = Mathf.RoundToInt(baseYield * population.GetResourceMultiplier());
        }
        return baseYield;
    }

    // Unit production methods
    public void StartUnitProduction(Unit.UnitType type)
    {
        if (!hasCity) return;
        isProducingUnit = true;
        unitInProduction = type;
        unitProductionProgress = 0;
        switch (type)
        {
            case Unit.UnitType.Scout:
                unitProductionTime = 5;
                break;
            case Unit.UnitType.Warrior:
                unitProductionTime = 7;
                break;
            case Unit.UnitType.Settler:
                unitProductionTime = 10;
                break;
            case Unit.UnitType.Builder:
                unitProductionTime = 6;
                break;
        }
    }

    public void AdvanceUnitProduction()
    {
        if (!isProducingUnit) return;
        unitProductionProgress++;
        Debug.Log($"Unit production progress for city at {gridPosition}: {unitProductionProgress}/{unitProductionTime}");
        if (unitProductionProgress >= unitProductionTime)
        {
            // Spend resources on completion
            if (!ResourceManager.Instance.TrySpendForUnit(cityOwnerID, unitInProduction))
            {
                Debug.Log("Production complete but could not pay cost; delaying until affordable");
                unitProductionProgress = unitProductionTime; // hold at completion until paid
                return;
            }
            // Debug: Print neighbors
            Debug.Log($"City at {gridPosition} neighbors: " + string.Join(", ", neighbors.Select(n => n != null ? n.gridPosition.ToString() : "null")));

            // Find a free neighboring cell (no city, no unit, passable terrain)
            HexCell spawnCell = null;
            foreach (var neighbor in neighbors)
            {
                if (neighbor != null && !neighbor.hasCity && 
                    neighbor.terrainType != TerrainType.Water && neighbor.terrainType != TerrainType.Mountain)
                {
                    // Check if there's already a unit at this position
                    var existingUnit = UnitManager.Instance != null ? UnitManager.Instance.GetUnitAtPosition(neighbor.gridPosition) : null;
                    if (existingUnit == null)
                    {
                        spawnCell = neighbor;
                        break;
                    }
                }
            }
            
            // If no free neighbor found, try the city cell itself
            if (spawnCell == null)
            {
                var existingUnit = UnitManager.Instance != null ? UnitManager.Instance.GetUnitAtPosition(gridPosition) : null;
                if (existingUnit == null)
                {
                    Debug.LogWarning($"No valid neighbor found for city at {gridPosition}, spawning on city cell.");
                    spawnCell = this; // fallback to city cell if no free neighbor
                }
                else
                {
                    Debug.LogError($"Cannot spawn unit: city cell at {gridPosition} is occupied by unit {existingUnit.unitType}");
                    // Don't spawn the unit, but reset production to try again next turn
                    unitProductionProgress = unitProductionTime - 1; // Try again next turn
                    return;
                }
            }
            else
            {
                Debug.Log($"Spawning unit at neighbor {spawnCell.gridPosition} of city {gridPosition}");
            }

            UnitManager.Instance.CreateUnit(unitInProduction, cityOwnerID, spawnCell.gridPosition);
            isProducingUnit = false;
            unitProductionProgress = 0;
        }
    }

    public bool IsProducingUnit() => isProducingUnit;
    public int GetUnitProductionProgress() => unitProductionProgress;
    public int GetUnitProductionTime() => unitProductionTime;
    public Unit.UnitType GetUnitInProduction() => unitInProduction;

    public void BuildImprovement(ImprovementType type)
    {
        // Validate that we can build this improvement
        if (!CanBuildImprovement(type))
        {
            Debug.LogWarning($"Cannot build {type} on this tile");
            return;
        }

        improvement = type;

        // Adjust resource type automatically if terrain/resource implies it
        // If tile has no specific resource, assign one consistent with improvement to enable yield
        if (resourceType == GameEnums.ResourceType.None)
        {
            switch (type)
            {
                case ImprovementType.Sawmill:
                    if (terrainType == TerrainType.Forest) resourceType = GameEnums.ResourceType.Wood;
                    break;
                case ImprovementType.Farm:
                    if (terrainType == TerrainType.Plain || terrainType == TerrainType.Forest)
                        resourceType = GameEnums.ResourceType.Food;
                    break;
                case ImprovementType.Mine:
                    if (terrainType == TerrainType.Mountain)
                        resourceType = GameEnums.ResourceType.Stone; // default; could randomize to Iron/Gold later
                    break;
            }
        }

        // Remove old visual if any
        if (improvementObject != null)
        {
            Destroy(improvementObject);
            improvementObject = null;
        }

        // Instantiate the correct prefab
        GameObject prefab = null;
        switch (type)
        {
            case ImprovementType.Sawmill:
                prefab = sawmillPrefab;
                break;
            case ImprovementType.Farm:
                prefab = farmPrefab;
                break;
            case ImprovementType.Mine:
                prefab = minePrefab;
                break;
        }

        if (prefab != null)
        {
            improvementObject = Instantiate(prefab, transform);
            // Ugyanolyan magasságban, mint a városok (0 magasság, hogy az egységek azok felett legyenek)
            improvementObject.transform.localPosition = Vector3.zero; // Center on hex, same height as cities
        }

        // Recompute yields immediately
        baseResourceYield = Mathf.Max(baseResourceYield, 1);
        int produced = GetResourceYieldWithImprovements();
        Debug.Log($"Improvement {type} built at {gridPosition}, now yields {produced} {resourceType}");

        Debug.Log($"Improvement {type} built at {gridPosition}");
    }

    public bool CanBuildImprovement(ImprovementType type)
    {
        // Can't build on water or if already has improvement
        if (terrainType == TerrainType.Water || improvement != ImprovementType.None)
            return false;

        // If this tile has a specific resource, only allow the matching improvement
        if (resourceType != GameEnums.ResourceType.None)
        {
            switch (resourceType)
            {
                case GameEnums.ResourceType.Wood:
                    return type == ImprovementType.Sawmill;
                case GameEnums.ResourceType.Food:
                    return type == ImprovementType.Farm;
                case GameEnums.ResourceType.Stone:
                case GameEnums.ResourceType.Iron:
                case GameEnums.ResourceType.Gold:
                case GameEnums.ResourceType.Gems:
                    return type == ImprovementType.Mine;
                default:
                    return false;
            }
        }

        // No specific resource on this tile: allow by terrain
        switch (type)
        {
            case ImprovementType.Sawmill:
                return terrainType == TerrainType.Forest;
            case ImprovementType.Farm:
                return terrainType == TerrainType.Plain || terrainType == TerrainType.Forest;
            case ImprovementType.Mine:
                return terrainType == TerrainType.Mountain;
            default:
                return false;
        }
    }

    public int GetResourceYieldWithImprovements()
    {
        int baseYield = GetResourceYield();
        
        // Apply improvement bonuses
        switch (improvement)
        {
            case ImprovementType.Sawmill:
                if (resourceType == GameEnums.ResourceType.Wood)
                    return baseYield + 3; // tuned +3 wood from sawmill
                break;
            
            case ImprovementType.Farm:
                if (resourceType == GameEnums.ResourceType.Food)
                    return baseYield + 2; // keep +2 food from farm
                break;
            
            case ImprovementType.Mine:
                if (resourceType == GameEnums.ResourceType.Stone || 
                    resourceType == GameEnums.ResourceType.Iron)
                    return baseYield + 3; // tuned +3 stone/iron from mine
                if (resourceType == GameEnums.ResourceType.Gold)
                    return baseYield + 1; // tuned +1 gold from mine (rarer)
                if (resourceType == GameEnums.ResourceType.Gems)
                    return baseYield + 2; // tuned +2 gems from mine
                break;
        }
        
        return baseYield;
    }

    // Fog of War methods
    public void SetFogState(bool visible, bool explored)
    {
        isVisible = visible;
        isExplored = explored;
        UpdateFogVisuals();
    }

    private void UpdateFogVisuals()
    {
        // Hide/show city and improvement objects based on visibility
        if (cityObject != null)
        {
            cityObject.SetActive(isVisible);
        }
        
        if (improvementObject != null)
        {
            improvementObject.SetActive(isVisible);
        }
    }

    public bool CanBeSeen()
    {
        return isVisible;
    }

    public bool HasBeenExplored()
    {
        return isExplored;
    }

    /// <summary>
    /// Város támadása - csökkenti az életet
    /// </summary>
    public void TakeCityDamage(int damage)
    {
        if (!hasCity) return;
        
        cityCurrentHealth = Mathf.Max(0, cityCurrentHealth - damage);
        Debug.Log($"City at {gridPosition} (Owner {cityOwnerID}) took {damage} damage. Health: {cityCurrentHealth}/{cityMaxHealth}");
        
        if (cityCurrentHealth <= 0)
        {
            Debug.Log($"City at {gridPosition} (Owner {cityOwnerID}) has been destroyed!");
        }
    }

    /// <summary>
    /// Város élet visszaállítása (elfoglalás után)
    /// </summary>
    public void ResetCityHealth()
    {
        if (hasCity)
        {
            cityCurrentHealth = cityMaxHealth;
        }
    }

    /// <summary>
    /// Ellenőrzi, hogy a város elpusztult-e
    /// </summary>
    public bool IsCityDestroyed()
    {
        return hasCity && cityCurrentHealth <= 0;
    }

    /// <summary>
    /// Város élet százalékos értéke (health bar-hoz)
    /// </summary>
    public float GetCityHealthPercentage()
    {
        if (!hasCity || cityMaxHealth <= 0) return 1f;
        return (float)cityCurrentHealth / cityMaxHealth;
    }

    /// <summary>
    /// Város gyógyítása kőért cserébe
    /// </summary>
    public bool HealCityWithStone(int stoneCost = 5, int healAmount = 10)
    {
        if (!hasCity) return false;
        if (cityCurrentHealth >= cityMaxHealth) return false; // Már max életen van
        
        if (ResourceManager.Instance == null) return false;
        
        // Ellenőrizzük, hogy van-e elég kő
        float currentStone = ResourceManager.Instance.GetPlayerResource(cityOwnerID, GameEnums.ResourceType.Stone);
        if (currentStone < stoneCost) return false;
        
        // Fizetünk a kőért
        if (!ResourceManager.Instance.SpendResource(cityOwnerID, GameEnums.ResourceType.Stone, stoneCost))
        {
            return false;
        }
        
        // Gyógyítjuk a várost
        int oldHealth = cityCurrentHealth;
        cityCurrentHealth = Mathf.Min(cityMaxHealth, cityCurrentHealth + healAmount);
        int actualHeal = cityCurrentHealth - oldHealth;
        
        Debug.Log($"City at {gridPosition} healed {actualHeal} health using {stoneCost} stone. Health: {cityCurrentHealth}/{cityMaxHealth}");
        
        return true;
    }

    /// <summary>
    /// Ellenőrzi, hogy lehet-e gyógyítani a várost kővel
    /// </summary>
    public bool CanHealCityWithStone(int stoneCost = 5)
    {
        if (!hasCity) return false;
        if (cityCurrentHealth >= cityMaxHealth) return false; // Már max életen van
        
        if (ResourceManager.Instance == null) return false;
        
        // Ellenőrizzük, hogy van-e elég kő
        float currentStone = ResourceManager.Instance.GetPlayerResource(cityOwnerID, GameEnums.ResourceType.Stone);
        return currentStone >= stoneCost;
    }
} 