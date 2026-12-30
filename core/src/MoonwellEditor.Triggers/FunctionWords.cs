namespace MoonwellEditor.Triggers;

/// <summary>The words that a typed line names a function by.</summary>
internal sealed class FunctionWords
{
    /// <summary>Takes a function's texts apart.</summary>
    /// <param name="function">The function.</param>
    public FunctionWords(CatalogFunction function)
    {
        var sentence = function.Sentence;
        var texts = sentence.Where(part => part.Argument == null).Select(part => part.Text).ToList();
        var title = Words.In(function.Title);
        string[][] names =
        [
            title,
            Words.In(OftenUsed.AlsoTitled.GetValueOrDefault(function.Name, "")),

            // The game's list says now "Set Name" and now "Change Owner".
            title is ["change", .. var changed] ? ["set", .. changed] : [],
        ];
        AsValue =
        [
            .. sentence.Where(part => part.Argument == null || Words.In(part.Text).All(Shorthand.OfTypes.Contains)).SelectMany(part => Words.In(part.Text)),
            .. title,
        ];
        Size = Words.In(function.Reads).Concat(title).Count(IsLarge);
        Category = Words.In(function.Category?.Title ?? "");
        Names = [.. names.Append([.. Category, .. title]).Where(name => name.Length > 0)];
        Beginnings = [.. Names.Append(Words.In(function.Title.Split('(')[0])).Where(name => name.Count(IsLarge) > 1)];
        Own = texts.SelectMany(Words.Typed).Select(word => word.Text).ToHashSet();
        Named = [.. title, .. texts.SelectMany(Words.In)];
        Title = title.Where(IsLarge).ToHashSet();
        Telling = [.. Own.Where(word => IsLarge(word) && !Word.IsSignText(word))];
        AlsoCalled = Words.In(OftenUsed.AlsoCalled.GetValueOrDefault(function.Name, ""));
        Verb = sentence is [{ Argument: null } start, ..] ? Words.In(start.Text).FirstOrDefault() : null;
        Doer = Verb == "cause" && sentence is [_, { Argument: { } doer }, ..] ? doer : null;
        Main = sentence.Index().Skip(1).Where(part => part.Item.Argument == null && sentence[part.Index - 1].Argument != null
                && Words.In(part.Item.Text).FirstOrDefault() is { } word && word != Verb && word == title[0])
            .Select(part => sentence[part.Index - 1].Argument).FirstOrDefault();
        Places = [.. function.Arguments.Select((_, index) => sentence.Index().FirstOrDefault(part => part.Item.Argument == index).Index)];
        Leads = [.. Places.Select(at => at > 0 && sentence[at - 1] is { Argument: null } before ? Words.Typed(before.Text).LastOrDefault()?.Text : null)];

        static bool IsLarge(string word) => !Word.IsSmall(word);
    }

    /// <summary>The words of its sentence that are no value's, with the signs: "Set X = Y".</summary>
    public IReadOnlySet<string> Own { get; }

    /// <summary>Those of them that say what it does, without the small ones and the signs.</summary>
    public IReadOnlyList<string> Telling { get; }

    /// <summary>The names that the whole of it goes by, each as its words: its title, also with its category in front, and what else.</summary>
    public IReadOnlyList<string[]> Names { get; }

    /// <summary>
    /// Those that tell it when more stands behind them, also its title without what that has in brackets: "Set Life (to percentage)". One
    /// word is only the verb.
    /// </summary>
    public IReadOnlyList<string[]> Beginnings { get; }

    /// <summary>
    /// The words that it goes by where it is a value: those of its sentence, with the types of its own values, and of its title. Other
    /// names of its values are said by nobody, as the "End" of a substring.
    /// </summary>
    public string[] AsValue { get; }

    /// <summary>How many words its sentence and its title have, but for the small ones.</summary>
    public int Size { get; }

    /// <summary>The words of its category's name, which the editor shows in front of its title and of its sentence.</summary>
    public string[] Category { get; }

    /// <summary>The words of its title, without the small ones.</summary>
    public IReadOnlySet<string> Title { get; }

    /// <summary>The words of its title and then those of its sentence, in their order.</summary>
    public string[] Named { get; }

    /// <summary>What else people call it.</summary>
    public string[] AlsoCalled { get; }

    /// <summary>The word that its sentence begins with; null when that is a value.</summary>
    public string? Verb { get; }

    /// <summary>The value that does what the others say, as in "Cause X to damage Y"; null for none.</summary>
    public int? Doer { get; }

    /// <summary>
    /// The value that its title is about, as that of "Damage Area" in "dealing X damage": the first word of the title stands right behind
    /// it. Null for none.
    /// </summary>
    public int? Main { get; }

    /// <summary>Where in its sentence each value stands.</summary>
    public IReadOnlyList<int> Places { get; }

    /// <summary>The word before each value in its sentence; null for none.</summary>
    public IReadOnlyList<string?> Leads { get; }
}
