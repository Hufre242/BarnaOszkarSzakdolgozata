using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class SceneSetupTools : EditorWindow
{
    [MenuItem("StrategyGame/Setup Scenes")]
    public static void SetupScenes()
    {
        SetupStartScene();
        SetupGameScene();
        
        EditorUtility.DisplayDialog("Setup Complete", "StartScene and Game Scene (SampleScene) have been set up.\n\nDon't forget to add both scenes to Build Settings!", "OK");
    }

    private static void SetupStartScene()
    {
        string scenePath = "Assets/Scenes/StartScene.unity";
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        
        GameObject camera = new GameObject("Main Camera");
        camera.AddComponent<Camera>();
        camera.AddComponent<AudioListener>();
        camera.tag = "MainCamera";

        GameObject canvasObj = new GameObject("Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        
        canvasObj.AddComponent<GraphicRaycaster>();

        // Ensure EventSystem exists
        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystem.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        GameObject managerObj = new GameObject("StartScreenManager");
        StartScreenManager manager = managerObj.AddComponent<StartScreenManager>();

        // Create UI
        GameObject panel = CreatePanel(canvasObj.transform, "MainMenuPanel", Color.black);
        
        GameObject title = CreateText(panel.transform, "Title", "Strategy Game", 60, new Vector2(0, 200));
        
        GameObject newGameBtn = CreateButton(panel.transform, "NewGameButton", "New Game", new Vector2(0, 50));
        GameObject loadGameBtn = CreateButton(panel.transform, "LoadGameButton", "Load Game", new Vector2(0, -50));
        GameObject quitBtn = CreateButton(panel.transform, "QuitButton", "Quit", new Vector2(0, -150));

        // Create Load Game Panel
        GameObject loadPanel = CreatePanel(canvasObj.transform, "LoadGamePanel", new Color(0.1f, 0.1f, 0.1f, 1f));
        loadPanel.SetActive(false);
        
        GameObject loadTitle = CreateText(loadPanel.transform, "Title", "Load Game", 50, new Vector2(0, 400));
        
        GameObject loadBackBtn = CreateButton(loadPanel.transform, "BackButton", "Back", new Vector2(0, -450));
        
        // Create Scroll View for saves
        GameObject scrollView = new GameObject("SaveListScrollView");
        scrollView.transform.SetParent(loadPanel.transform, false);
        RectTransform scrollRectTrans = scrollView.AddComponent<RectTransform>();
        scrollRectTrans.sizeDelta = new Vector2(800, 600);
        scrollRectTrans.anchoredPosition = Vector2.zero;
        
        ScrollRect scrollRect = scrollView.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        
        GameObject viewport = new GameObject("Viewport");
        viewport.transform.SetParent(scrollView.transform, false);
        RectTransform viewRect = viewport.AddComponent<RectTransform>();
        viewRect.anchorMin = Vector2.zero;
        viewRect.anchorMax = Vector2.one;
        viewRect.sizeDelta = Vector2.zero;
        viewRect.anchoredPosition = Vector2.zero;
        viewport.AddComponent<Mask>().showMaskGraphic = false;
        viewport.AddComponent<Image>().color = new Color(1, 1, 1, 0.1f);
        
        GameObject content = new GameObject("Content");
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRect = content.AddComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0, 1);
        contentRect.anchorMax = new Vector2(1, 1);
        contentRect.pivot = new Vector2(0.5f, 1);
        contentRect.sizeDelta = new Vector2(0, 300);
        contentRect.anchoredPosition = Vector2.zero;
        
        VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
        vlg.childControlHeight = false;
        vlg.childControlWidth = true;
        vlg.spacing = 10;
        vlg.padding = new RectOffset(10, 10, 10, 10);
        vlg.childForceExpandHeight = false;
        
        ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        
        scrollRect.content = contentRect;
        scrollRect.viewport = viewRect;

        // No Saves Text
        GameObject noSavesTextObj = CreateText(loadPanel.transform, "NoSavesText", "No saved games found.", 30, Vector2.zero);
        TextMeshProUGUI noSavesTmp = noSavesTextObj.GetComponent<TextMeshProUGUI>();
        noSavesTextObj.SetActive(false);

        // Assign references
        SerializedObject so = new SerializedObject(manager);
        so.FindProperty("mainMenuPanel").objectReferenceValue = panel;
        so.FindProperty("loadGamePanel").objectReferenceValue = loadPanel;
        so.FindProperty("newGameButton").objectReferenceValue = newGameBtn.GetComponent<Button>();
        so.FindProperty("loadGameButton").objectReferenceValue = loadGameBtn.GetComponent<Button>();
        so.FindProperty("quitButton").objectReferenceValue = quitBtn.GetComponent<Button>();
        
        so.FindProperty("loadGameBackButton").objectReferenceValue = loadBackBtn.GetComponent<Button>();
        so.FindProperty("saveGameListParent").objectReferenceValue = content.transform;
        so.FindProperty("noSavesText").objectReferenceValue = noSavesTmp;
        
        so.ApplyModifiedProperties();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    private static void SetupGameScene()
    {
        string scenePath = "Assets/Scenes/SampleScene.unity";
        Scene scene = EditorSceneManager.OpenScene(scenePath);

        // Setup EndScreenManager
        GameObject managerObj = GameObject.Find("EndScreenManager");
        if (managerObj == null)
        {
            managerObj = new GameObject("EndScreenManager");
            managerObj.AddComponent<EndScreenManager>();
        }
        EndScreenManager manager = managerObj.GetComponent<EndScreenManager>();

        GameObject canvasObj = GameObject.Find("Canvas");
        if (canvasObj == null)
        {
            canvasObj = new GameObject("Canvas");
            canvasObj.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            
            canvasObj.AddComponent<GraphicRaycaster>();
        }
        else
        {
            // Ensure existing canvas has correct scaler settings
            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
        }

        // Ensure EventSystem exists
        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystem.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        GameObject endPanel = CreatePanel(canvasObj.transform, "EndScreenPanel", new Color(0, 0, 0, 0.8f));
        endPanel.SetActive(false);

        GameObject title = CreateText(endPanel.transform, "TitleText", "GAME OVER", 80, new Vector2(0, 100));
        GameObject message = CreateText(endPanel.transform, "MessageText", "Message goes here", 40, new Vector2(0, -50));
        
        GameObject menuBtn = CreateButton(endPanel.transform, "MainMenuButton", "Main Menu", new Vector2(0, -200));

        // Setup GameMenuManager
        GameObject menuManagerObj = GameObject.Find("GameMenuManager");
        if (menuManagerObj == null)
        {
            menuManagerObj = new GameObject("GameMenuManager");
            menuManagerObj.AddComponent<GameMenuManager>();
        }
        GameMenuManager menuManager = menuManagerObj.GetComponent<GameMenuManager>();

        // Create Menu UI
        GameObject menuPanel = CreatePanel(canvasObj.transform, "PauseMenuPanel", new Color(0, 0, 0, 0.9f));
        menuPanel.SetActive(false);

        GameObject menuTitle = CreateText(menuPanel.transform, "MenuTitle", "PAUSED", 60, new Vector2(0, 150));
        
        GameObject resumeBtn = CreateButton(menuPanel.transform, "ResumeButton", "Resume", new Vector2(0, 50));
        
        // Save Game UI
        GameObject saveInputObj = new GameObject("SaveNameInput");
        saveInputObj.transform.SetParent(menuPanel.transform, false);
        RectTransform saveInputRect = saveInputObj.AddComponent<RectTransform>();
        saveInputRect.sizeDelta = new Vector2(300, 50);
        saveInputRect.anchoredPosition = new Vector2(0, -20);
        
        Image saveInputImg = saveInputObj.AddComponent<Image>();
        saveInputImg.color = Color.white;
        
        TMP_InputField saveInput = saveInputObj.AddComponent<TMP_InputField>();
        GameObject saveInputTextObj = CreateText(saveInputObj.transform, "Text", "Save Name...", 24, Vector2.zero);
        saveInputTextObj.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 50);
        TextMeshProUGUI saveInputText = saveInputTextObj.GetComponent<TextMeshProUGUI>();
        saveInputText.color = Color.black;
        saveInputText.alignment = TextAlignmentOptions.Left;
        saveInput.textComponent = saveInputText;
        
        GameObject saveBtn = CreateButton(menuPanel.transform, "SaveButton", "Save Game", new Vector2(0, -80));
        
        GameObject quitBtn = CreateButton(menuPanel.transform, "QuitButton", "Quit to Main Menu", new Vector2(0, -150));

        // Create Open Menu Button (Top Right)
        GameObject openMenuBtnObj = new GameObject("OpenMenuButton");
        openMenuBtnObj.transform.SetParent(canvasObj.transform, false);
        RectTransform openMenuRect = openMenuBtnObj.AddComponent<RectTransform>();
        openMenuRect.sizeDelta = new Vector2(100, 40);
        openMenuRect.anchorMin = Vector2.one; // Top Right
        openMenuRect.anchorMax = Vector2.one;
        openMenuRect.pivot = Vector2.one;
        openMenuRect.anchoredPosition = new Vector2(-20, -20);

        Image openMenuImg = openMenuBtnObj.AddComponent<Image>();
        openMenuImg.color = Color.white;
        Button openMenuBtn = openMenuBtnObj.AddComponent<Button>();
        openMenuBtn.targetGraphic = openMenuImg;

        GameObject openMenuTextObj = CreateText(openMenuBtnObj.transform, "Text", "MENU", 20, Vector2.zero);
        // Fix text size for small button
        openMenuTextObj.GetComponent<RectTransform>().sizeDelta = new Vector2(100, 40);
        openMenuTextObj.GetComponent<TMPro.TextMeshProUGUI>().color = Color.black;

        // Assign references
        SerializedObject so = new SerializedObject(manager);
        so.FindProperty("endScreenPanel").objectReferenceValue = endPanel;
        so.FindProperty("titleText").objectReferenceValue = title.GetComponent<TextMeshProUGUI>();
        so.FindProperty("messageText").objectReferenceValue = message.GetComponent<TextMeshProUGUI>();
        so.FindProperty("mainMenuButton").objectReferenceValue = menuBtn.GetComponent<Button>();
        so.ApplyModifiedProperties();

        // Assign GameMenuManager references
        SerializedObject menuSo = new SerializedObject(menuManager);
        menuSo.FindProperty("menuPanel").objectReferenceValue = menuPanel;
        menuSo.FindProperty("resumeButton").objectReferenceValue = resumeBtn.GetComponent<Button>();
        menuSo.FindProperty("quitButton").objectReferenceValue = quitBtn.GetComponent<Button>();
        menuSo.FindProperty("openMenuButton").objectReferenceValue = openMenuBtn;
        menuSo.FindProperty("saveButton").objectReferenceValue = saveBtn.GetComponent<Button>();
        menuSo.FindProperty("saveNameInput").objectReferenceValue = saveInput;
        menuSo.ApplyModifiedProperties();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    private static GameObject CreatePanel(Transform parent, string name, Color color)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(parent, false);
        RectTransform rect = panel.AddComponent<RectTransform>();
        // Stretch to fill
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
        
        Image img = panel.AddComponent<Image>();
        img.color = color;
        
        return panel;
    }

    private static GameObject CreateButton(Transform parent, string name, string text, Vector2 pos)
    {
        GameObject btnObj = new GameObject(name);
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(300, 60);
        // Center anchor
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        
        Image img = btnObj.AddComponent<Image>();
        img.color = Color.white;
        
        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = img;
        
        GameObject textObj = CreateText(btnObj.transform, "Text", text, 32, Vector2.zero);
        TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
        tmp.color = Color.black;
        
        return btnObj;
    }

    private static GameObject CreateText(Transform parent, string name, string content, float fontSize, Vector2 pos)
    {
        GameObject textObj = new GameObject(name);
        textObj.transform.SetParent(parent, false);
        RectTransform rect = textObj.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(600, 100);
        // Center anchor
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        
        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        
        return textObj;
    }
}
