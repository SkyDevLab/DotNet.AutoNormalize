using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DotNet.AutoNormalize.Abstractions;
using DotNet.AutoNormalize.Core;
using DotNet.AutoNormalize.Json.Extensions;
using Xunit;

namespace DotNet.AutoNormalize.Json.Tests;

public partial class JsonNormalizationTests
{
    public record CustomerRecord(string FullName, string? Bio, string Password);

    public sealed class CustomJsonNamesDto
    {
        [JsonPropertyName("display_name")]
        public string? DisplayName { get; set; }

        [JsonPropertyName("user_secret")]
        public string? Password { get; set; }

        [JsonPropertyName("raw_code")]
        [PreserveWhitespace]
        public string? CodeBlock { get; set; }

        [JsonPropertyName("untouched_token")]
        [DoNotNormalize]
        public string? ExternalToken { get; set; }
    }

    public sealed class NestedPayloadDto
    {
        public string? Title { get; set; }
        public CustomerRecord? Owner { get; set; }
        public Dictionary<string, string>? Metadata { get; set; }
    }

    [JsonSerializable(typeof(CustomerRecord))]
    [JsonSerializable(typeof(CustomJsonNamesDto))]
    public partial class TestJsonSerializerContext : JsonSerializerContext
    {
    }

    [Fact]
    public void Deserialize_WithSourceGeneratedContext_NormalizesPositionalRecord()
    {
        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = TestJsonSerializerContext.Default
        }.AddAutoNormalize(o =>
        {
            o.TrimStrings = true;
            o.EmptyStringsToNull = true;
            o.UnicodeNormalization = NormalizationForm.FormC;
        });

        // "Cafe\u0301" is NFD decomposed; should normalize to NFC "Café"
        const string json = """
        {
            "FullName": "  Cafe\u0301  ",
            "Bio": "    ",
            "Password": "  my secret  "
        }
        """;

        var result = JsonSerializer.Deserialize(json, typeof(CustomerRecord), options) as CustomerRecord;

        Assert.NotNull(result);
        Assert.Equal("Caf\u00E9", result.FullName);
        Assert.Null(result.Bio);
        Assert.Equal("  my secret  ", result.Password);
    }

    [Fact]
    public void Deserialize_CustomJsonPropertyNames_RespectsAttributesAndSensitiveHeuristics()
    {
        var options = new JsonSerializerOptions().AddAutoNormalize();

        const string json = """
        {
            "display_name": "  Ada Lovelace  ",
            "user_secret": "  p@ss  ",
            "raw_code": "  indented  ",
            "untouched_token": "  tok_123  "
        }
        """;

        var dto = JsonSerializer.Deserialize<CustomJsonNamesDto>(json, options)!;

        Assert.Equal("Ada Lovelace", dto.DisplayName);
        Assert.Equal("  p@ss  ", dto.Password);
        Assert.Equal("  indented  ", dto.CodeBlock);
        Assert.Equal("  tok_123  ", dto.ExternalToken);
    }

    [Fact]
    public void Deserialize_NestedObjectAndDictionary_PreservesDictionaryKeys()
    {
        var options = new JsonSerializerOptions().AddAutoNormalize();

        const string json = """
        {
            "Title": "  Order 42  ",
            "Owner": {
                "FullName": "  Grace Hopper  ",
                "Bio": "",
                "Password": "  cobol  "
            },
            "Metadata": {
                " key_with_spaces ": "  value  "
            }
        }
        """;

        var dto = JsonSerializer.Deserialize<NestedPayloadDto>(json, options)!;

        Assert.Equal("Order 42", dto.Title);
        Assert.NotNull(dto.Owner);
        Assert.Equal("Grace Hopper", dto.Owner.FullName);
        Assert.Null(dto.Owner.Bio);
        Assert.Equal("  cobol  ", dto.Owner.Password);
        Assert.NotNull(dto.Metadata);
        Assert.True(dto.Metadata.ContainsKey(" key_with_spaces "));
    }

    [Fact]
    public void Deserialize_ExcludedType_LeavesAllPropertiesUntouched()
    {
        var normalizeOptions = new AutoNormalizeOptions();
        normalizeOptions.ExcludedTypes.Add(typeof(CustomerRecord));

        var jsonOptions = new JsonSerializerOptions().AddAutoNormalize(normalizeOptions);

        const string json = """
        {
            "FullName": "  Ada  ",
            "Bio": "   ",
            "Password": "  secret  "
        }
        """;

        var result = JsonSerializer.Deserialize<CustomerRecord>(json, jsonOptions)!;

        Assert.Equal("  Ada  ", result.FullName);
        Assert.Equal("   ", result.Bio);
        Assert.Equal("  secret  ", result.Password);
    }
}
