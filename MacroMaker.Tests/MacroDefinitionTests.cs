namespace MacroMaker.Tests;

public sealed class MacroDefinitionTests
{
    [Fact]
    public void A_new_macro_is_enabled_but_has_no_shortcut()
    {
        var macro = new MacroDefinition();

        Assert.True(macro.Enabled);
        Assert.Equal(MacroState.NoShortcut, macro.State);
    }

    [Fact]
    public void A_macro_with_a_valid_shortcut_is_armed()
    {
        var macro = new MacroDefinition { Shortcut = "Ctrl+Alt+M" };

        Assert.Equal(MacroState.Armed, macro.State);
        Assert.Contains("Ctrl+Alt+M", macro.StateText);
    }

    [Fact]
    public void State_follows_the_priority_running_disabled_paused_problem()
    {
        var macro = new MacroDefinition { Shortcut = "Ctrl+Alt+M", Problem = "conflit" };
        Assert.Equal(MacroState.Problem, macro.State);
        Assert.Equal("conflit", macro.StateText);

        macro.IsPaused = true;
        Assert.Equal(MacroState.Paused, macro.State);

        macro.Enabled = false;
        Assert.Equal(MacroState.Disabled, macro.State);

        macro.IsRunning = true;
        Assert.Equal(MacroState.Running, macro.State);
    }

    [Fact]
    public void Changing_what_drives_the_indicator_raises_State_and_StateText()
    {
        var macro = new MacroDefinition { Shortcut = "Ctrl+Alt+M" };
        var raised = new List<string?>();
        macro.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        macro.Enabled = false;

        Assert.Contains(nameof(MacroDefinition.Enabled), raised);
        Assert.Contains(nameof(MacroDefinition.State), raised);
        Assert.Contains(nameof(MacroDefinition.StateText), raised);
    }

    [Fact]
    public void Setting_the_same_value_raises_nothing()
    {
        var macro = new MacroDefinition();
        bool raised = false;
        macro.PropertyChanged += (_, _) => raised = true;

        macro.Enabled = true;

        Assert.False(raised);
    }
}
