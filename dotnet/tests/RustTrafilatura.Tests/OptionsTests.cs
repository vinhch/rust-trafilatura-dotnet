using System.Text;
using System.Text.Json;
using Xunit;

namespace RustTrafilatura.Tests;

/// <summary>
/// The request side and the response's metadata side: every option key, the header's own top-level
/// keys, and what the native library returns when only some response fields were asked for.
/// </summary>
public sealed class OptionsTests
{
    /// <summary>
    /// An unset option takes the core's own default rather than a value this layer invented, so the
    /// extraction that leaves the options object out and the one that sends an empty one agree. The
    /// header is asserted too, because "produce identical JSON" is a claim about the request.
    /// </summary>
    [Fact]
    public void DefaultOptions_Equal_CoreDefaults()
    {
        var omitted = Extractor.ExtractFromBytes(Fixtures.Article, null, TestContext.Current.CancellationToken);
        var explicitDefaults = Extractor.ExtractFromBytes(Fixtures.Article, new ExtractionOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(omitted.ContentText, explicitDefaults.ContentText);
        Assert.Equal(omitted.Metadata!.Title, explicitDefaults.Metadata!.Title);

        // An empty options object is written as `{}` rather than as null or as nothing at all.
        var defaults = Request.HeaderJson(new ExtractionOptions());
        Assert.Empty(defaults.GetProperty("options").EnumerateObject());
        Assert.False(defaults.TryGetProperty("responseFields", out _));

        // And no options at all writes no options key, so the only default is the native side's.
        var withoutOptions = Request.HeaderJson(null);
        Assert.False(withoutOptions.TryGetProperty("options", out _));
        Assert.Equal(defaults.GetProperty("schemaVersion").GetInt32(), withoutOptions.GetProperty("schemaVersion").GetInt32());
    }

    [Fact]
    public void Metadata_Date_IsNull_WhenAbsent()
    {
        var result = Extractor.ExtractFromBytes(Fixtures.NoDate, new ExtractionOptions { ResponseFields = ["metadata"] }, TestContext.Current.CancellationToken);

        Assert.Null(result.Metadata!.Date);
    }

    /// <summary>
    /// The response carries `categories` and `tags` as arrays whether or not the page has any, so the
    /// empty case is the member's value and not an absence. It has to be the shared empty array: a
    /// list built for it would be one allocation per call for a member the caller reads as empty.
    /// </summary>
    [Fact]
    public void Empty_Categories_And_Tags_Are_The_Shared_Empty_Array()
    {
        var result = Extractor.ExtractFromBytes(Fixtures.Article, new ExtractionOptions { ResponseFields = ["metadata"] }, TestContext.Current.CancellationToken);

        Assert.Same(Array.Empty<string>(), result.Metadata!.Categories);
        Assert.Same(Array.Empty<string>(), result.Metadata.Tags);
    }

    [Fact]
    public void Extract_FromHtml_Equals_ExtractFromBytes()
    {
        var fromBytes = Extractor.ExtractFromBytes(Fixtures.ArticleWithSoftHyphens, null, TestContext.Current.CancellationToken);
        var fromHtml = Extractor.ExtractFromHtml(Fixtures.ArticleWithSoftHyphensHtml, null, TestContext.Current.CancellationToken);

        Assert.Equal(fromBytes.ContentText, fromHtml.ContentText);
        Assert.Equal(fromBytes.Metadata!.Title, fromHtml.Metadata!.Title);
    }

    [Fact]
    public void Metadata_Fields_Are_Populated()
    {
        var result = Extractor.ExtractFromBytes(Fixtures.Article, new ExtractionOptions { ResponseFields = ["metadata"] }, TestContext.Current.CancellationToken);
        var metadata = result.Metadata!;

        Assert.Equal("Research results", metadata.Title);
        Assert.Equal("Ada Lovelace", metadata.Author);
        Assert.Equal("The research team reports its findings.", metadata.Description);
        Assert.Equal("Example Journal", metadata.Sitename);
        Assert.Equal("en", metadata.Language);
        Assert.Equal("2026-10-08", metadata.Date);
        Assert.Empty(metadata.Categories);
        Assert.Empty(metadata.Tags);
    }

    [Fact]
    public void A_Page_Stating_No_Language_Leaves_Language_Empty()
    {
        var result = Extractor.ExtractFromHtml(Fixtures.NoLanguageHtml, new ExtractionOptions { ResponseFields = ["metadata"] }, TestContext.Current.CancellationToken);
        var metadata = result.Metadata!;

        Assert.Equal("", metadata.Language);
    }

    [Fact]
    public void A_Regional_Lang_Tag_Gives_The_Primary_Subtag()
    {
        var result = Extractor.ExtractFromHtml(Fixtures.RegionalLangHtml, new ExtractionOptions { ResponseFields = ["metadata"] }, TestContext.Current.CancellationToken);
        var metadata = result.Metadata!;

        Assert.Equal("de", metadata.Language);
    }

    [Fact]
    public void NonUtf8_Bytes_AreDetected()
    {
        var result = Extractor.ExtractFromBytes(Fixtures.Windows1252, null, TestContext.Current.CancellationToken);

        Assert.Contains("Caf\u00E9 review", result.ContentText);
        Assert.Contains("Z\u00FCrich", result.ContentText);
    }

    /// <summary>`url` is a header key that reaches the metadata.</summary>
    [Fact]
    public void Url_Reaches_The_Metadata()
    {
        var result = Extractor.ExtractFromBytes(
            Fixtures.Article,
            new ExtractionOptions
            {
                Url = "https://example.org/article",
                ResponseFields = ["metadata"],
            }, TestContext.Current.CancellationToken);

        Assert.Equal("https://example.org/article", result.Metadata!.Url);
    }

    [Fact]
    public void Gzip_Bytes_Are_Decoded()
    {
        var result = Extractor.ExtractFromBytes(Fixtures.Gzip, null, TestContext.Current.CancellationToken);

        Assert.Equal(Extractor.ExtractFromBytes(Fixtures.Article, null, TestContext.Current.CancellationToken).ContentText, result.ContentText);
    }

    /// <summary>
    /// The payload is a page, not text: a result that still carried markup would contain these, so
    /// the extraction asserts on text that only a parsed document can hold.
    /// </summary>
    [Fact]
    public void Extracted_Text_Is_Text_Not_Markup()
    {
        var result = Extractor.ExtractFromBytes(Fixtures.Article, null, TestContext.Current.CancellationToken);

        Assert.DoesNotContain("<article", result.ContentText);
        Assert.DoesNotContain("<p>", result.ContentText);
        Assert.DoesNotContain("</", result.ContentText);
    }

    /// <summary>
    /// Pins the request header's shape: camelCase keys, `responseFields` and `url` at the
    /// top level, every option inside `options`, and no key at all for a
    /// member the caller left unset.
    /// </summary>
    [Fact]
    public void Header_Json_Has_The_Wire_Shape()
    {
        var header = Request.HeaderJson(new ExtractionOptions
        {
            ResponseFields = ["contentText"],
            Url = "https://example.org/article",
            TargetLanguage = "en",
            Focus = ExtractionFocus.FavorRecall,
            HtmlDateMode = HtmlDateMode.Fast,
            BlacklistedAuthors = ["Ada Lovelace"],
            MaxTreeSize = 4000,
            Config = new ExtractionConfig { MinOutputSize = 2 },
        });

        Assert.Equal(2, header.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("https://example.org/article", header.GetProperty("url").GetString());
        Assert.Equal(["contentText"], header.GetProperty("responseFields").EnumerateArray().Select(field => field.GetString()));

        var options = header.GetProperty("options");
        Assert.Equal("en", options.GetProperty("targetLanguage").GetString());
        Assert.Equal("favorRecall", options.GetProperty("focus").GetString());
        Assert.Equal("fast", options.GetProperty("htmlDateMode").GetString());
        Assert.Equal("Ada Lovelace", options.GetProperty("blacklistedAuthors")[0].GetString());
        Assert.Equal(4000, options.GetProperty("maxTreeSize").GetInt64());
        Assert.Equal(2, options.GetProperty("config").GetProperty("minOutputSize").GetInt64());

        // The two header keys are header keys: a copy inside `options` is an unknown key, which the
        // native side rejects outright instead of ignoring.
        Assert.False(options.TryGetProperty("url", out _));
        Assert.False(options.TryGetProperty("responseFields", out _));

        // An unset member is absent, not null and not a value this layer invented.
        Assert.False(options.TryGetProperty("excludeTables", out _));
    }

    /// <summary>
    /// Pins the header's bytes for one fixed option set. The literal was recorded from the
    /// reflection-based serializer before the source-generated one replaced it, so it measures the
    /// contract as it was rather than restating the new implementation; the test runs on both assets,
    /// where the enum spellings come from different code. Both enums are spelled away from their
    /// defaults and a header key, a string, a bool, a number and a nested object are present, so a
    /// reordered key, a quoting change or an enum spelling cannot pass unnoticed.
    /// </summary>
    [Fact]
    public void Header_Json_Is_Identical_Across_TargetFrameworks()
    {
        const string Expected =
            """{"schemaVersion":2,"url":"https://example.test/page","responseFields":["contentText"],"options":{"targetLanguage":"en","focus":"favorPrecision","excludeComments":true,"maxTreeSize":4000,"htmlDateMode":"extensive","config":{"minOutputSize":2}}}""";

        var header = Request.Header(new ExtractionOptions
        {
            ResponseFields = ["contentText"],
            Url = "https://example.test/page",
            TargetLanguage = "en",
            Focus = ExtractionFocus.FavorPrecision,
            HtmlDateMode = HtmlDateMode.Extensive,
            ExcludeComments = true,
            MaxTreeSize = 4000,
            Config = new ExtractionConfig { MinOutputSize = 2 },
        });

        Assert.Equal(Encoding.UTF8.GetBytes(Expected), header);
    }

    /// <summary>
    /// A value outside the declared members has no spelling the core accepts, so it has to cross as the
    /// number the caller cast: the core then rejects that request, while a substituted name would be a
    /// different request it answers. Both assets must produce those same bytes, which is why the
    /// expectation is one literal asserted on each of them.
    /// </summary>
    [Fact]
    public void Header_Json_Is_Identical_Across_TargetFrameworks_For_Unknown_Enum_Values()
    {
        const string Expected =
            """{"schemaVersion":2,"options":{"focus":99,"htmlDateMode":42}}""";

        var header = Request.Header(new ExtractionOptions
        {
            Focus = (ExtractionFocus)99,
            HtmlDateMode = (HtmlDateMode)42,
        });

        Assert.Equal(Encoding.UTF8.GetBytes(Expected), header);
    }

    /// <summary>
    /// The enums travel by name, and these are the names: the native side rejects any other
    /// spelling, so a value it accepts is the only value worth emitting. Every member is asserted
    /// because each asset spells the two enums in its own code (`[JsonStringEnumMemberName]` from
    /// `net9.0` on, the converters in HeaderContext.cs before that) and the two tables can drift.
    /// </summary>
    [Fact]
    public void Enum_Options_Use_The_Core_Spellings()
    {
        Assert.Equal("balanced", FocusWire(ExtractionFocus.Balanced));
        Assert.Equal("favorRecall", FocusWire(ExtractionFocus.FavorRecall));
        Assert.Equal("favorPrecision", FocusWire(ExtractionFocus.FavorPrecision));

        Assert.Equal("default", DateModeWire(HtmlDateMode.Default));
        Assert.Equal("fast", DateModeWire(HtmlDateMode.Fast));
        Assert.Equal("extensive", DateModeWire(HtmlDateMode.Extensive));

        static string FocusWire(ExtractionFocus focus) =>
            Request.HeaderJson(new ExtractionOptions { Focus = focus })
                .GetProperty("options").GetProperty("focus").GetString()!;

        static string DateModeWire(HtmlDateMode mode) =>
            Request.HeaderJson(new ExtractionOptions { HtmlDateMode = mode })
                .GetProperty("options").GetProperty("htmlDateMode").GetString()!;
    }

    /// <summary>
    /// Putting a header key inside `options` is an unknown key there, which the native side rejects
    /// outright instead of ignoring. Reaching that needs a header no caller of the public surface can
    /// build, so the test makes one through the ABI: the managed side's own header has to keep the
    /// three keys at the top level.
    /// </summary>
    [Fact]
    public void Header_Keys_Are_Unknown_Inside_Options()
    {
        var (code, response) = Interop.Extract(
            Encoding.UTF8.GetBytes("""{"schemaVersion":2,"options":{"url":"https://example.org/article"}}"""),
            Fixtures.Article,
            RawResponse.Read, TestContext.Current.CancellationToken);

        Assert.Equal(2, code);
        using var document = JsonDocument.Parse(response);
        Assert.Equal("InvalidRequest", document.RootElement.GetProperty("error").GetProperty("kind").GetString());
    }

    /// <summary>
    /// The string path marks its payload as text and the byte path sends no key at all, because a
    /// `payloadText` that reads false would still be a key the native side has to accept. The header
    /// is asserted on its own, since the public entry points do not expose the bytes they send.
    /// </summary>
    [Fact]
    public void Html_Path_Sends_PayloadText_And_Byte_Path_Does_Not()
    {
        var text = Request.HeaderJson(new ExtractionOptions(), payloadText: true);
        Assert.True(text.GetProperty("payloadText").GetBoolean());
        Assert.False(text.GetProperty("options").TryGetProperty("payloadText", out _));

        var bytes = Request.HeaderJson(new ExtractionOptions());
        Assert.False(bytes.TryGetProperty("payloadText", out _));
    }
}
