using System;
using Godot;
using Shift.Core;

/// <summary>
/// Small builders shared by the main menu and the pause menu: a centred window, a menu button, and the
/// controls screen made from <see cref="ControlsList"/> (the same list the README table is checked against).
/// </summary>
public static class MenuUi
{
    /// <summary>The gold used for titles and key names.</summary>
    public static readonly Color Gold = new(1f, 0.85f, 0.4f);

    /// <summary>A window centred on the screen, with a padded vertical layout inside. Returns the layout.</summary>
    public static VBoxContainer CenteredWindow(Node parent, Vector2 minSize, out PanelContainer window)
    {
        window = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            GrowHorizontal = Control.GrowDirection.Both,
            GrowVertical = Control.GrowDirection.Both,
            CustomMinimumSize = minSize,
        };
        parent.AddChild(window);

        var margin = new MarginContainer();
        foreach (string side in new[] { "left", "top", "right", "bottom" })
        {
            margin.AddThemeConstantOverride($"margin_{side}", 20);
        }

        window.AddChild(margin);

        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 12);
        margin.AddChild(layout);
        return layout;
    }

    /// <summary>A title line in gold.</summary>
    public static Label Title(string text, int fontSize = 28)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", Gold);
        return label;
    }

    /// <summary>A faint line of help text.</summary>
    public static Label Hint(string text) => new()
    {
        Text = text,
        HorizontalAlignment = HorizontalAlignment.Center,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        Modulate = new Color(1, 1, 1, 0.65f),
    };

    /// <summary>A wide menu button.</summary>
    public static Button Button(string text, Action onPressed, string? name = null)
    {
        var button = new Button
        {
            Text = text,
            Name = name ?? text.Replace(" ", ""),
            CustomMinimumSize = new Vector2(260, 40),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
        };
        button.AddThemeFontSizeOverride("font_size", 18);
        button.Pressed += onPressed;
        return button;
    }

    /// <summary>
    /// The controls screen: every key from <see cref="ControlsList"/> and what it does, and a Back button.
    /// Returns the window; it starts hidden.
    /// </summary>
    public static PanelContainer ControlsWindow(Node parent, Action onBack, out Button back)
    {
        VBoxContainer layout = CenteredWindow(parent, new Vector2(760, 0), out PanelContainer window);
        window.Name = "ControlsWindow";
        layout.AddChild(Title("Controls", 24));

        var grid = new GridContainer { Columns = 2, Name = "ControlsGrid" };
        grid.AddThemeConstantOverride("h_separation", 18);
        grid.AddThemeConstantOverride("v_separation", 6);
        layout.AddChild(grid);

        foreach (ControlBinding control in ControlsList.All)
        {
            var keys = new Label { Text = control.Keys, CustomMinimumSize = new Vector2(150, 0) };
            keys.AddThemeColorOverride("font_color", Gold);
            grid.AddChild(keys);
            grid.AddChild(new Label
            {
                Text = control.Action,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(540, 0),
            });
        }

        back = Button("Back [Esc]", onBack, "Back");
        layout.AddChild(back);
        window.Visible = false;
        return window;
    }
}
