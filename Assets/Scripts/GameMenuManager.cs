using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class GameMenuManager : MonoBehaviour
{
    public static GameMenuManager Instance { get; private set; }

    [Header("UI Components")]
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private Button openMenuButton;
    [SerializeField] private Button saveButton;
    [SerializeField] private TMP_InputField saveNameInput;

    [Header("Settings")]
    [SerializeField] private string startSceneName = "StartScene";

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (menuPanel != null)
            menuPanel.SetActive(false);

        if (resumeButton != null)
        {
            resumeButton.onClick.RemoveAllListeners();
            resumeButton.onClick.AddListener(ResumeGame);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(QuitToMainMenu);
        }

        if (openMenuButton != null)
        {
            openMenuButton.onClick.RemoveAllListeners();
            openMenuButton.onClick.AddListener(ToggleMenu);
        }

        if (saveButton != null)
        {
            saveButton.onClick.RemoveAllListeners();
            saveButton.onClick.AddListener(SaveGame);
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            ToggleMenu();
        }
    }

    public void ToggleMenu()
    {
        if (menuPanel != null)
        {
            bool isActive = !menuPanel.activeSelf;
            menuPanel.SetActive(isActive);
            
            // Pause/Unpause time
            Time.timeScale = isActive ? 0f : 1f;
        }
    }

    public void ResumeGame()
    {
        if (menuPanel != null)
            menuPanel.SetActive(false);
        
        Time.timeScale = 1f;
    }

    public void SaveGame()
    {
        string saveName = "Save_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        if (saveNameInput != null && !string.IsNullOrEmpty(saveNameInput.text))
        {
            saveName = saveNameInput.text;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SaveGame(saveName);
            Debug.Log($"Game Saved: {saveName}");
            // Optional: Show feedback
        }
    }

    public void QuitToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(startSceneName);
    }
}
