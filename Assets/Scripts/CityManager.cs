using UnityEngine;

public class CityManager : MonoBehaviour
{
    [Header("City Prefabs")]
    [SerializeField] private GameObject playerCityPrefab;
    [SerializeField] private GameObject aiCityPrefab;
    [SerializeField] private Color playerCityColor;
    [SerializeField] private Color[] aiCityColors = new Color[4];

    private TerritoryManager territoryManager;

    private void Start()
    {
        // Try to get TerritoryManager but don't require it
        territoryManager = FindAnyObjectByType<TerritoryManager>();
    }

    public void PlaceCity(HexCell cell, bool isPlayer, int ownerID = 0)
    {
        if (cell == null)
        {
            Debug.LogError("Attempting to place a city on a null cell!");
            return;
        }

        // Remove existing city if any
        if (cell.cityObject != null)
        {
            Destroy(cell.cityObject);
        }

        // Create new city
        GameObject cityPrefab = isPlayer ? playerCityPrefab : aiCityPrefab;
        if (cityPrefab == null)
        {
            Debug.LogError($"{(isPlayer ? "Player" : "AI")} city prefab is not assigned in CityManager!");
            return;
        }

        cell.cityObject = Instantiate(cityPrefab, cell.transform);
        cell.cityObject.transform.localPosition = Vector3.zero;
        cell.hasCity = true;
        cell.isPlayerCity = isPlayer;
        cell.cityOwnerID = ownerID == 0 ? 1 : ownerID; // If ownerID is 0, set to 1 for player

        // Set the city color based on owner
        MeshRenderer renderer = cell.cityObject.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            Material material = renderer.material;
            if (material == null)
            {
                material = new Material(Shader.Find("Standard"));
                renderer.material = material;
            }
            
            if (isPlayer)
            {
                material.color = playerCityColor;
            }
            else
            {
                // Subtract 2 because AI IDs start at 2; guard against empty array
                if (aiCityColors != null && aiCityColors.Length > 0)
                {
                    int colorIndex = Mathf.Abs((ownerID - 2) % aiCityColors.Length);
                    material.color = aiCityColors[colorIndex];
                }
                else
                {
                    Debug.LogWarning("AI city colors not configured; defaulting to white");
                    material.color = Color.white;
                }
            }
        }

        // Name the city object for clarity
        cell.cityObject.name = isPlayer ? "PlayerCity" : $"AICity_{ownerID - 1}";
        
        // Remove any colliders from city object to prevent click blocking
        Collider[] cityColliders = cell.cityObject.GetComponentsInChildren<Collider>();
        foreach (var col in cityColliders)
        {
            if (col != null)
            {
                col.enabled = false; // Disable but don't destroy (in case it's needed for other purposes)
            }
        }

        // Add health bar component to the cell (not the city object, so it stays with the cell)
        if (cell.GetComponent<CityHealthBar>() == null)
        {
            cell.gameObject.AddComponent<CityHealthBar>();
        }

        // Update territory visualization if available
        if (territoryManager != null)
        {
            territoryManager.UpdateTerritory(cell);
        }

        // Notify GameManager
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnCityChanged();
        }
    }

    public void RemoveCity(HexCell cell)
    {
        if (cell == null) return;

        if (cell.cityObject != null)
        {
            Destroy(cell.cityObject);
        }

        cell.hasCity = false;
        cell.isPlayerCity = false;
        cell.cityOwnerID = 0; // Set to unowned

        // Remove territory visualization if available
        if (territoryManager != null)
        {
            try
            {
                territoryManager.RemoveTerritory(cell);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Failed to remove territory: {e.Message}");
            }
        }

        // Notify GameManager
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnCityChanged();
        }
    }
} 