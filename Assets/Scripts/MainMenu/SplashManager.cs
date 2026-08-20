using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SplashManager : MonoBehaviour
{
    [SerializeField] private Slider loadingBar;
    [SerializeField] private string nextSceneName = "Menu";
    [SerializeField] private float minimumLoadingTime = 2.5f;

    private void Start()
    {
        if (loadingBar != null)
        {
            loadingBar.value = 0f;
        }

        StartCoroutine(LoadNextSceneAsync());
    }

    private IEnumerator LoadNextSceneAsync()
    {
        // Start loading the scene asynchronously.
        AsyncOperation operation = SceneManager.LoadSceneAsync(nextSceneName);
        
        // Prevent the scene from activating immediately when loading finishes.
        operation.allowSceneActivation = false;

        float elapsedTime = 0f;

        while (!operation.isDone)
        {
            elapsedTime += Time.unscaledDeltaTime;

            // operation.progress stops at 0.9f when allowSceneActivation is false.
            float targetProgress = Mathf.Clamp01(operation.progress / 0.9f);
            
            // Artificial delay to ensure the splash screen is visible 
            // for at least minimumLoadingTime.
            float timeProgress = Mathf.Clamp01(elapsedTime / minimumLoadingTime);
            
            float displayProgress = Mathf.Min(targetProgress, timeProgress);

            if (loadingBar != null)
            {
                loadingBar.value = displayProgress;
            }

            // If loading is physically done AND the minimum time has passed.
            if (operation.progress >= 0.9f && elapsedTime >= minimumLoadingTime)
            {
                if (loadingBar != null)
                {
                    loadingBar.value = 1f;
                }
                
                // Allow the scene to activate.
                operation.allowSceneActivation = true;
            }

            yield return null;
        }
    }
}
