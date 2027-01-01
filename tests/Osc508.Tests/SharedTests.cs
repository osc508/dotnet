using System.Text.Json;
using System.Text.Json.Nodes;

namespace Osc508.Tests;

/// <summary>The spec's shared examples: what a terminal sends, and what a program sends for a tree. replies.json and
/// trees.json are copies of the ones in https://github.com/osc508/spec/tree/main/tests.</summary>
public class SharedTests
{
    private static readonly JsonArray Replies = Load("replies.json");
    private static readonly JsonArray Trees = Load("trees.json");

    private static JsonArray Load(string file) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)))!.AsArray();

    private static TheoryData<string> Names(JsonArray examples)
    {
        var names = new TheoryData<string>();
        foreach (var example in examples)
            names.Add((string)example!["name"]!);
        return names;
    }

    private static JsonNode Find(JsonArray examples, string name) =>
        examples.Single(example => (string)example!["name"]! == name)!;

    public static TheoryData<string> ReplyNames => Names(Replies);

    public static TheoryData<string> TreeNames => Names(Trees);

    [Theory]
    [MemberData(nameof(ReplyNames))]
    public void Reply(string name)
    {
        var example = Find(Replies, name);
        var lines = (bool?)example["node"]?["multiline"] ?? false;
        var scanner = new Scanner();
        var found = new JsonArray();
        foreach (var read in example["reads"]!.AsArray())
        {
            foreach (var sequence in scanner.Scan((string)read!).Sequences)
            {
                if (Wire.Read(sequence) is { } message)
                    found.Add(Describe(message, lines));
            }
        }
        AssertSame(example["expect"], found);
    }

    /// <summary>A message as the examples write it.</summary>
    private static JsonObject Describe(ITerminalEvent message, bool lines)
    {
        switch (message)
        {
            case Capabilities c:
                var capabilities = new JsonObject
                {
                    ["kind"] = "capabilities",
                    ["chunk"] = c.Chunk,
                    ["message"] = c.Message,
                    ["nodes"] = c.Nodes,
                };
                if (c.Key is not null)
                    capabilities["key"] = c.Key;
                return capabilities;
            case Demand demand:
                return new JsonObject { ["kind"] = "demand", ["reason"] = demand.Resync ? 1 : 0 };
            case Idle:
                return new JsonObject { ["kind"] = "idle" };
        }
        var (node, request) = Assert.IsType<NodeAction>(message);
        var action = new JsonObject
        {
            ["kind"] = "action",
            ["node"] = node,
            ["action"] = Osc508.Names.Of(request.Name),
        };
        if (request.CustomId is { } id)
            action["custom_id"] = id;
        if (request.Value is { } value)
            action["value"] = Text.Typed(value, lines);
        if (request.Num is { } num)
            action["num"] = num;
        if (request.Selection is { } selection)
            (action["anchor"], action["focus"]) = (selection.Anchor, selection.Focus);
        return action;
    }

    [Theory]
    [MemberData(nameof(TreeNames))]
    public void SentTree(string name)
    {
        var example = Find(Trees, name);
        var compiler = new Compiler();
        var tree = ReadTree(example["tree"]!);
        Assert.Equal((string)example["format"]!, tree.Format());
        var first = compiler.Compile(tree, 2000);
        AssertSame(example["update"], JsonNode.Parse(Payloads.FullUpdate(first, "t", 1)));
        if (example.AsObject().ContainsKey("then"))
        {
            var second = compiler.Compile(ReadTree(example["then"]!), 2000);
            var change = Payloads.Changes(first, second, 2)?.Update;
            AssertSame(example["change"], change is null ? null : JsonNode.Parse(change));
        }
    }

    private static void AssertSame(JsonNode? expected, JsonNode? actual)
    {
        static JsonNode? Plain(JsonNode? node) => JsonNode.Parse(node?.ToJsonString() ?? "null");
        Assert.True(
            JsonNode.DeepEquals(Plain(expected), Plain(actual)),
            $"Expected {expected?.ToJsonString()}\nbut got  {actual?.ToJsonString()}");
    }

    private static Tree ReadTree(JsonNode json)
    {
        var tree = new Tree(ReadElement(json["root"]!)) { Focus = (string?)json["focus"] };
        if ((string?)json["presentation"] is { } presentation)
            tree.Presentation = Enum.Parse<Presentation>(presentation, ignoreCase: true);
        if (json["region"] is { } region)
            tree.Region = new Region((int)region["rows"]!, (int?)region["cursor"]);
        return tree;
    }

    /// <summary>An element as the examples write it. It fails on a field that it doesn't know.</summary>
    private static Element ReadElement(JsonNode json)
    {
        var element = new Element(Enum.Parse<Role>((string)json["role"]!, ignoreCase: true));
        foreach (var (name, value) in json.AsObject())
        {
            switch (name)
            {
                case "role": break;
                case "key": element.Key = (string?)value; break;
                case "label": element.Label = (string?)value; break;
                case "value": element.Value = (string?)value; break;
                case "description": element.Description = (string?)value; break;
                case "placeholder": element.Placeholder = (string?)value; break;
                case "lang": element.Lang = (string?)value; break;
                case "actions":
                    element.Actions = [.. Strings(value).Select(action =>
                        Enum.Parse<ActionName>(action.Replace("_", ""), ignoreCase: true))];
                    break;
                case "custom_actions":
                    element.CustomActions = [.. value!.AsArray().Select(action =>
                        new CustomAction((int)action!["id"]!, (string)action["label"]!))];
                    break;
                case "selected": element.Selected = (bool?)value; break;
                case "checked":
                    element.Checked = value!.GetValueKind() == JsonValueKind.String ? Checked.Mixed : (bool)value;
                    break;
                case "expanded": element.Expanded = (bool?)value; break;
                case "pressed": element.Pressed = (bool?)value; break;
                case "has_popup": element.HasPopup = Enum.Parse<Popup>((string)value!, ignoreCase: true); break;
                case "orientation":
                    element.Orientation = Enum.Parse<Orientation>((string)value!, ignoreCase: true);
                    break;
                case "busy": element.Busy = (bool)value!; break;
                case "disabled": element.Disabled = (bool)value!; break;
                case "required": element.Required = (bool)value!; break;
                case "invalid": element.Invalid = (bool)value!; break;
                case "secret": element.Secret = (bool)value!; break;
                case "multiline": element.Multiline = (bool)value!; break;
                case "multiselectable": element.Multiselectable = (bool)value!; break;
                case "readonly": element.ReadOnly = (bool)value!; break;
                case "num": element.Num = (double?)value; break;
                case "min": element.Min = (double?)value; break;
                case "max": element.Max = (double?)value; break;
                case "step": element.Step = (double?)value; break;
                case "pos": element.Pos = (int?)value; break;
                case "size": element.Size = (int?)value; break;
                case "level": element.Level = (int?)value; break;
                case "rows": element.Rows = (int?)value; break;
                case "cols": element.Cols = (int?)value; break;
                case "row": element.Row = (int?)value; break;
                case "col": element.Col = (int?)value; break;
                case "live": element.Live = Enum.Parse<Live>((string)value!, ignoreCase: true); break;
                case "selection":
                    element.Selection = new Selection((int)value!["anchor"]!, (int)value["focus"]!);
                    break;
                case "bounds":
                    element.Bounds = new Bounds(
                        (int)value![0]!, (int)value[1]!, (int)value[2]!, (int)value[3]!);
                    break;
                case "labelled_by": element.LabelledBy = Strings(value); break;
                case "described_by": element.DescribedBy = Strings(value); break;
                case "controls": element.Controls = Strings(value); break;
                case "active_descendant": element.ActiveDescendant = (string?)value; break;
                case "children":
                    element.Children = [.. value!.AsArray().Select(child => ReadElement(child!))];
                    break;
                default: throw new InvalidDataException(name);
            }
        }
        return element;
    }

    private static List<string> Strings(JsonNode? json) => [.. json!.AsArray().Select(item => (string)item!)];
}
