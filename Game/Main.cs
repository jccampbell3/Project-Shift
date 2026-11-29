using Godot;
using Shift.Core;

public partial class Main : Node2D
{
    public override void _Ready()
    {
        // Calling into Shift.Core proves the Game -> Core reference works at runtime.
        int clamped = HealthMath.Clamp(150, 100);
        GD.Print($"Project Shift is running. Core check: HealthMath.Clamp(150, 100) = {clamped}");
    }
}
