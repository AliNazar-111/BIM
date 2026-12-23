using System.ComponentModel;
using System.Runtime.CompilerServices;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.UI.ViewModels;

/// <summary>What the model said about an edit: why it was refused, or what was made of it.</summary>
public sealed class ParameterExplainedEventArgs : EventArgs
{
    public ParameterExplainedEventArgs(string parameter, string message, bool refused)
    {
        Parameter = parameter;
        Message = message;
        Refused = refused;
    }

    /// <summary>The parameter edited, by name.</summary>
    public string Parameter { get; }

    public string Message { get; }

    /// <summary>Whether the edit was refused - nothing changed - rather than made other than asked.</summary>
    public bool Refused { get; }
}

/// <summary>An accepted parameter edit, carrying what it takes to reverse it: one change per element edited.</summary>
public sealed class ParameterCommittedEventArgs : EventArgs
{
    public ParameterCommittedEventArgs(IReadOnlyList<(ParameterValue Parameter, object? OldValue, object? NewValue)> changes)
    {
        Changes = changes;
    }

    public IReadOnlyList<(ParameterValue Parameter, object? OldValue, object? NewValue)> Changes { get; }
}

/// <summary>
/// One row of the property panel.
///
/// The panel is generated from whatever parameters an element reports, not hand-written per
/// category. That is why adding doors, windows and rooms later needs no new property-panel
/// XAML: they simply return their own parameters.
///
/// With several elements selected a row stands for the same parameter on each of them, as in
/// Revit: it shows the value when they agree and is left blank when they differ, and an edit
/// goes to all of them at once.
/// </summary>
public enum ParameterEditor
{
    ReadOnly,
    Text,
    Choice,
    Flag
}

/// <summary>The editor a row of the property panel is shown with, picked by what the row asks for.</summary>
public sealed class ParameterEditorSelector : System.Windows.Controls.DataTemplateSelector
{
    public System.Windows.DataTemplate? ReadOnly { get; set; }
    public System.Windows.DataTemplate? Text { get; set; }
    public System.Windows.DataTemplate? Choice { get; set; }
    public System.Windows.DataTemplate? Flag { get; set; }

    public override System.Windows.DataTemplate? SelectTemplate(object? item, System.Windows.DependencyObject container) => item is ParameterRow row
        ? row.Editor switch
        {
            ParameterEditor.ReadOnly => ReadOnly,
            ParameterEditor.Choice => Choice,
            ParameterEditor.Flag => Flag,
            _ => Text
        }
        : null;
}

public sealed class ParameterRow : INotifyPropertyChanged
{
    private IReadOnlyList<ParameterValue> _parameters;
    private ParameterValue _parameter;

    public ParameterRow(ParameterValue parameter) : this(new[] { parameter })
    {
    }

    public ParameterRow(IReadOnlyList<ParameterValue> parameters)
    {
        if (parameters.Count == 0) throw new ArgumentException("A row needs a parameter.", nameof(parameters));
        _parameters = parameters;
        _parameter = parameters[0];
    }

    public ParameterValue Parameter => _parameter;

    public string Name => _parameter.Name;

    public string GroupName => EnumText.Humanise(_parameter.Group.ToString());

    public bool IsReadOnly => _parameter.IsReadOnly;

    /// <summary>Whether the elements the row stands for have different values.</summary>
    public bool Varies => _parameters.Skip(1).Any(p => p.DisplayValue != _parameter.DisplayValue);

    /// <summary>
    /// The value as read once - whether the elements differ, and what is shown - kept until the row is written: the panel is built afresh
    /// after any change to the model, so a verdict that walks the whole building is worked out once, not each time WPF asks for it.
    /// </summary>
    private (bool Varies, string Shown, object? Value)? _read;

    private (bool Varies, string Shown, object? Value) Read() => _read ??= Varies ? (true, string.Empty, null) : (false, _parameter.DisplayValue, _parameter.Value);

    /// <summary>Reads the value now - with the rows round it, while what they share is kept (round 122); left to be read later if it fails.</summary>
    public void Prime()
    {
        try
        {
            _ = Read();
        }
        catch (Exception)
        {
            _read = null;
        }
    }

