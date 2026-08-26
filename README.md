# DingoPixelObjects

Standalone pixel-object helpers for Unity projects that use `PixelPerfectCamera`.

## Runtime

- `Pixel Object` positions objects in reference pixels, supports anchors, pivots, sprite/frame sizing, parent-relative frames, and pixel-perfect rounding.
- `PixelPerfectCameraBinder` assigns one camera to all child objects that implement `IPixelPerfectCameraDepend`.
- Runtime camera wiring is explicit: assign a camera with `PixelPerfectCamera` directly, through a composition-root provider, or through `PixelPerfectCameraBinder`. Runtime code does not search for `Camera.main` or scene objects.

## Editor

- `Pixel Object` has a custom inspector with Camera, Update, Object Source, Pixel Layout, and Size/Frame sections.
- `PixelPerfectCameraBinder` has a custom inspector that shows the effective camera and bindable children count.
- Create sprite-backed objects through `GameObject > Dingo > Pixel Objects > Pixel Object`, frame-only parent/layout objects through `Pixel Frame`, or camera binders through `Camera Binder`.
- Creation-menu camera lookup is editor-only convenience; saved runtime objects still keep an explicit camera reference or require an explicit binder/provider.
- Select a `Pixel Object` to see its pixel frame gizmo.
- Move selected pixel objects with Unity's standard Rect Tool or Move Tool; `Position (px)` syncs from the transform and snaps back to the pixel grid.
- Resize selected pixel objects with Unity's standard Rect Tool; `Resize Sprite To Pixels` is enabled automatically and the new pixel size is saved.
- When a pixel object is selected, other pixel objects draw faded frame outlines. Rect/Move Tool drags snap to the pixel grid and lightly snap nearby frame edges/centers to other pixel objects.
- The magnet button toggles pixel-grid snapping. Snapping to other Pixel Objects stays active with the magnet on or off. Hold `Alt` while dragging to temporarily disable snapping to other Pixel Objects.
- The Anchor/Pivot mode buttons mirror RectTransform editing: Keep recalculates `Position (px)` and keeps the object in place, Raw keeps `Position (px)` and allows the object to move.
