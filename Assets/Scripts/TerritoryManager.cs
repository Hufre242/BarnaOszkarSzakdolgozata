using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class TerritoryManager : MonoBehaviour, ITurnBased
{
    public static TerritoryManager Instance { get; private set; }

    [System.Serializable]
    public class CityColors
    {
        [SerializeField]
        public Color playerColor;
        [SerializeField]
        public Color[] aiColors = new Color[4];
    }

    [SerializeField] private float territoryHeight = 0.2f;
    [SerializeField] private float territoryScale = 0.8f;
    [SerializeField] public Material buildingMaterial;
    [SerializeField] private CityColors cityColors = new CityColors();

    [Header("Building Prefabs")]
    public GameObject[] buildingPrefabs;

    private Dictionary<HexCell, GameObject> territoryMarkers = new Dictionary<HexCell, GameObject>();

    private void Awake()
    {
        Debug.Log("TerritoryManager: Awake called!");
        if (Instance == null)
        {
            Instance = this;
            // DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void Start()
    {
        if (buildingMaterial == null)
        {
            Debug.LogError("Building material not assigned to TerritoryManager!");
        }
    }

    public void OnTurnStart()
    {
        // First, clear all existing territory markers
        foreach (var marker in territoryMarkers.Values)
        {
            if (marker != null)
            {
                Destroy(marker);
            }
        }
        territoryMarkers.Clear();

        // Get all cities and sort them by owner ID to ensure consistent updates
        var allCities = FindObjectsByType<HexCell>(FindObjectsSortMode.None)
            .Where(cell => cell.hasCity)
            .OrderBy(cell => cell.cityOwnerID)
            .ToList();

        // Update territories for each city in order
        foreach (var cityCell in allCities)
        {
            if (cityCell != null)
            {
                Debug.Log($"Updating territory for city at ({cityCell.gridPosition.x}, {cityCell.gridPosition.z}) with owner ID {cityCell.cityOwnerID}");
                UpdateTerritory(cityCell);
            }
        }
    }

    public void OnTurnEnd()
    {
        // Nothing specific needed at turn end for territories
    }

    public void UpdateTerritory(HexCell cell)
    {
        if (cell == null)
        {
            Debug.LogWarning("Attempting to update territory for a null cell!");
            return;
        }

        Debug.Log($"Updating territory for cell at ({cell.gridPosition.x}, {cell.gridPosition.z})");

        if (!cell.hasCity)
        {
            Debug.LogWarning("Attempting to update territory for a non-city cell!");
            return;
        }

        // Get the appropriate color based on ownership
        Color territoryColor;
        if (cell.cityOwnerID == 1) // Player
        {
            territoryColor = cityColors.playerColor;
            Debug.Log("Using player color");
        }
        else if (cell.cityOwnerID > 1) // AI
        {
            territoryColor = cityColors.aiColors[cell.cityOwnerID - 2];
            Debug.Log($"Using AI color {cell.cityOwnerID}");
        }
        else
        {
            Debug.LogError($"Invalid cityOwnerID: {cell.cityOwnerID}");
            territoryColor = Color.white;
        }

        // First, handle the city cell itself
        if (territoryMarkers.ContainsKey(cell))
        {
            Destroy(territoryMarkers[cell]);
            territoryMarkers.Remove(cell);
        }
        GameObject cityMarker = CreateTerritoryVisual(cell, territoryColor);
        territoryMarkers[cell] = cityMarker;

        // Then handle surrounding territory
        List<HexCell> territory = GetTerritoryCells(cell);
        Debug.Log($"Found {territory.Count} cells in territory for city at ({cell.gridPosition.x}, {cell.gridPosition.z})");

        foreach (HexCell territoryCell in territory)
        {
            if (territoryCell != null)
            {
                // Skip if the cell is another city
                if (territoryCell.hasCity && territoryCell != cell)
                    continue;

                // Check if this cell is closer to our city than its current owner
                bool shouldClaimTerritory = true;
                if (territoryCell.cityOwnerID != 0 && territoryCell.cityOwnerID != cell.cityOwnerID)
                {
                    // Find the current owner's city
                    var allCities = FindObjectsByType<HexCell>(FindObjectsSortMode.None)
                        .Where(c => c.hasCity && c.cityOwnerID == territoryCell.cityOwnerID)
                        .ToList();

                    foreach (var otherCity in allCities)
                    {
                        int distToCurrentCity = HexDistance(cell, territoryCell);
                        int distToOtherCity = HexDistance(otherCity, territoryCell);
                        
                        if (distToOtherCity < distToCurrentCity)
                        {
                            shouldClaimTerritory = false;
                            break;
                        }
                    }
                }

                if (shouldClaimTerritory)
                {
                    // Remove old territory marker if it exists
                    if (territoryMarkers.ContainsKey(territoryCell))
                    {
                        Destroy(territoryMarkers[territoryCell]);
                        territoryMarkers.Remove(territoryCell);
                    }

                    // Only create territory marker if the cell is actually being claimed
                    if (cell.cityOwnerID != 0)
                    {
                        GameObject marker = CreateTerritoryVisual(territoryCell, territoryColor);
                        territoryMarkers[territoryCell] = marker;
                    }

                    territoryCell.cityOwnerID = cell.cityOwnerID;
                    territoryCell.isPlayerCity = cell.isPlayerCity;
                }
            }
        }
    }

    private GameObject CreateTerritoryVisual(HexCell cell, Color color)
    {
        Debug.Log($"Creating territory visual for cell at {cell.transform.position} with color {color}");

        GameObject marker = new GameObject("TerritoryMarker");
        marker.transform.SetParent(cell.transform);
        marker.transform.localPosition = Vector3.up * territoryHeight;
        marker.transform.localRotation = Quaternion.Euler(90, 0, 0);
        marker.transform.localScale = Vector3.one * territoryScale;

        MeshFilter meshFilter = marker.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = marker.AddComponent<MeshRenderer>();

        Mesh mesh = new Mesh();
        Vector3[] vertices = new Vector3[4]
        {
            new Vector3(-0.5f, 0, -0.5f),
            new Vector3(0.5f, 0, -0.5f),
            new Vector3(-0.5f, 0, 0.5f),
            new Vector3(0.5f, 0, 0.5f)
        };
        int[] triangles = new int[6] { 0, 2, 1, 1, 2, 3 };
        Vector2[] uv = new Vector2[4]
        {
            new Vector2(0, 0),
            new Vector2(1, 0),
            new Vector2(0, 1),
            new Vector2(1, 1)
        };

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uv;
        mesh.RecalculateNormals();

        meshFilter.mesh = mesh;

        // Create a new material instance to prevent shared materials
        Material material = new Material(buildingMaterial);
        material.color = color;
        material.SetFloat("_Glossiness", 0f);
        material.SetFloat("_Metallic", 0f);
        meshRenderer.material = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        Debug.Log($"Territory visual created at position {marker.transform.position} with color {material.color}");
        return marker;
    }

    public List<HexCell> GetPlayerTerritories()
    {
        List<HexCell> playerTerritories = new List<HexCell>();

        // Get all cells with territory markers
        foreach (var kvp in territoryMarkers)
        {
            HexCell cell = kvp.Key;
            // Only include cells that are explicitly owned by the player (ID 1)
            if (cell.cityOwnerID == 1)
            {
                playerTerritories.Add(cell);
            }
        }

        // Add any player cities that might not have territory markers yet
        var allCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None);
        foreach (var cell in allCells)
        {
            if (cell.hasCity && cell.cityOwnerID == 1 && !playerTerritories.Contains(cell))
            {
                playerTerritories.Add(cell);
                // Force update territory for any player cities without territory
                UpdateTerritory(cell);
            }
        }

        return playerTerritories;
    }

    public void RemoveTerritory(HexCell cell)
    {
        if (territoryMarkers.ContainsKey(cell))
        {
            if (territoryMarkers[cell] != null)
            {
                Destroy(territoryMarkers[cell]);
            }
            territoryMarkers.Remove(cell);
        }

        List<HexCell> territory = GetTerritoryCells(cell);
        foreach (HexCell neighborCell in territory)
        {
            if (territoryMarkers.ContainsKey(neighborCell))
            {
                if (territoryMarkers[neighborCell] != null)
                {
                    Destroy(territoryMarkers[neighborCell]);
                }
                territoryMarkers.Remove(neighborCell);
            }

            if (!neighborCell.hasCity)
            {
                neighborCell.cityOwnerID = 0;
                neighborCell.isPlayerCity = false;
            }
        }
    }

    private List<HexCell> GetTerritoryCells(HexCell centerCell)
    {
        List<HexCell> territory = new List<HexCell>();
        if (centerCell == null) return territory;

        // Add the center cell itself
        territory.Add(centerCell);

        // Get first ring
        for (int i = 0; i < 6; i++)
        {
            HexCell current = centerCell.neighbors[i];
            if (current != null && !territory.Contains(current))
            {
                territory.Add(current);
            }
        }

        // Get second ring
        foreach (var firstRingCell in territory.ToList())
        {
            for (int i = 0; i < 6; i++)
            {
                HexCell secondRing = firstRingCell.neighbors[i];
                if (secondRing != null && !territory.Contains(secondRing))
                {
                    territory.Add(secondRing);
                }
            }
        }

        return territory;
    }

    private int HexDistance(HexCell a, HexCell b)
    {
        if (a == null || b == null) return int.MaxValue;
        
        int dx = Mathf.Abs(a.gridPosition.x - b.gridPosition.x);
        int dy = Mathf.Abs(a.gridPosition.y - b.gridPosition.y);
        int dz = Mathf.Abs(a.gridPosition.z - b.gridPosition.z);
        
        return (dx + dy + dz) / 2;
    }

    public List<HexCell> GetTerritoriesByOwner(int ownerId)
    {
        List<HexCell> territories = new List<HexCell>();

        var cityCells = FindObjectsByType<HexCell>(FindObjectsSortMode.None)
            .Where(cell => cell.hasCity && cell.cityOwnerID == ownerId)
            .ToList();

        foreach (var cityCell in cityCells)
        {
            var cityTerritory = GetTerritoryCells(cityCell);
            foreach (var cell in cityTerritory)
            {
                if (!territories.Contains(cell))
                {
                    territories.Add(cell);
                }
            }
        }

        return territories;
    }
    
    // Publikus metódus a civilizáció színének lekéréséhez
    public Color GetCivilizationColor(int ownerId)
    {
        if (cityColors == null) return Color.green;
        
        if (ownerId == 1) // Player
        {
            return cityColors.playerColor;
        }
        else if (ownerId > 1) // AI
        {
            int colorIndex = (ownerId - 2) % cityColors.aiColors.Length;
            return cityColors.aiColors[colorIndex];
        }
        
        return Color.green; // Fallback
    }
}

// Optional building animation
public class BuildingRotator : MonoBehaviour
{
    public float rotationSpeed = 30f;

    void Update()
    {
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime);
    }
}
