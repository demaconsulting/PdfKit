using System.Collections.ObjectModel;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The reading half of <see cref="PdfOptionalContent"/>: the groups, configurations, display order, and automatic
///     states of <c>/OCProperties</c>, read tolerantly and within bounds, and the value readers the typed model shares.
/// </summary>
public sealed partial class PdfOptionalContent
{
    /// <summary>
    ///     Reads the groups of the <c>/OCGs</c> entry.
    /// </summary>
    /// <param name="value">The entry.</param>
    /// <returns>The groups in order; entries that are not dictionaries or are listed twice are skipped and reported.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private ReadOnlyCollection<PdfOptionalContentGroup> ReadGroups(PdfObject? value)
    {
        var groups = new List<PdfOptionalContentGroup>();
        if (NameTreeReader.TryResolve(value, _resolver) is not PdfArray array)
        {
            AddIssue("The optional content properties have no /OCGs array; the document has no optional content groups.");
            return groups.AsReadOnly();
        }

        for (var index = 0; index < array.Count; index++)
        {
            // The bound keeps hostile files from creating millions of groups
            if (groups.Count >= MaxGroups)
            {
                AddIssue($"The /OCGs array lists more than {MaxGroups} groups; the rest are not read.", nameof(MaxGroups), MaxGroups);
                break;
            }

            var entry = array[index];
            if (NameTreeReader.TryResolve(entry, _resolver) is not PdfDictionary dictionary)
            {
                AddIssue($"Entry {index} of /OCGs is not a group dictionary; it is skipped.");
                continue;
            }

            var id = (entry as PdfReference)?.Id;
            if (_groupsByDictionary.ContainsKey(dictionary) || (id is { } known && _groupsById.ContainsKey(known)))
            {
                AddIssue($"Entry {index} of /OCGs lists a group that is already listed; it is skipped.");
                continue;
            }

            var group = new PdfOptionalContentGroup(dictionary, id, _resolver);
            groups.Add(group);
            _groupsByDictionary[dictionary] = group;
            if (id is { } groupId)
            {
                _groupsById[groupId] = group;
            }
        }

        return groups.AsReadOnly();
    }

    /// <summary>
    ///     Reads the default configuration (<c>/D</c>).
    /// </summary>
    /// <param name="value">The entry, or null.</param>
    /// <returns>The configuration; one in which every group is on when the entry is missing or unusable.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfOptionalContentConfiguration ReadDefaultConfiguration(PdfObject? value)
    {
        if (NameTreeReader.TryResolve(value, _resolver) is PdfDictionary dictionary)
        {
            return ReadConfiguration(dictionary);
        }

        if (value is not null)
        {
            AddIssue("The default configuration (/D) is not a dictionary; every group is treated as on.");
        }

        return new PdfOptionalContentConfiguration(new PdfOptionalContentConfiguration.ConfigurationValues(
            null, null, PdfOptionalContentBaseState.On, null, [], [], [], [], [], null, []));
    }

    /// <summary>
    ///     Reads the alternate configurations (<c>/Configs</c>).
    /// </summary>
    /// <param name="value">The entry, or null.</param>
    /// <returns>The configurations in order; entries that are not dictionaries are skipped and reported.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private ReadOnlyCollection<PdfOptionalContentConfiguration> ReadAlternateConfigurations(PdfObject? value)
    {
        var configurations = new List<PdfOptionalContentConfiguration>();
        if (NameTreeReader.TryResolve(value, _resolver) is not PdfArray array)
        {
            if (value is not null && NameTreeReader.TryResolve(value, _resolver) is not PdfNull)
            {
                AddIssue("The /Configs entry is not an array; no alternate configurations are read.");
            }

            return configurations.AsReadOnly();
        }

        for (var index = 0; index < array.Count; index++)
        {
            if (configurations.Count >= MaxConfigurations)
            {
                AddIssue($"/Configs lists more than {MaxConfigurations} configurations; the rest are not read.", nameof(MaxConfigurations), MaxConfigurations);
                break;
            }

            if (NameTreeReader.TryResolve(array[index], _resolver) is PdfDictionary dictionary)
            {
                configurations.Add(ReadConfiguration(dictionary));
            }
            else
            {
                AddIssue($"Entry {index} of /Configs is not a configuration dictionary; it is skipped.");
            }
        }

        return configurations.AsReadOnly();
    }

