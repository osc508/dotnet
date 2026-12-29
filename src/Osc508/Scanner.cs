using System.Text;

namespace Osc508;

/// <summary>Finds CSI and OSC sequences in input that arrives in pieces.</summary>
internal sealed class Scanner
{
    /// <summary>The longest input sequence worth keeping: a set_value with the longest value there can be, escaped and
    /// in base64.</summary>
    private const int MaxInbound = 6 * 16 * 1024 * 4 / 3 + 256;

    private enum State
    {
        /// <summary>Between sequences.</summary>
        Outside,

        /// <summary>After an escape.</summary>
        Escape,
        Csi,
        Osc,

        /// <summary>After an escape in an OSC sequence, which ends it.</summary>
        OscEscape,
    }

    private State _state;

    /// <summary>The start of a sequence that the input hasn't finished yet.</summary>
    private readonly StringBuilder _partial = new();

    /// <summary>The sequences that end in the input, and whether the input was nothing but whole ones of the protocol's.
    /// </summary>
    public (List<string> Sequences, bool Own) Scan(string data)
    {
        var sequences = new List<string>();
        // How far the input is the protocol's own, and where the current sequence starts in it, or -1 if it started
        // earlier.
        var covered = 0;
        var start = -1;

        void Start(int at)
        {
            _state = State.Escape;
            _partial.Clear().Append('\x1b');
            start = at;
        }

        void End(int at)
        {
            var sequence = _partial.ToString();
            _state = State.Outside;
            _partial.Clear();
            if (start == covered && Wire.IsOwn(sequence))
                covered = at + 1;
            sequences.Add(sequence);
        }

        for (var i = 0; i < data.Length; i++)
        {
            var c = data[i];
            if (_state == State.OscEscape && c != '\\')
            {
                // An escape cuts a sequence short, and may start the next.
                Start(i - 1);
            }
            if (c == '\x1b' && _state != State.Osc)
            {
                Start(i);
                continue;
            }
            if (_state == State.Outside)
                continue;
            if (_state != State.Escape || c is '[' or ']')
                _partial.Append(c);
            switch (_state)
            {
                case State.Escape:
                    _state = c switch { '[' => State.Csi, ']' => State.Osc, _ => State.Outside };
                    break;
                case State.Csi when c is < ' ' or > '?':
                case State.Osc when c == '\a':
                case State.OscEscape:
                    End(i);
                    break;
                case State.Osc when c == '\x1b':
                    _state = State.OscEscape;
                    break;
            }
            if (_partial.Length > MaxInbound)
                _state = State.Outside;
        }
        return (sequences, data.Length > 0 && covered == data.Length);
    }
}
