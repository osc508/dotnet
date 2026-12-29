using System.Diagnostics;
using System.Text;

namespace Osc508;

/// <summary>A program's side of a session.</summary>
/// <remarks>Every member can be used from any thread. Callbacks run on the thread that called
/// <see cref="Feed(string)"/>.</remarks>
/// <param name="name">The program's display name.</param>
/// <param name="write">Writes to the terminal, such as <c>Console.Out.Write</c>. Each call is one or more whole
/// sequences, and has to stay whole among the program's own output. Other output can go between calls. It's only given
/// ASCII.</param>
public sealed class Client(string name, Action<string> write) : IDisposable
{
    /// <summary>How many times the terminal can lose its place among incremental updates before the rest of the session
    /// is full ones (§8.4).</summary>
    private const int ResyncsBeforeFull = 3;

    /// <summary>Guards everything below, and is pulsed when <see cref="_fences"/> goes down.</summary>
    private readonly object _lock = new();
    private readonly Compiler _compiler = new();
    private readonly Scanner _scanner = new();
    private bool _asked;
    private bool? _supported;

    /// <summary>The terminal only seemed to say no, by answering a fence first.</summary>
    private bool _assumed;

    /// <summary>Answers to fences that are still to come.</summary>
    private int _fences;
    private bool _suspended;
    private bool _closed;
    private Capabilities _limits = new();
    private volatile bool _wanted;

    /// <summary>The tree the terminal has, or null if it needs a full one.</summary>
    private Compiled? _sent;

    /// <summary>The terminal may have a tree, even if it needs a full one.</summary>
    private bool _shown;

    /// <summary>Incremental updates since the last full one.</summary>
    private int _sinceFull;
    private int _resyncs;
    private long _seq;

    /// <summary>The last message's (§3.3).</summary>
    private int _group;

    /// <summary>Called when the terminal starts wanting trees, or needs a whole one again. Draw a frame and publish its
    /// tree. Set it before <see cref="Start"/>.</summary>
    public Action? OnDemand { get; set; }

    /// <summary>Called when a consumer acts on an element. Without it, the terminal isn't told that actions are welcome.
    /// Set it before <see cref="Start"/>.</summary>
    public Action<ActionRequest>? OnAction { get; set; }

    /// <summary>OSC sequences in the program's input reach <see cref="Feed(string)"/>, and its own input parser doesn't
    /// take them for typing. If not, text actions aren't asked for (§9.3).
    /// Set it before <see cref="Start"/>.</summary>
    public bool TextActions { get; set; }

    /// <summary>Whether the terminal supports the protocol, or null if it hasn't answered yet.</summary>
    public bool? Supported
    {
        get
        {
            lock (_lock)
                return _supported;
        }
    }

    /// <summary>Whether anything is reading trees. It's cheap, so check it before building one.</summary>
    public bool Wanted => _wanted;

    /// <summary>Whether the terminal has answered everything it was asked. After <see cref="Suspend"/> or
    /// <see cref="Close"/>, that means that nothing it sent can reach whatever reads the terminal next.</summary>
    public bool Drained
    {
        get
        {
            lock (_lock)
                return _fences == 0;
        }
    }

    /// <summary>Asks the terminal whether it supports the protocol. The answer comes in through
    /// <see cref="Feed(string)"/>, and starts the session.</summary>
    public void Start()
    {
        lock (_lock)
        {
            if (_asked || _closed)
                return;
            _asked = true;
            Fence(Wire.Query);
        }
    }

    /// <summary>Takes the program's input, which can be split anywhere, and looks for the terminal's messages in it.
    /// </summary>
    /// <returns>Whether the input was nothing but whole messages of the protocol's, so that a program that passes one
    /// sequence at a time can drop those. Others are safe to skip.</returns>
    public bool Feed(string input)
    {
        var callbacks = new List<Action>();
        bool own;
        lock (_lock)
        {
            (var sequences, own) = _scanner.Scan(input);
            foreach (var sequence in sequences)
            {
                if (Receive(sequence) is { } callback)
                    callbacks.Add(callback);
            }
        }
        // Without the lock, so that a callback can wait for another thread that uses the client.
        foreach (var callback in callbacks)
            callback();
        return own;
    }

