using ExpenseTracker.Api.Ai;

namespace ExpenseTracker.Tests;

public class TextChunkerTests
{
    [Fact]
    public void Empty_text_gives_no_chunks() =>
        Assert.Empty(TextChunker.Split("   \n\t "));

    [Fact]
    public void Short_text_is_one_chunk_with_whitespace_collapsed() =>
        Assert.Equal(["Total Rs. 540 paid"], TextChunker.Split("Total   Rs. 540\n\npaid"));

    [Fact]
    public void Long_text_is_split_within_size_without_cutting_words_and_with_overlap()
    {
        var words = Enumerable.Range(1, 400).Select(i => $"word{i}").ToList();
        var chunks = TextChunker.Split(string.Join(' ', words), chunkSize: 200, overlap: 50);

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, c => Assert.True(c.Length <= 200));
        Assert.All(chunks.SelectMany(c => c.Split(' ')), w => Assert.Contains(w, words)); // no half words
        for (int i = 1; i < chunks.Count; i++)
            Assert.Contains(chunks[i - 1].Split(' ').Last(), chunks[i]); // consecutive chunks overlap
        Assert.Equal("word400", chunks[^1].Split(' ').Last()); // nothing lost at the end
    }

    [Fact]
    public void Overlap_must_be_smaller_than_chunk_size() =>
        Assert.Throws<ArgumentException>(() => TextChunker.Split("text", chunkSize: 100, overlap: 100));
}

public class VectorMathTests
{
    [Fact]
    public void Normalized_vector_has_cosine_one_with_itself()
    {
        var v = VectorMath.Normalize([3f, 4f]);
        Assert.Equal(1f, VectorMath.Cosine(v, v), 4);
        Assert.Equal(0.6f, v[0], 4);
    }

    [Fact]
    public void Orthogonal_vectors_score_zero_and_mismatched_lengths_score_zero()
    {
        Assert.Equal(0f, VectorMath.Cosine([1f, 0f], [0f, 1f]));
        Assert.Equal(0f, VectorMath.Cosine([1f, 0f], [1f, 0f, 0f]));
    }

    [Fact]
    public void Bytes_round_trip()
    {
        float[] v = [0.25f, -1.5f, 3f];
        Assert.Equal(v, VectorMath.FromBytes(VectorMath.ToBytes(v)));
    }
}

public class CategoryTests
{
    [Theory]
    [InlineData("travel", "Travel")]
    [InlineData(" FOOD ", "Food")]
    [InlineData("Crypto", "General")]
    [InlineData(null, "General")]
    public void Model_replies_are_mapped_to_allowed_categories(string? reply, string expected) =>
        Assert.Equal(expected, Categories.Normalize(reply));

    [Theory]
    [InlineData("Uber to airport", "Travel")]
    [InlineData("Swiggy dinner order", "Food")]
    [InlineData("Electricity bill November", "Bills")]
    [InlineData("Apollo pharmacy medicines", "Health")]
    [InlineData("Something unusual", "General")]
    public async Task Offline_provider_categorizes_by_keywords(string title, string expected) =>
        Assert.Equal(expected, await new OfflineAiService().CategorizeAsync(title, Categories.All));

    [Fact]
    public async Task Offline_embeddings_rank_related_text_higher()
    {
        var ai = new OfflineAiService();
        var v = await ai.EmbedAsync(["apollo pharmacy receipt medicines", "uber trip to airport", "pharmacy bill"]);
        Assert.True(VectorMath.Cosine(v[2], v[0]) > VectorMath.Cosine(v[2], v[1]));
    }
}

public class AiOptionsTests
{
    [Fact]
    public void Provider_is_chosen_from_the_keys_present()
    {
        Assert.Equal(AiProviders.Offline, new AiOptions().ResolveProvider());
        Assert.Equal(AiProviders.OpenAI, new AiOptions { OpenAI = { ApiKey = "sk-test" } }.ResolveProvider());
        Assert.Equal(AiProviders.AzureOpenAI, new AiOptions
        {
            AzureOpenAI = { ApiKey = "key", Endpoint = "https://example.openai.azure.com/" }
        }.ResolveProvider());
        Assert.Equal(AiProviders.Offline, new AiOptions { Provider = "Offline", OpenAI = { ApiKey = "sk" } }.ResolveProvider());
    }
}
