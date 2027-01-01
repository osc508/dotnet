# Changelog

The protocol is a draft, so expect breaking changes in 0.x releases.

## [0.5.1](https://github.com/osc508/dotnet/releases/tag/v0.5.1) - 2027-01-01

- `Orientation` on an element says that it runs another way than is usual for its role, such as `Orientation.Vertical` on a slider that goes up and down. It tells people which arrow keys to press. `Format` writes it as `orientation=vertical`. It needs a terminal that follows draft 0.3.28, and others ignore it.

## [0.5.0](https://github.com/osc508/dotnet/releases/tag/v0.5.0) - 2026-12-31

- **Breaking:** `Hidden` on an element is gone, and the spec no longer has it. Leave the element out of the tree instead, which does the same and sends less.
- `Element.ConnectList` connects a text field to the list that it filters, and says where the focus belongs: on the field while the user types, and on an item once they've gone to it. Programs did this by hand before, and it's easy to get wrong.
- `HasPopup` on an element says that it opens a menu, listbox, tree, grid or dialog, such as `Popup.Menu` on a button that opens a menu. Without it, screen readers don't say that there's a menu. `Format` writes it as `has_popup=menu`. It needs a terminal that follows the next draft of the spec, and others ignore it.
- `LabelText.OneLine` makes text one line for a label: it takes out colors and other escape sequences, box drawing, spinners and the spaces that line things up. `LabelText.Split` splits text that's too long for one label or announcement, at line ends or spaces, where it would be cut off otherwise. Neither happens by itself, because indentation means something in code.
- `Selection.Caret` describes a caret from its index into a string, without giving it twice.
- The documentation says which roles can be required and disabled, and that "mixed" is only for check boxes and menu items that work like them.

## [0.4.1](https://github.com/osc508/dotnet/releases/tag/v0.4.1) - 2026-12-31

- `Hidden` on an element keeps it, and everything inside it, from screen readers. Leaving the element out does the same and sends less, so use it only where that's hard.
- `Bounds.Clip` cuts bounds to the screen or a pane, and gives `null` if nothing of them is left. `Bounds.Union` is the smallest rectangle around two. Programs did this by hand before.

## [0.4.0](https://github.com/osc508/dotnet/releases/tag/v0.4.0) - 2026-12-29

The first release of OSC 508 for .NET. It needs .NET 8 or later, has no dependencies, and isn't tied to a TUI framework. Its version starts at 0.4.0 to match the other libraries that follow the same draft.

It follows [draft 0.3.25 of the spec](https://osc508.github.io/specification/0.3.25/).
