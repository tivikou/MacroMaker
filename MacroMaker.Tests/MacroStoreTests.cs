namespace MacroMaker.Tests;

public sealed class MacroStoreTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "MacroMaker-tests-" + Guid.NewGuid().ToString("N"));

    private readonly string _file;
    private readonly MacroStore _store;

    public MacroStoreTests()
    {
        Directory.CreateDirectory(_directory);
        _file = Path.Combine(_directory, "macros.json");
        _store = new MacroStore(_file);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Load_returns_an_empty_list_when_the_file_does_not_exist()
    {
        Assert.Empty(_store.Load());
    }

    [Fact]
    public void Save_then_Load_round_trips_macros_actions_and_accents()
    {
        var original = new MacroDefinition
        {
            Name = "Réponse",
            Shortcut = "Ctrl+Alt+M",
            Actions =
            {
                new MacroAction { Kind = ActionKind.Key, Value = "Enter" },
                new MacroAction { Kind = ActionKind.Text, Value = "Bonjour, élève" },
                new MacroAction { Kind = ActionKind.Pause, DelayMs = 750 },
            },
        };

        _store.Save(new[] { original });
        MacroDefinition loaded = Assert.Single(_store.Load());

        Assert.Equal(original.Id, loaded.Id);
        Assert.Equal("Réponse", loaded.Name);
        Assert.Equal("Ctrl+Alt+M", loaded.Shortcut);
        Assert.Equal(3, loaded.Actions.Count);
        Assert.Equal(ActionKind.Key, loaded.Actions[0].Kind);
        Assert.Equal("Bonjour, élève", loaded.Actions[1].Value);
        Assert.Equal(750, loaded.Actions[2].DelayMs);
    }

    [Fact]
    public void Action_kinds_are_written_as_text()
    {
        var macro = new MacroDefinition { Actions = { new MacroAction { Kind = ActionKind.Pause } } };

        _store.Save(new[] { macro });

        Assert.Contains("\"Kind\": \"Pause\"", File.ReadAllText(_file));
    }

    [Fact]
    public void Load_still_reads_action_kinds_stored_as_numbers()
    {
        File.WriteAllText(_file, """[{"Name":"Ancienne","Actions":[{"Kind":2,"DelayMs":100}]}]""");

        MacroDefinition loaded = Assert.Single(_store.Load());

        Assert.Equal(ActionKind.Pause, Assert.Single(loaded.Actions).Kind);
    }

    [Fact]
    public void Load_keeps_a_backup_and_leaves_the_file_untouched_when_it_is_unreadable()
    {
        File.WriteAllText(_file, "{ ceci n'est pas du JSON");

        Assert.Throws<InvalidDataException>(() => _store.Load());

        Assert.Equal("{ ceci n'est pas du JSON", File.ReadAllText(_file));
        Assert.Single(Directory.GetFiles(_directory, "macros.json.corrupt-*.bak"));
    }

    [Fact]
    public void Enabled_and_swallow_options_round_trip()
    {
        var macro = new MacroDefinition { Name = "B", Enabled = false, SwallowTrigger = true };

        _store.Save(new[] { macro });
        MacroDefinition loaded = Assert.Single(_store.Load());

        Assert.False(loaded.Enabled);
        Assert.True(loaded.SwallowTrigger);
    }

    [Fact]
    public void Files_written_before_these_options_existed_load_as_enabled_without_blocking()
    {
        File.WriteAllText(_file, """[{"Name":"Ancienne","Shortcut":"Ctrl+Alt+A"}]""");

        MacroDefinition loaded = Assert.Single(_store.Load());

        Assert.True(loaded.Enabled);
        Assert.False(loaded.SwallowTrigger);
    }

    [Fact]
    public void Mouse_actions_round_trip()
    {
        var macro = new MacroDefinition { Actions = { new MacroAction { Kind = ActionKind.Mouse, Value = "MouseMiddle" } } };

        _store.Save(new[] { macro });
        MacroAction action = Assert.Single(Assert.Single(_store.Load()).Actions);

        Assert.Equal(ActionKind.Mouse, action.Kind);
        Assert.Equal("MouseMiddle", action.Value);
    }

    [Fact]
    public void Runtime_state_is_not_written_to_the_file()
    {
        var macro = new MacroDefinition { IsRunning = true, Problem = "x" };

        _store.Save(new[] { macro });
        string json = File.ReadAllText(_file);

        Assert.DoesNotContain("IsRunning", json);
        Assert.DoesNotContain("Problem", json);
        Assert.DoesNotContain("StateText", json);
    }

    [Fact]
    public void Duplicate_copies_actions_independently_and_drops_the_shortcut()
    {
        var original = new MacroDefinition
        {
            Name = "A",
            Shortcut = "Ctrl+Alt+A",
            Actions = { new MacroAction { Kind = ActionKind.Text, Value = "x" } },
        };

        MacroDefinition copy = original.Duplicate();
        copy.Actions[0].Value = "y";

        Assert.Equal("A (copie)", copy.Name);
        Assert.Equal("", copy.Shortcut);
        Assert.NotEqual(original.Id, copy.Id);
        Assert.Equal("x", original.Actions[0].Value);
    }
}
