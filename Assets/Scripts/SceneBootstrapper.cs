using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneBootstrapper
{
    public static AsyncOperation LoadPersistentScene(string sceneName)
    {
        return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
    }
}
