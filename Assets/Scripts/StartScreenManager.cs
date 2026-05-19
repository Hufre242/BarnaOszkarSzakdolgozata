using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Start Screen Manager - kezeli a főmenüt és a játék indítását
/// </summary>
public class StartScreenManager : MonoBehaviour
{
    [Header("UI Components")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject loadGamePanel;
    
    [Header("Main Menu Buttons")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button loadGameButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;
    
    [Header("Settings UI")]
    [SerializeField] private Button settingsBackButton;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private TMP_Dropdown difficultyDropdown;
    
    [Header("Load Game UI")]
    [SerializeField] private Button loadGameBackButton;
    [SerializeField] private Transform saveGameListParent;
    [SerializeField] private GameObject saveGameButtonPrefab;
    [SerializeField] private TMP_Text noSavesText;
    
    [Header("Scene Settings")]
    [SerializeField] private string gameSceneName = "SampleScene";
    
    private SaveGameManager saveGameManager;
    
    private void Awake()
    {
        // Ensure SaveGameManager exists
        if (SaveGameManager.Instance == null)
        {
            GameObject saveGameManagerObj = new GameObject("SaveGameManager");
            saveGameManagerObj.AddComponent<SaveGameManager>();
        }
        saveGameManager = SaveGameManager.Instance;
    }
    
    private void Start()
    {
        InitializeUI();
        ShowMainMenu();
        
        // Load settings
        LoadSettings();
    }
    
    private void InitializeUI()
    {
        // Main menu buttons
        if (newGameButton != null)
        {
            newGameButton.onClick.RemoveAllListeners();
            newGameButton.onClick.AddListener(OnNewGameClicked);
        }
        
        if (loadGameButton != null)
        {
            loadGameButton.onClick.RemoveAllListeners();
            loadGameButton.onClick.AddListener(OnLoadGameClicked);
        }
        
        if (settingsButton != null)
        {
            settingsButton.onClick.RemoveAllListeners();
            settingsButton.onClick.AddListener(OnSettingsClicked);
        }
        
        if (quitButton != null)
        {
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(OnQuitClicked);
        }
        
        // Settings buttons
        if (settingsBackButton != null)
        {
            settingsBackButton.onClick.RemoveAllListeners();
            settingsBackButton.onClick.AddListener(OnSettingsBackClicked);
        }
        
        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.onValueChanged.RemoveAllListeners();
            musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
        }
        
        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.onValueChanged.RemoveAllListeners();
            sfxVolumeSlider.onValueChanged.AddListener(OnSFXVolumeChanged);
        }
        
        // Load game buttons
        if (loadGameBackButton != null)
        {
            loadGameBackButton.onClick.RemoveAllListeners();
            loadGameBackButton.onClick.AddListener(OnLoadGameBackClicked);
        }
    }
    
