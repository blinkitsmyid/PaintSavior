using UnityEngine;

namespace Game.UI
{
    internal static class ScreenMarker
    {
        // Both the offset and the marker footprint are in canvas units.
        public static bool Place(RectTransform marker, Vector2 screenPoint, Vector2 offset, Camera eventCamera)
        {
            if (!(marker.parent is RectTransform parent) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    parent, screenPoint, eventCamera, out Vector2 point))
                return false;

            point += offset;
            Rect bounds = parent.rect;
            Vector2 size = Vector2.Scale(marker.rect.size, marker.localScale);
            Vector2 min = bounds.min + Vector2.Scale(size, marker.pivot);
            Vector2 max = bounds.max - Vector2.Scale(size, Vector2.one - marker.pivot);
            marker.localPosition = new Vector3(
                Mathf.Clamp(point.x, min.x, max.x),
                Mathf.Clamp(point.y, min.y, max.y), 0f);
            return true;
        }
    }
}
