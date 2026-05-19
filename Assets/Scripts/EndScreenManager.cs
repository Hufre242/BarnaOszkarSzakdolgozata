using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;

public class EndScreenManager : MonoBehaviour
{
    public static EndScreenManager Instance { get; private set; }

    [Header("UI Components")]
    [SerializeField] private GameObject endScreenPanel;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button quitButton;

    [Header("Scene Settings")]
    [SerializeField] private string mainMenuSceneName = "StartScene";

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
        if (endScreenPanel != null)
            endScreenPanel.SetActive(false);

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveAllListeners();
            mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(OnQuitClicked);
        }
    }

    public void ShowWin()
    {
        ShowEndScreen("GYŐZELEM!", "Gratulálunk! Minden várost elfoglaltál és uralod a birodalmat!", new Color(0.2f, 0.8f, 0.2f));
    }

    public void ShowLoss()
    {
        ShowEndScreen("VERESÉG", "Sajnos az utolsó városod is elesett. A birodalmad elbukott.", new Color(0.8f, 0.2f, 0.2f));
    }

    private void ShowEndScreen(string title, string message, Color titleColor)
    {
        if (endScreenPanel != null)
        {
            endScreenPanel.SetActive(true);
            
            if (titleText != null)
            {
                titleText.text = title;
                titleText.color = titleColor;
            }

            if (messageText != null)
            {
                messageText.text = message;
            }
            
            // Stop game logic if needed (Time.timeScale = 0)
            // But be careful if animations are needed
            Time.timeScale = 0f;
        }
        else
        {
            Debug.LogError("EndScreenManager: EndScreenPanel is not assigned!");
        }
    }

    private void OnMainMenuClicked()
    {
        Time.timeScale = 1f; // Reset time scale
        SceneManager.LoadScene(mainMenuSceneName);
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
}
