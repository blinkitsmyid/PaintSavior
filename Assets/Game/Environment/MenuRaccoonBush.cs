using UnityEngine;

namespace Game.Environment
{
    public sealed class MenuRaccoonBush : MonoBehaviour
    {
        [Header("Scene partner")]
        [SerializeField] private Animator raccoon;
        [SerializeField] private Transform shoulder;
        [SerializeField] private Transform paw;
        [SerializeField] private Camera menuCamera;

        [Header("Harvest")]
        [SerializeField] private GameObject[] berries;
        [SerializeField] private ParticleSystem leaves;
        [SerializeField] private AudioSource rustle;
        [SerializeField, Min(0f)] private float pickTime = 3f;
        [SerializeField, Min(0f)] private float regrowDelay = 2f;

        private Quaternion restRotation;
        private int nextBerry;
        private int lastPickLoop = -1;
        private float regrowAt;
        private bool reaching;

        private void LateUpdate()
        {
            if (nextBerry == berries.Length && Time.unscaledTime >= regrowAt)
            {
                foreach (var berry in berries)
                    berry.SetActive(true);
                nextBerry = 0;
            }

            if (!raccoon || !raccoon.isActiveAndEnabled || !raccoon.isInitialized)
            {
                RestoreArm();
                return;
            }

            var state = raccoon.GetCurrentAnimatorStateInfo(0);
            if (!state.IsName("MenuIdle") || state.length <= 0f)
            {
                RestoreArm();
                return;
            }

            int loop = Mathf.FloorToInt(state.normalizedTime);
            float seconds = (state.normalizedTime - loop) * state.length;
            Reach(seconds - pickTime);
            if (seconds < pickTime || loop == lastPickLoop)
                return;

            lastPickLoop = loop;
            if (nextBerry >= berries.Length)
                return;

            var picked = berries[nextBerry++];
            // Keep the burst in front of the foliage, including for the back row.
            Vector3 position = picked.transform.position;
            if (menuCamera)
                position = Vector3.MoveTowards(position, menuCamera.transform.position, transform.lossyScale.y * 0.25f);
            leaves.transform.position = position;
            picked.SetActive(false);
            leaves.Play();
            // The scene's only listener stays with the player, far from the menu.
            bool inMenu = menuCamera && menuCamera.isActiveAndEnabled;
            rustle.spatialBlend = inMenu ? 0f : 1f;
            rustle.ignoreListenerPause = inMenu;
            rustle.Play();
            if (nextBerry == berries.Length)
                regrowAt = Time.unscaledTime + regrowDelay;
        }

        // The FBX leaves the arm next to the bush still. Reach into the
        // same patch of foliage even after the nearest berry is hidden.
        private void Reach(float offset)
        {
            if (!shoulder || !paw || berries.Length == 0 || offset < -0.65f || offset > 0.8f)
            {
                RestoreArm();
                return;
            }

            if (!reaching)
                restRotation = shoulder.localRotation;
            reaching = true;
            shoulder.localRotation = restRotation;
            Vector3 arm = paw.position - shoulder.position;
            Vector3 target = berries[0].transform.position + Vector3.up * (arm.magnitude * 0.4f);
            var rotation = Quaternion.FromToRotation(arm, target - shoulder.position);
            float phase = 1f - Mathf.Abs(offset) / (offset < 0f ? 0.65f : 0.8f);
            shoulder.rotation = Quaternion.Slerp(Quaternion.identity, rotation,
                Mathf.SmoothStep(0f, 1f, phase)) * shoulder.rotation;
        }

        private void RestoreArm()
        {
            if (reaching && shoulder)
                shoulder.localRotation = restRotation;
            reaching = false;
        }

        private void OnDisable() => RestoreArm();
    }
}
