using System;
using System.Collections.Generic;
using DingoUnityExtensions;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DingoPixelObjects
{
    [Serializable, Preserve]
    public readonly struct PixelObjectLayoutState
    {
        public readonly Vector2 PositionPx;
        public readonly Vector2Int ScaleInPixels;
        public readonly Vector2Int FrameSizePx;
        public readonly bool ResizeSpriteToPixelSize;
        public readonly Vector2Int SpriteSizePx;
        public readonly bool PreserveAspect;

        public PixelObjectLayoutState(
            Vector2 positionPx,
            Vector2Int scaleInPixels,
            Vector2Int frameSizePx,
            bool resizeSpriteToPixelSize,
            Vector2Int spriteSizePx,
            bool preserveAspect)
        {
            PositionPx = positionPx;
            ScaleInPixels = scaleInPixels;
            FrameSizePx = frameSizePx;
            ResizeSpriteToPixelSize = resizeSpriteToPixelSize;
            SpriteSizePx = spriteSizePx;
            PreserveAspect = preserveAspect;
        }
    }

    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Dingo/Pixel Objects/Pixel Object")]
    public class PixelObject : MonoBehaviour, IPixelPerfectCameraDepend
    {
        public const int UPDATE_ORDER = 100_000;

        private const float INTEGER_COORDINATE_EPSILON = 0.0001f;
        private const float SNAP_COORDINATE_PRECISION = 1000f;
        private const float LOCAL_SCALE_Z = 1f;

        [Header("Update")]
        [Tooltip("Keep the object refreshed while editing the scene.")]
        [SerializeField] private bool _previewInEditMode = true;
        [Tooltip("Keep the object refreshed through CoroutineParent while the game is running.")]
        [SerializeField] private bool _refreshInPlayMode = true;
        [Header("Object Source")]
        [Tooltip("Sprite used for pivot, scale, and frame calculations.")]
        [SerializeField] private SpriteRenderer _visualSource;
        [Tooltip("Optional parent Pixel Object used as the anchor frame.")]
        [SerializeField] private Transform _anchorFrameOverride;
        [Tooltip("Optional transform that receives scale changes instead of this transform.")]
        [SerializeField] private Transform _scaleTarget;
        [Tooltip("Allow this component to write transform.position.")]
        [SerializeField] private bool _controlPosition = true;
        [Tooltip("Allow this component to write localScale.")]
        [SerializeField] private bool _controlScale = true;
        [Tooltip("Keep pixel size stable under scaled parents.")]
        [SerializeField] private bool _compensateParentScale = true;

        [Header("Pixel Layout")]
        [Tooltip("Camera that defines reference resolution and assets PPU.")]
        [SerializeField] private PixelPerfectCamera _pixelPerfectCamera;
        [Tooltip("Snap Position (px) and world position to the PixelPerfectCamera reference pixel grid.")]
        [SerializeField] private bool _snapToPixelGrid = true;
        [Tooltip("Offset from the selected anchor in reference pixels.")]
        [SerializeField] private Vector2 _positionPx;
        [Tooltip("Reference point inside the camera frame or parent frame.")]
        [SerializeField] private PixelAnchorPreset _anchorPreset = PixelAnchorPreset.Center;
        [Tooltip("Normalized anchor used when Anchor is Custom.")]
        [SerializeField] private Vector2 _customAnchor = new(0.5f, 0.5f);
        [Tooltip("Use RectTransform-style Min/Max anchors and pixel offsets instead of a single anchor point.")]
        [SerializeField] private bool _useAnchorRect;
        [Tooltip("Normalized bottom-left anchor in the camera or parent frame.")]
        [SerializeField] private Vector2 _anchorMin = Vector2.zero;
        [Tooltip("Normalized top-right anchor in the camera or parent frame.")]
        [SerializeField] private Vector2 _anchorMax = Vector2.one;
        [Tooltip("Pixel offset from Anchor Min.")]
        [SerializeField] private Vector2Int _anchorRectOffsetMinPx;
        [Tooltip("Pixel offset from Anchor Max.")]
        [SerializeField] private Vector2Int _anchorRectOffsetMaxPx;
        [Tooltip("Object point that should land on Position Px.")]
        [SerializeField] private PixelPivotPreset _pivotPreset = PixelPivotPreset.SpritePivot;
        [Tooltip("Custom pivot in sprite or frame pixels.")]
        [SerializeField] private Vector2Int _customPivotPx;
        [Tooltip("Integer pixel multiplier for sprite scaling.")]
        [SerializeField] private Vector2Int _scaleInPixels = Vector2Int.one;
        [Tooltip("Round the computed world position through PixelPerfectCamera.RoundToPixel.")]
        [SerializeField] private bool _roundWorldPosition = true;

        [Header("Size And Frame")]
        [Tooltip("Layout frame used when there is no sprite and by child anchors.")]
        [SerializeField] private Vector2Int _frameSizePx = new(64, 64);
        [Tooltip("Scale the sprite to the requested pixel size instead of using Scale In Pixels.")]
        [SerializeField] private bool _resizeSpriteToPixelSize;
        [Tooltip("Target sprite size in reference pixels.")]
        [SerializeField] private Vector2Int _spriteSizePx = new(64, 64);
        [Tooltip("Fit inside Sprite Size without changing aspect ratio.")]
        [SerializeField] private bool _preserveAspect;
        [Tooltip("Draw the selected object's pixel frame in Scene view.")]
        [SerializeField] private bool _showFrameGizmo = true;

        private Camera _camera;

        public Transform ManagedScaleTransform => _scaleTarget == null ? transform : _scaleTarget;
        private Transform ScaleTransform => ManagedScaleTransform;

        public Vector2 PositionPx
        {
            get => GetAnchoredPosition();
            set => SetPosition(value);
        }

        public Vector2Int PositionPxRounded => new(Mathf.RoundToInt(_positionPx.x), Mathf.RoundToInt(_positionPx.y));
        public Vector2 AnchoredPositionPx => _positionPx;
        public Vector2Int PixelScale => _scaleInPixels;
        public Vector2Int FrameSizePx
        {
            get => GetEffectiveFrameSizePx();
        }
        public PixelPerfectCamera PixelPerfectCamera
        {
            get
            {
                EnsureCamera();
                return _pixelPerfectCamera;
            }
        }
        public bool SnapToPixelGrid => _snapToPixelGrid;
        public bool PreviewInEditMode => _previewInEditMode;
        public bool RefreshInPlayMode => _refreshInPlayMode;
        public bool ShowFrameGizmo => _showFrameGizmo;
        public bool IsFrameOnly => _visualSource == null || _visualSource.sprite == null;
        public bool UseAnchorRect => _useAnchorRect;

        private void Reset()
        {
            _visualSource = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            UpdateRefreshRegistration();
        }

        private void OnDisable()
        {
            CoroutineParent.RemoveLateUpdater(this);
#if UNITY_EDITOR
            EditorPreviewScheduler.Unregister(this);
#endif
        }

        private void OnDestroy()
        {
            CoroutineParent.RemoveLateUpdater(this);
#if UNITY_EDITOR
            EditorPreviewScheduler.Unregister(this);
#endif
        }

        private void Start()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            EnsureCamera();
            if (_pixelPerfectCamera == null || _camera == null)
            {
                Debug.LogError($"{nameof(PixelObject)} requires an explicitly assigned Camera with {nameof(PixelPerfectCamera)}.", this);
            }
            UpdateRefreshRegistration();
        }

        public void SetupPixelPerfectCamera(Camera camera)
        {
            if (camera == null)
            {
                _camera = null;
                _pixelPerfectCamera = null;
                return;
            }

            if (!camera.TryGetComponent(out PixelPerfectCamera pixelPerfectCamera))
            {
                _camera = null;
                _pixelPerfectCamera = null;
                Debug.LogError($"{camera.name} must have a {nameof(PixelPerfectCamera)} component before it can be assigned to {nameof(PixelObject)}.", this);
                return;
            }

            _camera = camera;
            _pixelPerfectCamera = pixelPerfectCamera;
            RefreshTransform();
        }

        public void SetSpriteRenderer(SpriteRenderer spriteRenderer)
        {
            _visualSource = spriteRenderer;
            RefreshTransform();
        }

        public PixelObjectLayoutState CaptureLayoutState()
        {
            return new PixelObjectLayoutState(
                _positionPx,
                _scaleInPixels,
                _frameSizePx,
                _resizeSpriteToPixelSize,
                _spriteSizePx,
                _preserveAspect);
        }

        public void RestoreLayoutState(PixelObjectLayoutState state)
        {
            _positionPx = state.PositionPx;
            _scaleInPixels = state.ScaleInPixels;
            _frameSizePx = state.FrameSizePx;
            _resizeSpriteToPixelSize = state.ResizeSpriteToPixelSize;
            _spriteSizePx = state.SpriteSizePx;
            _preserveAspect = state.PreserveAspect;
            RefreshTransform();
        }

        public void SetPositionPx(Vector2Int position)
        {
            _positionPx = position;
            SnapPosition();
        }

        public void SetPosition(Vector2 position)
        {
            _positionPx = _snapToPixelGrid ? RoundPixels(position) : position;
            RefreshTransform();
        }

        public void AddAnchoredPixels(Vector2Int deltaPx)
        {
            if (_useAnchorRect)
            {
                AddAnchorRectOffset(deltaPx);
                return;
            }

            _positionPx += deltaPx;
            if (_snapToPixelGrid)
                _positionPx = RoundPixels(_positionPx);

            RefreshTransform();
        }

        public void AddAnchoredPixels(Vector2 deltaPx)
        {
            if (_useAnchorRect)
            {
                AddAnchorRectOffset(deltaPx);
                return;
            }

            _positionPx += deltaPx;
            if (_snapToPixelGrid)
                _positionPx = RoundPixels(_positionPx);

            RefreshTransform();
        }

        public void NormalizePositionAfterSnap()
        {
            _positionPx = NormalizeSnapPixels(_positionPx);
            RefreshTransform();
        }

        public Vector2 GetAnchoredPosition()
        {
            return _positionPx;
        }

        public Vector2Int GetAnchoredPixels()
        {
            return new Vector2Int(Mathf.RoundToInt(_positionPx.x), Mathf.RoundToInt(_positionPx.y));
        }

        public void SetAnchor(PixelAnchorPreset anchor, Vector2 customAnchorNormalized = default)
        {
            _anchorPreset = anchor;
            if (anchor == PixelAnchorPreset.Custom)
                _customAnchor = customAnchorNormalized;

            RefreshTransform();
        }

        public void SetPivot(PixelPivotPreset pivot, Vector2Int customPivotPx = default)
        {
            _pivotPreset = pivot;
            if (pivot == PixelPivotPreset.Custom)
                _customPivotPx = customPivotPx;

            RefreshTransform();
        }

        public void SetDesiredWorldPivotPoint(Vector3 worldPivot)
        {
            EnsureCamera();
            if (_pixelPerfectCamera == null || _camera == null)
                return;

            var currentPivot = ComputeDesiredWorldPivotPoint();
            var deltaPx = WorldDeltaToPixelDelta(worldPivot - currentPivot);
            if (_useAnchorRect)
                AddAnchorRectOffset(deltaPx);
            else
                AddAnchoredPixels(deltaPx);
        }

        public Vector2 WorldDeltaToPixelDelta(Vector3 worldDelta)
        {
            EnsureCamera();
            if (!TryGetPixelAxes(out var rightDirection, out var upDirection))
                return Vector2.zero;

            var ppu = GetAssetsPPU();
            return new Vector2(Vector3.Dot(worldDelta, rightDirection) * ppu, Vector3.Dot(worldDelta, upDirection) * ppu);
        }

        public void SnapPosition()
        {
            EnsureCamera();
            if (_pixelPerfectCamera == null || _camera == null)
                return;

            if (_controlPosition)
                RefreshPosition(forceSnap: true);

            if (_controlScale)
                RefreshScale();
        }

        public void SnapNow()
        {
            SnapPosition();
        }

        public void RefreshTransform()
        {
            EnsureCamera();
            if (_pixelPerfectCamera == null || _camera == null)
                return;

            if (_controlPosition)
                RefreshPosition();

            if (_controlScale)
                RefreshScale();
        }

        public void RefreshNow()
        {
            RefreshTransform();
        }

        public Vector2Int GetPixelScale()
        {
            return _scaleInPixels;
        }

        public void SetPixelScale(Vector2Int value)
        {
            _scaleInPixels = new Vector2Int(Mathf.Max(1, value.x), Mathf.Max(1, value.y));
            RefreshTransform();
        }

        public PixelPerfectCamera GetPixelPerfectCamera()
        {
            EnsureCamera();
            return _pixelPerfectCamera;
        }

        public int GetAssetsPPU()
        {
            EnsureCamera();
            if (_pixelPerfectCamera != null)
                return Mathf.Max(1, _pixelPerfectCamera.assetsPPU);

            var sprite = _visualSource != null ? _visualSource.sprite : null;
            return sprite != null ? Mathf.Max(1, Mathf.RoundToInt(sprite.pixelsPerUnit)) : 1;
        }

        public Vector3 GetDesiredWorldPivotPoint()
        {
            EnsureCamera();
            if (_pixelPerfectCamera == null || _camera == null)
                return transform.position;

            return ComputeDesiredWorldPivotPoint();
        }

        public Vector3 GetCurrentWorldPivotPoint()
        {
            var pivotWorldDelta = GetChosenPivotWorldDeltaFromSpritePivot();
            return transform.position + new Vector3(pivotWorldDelta.x, pivotWorldDelta.y, 0f);
        }

        public void SyncPositionFromCurrentTransform()
        {
            SyncPositionFromCurrentTransform(bypassPixelGridSnap: false);
        }

        public void SyncPositionFromCurrentTransform(bool bypassPixelGridSnap)
        {
            EnsureCamera();
            if (_pixelPerfectCamera == null || _camera == null)
                return;

            var currentPivot = GetCurrentWorldPivotPoint();
            var expectedPivot = ComputeDesiredWorldPivotPoint();
            var deltaPx = WorldDeltaToPixelDelta(currentPivot - expectedPivot);

            if (deltaPx.sqrMagnitude <= 0.000001f)
                return;

            if (_useAnchorRect)
            {
                AddAnchorRectOffset(deltaPx, bypassPixelGridSnap);
                return;
            }

            _positionPx += deltaPx;
            if (ShouldSnapToPixelGrid(bypassPixelGridSnap))
                _positionPx = RoundPixels(_positionPx);

            RefreshTransform(bypassPixelGridSnap);
        }

        public bool SyncSizeFromCurrentTransform()
        {
            if (!TryGetFrameWorldCorners(out var bl, out var br, out _, out var tl))
                return false;

            var ppu = GetAssetsPPU();
            var widthPx = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(bl, br) * ppu));
            var heightPx = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(bl, tl) * ppu));

            _spriteSizePx = new Vector2Int(widthPx, heightPx);
            _resizeSpriteToPixelSize = true;
            _frameSizePx = _spriteSizePx;

            if (_controlScale)
                RefreshScale();

            return true;
        }

        public void SetSnapToPixelGrid(bool value, bool refreshTransform = true)
        {
            if (_snapToPixelGrid == value)
                return;

            _snapToPixelGrid = value;
            if (_snapToPixelGrid)
                _positionPx = RoundPixels(_positionPx);

            if (refreshTransform)
                RefreshTransform();
        }

        public void SetRefreshInPlayMode(bool value)
        {
            if (_refreshInPlayMode == value)
                return;

            _refreshInPlayMode = value;
            UpdateRefreshRegistration();
        }

        private void UpdateRefreshRegistration()
        {
            if (Application.isPlaying)
            {
                if (isActiveAndEnabled && _refreshInPlayMode)
                    CoroutineParent.AddLateUpdater(this, RefreshTransform, UPDATE_ORDER);
                else
                    CoroutineParent.RemoveLateUpdater(this);

                return;
            }

#if UNITY_EDITOR
            if (isActiveAndEnabled && PreviewInEditMode)
                EditorPreviewScheduler.Register(this);
            else
                EditorPreviewScheduler.Unregister(this);
#endif
        }

        public void SetControlPosition(bool value, bool refreshTransform = true)
        {
            if (_controlPosition == value)
                return;

            _controlPosition = value;
            if (refreshTransform)
                RefreshTransform();
        }

        public void SetControlScale(bool value, bool refreshTransform = true)
        {
            if (_controlScale == value)
                return;

            _controlScale = value;
            if (refreshTransform)
                RefreshTransform();
        }

        public void SetSizePx(Vector2Int sizePx)
        {
            _spriteSizePx = new Vector2Int(Mathf.Max(1, sizePx.x), Mathf.Max(1, sizePx.y));
            _resizeSpriteToPixelSize = true;
            _frameSizePx = _spriteSizePx;
            RefreshTransform();
        }

        public bool SetAnchorRectFromWorldRect(Vector3 bottomLeft, Vector3 topRight)
        {
            if (!_useAnchorRect)
                return false;

            var changed = SetAnchorRectOffsetsFromWorldRect(bottomLeft, topRight);
            if (changed)
                RefreshTransform();

            return changed;
        }

        public void SetAnchorRect(Vector2 anchorMin, Vector2 anchorMax, Vector3 bottomLeft, Vector3 topRight, bool preserveWorldRect, bool resetOffsets)
        {
            var fallbackSizePx = GetCurrentFrameSizeFallbackPx();
            var sourceMinPx = Vector2.zero;
            var sourceMaxPx = Vector2.zero;
            var sourceSizePx = Vector2.zero;
            var hasPreservedSourceRect = preserveWorldRect
                && TryGetAnchorSourceRectPixels(bottomLeft, topRight, out sourceMinPx, out sourceMaxPx, out sourceSizePx);

            _useAnchorRect = true;
            _anchorMin = ClampAnchor(anchorMin);
            _anchorMax = ClampAnchor(anchorMax);

            if (resetOffsets)
            {
                if (hasPreservedSourceRect)
                    EnsurePreservedSourceRectHasSize(ref sourceMinPx, ref sourceMaxPx);

                var resetSizePx = hasPreservedSourceRect
                    ? RoundToVector2Int(sourceMaxPx - sourceMinPx)
                    : fallbackSizePx;

                resetSizePx = new Vector2Int(Mathf.Max(1, resetSizePx.x), Mathf.Max(1, resetSizePx.y));
                _frameSizePx = resetSizePx;
                _spriteSizePx = resetSizePx;
                SetAnchorRectOffsetsForPresetPosition(resetSizePx);
                RefreshTransform();
                return;
            }

            if (hasPreservedSourceRect)
            {
                EnsurePreservedSourceRectHasSize(ref sourceMinPx, ref sourceMaxPx);
                SetAnchorRectOffsetsFromSourcePixels(sourceMinPx, sourceMaxPx, sourceSizePx);
                var preservedSize = RoundToVector2Int(sourceMaxPx - sourceMinPx);
                _frameSizePx = new Vector2Int(Mathf.Max(1, preservedSize.x), Mathf.Max(1, preservedSize.y));
                _spriteSizePx = _frameSizePx;
                RefreshTransform();
                return;
            }

            RefreshTransform();
        }

        private Vector2Int GetCurrentFrameSizeFallbackPx()
        {
            if (_useAnchorRect && TryGetAnchorRectWorld(out _, out _, out _, out _, out var sizePx))
                return new Vector2Int(Mathf.Max(1, sizePx.x), Mathf.Max(1, sizePx.y));

            return new Vector2Int(
                Mathf.Max(1, Mathf.Max(_frameSizePx.x, _spriteSizePx.x)),
                Mathf.Max(1, Mathf.Max(_frameSizePx.y, _spriteSizePx.y)));
        }

        private bool SetAnchorRectOffsetsFromWorldRect(Vector3 bottomLeft, Vector3 topRight)
        {
            if (!TryGetAnchorSourceRectPixels(bottomLeft, topRight, out var sourceMinPx, out var sourceMaxPx, out var sourceSizePx))
                return false;

            SetAnchorRectOffsetsFromSourcePixels(sourceMinPx, sourceMaxPx, sourceSizePx);
            return true;
        }

        private bool TryGetAnchorSourceRectPixels(Vector3 bottomLeft, Vector3 topRight, out Vector2 sourceMinPx, out Vector2 sourceMaxPx, out Vector2 sourceSizePx)
        {
            sourceMinPx = default;
            sourceMaxPx = default;
            sourceSizePx = default;

            if (!TryGetAnchorSourceFrame(out var sourceBottomLeft, out var sourceRightVector, out var sourceUpVector, out sourceSizePx))
                return false;

            var ppu = GetAssetsPPU();
            var rightDirection = sourceRightVector.sqrMagnitude > 0.000001f ? sourceRightVector.normalized : Vector3.right;
            var upDirection = sourceUpVector.sqrMagnitude > 0.000001f ? sourceUpVector.normalized : Vector3.up;
            var bottomLeftPx = WorldPointToSourcePixels(bottomLeft, sourceBottomLeft, rightDirection, upDirection, ppu);
            var topRightPx = WorldPointToSourcePixels(topRight, sourceBottomLeft, rightDirection, upDirection, ppu);

            sourceMinPx = Vector2.Min(bottomLeftPx, topRightPx);
            sourceMaxPx = Vector2.Max(bottomLeftPx, topRightPx);
            return true;
        }

        private void SetAnchorRectOffsetsFromSourcePixels(Vector2 sourceMinPx, Vector2 sourceMaxPx, Vector2 sourceSizePx)
        {
            var min = GetAnchorMinNormalized();
            var max = GetAnchorMaxNormalized();

            _anchorRectOffsetMinPx = RoundToVector2Int(sourceMinPx - new Vector2(sourceSizePx.x * min.x, sourceSizePx.y * min.y));
            _anchorRectOffsetMaxPx = RoundToVector2Int(sourceMaxPx - new Vector2(sourceSizePx.x * max.x, sourceSizePx.y * max.y));
        }

        private void SetAnchorRectOffsetsForPresetPosition(Vector2Int sizePx)
        {
            var min = GetAnchorMinNormalized();
            var max = GetAnchorMaxNormalized();
            var pivot = GetAnchorRectPivotNormalized(sizePx);
            var stretchX = IsAnchorStretchAxis(min.x, max.x);
            var stretchY = IsAnchorStretchAxis(min.y, max.y);
            var offsetMinX = stretchX ? 0 : -Mathf.RoundToInt(sizePx.x * pivot.x);
            var offsetMinY = stretchY ? 0 : -Mathf.RoundToInt(sizePx.y * pivot.y);

            _anchorRectOffsetMinPx = new Vector2Int(offsetMinX, offsetMinY);
            _anchorRectOffsetMaxPx = new Vector2Int(
                stretchX ? 0 : offsetMinX + sizePx.x,
                stretchY ? 0 : offsetMinY + sizePx.y);
        }

        private Vector2 GetAnchorRectPivotNormalized(Vector2Int sizePx)
        {
            var pivotPx = sizePx.GetFramePivotPx(_pivotPreset, _customPivotPx);
            return new Vector2(
                Mathf.Clamp01(pivotPx.x / (float)Mathf.Max(1, sizePx.x)),
                Mathf.Clamp01(pivotPx.y / (float)Mathf.Max(1, sizePx.y)));
        }

        private static bool IsAnchorStretchAxis(float min, float max)
        {
            return Mathf.Abs(max - min) > 0.001f;
        }

        private void EnsurePreservedSourceRectHasSize(ref Vector2 sourceMinPx, ref Vector2 sourceMaxPx)
        {
            var fallbackWidth = Mathf.Max(1, Mathf.Max(_frameSizePx.x, _spriteSizePx.x));
            var fallbackHeight = Mathf.Max(1, Mathf.Max(_frameSizePx.y, _spriteSizePx.y));

            if (sourceMaxPx.x - sourceMinPx.x <= 1f && fallbackWidth > 1)
                sourceMaxPx.x = sourceMinPx.x + fallbackWidth;

            if (sourceMaxPx.y - sourceMinPx.y <= 1f && fallbackHeight > 1)
                sourceMaxPx.y = sourceMinPx.y + fallbackHeight;
        }

        public void ClearSizePx()
        {
            _resizeSpriteToPixelSize = false;
            RefreshTransform();
        }

        private void RefreshTransform(bool bypassPixelGridSnap)
        {
            EnsureCamera();
            if (_pixelPerfectCamera == null || _camera == null)
                return;

            if (_controlPosition)
                RefreshPosition(bypassPixelGridSnap: bypassPixelGridSnap);

            if (_controlScale)
                RefreshScale();
        }

        private void RefreshPosition(bool forceSnap = false, bool bypassPixelGridSnap = false)
        {
            var position = ComputeWorldFromAnchoredPixels();

            if (ShouldSnapToPixelGrid(bypassPixelGridSnap) && (_roundWorldPosition || forceSnap))
                position = RoundWorldPosition(position);

            if (transform.position != position)
                transform.position = position;
        }

        private Vector3 RoundWorldPosition(Vector3 position)
        {
            if (Application.isPlaying)
                return _pixelPerfectCamera.RoundToPixel(position);

            var ppu = Mathf.Max(1, _pixelPerfectCamera.assetsPPU);
            position.x = Mathf.Round(position.x * ppu) / ppu;
            position.y = Mathf.Round(position.y * ppu) / ppu;
            position.z = Mathf.Round(position.z * ppu) / ppu;
            return position;
        }

        private bool ShouldSnapToPixelGrid(bool bypassPixelGridSnap)
        {
            return _snapToPixelGrid && !bypassPixelGridSnap;
        }

        private void RefreshScale()
        {
            if (_resizeSpriteToPixelSize)
            {
                var ppu = GetAssetsPPU();
                var spriteSizePx = _useAnchorRect ? GetEffectiveFrameSizePx() : _spriteSizePx;
                var desiredWorldW = spriteSizePx.x / (float)ppu;
                var desiredWorldH = spriteSizePx.y / (float)ppu;
                var sprite = _visualSource != null ? _visualSource.sprite : null;
                Vector3 newScale;

                if (sprite != null)
                {
                    var baseSize = sprite.bounds.size;
                    var sx = baseSize.x > 1e-6f ? desiredWorldW / baseSize.x : 1f;
                    var sy = baseSize.y > 1e-6f ? desiredWorldH / baseSize.y : 1f;

                    if (_preserveAspect)
                    {
                        var s = Mathf.Min(sx, sy);
                        sx = s;
                        sy = s;
                    }

                    newScale = new Vector3(sx, sy, LOCAL_SCALE_Z);
                }
                else
                {
                    newScale = new Vector3(1f, 1f, LOCAL_SCALE_Z);
                }

                ApplyManagedScale(newScale);
                return;
            }

            var spriteForScale = _visualSource != null ? _visualSource.sprite : null;

            if (spriteForScale != null && _pixelPerfectCamera != null)
            {
                var sx = _scaleInPixels.x * spriteForScale.pixelsPerUnit / Mathf.Max(1, _pixelPerfectCamera.assetsPPU);
                var sy = _scaleInPixels.y * spriteForScale.pixelsPerUnit / Mathf.Max(1, _pixelPerfectCamera.assetsPPU);
                ApplyManagedScale(new Vector3(sx, sy, LOCAL_SCALE_Z));
                return;
            }

            ApplyManagedScale(new Vector3(_scaleInPixels.x, _scaleInPixels.y, LOCAL_SCALE_Z));
        }

        private void ApplyManagedScale(Vector3 value)
        {
            var scale = CompensateParentScale(value);
            if (ScaleTransform.localScale != scale)
                ScaleTransform.localScale = scale;
        }

        private Vector3 CompensateParentScale(Vector3 localScale)
        {
            localScale = SanitizeScale(localScale, ScaleTransform.localScale);
            var parent = ScaleTransform.parent;
            if (!_compensateParentScale || parent == null)
                return localScale;

            var parentScale = parent.lossyScale;
            if (IsFinite(parentScale.x) && Mathf.Abs(parentScale.x) > 1e-6f)
                localScale.x /= parentScale.x;
            if (IsFinite(parentScale.y) && Mathf.Abs(parentScale.y) > 1e-6f)
                localScale.y /= parentScale.y;

            return SanitizeScale(localScale, ScaleTransform.localScale);
        }

        private static Vector3 SanitizeScale(Vector3 value, Vector3 fallback)
        {
            return new Vector3(
                SanitizeScaleComponent(value.x, fallback.x),
                SanitizeScaleComponent(value.y, fallback.y),
                LOCAL_SCALE_Z);
        }

        private static float SanitizeScaleComponent(float value, float fallback)
        {
            if (IsFinite(value))
                return value;

            return IsFinite(fallback) ? fallback : 1f;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private void EnsureCamera()
        {
            if (_pixelPerfectCamera == null)
            {
                _camera = null;
                return;
            }
            if (_camera != null && _camera.gameObject == _pixelPerfectCamera.gameObject)
                return;

            _camera = _pixelPerfectCamera.GetComponent<Camera>();
        }

        private Vector3 ComputeWorldFromAnchoredPixels()
        {
            var desiredWorldPivotPoint = ComputeDesiredWorldPivotPoint();
            var pivotWorldDelta = GetChosenPivotWorldDeltaFromSpritePivot();
            return desiredWorldPivotPoint - new Vector3(pivotWorldDelta.x, pivotWorldDelta.y, 0f);
        }

        private Vector3 ComputeDesiredWorldPivotPoint()
        {
            var ppu = Mathf.Max(1, _pixelPerfectCamera.assetsPPU);

            if (_useAnchorRect && TryGetAnchorRectWorld(out var rectBl, out var rectBr, out _, out var rectTl, out var rectSizePx))
            {
                var pivotPx = rectSizePx.GetFramePivotPx(_pivotPreset, _customPivotPx);
                var desired = rectBl
                    + (rectBr - rectBl) * (pivotPx.x / (float)Mathf.Max(1, rectSizePx.x))
                    + (rectTl - rectBl) * (pivotPx.y / (float)Mathf.Max(1, rectSizePx.y));
                desired.z = transform.position.z;
                return desired;
            }

            var anchor = _anchorPreset.GetAnchorNormalized(_customAnchor);

            if (TryGetParentFrame(out var parentBottomLeft, out var parentRightVector, out var parentUpVector, out var parentRightDirection, out var parentUpDirection))
            {
                var anchorWorld = parentBottomLeft + parentRightVector * anchor.x + parentUpVector * anchor.y;
                var offsetWorld = parentRightDirection * (_positionPx.x / ppu) + parentUpDirection * (_positionPx.y / ppu);
                var desired = anchorWorld + offsetWorld;
                desired.z = transform.position.z;
                return desired;
            }

            var refX = _pixelPerfectCamera.refResolutionX;
            var refY = _pixelPerfectCamera.refResolutionY;
            var cameraRight = _camera.transform.right;
            var cameraUp = _camera.transform.up;
            var halfW = refX * 0.5f / ppu;
            var halfH = refY * 0.5f / ppu;
            var cameraPosition = _camera.transform.position;

            var bottomLeft = cameraPosition - cameraRight * halfW - cameraUp * halfH;
            var rightVector = cameraRight * (refX / (float)ppu);
            var upVector = cameraUp * (refY / (float)ppu);
            var anchorWorld2 = bottomLeft + rightVector * anchor.x + upVector * anchor.y;
            var offsetWorld2 = cameraRight * (_positionPx.x / ppu) + cameraUp * (_positionPx.y / ppu);
            var desired2 = anchorWorld2 + offsetWorld2;
            desired2.z = transform.position.z;
            return desired2;
        }

        private bool TryGetPixelAxes(out Vector3 rightDirection, out Vector3 upDirection)
        {
            if (TryGetParentFrame(out _, out _, out _, out rightDirection, out upDirection))
                return true;

            rightDirection = default;
            upDirection = default;

            EnsureCamera();
            if (_camera == null)
                return false;

            rightDirection = _camera.transform.right;
            upDirection = _camera.transform.up;
            return true;
        }

        private bool TryGetFrameWorldCorners(out Vector3 bl, out Vector3 br, out Vector3 tr, out Vector3 tl)
        {
            bl = br = tr = tl = default;

            if (_visualSource != null && _visualSource.sprite != null)
                return _visualSource.transform.TryGetSpriteWorldCorners(_visualSource, out bl, out br, out tr, out tl);

            if (_useAnchorRect && TryGetAnchorRectWorld(out bl, out br, out tr, out tl, out _))
                return true;

            EnsureCamera();
            if (_pixelPerfectCamera == null || _frameSizePx.x <= 0 || _frameSizePx.y <= 0)
                return false;

            var ppu = Mathf.Max(1, _pixelPerfectCamera.assetsPPU);
            var frameSizePx = GetEffectiveFrameSizePx();
            var right = transform.right * transform.lossyScale.x;
            var up = transform.up * transform.lossyScale.y;
            var wWorld = frameSizePx.x / (float)ppu;
            var hWorld = frameSizePx.y / (float)ppu;
            var pivotPx = frameSizePx.GetFramePivotPx(_pivotPreset, _customPivotPx);
            var pivotWorld = pivotPx.x / (float)ppu * right + pivotPx.y / (float)ppu * up;

            bl = transform.position - pivotWorld;
            br = bl + right * wWorld;
            tl = bl + up * hWorld;
            tr = br + up * hWorld;
            return true;
        }

        public bool TryGetWorldFrameCorners(out Vector3 bl, out Vector3 br, out Vector3 tr, out Vector3 tl)
        {
            return TryGetFrameWorldCorners(out bl, out br, out tr, out tl);
        }

        public bool TryGetAnchorSourceSizePixels(out Vector2Int sizePx)
        {
            sizePx = default;

            if (!TryGetAnchorSourceFrame(out _, out _, out _, out var sourceSizePx))
                return false;

            sizePx = new Vector2Int(
                Mathf.Max(1, Mathf.RoundToInt(sourceSizePx.x)),
                Mathf.Max(1, Mathf.RoundToInt(sourceSizePx.y)));
            return true;
        }

        private static Vector2 RoundPixels(Vector2 value)
        {
            return new Vector2(Mathf.Round(value.x), Mathf.Round(value.y));
        }

        private static Vector2Int RoundToVector2Int(Vector2 value)
        {
            return new Vector2Int(Mathf.RoundToInt(value.x), Mathf.RoundToInt(value.y));
        }

        private static Vector2 NormalizeSnapPixels(Vector2 value)
        {
            return new Vector2(NormalizeSnapPixel(value.x), NormalizeSnapPixel(value.y));
        }

        private static float NormalizeSnapPixel(float value)
        {
            var integer = Mathf.Round(value);
            if (Mathf.Abs(value - integer) <= INTEGER_COORDINATE_EPSILON)
                return integer;

            return Mathf.Round(value * SNAP_COORDINATE_PRECISION) / SNAP_COORDINATE_PRECISION;
        }

        private bool TryGetParentFrame(out Vector3 bl, out Vector3 rightVector, out Vector3 upVector, out Vector3 rightDirection, out Vector3 upDirection)
        {
            bl = default;
            rightVector = default;
            upVector = default;
            rightDirection = default;
            upDirection = default;

            var parent = _anchorFrameOverride == null ? transform.parent : _anchorFrameOverride;
            if (parent == null)
                return false;

            var parentPixelObject = parent.GetComponent<PixelObject>();
            if (parentPixelObject == null)
                return false;

            if (!parentPixelObject.TryGetFrameWorldCorners(out var parentBl, out var parentBr, out _, out var parentTl))
                return false;

            bl = parentBl;
            rightVector = parentBr - parentBl;
            upVector = parentTl - parentBl;
            rightDirection = rightVector.sqrMagnitude > 0.000001f ? rightVector.normalized : Vector3.right;
            upDirection = upVector.sqrMagnitude > 0.000001f ? upVector.normalized : Vector3.up;
            return true;
        }

        private Vector2Int GetEffectiveFrameSizePx()
        {
            if (_useAnchorRect && TryGetAnchorRectWorld(out _, out _, out _, out _, out var sizePx))
                return sizePx;

            return _frameSizePx;
        }

        private void AddAnchorRectOffset(Vector2 deltaPx, bool bypassPixelGridSnap = false)
        {
            var roundedDelta = ShouldSnapToPixelGrid(bypassPixelGridSnap) ? RoundPixels(deltaPx) : deltaPx;
            _anchorRectOffsetMinPx += RoundToVector2Int(roundedDelta);
            _anchorRectOffsetMaxPx += RoundToVector2Int(roundedDelta);
            RefreshTransform(bypassPixelGridSnap);
        }

        private bool TryGetAnchorRectWorld(out Vector3 bl, out Vector3 br, out Vector3 tr, out Vector3 tl, out Vector2Int sizePx)
        {
            bl = br = tr = tl = default;
            sizePx = default;

            if (!TryGetAnchorSourceFrame(out var sourceBottomLeft, out var sourceRightVector, out var sourceUpVector, out var sourceSizePx))
                return false;

            var ppu = GetAssetsPPU();
            var rightDirection = sourceRightVector.sqrMagnitude > 0.000001f ? sourceRightVector.normalized : Vector3.right;
            var upDirection = sourceUpVector.sqrMagnitude > 0.000001f ? sourceUpVector.normalized : Vector3.up;
            var min = GetAnchorMinNormalized();
            var max = GetAnchorMaxNormalized();
            var minPx = new Vector2(sourceSizePx.x * min.x, sourceSizePx.y * min.y) + _anchorRectOffsetMinPx;
            var maxPx = new Vector2(sourceSizePx.x * max.x, sourceSizePx.y * max.y) + _anchorRectOffsetMaxPx;
            var left = Mathf.Round(minPx.x);
            var bottom = Mathf.Round(minPx.y);
            var right = Mathf.Max(left + 1f, Mathf.Round(maxPx.x));
            var top = Mathf.Max(bottom + 1f, Mathf.Round(maxPx.y));

            sizePx = new Vector2Int(Mathf.RoundToInt(right - left), Mathf.RoundToInt(top - bottom));
            bl = sourceBottomLeft + rightDirection * (left / ppu) + upDirection * (bottom / ppu);
            br = sourceBottomLeft + rightDirection * (right / ppu) + upDirection * (bottom / ppu);
            tl = sourceBottomLeft + rightDirection * (left / ppu) + upDirection * (top / ppu);
            tr = br + (tl - bl);
            return true;
        }

        private bool TryGetAnchorSourceFrame(out Vector3 bl, out Vector3 rightVector, out Vector3 upVector, out Vector2 sourceSizePx)
        {
            bl = default;
            rightVector = default;
            upVector = default;
            sourceSizePx = default;

            var ppu = GetAssetsPPU();
            if (TryGetParentFrame(out bl, out rightVector, out upVector, out _, out _))
            {
                sourceSizePx = new Vector2(
                    Mathf.Max(1f, Mathf.Round(Vector3.Distance(bl, bl + rightVector) * ppu)),
                    Mathf.Max(1f, Mathf.Round(Vector3.Distance(bl, bl + upVector) * ppu)));
                return true;
            }

            EnsureCamera();
            if (_pixelPerfectCamera == null || _camera == null)
                return false;

            var refX = Mathf.Max(1, _pixelPerfectCamera.refResolutionX);
            var refY = Mathf.Max(1, _pixelPerfectCamera.refResolutionY);
            var cameraRight = _camera.transform.right;
            var cameraUp = _camera.transform.up;
            var halfW = refX * 0.5f / ppu;
            var halfH = refY * 0.5f / ppu;
            var cameraPosition = _camera.transform.position;

            bl = cameraPosition - cameraRight * halfW - cameraUp * halfH;
            rightVector = cameraRight * (refX / (float)ppu);
            upVector = cameraUp * (refY / (float)ppu);
            sourceSizePx = new Vector2(refX, refY);
            return true;
        }

        private Vector2 GetAnchorMinNormalized()
        {
            return Vector2.Min(ClampAnchor(_anchorMin), ClampAnchor(_anchorMax));
        }

        private Vector2 GetAnchorMaxNormalized()
        {
            return Vector2.Max(ClampAnchor(_anchorMin), ClampAnchor(_anchorMax));
        }

        private static Vector2 ClampAnchor(Vector2 value)
        {
            return new Vector2(Mathf.Clamp01(value.x), Mathf.Clamp01(value.y));
        }

        private static Vector2 WorldPointToSourcePixels(Vector3 point, Vector3 sourceBottomLeft, Vector3 rightDirection, Vector3 upDirection, int ppu)
        {
            var delta = point - sourceBottomLeft;
            return new Vector2(
                Vector3.Dot(delta, rightDirection) * ppu,
                Vector3.Dot(delta, upDirection) * ppu);
        }

        private Vector2 GetChosenPivotWorldDeltaFromSpritePivot()
        {
            var sprite = _visualSource != null ? _visualSource.sprite : null;
            if (sprite == null)
                return Vector2.zero;

            var chosenPivotPx = sprite.GetSpritePivotPixels(_pivotPreset, _customPivotPx);
            var spritePivotPx = sprite.pivot;
            var deltaLocalUnits = (chosenPivotPx - spritePivotPx) / Mathf.Max(0.0001f, sprite.pixelsPerUnit);
            var chosenPivotWorld = _visualSource.transform.TransformPoint(new Vector3(deltaLocalUnits.x, deltaLocalUnits.y, 0f));
            var rootPosition = transform.position;
            return new Vector2(chosenPivotWorld.x - rootPosition.x, chosenPivotWorld.y - rootPosition.y);
        }

#if UNITY_EDITOR
        private static class EditorPreviewScheduler
        {
            private static readonly HashSet<PixelObject> Registered = new();
            private static readonly List<PixelObject> Snapshot = new();
            private static readonly List<PixelObject> Stale = new();
            private static bool _subscribed;

            public static void Register(PixelObject pixelObject)
            {
                if (pixelObject == null || !Registered.Add(pixelObject))
                    return;

                if (_subscribed)
                    return;

                EditorApplication.update += Tick;
                _subscribed = true;
            }

            public static void Unregister(PixelObject pixelObject)
            {
                if (pixelObject != null)
                    Registered.Remove(pixelObject);

                if (Registered.Count != 0 || !_subscribed)
                    return;

                EditorApplication.update -= Tick;
                _subscribed = false;
            }

            private static void Tick()
            {
                if (Application.isPlaying)
                    return;

                Snapshot.Clear();
                Stale.Clear();
                foreach (var pixelObject in Registered)
                {
                    if (pixelObject == null)
                        Stale.Add(pixelObject);
                    else
                        Snapshot.Add(pixelObject);
                }

                for (var i = 0; i < Stale.Count; i++)
                    Registered.Remove(Stale[i]);

                for (var i = 0; i < Snapshot.Count; i++)
                {
                    var pixelObject = Snapshot[i];
                    if (!pixelObject.isActiveAndEnabled || !pixelObject.PreviewInEditMode)
                        continue;
                    if (!pixelObject.IsBlockedBySelectedUnityTransformTool())
                        pixelObject.RefreshTransform();
                }

                if (Registered.Count == 0 && _subscribed)
                {
                    EditorApplication.update -= Tick;
                    _subscribed = false;
                }
            }
        }

        private void OnDrawGizmos()
        {
            if (!ShowFrameGizmo || IsSelectedForFrameGizmo())
                return;

            var isFrameOnly = IsFrameOnly;
            if (!isFrameOnly && !HasPixelObjectSelection())
                return;

            var color = isFrameOnly
                ? new Color(0f, 0.9f, 1f, 0.28f)
                : new Color(0f, 0.9f, 1f, 0.18f);

            DrawFrameGizmo(color, isFrameOnly);
        }

        private bool IsBlockedBySelectedUnityTransformTool()
        {
            var currentTool = Tools.current;
            if (currentTool != Tool.Move && currentTool != Tool.Rect && currentTool != Tool.Transform)
                return false;

            foreach (var selectedObject in Selection.gameObjects)
            {
                if (selectedObject == null)
                    continue;

                var selectedTransform = selectedObject.transform;
                if (selectedTransform == transform)
                    return true;

                if (selectedObject.GetComponent<PixelObject>() == null)
                    continue;

                if (transform.IsChildOf(selectedTransform))
                    return true;

                if (_anchorFrameOverride != null && (_anchorFrameOverride == selectedTransform || _anchorFrameOverride.IsChildOf(selectedTransform)))
                    return true;
            }

            return false;
        }

        private void OnValidate()
        {
            _scaleInPixels = new Vector2Int(Mathf.Max(1, _scaleInPixels.x), Mathf.Max(1, _scaleInPixels.y));
            _frameSizePx = new Vector2Int(Mathf.Max(1, _frameSizePx.x), Mathf.Max(1, _frameSizePx.y));
            _spriteSizePx = new Vector2Int(Mathf.Max(1, _spriteSizePx.x), Mathf.Max(1, _spriteSizePx.y));
            _anchorMin = GetAnchorMinNormalized();
            _anchorMax = GetAnchorMaxNormalized();

            if (!Application.isPlaying && PreviewInEditMode)
                RefreshTransform();

            UpdateRefreshRegistration();
        }

        private void OnDrawGizmosSelected()
        {
            if (!ShowFrameGizmo)
                return;

            DrawFrameGizmo(new Color(0f, 0.9f, 1f, 0.9f));
        }

        private void DrawFrameGizmo(Color color, bool drawPickSurface = false)
        {
            if (!TryGetFrameWorldCorners(out var bl, out var br, out var tr, out var tl))
                return;

            if (drawPickSurface)
                DrawFramePickSurface(bl, br, tr, tl, color);

            Gizmos.color = color;
            Gizmos.DrawLine(bl, br);
            Gizmos.DrawLine(br, tr);
            Gizmos.DrawLine(tr, tl);
            Gizmos.DrawLine(tl, bl);
        }

        private static void DrawFramePickSurface(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Color color)
        {
            var right = br - bl;
            var up = tl - bl;
            if (right.sqrMagnitude <= 0.000001f || up.sqrMagnitude <= 0.000001f)
                return;

            var normal = Vector3.Cross(right, up);
            if (normal.sqrMagnitude <= 0.000001f)
                normal = Vector3.forward;

            var previousMatrix = Gizmos.matrix;
            var matrix = Matrix4x4.identity;
            var thickness = normal.normalized * 0.01f;

            matrix.SetColumn(0, new Vector4(right.x, right.y, right.z, 0f));
            matrix.SetColumn(1, new Vector4(up.x, up.y, up.z, 0f));
            matrix.SetColumn(2, new Vector4(thickness.x, thickness.y, thickness.z, 0f));
            matrix.SetColumn(3, new Vector4(bl.x, bl.y, bl.z, 1f));

            Gizmos.matrix = matrix;
            Gizmos.color = new Color(color.r, color.g, color.b, 0.035f);
            Gizmos.DrawCube(new Vector3(0.5f, 0.5f, 0f), Vector3.one);
            Gizmos.matrix = previousMatrix;
        }

        private bool IsSelectedForFrameGizmo()
        {
            foreach (var selectedObject in Selection.gameObjects)
            {
                if (selectedObject == gameObject)
                    return true;
            }

            return false;
        }

        private static bool HasPixelObjectSelection()
        {
            foreach (var selectedObject in Selection.gameObjects)
            {
                if (selectedObject != null && selectedObject.GetComponent<PixelObject>() != null)
                    return true;
            }

            return false;
        }
#endif
    }
}
