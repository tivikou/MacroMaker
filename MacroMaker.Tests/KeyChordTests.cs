namespace MacroMaker.Tests;

public sealed class KeyChordTests
{
    private static KeyChord Parse(string spec, bool requireModifier = false)
    {
        Assert.True(KeyChord.TryParse(spec, requireModifier, out KeyChord? chord, out string error), error);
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

    [Fact]
    public void A_global_shortcut_requires_a_modifier()
    {
        Assert.False(KeyChord.TryParse("M", requireModifier: true, out _, out string error));
        Assert.NotEmpty(error);
        Assert.True(KeyChord.TryParse("M", requireModifier: false, out _, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+Banane")]
    [InlineData("Ctrl+A+B")]
    public void Rejects_invalid_specs(string spec)
    {
        Assert.False(KeyChord.TryParse(spec, requireModifier: false, out KeyChord? chord, out string error));
        Assert.Null(chord);
        Assert.NotEmpty(error);
    }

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
