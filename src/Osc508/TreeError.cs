namespace Osc508;

/// <summary>What's wrong with a tree that can't be sent.</summary>
public enum TreeErrorCode
{
    /// <summary>The tree is more than 64 levels deep.</summary>
    TooDeep,

    /// <summary>An element has more than 2000 children.</summary>
    TooManyChildren,

    /// <summary>The tree has more elements than the terminal takes.</summary>
    TooManyNodes,

    /// <summary>The update is larger than the terminal takes.</summary>
    TooLarge,
}

/// <summary>Why a tree can't be sent. These are bugs in the program: the terminal would turn the tree down too, and it
/// still has the last one that could be sent.</summary>
/// <param name="Code">What's wrong.</param>
public sealed record TreeError(TreeErrorCode Code)
{
    /// <summary>What's wrong, in words. It has none of the tree's text in it, so it's safe to log.</summary>
    public string Message => Code switch
    {
        TreeErrorCode.TooDeep => "osc508: the tree is more than 64 levels deep",
        TreeErrorCode.TooManyChildren => "osc508: an element has more than 2000 children",
        TreeErrorCode.TooManyNodes => "osc508: the tree has more nodes than the terminal takes",
        _ => "osc508: the update is larger than the terminal takes",
    };

    /// <summary>The same as <see cref="Message"/>.</summary>
    public override string ToString() => Message;
}

/// <summary>Carries a <see cref="TreeError"/> out of the middle of a tree. It never leaves the library.</summary>
internal sealed class TreeException(TreeErrorCode code) : Exception
{
    public TreeErrorCode Code { get; } = code;
}
