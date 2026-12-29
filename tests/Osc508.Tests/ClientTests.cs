using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Osc508.Tests;

/// <summary>A client, and a terminal at the other end of its escape sequences.</summary>
internal sealed class Fake
{
    private readonly Queue<string> _replies = new();

    public Fake(bool supported = true, bool answers = true, bool textActions = false, Action? onDemand = null)
    {
        Answers = answers;
        Client = new Client("test", data =>
        {
            Written.Add(data);
            if (data.Contains("\x1b[?2508$p") && supported)
                _replies.Enqueue("\x1b[?2508;2$y");
            if (data.Contains("\x1b[c"))
                _replies.Enqueue("\x1b[?62;22c");
        })
        {
            OnDemand = onDemand,
            OnAction = Actions.Add,
            TextActions = textActions,
        };
        Client.Start();
        Reply();
    }

    public Client Client { get; }
    public List<string> Written { get; } = [];
    public List<ActionRequest> Actions { get; } = [];
    private bool Answers { get; }

    public void Reply()
    {
        while (Answers && _replies.TryDequeue(out var reply))
            Client.Feed(reply);
    }

    public List<JsonNode> Updates => Messages("update");

    /// <summary>Which updates are full ones.</summary>
    public IEnumerable<bool> Full => Updates.Select(update => update["full"] is not null);

    public List<JsonNode> Messages(string kind)
    {
        var found = new List<JsonNode>();
        var partial = "";
        foreach (Match match in Regex.Matches(string.Concat(Written), $@"\x1b\]508;t={kind}([^;]*);([^\x1b]*)"))
        {
            partial += match.Groups[2].Value;
            if (match.Groups[1].Value.Contains(":m=1"))
                continue;
            var data = Convert.FromBase64String(partial.PadRight((partial.Length + 3) / 4 * 4, '='));
            found.Add(JsonNode.Parse(data)!);
            partial = "";
        }
        return found;
    }
}

public class ClientTests
{
    private const string Demand = "\x1b[?508;2y";
    private const string Resync = "\x1b[?508;2;1y";

