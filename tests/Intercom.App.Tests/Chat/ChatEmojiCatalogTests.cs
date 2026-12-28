using Intercom.Chat;
using Xunit;

namespace Intercom.App.Tests.Chat;

public sealed class ChatEmojiCatalogTests
{
    [Theory]
    [InlineData("😍", "Smileys")]
    [InlineData("👋🏽", "People")]
    [InlineData("🐈", "Animals")]
    [InlineData("🥭", "Food")]
    [InlineData("🚗", "Travel")]
    [InlineData("🎨", "Activities")]
    [InlineData("🗺️", "Travel")]
    [InlineData("📇", "Objects")]
    [InlineData("➡️", "Symbols")]
    [InlineData("🇦🇺", "Flags")]
    public void Search_PutsEachEmojiInItsUnicodeCategoryOnly(string emoji, string category)
    {
        var categories = ChatEmojiCatalog.Categories.Where(item => ChatEmojiCatalog.Search("", category: item).Contains(emoji));

        Assert.Equal([ChatEmojiCatalog.AllCategories, category], categories);
    }

    [Fact]
    public void Search_FindsNamesWithoutRegardToCaseAndSpaces()
    {
        Assert.Contains("😍", ChatEmojiCatalog.Search("Heart eyes"));
        Assert.Empty(ChatEmojiCatalog.Search("no such emoji"));
    }

    [Fact]
    public void Search_PutsRecentEmojiFirstWithoutDuplicates()
    {
        var result = ChatEmojiCatalog.Search("", ["🚗", "🥭"]);

        Assert.Equal(["🚗", "🥭", "😀"], result.Take(3));
        Assert.Equal(result.Distinct(), result);
    }

    [Fact]
    public void Search_DoesNotShowRecentEmojiThatDoNotMatch()
    {
        Assert.DoesNotContain("🚗", ChatEmojiCatalog.Search("mango", ["🚗"]));
        Assert.DoesNotContain("🚗", ChatEmojiCatalog.Search("", ["🚗"], "Food"));
    }
}
