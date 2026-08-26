using UnityEngine;

namespace DingoPixelObjects
{
    public static class PixelObjectExtensions
    {
        public static Vector2 GetSpritePivotPixels(this Sprite sprite, PixelPivotPreset pivotPreset, Vector2 custom)
        {
            if (sprite == null)
                return Vector2.zero;

            var sizePx = sprite.rect.size;
            var w = sizePx.x;
            var h = sizePx.y;

            return pivotPreset switch
            {
                PixelPivotPreset.SpritePivot => sprite.pivot,
                PixelPivotPreset.Center => new Vector2(w * 0.5f, h * 0.5f),
                PixelPivotPreset.BottomLeft => new Vector2(0f, 0f),
                PixelPivotPreset.Bottom => new Vector2(w * 0.5f, 0f),
                PixelPivotPreset.BottomRight => new Vector2(w, 0f),
                PixelPivotPreset.Left => new Vector2(0f, h * 0.5f),
                PixelPivotPreset.Right => new Vector2(w, h * 0.5f),
                PixelPivotPreset.TopLeft => new Vector2(0f, h),
                PixelPivotPreset.Top => new Vector2(w * 0.5f, h),
                PixelPivotPreset.TopRight => new Vector2(w, h),
                PixelPivotPreset.Custom => custom,
                _ => sprite.pivot
            };
        }

        public static Vector2Int GetFramePivotPx(this Vector2Int sizePx, PixelPivotPreset pivotPreset, Vector2Int custom)
        {
            var w = (float)sizePx.x;
            var h = (float)sizePx.y;

            return pivotPreset switch
            {
                PixelPivotPreset.SpritePivot => new Vector2Int(Mathf.RoundToInt(w * 0.5f), Mathf.RoundToInt(h * 0.5f)),
                PixelPivotPreset.Center => new Vector2Int(Mathf.RoundToInt(w * 0.5f), Mathf.RoundToInt(h * 0.5f)),
                PixelPivotPreset.BottomLeft => new Vector2Int(0, 0),
                PixelPivotPreset.Bottom => new Vector2Int(Mathf.RoundToInt(w * 0.5f), 0),
                PixelPivotPreset.BottomRight => new Vector2Int(Mathf.RoundToInt(w), 0),
                PixelPivotPreset.Left => new Vector2Int(0, Mathf.RoundToInt(h * 0.5f)),
                PixelPivotPreset.Right => new Vector2Int(Mathf.RoundToInt(w), Mathf.RoundToInt(h * 0.5f)),
                PixelPivotPreset.TopLeft => new Vector2Int(0, Mathf.RoundToInt(h)),
                PixelPivotPreset.Top => new Vector2Int(Mathf.RoundToInt(w * 0.5f), Mathf.RoundToInt(h)),
                PixelPivotPreset.TopRight => new Vector2Int(Mathf.RoundToInt(w), Mathf.RoundToInt(h)),
                PixelPivotPreset.Custom => custom,
                _ => new Vector2Int(Mathf.RoundToInt(w * 0.5f), Mathf.RoundToInt(h * 0.5f))
            };
        }

        public static Vector2 GetAnchorNormalized(this PixelAnchorPreset anchorPreset, Vector2 custom)
        {
            return anchorPreset switch
            {
                PixelAnchorPreset.BottomLeft => new Vector2(0f, 0f),
                PixelAnchorPreset.Bottom => new Vector2(0.5f, 0f),
                PixelAnchorPreset.BottomRight => new Vector2(1f, 0f),
                PixelAnchorPreset.Left => new Vector2(0f, 0.5f),
                PixelAnchorPreset.Center => new Vector2(0.5f, 0.5f),
                PixelAnchorPreset.Right => new Vector2(1f, 0.5f),
                PixelAnchorPreset.TopLeft => new Vector2(0f, 1f),
                PixelAnchorPreset.Top => new Vector2(0.5f, 1f),
                PixelAnchorPreset.TopRight => new Vector2(1f, 1f),
                PixelAnchorPreset.Custom => new Vector2(Mathf.Clamp01(custom.x), Mathf.Clamp01(custom.y)),
                _ => new Vector2(0.5f, 0.5f)
            };
        }

        public static bool TryGetSpriteWorldCorners(this Transform transform, SpriteRenderer spriteRenderer, out Vector3 bl, out Vector3 br, out Vector3 tr, out Vector3 tl)
        {
            bl = br = tr = tl = default;

            var sprite = spriteRenderer != null ? spriteRenderer.sprite : null;
            if (transform == null || sprite == null)
                return false;

            var rect = sprite.rect;
            var pivotPx = sprite.pivot;
            var ppu = Mathf.Max(0.0001f, sprite.pixelsPerUnit);

            var blLocal = new Vector3(-pivotPx.x / ppu, -pivotPx.y / ppu, 0f);
            var brLocal = new Vector3((rect.width - pivotPx.x) / ppu, -pivotPx.y / ppu, 0f);
            var tlLocal = new Vector3(-pivotPx.x / ppu, (rect.height - pivotPx.y) / ppu, 0f);
            var trLocal = new Vector3((rect.width - pivotPx.x) / ppu, (rect.height - pivotPx.y) / ppu, 0f);

            bl = transform.TransformPoint(blLocal);
            br = transform.TransformPoint(brLocal);
            tl = transform.TransformPoint(tlLocal);
            tr = transform.TransformPoint(trLocal);
            return true;
        }
    }
}
