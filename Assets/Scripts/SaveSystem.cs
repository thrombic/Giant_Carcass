using System;
using System.IO;
using UnityEngine;

// Everything that gets written to disk. Add fields here (health, coins, etc.).
[Serializable]
public class SaveData
{
    public string sceneName;
    public Vector3 playerPosition;
    public Quaternion playerRotation;
}

// Reads and writes the save file. Not attached to any GameObject.
public static class SaveSystem
{
    private static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

    public static bool Save(SaveData data)
    {
        try
        {
            // Write to a temp file first so a failed write doesn't damage the old save.
            string tempPath = FilePath + ".tmp";
            File.WriteAllText(tempPath, JsonUtility.ToJson(data, true));
            File.Copy(tempPath, FilePath, true);
            File.Delete(tempPath);
            Debug.Log("Game saved to " + FilePath);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("Save failed: " + e.Message);
            return false;
        }
    }

    // Returns null if there is no save or it can't be read.
    public static SaveData Load()
    {
        if (!File.Exists(FilePath)) return null;

        try
        {
            return JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
        }
        catch (Exception e)
        {
            Debug.LogError("Load failed: " + e.Message);
            return null;
        }
    }

    public static void Delete()
    {
        if (File.Exists(FilePath)) File.Delete(FilePath);
    }
}