    private static string Encode(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

    private static Tree Files(params string[] labels) => new(new Element(Role.Listbox, "list")
    {
        Label = "Files",
        Children = [.. labels.Select(label =>
            new Element(Role.Option, label) { Label = label, Actions = [ActionName.Click] })],
    })
    {
        Focus = labels[0],
    };

    private static Tree Group(params Element[] children) => new(new Element(Role.Group) { Children = children });

    private static void AssertJson(string expected, JsonNode? actual) =>
        Assert.Equal(JsonNode.Parse(expected)!.ToJsonString(), actual!.ToJsonString());

    [Fact]
    public void SendsOnlyTheQueryToATerminalWithoutTheProtocol()
    {
        var fake = new Fake(supported: false);
        fake.Client.Feed(Demand);
        Assert.Null(fake.Client.Publish(Files("a")));
        Assert.Equal(["\x1b[?2508$p\x1b[c"], fake.Written);
        Assert.False(fake.Client.Supported);
        Assert.False(fake.Client.Wanted);
    }

    [Fact]
    public void RepeatsTheSessionKey()
    {
        var fake = new Fake();
        fake.Written.Clear();
        fake.Client.Feed("\x1b[?508;1;1;4;1024;10000;7;12345;54321;33333y" + Demand);
        fake.Client.Publish(Files("a", "b"));
        var moved = Files("a", "b");
        moved.Focus = "b";
        fake.Client.Publish(moved);
        fake.Client.Announce("hi");
        fake.Client.Clear();
        // The terminal starts a session over if the mode is set again.
        fake.Client.Feed("\x1b[?508;1;1;4;1024;10000;7;1;2;3y" + Demand);
        fake.Client.Publish(Files([.. Enumerable.Range(0, 9).Select(n => n + new string('x', 900))]));
        var written = string.Concat(fake.Written);
        Assert.All(
            [
                "t=update:f=1:k=12345.54321.33333;",
                "t=update:k=12345.54321.33333;",
                "t=announce:k=12345.54321.33333;",
                "t=clear:k=12345.54321.33333\x1b\\",
                "t=update:f=1:k=1.2.3:i=",
            ],
            start => Assert.Contains(start, written));
        Assert.All(fake.Written, sequence => Assert.True(sequence.Contains(":k=") && sequence.Length <= 4096));
        // The next session has its own.
        fake.Client.Suspend(TimeSpan.Zero);
        fake.Client.Resume();
        fake.Client.Feed(Demand);
        fake.Client.Publish(Files("a"));
        Assert.Contains("t=update:f=1;", fake.Written[^1]);
    }

    [Fact]
    public void SendsAFullTreeOnDemandThenOnlyWhatChanged()
    {
        var fake = new Fake(textActions: true);
        Assert.Equal("\x1b[?2508h\x1b[?2509h\x1b[?2510h", fake.Written[1]);
        fake.Client.Publish(Files("a", "b"));
        Assert.Empty(fake.Updates);

        fake.Client.Feed("\x1b[?508;1;1;4;1024;10000;7y" + Demand);
        fake.Client.Publish(Files("a", "b"));
        fake.Client.Publish(Files("a", "b"));
        var moved = Files("a", "b");
        moved.Focus = "b";
        fake.Client.Publish(moved);
        fake.Client.Publish(Files("a", "b", "c"));
        Assert.Equal(3, fake.Updates.Count);
        AssertJson(
            """
            {"seq":1,"full":true,"root":1,"focus":2,"name":"test","presentation":"replace","region":null,"nodes":[
              {"id":1,"role":"listbox","label":"Files","children":[2,3]},
              {"id":2,"role":"option","label":"a","actions":["click"]},
              {"id":3,"role":"option","label":"b","actions":["click"]}
            ]}
            """,
            fake.Updates[0]);
        AssertJson("""{"seq":2,"focus":3}""", fake.Updates[1]);
        Assert.Equal([1, 4], fake.Updates[2]["nodes"]!.AsArray().Select(node => (int)node!["id"]!));
        Assert.Equal(2, (int)fake.Updates[2]["focus"]!);
    }

    [Fact]
    public void ChangingAnElementAfterItWasPublishedIsNoticed()
    {
        var fake = new Fake();
        fake.Client.Feed(Demand);
        var tree = Files("a", "b");
        fake.Client.Publish(tree);
        tree.Root.Children[1].Selected = true;
        fake.Client.Publish(tree);
        AssertJson(
            """{"seq":2,"nodes":[{"id":3,"role":"option","label":"b","actions":["click"],"selected":true}]}""",
            fake.Updates[1]);
    }

    [Theory]
    [InlineData(Resync, "1010101111")]
    [InlineData(Demand, "1010101010")]
    public void StopsSendingChangesIfTheTerminalKeepsLosingThem(string demand, string full)
    {
        var fake = new Fake();
        for (var turn = 0; turn < 5; turn++)
        {
            fake.Client.Feed(turn > 0 ? demand : Demand);
            fake.Client.Publish(Files("a", "b", "c", $"x{turn}"));
            fake.Client.Publish(Files("a", "b", "c", $"y{turn}"));
        }
        Assert.Equal(full, string.Concat(fake.Full.Select(isFull => isFull ? '1' : '0')));
        fake.Client.Feed("\x1b[?508;3y");
        Assert.False(fake.Client.Wanted);
    }

    [Fact]
    public void CountsARepeatedDemandForOneUpdateOnce()
    {
        var fake = new Fake();
        fake.Client.Feed(Demand);
        fake.Client.Publish(Files("a", "x", "y"));
        fake.Client.Publish(Files("b", "x", "y"));
        for (var i = 0; i < 4; i++)
            fake.Client.Feed(Resync);
        fake.Client.Publish(Files("a", "x", "y"));
        fake.Client.Publish(Files("b", "x", "y"));
        Assert.Equal([true, false, true, false], fake.Full);
    }

    [Fact]
    public void NumbersTheChunksOfALongMessage()
    {
        var fake = new Fake();
        fake.Client.Feed(Demand);
        fake.Client.Publish(Files([.. Enumerable.Range(0, 300).Select(n => $"file number {n}")]));
        var chunks = fake.Written.Where(data => data.Contains("t=update")).ToList();
        Assert.True(chunks.Count > 2);
        for (var i = 0; i < chunks.Count; i++)
        {
            Assert.True(chunks[i].Length <= 4096);
            Assert.Matches($@"^\x1b\]508;t=update:f=1:i=1:n={i}(:m=1)?;", chunks[i]);
            Assert.Equal(i < chunks.Count - 1, chunks[i].Contains(":m=1;"));
        }
        Assert.Equal(301, fake.Updates[0]["nodes"]!.AsArray().Count);
    }

    [Fact]
    public void PassesOnTheActionsAnElementListed()
    {
        var fake = new Fake(textActions: true);
        fake.Client.Feed(Demand);
        fake.Client.Publish(Group(
            new Element(Role.Button, "go")
            {
                Label = "Go",
                Actions = [ActionName.Click],
                CustomActions = [new CustomAction(3, "Stage")],
            },
            new Element(Role.Searchbox, "query") { Actions = [ActionName.SetValue, ActionName.SetSelection] }));
        var data = "abc\x1b[?508;4;0;2;1y\x1b[A\x1b[?508;4;0;2;2y\x1b[?508;4;0;2;12;3y\x1b[?508;4;0;2;12;4y"
            + "\x1b[?508;4;0;9;1y"
            + $"\x1b]508;t=action:node=3:do=set_value;{Encode("""{"value":"naïve"}""")}\x1b\\"
            + $"\x1b]508;t=action:node=3:do=set_selection;{Encode("""{"anchor":1,"focus":2}""")}\a";
        Assert.All(data, character => Assert.False(fake.Client.Feed(character.ToString())));
        Assert.Equal(
            [
                new ActionRequest("go", ActionName.Click),
                new ActionRequest("go", ActionName.Custom) { CustomId = 3 },
                new ActionRequest("query", ActionName.SetValue) { Value = "naïve" },
                new ActionRequest("query", ActionName.SetSelection) { Selection = new Selection(1, 2) },
            ],
            fake.Actions);
    }

    [Fact]
    public void TakesBytes()
    {
        var fake = new Fake();
        Assert.True(fake.Client.Feed("\x1b[?508;2y"u8));
        Assert.True(fake.Client.Wanted);
        Assert.False(fake.Client.Feed("é\x1b[?508;3y"u8));
        Assert.False(fake.Client.Wanted);
    }

    [Theory]
    [InlineData(Demand, true)]
    [InlineData(Demand + "\x1b[?508;3y", true)]
    [InlineData("\x1b[?2508;2$y", true)]
    [InlineData("\x1b[?508;9y", true)]
    [InlineData("\x1b]508;t=x;\x1b\\", true)]
    [InlineData("\x1b]508;t=x;\a", true)]
    [InlineData("", false)]
    [InlineData("j", false)]
    [InlineData("j" + Demand, false)]
    [InlineData(Demand + "j", false)]
    [InlineData(Demand + "\x1b", false)]
    [InlineData("\x1b" + Demand, false)]
    [InlineData("\x1b[?62;c", false)]
    [InlineData("\x1b[?2026;2$y", false)]
    [InlineData("\x1b]508;t=x;\x1b[?62;c", false)]
    public void SaysWhetherInputWasOnlyTheProtocols(string data, bool own)
    {
        var client = new Fake().Client;
        // A sequence that was cut short doesn't get in the way of a whole one.
        client.Feed("\x1b[?5");
        Assert.Equal(own, client.Feed(data));
    }

    [Theory]
    [InlineData("\x1b" + Demand)]
    [InlineData("\x1b[1;" + Demand)]
    [InlineData("\x1b]0;title" + Demand)]
    [InlineData("\x1b]0;title\x1b" + Demand)]
    [InlineData("\x1bO" + Demand)]
    public void FindsAMessageAfterASequenceThatWasCutShort(string data)
    {
        foreach (var pieces in new[] { [data], data.Select(c => c.ToString()).ToArray() })
        {
            var fake = new Fake();
            foreach (var piece in pieces)
                fake.Client.Feed(piece);
            Assert.True(fake.Client.Wanted);
        }
    }

    [Fact]
    public void GivesUpOnASequenceThatNeverEnds()
    {
        var fake = new Fake();
        fake.Client.Feed("\x1b]508;" + new string('x', 200_000));
        fake.Client.Feed(new string('x', 10) + Demand);
        Assert.True(fake.Client.Wanted);
    }

    [Fact]
    public void AnnouncesOnlyWhileSomethingIsListening()
    {
        var fake = new Fake();
        fake.Client.Announce("Nobody");
        fake.Client.Feed(Demand);
        fake.Client.Announce("Copied\n2 files");
        fake.Client.Announce("Disk full", Priority.Assertive);
        var messages = fake.Messages("announce");
        Assert.Equal(2, messages.Count);
        AssertJson("""{"text":"Copied 2 files","priority":"polite"}""", messages[0]);
        AssertJson("""{"text":"Disk full","priority":"assertive"}""", messages[1]);
    }

    [Fact]
    public void SuspendsAndResumes()
    {
        var fake = new Fake();
        fake.Client.Feed(Demand);
        Assert.False(fake.Client.Suspend(TimeSpan.Zero));
        Assert.Equal("\x1b[?2508l\x1b[c", fake.Written[^1]);
        fake.Client.Feed(Demand);
        Assert.False(fake.Client.Wanted);
        fake.Reply();
        Assert.True(fake.Client.Drained);
        fake.Client.Resume();
        Assert.Equal("\x1b[?2508h\x1b[?2509h", fake.Written[^1]);
        fake.Client.Feed(Demand);
        Assert.True(fake.Client.Wanted);
        fake.Client.Publish(Files("a"));
        Assert.True(fake.Full.Last());
    }

    [Fact]
    public async Task CloseWaitsForEveryAnswerFromAnotherThread()
    {
        var fake = new Fake(answers: false);
        fake.Client.Feed("\x1b[?2508;2$y");
        var closing = Task.Run(() => fake.Client.Close(TimeSpan.FromSeconds(10)));
        while (fake.Written.Count < 3)
            await Task.Delay(1);
        fake.Client.Feed("\x1b[?62;22c");
        await Task.Delay(50);
        Assert.False(closing.IsCompleted);
        fake.Client.Feed("\x1b[?62;22c");
        Assert.True(await closing.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(["\x1b[?2508h\x1b[?2509h", "\x1b[?2508l\x1b[c"], fake.Written.Skip(1));
    }

    [Fact]
    public void CloseGivesUpOnATerminalThatNeverAnswers() =>
        Assert.False(new Fake(answers: false).Client.Close(TimeSpan.FromMilliseconds(10)));

    [Fact]
    public void DisposingClosesOnce()
    {
        var fake = new Fake();
        fake.Client.Close(TimeSpan.Zero);
        fake.Client.Dispose();
        fake.Client.Dispose();
        Assert.Single(fake.Written, "\x1b[?2508l\x1b[c");
    }

    [Fact]
    public void CallbacksCanUseTheClientFromAnotherThread()
    {
        Fake? fake = null;
        fake = new Fake(onDemand: () =>
        {
            var thread = new Thread(() => fake!.Client.Publish(Files("a")));
            thread.Start();
            Assert.True(thread.Join(5000));
        });
        fake.Client.Feed(Demand);
        Assert.Single(fake.Updates);
    }

    [Fact]
    public void AnAnswerToSomeoneElsesQuestionIsntANo()
    {
        var fake = new Fake(answers: false);
        fake.Client.Feed("\x1b[?62;22c");
        Assert.False(fake.Client.Supported);
        fake.Client.Feed("\x1b[?2508;2$y");
        Assert.True(fake.Client.Supported);
        fake.Client.Close(TimeSpan.Zero);
        fake.Client.Feed("\x1b[?62;22c");
        Assert.False(fake.Client.Drained);
        fake.Client.Feed("\x1b[?62;22c");
        Assert.True(fake.Client.Drained);
    }

    [Fact]
    public void CleansAndCutsTextAndKeepsSecrets()
    {
        var fake = new Fake();
        fake.Client.Feed(Demand);
        fake.Client.Publish(Group(
            new Element(Role.Text) { Label = "a\x1b[31m\nb\ud800" },
            new Element(Role.Text) { Label = new string('é', 2000) },
            new Element(Role.Code) { Value = "one\n\ttwo\r \"\\" },
            new Element(Role.Textbox) { Value = "hunter2", Secret = true, Selection = new Selection(7, 7) },
            new Element(Role.Textbox) { Value = "👋 hi", Selection = new Selection(0, 99) },
            new Element(Role.Textbox) { Value = "" }));
        var nodes = fake.Updates[0]["nodes"]!.AsArray();
        Assert.Equal("a [31m b\ufffd", (string)nodes[1]!["label"]!);
        var cut = (string)nodes[2]!["label"]!;
        Assert.InRange(Encoding.UTF8.GetByteCount(cut), 1020, 1024);
        Assert.EndsWith("é…", cut);
        Assert.Equal("one\n\ttwo  \"\\", (string)nodes[3]!["value"]!);
        AssertJson("""{"id":5,"role":"textbox","secret":true}""", nodes[4]);
        AssertJson("""{"anchor":0,"focus":4}""", nodes[5]!["selection"]);
        AssertJson("""{"id":7,"role":"textbox","value":""}""", nodes[6]);
    }

    [Fact]
    public void SaysWhyATreeCantBeSent()
    {
        var fake = new Fake();
        fake.Client.Feed(Demand);
        var deep = new Element(Role.Text);
        for (var i = 0; i < 70; i++)
            deep = new Element(Role.Group) { Children = [deep] };
        string[] Numbers(int count) => [.. Enumerable.Range(0, count).Select(n => n.ToString())];
        var big = new Element(Role.Code) { Value = new string('x', 16 * 1024) };
        Assert.Equal(TreeErrorCode.TooDeep, fake.Client.Publish(new Tree(deep))?.Code);
        Assert.Equal(TreeErrorCode.TooManyChildren, fake.Client.Publish(Files(Numbers(2001)))?.Code);
        Assert.Equal(TreeErrorCode.TooManyNodes, fake.Client.Publish(Files(Numbers(2000)))?.Code);
        var error = fake.Client.Publish(Group([.. Enumerable.Repeat(big, 20)]));
        Assert.Equal("osc508: the update is larger than the terminal takes", error?.ToString());
        Assert.Empty(fake.Updates);
        Assert.Null(fake.Client.Publish(Files("a")));
        Assert.Single(fake.Updates);
    }

    [Fact]
    public void NamesAnElementAfterItsPlaceIfItsKeyIsTaken()
    {
        var fake = new Fake();
        fake.Client.Feed(Demand);
        fake.Client.Publish(Files("a", "b", "a"));
        fake.Client.Publish(Files("a", "b", "a"));
        Assert.Single(fake.Updates);
        fake.Client.Feed("\x1b[?508;4;0;2;1y\x1b[?508;4;0;4;1y");
        Assert.Equal(["a", "list\0/2"], fake.Actions.Select(action => action.Key));
    }

    [Fact]
    public void SendsOnlyWhatTerminalsTake()
    {
        var fake = new Fake();
        fake.Client.Feed(Demand);
        var tree = Group(
            new Element(Role.ProgressBar)
            {
                Num = double.NaN,
                Min = double.NegativeInfinity,
                Max = double.PositiveInfinity,
                Bounds = new Bounds(-1, 2, 4, 1),
            },
            new Element(Role.Option) { Pos = 0, Size = -3, Row = -1, Col = 0 },
            new Element(Role.Slider) { Num = -0.5, Min = -1, Max = 1, Step = 0.1 },
            new Element((Role)999)
            {
                Actions = [default, ActionName.Custom, (ActionName)99],
                Bounds = new Bounds(int.MaxValue, int.MinValue, int.MaxValue, int.MinValue),
            });
        tree.Region = new Region(4, Cursor: 9);
        fake.Client.Publish(tree);
        AssertJson("""{"rows":4}""", fake.Updates[0]["region"]);
        var nodes = fake.Updates[0]["nodes"]!.AsArray();
        AssertJson("""{"id":2,"role":"progressbar","bounds":[0,2,3,1]}""", nodes[1]);
        AssertJson("""{"id":3,"role":"option","col":0}""", nodes[2]);
        AssertJson("""{"id":4,"role":"slider","num":-0.5,"min":-1,"max":1,"step":0.1}""", nodes[3]);
        AssertJson("""{"id":5,"role":"generic","bounds":[65535,0,65535,0]}""", nodes[4]);

        // More rows than a terminal can have is no region.
        fake.Client.Publish(new Tree(new Element(Role.Group)) { Region = new Region(65536) });
        Assert.True(fake.Updates[1].AsObject().ContainsKey("region"));
        Assert.Null(fake.Updates[1]["region"]);
    }

    [Fact]
    public void WritesNumbersTheSameInEveryCulture()
    {
        var culture = Thread.CurrentThread.CurrentCulture;
        try
        {
            // It writes 0,5 and uses U+2212 for minus.
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("sv-SE");
            var fake = new Fake();
            fake.Client.Feed(Demand);
            fake.Client.Publish(new Tree(new Element(Role.Slider) { Num = -0.5 }));
            Assert.Equal(-0.5, (double)fake.Updates[0]["nodes"]![0]!["num"]!);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = culture;
        }
    }

    [Fact]
    public void TakesControlCharactersOutOfValuesFromOutside()
    {
        var fake = new Fake(textActions: true);
        fake.Client.Feed(Demand);
        fake.Client.Publish(Group(
            new Element(Role.Textbox) { Actions = [ActionName.SetValue] },
            new Element(Role.Textbox) { Multiline = true, Actions = [ActionName.SetValue] }));
        var payload = Encode("""{"value":"ls\n\t\u001b[2J\u009brm\r"}""");
        fake.Client.Feed($"\x1b]508;t=action:node=2:do=set_value;{payload}\x1b\\");
        fake.Client.Feed($"\x1b]508;t=action:node=3:do=set_value;{payload}\x1b\\");
        Assert.Equal(["ls[2Jrm", "ls\n\t[2Jrm"], fake.Actions.Select(action => action.Value));
    }

    [Fact]
    public void ForgetsTheIdsOfElementsThatAreGone()
    {
        var compiler = new Compiler();
        var first = compiler.Compile(Files("kept", "0"), 2000);
        for (var i = 1; i < 6000; i++)
            compiler.Compile(Files("kept", i.ToString()), 2000);
        var last = compiler.Compile(Files("kept", "0"), 2000);
        Assert.Equal(first.Order[..2], last.Order[..2]);
        // Its old id was forgotten along the way.
        Assert.True(last.Order[2] > 6000);
    }

    [Fact]
    public void ClearsTheTreeUntilTheNextOne()
    {
        const string Cleared = "\x1b]508;t=clear\x1b\\";
        var fake = new Fake();
        fake.Client.Feed(Demand);
        fake.Client.Clear(); // There's no tree yet.
        Assert.DoesNotContain(Cleared, fake.Written);
        fake.Client.Publish(Files("a", "x", "y"));
        fake.Client.Publish(Files("b", "x", "y"));
        fake.Client.Feed(Demand); // The terminal still has the old one.
        fake.Client.Clear();
        fake.Client.Clear();
        Assert.Single(fake.Written, Cleared);
        Assert.True(fake.Client.Wanted);
        fake.Client.Publish(Files("b", "x", "y"));
        Assert.Equal([true, false, true], fake.Full);
        fake.Client.Feed("\x1b[?508;3y");
        fake.Client.Clear(); // No one wants trees.
        fake.Client.Suspend(TimeSpan.Zero);
        fake.Client.Resume();
        fake.Client.Feed(Demand);
        fake.Client.Clear(); // A new session has none.
        Assert.Single(fake.Written, Cleared);
    }

    [Fact]
    public void ConvertsSelectionsBetweenStringIndexesAndCodePoints()
    {
        const string Text = "a👋b";
        Assert.Equal(new Selection(1, 2), Selection.FromIndexes(Text, 1, 3));
        Assert.Equal((1, 3), new Selection(1, 2).ToIndexes(Text));
        Assert.Equal(new Selection(0, 3), Selection.FromIndexes(Text, -1, 99));
        Assert.Equal((0, 4), new Selection(-1, 99).ToIndexes(Text));
    }

    [Fact]
    public void FormatsWithoutTheFocusOfAnEmptyKey() =>
        Assert.Equal("text", new Tree(new Element(Role.Text, "")) { Focus = "" }.Format());
}
