using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;


namespace Assets.Scripts.General
{
    /// <summary>
    /// Перша сцена (index 0) — завантажує головне меню (index 1).
    /// Використовуй для показу splash screen або прелоадингу.
    /// </summary>
    public class Bootstrapper : MonoBehaviour
    {
        [SerializeField] private int _sceneIndex = 1;

        private const float LOAD_THRESHOLD = 0.9f;


        private void Start()
        {
            StartCoroutine(LoadSceneCoroutine());
        }


        private IEnumerator LoadSceneCoroutine()
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(_sceneIndex);
            loadOp.allowSceneActivation = false;

            while (loadOp.progress < LOAD_THRESHOLD)
                yield return null;

            loadOp.allowSceneActivation = true;
        }
    }
}