    /// <summary>
    ///     Reads one configuration dictionary.
    /// </summary>
    /// <param name="dictionary">The configuration dictionary.</param>
    /// <returns>The configuration.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfOptionalContentConfiguration ReadConfiguration(PdfDictionary dictionary)
    {
        // An unknown base state reads as the default, ON
        var baseState = ReadName(dictionary.Get("BaseState"), _resolver) switch
        {
            { } name when string.Equals(name, "OFF", StringComparison.OrdinalIgnoreCase) => PdfOptionalContentBaseState.Off,
            { } name when string.Equals(name, "Unchanged", StringComparison.OrdinalIgnoreCase) => PdfOptionalContentBaseState.Unchanged,
            _ => PdfOptionalContentBaseState.On,
        };
        var intents = dictionary.ContainsKey("Intent") ? ReadNames(dictionary.Get("Intent"), _resolver) : [];
        return new PdfOptionalContentConfiguration(new PdfOptionalContentConfiguration.ConfigurationValues(
            ReadText(dictionary.Get("Name"), _resolver),
            ReadText(dictionary.Get("Creator"), _resolver),
            baseState,
            intents.Count > 0 ? intents : null,
            ReadGroupList(dictionary.Get("ON"), "/ON"),
            ReadGroupList(dictionary.Get("OFF"), "/OFF"),
            ReadGroupList(dictionary.Get("Locked"), "/Locked"),
            ReadRadioButtonGroups(dictionary.Get("RBGroups")),
            ReadOrder(dictionary.Get("Order")),
            ReadName(dictionary.Get("ListMode"), _resolver),
            ReadAutoStates(dictionary.Get("AS"))));
    }

    /// <summary>
    ///     Reads a list of groups (<c>/ON</c>, <c>/OFF</c>, <c>/Locked</c>, or one radio button group).
    /// </summary>
    /// <param name="value">The entry.</param>
    /// <param name="what">The name of the entry, for issues.</param>
    /// <returns>The listed groups; entries that are not groups of <c>/OCGs</c> are skipped and reported.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private ReadOnlyCollection<PdfOptionalContentGroup> ReadGroupList(PdfObject? value, string what)
    {
        if (NameTreeReader.TryResolve(value, _resolver) is not PdfArray array)
        {
            return ReadOnlyCollection<PdfOptionalContentGroup>.Empty;
        }

        var groups = new List<PdfOptionalContentGroup>();
        var count = Math.Min(array.Count, MaxGroups);
        if (array.Count > MaxGroups)
        {
            AddIssue($"{what} lists more than {MaxGroups} groups; the rest are not read.", nameof(MaxGroups), MaxGroups);
        }

        for (var index = 0; index < count; index++)
        {
            if (FindGroup(array[index]) is { } group)
            {
                groups.Add(group);
            }
            else
            {
                AddIssue($"{what} lists an entry that is not a group of /OCGs; it is skipped.");
            }
        }

        return groups.AsReadOnly();
    }

    /// <summary>
    ///     Reads the radio button groups (<c>/RBGroups</c>).
    /// </summary>
    /// <param name="value">The entry.</param>
    /// <returns>The sets of groups; empty when the entry is absent.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private ReadOnlyCollection<IReadOnlyList<PdfOptionalContentGroup>> ReadRadioButtonGroups(PdfObject? value)
    {
        if (NameTreeReader.TryResolve(value, _resolver) is not PdfArray array)
        {
            return ReadOnlyCollection<IReadOnlyList<PdfOptionalContentGroup>>.Empty;
        }

        var sets = new List<IReadOnlyList<PdfOptionalContentGroup>>();
        for (var index = 0; index < Math.Min(array.Count, MaxGroups); index++)
        {
            sets.Add(ReadGroupList(array[index], "/RBGroups"));
        }

        return sets.AsReadOnly();
    }

