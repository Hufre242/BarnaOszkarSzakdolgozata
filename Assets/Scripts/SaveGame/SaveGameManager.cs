using System.IO;
using UnityEngine;
using System.Collections.Generic;

public class SaveGameManager : MonoBehaviour
{
    public static SaveGameManager Instance { get; private set; }
    private string saveFolder;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            // DontDestroyOnLoad(gameObject);
            saveFolder = Path.Combine(Application.persistentDataPath, "Saves");
            if (!Directory.Exists(saveFolder))
                Directory.CreateDirectory(saveFolder);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void SaveGame(string saveName, SaveGameData data)
    {
        string path = GetSaveFilePath(saveName);
        string json = JsonUtility.ToJson(data, true);
        File.WriteAllText(path, json);
        Debug.Log($"Game saved to {path}");
    }

    public SaveGameData LoadGame(string saveName)
    {
        string path = GetSaveFilePath(saveName);
        if (!File.Exists(path))
        {
            Debug.LogError($"Save file not found: {path}");
            return null;
        }
        string json = File.ReadAllText(path);
        SaveGameData data = JsonUtility.FromJson<SaveGameData>(json);
        Debug.Log($"Game loaded from {path}");
        return data;
    }

    public List<string> GetAllSaveFiles()
    {
        List<string> saves = new List<string>();
        if (Directory.Exists(saveFolder))
        {
            foreach (var file in Directory.GetFiles(saveFolder, "*.json"))
            {
                saves.Add(Path.GetFileNameWithoutExtension(file));
            }
        }
        return saves;
    }

    private string GetSaveFilePath(string saveName)
    {
        return Path.Combine(saveFolder, saveName + ".json");
    }
} 