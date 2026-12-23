using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotLocalization;
using static HanumanInstitute.GodotBindings.Tests.Contracts.Contract;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>What docs/bindings.md shows for a null and for a path without a value.</summary>
public static class MissingValueContracts
{
    public static Task Options_TellNoValueFromNull(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "Missing", model);
        Shows(view, "Guild", "No guild");
        Shows(view, "Ware", "No ware");
        Shows(view, "Stock", "None");
        Shows(view, "Size", "Unknown");

        model.Guild = new();
        Shows(view, "Guild", "Unnamed guild");
        Shows(view, "Size", "Size 12");
        model.Guild.Name = "Lanterns";
        Shows(view, "Guild", "Lanterns");
        model.Guild = null;
        Shows(view, "Guild", "No guild");
        return Task.CompletedTask;
    }

    public static Task WithoutOptions_ClearsTextOrRestoresTheScene(Control stage)
    {
        var model = new Shop { Guild = new() { Name = "Lanterns", Flag = new PlaceholderTexture2D() } };
        var view = Open(stage, "MissingWithoutOptions", model);
        var (size, flag) = (view.GetNode<ProgressBar>("Size"), view.GetNode<TextureRect>("Flag"));
        Shows(view, "Guild", "Lanterns");
        Equal((12.0, true), (size.Value, flag.Texture != null), "Values");

        model.Guild = null;
        Shows(view, "Guild", "");
        Equal((37.0, false), (size.Value, flag.Texture != null), "Values without a guild");
        return Task.CompletedTask;
    }

    public static Task ScriptProperty_ReceivesOnlyTheNullItAccepts(Control stage)
    {
        var guild = new Guild { Name = "Lanterns" };
        var model = new Shop { Guild = guild };
        var view = Open(stage, "MissingInScript", model);
        var banner = view.GetNode<GuildBanner>("Banner");
        Equal(((int?)12, guild), (banner.Members, banner.Guild), "Values");

        model.Guild = null;
        Equal(((int?)null, "Written in the scene"), (banner.Members, banner.Guild.Name), "Values without a guild");
        return Task.CompletedTask;
    }

    public static Task SeveralValues_OneMissing_HaveNoValue(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "MissingOfSeveral", model);
        Shows(view, "Pair", "No guild");
        Shows(view, "Plain", "");

        model.Guild = new();
        Shows(view, "Pair", ": 3");
        Shows(view, "Plain", ": 3");
        model.Guild.Name = "Lanterns";
        Shows(view, "Pair", "Lanterns: 3");
        return Task.CompletedTask;
    }

    public static Task Converter_ReceivesOnlyTheNullItAccepts(Control stage)
    {
        var model = new Shop();
        var view = Open(stage, "MissingConverted", model);
        Shows(view, "Loud", "quiet");
        Shows(view, "Size", "No guild");

        model.Motto = "";
        model.Guild = new();
        Shows(view, "Loud", "Silent");
        Shows(view, "Size", "large");
        return Task.CompletedTask;
    }
}
