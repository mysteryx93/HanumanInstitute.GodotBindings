namespace HanumanInstitute.GodotBindings.Generators.Tests;

// The comparison of scenes with .po files, in docs/localization.md.
public class TranslationCheckTests
{
    private const string Header = "msgid \"\"\nmsgstr \"\"\n\"Language: fr\\n\"\n\n";

    [Theory]
    [InlineData("msgid \"{0} coins\"\nmsgstr \"{0} pièces\"", null)]
    [InlineData("msgid \"\"\n\"{0} \"\n\"coins\"\nmsgstr \"\"\n\"{0} pièces\"", null)]
    [InlineData("#~ msgid \"{0} coins\"\n#~ msgstr \"{0} pièces\"", "for fr")]
    [InlineData("#, fuzzy\nmsgid \"{0} coins\"\nmsgstr \"{0} pièces\"", "for fr")]
    [InlineData("msgid \"{0} coins\"\nmsgstr \"\"", "for fr")]
    [InlineData("msgctxt \"shop\"\nmsgid \"{0} coins\"\nmsgstr \"{0} pièces\"", "for fr")]
    [InlineData("msgid \"{0} coins\"\nmsgstr \"{0 pièces\"", "{0 pièces")]
    public void Entry_AsGodotLoadsIt_IsCompared(string entry, string? warning)
    {
        var game = Coins("Format={0} coins").WithFile("fr.po", Header + entry);

        Assert.Empty(game.Errors);
        Assert.Equal(warning == null ? 0 : 1, game.Warnings.Length);
        Assert.All(game.Warnings, x => Assert.Contains(warning!, x));
    }

    [Theory]
    [InlineData("Format={0:N0}")]
    [InlineData("Format={0} / {0:N1}")]
    public void Format_WithoutWords_IsNotCompared(string format) => Assert.Empty(Coins(format).WithFile("fr.po", Header).Warnings);

    [Fact]
    public void Project_WithoutTranslations_IsNotCompared() => Assert.Empty(Coins("Format={0} coins").Warnings);

    [Fact]
    public void Languages_InSeveralFiles_NameOnlyTheMissingOnes()
    {
        var game = Coins("Format={0} coins")
            .WithFile("fr.po", Header)
            .WithFile("shop.po", Header + "msgid \"{0} coins\"\nmsgstr \"{0} pièces\"")
            .WithFile("de.po", "msgid \"Close\"\nmsgstr \"Zu\"")
            .WithFile("ja.po", "msgid \"Close\"\nmsgstr \"閉\"");

        Assert.EndsWith("for de, ja.", Assert.Single(game.Warnings));
    }

    private static GodotConsumer Coins(string options) => ShopGame.BuildNode("Label", $"bind = \"Coins | {options}\"");
}
