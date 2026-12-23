using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>A list that holds its own selection, which moves to a neighbor when the selected item leaves.</summary>
public class SelectionList<T>(IEnumerable<T> items) : ObservableCollection<T>(items)
    where T : class
{
    public T? CurrentItem
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(CurrentItem)));
        }
    }

    protected override void RemoveItem(int index)
    {
        var selected = this[index] == CurrentItem;
        base.RemoveItem(index);
        if (selected)
        {
            CurrentItem = Count == 0 ? null : this[int.Min(index, Count - 1)];
        }
    }

    protected override void ClearItems()
    {
        base.ClearItems();
        CurrentItem = null;
    }
}
