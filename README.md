# OSC 508 for .NET

[OSC 508](https://osc508.github.io) is a draft escape sequence protocol that
lets a terminal program describe its interface using semantics similar to ARIA
alongside each frame it draws. OSC 508 support gives assistive technology such
as screen readers access to a semantic tree representation of the UI instead of
a grid of characters.

This library adds OSC 508 support to terminal programs written in C# and other
.NET languages. After each frame, give it an accessibility tree that describes
what's on screen. It sends the terminal only what changed, sends the whole tree
again when the terminal asks, and passes user actions, such as clicks, back to
the program. It needs .NET 8 or later, has no dependencies, works with Native
AOT, and isn't tied to a TUI framework. It follows [draft 0.3.25 of the
spec](https://osc508.github.io/specification/0.3.25/).

```sh
dotnet add package Osc508
```

The protocol is a draft, so expect breaking changes in 0.x releases.

The [API documentation](https://osc508.github.io/libraries/dotnet/latest/) covers every type.

```csharp
using Osc508;

var client = new Client("myapp", Console.Out.Write); // has to keep each call whole
client.OnDemand = app.Redraw;
client.OnAction = action => app.Post(() => app.Act(action));
client.Start();

// For everything the program reads from the terminal:
client.Feed(input);

// After each frame:
if (client.Wanted)
{
    var files = new Element(Role.Listbox, key: "files")
    {
        Label = "Files",
        Children =
        [
            new Element(Role.Option, key: "file:Program.cs")
            {
                Label = "Program.cs, modified",
                Selected = true,
                Pos = 1,
                Size = 1,
                Actions = [ActionName.Click],
            },
        ],
    };
    if (client.Publish(new Tree(files) { Focus = "file:Program.cs" }) is { } error)
        Log(error);
}

// Before handing the terminal to another program, and before exiting:
client.Suspend(); // then client.Resume()
client.Close();
```

[examples/Menu](examples/Menu/Program.cs) is a whole program.

## Handling input

Pass everything your program reads from the terminal through `client.Feed`
before you handle it yourself.

OSC 508 is two-way, so the terminal sends messages back to your program. They
arrive mixed in with key presses. The client needs to see them to know when to
send the accessibility tree, and when the user has clicked something.

`Feed` takes a string or bytes. It returns `true` when the input was for the
client, so your own input handling can skip it:

```csharp
var input = ReadInput();

if (!client.Feed(input))
{
    // Not an OSC 508 message, so handle it as usual.
    HandleKey(input);
}
```

### With Console.ReadKey

`Console.ReadKey` decodes the keys it knows, such as the arrows. It gives you
the terminal's messages one character at a time, starting with Escape, so
collect them before you pass them on. `ReadKey` in
[examples/Menu](examples/Menu/Program.cs) does that. Leave `TextActions` off,
because `Console.ReadKey` loses part of the messages it's for.

This has been tested on Linux. It hasn't been tested on Windows yet, where .NET
reads the keyboard in a different way.

## Text offsets

OSC 508 counts the caret and the selection in code points, but indexes into .NET
strings count UTF-16 units. They differ after characters like emoji, so convert
them with `Selection.FromIndexes` and `Selection.ToIndexes`:

```csharp
new Element(Role.Textbox, key: "search")
{
    Value = text,
    Selection = Selection.FromIndexes(text, caret, caret),
}
```

## Opening other programs and exiting

Some programs hand the terminal over to another one for a while, such as when
lazygit opens your editor to write a commit message. Tell the client before you
do that, and again when you're back:

```csharp
client.Suspend();
OpenEditor();
client.Resume();
```

While the client is suspended, the terminal stops showing your program's
accessibility tree and stops sending it messages. Without this, a screen reader
could keep describing your program while the editor is open, and leftover OSC
508 messages could end up in the editor as if the user had typed them.

Before your program exits, call `client.Close()`, which does the same cleanup.
Disposing of the client does too.

`Suspend` and `Close` wait for the terminal's last messages. That's usually
instant, but can take up to a second. Another thread has to keep passing input
to `client.Feed` until they've finished. If your program reads its input on the
same thread, pass `TimeSpan.Zero`, and then keep reading input until
`client.Drained` is `true`.