    /// <inheritdoc cref="Feed(string)"/>
    /// <remarks>This is for programs that read bytes from standard input.</remarks>
    // The protocol's messages are ASCII, so it doesn't matter what the other bytes become.
    public bool Feed(ReadOnlySpan<byte> input) => Feed(Encoding.Latin1.GetString(input));

    /// <summary>Handles a sequence, and returns what to call once the lock is free.</summary>
    private Action? Receive(string sequence)
    {
        if (Wire.IsDeviceAttributes(sequence))
        {
            if (_fences > 0)
            {
                _fences--;
                Monitor.PulseAll(_lock);
            }
            if (_asked && _supported is null)
            {
                _assumed = true;
                _supported = false;
            }
            return null;
        }
        if (Wire.ModeReport(sequence) is { } report)
        {
            var supported = report is 1 or 2;
            if (supported && _supported == false && _assumed)
            {
                // The answer that seemed to mean no was to someone else's question, so the one to this client's is to
                // come.
                _supported = null;
                _fences++;
            }
            _assumed = false;
            if (_asked && _supported is null)
            {
                _supported = supported;
                if (supported && !_suspended && !_closed)
                    Enable();
            }
            return null;
        }
        if (_supported != true || _closed || _suspended)
            return null;
        switch (Wire.Read(sequence))
        {
            case Capabilities capabilities:
                _limits = capabilities;
                return null;
            case Demand demand:
                // Only a terminal that rejected an incremental update counts against them, not a consumer attaching
                // (§8.4).
                if (demand.Resync && _wanted && _sinceFull > 0)
                    _resyncs++;
                // The terminal can ask again about the same one, which counts once.
                _sinceFull = 0;
                _sent = null;
                _wanted = true;
                return OnDemand;
            case Idle:
                _wanted = false;
                _sent = null;
                return null;
            case NodeAction action:
                return Act(action);
            default:
                return null;
        }
    }

    private Action? Act(NodeAction action)
    {
        var request = action.Request;
        // Terminals aren't meant to send actions the element didn't list, so one that does isn't listened to.
        if (OnAction is not { } onAction || _sent?.Placed.GetValueOrDefault(action.Node) is not { } placed)
            return null;
        var listed = request.Name == ActionName.Custom
            ? placed.Custom.Any(custom => custom.Id == request.CustomId)
            : placed.Actions.Contains(request.Name);
        if (!listed)
            return null;
        request = request with
        {
            Key = placed.Key,
            Value = request.Value is null ? null : Text.Typed(request.Value, placed.Lines),
        };
        return () => onAction(request);
    }

    /// <summary>Sends what has changed since the last tree. It does nothing if nothing has, or if no one wants trees.
    /// </summary>
    /// <returns>Null, or the reason if the tree can't be sent. The terminal then still has the last one that could. It
    /// isn't thrown, because that would stop the program only for the people whose assistive technology reads the tree.
    /// </returns>
    public TreeError? Publish(Tree tree)
    {
        lock (_lock)
        {
            if (!_wanted)
                return null;
            try
            {
                Send(tree);
                return null;
            }
            catch (TreeException error)
            {
                return new TreeError(error.Code);
            }
        }
    }

    private void Send(Tree tree)
    {
        var after = _compiler.Compile(tree, _limits.Nodes);
        string? update = null;
        if (_sent is not null)
        {
            if (Payloads.Changes(_sent, after, _seq + 1) is not { } changes)
                return;
            if (!changes.Everything && _resyncs < ResyncsBeforeFull)
                update = changes.Update;
        }
        var full = update is null;
        update ??= Payloads.FullUpdate(after, name, _seq + 1);
        if (Encoding.UTF8.GetByteCount(update) > _limits.Message)
            throw new TreeException(TreeErrorCode.TooLarge);
        Send(full ? "t=update:f=1" : "t=update", update);
        _seq++;
        _sent = after;
        _shown = true;
        _sinceFull = full ? 0 : _sinceFull + 1;
    }