    private void ShowMainMenu()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (loadGamePanel != null) loadGamePanel.SetActive(false);
    }
    
    private void ShowSettings()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
        if (loadGamePanel != null) loadGamePanel.SetActive(false);
    }
    
    private void ShowLoadGame()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (loadGamePanel != null) loadGamePanel.SetActive(true);
        
        RefreshSaveGameList();
    }
    
    private void RefreshSaveGameList()
    {
        if (saveGameListParent == null || saveGameManager == null) return;
        
        // Clear existing buttons
        foreach (Transform child in saveGameListParent)
        {
            Destroy(child.gameObject);
        }
        
        // Get all save games
        var saveGames = saveGameManager.GetAllSaveFiles();
        
        if (saveGames == null || saveGames.Count == 0)
        {
            if (noSavesText != null)
            {
                noSavesText.gameObject.SetActive(true);
                noSavesText.text = "Nincs elmentett játék";
            }
            return;
        }
        
        if (noSavesText != null)
        {
            noSavesText.gameObject.SetActive(false);
        }
        
        // Create buttons for each save game
        foreach (var saveName in saveGames)
        {
            if (saveGameButtonPrefab == null)
            {
                // Fallback: create button programmatically
                CreateSaveGameButton(saveName);
            }
            else
            {
                GameObject buttonObj = Instantiate(saveGameButtonPrefab, saveGameListParent);
                Button button = buttonObj.GetComponent<Button>();
                if (button == null)
                {
                    button = buttonObj.GetComponentInChildren<Button>();
                }
                
                // Set button text
                TMP_Text buttonText = buttonObj.GetComponentInChildren<TMP_Text>();
                if (buttonText != null)
                {
                    buttonText.text = saveName;
                }
                
                // Set button action
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                    string saveNameCopy = saveName; // Capture for closure
                    button.onClick.AddListener(() => OnLoadGameSelected(saveNameCopy));
                }
            }
        }
    }
    
    private void CreateSaveGameButton(string saveName)
    {
        GameObject buttonObj = new GameObject($"SaveGameButton_{saveName}");
        buttonObj.transform.SetParent(saveGameListParent);
        
        RectTransform rectTransform = buttonObj.AddComponent<RectTransform>();
        rectTransform.sizeDelta = new Vector2(300, 50);
        
        Image image = buttonObj.AddComponent<Image>();
        image.color = new Color(0.2f, 0.2f, 0.2f, 1f);
        
        Button button = buttonObj.AddComponent<Button>();
        button.targetGraphic = image;
        
        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(buttonObj.transform);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;
        textRect.anchoredPosition = Vector2.zero;
        
        TMP_Text text = textObj.AddComponent<TextMeshProUGUI>();
        text.text = saveName;
        text.fontSize = 18;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        
        string saveNameCopy = saveName;
        button.onClick.AddListener(() => OnLoadGameSelected(saveNameCopy));
    }
    
    // Button event handlers
    private void OnNewGameClicked()
    {
        Debug.Log("New Game clicked - Loading game scene");
        LoadGameScene();
    }
    
    private void OnLoadGameClicked()
    {
        Debug.Log("Load Game clicked");
        ShowLoadGame();
    }
    
    private void OnSettingsClicked()
    {
        Debug.Log("Settings clicked");
        ShowSettings();
    }
    
    private void OnQuitClicked()
    {
        Debug.Log("Quit clicked");
        #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
        #else
            Application.Quit();
        #endif
    }
    
    private void OnSettingsBackClicked()
    {
        SaveSettings();
        ShowMainMenu();
    }
    
    private void OnLoadGameBackClicked()
    {
        ShowMainMenu();
    }
    
    private void OnLoadGameSelected(string saveName)
    {
        Debug.Log($"Loading game: {saveName}");
        // Store the save name to load after scene loads
        PlayerPrefs.SetString("LoadGameOnStart", saveName);
        LoadGameScene();
    }
    
    private void OnMusicVolumeChanged(float value)
    {
        PlayerPrefs.SetFloat("MusicVolume", value);
        PlayerPrefs.Save();
        // TODO: Apply to audio source if exists
    }
    
    private void OnSFXVolumeChanged(float value)
    {
        PlayerPrefs.SetFloat("SFXVolume", value);
        PlayerPrefs.Save();
        // TODO: Apply to audio source if exists
    }
    
    private void LoadGameScene()
    {
        // Load the game scene
        SceneManager.LoadScene(gameSceneName);
    }
    
    private void LoadSettings()
    {
        // Load volume settings
        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.value = PlayerPrefs.GetFloat("MusicVolume", 0.7f);
        }
        
        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.value = PlayerPrefs.GetFloat("SFXVolume", 0.7f);
        }
        
        // Load difficulty
        if (difficultyDropdown != null)
        {
            difficultyDropdown.value = PlayerPrefs.GetInt("Difficulty", 0);
        }
    }
    
    private void SaveSettings()
    {
        if (musicVolumeSlider != null)
        {
            PlayerPrefs.SetFloat("MusicVolume", musicVolumeSlider.value);
        }
        
        if (sfxVolumeSlider != null)
        {
            PlayerPrefs.SetFloat("SFXVolume", sfxVolumeSlider.value);
        }
        
        if (difficultyDropdown != null)
        {
            PlayerPrefs.SetInt("Difficulty", difficultyDropdown.value);
        }
        
        PlayerPrefs.Save();
    }
}

