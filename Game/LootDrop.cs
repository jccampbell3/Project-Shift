using Godot;

/// <summary>
/// A placeholder item left behind when an enemy dies. It bobs in place and disappears
/// when the player touches it. The inventory (#11) and loot table (#16) will decide
/// what drops and where picked-up items go; for now it only reports the pickup.
/// </summary>
public partial class LootDrop : Area2D
{
    private const float BobHeight = 3f;
    private const float BobSpeed = 4f;

    /// <summary>What this drop is. Shown in the pickup message.</summary>
    [Export] public string ItemName { get; set; } = "Coin";

    /// <summary>How many of the item this drop holds.</summary>
    [Export] public int Amount { get; set; } = 1;

    private Node2D _visual = null!;
    private float _time;
    private bool _collected;

    public override void _Ready()
    {
        _visual = GetNode<Node2D>("Visual");
        BodyEntered += OnBodyEntered;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        _visual.Position = new Vector2(0, Mathf.Sin(_time * BobSpeed) * BobHeight);
    }

    private void OnBodyEntered(Node2D body)
    {
        if (_collected || body is not Player)
        {
            return;
        }

        _collected = true;
        GD.Print($"Picked up {Amount} {ItemName}");
        QueueFree();
    }
}
