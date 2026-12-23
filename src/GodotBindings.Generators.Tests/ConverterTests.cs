namespace HanumanInstitute.GodotBindings.Generators.Tests;

// The promises of docs/converters.md that the build keeps.
public class ConverterTests
{
    [Theory]
    [InlineData("Label", "bind = \"Coins | Converter=RomanConverter | ConverterParameter=Upper\"")]
    [InlineData("Label", "bind_visible = \"Stat | Converter=ObjectToBoolConverter | ConverterParameter=Luck\"")]
    [InlineData("Label", "bind_visible = \"Guild | Converter=ObjectToBoolConverter\"")]
    [InlineData("SpinBox", "bind = \"Coins | Converter=ScaleConverter | ConverterParameter=2.5\"")]
    [InlineData("Label", "bind = \"Coins | Converter=RomanConverter | ConverterParameter=Middle\"", "'Middle'")]
    [InlineData("SpinBox", "bind = \"Coins | Converter=ScaleConverter | ConverterParameter=double\"", "'double'")]
    [InlineData("Label", "bind = \"Coins | Converter=RomanConverter\"", "ConverterParameter")]
    [InlineData("ProgressBar", "bind = \"Coins | Converter=PriceConverter | ConverterParameter=5\"", "ConverterParameter")]
    [InlineData("Label", "bind = \"Coins | Converter=ServiceConverter\"", "constructor")]
    [InlineData("Label", "bind = \"Coins | Converter=ServiceConverter | ConverterParameter=5\"", "constructor")]
    public void Parameter_GoesToTheConstructorInItsType(string type, string metadata, string? reason = null) => ShopGame.Check(type, metadata, reason);

    [Theory]
    [InlineData("ProgressBar", "bind = \"Coins | Converter=PriceConverter\"")]
    [InlineData("SpinBox", "bind = \"Coins | Converter=PriceConverter | Mode=OneWay\"")]
    [InlineData("SpinBox", "bind = \"Coins | Converter=PriceConverter\"", "ITwoWayBindingConverter")]
    [InlineData("Label", "bind = \"Weapon | Converter=ItemTextConverter\"")]
    [InlineData("Label", "bind = \"Guild | Converter=ItemTextConverter\"", "IBindingConverter")]
    [InlineData("Label", "bind = \"Coins | Converter=PriceConverter\"", "IBindingConverter")]
    public void Types_FitTheModelAndTheNode(string type, string metadata, string? reason = null) => ShopGame.Check(type, metadata, reason);

    [Theory]
    [InlineData("bind = \"Coins | Converter=PriceConverter | Format={0:N1}\"")]
    [InlineData("bind = \"Since | Converter=EraConverter | Format={0:ggy年M月d日}\"")]
    [InlineData("bind = \"Coins, Since | Converter=LedgerConverter | Format={0} coins since {1:gg y}\"")]
    [InlineData("bind = \"Coins, Since | Converter=LedgerConverter | Format={2}\"", "Invalid format")]
    [InlineData("bind = \"Since | Converter=EraConverter\"", "IBindingConverter")]
    public void Format_PlacesAnyTypeThatTheConverterReturns(string metadata, string? reason = null) => ShopGame.Check("Label", metadata, reason);
}
