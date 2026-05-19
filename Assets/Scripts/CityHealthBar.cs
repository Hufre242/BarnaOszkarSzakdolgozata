using UnityEngine;
using UnityEngine.UI;

public class CityHealthBar : MonoBehaviour
{
    [Header("Health Bar Components")]
    [SerializeField] private GameObject healthBarCanvas;
    [SerializeField] private Image healthBarFill;
    [SerializeField] private Image healthBarBackground;
    
    [Header("Settings")]
    [SerializeField] private float heightOffset = -1.4f; // Height below the city (same as units, negatív = alatt, lábánál)
    [SerializeField] private float width = 1.5f; // Canvas width in world units
    [SerializeField] private float height = 0.15f; // Canvas height in world units
    
    private HexCell hexCell;
    private Camera mainCamera;
    
    private void Awake()
    {
        hexCell = GetComponent<HexCell>();
        if (hexCell == null)
        {
            hexCell = GetComponentInParent<HexCell>();
        }
        
        if (hexCell == null)
        {
            Debug.LogError("CityHealthBar: HexCell component not found!");
            return;
        }
        
        mainCamera = Camera.main;
        if (mainCamera == null)
        {
            mainCamera = FindFirstObjectByType<Camera>();
        }
        
        if (mainCamera == null)
        {
            Debug.LogError("CityHealthBar: Main camera not found!");
            return;
        }
        
        CreateHealthBar();
    }
    
    private void Start()
    {
        // Ensure camera is set after Awake
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null)
            {
                mainCamera = FindFirstObjectByType<Camera>();
            }
            
            // Update canvas camera if health bar already created
            if (healthBarCanvas != null)
            {
                Canvas canvas = healthBarCanvas.GetComponent<Canvas>();
                if (canvas != null && mainCamera != null)
                {
                    canvas.worldCamera = mainCamera;
                }
            }
        }
    }
    
    private void CreateHealthBar()
    {
        if (hexCell == null || mainCamera == null)
        {
            Debug.LogError("CityHealthBar: Cannot create health bar - hexCell or camera is null!");
            return;
        }
        
        // Create Canvas for health bar
        GameObject canvasObj = new GameObject("CityHealthBarCanvas");
        // Ne parent-eljük a cell-hoz, hogy a world space pozíciót közvetlenül be tudjuk állítani
        canvasObj.transform.SetParent(null);
        // World space pozíció: a cell pozíciója + offset feljebb
        canvasObj.transform.position = transform.position + Vector3.up * heightOffset;
        // Fix rotáció: vízszintesen, nem forog a kamerával
        canvasObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // 90 fok X tengely körül, hogy vízszintesen legyen (world space)
        canvasObj.transform.localScale = Vector3.one;
        
        // Set layer to UI for proper rendering
        canvasObj.layer = LayerMask.NameToLayer("UI");
        
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 6; // Render below fog of war (fog is 10), but above units (units are 5)
        canvas.worldCamera = mainCamera; // Set camera for proper rendering
        
        // Set canvas size in world space
        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(width, height);
        canvasRect.localScale = Vector3.one;
        
        // Add GraphicRaycaster for proper rendering
        canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        
        // Add CanvasScaler for proper scaling
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        
        // Create background
        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(canvasObj.transform, false);
        bgObj.layer = LayerMask.NameToLayer("UI");
        
        Image bgImage = bgObj.AddComponent<Image>();
        bgImage.color = new Color(0f, 0f, 0f, 0.9f); // Semi-transparent black
        
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.sizeDelta = Vector2.zero;
        bgRect.anchoredPosition = Vector2.zero;
        bgRect.localScale = Vector3.one;
        
        // Create fill
        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(bgObj.transform, false);
        fillObj.layer = LayerMask.NameToLayer("UI");
        
        Image fillImage = fillObj.AddComponent<Image>();
        // Szín a civilizáció színe alapján lesz beállítva az Update-ben
        fillImage.color = GetCivilizationColor();
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = 0; // Left to right
        
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.sizeDelta = Vector2.zero;
        fillRect.anchoredPosition = Vector2.zero;
        fillRect.localScale = Vector3.one;
        
        // Ensure the fill image has a default sprite (white texture)
        if (fillImage.sprite == null)
        {
            // Create a simple white texture for the fill
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            fillImage.sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        }
        
        // Same for background
        if (bgImage.sprite == null)
        {
            Texture2D bgTexture = new Texture2D(1, 1);
            bgTexture.SetPixel(0, 0, Color.white);
            bgTexture.Apply();
            bgImage.sprite = Sprite.Create(bgTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        }
        
        healthBarCanvas = canvasObj;
        healthBarBackground = bgImage;
        healthBarFill = fillImage;
        
        Debug.Log($"CityHealthBar: Created health bar for city at {transform.position}. Canvas size: {width}x{height}, Height offset: {heightOffset}");
    }
    
    private void Update()
    {
        if (hexCell == null || healthBarCanvas == null || healthBarFill == null) return;
        
        // Only show health bar if city exists and has health
        if (!hexCell.hasCity)
        {
            if (healthBarCanvas.activeSelf)
            {
                healthBarCanvas.SetActive(false);
            }
            return;
        }
        
        // Update health bar fill
        float healthPercentage = hexCell.GetCityHealthPercentage();
        healthBarFill.fillAmount = healthPercentage;
        
        // Ensure health bar is visible
        if (!healthBarCanvas.activeSelf)
        {
            healthBarCanvas.SetActive(true);
        }
        
        // Szín mindig a civilizáció színe
        healthBarFill.color = GetCivilizationColor();
        
        // Health bar is always visible (if city exists)
        healthBarCanvas.SetActive(true);
        
        // Fix pozíció - mindig a város alatt, lábánál (world space pozíció, ugyanúgy mint az unitoknál)
        healthBarCanvas.transform.position = transform.position + Vector3.up * heightOffset;
        
        // Fix rotáció - nem forog a kamerával, mindig vízszintesen marad (world space)
        healthBarCanvas.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
    }
    
    private Color GetCivilizationColor()
    {
        if (hexCell == null || !hexCell.hasCity) return Color.green;
        
        if (TerritoryManager.Instance != null)
        {
            return TerritoryManager.Instance.GetCivilizationColor(hexCell.cityOwnerID);
        }
        
        // Fallback szín ha nincs TerritoryManager
        return Color.green;
    }
    
    private void OnDestroy()
    {
        if (healthBarCanvas != null)
        {
            Destroy(healthBarCanvas);
        }
    }
}

