using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.UI
{
    /// <summary>
    /// Обрабатывает действия, общие для главного меню.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private string gameplaySceneName;

        /// <summary>
        /// Загружает игровую сцену, имя которой задано в Inspector.
        /// </summary>
        public void PlayGame()
        {
            if (string.IsNullOrWhiteSpace(gameplaySceneName))
            {
                Debug.LogWarning("Укажи имя игровой сцены в поле Gameplay Scene Name на MainMenuController.");
                return;
            }

            SceneManager.LoadScene(gameplaySceneName);
        }

        /// <summary>
        /// Завершает игру в собранной версии или останавливает Play Mode в редакторе.
        /// </summary>
        public void ExitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
