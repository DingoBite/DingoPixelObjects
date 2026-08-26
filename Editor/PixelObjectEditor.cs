using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DingoPixelObjects.Editor
{
    [CustomEditor(typeof(PixelObject))]
    [CanEditMultipleObjects]
    public class PixelObjectEditor : UnityEditor.Editor
    {
        private const float SMART_SNAP_THRESHOLD_PX = 4f;
        private const float TRANSFORM_CHANGE_SQR_EPSILON = 0.00000001f;
        private const float FRAME_RECT_HANDLE_SIZE = 0.075f;
        private const float ANCHOR_RECT_PREVIEW_SIZE = 54f;
        private const float ANCHOR_PRESET_CELL_SIZE = 38f;
        private const float ANCHOR_PRESET_CELL_GAP = 8f;
        private const string ANCHOR_PIVOT_RAW_EDIT_MODE_KEY = "DingoPixelObjects.PixelObjectEditor.AnchorPivotRawEditMode";
        private const string ANCHOR_RECT_RAW_FOLDOUT_KEY = "DingoPixelObjects.PixelObjectEditor.AnchorRectRawFoldout";

        private enum AnchorAxisMode
        {
            Start,
            Middle,
            End,
            Stretch
        }

        private static readonly PresetButton[] AnchorPresets =
        {
            new("TL", "Top Left", (int)PixelAnchorPreset.TopLeft),
            new("T", "Top", (int)PixelAnchorPreset.Top),
            new("TR", "Top Right", (int)PixelAnchorPreset.TopRight),
            new("L", "Left", (int)PixelAnchorPreset.Left),
            new("C", "Center", (int)PixelAnchorPreset.Center),
            new("R", "Right", (int)PixelAnchorPreset.Right),
            new("BL", "Bottom Left", (int)PixelAnchorPreset.BottomLeft),
            new("B", "Bottom", (int)PixelAnchorPreset.Bottom),
            new("BR", "Bottom Right", (int)PixelAnchorPreset.BottomRight)
        };

        private static readonly PresetButton[] PivotPresets =
        {
            new("TL", "Top Left", (int)PixelPivotPreset.TopLeft),
            new("T", "Top", (int)PixelPivotPreset.Top),
            new("TR", "Top Right", (int)PixelPivotPreset.TopRight),
            new("L", "Left", (int)PixelPivotPreset.Left),
            new("C", "Center", (int)PixelPivotPreset.Center),
            new("R", "Right", (int)PixelPivotPreset.Right),
            new("BL", "Bottom Left", (int)PixelPivotPreset.BottomLeft),
            new("B", "Bottom", (int)PixelPivotPreset.Bottom),
            new("BR", "Bottom Right", (int)PixelPivotPreset.BottomRight)
        };

        private SerializedProperty _previewInEditMode;
        private SerializedProperty _refreshInPlayMode;
        private SerializedProperty _visualSource;
        private SerializedProperty _anchorFrameOverride;
        private SerializedProperty _scaleTarget;
        private SerializedProperty _controlPosition;
        private SerializedProperty _controlScale;
        private SerializedProperty _compensateParentScale;
        private SerializedProperty _pixelPerfectCamera;
        private SerializedProperty _snapToPixelGrid;
        private SerializedProperty _positionPx;
        private SerializedProperty _anchorPreset;
        private SerializedProperty _customAnchor;
        private SerializedProperty _useAnchorRect;
        private SerializedProperty _anchorMin;
        private SerializedProperty _anchorMax;
        private SerializedProperty _anchorRectOffsetMinPx;
        private SerializedProperty _anchorRectOffsetMaxPx;
        private SerializedProperty _pivotPreset;
        private SerializedProperty _customPivotPx;
        private SerializedProperty _scaleInPixels;
        private SerializedProperty _roundWorldPosition;
        private SerializedProperty _frameSizePx;
        private SerializedProperty _resizeSpriteToPixelSize;
        private SerializedProperty _spriteSizePx;
        private SerializedProperty _preserveAspect;
        private SerializedProperty _showFrameGizmo;
        private readonly Dictionary<EntityId, Vector3> _lastTransformPositions = new();
        private readonly Dictionary<EntityId, Vector3> _lastTransformScales = new();
        private Vector2 _lastFrameRectDragMousePosition;
        private int _frameRectDragAxis;

        private void OnEnable()
        {
            _previewInEditMode = serializedObject.FindProperty("_previewInEditMode");
            _refreshInPlayMode = serializedObject.FindProperty("_refreshInPlayMode");
            _visualSource = serializedObject.FindProperty("_visualSource");
            _anchorFrameOverride = serializedObject.FindProperty("_anchorFrameOverride");
            _scaleTarget = serializedObject.FindProperty("_scaleTarget");
            _controlPosition = serializedObject.FindProperty("_controlPosition");
            _controlScale = serializedObject.FindProperty("_controlScale");
            _compensateParentScale = serializedObject.FindProperty("_compensateParentScale");
            _pixelPerfectCamera = serializedObject.FindProperty("_pixelPerfectCamera");
            _snapToPixelGrid = serializedObject.FindProperty("_snapToPixelGrid");
            _positionPx = serializedObject.FindProperty("_positionPx");
            _anchorPreset = serializedObject.FindProperty("_anchorPreset");
            _customAnchor = serializedObject.FindProperty("_customAnchor");
            _useAnchorRect = serializedObject.FindProperty("_useAnchorRect");
            _anchorMin = serializedObject.FindProperty("_anchorMin");
            _anchorMax = serializedObject.FindProperty("_anchorMax");
            _anchorRectOffsetMinPx = serializedObject.FindProperty("_anchorRectOffsetMinPx");
            _anchorRectOffsetMaxPx = serializedObject.FindProperty("_anchorRectOffsetMaxPx");
            _pivotPreset = serializedObject.FindProperty("_pivotPreset");
            _customPivotPx = serializedObject.FindProperty("_customPivotPx");
            _scaleInPixels = serializedObject.FindProperty("_scaleInPixels");
            _roundWorldPosition = serializedObject.FindProperty("_roundWorldPosition");
            _frameSizePx = serializedObject.FindProperty("_frameSizePx");
            _resizeSpriteToPixelSize = serializedObject.FindProperty("_resizeSpriteToPixelSize");
            _spriteSizePx = serializedObject.FindProperty("_spriteSizePx");
            _preserveAspect = serializedObject.FindProperty("_preserveAspect");
            _showFrameGizmo = serializedObject.FindProperty("_showFrameGizmo");
            CacheTargetTransforms();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var anchorPivotSnapshots = CaptureAnchorPivotSnapshots();

            DrawSummary();

            EditorGUI.BeginChangeCheck();
            DrawCameraSection();
            DrawUpdateSection();
            DrawObjectSourceSection();
            var anchorPivotChanged = DrawPixelLayoutSection();
            DrawSizeAndFrameSection();
            var changed = EditorGUI.EndChangeCheck();

            serializedObject.ApplyModifiedProperties();

            if (changed)
            {
                if (anchorPivotChanged && !AnchorPivotRawEditMode)
                    RefreshTargetsKeepingAnchorPivotScenePosition(anchorPivotSnapshots);
                else
                    RefreshTargets();

                CacheTargetTransforms();
            }
        }

        private static bool AnchorPivotRawEditMode
        {
            get => EditorPrefs.GetBool(ANCHOR_PIVOT_RAW_EDIT_MODE_KEY, false);
            set => EditorPrefs.SetBool(ANCHOR_PIVOT_RAW_EDIT_MODE_KEY, value);
        }

        private static bool AnchorRectRawFoldout
        {
            get => EditorPrefs.GetBool(ANCHOR_RECT_RAW_FOLDOUT_KEY, false);
            set => EditorPrefs.SetBool(ANCHOR_RECT_RAW_FOLDOUT_KEY, value);
        }

        private void DrawSummary()
        {
            var pixelObject = target as PixelObject;
            var pixelCamera = _pixelPerfectCamera.objectReferenceValue as PixelPerfectCamera;
            var spriteRenderer = _visualSource.objectReferenceValue as SpriteRenderer;

            PixelObjectEditorGUI.DrawInfoBox("Pixel Object", () =>
            {
                if (pixelCamera == null)
                    EditorGUILayout.HelpBox("No PixelPerfectCamera is assigned. Bind it explicitly in the scene or prefab composition root.", MessageType.Warning);
                else
                    EditorGUILayout.LabelField("Camera", $"{pixelCamera.name} | PPU {pixelCamera.assetsPPU} | {pixelCamera.refResolutionX}x{pixelCamera.refResolutionY}");

                var spriteText = spriteRenderer != null && spriteRenderer.sprite != null
                    ? $"{spriteRenderer.name} | {Mathf.RoundToInt(spriteRenderer.sprite.rect.width)}x{Mathf.RoundToInt(spriteRenderer.sprite.rect.height)} px"
                    : "Frame-only Pixel Object. Frame Size is used as the layout frame.";

                EditorGUILayout.LabelField("Visual Source", spriteText);

                if (pixelObject != null)
                {
                    var position = pixelObject.GetAnchoredPosition();
                    var positionText = IsFractional(position)
                        ? $"{position.ToString("F2")} px"
                        : $"{pixelObject.GetAnchoredPixels()} px";
                    EditorGUILayout.LabelField("Position", positionText);
                }
            });
        }

        private void DrawCameraSection()
        {
            PixelObjectEditorGUI.DrawSection("Camera");
            PixelObjectEditorGUI.DrawProperty(_pixelPerfectCamera, "Pixel Perfect Camera", "Camera component that defines reference resolution and assets PPU.");
        }

        private void DrawUpdateSection()
        {
            PixelObjectEditorGUI.DrawSection("Update");
            PixelObjectEditorGUI.DrawProperty(_previewInEditMode, "Preview In Edit Mode", "Keep the object refreshed while editing the scene.");
            PixelObjectEditorGUI.DrawProperty(_refreshInPlayMode, "Refresh In Play Mode", "Keep the object refreshed in the ordered CoroutineParent late phase while the game is running.");

            using (new EditorGUI.DisabledScope(!_snapToPixelGrid.boolValue && !_snapToPixelGrid.hasMultipleDifferentValues))
                PixelObjectEditorGUI.DrawProperty(_roundWorldPosition, "Round World Position", "Round the computed world position through PixelPerfectCamera.RoundToPixel.");
        }

        private void DrawObjectSourceSection()
        {
            PixelObjectEditorGUI.DrawSection("Object Source");
            PixelObjectEditorGUI.DrawProperty(_visualSource, "Sprite Renderer", "Sprite used for pivot, scale, and frame calculations.");
            PixelObjectEditorGUI.DrawProperty(_anchorFrameOverride, "Anchor Frame Override", "Optional parent Pixel Object used as the anchor frame.");
            PixelObjectEditorGUI.DrawProperty(_scaleTarget, "Scale Target", "Optional transform that receives scale changes instead of this transform.");
            PixelObjectEditorGUI.DrawProperty(_controlPosition, "Control Position", "Allow this component to write transform.position.");
            PixelObjectEditorGUI.DrawProperty(_controlScale, "Control Scale", "Allow this component to write localScale.");

            using (new EditorGUI.DisabledScope(!_controlScale.boolValue && !_controlScale.hasMultipleDifferentValues))
                PixelObjectEditorGUI.DrawProperty(_compensateParentScale, "Compensate Parent Scale", "Keep pixel size stable under scaled parents.");
        }

        private bool DrawPixelLayoutSection()
        {
            PixelObjectEditorGUI.DrawSection("Pixel Layout");
            DrawSnapIndicator();
            DrawAnchorPivotEditMode();
            PixelObjectEditorGUI.DrawProperty(_useAnchorRect, "Use Anchors Rect", "Use RectTransform-style Anchor Min/Max and pixel offsets.");

            if (_useAnchorRect.boolValue && !_useAnchorRect.hasMultipleDifferentValues)
            {
                DrawAnchorRectTool();
                DrawAnchorRectLayoutFields();
                DrawAnchorRectRawFoldout();
            }
            else
            {
                PixelObjectEditorGUI.DrawProperty(_positionPx, "Position (px)", "Offset from the selected anchor in reference pixels.");
            }

            EditorGUI.BeginChangeCheck();

            if (!_useAnchorRect.boolValue || _useAnchorRect.hasMultipleDifferentValues)
            {
                DrawAnchorPicker();

                if (_anchorPreset.hasMultipleDifferentValues || _anchorPreset.enumValueIndex == (int)PixelAnchorPreset.Custom)
                    PixelObjectEditorGUI.DrawProperty(_customAnchor, "Custom Anchor (0-1)", "Normalized anchor inside the frame.");
            }

            DrawPivotPicker();

            if (_pivotPreset.hasMultipleDifferentValues || _pivotPreset.enumValueIndex == (int)PixelPivotPreset.Custom)
                PixelObjectEditorGUI.DrawProperty(_customPivotPx, "Custom Pivot (px)", "Custom pivot in sprite or frame pixels.");

            var anchorPivotChanged = EditorGUI.EndChangeCheck();

            PixelObjectEditorGUI.DrawProperty(_scaleInPixels, "Scale In Pixels", "Integer pixel multiplier for sprite scaling.");
            return anchorPivotChanged;
        }

        private void DrawSizeAndFrameSection()
        {
            PixelObjectEditorGUI.DrawSection("Size And Frame");
            var anchorRectActive = _useAnchorRect.boolValue && !_useAnchorRect.hasMultipleDifferentValues;

            if (anchorRectActive)
                SyncAnchorRectDrivenSizeProperties(false);

            using (new EditorGUI.DisabledScope(anchorRectActive))
                PixelObjectEditorGUI.DrawProperty(_frameSizePx, "Frame Size (px)", "Layout frame used when there is no sprite and by child anchors.");

            PixelObjectEditorGUI.DrawProperty(_resizeSpriteToPixelSize, "Resize Sprite To Pixels", "Scale the sprite to the requested pixel size instead of using Scale In Pixels.");

            if (anchorRectActive)
                SyncAnchorRectDrivenSizeProperties(_resizeSpriteToPixelSize.boolValue && !_resizeSpriteToPixelSize.hasMultipleDifferentValues);

            if (_resizeSpriteToPixelSize.boolValue || _resizeSpriteToPixelSize.hasMultipleDifferentValues)
            {
                using (new EditorGUI.DisabledScope(anchorRectActive))
                    PixelObjectEditorGUI.DrawProperty(_spriteSizePx, "Sprite Size (px)", anchorRectActive ? "Driven by Anchors Rect size." : "Target sprite size in reference pixels.");

                PixelObjectEditorGUI.DrawProperty(_preserveAspect, "Preserve Aspect", "Fit inside Sprite Size without changing aspect ratio.");
            }

            PixelObjectEditorGUI.DrawProperty(_showFrameGizmo, "Show Frame Gizmo", "Draw the selected object's pixel frame in Scene view.");
        }

        private void SyncAnchorRectDrivenSizeProperties(bool syncSpriteSize)
        {
            if (_anchorMin.hasMultipleDifferentValues
                || _anchorMax.hasMultipleDifferentValues
                || _anchorRectOffsetMinPx.hasMultipleDifferentValues
                || _anchorRectOffsetMaxPx.hasMultipleDifferentValues)
                return;

            var sizePx = GetSerializedAnchorRectSizePx();
            SetVector2IntPropertyIfDifferent(_frameSizePx, sizePx);

            if (syncSpriteSize)
                SetVector2IntPropertyIfDifferent(_spriteSizePx, sizePx);
        }

        private Vector2Int GetSerializedAnchorRectSizePx()
        {
            var anchorMin = Clamp01(Vector2.Min(_anchorMin.vector2Value, _anchorMax.vector2Value));
            var anchorMax = Clamp01(Vector2.Max(_anchorMin.vector2Value, _anchorMax.vector2Value));
            var offsetMin = _anchorRectOffsetMinPx.vector2IntValue;
            var offsetMax = _anchorRectOffsetMaxPx.vector2IntValue;
            var sourceSize = GetAnchorSourceSizeFallbackPx();
            var size = new Vector2(
                sourceSize.x * (anchorMax.x - anchorMin.x) + offsetMax.x - offsetMin.x,
                sourceSize.y * (anchorMax.y - anchorMin.y) + offsetMax.y - offsetMin.y);

            return new Vector2Int(
                Mathf.Max(1, Mathf.RoundToInt(size.x)),
                Mathf.Max(1, Mathf.RoundToInt(size.y)));
        }

        private Vector2Int GetAnchorSourceSizeFallbackPx()
        {
            if (target is PixelObject pixelObject && pixelObject.TryGetAnchorSourceSizePixels(out var sourceSizePx))
                return sourceSizePx;

            var fallback = _frameSizePx.vector2IntValue;
            return new Vector2Int(Mathf.Max(1, fallback.x), Mathf.Max(1, fallback.y));
        }

        private static void SetVector2IntPropertyIfDifferent(SerializedProperty property, Vector2Int value)
        {
            if (property.hasMultipleDifferentValues || property.vector2IntValue == value)
                return;

            property.vector2IntValue = value;
        }

        private void DrawAnchorRectTool()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent("Anchors", "RectTransform-style Anchor Min/Max presets."));

                var buttonRect = GUILayoutUtility.GetRect(
                    ANCHOR_RECT_PREVIEW_SIZE,
                    ANCHOR_RECT_PREVIEW_SIZE,
                    GUILayout.Width(ANCHOR_RECT_PREVIEW_SIZE),
                    GUILayout.Height(ANCHOR_RECT_PREVIEW_SIZE));

                DrawAnchorPresetCellBackground(buttonRect, false);

                if (_anchorMin.hasMultipleDifferentValues || _anchorMax.hasMultipleDifferentValues)
                    GUI.Label(buttonRect, "Mixed", EditorStyles.centeredGreyMiniLabel);
                else
                    DrawAnchorPresetPreview(buttonRect, _anchorMin.vector2Value, _anchorMax.vector2Value, GetAnchorRectPreviewPivot(_anchorMin.vector2Value, _anchorMax.vector2Value));

                if (GUI.Button(buttonRect, GUIContent.none, GUIStyle.none))
                    PopupWindow.Show(buttonRect, new AnchorRectPresetPopup(this));

                using (new EditorGUILayout.VerticalScope())
                {
                    GUILayout.Space(5f);
                    EditorGUILayout.LabelField(GetAnchorRectSummary(), EditorStyles.miniLabel);
                    EditorGUILayout.LabelField("Shift sets pivot, Alt sets position", EditorStyles.miniLabel);
                }
            }
        }

        private void DrawAnchorRectLayoutFields()
        {
            if (_anchorMin.hasMultipleDifferentValues
                || _anchorMax.hasMultipleDifferentValues
                || _anchorRectOffsetMinPx.hasMultipleDifferentValues
                || _anchorRectOffsetMaxPx.hasMultipleDifferentValues)
            {
                EditorGUILayout.LabelField("Rect", "Mixed values");
                return;
            }

            var min = _anchorMin.vector2Value;
            var max = _anchorMax.vector2Value;
            var offsetMin = _anchorRectOffsetMinPx.vector2IntValue;
            var offsetMax = _anchorRectOffsetMaxPx.vector2IntValue;
            var stretchX = IsStretchAxis(min.x, max.x);
            var stretchY = IsStretchAxis(min.y, max.y);
            var width = Mathf.Max(1, offsetMax.x - offsetMin.x);
            var height = Mathf.Max(1, offsetMax.y - offsetMin.y);
            var pivot = GetCurrentPivotNormalizedForSize(new Vector2Int(width, height));

            var newOffsetMin = offsetMin;
            var newOffsetMax = offsetMax;

            EditorGUI.BeginChangeCheck();
            if (!stretchX && !stretchY)
            {
                DrawAnchorRectPositionRow(pivot, ref newOffsetMin, ref newOffsetMax);
                DrawAnchorRectSizeRow(pivot, ref newOffsetMin, ref newOffsetMax);
            }
            else
            {
                DrawAnchorRectHorizontalRow(stretchX, pivot.x, ref newOffsetMin, ref newOffsetMax);
                DrawAnchorRectVerticalRow(stretchY, pivot.y, ref newOffsetMin, ref newOffsetMax);
            }

            if (!EditorGUI.EndChangeCheck())
                return;

            _anchorRectOffsetMinPx.vector2IntValue = newOffsetMin;
            _anchorRectOffsetMaxPx.vector2IntValue = newOffsetMax;
        }

        private static void DrawAnchorRectPositionRow(Vector2 pivot, ref Vector2Int offsetMin, ref Vector2Int offsetMax)
        {
            var width = Mathf.Max(1, offsetMax.x - offsetMin.x);
            var height = Mathf.Max(1, offsetMax.y - offsetMin.y);
            var position = new Vector2Int(
                Mathf.RoundToInt(offsetMin.x + width * pivot.x),
                Mathf.RoundToInt(offsetMin.y + height * pivot.y));

            position = DrawVector2IntRow("Position", "X", position.x, "Y", position.y);
            offsetMin.x = Mathf.RoundToInt(position.x - width * pivot.x);
            offsetMax.x = offsetMin.x + width;
            offsetMin.y = Mathf.RoundToInt(position.y - height * pivot.y);
            offsetMax.y = offsetMin.y + height;
        }

        private static void DrawAnchorRectSizeRow(Vector2 pivot, ref Vector2Int offsetMin, ref Vector2Int offsetMax)
        {
            var oldWidth = Mathf.Max(1, offsetMax.x - offsetMin.x);
            var oldHeight = Mathf.Max(1, offsetMax.y - offsetMin.y);
            var position = new Vector2(
                offsetMin.x + oldWidth * pivot.x,
                offsetMin.y + oldHeight * pivot.y);
            var size = DrawVector2IntRow("Size", "W", oldWidth, "H", oldHeight);
            size.x = Mathf.Max(1, size.x);
            size.y = Mathf.Max(1, size.y);
            offsetMin.x = Mathf.RoundToInt(position.x - size.x * pivot.x);
            offsetMax.x = offsetMin.x + size.x;
            offsetMin.y = Mathf.RoundToInt(position.y - size.y * pivot.y);
            offsetMax.y = offsetMin.y + size.y;
        }

        private static void DrawAnchorRectHorizontalRow(bool stretch, float pivot, ref Vector2Int offsetMin, ref Vector2Int offsetMax)
        {
            if (stretch)
            {
                var stretchValues = DrawVector2IntRow("Horizontal", "Left", offsetMin.x, "Right", -offsetMax.x);
                offsetMin.x = stretchValues.x;
                offsetMax.x = -stretchValues.y;
                return;
            }

            var width = Mathf.Max(1, offsetMax.x - offsetMin.x);
            var position = Mathf.RoundToInt(offsetMin.x + width * pivot);
            var pointValues = DrawVector2IntRow("Horizontal", "Pos X", position, "Width", width);
            pointValues.y = Mathf.Max(1, pointValues.y);
            offsetMin.x = Mathf.RoundToInt(pointValues.x - pointValues.y * pivot);
            offsetMax.x = offsetMin.x + pointValues.y;
        }

        private static void DrawAnchorRectVerticalRow(bool stretch, float pivot, ref Vector2Int offsetMin, ref Vector2Int offsetMax)
        {
            if (stretch)
            {
                var stretchValues = DrawVector2IntRow("Vertical", "Bottom", offsetMin.y, "Top", -offsetMax.y);
                offsetMin.y = stretchValues.x;
                offsetMax.y = -stretchValues.y;
                return;
            }

            var height = Mathf.Max(1, offsetMax.y - offsetMin.y);
            var position = Mathf.RoundToInt(offsetMin.y + height * pivot);
            var pointValues = DrawVector2IntRow("Vertical", "Pos Y", position, "Height", height);
            pointValues.y = Mathf.Max(1, pointValues.y);
            offsetMin.y = Mathf.RoundToInt(pointValues.x - pointValues.y * pivot);
            offsetMax.y = offsetMin.y + pointValues.y;
        }

        private static Vector2Int DrawVector2IntRow(string label, string xLabel, int x, string yLabel, int y)
        {
            var rect = EditorGUILayout.GetControlRect();
            var valueRect = EditorGUI.PrefixLabel(rect, new GUIContent(label));
            var spacing = 4f;
            var labelWidth = 38f;
            var halfWidth = (valueRect.width - spacing) * 0.5f;
            var firstRect = new Rect(valueRect.x, valueRect.y, halfWidth, valueRect.height);
            var secondRect = new Rect(valueRect.x + halfWidth + spacing, valueRect.y, halfWidth, valueRect.height);

            x = DrawLabeledIntField(firstRect, xLabel, x, labelWidth);
            y = DrawLabeledIntField(secondRect, yLabel, y, labelWidth);
            return new Vector2Int(x, y);
        }

        private static int DrawLabeledIntField(Rect rect, string label, int value, float labelWidth)
        {
            var previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = labelWidth;
            var result = EditorGUI.IntField(rect, new GUIContent(label), value);
            EditorGUIUtility.labelWidth = previousLabelWidth;
            return result;
        }

        private void DrawAnchorRectRawFoldout()
        {
            AnchorRectRawFoldout = EditorGUILayout.Foldout(
                AnchorRectRawFoldout,
                new GUIContent("Raw Anchor Rect", "Show Anchor Min/Max and pixel offset fields."),
                true);

            if (!AnchorRectRawFoldout)
                return;

            EditorGUI.indentLevel++;
            PixelObjectEditorGUI.DrawProperty(_anchorMin, "Anchor Min", "Normalized bottom-left anchor in the camera or parent frame.");
            PixelObjectEditorGUI.DrawProperty(_anchorMax, "Anchor Max", "Normalized top-right anchor in the camera or parent frame.");
            PixelObjectEditorGUI.DrawProperty(_anchorRectOffsetMinPx, "Offset Min (px)", "Pixel offset from Anchor Min.");
            PixelObjectEditorGUI.DrawProperty(_anchorRectOffsetMaxPx, "Offset Max (px)", "Pixel offset from Anchor Max.");
            EditorGUI.indentLevel--;
        }

        private string GetAnchorRectSummary()
        {
            if (_anchorMin.hasMultipleDifferentValues || _anchorMax.hasMultipleDifferentValues)
                return "Mixed anchors";

            return $"{GetAxisModeLabel(GetAxisMode(_anchorMin.vector2Value.x, _anchorMax.vector2Value.x), true)} / {GetAxisModeLabel(GetAxisMode(_anchorMin.vector2Value.y, _anchorMax.vector2Value.y), false)}";
        }

        private Vector2 GetCurrentPivotNormalized()
        {
            if (_pivotPreset.hasMultipleDifferentValues)
                return new Vector2(0.5f, 0.5f);

            return GetPivotNormalized((PixelPivotPreset)_pivotPreset.enumValueIndex);
        }

        private Vector2 GetCurrentPivotNormalizedForSize(Vector2Int size)
        {
            if (_pivotPreset.hasMultipleDifferentValues)
                return new Vector2(0.5f, 0.5f);

            var pivotPreset = (PixelPivotPreset)_pivotPreset.enumValueIndex;
            if (pivotPreset != PixelPivotPreset.Custom)
                return GetPivotNormalized(pivotPreset);

            if (_customPivotPx.hasMultipleDifferentValues)
                return new Vector2(0.5f, 0.5f);

            var custom = _customPivotPx.vector2IntValue;
            return new Vector2(
                Mathf.Clamp01(custom.x / (float)Mathf.Max(1, size.x)),
                Mathf.Clamp01(custom.y / (float)Mathf.Max(1, size.y)));
        }

        private void DrawAnchorRectPresetPopupGUI(EditorWindow popupWindow)
        {
            const float MARGIN = 8f;
            const float ROW_LABEL_WIDTH = 54f;
            const float HEADER_HEIGHT = 48f;
            var xModes = new[] { AnchorAxisMode.Start, AnchorAxisMode.Middle, AnchorAxisMode.End, AnchorAxisMode.Stretch };
            var yModes = new[] { AnchorAxisMode.End, AnchorAxisMode.Middle, AnchorAxisMode.Start, AnchorAxisMode.Stretch };

            GUI.Label(new Rect(MARGIN, 6f, 180f, 18f), "Anchor Presets", EditorStyles.boldLabel);
            GUI.Label(new Rect(MARGIN, 25f, 250f, 16f), "Shift: Also set pivot    Alt: Also set position", EditorStyles.miniLabel);

            var gridX = MARGIN + ROW_LABEL_WIDTH;
            var gridY = HEADER_HEIGHT + 18f;

            for (var column = 0; column < xModes.Length; column++)
            {
                var labelRect = new Rect(
                    gridX + column * (ANCHOR_PRESET_CELL_SIZE + ANCHOR_PRESET_CELL_GAP),
                    HEADER_HEIGHT,
                    ANCHOR_PRESET_CELL_SIZE,
                    16f);
                GUI.Label(labelRect, GetAxisModeLabel(xModes[column], true), EditorStyles.centeredGreyMiniLabel);
            }

            for (var row = 0; row < yModes.Length; row++)
            {
                var yMode = yModes[row];
                var y = gridY + row * (ANCHOR_PRESET_CELL_SIZE + ANCHOR_PRESET_CELL_GAP);
                GUI.Label(new Rect(MARGIN, y + 10f, ROW_LABEL_WIDTH - 4f, 16f), GetAxisModeLabel(yMode, false), EditorStyles.miniLabel);

                for (var column = 0; column < xModes.Length; column++)
                {
                    var xMode = xModes[column];
                    var cellRect = new Rect(
                        gridX + column * (ANCHOR_PRESET_CELL_SIZE + ANCHOR_PRESET_CELL_GAP),
                        y,
                        ANCHOR_PRESET_CELL_SIZE,
                        ANCHOR_PRESET_CELL_SIZE);

                    var selected = IsAnchorRectPresetSelected(xMode, yMode);
                    DrawAnchorPresetCellBackground(cellRect, selected);

                    if (GUI.Button(cellRect, GUIContent.none, GUIStyle.none))
                    {
                        ApplyAnchorRectPreset(xMode, yMode, Event.current.shift, Event.current.alt);
                        popupWindow?.Repaint();
                        return;
                    }

                    GetAnchorPresetValues(xMode, yMode, out var min, out var max);
                    DrawAnchorPresetPreview(cellRect, min, max, GetAnchorRectPreviewPivot(min, max));
                }
            }
        }

        private void ApplyAnchorRectPreset(AnchorAxisMode xMode, AnchorAxisMode yMode, bool setPivot, bool resetOffsets)
        {
            var snapshots = CaptureAnchorRectSnapshots();
            GetAnchorPresetValues(xMode, yMode, out var min, out var max);

            foreach (var snapshot in snapshots)
            {
                if (snapshot.PixelObject == null)
                    continue;

                Undo.RecordObject(snapshot.PixelObject, "Change Pixel Object Anchors");
                Undo.RecordObject(snapshot.PixelObject.transform, "Change Pixel Object Anchors");
            }

            var pivotPreset = GetPivotPresetForAnchorPreset(xMode, yMode);

            foreach (var snapshot in snapshots)
            {
                var pixelObject = snapshot.PixelObject;
                if (pixelObject == null)
                    continue;

                pixelObject.SetAnchorRect(min, max, snapshot.BottomLeft, snapshot.TopRight, snapshot.HasFrame, resetOffsets);

                if (setPivot)
                    pixelObject.SetPivot(pivotPreset);

                RefreshDescendantPixelObjects(pixelObject, "Change Pixel Object Anchors");
                EditorUtility.SetDirty(pixelObject);
                CacheTargetTransform(pixelObject, pixelObject.GetEntityId());
            }

            serializedObject.Update();
            Repaint();
            SceneView.RepaintAll();
        }

        private AnchorRectSnapshot[] CaptureAnchorRectSnapshots()
        {
            var snapshots = new List<AnchorRectSnapshot>();
            foreach (var targetObject in targets)
            {
                if (targetObject is not PixelObject pixelObject)
                    continue;

                var hasFrame = pixelObject.TryGetWorldFrameCorners(out var bl, out _, out var tr, out _);
                snapshots.Add(new AnchorRectSnapshot(pixelObject, hasFrame, bl, tr));
            }

            return snapshots.ToArray();
        }

        private bool IsAnchorRectPresetSelected(AnchorAxisMode xMode, AnchorAxisMode yMode)
        {
            if (_anchorMin.hasMultipleDifferentValues || _anchorMax.hasMultipleDifferentValues)
                return false;

            GetAnchorPresetValues(xMode, yMode, out var min, out var max);
            return Approximately(_anchorMin.vector2Value, min) && Approximately(_anchorMax.vector2Value, max);
        }

        private static void GetAnchorPresetValues(AnchorAxisMode xMode, AnchorAxisMode yMode, out Vector2 min, out Vector2 max)
        {
            GetAxisRange(xMode, out var minX, out var maxX);
            GetAxisRange(yMode, out var minY, out var maxY);
            min = new Vector2(minX, minY);
            max = new Vector2(maxX, maxY);
        }

        private static void GetAxisRange(AnchorAxisMode mode, out float min, out float max)
        {
            switch (mode)
            {
                case AnchorAxisMode.Start:
                    min = 0f;
                    max = 0f;
                    return;
                case AnchorAxisMode.Middle:
                    min = 0.5f;
                    max = 0.5f;
                    return;
                case AnchorAxisMode.End:
                    min = 1f;
                    max = 1f;
                    return;
                case AnchorAxisMode.Stretch:
                    min = 0f;
                    max = 1f;
                    return;
                default:
                    min = 0.5f;
                    max = 0.5f;
                    return;
            }
        }

        private static AnchorAxisMode GetAxisMode(float min, float max)
        {
            if (IsStretchAxis(min, max))
                return AnchorAxisMode.Stretch;

            var center = (min + max) * 0.5f;
            if (center <= 0.25f)
                return AnchorAxisMode.Start;
            if (center >= 0.75f)
                return AnchorAxisMode.End;

            return AnchorAxisMode.Middle;
        }

        private static bool IsStretchAxis(float min, float max)
        {
            return Mathf.Abs(min) <= 0.001f && Mathf.Abs(max - 1f) <= 0.001f;
        }

        private static string GetAxisModeLabel(AnchorAxisMode mode, bool horizontal)
        {
            return mode switch
            {
                AnchorAxisMode.Start => horizontal ? "left" : "bottom",
                AnchorAxisMode.Middle => horizontal ? "center" : "middle",
                AnchorAxisMode.End => horizontal ? "right" : "top",
                AnchorAxisMode.Stretch => "stretch",
                _ => "center"
            };
        }

        private static PixelPivotPreset GetPivotPresetForAnchorPreset(AnchorAxisMode xMode, AnchorAxisMode yMode)
        {
            var x = xMode == AnchorAxisMode.Start ? 0 : xMode == AnchorAxisMode.End ? 2 : 1;
            var y = yMode == AnchorAxisMode.Start ? 0 : yMode == AnchorAxisMode.End ? 2 : 1;

            return (x, y) switch
            {
                (0, 0) => PixelPivotPreset.BottomLeft,
                (1, 0) => PixelPivotPreset.Bottom,
                (2, 0) => PixelPivotPreset.BottomRight,
                (0, 1) => PixelPivotPreset.Left,
                (1, 1) => PixelPivotPreset.Center,
                (2, 1) => PixelPivotPreset.Right,
                (0, 2) => PixelPivotPreset.TopLeft,
                (1, 2) => PixelPivotPreset.Top,
                (2, 2) => PixelPivotPreset.TopRight,
                _ => PixelPivotPreset.Center
            };
        }

        private static Vector2 GetPivotNormalized(PixelPivotPreset pivotPreset)
        {
            return pivotPreset switch
            {
                PixelPivotPreset.BottomLeft => new Vector2(0f, 0f),
                PixelPivotPreset.Bottom => new Vector2(0.5f, 0f),
                PixelPivotPreset.BottomRight => new Vector2(1f, 0f),
                PixelPivotPreset.Left => new Vector2(0f, 0.5f),
                PixelPivotPreset.Right => new Vector2(1f, 0.5f),
                PixelPivotPreset.TopLeft => new Vector2(0f, 1f),
                PixelPivotPreset.Top => new Vector2(0.5f, 1f),
                PixelPivotPreset.TopRight => new Vector2(1f, 1f),
                _ => new Vector2(0.5f, 0.5f)
            };
        }

        private static Vector2 GetAnchorRectPreviewPivot(Vector2 anchorMin, Vector2 anchorMax)
        {
            return new Vector2(
                Mathf.Abs(anchorMax.x - anchorMin.x) > 0.001f ? 0.5f : Mathf.Clamp01(anchorMin.x),
                Mathf.Abs(anchorMax.y - anchorMin.y) > 0.001f ? 0.5f : Mathf.Clamp01(anchorMin.y));
        }

        private static bool Approximately(Vector2 a, Vector2 b)
        {
            return (a - b).sqrMagnitude <= 0.000001f;
        }

        private static void DrawAnchorPresetCellBackground(Rect rect, bool selected)
        {
            var mouseOver = rect.Contains(Event.current.mousePosition);
            var color = selected
                ? new Color(0.24f, 0.42f, 0.56f, 1f)
                : mouseOver
                    ? new Color(0.36f, 0.36f, 0.36f, 1f)
                    : new Color(0.28f, 0.28f, 0.28f, 1f);

            EditorGUI.DrawRect(rect, color);
            DrawRectOutline(rect, new Color(0.12f, 0.12f, 0.12f, 1f));
        }

        private static void DrawAnchorPresetPreview(Rect rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            var content = new Rect(rect.x + 7f, rect.y + 7f, rect.width - 14f, rect.height - 14f);
            var parentRect = new Rect(content.x + 7f, content.y + 7f, content.width - 14f, content.height - 14f);
            var parentColor = EditorGUIUtility.isProSkin ? new Color(0.58f, 0.58f, 0.58f, 0.95f) : new Color(0.35f, 0.35f, 0.35f, 0.95f);
            var childColor = new Color(0.95f, 0.28f, 0.36f, 1f);
            var anchorColor = new Color(0.15f, 0.7f, 1f, 1f);
            var pivotColor = new Color(1f, 0.65f, 0.1f, 1f);

            anchorMin = Clamp01(anchorMin);
            anchorMax = Clamp01(anchorMax);
            pivot = Clamp01(pivot);

            DrawRectOutline(parentRect, parentColor);
            DrawAnchorGuides(parentRect, anchorMin, anchorMax, anchorColor);

            var childRect = GetAnchorPreviewChildRect(parentRect, anchorMin, anchorMax);
            DrawRectOutline(childRect, childColor);

            var pivotPoint = new Vector2(
                Mathf.Lerp(childRect.xMin, childRect.xMax, pivot.x),
                Mathf.Lerp(childRect.yMax, childRect.yMin, pivot.y));
            DrawPoint(pivotPoint, 2f, pivotColor);
        }

        private static Rect GetAnchorPreviewChildRect(Rect parentRect, Vector2 anchorMin, Vector2 anchorMax)
        {
            var minPoint = NormalizedToRectPoint(parentRect, anchorMin);
            var maxPoint = NormalizedToRectPoint(parentRect, anchorMax);
            var stretchX = Mathf.Abs(anchorMax.x - anchorMin.x) > 0.001f;
            var stretchY = Mathf.Abs(anchorMax.y - anchorMin.y) > 0.001f;
            var width = stretchX ? Mathf.Max(6f, maxPoint.x - minPoint.x) : Mathf.Min(14f, parentRect.width * 0.55f);
            var height = stretchY ? Mathf.Max(6f, minPoint.y - maxPoint.y) : Mathf.Min(14f, parentRect.height * 0.55f);
            var x = stretchX ? minPoint.x : Mathf.Clamp(minPoint.x - width * 0.5f, parentRect.xMin, parentRect.xMax - width);
            var y = stretchY ? maxPoint.y : Mathf.Clamp(minPoint.y - height * 0.5f, parentRect.yMin, parentRect.yMax - height);

            return new Rect(x, y, width, height);
        }

        private static void DrawAnchorGuides(Rect parentRect, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            var minPoint = NormalizedToRectPoint(parentRect, anchorMin);
            var maxPoint = NormalizedToRectPoint(parentRect, anchorMax);
            var stretchX = Mathf.Abs(anchorMax.x - anchorMin.x) > 0.001f;
            var stretchY = Mathf.Abs(anchorMax.y - anchorMin.y) > 0.001f;

            if (stretchX)
            {
                DrawLine(new Vector2(minPoint.x, parentRect.yMin), new Vector2(minPoint.x, parentRect.yMax), color);
                DrawLine(new Vector2(maxPoint.x, parentRect.yMin), new Vector2(maxPoint.x, parentRect.yMax), color);
            }

            if (stretchY)
            {
                DrawLine(new Vector2(parentRect.xMin, minPoint.y), new Vector2(parentRect.xMax, minPoint.y), color);
                DrawLine(new Vector2(parentRect.xMin, maxPoint.y), new Vector2(parentRect.xMax, maxPoint.y), color);
            }

            if (!stretchX && !stretchY)
            {
                DrawPoint(minPoint, 2f, color);
                return;
            }

            DrawPoint(minPoint, 1.5f, color);
            DrawPoint(maxPoint, 1.5f, color);
        }

        private static Vector2 NormalizedToRectPoint(Rect rect, Vector2 normalized)
        {
            return new Vector2(
                Mathf.Lerp(rect.xMin, rect.xMax, normalized.x),
                Mathf.Lerp(rect.yMax, rect.yMin, normalized.y));
        }

        private static Vector2 Clamp01(Vector2 value)
        {
            return new Vector2(Mathf.Clamp01(value.x), Mathf.Clamp01(value.y));
        }

        private static void DrawRectOutline(Rect rect, Color color)
        {
            DrawLine(new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMax, rect.yMin), color);
            DrawLine(new Vector2(rect.xMax, rect.yMin), new Vector2(rect.xMax, rect.yMax), color);
            DrawLine(new Vector2(rect.xMax, rect.yMax), new Vector2(rect.xMin, rect.yMax), color);
            DrawLine(new Vector2(rect.xMin, rect.yMax), new Vector2(rect.xMin, rect.yMin), color);
        }

        private static void DrawLine(Vector2 from, Vector2 to, Color color)
        {
            const float THICKNESS = 1f;
            var x = Mathf.Min(from.x, to.x);
            var y = Mathf.Min(from.y, to.y);
            var width = Mathf.Max(THICKNESS, Mathf.Abs(to.x - from.x));
            var height = Mathf.Max(THICKNESS, Mathf.Abs(to.y - from.y));

            EditorGUI.DrawRect(new Rect(x, y, width, height), color);
        }

        private static void DrawPoint(Vector2 point, float radius, Color color)
        {
            EditorGUI.DrawRect(new Rect(point.x - radius, point.y - radius, radius * 2f, radius * 2f), color);
        }

        private void DrawAnchorPicker()
        {
            EditorGUILayout.LabelField(new GUIContent("Anchor", "Reference point inside the camera frame or parent frame."));
            DrawPresetGrid(_anchorPreset, AnchorPresets);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(EditorGUIUtility.labelWidth);
                PixelObjectEditorGUI.DrawPresetButton(_anchorPreset, (int)PixelAnchorPreset.Custom, "Custom", "Use a custom normalized anchor.");
            }
        }

        private void DrawPivotPicker()
        {
            EditorGUILayout.LabelField(new GUIContent("Pivot", "Object point that should land on Position Px."));

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(EditorGUIUtility.labelWidth);
                PixelObjectEditorGUI.DrawPresetButton(_pivotPreset, (int)PixelPivotPreset.SpritePivot, "Sprite", "Use the sprite import pivot.");
                PixelObjectEditorGUI.DrawPresetButton(_pivotPreset, (int)PixelPivotPreset.Custom, "Custom", "Use a custom pivot in pixels.");
            }

            DrawPresetGrid(_pivotPreset, PivotPresets);
        }

        private static void DrawPresetGrid(SerializedProperty property, PresetButton[] presets)
        {
            for (var row = 0; row < 3; row++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUIUtility.labelWidth);

                    for (var column = 0; column < 3; column++)
                    {
                        var preset = presets[row * 3 + column];
                        PixelObjectEditorGUI.DrawPresetButton(property, preset.Value, preset.Label, preset.Tooltip);
                    }
                }
            }
        }

        private void OnSceneGUI()
        {
            if (DrawFrameOnlyRectHandles())
                return;

            SyncTargetTransformFromScene();
        }

        private bool DrawFrameOnlyRectHandles()
        {
            if (Application.isPlaying || Tools.current != Tool.Rect)
                return false;

            if (target is not PixelObject pixelObject || !pixelObject.IsFrameOnly)
                return false;

            if (!pixelObject.TryGetWorldFrameCorners(out var bl, out var br, out var tr, out var tl))
                return false;

            var frame = FrameRectHandleState.FromCorners(pixelObject, bl, br, tr, tl);
            if (!frame.IsValid)
                return false;

            Handles.color = new Color(0f, 0.9f, 1f, 0.95f);

            var changed = false;
            changed |= DrawFrameRectSurfaceDrag(pixelObject, frame);
            changed |= DrawFrameMoveHandle(pixelObject, frame);
            changed |= DrawFrameResizeHandle(pixelObject, frame, -1, -1);
            changed |= DrawFrameResizeHandle(pixelObject, frame, 0, -1);
            changed |= DrawFrameResizeHandle(pixelObject, frame, 1, -1);
            changed |= DrawFrameResizeHandle(pixelObject, frame, -1, 0);
            changed |= DrawFrameResizeHandle(pixelObject, frame, 1, 0);
            changed |= DrawFrameResizeHandle(pixelObject, frame, -1, 1);
            changed |= DrawFrameResizeHandle(pixelObject, frame, 0, 1);
            changed |= DrawFrameResizeHandle(pixelObject, frame, 1, 1);
            return changed;
        }

        private bool DrawFrameRectSurfaceDrag(PixelObject pixelObject, FrameRectHandleState frame)
        {
            var controlId = GUIUtility.GetControlID(FocusType.Passive);
            var currentEvent = Event.current;
            var eventType = currentEvent.GetTypeForControl(controlId);

            if (eventType == EventType.Layout)
            {
                if (IsMouseInsideFrame(currentEvent.mousePosition, frame) && !IsMouseNearFrameHandle(currentEvent.mousePosition, frame))
                    HandleUtility.AddControl(controlId, 2f);

                return false;
            }

            if (eventType == EventType.MouseDown && currentEvent.button == 0 && HandleUtility.nearestControl == controlId)
            {
                GUIUtility.hotControl = controlId;
                _lastFrameRectDragMousePosition = currentEvent.mousePosition;
                _frameRectDragAxis = 0;
                currentEvent.Use();
                return false;
            }

            if (eventType == EventType.MouseDrag && GUIUtility.hotControl == controlId)
            {
                if (TryGetFrameMouseDeltaPx(_lastFrameRectDragMousePosition, currentEvent.mousePosition, frame, out var deltaPx))
                {
                    var deltaX = Mathf.Round(deltaPx.x);
                    var deltaY = Mathf.Round(deltaPx.y);
                    ConstrainFrameRectDragDeltaForShift(ref deltaX, ref deltaY);

                    if (Mathf.Abs(deltaX) > 0.000001f || Mathf.Abs(deltaY) > 0.000001f)
                        ApplyFrameRect(pixelObject, frame, deltaX, frame.WidthPx + deltaX, deltaY, frame.HeightPx + deltaY, "Move Pixel Frame");
                }

                _lastFrameRectDragMousePosition = currentEvent.mousePosition;
                currentEvent.Use();
                return true;
            }

            if (eventType == EventType.MouseUp && GUIUtility.hotControl == controlId)
            {
                GUIUtility.hotControl = 0;
                _frameRectDragAxis = 0;
                currentEvent.Use();
                return false;
            }

            return false;
        }

        private bool DrawFrameMoveHandle(PixelObject pixelObject, FrameRectHandleState frame)
        {
            var center = frame.Point(frame.WidthPx * 0.5f, frame.HeightPx * 0.5f);
            var size = HandleUtility.GetHandleSize(center) * FRAME_RECT_HANDLE_SIZE;

            EditorGUI.BeginChangeCheck();
            var movedCenter = Handles.FreeMoveHandle(center, size, Vector3.zero, Handles.CircleHandleCap);
            if (!EditorGUI.EndChangeCheck())
                return false;

            var deltaPx = frame.WorldToFramePx(movedCenter) - new Vector2(frame.WidthPx * 0.5f, frame.HeightPx * 0.5f);
            var deltaX = Mathf.Round(deltaPx.x);
            var deltaY = Mathf.Round(deltaPx.y);
            ConstrainDeltaToDominantAxisForShift(ref deltaX, ref deltaY);

            if (Mathf.Abs(deltaX) <= 0.000001f && Mathf.Abs(deltaY) <= 0.000001f)
                return false;

            ApplyFrameRect(pixelObject, frame, deltaX, frame.WidthPx + deltaX, deltaY, frame.HeightPx + deltaY, "Move Pixel Frame");
            return true;
        }

        private static bool TryGetFrameMouseDeltaPx(Vector2 previousMouse, Vector2 currentMouse, FrameRectHandleState frame, out Vector2 deltaPx)
        {
            deltaPx = default;
            if (!TryProjectMouseToFramePlane(previousMouse, frame, out var previousWorld))
                return false;

            if (!TryProjectMouseToFramePlane(currentMouse, frame, out var currentWorld))
                return false;

            deltaPx = frame.WorldToFramePx(currentWorld) - frame.WorldToFramePx(previousWorld);
            return true;
        }

        private void ConstrainFrameRectDragDeltaForShift(ref float deltaX, ref float deltaY)
        {
            if (!IsShiftModifierActive())
            {
                _frameRectDragAxis = 0;
                return;
            }

            if (_frameRectDragAxis == 0)
            {
                if (Mathf.Abs(deltaX) <= 0.000001f && Mathf.Abs(deltaY) <= 0.000001f)
                    return;

                _frameRectDragAxis = Mathf.Abs(deltaX) >= Mathf.Abs(deltaY) ? 1 : 2;
            }

            if (_frameRectDragAxis == 1)
                deltaY = 0f;
            else
                deltaX = 0f;
        }

        private static void ConstrainDeltaToDominantAxisForShift(ref float deltaX, ref float deltaY)
        {
            if (!IsShiftModifierActive())
                return;

            if (Mathf.Abs(deltaX) >= Mathf.Abs(deltaY))
                deltaY = 0f;
            else
                deltaX = 0f;
        }

        private static bool IsMouseInsideFrame(Vector2 mousePosition, FrameRectHandleState frame)
        {
            if (!TryProjectMouseToFramePlane(mousePosition, frame, out var worldPoint))
                return false;

            var framePoint = frame.WorldToFramePx(worldPoint);
            return framePoint.x >= 0f
                && framePoint.x <= frame.WidthPx
                && framePoint.y >= 0f
                && framePoint.y <= frame.HeightPx;
        }

        private static bool TryProjectMouseToFramePlane(Vector2 mousePosition, FrameRectHandleState frame, out Vector3 worldPoint)
        {
            worldPoint = default;
            var normal = Vector3.Cross(frame.RightDirection, frame.UpDirection);
            if (normal.sqrMagnitude <= 0.000001f)
                return false;

            var ray = HandleUtility.GUIPointToWorldRay(mousePosition);
            var plane = new Plane(normal.normalized, frame.BottomLeft);
            if (!plane.Raycast(ray, out var enter))
                return false;

            worldPoint = ray.GetPoint(enter);
            return true;
        }

        private static bool IsMouseNearFrameHandle(Vector2 mousePosition, FrameRectHandleState frame)
        {
            const float MIN_DISTANCE_PX = 14f;
            var minDistanceSqr = MIN_DISTANCE_PX * MIN_DISTANCE_PX;

            return IsMouseNearFramePoint(mousePosition, frame.Point(0f, 0f), minDistanceSqr)
                || IsMouseNearFramePoint(mousePosition, frame.Point(frame.WidthPx * 0.5f, 0f), minDistanceSqr)
                || IsMouseNearFramePoint(mousePosition, frame.Point(frame.WidthPx, 0f), minDistanceSqr)
                || IsMouseNearFramePoint(mousePosition, frame.Point(0f, frame.HeightPx * 0.5f), minDistanceSqr)
                || IsMouseNearFramePoint(mousePosition, frame.Point(frame.WidthPx * 0.5f, frame.HeightPx * 0.5f), minDistanceSqr)
                || IsMouseNearFramePoint(mousePosition, frame.Point(frame.WidthPx, frame.HeightPx * 0.5f), minDistanceSqr)
                || IsMouseNearFramePoint(mousePosition, frame.Point(0f, frame.HeightPx), minDistanceSqr)
                || IsMouseNearFramePoint(mousePosition, frame.Point(frame.WidthPx * 0.5f, frame.HeightPx), minDistanceSqr)
                || IsMouseNearFramePoint(mousePosition, frame.Point(frame.WidthPx, frame.HeightPx), minDistanceSqr);
        }

        private static bool IsMouseNearFramePoint(Vector2 mousePosition, Vector3 worldPoint, float minDistanceSqr)
        {
            return (HandleUtility.WorldToGUIPoint(worldPoint) - mousePosition).sqrMagnitude <= minDistanceSqr;
        }

        private bool DrawFrameResizeHandle(PixelObject pixelObject, FrameRectHandleState frame, int xHandle, int yHandle)
        {
            var xPx = xHandle < 0 ? 0f : xHandle > 0 ? frame.WidthPx : frame.WidthPx * 0.5f;
            var yPx = yHandle < 0 ? 0f : yHandle > 0 ? frame.HeightPx : frame.HeightPx * 0.5f;
            var handlePosition = frame.Point(xPx, yPx);
            var size = HandleUtility.GetHandleSize(handlePosition) * FRAME_RECT_HANDLE_SIZE;

            EditorGUI.BeginChangeCheck();
            var movedPosition = Handles.FreeMoveHandle(handlePosition, size, Vector3.zero, Handles.RectangleHandleCap);
            if (!EditorGUI.EndChangeCheck())
                return false;

            var movedPx = frame.WorldToFramePx(movedPosition);
            var left = 0f;
            var right = frame.WidthPx;
            var bottom = 0f;
            var top = frame.HeightPx;

            if (xHandle < 0)
                left = Mathf.Min(Mathf.Round(movedPx.x), right - 1f);
            else if (xHandle > 0)
                right = Mathf.Max(Mathf.Round(movedPx.x), left + 1f);

            if (yHandle < 0)
                bottom = Mathf.Min(Mathf.Round(movedPx.y), top - 1f);
            else if (yHandle > 0)
                top = Mathf.Max(Mathf.Round(movedPx.y), bottom + 1f);

            if (IsShiftModifierActive() && xHandle != 0 && yHandle != 0)
                PreserveFrameAspect(frame, xHandle, yHandle, ref left, ref right, ref bottom, ref top);

            ApplyFrameRect(pixelObject, frame, left, right, bottom, top, "Resize Pixel Frame");
            return true;
        }

        private static void PreserveFrameAspect(FrameRectHandleState frame, int xHandle, int yHandle, ref float left, ref float right, ref float bottom, ref float top)
        {
            var aspect = frame.WidthPx / Mathf.Max(1f, frame.HeightPx);
            var width = Mathf.Max(1f, right - left);
            var height = Mathf.Max(1f, top - bottom);
            var widthChange = Mathf.Abs(width - frame.WidthPx) / Mathf.Max(1f, frame.WidthPx);
            var heightChange = Mathf.Abs(height - frame.HeightPx) / Mathf.Max(1f, frame.HeightPx);

            if (widthChange >= heightChange)
                height = Mathf.Max(1f, Mathf.Round(width / aspect));
            else
                width = Mathf.Max(1f, Mathf.Round(height * aspect));

            if (xHandle < 0)
                left = right - width;
            else
                right = left + width;

            if (yHandle < 0)
                bottom = top - height;
            else
                top = bottom + height;
        }

        private void ApplyFrameRect(PixelObject pixelObject, FrameRectHandleState frame, float leftPx, float rightPx, float bottomPx, float topPx, string undoName)
        {
            var newSize = new Vector2Int(
                Mathf.Max(1, Mathf.RoundToInt(rightPx - leftPx)),
                Mathf.Max(1, Mathf.RoundToInt(topPx - bottomPx)));
            var newBottomLeft = frame.Point(leftPx, bottomPx);
            var newTopRight = frame.Point(rightPx, topPx);

            Undo.RecordObject(pixelObject, undoName);
            Undo.RecordObject(pixelObject.transform, undoName);
            if (pixelObject.ManagedScaleTransform != pixelObject.transform)
                Undo.RecordObject(pixelObject.ManagedScaleTransform, undoName);

            if (pixelObject.UseAnchorRect)
            {
                pixelObject.SetAnchorRectFromWorldRect(newBottomLeft, newTopRight);
            }
            else
            {
                var currentSize = new Vector2Int(Mathf.RoundToInt(frame.WidthPx), Mathf.RoundToInt(frame.HeightPx));
                if (newSize != currentSize)
                    pixelObject.SetSizePx(newSize);

                if (pixelObject.TryGetWorldFrameCorners(out var currentBl, out _, out _, out _))
                    pixelObject.transform.position += newBottomLeft - currentBl;

                pixelObject.SyncPositionFromCurrentTransform();
            }

            RefreshDescendantPixelObjects(pixelObject, undoName);
            EditorUtility.SetDirty(pixelObject);
            CacheTargetTransform(pixelObject, pixelObject.GetEntityId());
            Repaint();
            SceneView.RepaintAll();
        }

        private void DrawAnchorPivotEditMode()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent("Anchor/Pivot", "How Anchor and Pivot changes affect Position (px)."));

                var rawMode = AnchorPivotRawEditMode;
                if (DrawModeButton(!rawMode, GetAnchorPivotKeepContent()))
                    AnchorPivotRawEditMode = false;

                if (DrawModeButton(rawMode, GetAnchorPivotRawContent()))
                    AnchorPivotRawEditMode = true;
            }
        }

        private static bool DrawModeButton(bool selected, GUIContent content)
        {
            var previousColor = GUI.backgroundColor;
            if (selected)
                GUI.backgroundColor = new Color(0.65f, 0.85f, 1f);

            var width = content.image == null ? 44f : 28f;
            var clicked = GUILayout.Button(content, EditorStyles.miniButton, GUILayout.Width(width), GUILayout.Height(22f));
            GUI.backgroundColor = previousColor;
            return clicked;
        }

        private static GUIContent GetAnchorPivotKeepContent()
        {
            const string TOOLTIP = "Keep the object in place when Anchor/Pivot changes. Position (px) is recalculated.";
            return GetIconContent("RectTransformBlueprint", "Keep", TOOLTIP);
        }

        private static GUIContent GetAnchorPivotRawContent()
        {
            const string TOOLTIP = "Keep Position (px) when Anchor/Pivot changes. The object can move in the scene.";
            return GetIconContent("RectTransformRaw", "Raw", TOOLTIP);
        }

        private static GUIContent GetIconContent(string iconName, string fallbackLabel, string tooltip)
        {
            var skinIconName = EditorGUIUtility.isProSkin ? $"d_{iconName}" : iconName;
            var iconContent = EditorGUIUtility.IconContent(skinIconName);
            if (iconContent != null && iconContent.image != null)
                return new GUIContent(iconContent.image, tooltip);

            iconContent = EditorGUIUtility.IconContent(iconName);
            return iconContent != null && iconContent.image != null
                ? new GUIContent(iconContent.image, tooltip)
                : new GUIContent(fallbackLabel, tooltip);
        }

        private void DrawSnapIndicator()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent("Pixel Snap", "Toggle pixel-grid snapping. Hold Alt while dragging to temporarily disable snapping to other Pixel Objects."));
                var selected = !_snapToPixelGrid.hasMultipleDifferentValues && _snapToPixelGrid.boolValue;
                var previousColor = GUI.backgroundColor;
                if (selected)
                    GUI.backgroundColor = new Color(0.65f, 0.85f, 1f);

                if (GUILayout.Button(GetSnapIconContent(), EditorStyles.miniButton, GUILayout.Width(28f), GUILayout.Height(22f)))
                    _snapToPixelGrid.boolValue = _snapToPixelGrid.hasMultipleDifferentValues || !_snapToPixelGrid.boolValue;

                GUI.backgroundColor = previousColor;
            }
        }

        private static GUIContent GetSnapIconContent()
        {
            var iconName = EditorGUIUtility.isProSkin ? "d_SceneViewSnap" : "SceneViewSnap";
            var iconContent = EditorGUIUtility.IconContent(iconName);
            var tooltip = "Toggle pixel-grid snapping. Hold Alt while dragging to temporarily disable snapping to other Pixel Objects.";
            return iconContent != null && iconContent.image != null
                ? new GUIContent(iconContent.image, tooltip)
                : new GUIContent("Snap", tooltip);
        }

        private void RefreshTargets()
        {
            foreach (var targetObject in targets)
            {
                if (targetObject is not PixelObject pixelObject)
                    continue;

                pixelObject.SetPosition(pixelObject.GetAnchoredPosition());
                EditorUtility.SetDirty(pixelObject);
            }
        }

        private void RefreshTargetsKeepingAnchorPivotScenePosition(AnchorPivotSnapshot[] snapshots)
        {
            foreach (var snapshot in snapshots)
            {
                var pixelObject = snapshot.PixelObject;
                if (pixelObject == null)
                    continue;

                Undo.RecordObject(pixelObject, "Change Pixel Object Anchor/Pivot");
                Undo.RecordObject(pixelObject.transform, "Change Pixel Object Anchor/Pivot");

                if (snapshot.HasFrame && pixelObject.TryGetWorldFrameCorners(out var bl, out _, out _, out _))
                    pixelObject.transform.position += snapshot.BottomLeft - bl;
                else
                    pixelObject.transform.position = snapshot.TransformPosition;

                pixelObject.SyncPositionFromCurrentTransform();
                EditorUtility.SetDirty(pixelObject);
            }
        }

        private AnchorPivotSnapshot[] CaptureAnchorPivotSnapshots()
        {
            var snapshots = new List<AnchorPivotSnapshot>();
            foreach (var targetObject in targets)
            {
                if (targetObject is PixelObject pixelObject)
                    snapshots.Add(AnchorPivotSnapshot.Capture(pixelObject));
            }

            return snapshots.ToArray();
        }

        private void CacheTargetTransforms()
        {
            foreach (var targetObject in targets)
            {
                if (targetObject is not PixelObject pixelObject)
                    continue;

                CacheTargetTransform(pixelObject, pixelObject.GetEntityId());
            }
        }

        private void SyncTargetTransformFromScene()
        {
            if (Application.isPlaying)
                return;

            if (target is not PixelObject pixelObject)
                return;

            var instanceId = pixelObject.GetEntityId();
            var currentPosition = pixelObject.transform.position;
            var currentScale = pixelObject.ManagedScaleTransform.localScale;

            var hasPreviousPosition = _lastTransformPositions.TryGetValue(instanceId, out var previousPosition);
            var hasPreviousScale = _lastTransformScales.TryGetValue(instanceId, out var previousScale);

            if (!hasPreviousPosition || !hasPreviousScale)
            {
                CacheTargetTransform(pixelObject, instanceId);
                return;
            }

            var bypassPixelObjectSnap = IsAltModifierActive();
            var positionChanged = (currentPosition - previousPosition).sqrMagnitude > TRANSFORM_CHANGE_SQR_EPSILON;
            var scaleChanged = (currentScale - previousScale).sqrMagnitude > TRANSFORM_CHANGE_SQR_EPSILON;

            if (!positionChanged && !scaleChanged)
            {
                if (pixelObject.SnapToPixelGrid)
                    SnapStoredPositionIfNeeded(pixelObject, instanceId);

                return;
            }

            var undoName = scaleChanged ? "Resize Pixel Object" : "Move Pixel Object";
            Undo.RecordObject(pixelObject, undoName);
            Undo.RecordObject(pixelObject.transform, undoName);
            if (pixelObject.ManagedScaleTransform != pixelObject.transform)
                Undo.RecordObject(pixelObject.ManagedScaleTransform, undoName);

            if (scaleChanged)
                pixelObject.SyncSizeFromCurrentTransform();

            if (positionChanged)
            {
                pixelObject.SyncPositionFromCurrentTransform();

                if (!bypassPixelObjectSnap)
                    SnapToNearbyPixelObjects(pixelObject);
            }

            if (positionChanged || scaleChanged)
                RefreshDescendantPixelObjects(pixelObject, undoName);

            EditorUtility.SetDirty(pixelObject);
            CacheTargetTransform(pixelObject, instanceId);
            Repaint();
        }

        private void RefreshDescendantPixelObjects(PixelObject root, string undoName)
        {
            if (root == null)
                return;

            RefreshDescendantPixelObjects(root.transform, undoName);
        }

        private void RefreshDescendantPixelObjects(Transform parent, string undoName)
        {
            foreach (Transform child in parent)
            {
                if (child.TryGetComponent(out PixelObject childPixelObject) && !IsSelectedForUnityTransformTool(child.gameObject))
                {
                    var instanceId = childPixelObject.GetEntityId();

                    Undo.RecordObject(childPixelObject, undoName);
                    Undo.RecordObject(childPixelObject.transform, undoName);
                    if (childPixelObject.ManagedScaleTransform != childPixelObject.transform)
                        Undo.RecordObject(childPixelObject.ManagedScaleTransform, undoName);

                    childPixelObject.RefreshNow();
                    EditorUtility.SetDirty(childPixelObject);
                }

                RefreshDescendantPixelObjects(child, undoName);
            }
        }

        private static bool IsSelectedForUnityTransformTool(GameObject gameObject)
        {
            if (Tools.current != Tool.Move && Tools.current != Tool.Rect && Tools.current != Tool.Transform)
                return false;

            return Selection.Contains(gameObject);
        }

        private void CacheTargetTransform(PixelObject pixelObject, EntityId instanceId)
        {
            _lastTransformPositions[instanceId] = pixelObject.transform.position;
            _lastTransformScales[instanceId] = pixelObject.ManagedScaleTransform.localScale;
        }

        private static bool IsAltModifierActive()
        {
            return Event.current != null && Event.current.alt;
        }

        private static bool IsShiftModifierActive()
        {
            return Event.current != null && Event.current.shift;
        }

        private void SnapStoredPositionIfNeeded(PixelObject pixelObject, EntityId instanceId)
        {
            var position = pixelObject.GetAnchoredPosition();
            if (!IsFractional(position))
                return;

            Undo.RecordObject(pixelObject, "Snap Pixel Object");
            pixelObject.SetPosition(position);
            EditorUtility.SetDirty(pixelObject);
            CacheTargetTransform(pixelObject, instanceId);
            Repaint();
        }

        private static bool IsFractional(Vector2 position)
        {
            var rounded = new Vector2(Mathf.Round(position.x), Mathf.Round(position.y));
            return (position - rounded).sqrMagnitude > 0.000001f;
        }

        private static void SnapToNearbyPixelObjects(PixelObject pixelObject)
        {
            if (!TryFindBestSnapDelta(pixelObject, out var deltaPx))
                return;

            if (deltaPx.sqrMagnitude <= 0.000001f)
                return;

            pixelObject.AddAnchoredPixels(deltaPx);
            pixelObject.NormalizePositionAfterSnap();
        }

        private static bool TryFindBestSnapDelta(PixelObject pixelObject, out Vector2 deltaPx)
        {
            deltaPx = Vector2.zero;

            if (!pixelObject.TryGetWorldFrameCorners(out var bl, out var br, out var tr, out var tl))
                return false;

            var selectedPoints = FrameSnapPoints.FromCorners(pixelObject, bl, br, tr, tl);
            var hasX = false;
            var hasY = false;
            var bestX = 0f;
            var bestY = 0f;
            var candidates = Object.FindObjectsByType<PixelObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            foreach (var candidate in candidates)
            {
                if (candidate == null || candidate == pixelObject || candidate.gameObject.scene != pixelObject.gameObject.scene)
                    continue;

                if (!candidate.TryGetWorldFrameCorners(out var candidateBl, out var candidateBr, out var candidateTr, out var candidateTl))
                    continue;

                var candidatePoints = FrameSnapPoints.FromCorners(pixelObject, candidateBl, candidateBr, candidateTr, candidateTl);

                if (CanSnapX(selectedPoints, candidatePoints))
                {
                    EvaluateX(pixelObject, selectedPoints.Left, candidatePoints.Left, ref bestX, ref hasX);
                    EvaluateX(pixelObject, selectedPoints.Left, candidatePoints.Center, ref bestX, ref hasX);
                    EvaluateX(pixelObject, selectedPoints.Left, candidatePoints.Right, ref bestX, ref hasX);
                    EvaluateX(pixelObject, selectedPoints.Center, candidatePoints.Left, ref bestX, ref hasX);
                    EvaluateX(pixelObject, selectedPoints.Center, candidatePoints.Center, ref bestX, ref hasX);
                    EvaluateX(pixelObject, selectedPoints.Center, candidatePoints.Right, ref bestX, ref hasX);
                    EvaluateX(pixelObject, selectedPoints.Right, candidatePoints.Left, ref bestX, ref hasX);
                    EvaluateX(pixelObject, selectedPoints.Right, candidatePoints.Center, ref bestX, ref hasX);
                    EvaluateX(pixelObject, selectedPoints.Right, candidatePoints.Right, ref bestX, ref hasX);
                }

                if (CanSnapY(selectedPoints, candidatePoints))
                {
                    EvaluateY(pixelObject, selectedPoints.Bottom, candidatePoints.Bottom, ref bestY, ref hasY);
                    EvaluateY(pixelObject, selectedPoints.Bottom, candidatePoints.Center, ref bestY, ref hasY);
                    EvaluateY(pixelObject, selectedPoints.Bottom, candidatePoints.Top, ref bestY, ref hasY);
                    EvaluateY(pixelObject, selectedPoints.Center, candidatePoints.Bottom, ref bestY, ref hasY);
                    EvaluateY(pixelObject, selectedPoints.Center, candidatePoints.Center, ref bestY, ref hasY);
                    EvaluateY(pixelObject, selectedPoints.Center, candidatePoints.Top, ref bestY, ref hasY);
                    EvaluateY(pixelObject, selectedPoints.Top, candidatePoints.Bottom, ref bestY, ref hasY);
                    EvaluateY(pixelObject, selectedPoints.Top, candidatePoints.Center, ref bestY, ref hasY);
                    EvaluateY(pixelObject, selectedPoints.Top, candidatePoints.Top, ref bestY, ref hasY);
                }
            }

            if (!hasX && !hasY)
                return false;

            deltaPx = new Vector2(hasX ? bestX : 0f, hasY ? bestY : 0f);
            return true;
        }

        private static void EvaluateX(PixelObject pixelObject, Vector3 selectedPoint, Vector3 candidatePoint, ref float bestX, ref bool hasX)
        {
            var deltaX = pixelObject.WorldDeltaToPixelDelta(candidatePoint - selectedPoint).x;
            TrySetBestDelta(deltaX, ref bestX, ref hasX);
        }

        private static void EvaluateY(PixelObject pixelObject, Vector3 selectedPoint, Vector3 candidatePoint, ref float bestY, ref bool hasY)
        {
            var deltaY = pixelObject.WorldDeltaToPixelDelta(candidatePoint - selectedPoint).y;
            TrySetBestDelta(deltaY, ref bestY, ref hasY);
        }

        private static void TrySetBestDelta(float value, ref float best, ref bool hasValue)
        {
            var absoluteValue = Mathf.Abs(value);
            if (absoluteValue > SMART_SNAP_THRESHOLD_PX)
                return;

            if (absoluteValue <= 0.000001f)
                return;

            if (hasValue && absoluteValue >= Mathf.Abs(best))
                return;

            best = value;
            hasValue = true;
        }

        private static bool CanSnapX(FrameSnapPoints selectedPoints, FrameSnapPoints candidatePoints)
        {
            return GetRangeGap(selectedPoints.MinY, selectedPoints.MaxY, candidatePoints.MinY, candidatePoints.MaxY) <= SMART_SNAP_THRESHOLD_PX;
        }

        private static bool CanSnapY(FrameSnapPoints selectedPoints, FrameSnapPoints candidatePoints)
        {
            return GetRangeGap(selectedPoints.MinX, selectedPoints.MaxX, candidatePoints.MinX, candidatePoints.MaxX) <= SMART_SNAP_THRESHOLD_PX;
        }

        private static float GetRangeGap(float minA, float maxA, float minB, float maxB)
        {
            if (maxA < minB)
                return minB - maxA;

            if (maxB < minA)
                return minA - maxB;

            return 0f;
        }

        private class AnchorRectPresetPopup : PopupWindowContent
        {
            private readonly PixelObjectEditor _owner;

            public AnchorRectPresetPopup(PixelObjectEditor owner)
            {
                _owner = owner;
            }

            public override Vector2 GetWindowSize()
            {
                return new Vector2(260f, 250f);
            }

            public override void OnGUI(Rect rect)
            {
                _owner.DrawAnchorRectPresetPopupGUI(editorWindow);
            }
        }

        private readonly struct FrameSnapPoints
        {
            public readonly Vector3 Left;
            public readonly Vector3 Center;
            public readonly Vector3 Right;
            public readonly Vector3 Bottom;
            public readonly Vector3 Top;
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinY;
            public readonly float MaxY;

            private FrameSnapPoints(Vector3 left, Vector3 center, Vector3 right, Vector3 bottom, Vector3 top, float minX, float maxX, float minY, float maxY)
            {
                Left = left;
                Center = center;
                Right = right;
                Bottom = bottom;
                Top = top;
                MinX = minX;
                MaxX = maxX;
                MinY = minY;
                MaxY = maxY;
            }

            public static FrameSnapPoints FromCorners(PixelObject pixelObject, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl)
            {
                var center = (bl + br + tr + tl) * 0.25f;
                var blPx = pixelObject.WorldDeltaToPixelDelta(bl);
                var brPx = pixelObject.WorldDeltaToPixelDelta(br);
                var trPx = pixelObject.WorldDeltaToPixelDelta(tr);
                var tlPx = pixelObject.WorldDeltaToPixelDelta(tl);
                var minX = Mathf.Min(Mathf.Min(blPx.x, brPx.x), Mathf.Min(trPx.x, tlPx.x));
                var maxX = Mathf.Max(Mathf.Max(blPx.x, brPx.x), Mathf.Max(trPx.x, tlPx.x));
                var minY = Mathf.Min(Mathf.Min(blPx.y, brPx.y), Mathf.Min(trPx.y, tlPx.y));
                var maxY = Mathf.Max(Mathf.Max(blPx.y, brPx.y), Mathf.Max(trPx.y, tlPx.y));

                return new FrameSnapPoints(
                    (bl + tl) * 0.5f,
                    center,
                    (br + tr) * 0.5f,
                    (bl + br) * 0.5f,
                    (tl + tr) * 0.5f,
                    minX,
                    maxX,
                minY,
                maxY);
            }
        }

        private readonly struct FrameRectHandleState
        {
            public readonly bool IsValid;
            public readonly Vector3 BottomLeft;
            public readonly Vector3 RightDirection;
            public readonly Vector3 UpDirection;
            public readonly float WidthPx;
            public readonly float HeightPx;
            public readonly float AssetsPPU;

            private FrameRectHandleState(
                bool isValid,
                Vector3 bottomLeft,
                Vector3 rightDirection,
                Vector3 upDirection,
                float widthPx,
                float heightPx,
                float assetsPPU)
            {
                IsValid = isValid;
                BottomLeft = bottomLeft;
                RightDirection = rightDirection;
                UpDirection = upDirection;
                WidthPx = widthPx;
                HeightPx = heightPx;
                AssetsPPU = assetsPPU;
            }

            public Vector3 Point(float xPx, float yPx)
            {
                return BottomLeft + RightDirection * (xPx / AssetsPPU) + UpDirection * (yPx / AssetsPPU);
            }

            public Vector2 WorldToFramePx(Vector3 point)
            {
                var delta = point - BottomLeft;
                return new Vector2(
                    Vector3.Dot(delta, RightDirection) * AssetsPPU,
                    Vector3.Dot(delta, UpDirection) * AssetsPPU);
            }

            public static FrameRectHandleState FromCorners(PixelObject pixelObject, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl)
            {
                var right = br - bl;
                var up = tl - bl;
                if (right.sqrMagnitude <= 0.000001f || up.sqrMagnitude <= 0.000001f)
                    return default;

                var ppu = Mathf.Max(1, pixelObject.GetAssetsPPU());
                return new FrameRectHandleState(
                    true,
                    bl,
                    right.normalized,
                    up.normalized,
                    Vector3.Distance(bl, br) * ppu,
                    Vector3.Distance(bl, tl) * ppu,
                    ppu);
            }
        }

        private readonly struct AnchorPivotSnapshot
        {
            public readonly PixelObject PixelObject;
            public readonly Vector3 TransformPosition;
            public readonly bool HasFrame;
            public readonly Vector3 BottomLeft;

            private AnchorPivotSnapshot(PixelObject pixelObject, Vector3 transformPosition, bool hasFrame, Vector3 bottomLeft)
            {
                PixelObject = pixelObject;
                TransformPosition = transformPosition;
                HasFrame = hasFrame;
                BottomLeft = bottomLeft;
            }

            public static AnchorPivotSnapshot Capture(PixelObject pixelObject)
            {
                var hasFrame = pixelObject.TryGetWorldFrameCorners(out var bl, out _, out _, out _);
                return new AnchorPivotSnapshot(pixelObject, pixelObject.transform.position, hasFrame, bl);
            }
        }

        private readonly struct AnchorRectSnapshot
        {
            public readonly PixelObject PixelObject;
            public readonly bool HasFrame;
            public readonly Vector3 BottomLeft;
            public readonly Vector3 TopRight;

            public AnchorRectSnapshot(PixelObject pixelObject, bool hasFrame, Vector3 bottomLeft, Vector3 topRight)
            {
                PixelObject = pixelObject;
                HasFrame = hasFrame;
                BottomLeft = bottomLeft;
                TopRight = topRight;
            }
        }

        private readonly struct PresetButton
        {
            public readonly string Label;
            public readonly string Tooltip;
            public readonly int Value;

            public PresetButton(string label, string tooltip, int value)
            {
                Label = label;
                Tooltip = tooltip;
                Value = value;
            }
        }
    }
}
