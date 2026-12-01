using UnityEngine;

[ExecuteAlways]
public class BerryArcLayout : MonoBehaviour
{
    [SerializeField] RectTransform[] slots;   // слева направо
    [SerializeField] RectTransform pointer;

    [Header("Дуга")]
    [SerializeField] float radius = 600f;
    [SerializeField] float angleStep = 25f;
    [SerializeField] float topY = 0f;

    [Header("Выделение")]
    [SerializeField] float selectedScale = 1.25f;
    [SerializeField] float pointerOffset = 145f;

    RectTransform selectedSlot;

    public void Select(RectTransform slot)
    {
        selectedSlot = slot;
    }

    void LateUpdate()
    {
        if (slots == null) return;

        float middle = (slots.Length - 1) * 0.5f;

        for (int i = 0; i < slots.Length; i++)
        {
            RectTransform slot = slots[i];
            if (slot == null) continue;

            float angle = (i - middle) * angleStep * Mathf.Deg2Rad;
            Vector2 pos = new Vector2(
                Mathf.Sin(angle) * radius,
                topY - radius * (1f - Mathf.Cos(angle)));

            slot.anchoredPosition = pos;

            bool selected = slot == selectedSlot;
            float target = selected ? selectedScale : 1f;
            float scale = Application.isPlaying
                ? Mathf.Lerp(slot.localScale.x, target, 15f * Time.unscaledDeltaTime)
                : target;
            slot.localScale = Vector3.one * scale;

            if (selected)
            {
                if (Application.isPlaying) slot.SetAsLastSibling();
                if (pointer != null)
                    pointer.anchoredPosition = pos + Vector2.down * pointerOffset;
            }
        }
    }
}