    /// <summary>
    ///     Reads the display order (<c>/Order</c>).
    /// </summary>
    /// <param name="value">The entry.</param>
    /// <returns>The entries; empty when the entry is absent. Deeper or later entries than the bounds are not read.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private List<PdfOptionalContentOrderItem> ReadOrder(PdfObject? value) =>
        NameTreeReader.TryResolve(value, _resolver) is PdfArray array
            ? ReadOrderItems(array, 1, new OrderWalk())
            : [];

    /// <summary>
    ///     Reads the entries of one level of the display order.
    /// </summary>
    /// <remarks>
    ///     A group or a text label is an entry. An array that follows an entry lists the entries nested under it; an
    ///     array that starts with a text label is a labeled list, which is one entry with that label. The recursion is
    ///     bounded by <see cref="MaxOrderDepth"/> and the number of entries by <see cref="MaxOrderNodes"/>.
    /// </remarks>
    /// <param name="array">The level.</param>
    /// <param name="depth">The depth of the level (1 for the top).</param>
    /// <param name="walk">The count of entries read so far.</param>
    /// <returns>The entries of the level.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private List<PdfOptionalContentOrderItem> ReadOrderItems(PdfArray array, int depth, OrderWalk walk)
    {
        var items = new List<PdfOptionalContentOrderItem>();
        foreach (var element in array)
        {
            if (++walk.Nodes > MaxOrderNodes)
            {
                AddIssue($"The /Order array has more than {MaxOrderNodes} entries; the rest are not read.", nameof(MaxOrderNodes), MaxOrderNodes);
                break;
            }

            switch (NameTreeReader.TryResolve(element, _resolver))
            {
                case PdfString label:
                    items.Add(new PdfOptionalContentOrderItem(null, label.ToText(), []));
                    break;

                case PdfDictionary dictionary:
                    if ((FindGroup(element) ?? FindGroup(dictionary)) is { } group)
                    {
                        items.Add(new PdfOptionalContentOrderItem(group, null, []));
                    }
                    else
                    {
                        AddIssue("The /Order array lists an entry that is not a group of /OCGs; it is skipped.");
                    }

                    break;

                case PdfArray nested:
                    if (depth >= MaxOrderDepth)
                    {
                        AddIssue($"The /Order array is nested deeper than {MaxOrderDepth} levels; deeper entries are not read.", nameof(MaxOrderDepth), MaxOrderDepth);
                        break;
                    }

                    AddNestedOrder(items, nested, ReadOrderItems(nested, depth + 1, walk));
                    break;
            }
        }

        return items;
    }

    /// <summary>
    ///     Adds the entries of a nested order array to a level.
    /// </summary>
    /// <param name="items">The entries of the level so far.</param>
    /// <param name="nested">The nested array as written.</param>
    /// <param name="children">The entries read from <paramref name="nested"/>.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void AddNestedOrder(List<PdfOptionalContentOrderItem> items, PdfArray nested, List<PdfOptionalContentOrderItem> children)
    {
        if (children.Count == 0)
        {
            return;
        }

        var labeled = nested.Count > 0 && NameTreeReader.TryResolve(nested[0], _resolver) is PdfString;
        if (labeled)
        {
            // A labeled list is one entry: the label with the entries that follow it
            items.Add(children[0] with { Children = children.Skip(1).ToArray() });
        }
        else if (items.Count > 0)
        {
            // Otherwise the array nests under the entry before it
            items[^1] = items[^1] with { Children = [.. items[^1].Children, .. children] };
        }
        else
        {
            items.Add(new PdfOptionalContentOrderItem(null, null, children.ToArray()));
        }
    }

