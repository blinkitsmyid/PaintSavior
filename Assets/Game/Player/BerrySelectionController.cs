using UnityEngine;
using UnityEngine.InputSystem;

using Game.Items;
namespace Game.Player
{
    /// <summary>
    /// Циклически выбирает доступные ягоды колесом при экипированной рогатке.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BerrySelectionController : MonoBehaviour
    {
        private const int BerryTypeCount = (int)BerryType.Count;

        [Header("References")]
        [SerializeField] private BerryInventory inventory;
        [SerializeField] private PlayerEquipment equipment;

        /// <summary>
        /// Находит инвентарь и экипировку, необходимые для выбора ягоды.
        /// </summary>
        private void Awake()
        {
            if (inventory == null)
            {
                inventory =
                    GetComponent<BerryInventory>();
            }

            if (equipment == null)
            {
                equipment =
                    GetComponent<PlayerEquipment>();
            }

        }

        /// <summary>
        /// Обновляет выбранную ягоду колесом только при экипированной рогатке.
        /// </summary>
        private void Update()
        {
            if (!PlayerController.CanUseMouse ||
                equipment == null ||
                !equipment.IsSlingshotEquipped ||
                Mouse.current == null)
            {
                return;
            }

            float scrollDelta = Mouse.current.scroll.ReadValue().y;
            if (scrollDelta > 0f)
            {
                TryCycleBerry(1);
            }
            else if (scrollDelta < 0f)
            {
                TryCycleBerry(-1);
            }
        }

        /// <summary>
        /// Ищет следующий доступный тип ягоды с циклическим переходом через границы списка.
        /// </summary>
        private void TryCycleBerry(int direction)
        {
            if (inventory == null ||
                equipment == null ||
                !equipment.IsSlingshotEquipped ||
                direction == 0)
            {
                return;
            }

            int currentIndex = (int)inventory.SelectedBerryType;
            int normalizedDirection = direction > 0 ? 1 : -1;

            for (int step = 1; step <= BerryTypeCount; step++)
            {
                int candidateIndex =
                    (currentIndex + normalizedDirection * step + BerryTypeCount) %
                    BerryTypeCount;
                BerryType candidate = (BerryType)candidateIndex;

                if (!inventory.HasBerry(candidate))
                {
                    continue;
                }

                inventory.TrySelectBerry(candidate);
                return;
            }
        }
    }
}
