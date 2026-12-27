namespace MoonwellEditor.App;

/// <summary>What becomes of the edits that are not saved.</summary>
internal enum UnsavedEdits
{
    /// <summary>They are saved.</summary>
    Save,

    /// <summary>They are lost.</summary>
    Discard,

    /// <summary>They stay as they are, and the window open.</summary>
    Keep,
}

/// <summary>What the window asks the user itself, as no page can. The tests answer in the user's place.</summary>
internal interface IQuestions
{
    /// <summary>What becomes of the edits that are not saved, before the window closes.</summary>
    UnsavedEdits AskUnsaved();

    /// <summary>Whether to load a page again that does not answer; else to go on waiting for it.</summary>
    /// <param name="answers">Ends when the page answers after all, and the question goes.</param>
    bool AskHanging(Task answers);

    /// <summary>
    /// Whether to load a page again that is gone; else the window closes. Null when another question came before the user answered,
    /// and what came of that counts.
    /// </summary>
    /// <param name="problem">Why it is gone.</param>
    bool? AskGone(string problem);

    /// <summary>Tells the user of a problem.</summary>
    void Tell(string problem);
}

/// <summary>The questions as dialogs of the system's, in front of the window.</summary>
internal sealed class Questions(Form window) : IQuestions
{
    private TaskDialogPage? _open;

    public UnsavedEdits AskUnsaved()
    {
        TaskDialogButton save = new(Texts.Save), discard = new(Texts.Discard);
        var answer = Ask(Texts.CloseUnsaved, [save, discard, TaskDialogButton.Cancel]);
        return answer == save ? UnsavedEdits.Save : answer == discard ? UnsavedEdits.Discard : UnsavedEdits.Keep;
    }

    public bool AskHanging(Task answers)
    {
        TaskDialogButton wait = new(Texts.Wait), again = new(Texts.LoadAgain);
        return Ask(Texts.Hangs, [wait, again], over: answers) == again;
    }

    public bool? AskGone(string problem)
    {
        TaskDialogButton again = new(Texts.LoadAgain), close = new(Texts.CloseEditor);
        var answer = Ask(problem, [again, close], cancels: false);
        return answer == again ? true : answer == close ? false : null;
    }

    public void Tell(string problem) => Ask(problem, [TaskDialogButton.OK]);

    // One question at a time: what was asked before waits no longer.
    private TaskDialogButton Ask(string text, TaskDialogButtonCollection buttons, bool cancels = true, Task? over = null)
    {
        _open?.BoundDialog?.Close();
        var page = new TaskDialogPage
        {
            Caption = Texts.Name, Text = text, Icon = TaskDialogIcon.Warning, Buttons = buttons, AllowCancel = cancels,
        };
        if (over != null)
        {
            page.Created += async (_, _) =>
            {
                await over;
                page.BoundDialog?.Close();
            };
        }

        _open = page;
        return TaskDialog.ShowDialog(window, page);
    }
}
