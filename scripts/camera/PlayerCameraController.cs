using Godot;
using towerdefensegame.scripts.player;

namespace towerdefensegame.scripts.camera;

public partial class PlayerCameraController : Camera2D
{
	[Export] public float ZoomSpeed { get; set; } = 0.1f;
	[Export] public float MinZoom { get; set; } = 0.5f;
	[Export] public float MaxZoom { get; set; } = 4.0f;
	// 1.5 keeps sprites, drawn at 2x, on whole screen pixels.
	[Export] public float StartZoom { get; set; } = 1.5f;
	[Export] public float SmoothSpeed { get; set; } = 5.0f;
	[Export] public bool UseSmoothing { get; set; }
	[Export] public bool SnapZoom { get; set; } = true;
	
	private Node2D _player;
	/// <summary>Zoom while the overworld is the small inset, wide enough to see a hunter coming.</summary>
	[Export] public float InsetZoom { get; set; } = 0.4f;

	private bool _isInset;
	private float _mainZoom;
	private float _targetZoom;

	public override void _Ready()
	{
		Zoom = Vector2.One * StartZoom;
		_targetZoom = Zoom.X;
	}

	public override void _Process(double delta)
	{
		if (UseSmoothing)
		{
			if (_player != null)
				GlobalPosition = GlobalPosition.Lerp(_player.GlobalPosition, SmoothSpeed * (float)delta);

			float currentZoom = Mathf.Lerp(Zoom.X, _targetZoom, SmoothSpeed * (float)delta);
			Zoom = new Vector2(currentZoom, currentZoom);
		}
		else
		{
			if (_player != null)
				GlobalPosition = _player.GlobalPosition;
			Zoom = new Vector2(_targetZoom, _targetZoom);
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } mb)
		{
			float dir = mb.ButtonIndex == MouseButton.WheelUp ? 1f : -1f;
			ApplyZoomStep(dir);
			GetViewport().SetInputAsHandled();
		}
	}

	/// <summary>Zoom by direction: +1 = zoom in, -1 = zoom out.</summary>
	public void ApplyZoomStep(float direction)
	{
		if (SnapZoom)
			_targetZoom *= direction > 0 ? 2f : 0.5f;
		else
			_targetZoom += direction * ZoomSpeed;

		_targetZoom = Mathf.Clamp(_targetZoom, _isInset ? InsetZoom : MinZoom, MaxZoom);
	}

	/// <summary>Zoom out while this is the inset, and back in when it fills the screen again.</summary>
	public void SetInset(bool inset)
	{
		if (inset == _isInset) return;
		_isInset = inset;
		if (inset) (_mainZoom, _targetZoom) = (_targetZoom, InsetZoom);
		else _targetZoom = _mainZoom;
	}

	/// <summary>Called via the PlayerSpawner.PlayerSpawned signal.</summary>
	public void OnPlayerSpawned(PlayerController player) => _player = player;
}
