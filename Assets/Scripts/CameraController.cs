using UnityEngine;

public class CameraController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 40f;
    public float zoomSpeed = 40f;
    public float minZoom = 20f;
    public float maxZoom = 200f;
    public float rotationSpeed = 100f;
    public float dragSpeed = 0.005f; // Görgő gomb (középső egérgomb) húzás sebessége (nagyon csökkentett érzékenység)
    
    [Header("Boundaries")]
    public float minX = -150f;
    public float maxX = 150f;
    public float minZ = -150f;
    public float maxZ = 150f;
    public bool autoCalculateBoundaries = true; // Automatikus határok számítása a grid mérete alapján

    private float currentRotation = 0f;
    private Vector3 lastMousePosition;
    private Camera cam;
    private HexGrid hexGrid;
    private bool isDragging = false;
    private bool inputSystemError = false; // Flag az Input rendszer hibájának jelzésére
    private float inputErrorCooldown = 0f; // Cooldown idő az Input rendszer újrapróbálásához

    void Start()
    {
        cam = GetComponent<Camera>();
        
        // Állítsuk be a kamera háttérszínét (ne legyen sárga)
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.3f, 0.4f); // Sötétkék háttér
        }
        
        hexGrid = FindFirstObjectByType<HexGrid>();
        
        // Automatikus határok számítása
        if (autoCalculateBoundaries && hexGrid != null)
        {
            CalculateBoundariesFromGrid();
        }
        
        // A kamera a scene-ben beállított pozícióban marad (nem a player city középpontjába)
        // Ha szeretnéd, hogy a térkép közepére pozicionálódjon, használd az alábbi kódot:
        // StartCoroutine(InitializeCameraPosition());
        
        // Inicializáljuk a lastMousePosition-t
        lastMousePosition = Input.mousePosition;
    }

    void Update()
    {
        // Ha az Input rendszer hibás, csak a keyboard input-ot kezeljük (az nem okoz problémát)
        if (!inputSystemError)
        {
            HandleMouseInput();
        }
        HandleKeyboardInput();
        ClampPosition();
    }

    private void CalculateBoundariesFromGrid()
    {
        if (hexGrid == null) return;
        
        // Számítsuk ki a határokat a grid mérete alapján
        // A hex grid mérete: width x height
        // Becsüljük a térkép méretét
        float hexSize = 0.8f; // Alapértelmezett hex méret
        float horizontalSpacing = hexSize * 0.866025404f * 2f; // innerRadius * 2
        float verticalSpacing = hexSize * 1.5f;
        
        float mapWidth = hexGrid.Width * horizontalSpacing;
        float mapHeight = hexGrid.Height * verticalSpacing;
        
        // Határok a térkép széleinél + egy kis margó
        float margin = 20f;
        minX = -margin;
        maxX = mapWidth + margin;
        minZ = -margin;
        maxZ = mapHeight + margin;
        
        Debug.Log($"Camera boundaries calculated: X({minX}, {maxX}), Z({minZ}, {maxZ})");
    }

    private void HandleMouseInput()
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
                isDragging = false;
                return; // Ne próbáljuk meg használni az Input rendszert
            }
        }
        
        try
        {
            // Ellenőrizzük, hogy az Input rendszer rendben van-e
            if (!Input.mousePresent) 
            {
                isDragging = false;
                inputSystemError = true;
                inputErrorCooldown = 1f; // Várjunk 1 másodpercet
                return;
            }
            
            // További ellenőrzés: biztosítjuk, hogy az Input rendszer elérhető
            try
            {
                // Teszteljük az Input rendszert egy egyszerű hívással
                var testPos = Input.mousePosition;
                if (float.IsNaN(testPos.x) || float.IsNaN(testPos.y) || float.IsNaN(testPos.z))
                {
                    isDragging = false;
                    return;
                }
            }
            catch
            {
                isDragging = false;
                inputSystemError = true;
                inputErrorCooldown = 1f; // Várjunk 1 másodpercet
                return;
            }
            
            // Mouse wheel zoom
            float scroll = 0f;
            try
            {
                scroll = Input.GetAxis("Mouse ScrollWheel");
            }
            catch
            {
                // Ha a scroll wheel olvasás hibát ad, folytatjuk
                scroll = 0f;
            }
            if (scroll != 0)
            {
                Vector3 pos = transform.position;
                float oldY = pos.y;
                pos.y = Mathf.Clamp(pos.y - scroll * zoomSpeed, minZoom, maxZoom);
                
                // Ha a zoom változott, korrigáljuk a pozíciót, hogy ne ugorjon ki
                if (Mathf.Abs(oldY - pos.y) > 0.01f)
                {
                    // A zoom középpontja a képernyő középe legyen
                    Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
                    RaycastHit hit;
                    if (Physics.Raycast(ray, out hit))
                    {
                        // Számítsuk ki az új pozíciót a zoom alapján
                        float zoomRatio = pos.y / oldY;
                        Vector3 targetPoint = hit.point;
                        Vector3 direction = (transform.position - targetPoint).normalized;
                        float distance = Vector3.Distance(transform.position, targetPoint);
                        pos = targetPoint + direction * distance * zoomRatio;
                        pos.y = Mathf.Clamp(pos.y, minZoom, maxZoom);
                    }
                }
                
                transform.position = pos;
            }

            // Görgő gomb (középső egérgomb) húzás - nyomva tartva és húzva mozgatja a kamerát
            try
            {
                // Görgő gomb lenyomása (középső egérgomb = button 2)
                // Csak akkor próbáljuk meg, ha az Input rendszer elérhető
                bool buttonDown = false;
                try
                {
                    buttonDown = Input.GetMouseButtonDown(2);
                }
                catch
                {
                    buttonDown = false;
                    isDragging = false;
                }
                
                if (buttonDown)
                {
                    try
                    {
                        isDragging = true;
                        lastMousePosition = Input.mousePosition;
                    }
                    catch
                    {
                        isDragging = false;
                    }
                }
            }
            catch (System.Exception)
            {
                // Csendes hiba kezelés
                isDragging = false;
            }
            
            // Görgő gomb nyomva tartva - húzás közben mozgatjuk a kamerát
            if (isDragging)
            {
                try
                {
                    bool buttonHeld = false;
                    Vector3 currentMousePos = Vector3.zero;
                    
                    try
                    {
                        buttonHeld = Input.GetMouseButton(2);
                        currentMousePos = Input.mousePosition;
                    }
                    catch
                    {
                        buttonHeld = false;
                        isDragging = false;
                    }
                    
                    if (buttonHeld)
                    {
                        Vector3 delta = currentMousePos - lastMousePosition;
                        
                        // Mozgatjuk a kamerát az egér mozgása szerint
                        if (delta.magnitude > 0.5f) // Nagyobb küszöbérték a kevésbé érzékeny mozgatáshoz
                        {
                            // A kamera rotációját figyelembe véve mozgatjuk
                            Vector3 right = transform.right;
                            Vector3 forward = transform.forward;
                            forward.y = 0; // Ne mozogjon felfelé/lefelé
                            forward.Normalize();
                            
                            // Mozgás a kamera síkjában - fordított irányban (húzás iránya)
                            // A delta-t tovább csökkentjük a simább mozgatáshoz
                            Vector3 move = (-right * delta.x + forward * delta.y) * dragSpeed;
                            transform.Translate(move, Space.World);
                        }
                        
                        // Frissítjük az utolsó pozíciót a következő frame-hez
                        try
                        {
                            lastMousePosition = currentMousePos;
                        }
                        catch
                        {
                            isDragging = false;
                        }
                    }
                    else
                    {
                        // Ha már nem nyomva tartjuk, állítsuk le a húzást
                        isDragging = false;
                    }
                }
                catch (System.Exception)
                {
                    // Csendes hiba kezelés
                    isDragging = false;
                }
            }
            
            // Görgő gomb felengedése
            try
            {
                bool buttonUp = false;
                try
                {
                    buttonUp = Input.GetMouseButtonUp(2);
                }
                catch
                {
                    buttonUp = false;
                }
                
                if (buttonUp)
                {
                    isDragging = false;
                }
            }
            catch (System.Exception)
            {
                // Csendes hiba kezelés
                isDragging = false;
            }
            
            // Frissítjük az utolsó pozíciót (csak ha nem húzunk)
            if (!isDragging)
            {
                try
                {
                    lastMousePosition = Input.mousePosition;
                }
                catch (System.Exception)
                {
                    // Csendes hiba kezelés - ne csináljunk semmit
                }
            }
        }
        catch (System.Exception e)
        {
            // Input hiba esetén letiltjuk az Input kezelést egy rövid ideig
            inputSystemError = true;
            inputErrorCooldown = 2f; // Várjunk 2 másodpercet
            isDragging = false;
            
            // Csak akkor logoljuk, ha nem egy ismert hiba
            if (!e.Message.Contains("ReleaseButton") && !e.Message.Contains("buttonId"))
            {
                Debug.LogWarning($"Camera input handling error: {e.Message}");
            }
        }
    }

    private void HandleKeyboardInput()
    {
        Vector3 pos = transform.position;

        // WASD movement - a kamera rotációját figyelembe véve
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");
        
        if (horizontal != 0 || vertical != 0)
        {
            // Mozgás a kamera irányába
            Vector3 right = transform.right;
            Vector3 forward = transform.forward;
            forward.y = 0; // Ne mozogjon felfelé/lefelé
            forward.Normalize();
            
            Vector3 movement = (right * horizontal + forward * vertical) * moveSpeed * Time.deltaTime;
            pos += movement;
        }

        // Q/E rotation
        if (Input.GetKey(KeyCode.Q))
        {
            currentRotation -= rotationSpeed * Time.deltaTime;
        }
        if (Input.GetKey(KeyCode.E))
        {
            currentRotation += rotationSpeed * Time.deltaTime;
        }

        transform.position = pos;
        transform.rotation = Quaternion.Euler(60f, currentRotation, 0f);
    }

    private void ClampPosition()
    {
        Vector3 pos = transform.position;
        
        // X és Z határok
        pos.x = Mathf.Clamp(pos.x, minX, maxX);
        pos.z = Mathf.Clamp(pos.z, minZ, maxZ);
        
        // Y (zoom) határok
        pos.y = Mathf.Clamp(pos.y, minZoom, maxZoom);
        
        transform.position = pos;
    }
} 