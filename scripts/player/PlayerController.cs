using Godot;

namespace towerdefensegame.scripts.player;

public partial class PlayerController : CharacterBody2D
{
	[Export] public float MoveSpeed { get; set; } = 400.0f;

	/// <summary>
	/// When false, player movement input is ignored.
	/// Set by WorldManager to prevent the mini-viewport player from moving.
	/// </summary>
	/// <summary>Space throws the player this fast in the direction they are already moving.</summary>
	[ExportGroup("Dash")]
	[Export] public float DashSpeed { get; set; } = 900.0f;
	[Export] public double DashDuration { get; set; } = 0.16;
	[Export] public double DashCooldown { get; set; } = 1.4;

	public bool InputEnabled { get; set; } = true;

	/// <summary>Enemies cannot catch the player mid-dash.</summary>
	public bool IsDashing => _dashLeft > 0;

	private double _dashCooldown;
	private double _dashLeft;
	private Vector2 _dashDirection;

	public override void _PhysicsProcess(double delta)
	{
		if (!InputEnabled)
		{
			Velocity = Vector2.Zero;
			return;
		}

		Vector2 moveDirection = Vector2.Zero;

		if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up))
			moveDirection.Y -= 1;
		if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down))
			moveDirection.Y += 1;
		if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left))
			moveDirection.X -= 1;
		if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right))
			moveDirection.X += 1;

		moveDirection = moveDirection.Normalized();
		_dashCooldown -= delta;
		_dashLeft -= delta;

		if (Input.IsKeyPressed(Key.Space) && _dashCooldown <= 0 && moveDirection != Vector2.Zero)
		{
			_dashCooldown = DashCooldown;
			_dashLeft = DashDuration;
			_dashDirection = moveDirection;
		}

		Velocity = IsDashing ? _dashDirection * DashSpeed : moveDirection * MoveSpeed;

		MoveAndSlide();
	}
}
