using Godot;

namespace towerdefensegame.scripts.camera;

/// <summary>
/// Free-pan camera for the pocket dimension.
/// WASD / arrow keys to pan, scroll wheel to zoom.
/// InputEnabled is toggled by WorldManager — when false (mini viewport) the
/// camera ignores all keyboard input so only the active world moves.
/// </summary>
public partial class PocketCameraController : Camera2D
{
    [Export] public float ZoomSpeed { get; set; } = 0.1f;
    [Export] public float MinZoom { get; set; } = 0.5f;
    [Export] public float MaxZoom { get; set; } = 4.0f;
    [Export] public bool UseSmoothing { get; set; }
    [Export] public bool SnapZoom { get; set; } = true;
    [Export] public float EdgeScrollMargin { get; set; } = 48f;
    [Export] public float EdgeScrollSpeed { get; set; } = 1200f;

    public bool InputEnabled { get; set; } = true;

    /// <summary>
    /// Gates <see cref="ApplyEdgeScroll"/>. When toggled from false → true the
    /// edge scroll won't actually engage until the mouse has been observed
    /// outside the margin region at least once — so re-enabling while the
    /// cursor already sits in an edge zone doesn't immediately fling the camera.
    /// </summary>
    public bool EdgeScrollEnabled
    {
        get => _edgeScrollEnabled;
        set
        {
            if (value && !_edgeScrollEnabled) _edgeScrollArmed = false;
            _edgeScrollEnabled = value;
        }
    }

    /// <summary>World rectangle shown while this is the small inset: the whole pocket.</summary>
    [Export] public Rect2 InsetView { get; set; } = new(0, 0, 2048, 2048);

    private bool _isInset;
    private float _insetZoom;
    private Vector2 _mainPosition;
    private float _mainZoom;

    private bool _edgeScrollEnabled;
    private bool _edgeScrollArmed;
    private float _targetZoom;
    private bool _isDragging;
    private Vector2 _lastMousePos;

    // Before _Ready: the world manager lays the views out while the scene is still starting.
    public override void _EnterTree()
    {
        _targetZoom = Zoom.X;
    }

    public override void _Process(double delta)
    {
        if (UseSmoothing)
        {
            float currentZoom = Mathf.Lerp(Zoom.X, _targetZoom, 10f * (float)delta);
            Zoom = new Vector2(currentZoom, currentZoom);
        }
        else
        {
            Zoom = new Vector2(_targetZoom, _targetZoom);
        }

        if (InputEnabled && EdgeScrollEnabled && !_isDragging)
            ApplyEdgeScroll((float)delta);
    }

    private void ApplyEdgeScroll(float delta)
    {
        Viewport vp = GetViewport();
        Vector2 mousePos = vp.GetMousePosition();
        Vector2 size = vp.GetVisibleRect().Size;

        // Ignore if mouse is outside the viewport (e.g. window unfocused).
        if (mousePos.X < 0 || mousePos.Y < 0 || mousePos.X > size.X || mousePos.Y > size.Y)
            return;

        Vector2 dir = Vector2.Zero;
        if (mousePos.X < EdgeScrollMargin)          dir.X = -1f;
        else if (mousePos.X > size.X - EdgeScrollMargin) dir.X =  1f;
        if (mousePos.Y < EdgeScrollMargin)          dir.Y = -1f;
        else if (mousePos.Y > size.Y - EdgeScrollMargin) dir.Y =  1f;

        // Arm gate: require the cursor to be outside the edge zone before the
        // first scroll fires after EdgeScrollEnabled flips on.
        if (!_edgeScrollArmed)
        {
            if (dir == Vector2.Zero) _edgeScrollArmed = true;
            return;
        }

        if (dir != Vector2.Zero)
            ApplyPan(dir * EdgeScrollSpeed * delta);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!InputEnabled) return;
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } mb:
                _isDragging = mb.Pressed;
                _lastMousePos = mb.Position;
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseMotion motion when _isDragging:
                ApplyPan(-(motion.Position - _lastMousePos));
                _lastMousePos = motion.Position;
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } mb:
                ApplyZoomStep(mb.ButtonIndex == MouseButton.WheelUp ? 1f : -1f);
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    /// <summary>Zoom by direction: +1 = zoom in, -1 = zoom out.</summary>
    public void ApplyZoomStep(float direction)
    {
        if (SnapZoom)
            _targetZoom *= direction > 0 ? 2f : 0.5f;
        else
            _targetZoom += direction * ZoomSpeed;
        
        _targetZoom = Mathf.Clamp(_targetZoom, _isInset ? _insetZoom : MinZoom, MaxZoom);
    }

    /// <summary>
    /// Show the whole pocket while it is the inset, <paramref name="size"/> pixels across, and go
    /// back to where the player was looking when it fills the screen again.
    /// </summary>
    public void SetInset(bool inset, Vector2 size)
    {
        if (inset)
        {
            if (!_isInset) (_mainPosition, _mainZoom) = (Position, _targetZoom);
            _insetZoom = Mathf.Min(size.X / InsetView.Size.X, size.Y / InsetView.Size.Y);
            Position = InsetView.GetCenter();
            _targetZoom = _insetZoom;
        }
        else if (_isInset)
        {
            (Position, _targetZoom) = (_mainPosition, _mainZoom);
        }
        _isInset = inset;
        Zoom = Vector2.One * _targetZoom;
    }

    /// <summary>
    /// Called by WorldManager when click-dragging over the mini viewport.
    /// screenDelta is in screen pixels; converted to world units using current zoom.
    /// </summary>
    public void ApplyPan(Vector2 screenDelta)
    {
        Position += screenDelta / Zoom.X;
    }
}
