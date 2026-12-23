using System.Collections.Generic;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

[BindView(typeof(Choice))]
public partial class ChoiceView : Control
{
    public SpinBox ValueFirst => GetNode<SpinBox>("ValueFirst");

    public SpinBox LimitsFirst => GetNode<SpinBox>("LimitsFirst");

    [Signal]
    public delegate void CommittedEventHandler();

    public string EditedText { get; set; } = "";

    public List<int> Events { get; } = [];

    public List<int> DetailEvents { get; } = [];

    // The subscription follows whichever detail the model currently holds.
    [Subscribe("Detail.Presented")]
    private void DetailPresented(int value) => DetailEvents.Add(value);

    [Subscribe(nameof(Choice.Presented))]
    private void Presented(int value) => Events.Add(value);

    // Overload selection must invoke the method carrying the subscription.
    [Subscribe(nameof(Choice.Presented))]
    private void Count(object value) => DeliveredCount++;
    private void Count(int value) => throw new System.InvalidOperationException("Unbound overload was invoked.");
    public int DeliveredCount { get; private set; }
}