    /// <summary>Rendered as a dropdown of allowed values.</summary>
    public bool IsChoice => !IsReadOnly && _parameter.AllowedValues is { Count: > 0 };

    /// <summary>Rendered as a checkbox.</summary>
    public bool IsFlag => !IsReadOnly && !IsChoice && _parameter.DataType == ParameterDataType.YesNo;

    /// <summary>Rendered as a text box.</summary>
    public bool IsEditableText => !IsReadOnly && !IsChoice && !IsFlag;

    /// <summary>The editor it is shown with: the one made for it, and no other (round 255).</summary>
    public ParameterEditor Editor => IsReadOnly ? ParameterEditor.ReadOnly : IsChoice ? ParameterEditor.Choice : IsFlag ? ParameterEditor.Flag : ParameterEditor.Text;

    /// <summary>
    /// Whether a row shown can be given a new one's values in place - the same parameter in the same group, shown with the same editor - so
    /// the panel keeps what it shows rather than making it again (round 255).
    /// </summary>
    public bool CanBecome(ParameterRow fresh) => fresh.Name == Name && fresh._parameter.Group == _parameter.Group && fresh.Editor == Editor;

    /// <summary>The row made to stand for what a new one does - its parameters and the value read from them - and shown so.</summary>
    public void Become(ParameterRow fresh)
    {
        _parameters = fresh._parameters;
        _parameter = fresh._parameter;
        _read = fresh._read;
        OnPropertyChanged(string.Empty);
    }

    public IReadOnlyList<string> Choices => _parameter.AllowedValues ?? Array.Empty<string>();

    /// <summary>
    /// The value as text, blank when the elements differ. A write the parameter rejects - an
    /// unparseable length, a negative height - leaves the model untouched, and the row reverts
    /// to the stored value.
    /// </summary>
    public string Text
    {
        get => Read().Shown;
        set
        {
            if (value == Text) return;
            Commit(parameter => parameter.TrySetFromText(value));
        }
    }

    public string? SelectedChoice
    {
        get => Read().Varies ? null : Read().Shown;
        set
        {
            if (value is null || value == SelectedChoice) return;
            Commit(parameter => parameter.TrySet(value));
        }
    }

    /// <summary>Ticked, clear, or neither when the elements differ.</summary>
    public bool? Flag
    {
        get => Read().Varies ? null : Read().Value is true;
        set
        {
            if (value is not { } flag || value == Flag) return;
            Commit(parameter => parameter.TrySet(flag));
        }
    }

    /// <summary>
    /// Applies a write to every element the row stands for, capturing the value on either
    /// side of each so the edit can be undone as one step.
    /// </summary>
    private void Commit(Func<ParameterValue, bool> write)
    {
        var changes = new List<(ParameterValue, object?, object?)>();
        var refused = false;
        foreach (var parameter in _parameters)
        {
            var oldValue = parameter.Value;
            var taken = write(parameter);
            refused |= !taken;
            if (taken && !Equals(oldValue, parameter.Value))
                changes.Add((parameter, oldValue, parameter.Value));
        }

        _read = null;
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(SelectedChoice));
        OnPropertyChanged(nameof(Flag));

        if (changes.Count > 0) ValueCommitted?.Invoke(this, new ParameterCommittedEventArgs(changes));

        // Why it was refused, or what was made of it, where the parameter says.
        if (_parameters.Select(parameter => parameter.TakeMessage()).FirstOrDefault(message => message is not null) is { } said)
            Explained?.Invoke(this, new ParameterExplainedEventArgs(Name, said, refused && changes.Count == 0));
    }

    /// <summary>Raised after a write the model accepted, so it can be recorded and redrawn.</summary>
    public event EventHandler<ParameterCommittedEventArgs>? ValueCommitted;

    /// <summary>Raised when a write was refused, or made other than asked, with what the model says about it.</summary>
    public event EventHandler<ParameterExplainedEventArgs>? Explained;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
