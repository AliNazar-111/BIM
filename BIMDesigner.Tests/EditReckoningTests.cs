using System.Reflection;
using System.Windows;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;

namespace BIMDesigner.Tests;

/// <summary>
/// An edit's reckoning of the model handed to the plan (round 266): what the window worked out following an edit, an undo or a redo - a
/// big storey's escape walk for its doors' checks among it - is what the plan draws from next, not worked out again; and it answers as the
/// model now is, let go at the next change.
/// </summary>
[Collection("Wpf")]
public class EditReckoningTests
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void OnUiThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                action();
            }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception("Failed on the UI thread.", failure);
    }

    private static T? Field<T>(object owner, string name) where T : class => (T?)owner.GetType().GetField(name, Hidden)!.GetValue(owner);

    [Fact]
    public void AnEditsReckoningIsThePlansToDrawFromAndAnswersAsTheModelNowIs()
    {
        OnUiThread(() =>
        {
            var (document, _, _, officeDoors) = StoreyChecksKeptTests.Storey();
            var window = new MainWindow();
            typeof(MainWindow).GetMethod("LoadDocument", Hidden)!.Invoke(window, new object?[] { document, null, false });
            var plan = Field<PlanView>(window, "Plan")!;
            var history = Field<UndoStack>(window, "_history")!;
            var first = StoreyChecksKeptTests.Answers(document);

            // What the plan's checks answer from the reckoning it holds: the same as worked out afresh, on its own.
            List<string> Drawn()
            {
                using (plan.KeepingModel(document)) return StoreyChecksKeptTests.Answers(document);
            }

            // An office's door taken out: the plan holds the reckoning the window followed the edit in, and answers the model as it now is.
            history.Execute(new DeleteElementsCommand(document, new Element[] { officeDoors[0] }));
            var handed = Field<ModelCache>(plan, "_lasting");
            Assert.NotNull(handed);
            Assert.True(handed!.Holds(document));
            var taken = Drawn();
            Assert.Same(handed, Field<ModelCache>(plan, "_lasting"));
            Assert.NotEqual(first, taken);
            Assert.Equal(StoreyChecksKeptTests.Answers(document), taken);

            // Undone through the window: the undo's reckoning the plan's now, the first one let go; the answers as at first.
            window.GetType().GetMethod("OnUndo", Hidden)!.Invoke(window, new object?[] { null, null });
            var undone = Field<ModelCache>(plan, "_lasting");
            Assert.NotNull(undone);
            Assert.NotSame(handed, undone);
            Assert.Equal(first, Drawn());

            // A door moved along its wall - nothing added or taken away, only changed: seen where it is now.
            history.Execute(new MoveElementsCommand(new Element[] { officeDoors[1] }, new Vector2D(1500, 0), document: document));
            Assert.NotSame(undone, Field<ModelCache>(plan, "_lasting"));
            var moved = Drawn();
            Assert.Equal(StoreyChecksKeptTests.Answers(document), moved);
            Assert.Equal(first.Count, moved.Count);
        });
    }
}
