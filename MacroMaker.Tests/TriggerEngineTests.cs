namespace MacroMaker.Tests;

public sealed class TriggerEngineTests
{
    private const ushort Ctrl = 0x11;
    private const ushort Alt = 0x12;
    private const ushort Shift = 0x10;
    private const ushort M = 0x4D;
    private const ushort MouseLeft = 0x01;
    private const ushort MouseMiddle = 0x04;

    private readonly TriggerEngine _engine = new();
    private int _count;

    private static KeyChord Chord(string spec)
    {
        Assert.True(KeyChord.TryParse(spec, isTrigger: true, out KeyChord? chord, out string error), error);
        return chord!;
    }

    private void Bind(string spec, bool swallow = false, Func<bool>? isEnabled = null) =>
        _engine.Add(Chord(spec), swallow, isEnabled ?? (() => true), () => _count++);

    private bool Down(ushort key) => _engine.OnInput(key, isDown: true);

    private bool Up(ushort key) => _engine.OnInput(key, isDown: false);

    // ---- touches normales

    [Fact]
    public void Fires_when_the_exact_chord_is_pressed()
    {
        Bind("Ctrl+Alt+M");

        Down(Ctrl);
        Down(Alt);
        Down(M);

        Assert.Equal(1, _count);
    }

    [Fact]
    public void Does_not_fire_with_an_extra_or_missing_modifier()
    {
        Bind("Ctrl+M");

        Down(Shift);
        Down(Ctrl);
        Down(M); // Ctrl+Maj+M
        Up(M);
        Up(Ctrl);
        Up(Shift);
        Down(M); // M seul

        Assert.Equal(0, _count);
    }

    [Fact]
    public void Holding_the_key_fires_only_once_but_pressing_again_fires_again()
    {
        Bind("Ctrl+M");

        Down(Ctrl);
        Down(M);
        Down(M); // répétition automatique
        Down(M);
        Assert.Equal(1, _count);

        Up(M);
        Down(M);
        Assert.Equal(2, _count);
    }

    // ---- blocage de la touche

    [Fact]
    public void Swallow_blocks_the_key_press_repeats_and_release_but_not_the_modifiers()
    {
        Bind("Ctrl+M", swallow: true);

        Assert.False(Down(Ctrl));
        Assert.True(Down(M));
        Assert.True(Down(M)); // répétition : toujours bloquée
        Assert.True(Up(M));
        Assert.False(Up(Ctrl));
    }

    [Fact]
    public void Without_swallow_nothing_is_blocked()
    {
        Bind("Ctrl+M", swallow: false);

        Down(Ctrl);
        Assert.False(Down(M));
        Assert.False(Up(M));
        Assert.Equal(1, _count);
    }

    [Fact]
    public void A_disabled_binding_neither_fires_nor_blocks()
    {
        bool enabled = false;
        Bind("Ctrl+M", swallow: true, isEnabled: () => enabled);

        Down(Ctrl);
        Assert.False(Down(M));
        Up(M);
        Assert.Equal(0, _count);

        enabled = true;
        Assert.True(Down(M));
        Assert.Equal(1, _count);
    }

    [Fact]
    public void Disabling_while_a_blocked_key_is_held_still_blocks_its_release()
    {
        bool enabled = true;
        Bind("Ctrl+M", swallow: true, isEnabled: () => enabled);

        Down(Ctrl);
        Down(M);
        enabled = false;

        Assert.True(Up(M)); // sinon l'application verrait un relâchement sans pression
    }

    [Fact]
    public void Suspended_engine_does_nothing()
    {
        Bind("Ctrl+M", swallow: true);
        _engine.IsSuspended = true;

        Down(Ctrl);
        Assert.False(Down(M));

        Assert.Equal(0, _count);
    }

    // ---- modificateurs seuls

    [Fact]
    public void A_modifier_alone_fires_when_pressed()
    {
        Bind("Ctrl");

        Down(Ctrl);

        Assert.Equal(1, _count);
    }

    [Fact]
    public void A_modifier_alone_does_not_fire_inside_a_larger_combination()
    {
        Bind("Ctrl");

        Down(Shift);
        Down(Ctrl); // Maj+Ctrl, pas Ctrl seul

        Assert.Equal(0, _count);
    }

    [Theory]
    [InlineData(Ctrl, Alt)]
    [InlineData(Alt, Ctrl)]
    public void Several_modifiers_fire_when_the_group_is_complete_in_any_order(ushort first, ushort second)
    {
        Bind("Ctrl+Alt");

        Down(first);
        Assert.Equal(0, _count);
        Down(second);

        Assert.Equal(1, _count);
    }

    [Fact]
    public void A_swallowed_modifier_is_blocked_on_press_and_release()
    {
        Bind("Shift", swallow: true);

        Assert.True(Down(Shift));
        Assert.True(Up(Shift));
        Assert.False(Up(Shift)); // un second relâchement n'est plus concerné
    }

    [Fact]
    public void Left_and_right_variants_of_modifiers_are_normalised()
    {
        Assert.Equal(Ctrl, TriggerEngine.Normalize(0xA2)); // Ctrl gauche
        Assert.Equal(Ctrl, TriggerEngine.Normalize(0xA3)); // Ctrl droit
        Assert.Equal(Shift, TriggerEngine.Normalize(0xA0));
        Assert.Equal(Alt, TriggerEngine.Normalize(0xA5));
        Assert.Equal(0x5B, TriggerEngine.Normalize(0x5C)); // Win droite
        Assert.Equal(M, TriggerEngine.Normalize(M));
    }

    // ---- souris

    [Fact]
    public void A_mouse_button_can_trigger_and_be_blocked()
    {
        Bind("MouseMiddle", swallow: true);

        Assert.True(Down(MouseMiddle));
        Assert.True(Up(MouseMiddle));
        Assert.Equal(1, _count);
    }

    [Fact]
    public void A_mouse_button_can_be_combined_with_a_modifier()
    {
        Bind("Ctrl+MouseLeft");

        Down(MouseLeft); // sans Ctrl : rien
        Up(MouseLeft);
        Assert.Equal(0, _count);

        Down(Ctrl);
        Down(MouseLeft);
        Assert.Equal(1, _count);
    }

    // ---- état physique

    [Fact]
    public void A_modifier_whose_release_was_missed_is_forgotten()
    {
        // Ctrl n'est plus enfoncé pour de vrai, mais son relâchement n'a jamais été reçu.
        var engine = new TriggerEngine(key => key != Ctrl);
        int count = 0;
        engine.Add(Chord("Alt+M"), swallow: false, () => true, () => count++);

        engine.OnInput(Ctrl, isDown: true);
        engine.OnInput(Alt, isDown: true);
        engine.OnInput(M, isDown: true);

        Assert.Equal(1, count);
    }

    [Fact]
    public void A_key_whose_release_was_missed_can_trigger_again()
    {
        bool mIsDown = true;
        var engine = new TriggerEngine(key => key == M ? mIsDown : true);
        int count = 0;
        engine.Add(Chord("Ctrl+M"), swallow: false, () => true, () => count++);

        engine.OnInput(Ctrl, isDown: true);
        engine.OnInput(M, isDown: true);
        Assert.Equal(1, count);

        mIsDown = false;                      // M relâchée sans que le hook le voie
        engine.OnInput(M, isDown: true);      // nouvelle pression

        Assert.Equal(2, count);
    }
}
