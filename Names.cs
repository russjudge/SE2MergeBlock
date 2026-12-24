namespace SE2MergeBlock;

/// <summary>A name to give back: which merge it comes from, and what the smaller grid was called before it.</summary>
public readonly record struct Tag(string Id, string Name);

/// <summary>
/// Which grid gets which name when a merged grid comes apart. On merging, every merge block of the smaller grid is given
/// a tag with that grid's name; the newest tag is the last one. The tags are kept in the block's own label, which the
/// game saves with the block, so they survive saving, splitting and further merges.
/// </summary>
public static class Names
{
    public const string Nameless = "Grid";
    private const string Mark = "|was:";
    private const int MostTags = 16;

    public static (string Label, List<Tag> Tags) Read(string? label)
    {
        var parts = (label ?? "").Split(Mark);
        var tags = new List<Tag>();
        foreach (var p in parts.Skip(1))
            if (p.IndexOf(':') is > 0 and var at)
                tags.Add(new Tag(p[..at], Uri.UnescapeDataString(p[(at + 1)..])));
        return (parts[0], tags);
    }

    public static string Write(string label, IEnumerable<Tag> tags) =>
        label + string.Concat(tags.TakeLast(MostTags).Select(t => Mark + t.Id + ":" + Uri.EscapeDataString(t.Name)));

    public static string Add(string? label, Tag tag)
    {
        var (rest, tags) = Read(label);
        return Write(rest, tags.Append(tag));
    }

    /// <summary>One grid after the split. Blocks: the tags of each of its merge blocks.
    /// Joints: for each merge block that was face to face with one now on another grid, its tags and the other one's.</summary>
    public sealed record Piece(int Size, List<List<Tag>> Blocks, List<(List<Tag> Mine, List<Tag> Theirs)> Joints);

    /// <summary>For each piece the tag whose name it gets back, or just a name, or null to leave its name alone.</summary>
    public static (string? Name, string? Used)[] Decide(IReadOnlyList<Piece> pieces)
    {
        // A hull without merge blocks says nothing about who was merged with whom.
        if (pieces.Count(p => p.Blocks.Count > 0) < 2)
            return new (string?, string?)[pieces.Count];
        // A tag that all merge blocks of a piece have: the piece is (part of) the grid that had that name.
        var common = pieces.Select(p => p.Blocks.Count == 0 ? [] : p.Blocks[0].Where(t => p.Blocks.All(b => b.Contains(t))).ToList()).ToList();
        // One that every piece has tells them nothing about each other.
        var everywhere = common.SelectMany(c => c).Distinct().Where(t => common.All(c => c.Contains(t))).ToHashSet();
        // Best is a tag nobody else has. Else the piece is the larger part of a grid that was merged once more later:
        // it takes that grid's name along.
        var tags = common.Select((c, i) =>
        {
            var mine = c.Where(t => !everywhere.Contains(t)).ToList();
            var alone = mine.Where(t => !pieces.Where((_, k) => k != i).Any(p => p.Blocks.Any(b => b.Contains(t)))).ToList();
            return (alone.Count > 0 ? alone : mine).Select(t => (Tag?)t).LastOrDefault();
        }).ToArray();
        // Merge blocks added after the merge have no tag; then the two that held each other decide.
        if (tags.All(t => t == null))
            tags = pieces.Select(p => p.Joints.SelectMany(j => j.Mine.Except(j.Theirs)).Select(t => (Tag?)t).LastOrDefault()).ToArray();
        if (tags.Any(t => t != null))
            return tags.Select(t => (t?.Name, t?.Id)).ToArray();
        // Merged before names were remembered: the larger one keeps the name.
        int largest = Enumerable.Range(0, pieces.Count).MaxBy(i => pieces[i].Size);
        return pieces.Select((p, i) => (i != largest && p.Joints.Count > 0 ? Nameless : null, (string?)null)).ToArray();
    }

    /// <summary>What a merge block still has to remember after the split. Used: every name given back. Own: the one its own
    /// grid got back; whatever came after that merge is over for this grid.</summary>
    public static List<Tag> Left(List<Tag> tags, string? own, ICollection<string> used)
    {
        int at = own == null ? -1 : tags.FindIndex(t => t.Id == own);
        return (at < 0 ? tags : tags.Take(at)).Where(t => !used.Contains(t.Id)).ToList();
    }
}
