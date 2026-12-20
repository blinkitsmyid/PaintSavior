using UnityEngine;

namespace Game.UI
{
    // Keep the menu out of UI navigation and raycasts while the player camera is in use.
    [RequireComponent(typeof(Camera))]
    public sealed class MenuCameraCanvas : MonoBehaviour
    {
        [SerializeField] private Canvas menu;
        private Camera menuCamera;

        private void Awake() => menuCamera = GetComponent<Camera>();

        private void OnEnable() => Update();

        private void Update()
        {
            if (menu && menu.gameObject.activeSelf != menuCamera.enabled)
                menu.gameObject.SetActive(menuCamera.enabled);
        }

        private void OnDisable()
        {
            if (menu)
                menu.gameObject.SetActive(false);
        }
    }
}
