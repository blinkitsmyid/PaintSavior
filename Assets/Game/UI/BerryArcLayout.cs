using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class BerryArcLayout : MonoBehaviour
{
    [SerializeField] RectTransform slotsContainer;
    [SerializeField] RectTransform pointer;

    [Header("Дуга")]
    [SerializeField] float radius = 600f;
    [SerializeField] float maxAngleStep = 25f;
    [SerializeField] float maxArcAngle = 126f;
    [SerializeField] float topY = 0f;

    [Header("Выделение")]
    [SerializeField] float selectedScale = 1.25f;
    [SerializeField] float pointerOffset = 145f;

    readonly List<RectTransform> slots = new List<RectTransform>();
    RectTransform selectedSlot;

    public void Select(RectTransform slot)
    {
        selectedSlot = slot;
    }

    void LateUpdate()
    {
        if (slotsContainer == null) return;

        slots.Clear();
        foreach (Transform child in slotsContainer)
        {
            if (child.gameObject.activeSelf && child is RectTransform rect)
                slots.Add(rect);
        }

        // чем больше слотов, тем плотнее они стоят
        float step = slots.Count > 1
            ? Mathf.Min(maxAngleStep, maxArcAngle / (slots.Count - 1))
            : 0f;
        float middle = (slots.Count - 1) * 0.5f;

        for (int i = 0; i < slots.Count; i++)
        {
            RectTransform slot = slots[i];

            float angle = (i - middle) * step * Mathf.Deg2Rad;
            Vector2 pos = new Vector2(
                Mathf.Sin(angle) * radius,
                topY - radius * (1f - Mathf.Cos(angle)));

            slot.anchorMin = slot.anchorMax = new Vector2(0.5f, 0.5f);
            slot.anchoredPosition = pos;

            bool selected = slot == selectedSlot;
            float target = selected ? selectedScale : 1f;
            float scale = Application.isPlaying
                ? Mathf.Lerp(slot.localScale.x, target, 15f * Time.unscaledDeltaTime)
                : target;
            slot.localScale = Vector3.one * scale;

            if (selected && pointer != null)
                pointer.anchoredPosition = pos + Vector2.down * pointerOffset;
        }
    }
}