using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneBootstrapper
{
    const string SceneName = "PersistentScene"; // change this

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void LoadExtraScene()
    {
        if (!SceneManager.GetSceneByName(SceneName).isLoaded)
            SceneManager.LoadScene(SceneName, LoadSceneMode.Additive);
    }
}