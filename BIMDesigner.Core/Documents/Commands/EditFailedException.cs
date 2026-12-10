namespace BIMDesigner.Core.Documents.Commands;

/// <summary>
/// An edit that went wrong part-way. What it had done has been taken back as far as it would go
/// and it is not in the history; what went wrong inside it is the inner exception. Where taking it
/// back went wrong too, that is <see cref="NotTakenBack"/>: the model may be left part changed.
/// </summary>
public sealed class EditFailedException(string edit, Exception inner, Exception? notTakenBack = null)
    : Exception($"{edit} could not be done: {inner.Message}", inner)
{
    /// <summary>The edit, as the Edit menu names it: "Draw Wall", "Undo Move".</summary>
    public string Edit { get; } = edit;

    /// <summary>What went wrong taking the edit back, where it did; null where all it had begun was taken back.</summary>
    public Exception? NotTakenBack { get; } = notTakenBack;

    /// <summary>Whether all the edit had begun was taken back, the model as it was before it.</summary>
    public bool TakenBack => NotTakenBack is null;
}
