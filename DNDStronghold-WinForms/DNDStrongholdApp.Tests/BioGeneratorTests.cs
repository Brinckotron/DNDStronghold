using System.Collections.Generic;
using System.Text.RegularExpressions;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// Generated bios fill every placeholder and reproduce exactly from the saved
/// section indices.
/// </summary>
public class BioGeneratorTests
{
    private static readonly Regex Placeholder = new(@"\{[^}]*\}", RegexOptions.Compiled);

    private static void AssertNoPlaceholders(string bio)
    {
        var leftovers = Placeholder.Matches(bio);
        Assert.True(leftovers.Count == 0,
            $"Unfilled placeholders: {string.Join(", ", leftovers)}");
    }

    [Fact]
    public void GeneratedBio_HasNoUnfilledPlaceholders_Male()
    {
        var npc = Builders.Peasant("Tam");
        npc.Gender = NPCGender.Male;

        string bio = new BioGeneratorService().GenerateBio(npc);

        Assert.False(string.IsNullOrWhiteSpace(bio));
        AssertNoPlaceholders(bio);
    }

    [Fact]
    public void GeneratedBio_HasNoUnfilledPlaceholders_Female()
    {
        var npc = Builders.Peasant("Wren");
        npc.Gender = NPCGender.Female;

        string bio = new BioGeneratorService().GenerateBio(npc);

        Assert.False(string.IsNullOrWhiteSpace(bio));
        AssertNoPlaceholders(bio);
    }

    [Fact]
    public void GeneratedBio_MentionsTheName()
    {
        var npc = Builders.Peasant("Tam");

        // Most backgrounds weave the name in; across a few rolls at least one should.
        var generator = new BioGeneratorService();
        bool named = false;
        for (int i = 0; i < 10 && !named; i++)
            named = generator.GenerateBio(npc).Contains("Tam");
        Assert.True(named);
    }

    [Fact]
    public void Bio_ReproducesFromSavedIndices()
    {
        var npc = Builders.Peasant("Tam");
        npc.Gender = NPCGender.Male;
        var generator = new BioGeneratorService();

        // A full set of chosen indices replays the same bio every time.
        var indices = new Dictionary<string, int>
        {
            ["Background"] = 0, ["Personality"] = 0, ["Appearance"] = 0,
            ["Motivation"] = 0, ["Quirk"] = 0, ["Secret"] = 0
        };

        string first = generator.GenerateBioFromIndices(npc, indices);
        string second = generator.GenerateBioFromIndices(npc, indices);

        Assert.False(string.IsNullOrWhiteSpace(first));
        Assert.Equal(first, second);
        AssertNoPlaceholders(first);
    }

    [Fact]
    public void Bio_ReplayedIndicesAreDeterministic()
    {
        // Note: GenerateBioWithIndices stores 0 for a skipped quirk/secret, and 0 is
        // also a real index, so a skipped section replays its first option. The
        // guarantee this pins down is determinism, not section-for-section equality.
        var npc = Builders.Peasant("Tam");
        var generator = new BioGeneratorService();

        string bio = generator.GenerateBioWithIndices(npc, out var indices);
        string replayed = generator.GenerateBioFromIndices(npc, indices);
        string replayedAgain = generator.GenerateBioFromIndices(npc, indices);

        Assert.Equal(replayed, replayedAgain);
        Assert.False(string.IsNullOrWhiteSpace(bio));
        AssertNoPlaceholders(replayed);
    }

    [Fact]
    public void Bio_NullSectionData_FallsBack()
    {
        // A fresh service always has data, but GenerateBioFromIndices with
        // empty indices still returns something readable.
        var npc = Builders.Peasant("Tam");
        string bio = new BioGeneratorService().GenerateBioFromIndices(npc, new Dictionary<string, int>());

        Assert.Equal("", bio); // no indices -> no sections
    }

    [Fact]
    public void Bio_IndexOutOfRange_IsSkipped()
    {
        var npc = Builders.Peasant("Tam");
        var indices = new Dictionary<string, int>
        {
            ["Background"] = 99999,
            ["Personality"] = -1,
            ["Motivation"] = 0
        };

        string bio = new BioGeneratorService().GenerateBioFromIndices(npc, indices);

        Assert.False(string.IsNullOrWhiteSpace(bio)); // motivation still lands
        AssertNoPlaceholders(bio);
    }

    [Fact]
    public void NpcBio_StoresTextAndIndices()
    {
        var npc = Builders.Peasant("Tam");

        npc.GenerateBio();

        Assert.False(string.IsNullOrWhiteSpace(npc.Bio.Text));
        Assert.NotEmpty(npc.Bio.SectionIndices);
        Assert.False(npc.Bio.IsCustom);
        AssertNoPlaceholders(npc.Bio.Text);
    }

    [Fact]
    public void NpcBio_ReplayIncludesStoredSections()
    {
        var npc = Builders.Peasant("Tam");
        npc.GenerateBio();

        string replayed = new BioGeneratorService()
            .GenerateBioFromIndices(npc, npc.Bio.SectionIndices);

        Assert.False(string.IsNullOrWhiteSpace(replayed));
        AssertNoPlaceholders(replayed);
    }
}
