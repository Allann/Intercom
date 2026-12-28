using System.Reflection;
using System.Text;

namespace Intercom.Chat;

public static class ChatEmojiCatalog
{
    public const string AllCategories = "All";

    sealed record Entry(string Emoji, string SearchName, string Category);

    // The Emoji class has the order of the Unicode emoji-test.txt file, which
    // is grouped by category. These are the first emoji of each group.
    static readonly Dictionary<string, string> CategoryStarts = new()
    {
        [nameof(Emoji.GrinningFace)] = "Smileys",
        [nameof(Emoji.WavingHand)] = "People",
        [nameof(Emoji.MonkeyFace)] = "Animals",
        [nameof(Emoji.Grapes)] = "Food",
        [nameof(Emoji.GlobeShowingEuropeAfrica)] = "Travel",
        [nameof(Emoji.JackOLantern)] = "Activities",
        [nameof(Emoji.Glasses)] = "Objects",
        [nameof(Emoji.ATMSign)] = "Symbols",
        [nameof(Emoji.ChequeredFlag)] = "Flags",
    };

    static readonly IReadOnlyList<Entry> Items = LoadItems();

    public static IReadOnlyList<string> Categories { get; } = new[] { AllCategories }.Concat(CategoryStarts.Values).ToArray();

    /// <summary>Finds emoji by name. Recent emoji come first, but only if they
    /// match the query and the category also.</summary>
    public static IReadOnlyList<string> Search(string? query, IReadOnlyList<string>? recent = null, string? category = null)
    {
        var name = Normalize(query ?? "");
        var anyCategory = string.IsNullOrEmpty(category) || category == AllCategories;
        var matches = Items
            .Where(item => item.SearchName.Contains(name, StringComparison.Ordinal) && (anyCategory || item.Category == category))
            .Select(item => item.Emoji)
            .ToList();
        return (recent ?? []).Intersect(matches).Union(matches).ToArray();
    }

    static IReadOnlyList<Entry> LoadItems()
    {
        var items = new List<Entry>();
        var category = "";
        foreach (var field in typeof(Emoji).GetFields(BindingFlags.Public | BindingFlags.Static).OrderBy(field => field.MetadataToken))
        {
            category = CategoryStarts.GetValueOrDefault(field.Name, category);
            items.Add(new Entry((string)field.GetRawConstantValue()!, Normalize(field.Name), category));
        }
        return items;
    }

    static string Normalize(string value) => new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}
