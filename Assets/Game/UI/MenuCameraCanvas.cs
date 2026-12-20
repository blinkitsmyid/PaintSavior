using UnityEngine;

namespace Game.UI
{
    // Run before the player's input and the tutorial's OnEnable.
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(Camera), typeof(AudioListener))]
    public sealed class MenuCameraCanvas : MonoBehaviour
    {
        [SerializeField] private Canvas menu;
        [SerializeField] private GameObject player;
        [SerializeField] private GameObject tutorialRoot;
        [SerializeField] private GameObject menuHero;
        [SerializeField] private GameObject menuBush;
        private float gameplayTimeScale;

        private void Awake()
        {
            gameplayTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            tutorialRoot.SetActive(false);
            player.SetActive(false);
            GetComponent<Camera>().enabled = true;
            GetComponent<AudioListener>().enabled = true;
            menu.gameObject.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void StartGame()
        {
            if (!isActiveAndEnabled)
                return;

            menuBush.SetActive(false);
            menuHero.SetActive(false);
            gameObject.SetActive(false);
            Time.timeScale = gameplayTimeScale;
            player.SetActive(true);
            tutorialRoot.SetActive(true);
        }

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