    /// <summary>
    ///     Reads the automatic state entries (<c>/AS</c>).
    /// </summary>
    /// <param name="value">The entry.</param>
    /// <returns>The entries in order; empty when the entry is absent. Entries that are not dictionaries are skipped.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private ReadOnlyCollection<PdfOptionalContentAutoState> ReadAutoStates(PdfObject? value)
    {
        if (NameTreeReader.TryResolve(value, _resolver) is not PdfArray array)
        {
            return ReadOnlyCollection<PdfOptionalContentAutoState>.Empty;
        }

        var entries = new List<PdfOptionalContentAutoState>();
        for (var index = 0; index < Math.Min(array.Count, MaxGroups); index++)
        {
            if (NameTreeReader.TryResolve(array[index], _resolver) is not PdfDictionary dictionary)
            {
                AddIssue($"Entry {index} of /AS is not a dictionary; it is skipped.");
                continue;
            }

            PdfOptionalContentEvent? eventKind = ReadName(dictionary.Get("Event"), _resolver) switch
            {
                "View" => PdfOptionalContentEvent.View,
                "Print" => PdfOptionalContentEvent.Print,
                "Export" => PdfOptionalContentEvent.Export,
                _ => null,
            };
            entries.Add(new PdfOptionalContentAutoState(
                eventKind,
                ReadGroupList(dictionary.Get("OCGs"), "/AS /OCGs"),
                ReadNames(dictionary.Get("Category"), _resolver)));
        }

        return entries.AsReadOnly();
    }

    /// <summary>
    ///     Resolves a value to a dictionary.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The dictionary, or null when the value is absent, unreadable, or of another type.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static PdfDictionary? ReadDictionary(PdfObject? value, IPdfObjectResolver resolver) =>
        NameTreeReader.TryResolve(value, resolver) as PdfDictionary;

    /// <summary>
    ///     Reads a name.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The name's text, or null when the value is not a name.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static string? ReadName(PdfObject? value, IPdfObjectResolver resolver) =>
        (NameTreeReader.TryResolve(value, resolver) as PdfName)?.Value;

    /// <summary>
    ///     Reads a name or an array of names.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The names in order; empty when there are none. Elements that are not names are skipped.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static IReadOnlyList<string> ReadNames(PdfObject? value, IPdfObjectResolver resolver) =>
        NameTreeReader.TryResolve(value, resolver) switch
        {
            PdfName name => [name.Value],
            PdfArray array => array
                .Take(MaxGroups)
                .Select(element => (NameTreeReader.TryResolve(element, resolver) as PdfName)?.Value)
                .OfType<string>()
                .ToArray(),
            _ => [],
        };

    /// <summary>
    ///     Reads a text string.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The decoded text, or null when the value is not a string.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static string? ReadText(PdfObject? value, IPdfObjectResolver resolver) =>
        (NameTreeReader.TryResolve(value, resolver) as PdfString)?.ToText();

    /// <summary>
    ///     Reads a text string or an array of text strings.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The texts in order; empty when there are none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static IReadOnlyList<string> ReadTexts(PdfObject? value, IPdfObjectResolver resolver) =>
        NameTreeReader.TryResolve(value, resolver) switch
        {
            PdfString text => [text.ToText()],
            PdfArray array => array
                .Take(MaxGroups)
                .Select(element => (NameTreeReader.TryResolve(element, resolver) as PdfString)?.ToText())
                .OfType<string>()
                .ToArray(),
            _ => [],
        };

    /// <summary>
    ///     Reads a number.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The number, or null when the value is not a finite number.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static double? ReadNumber(PdfObject? value, IPdfObjectResolver resolver) =>
        NameTreeReader.TryResolve(value, resolver) is PdfNumber number && double.IsFinite(number.ToDouble()) ? number.ToDouble() : null;

    /// <summary>
    ///     Reads a state name: <c>/ON</c> or <c>/OFF</c>.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>True for <c>ON</c>, false for <c>OFF</c>, null for anything else.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static bool? ReadOnOff(PdfObject? value, IPdfObjectResolver resolver) =>
        ReadName(value, resolver) switch
        {
            "ON" => true,
            "OFF" => false,
            _ => null,
        };

    /// <summary>
    ///     The count of display order entries read so far.
    /// </summary>
    private sealed class OrderWalk
    {
        /// <summary>
        ///     Gets or sets the number of entries read.
        /// </summary>
        public int Nodes { get; set; }
    }
}
