namespace MacroMaker.Tests;

public sealed class KeyChordTests
{
    private static KeyChord Parse(string spec, bool isTrigger = false)
    {
        Assert.True(KeyChord.TryParse(spec, isTrigger, out KeyChord? chord, out string error), error);
        return chord!;
    }

    [Theory]
    [InlineData("Ctrl+Alt+M", KeyModifiers.Control | KeyModifiers.Alt, 0x4D)]
    [InlineData("  shift + f5 ", KeyModifiers.Shift, 0x74)]
    [InlineData("Win+Left", KeyModifiers.Win, 0x25)]
    [InlineData("Enter", KeyModifiers.None, 0x0D)]
    [InlineData("Ctrl+Esc", KeyModifiers.Control, 0x1B)]
    public void Parses_modifiers_and_key(string spec, KeyModifiers modifiers, int virtualKey)
    {
        KeyChord chord = Parse(spec);

        Assert.Equal(modifiers, chord.Modifiers);
        Assert.Equal((ushort)virtualKey, chord.VirtualKey);
        Assert.False(chord.IsModifierOnly);
    }

    [Theory]
    [InlineData("1", 0x31)]
    [InlineData("D1", 0x31)]
    [InlineData("0", 0x30)]
    [InlineData("NumPad1", 0x61)]
    public void Digits_are_keys_not_enum_numbers(string spec, int virtualKey)
    {
        Assert.Equal((ushort)virtualKey, Parse(spec).VirtualKey);
    }

    [Fact]
    public void Modifier_order_and_case_do_not_matter()
    {
        Assert.Equal(Parse("Ctrl+Alt+M"), Parse("alt+CTRL+m"));
    }

    // ---- modificateurs seuls

    [Theory]
    [InlineData("Ctrl", 0x11)]
    [InlineData("shift", 0x10)]
    [InlineData("Alt", 0x12)]
    [InlineData("Win", 0x5B)]
    public void A_modifier_can_be_used_alone(string spec, int virtualKey)
    {
        KeyChord chord = Parse(spec, isTrigger: true);

        Assert.True(chord.IsModifierOnly);
        Assert.Equal(KeyModifiers.None, chord.Modifiers);
        Assert.Equal((ushort)virtualKey, chord.VirtualKey);
    }

    [Fact]
    public void Several_modifiers_alone_are_equal_whatever_the_order()
    {
        KeyChord a = Parse("Ctrl+Alt", isTrigger: true);
        KeyChord b = Parse("alt+ctrl", isTrigger: true);

        Assert.Equal(a, b);
        Assert.Equal(KeyModifiers.Control | KeyModifiers.Alt, a.AllModifiers);
    }

    // ---- souris

    [Theory]
    [InlineData("MouseLeft", 0x01)]
    [InlineData("MouseRight", 0x02)]
    [InlineData("MouseMiddle", 0x04)]
    [InlineData("Mouse4", 0x05)]
    [InlineData("XButton2", 0x06)]
    public void Mouse_buttons_are_recognised(string spec, int virtualKey)
    {
        KeyChord chord = Parse(spec);

        Assert.True(chord.IsMouse);
        Assert.Equal((ushort)virtualKey, chord.VirtualKey);
    }

    [Fact]
    public void A_mouse_button_can_be_combined_with_modifiers()
    {
        KeyChord chord = Parse("Ctrl+MouseLeft", isTrigger: true);

        Assert.True(chord.IsMouse);
        Assert.Equal(KeyModifiers.Control, chord.Modifiers);
    }

    [Theory]
    [InlineData("MouseMiddle")]
    [InlineData("Mouse4")]
    [InlineData("Mouse5")]
    public void Side_and_middle_buttons_may_trigger_alone(string spec)
    {
        Assert.True(KeyChord.TryParse(spec, isTrigger: true, out _, out _));
    }

    [Theory]
    [InlineData("MouseLeft")]
    [InlineData("MouseRight")]
    public void Left_and_right_clicks_alone_are_refused_as_triggers_but_fine_as_actions(string spec)
    {
        Assert.False(KeyChord.TryParse(spec, isTrigger: true, out _, out string error));
        Assert.NotEmpty(error);
        Assert.True(KeyChord.TryParse(spec, isTrigger: false, out _, out _));
    }

    // ---- refus

    [Fact]
    public void A_plain_key_is_refused_as_a_trigger_but_fine_as_an_action()
    {
        Assert.False(KeyChord.TryParse("M", isTrigger: true, out _, out string error));
        Assert.NotEmpty(error);
        Assert.True(KeyChord.TryParse("M", isTrigger: false, out _, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl+Banane")]
    [InlineData("Ctrl+A+B")]
    [InlineData("MouseLeft+A")]
    public void Rejects_invalid_specs(string spec)
    {
        Assert.False(KeyChord.TryParse(spec, isTrigger: false, out KeyChord? chord, out string error));
        Assert.Null(chord);
        Assert.NotEmpty(error);
    }

    // ---- divers

    [Fact]
    public void Arrow_and_navigation_keys_are_extended_but_letters_are_not()
    {
        Assert.True(Parse("Left").IsExtended);
        Assert.True(Parse("Delete").IsExtended);
        Assert.False(Parse("A").IsExtended);
    }

    [Fact]
    public void Modifier_virtual_keys_follow_a_fixed_order()
    {
        KeyChord chord = Parse("Shift+Ctrl+A");

        Assert.Equal(new ushort[] { 0x11, 0x10 }, chord.ModifierVirtualKeys.ToArray());
    }
}
