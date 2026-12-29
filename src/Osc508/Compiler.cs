using System.Text;

namespace Osc508;

/// <summary>What the client needs to know about an element that the terminal has.</summary>
internal sealed record Placed(
    string Key, IReadOnlyList<ActionName> Actions, IReadOnlyList<CustomAction> Custom, bool Lines);

/// <summary>A tree with ids. Nodes are kept as their JSON, so a later change to the program's elements can't reach them.
/// </summary>
internal sealed class Compiled
{
    public required uint Root { get; init; }
    public required uint Focus { get; init; }
    public required string Presentation { get; init; }

    /// <summary>As JSON, which is <c>null</c> without one.</summary>
    public required string Region { get; init; }

    /// <summary>The ids in reading order.</summary>
    public List<uint> Order { get; } = [];
    public Dictionary<uint, string> Nodes { get; } = [];
    public Dictionary<uint, Placed> Placed { get; } = [];
}

/// <summary>Gives elements ids that stay the same for as long as their keys do.</summary>
internal sealed class Compiler
{
    // Limits that hold whatever the terminal advertises (§13).
    private const int MaxDepth = 64;
    private const int MaxChildren = 2000;

    private Dictionary<string, uint> _ids = [];
    private uint _last;

    private uint Id(string key)
    {
        if (!_ids.TryGetValue(key, out var id))
            _ids[key] = id = ++_last;
        return id;
    }

    public Compiled Compile(Tree tree, int maxNodes)
    {
        // Ids first, because relationships can point forwards.
        var elements = new List<(Element Element, uint Id, string Key, List<string> Children)>();
        var used = new Dictionary<string, uint>();

        uint Place(Element element, string fallback, int depth)
        {
            if (depth > MaxDepth)
                throw new TreeException(TreeErrorCode.TooDeep);
            if (element.Children.Count > MaxChildren)
                throw new TreeException(TreeErrorCode.TooManyChildren);
            if (used.Count >= maxNodes)
                throw new TreeException(TreeErrorCode.TooManyNodes);
            var key = string.IsNullOrEmpty(element.Key) ? fallback : element.Key;
            // A second element with a key is named after its place, so that the rest of the tree still gets through.
            if (used.ContainsKey(key))
                key = fallback;
            while (used.ContainsKey(key))
                key += "\0";
            var id = used[key] = Id(key);
            var children = new List<string>(element.Children.Count);
            elements.Add((element, id, key, children));
            for (var i = 0; i < element.Children.Count; i++)
                children.Add(Names.Of(Place(element.Children[i], $"{key}\0/{i}", depth + 1)));
            return id;
        }

        uint? Find(string? key) => !string.IsNullOrEmpty(key) && used.TryGetValue(key, out var id) ? id : null;

        List<string> Related(IReadOnlyList<string> keys)
        {
            var ids = new List<string>(keys.Count);
            foreach (var key in keys)
            {
                if (Find(key) is { } id)
                    ids.Add(Names.Of(id));
            }
            return ids;
        }

        var root = Place(tree.Root, "\0root", 1);
        var compiled = new Compiled
        {
            Root = root,
            Focus = Find(tree.Focus) ?? root,
            Presentation = Names.Of(tree.Presentation),
            Region = Region(tree.Region),
        };
        foreach (var (element, id, key, children) in elements)
        {
            var wired = new Wired(element);
            var node = wired.Write(new Json().Add("id", id))
                .List("children", children)
                .List("labelled_by", Related(element.LabelledBy))
                .List("described_by", Related(element.DescribedBy))
                .List("controls", Related(element.Controls))
                .Add("active_descendant", Find(element.ActiveDescendant));
            compiled.Order.Add(id);
            compiled.Nodes[id] = node.ToString();
            compiled.Placed[id] = new Placed(key, wired.Actions, wired.CustomActions, wired.HasLines);
        }
        // Drops ids that have been gone a while, so scrolling through a long history doesn't keep every row of it.
        if (_ids.Count >= 4096 + 4 * used.Count)
            _ids = used;
        return compiled;
    }

    /// <summary>A region that terminals take (§8.6). One without rows, or with more than a terminal can have, is no
    /// region, and a cursor outside it is on the last row.</summary>
    private static string Region(Region? region)
    {
        if (region is not { Rows: >= 1 and <= Wired.MaxCells } some)
            return "null";
        var inside = some.Cursor is { } cursor && cursor >= 0 && cursor < some.Rows;
        return new Json().Add("rows", some.Rows).Add("cursor", inside ? some.Cursor : null).ToString();
    }
}

/// <summary>What the library sends for trees and announcements, before it's put in escape sequences.</summary>
internal static class Payloads
{
    /// <summary>The whole tree, as an update that stands on its own.</summary>
    public static string FullUpdate(Compiled tree, string name, long seq) =>
        new Json()
            .Add("seq", seq)
            .Flag("full", true)
            .Add("root", tree.Root)
            .Add("focus", tree.Focus)
            .Add("name", Text.Clean(name, Wired.MaxText))
            .Add("presentation", tree.Presentation)
            .Raw("region", tree.Region)
            .List("nodes", tree.Order.ConvertAll(id => tree.Nodes[id]))
            .ToString();

    /// <summary>What changed between two trees, and whether it has every node, which makes it no better than a full
    /// update. Null if nothing did. Nodes that have gone are left for the terminal to notice (§8.3).</summary>
    public static (string Update, bool Everything)? Changes(Compiled before, Compiled after, long seq)
    {
        var nodes = new List<string>();
        foreach (var id in after.Order)
        {
            if (before.Nodes.GetValueOrDefault(id) != after.Nodes[id])
                nodes.Add(after.Nodes[id]);
        }
        if (nodes.Count == 0 && before.Root == after.Root && before.Focus == after.Focus
            && before.Presentation == after.Presentation && before.Region == after.Region)
            return null;
        var update = new Json()
            .Add("seq", seq)
            .Add("root", before.Root == after.Root ? null : after.Root)
            .Add("focus", before.Focus == after.Focus ? null : after.Focus)
            .Add("presentation", before.Presentation == after.Presentation ? null : after.Presentation)
            .Raw("region", before.Region == after.Region ? null : after.Region)
            .List("nodes", nodes);
        return (update.ToString(), nodes.Count == after.Order.Count);
    }

    public static string Announcement(string text, Priority priority) =>
        new Json().Add("text", Text.Clean(text, Wired.MaxText)).Add("priority", Names.Of(priority)).ToString();
}