    /// <summary>Says that there's no tree right now, such as on a screen the program can't describe yet (§4). Consumers
    /// go back to the terminal's text, and the session goes on, so publish a tree again when there is one. It does
    /// nothing if the terminal has no tree, or if no one wants trees.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            if (!_wanted || !_shown)
                return;
            write(Wire.Clear(_limits.Key));
            _sent = null;
            _shown = false;
            _sinceFull = 0;
        }
    }

    /// <summary>Asks for something to be said that isn't on screen as an element, such as "Copied to clipboard" (§4).
    /// Where it is on screen, use a <see cref="Role.Status"/> element. It does nothing if no one wants trees.</summary>
    /// <param name="text">What to say.</param>
    /// <param name="priority">How soon to say it.</param>
    public void Announce(string text, Priority priority = Priority.Polite)
    {
        lock (_lock)
        {
            if (_wanted)
                Send("t=announce", Payloads.Announcement(text, priority));
        }
    }

    private void Send(string parameters, string payload)
    {
        _group = (_group + 1) & int.MaxValue;
        foreach (var sequence in Wire.ToSequences(parameters, payload, _group, _limits))
            write(sequence);
    }

    /// <summary>Ends the session before the program hands the terminal to another, such as an editor, or stops itself
    /// (§6.4).</summary>
    /// <remarks>It waits until the terminal has sent its last messages for the session (§6.6). Another thread has to
    /// keep passing input to <see cref="Feed(string)"/> until then. A program that reads its input on this thread can
    /// pass <see cref="TimeSpan.Zero"/>, and then read input until <see cref="Drained"/> is true.</remarks>
    /// <param name="timeout">How long to wait at most. A second if it's left out.</param>
    /// <returns>Whether the terminal has sent its last messages.</returns>
    public bool Suspend(TimeSpan? timeout = null)
    {
        lock (_lock)
        {
            if (!_suspended && !_closed)
                End();
            _suspended = true;
            return Drain(timeout);
        }
    }

    /// <summary>Starts a session again after <see cref="Suspend"/>.</summary>
    public void Resume()
    {
        lock (_lock)
        {
            if (!_suspended || _closed)
                return;
            _suspended = false;
            if (_supported == true)
                Enable();
        }
    }

    /// <summary>Ends the session for good. It waits like <see cref="Suspend"/> does.</summary>
    /// <param name="timeout">How long to wait at most. A second if it's left out.</param>
    /// <returns>Whether the terminal has sent its last messages.</returns>
    public bool Close(TimeSpan? timeout = null)
    {
        lock (_lock)
        {
            if (!_suspended && !_closed)
                End();
            _closed = true;
            return Drain(timeout);
        }
    }

    /// <summary>Does the same as <see cref="Close"/>, unless the session is closed already.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (!_closed)
                Close();
        }
    }

    private void Enable()
    {
        var actions = OnAction is not null;
        write(Wire.Enable(actions, actions && TextActions));
    }

    /// <summary>Resets the mode, and forgets the session, because the terminal does too.</summary>
    private void End()
    {
        _limits = new Capabilities();
        _wanted = false;
        _sent = null;
        _shown = false;
        _sinceFull = 0;
        _resyncs = 0;
        if (_supported == true)
            Fence(Wire.Disable);
    }

    /// <summary>Sends a message and then something that every terminal answers.</summary>
    private void Fence(string message)
    {
        _fences++;
        write(message + Wire.Fence);
    }

    private bool Drain(TimeSpan? timeout)
    {
        var limit = timeout ?? TimeSpan.FromSeconds(1);
        var started = Stopwatch.GetTimestamp();
        while (_fences > 0)
        {
            var left = limit - Stopwatch.GetElapsedTime(started);
            if (limit == Timeout.InfiniteTimeSpan)
                Monitor.Wait(_lock);
            else if (left <= TimeSpan.Zero)
                return false;
            else
                Monitor.Wait(_lock, left);
        }
        return true;
    }
}
