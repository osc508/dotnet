// A menu that describes itself with OSC 508, for programs that read the keyboard with Console.ReadKey.
using Osc508;

string[] items = ["Apples", "Bananas", "Cherries", "Dates"];
var current = 0;

var client = new Client("menu", Console.Out.Write);
client.OnDemand = Publish;
client.OnAction = Act;
Console.TreatControlCAsInput = true;
Console.Write("\x1b[?1049h");
try
{
    client.Start();
    Draw();
    while (ReadKey() is var key && key?.KeyChar is not ('q' or '\x3'))
    {
        if (key?.Key is ConsoleKey.UpArrow && current > 0)
            current--;
        else if (key?.Key is ConsoleKey.DownArrow && current < items.Length - 1)
            current++;
        Draw();
    }
}
finally
{
    // This is the thread that reads the input, so it can't wait for the terminal's last messages inside Close.
    client.Close(TimeSpan.Zero);
    for (var tries = 0; !client.Drained && tries < 100; tries++)
    {
        if (Console.KeyAvailable)
            ReadKey();
        else
            Thread.Sleep(10);
    }
    Console.Write("\x1b[?1049l");
}

void Draw()
{
    Console.Write("\x1b[H\x1b[2JFruit");
    for (var i = 0; i < items.Length; i++)
        Console.Write($"\x1b[{i + 2};3H{(i == current ? "\x1b[7m" : "")}{items[i]}\x1b[m");
    // Without OSC 508, a screen reader follows the cursor.
    Console.Write($"\x1b[{current + 2};3H");
    Publish();
}

// Describes what Draw drew.
void Publish()
{
    if (!client.Wanted)
        return;
    var list = new Element(Role.Listbox, "fruit")
    {
        Label = "Fruit",
        Children = [.. items.Select((item, i) => new Element(Role.Option, item)
        {
            Label = item,
            Selected = i == current,
            Pos = i + 1,
            Size = items.Length,
            Actions = [ActionName.Click],
            Bounds = new Bounds(2, i + 1, item.Length, 1),
        })],
    };
    client.Publish(new Tree(list) { Focus = items[current] });
}

void Act(ActionRequest action) => current = Array.IndexOf(items, action.Key);

// Reads a key, or passes one of the terminal's messages on and returns null. .NET decodes the keys it knows, such as
// the arrows, and gives everything else one character at a time.
ConsoleKeyInfo? ReadKey()
{
    var key = Console.ReadKey(intercept: true);
    if (key.KeyChar != '\x1b' || !Console.KeyAvailable)
        return key;
    var sequence = "\x1b" + Console.ReadKey(intercept: true).KeyChar;
    if (sequence != "\x1b[")
        return null;
    while (Console.KeyAvailable && (sequence.Length == 2 || sequence[^1] is >= ' ' and <= '?'))
        sequence += Console.ReadKey(intercept: true).KeyChar;
    client.Feed(sequence);
    return null;
}
