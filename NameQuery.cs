using System.IO;
using System.IO.Enumeration;
using System.Text;

namespace MFE;

internal sealed class NameQuery
{
    private readonly List<Func<string, bool, bool>> rules = [];
    public bool Empty => rules.Count == 0;

    public NameQuery(string text)
    {
        var term = new StringBuilder();
        bool quoted = false;
        foreach (char c in text)
        {
            if (c == '"') quoted = !quoted;
            else if (char.IsWhiteSpace(c) && !quoted) Flush();
            else term.Append(c);
        }
        Flush();

        void Flush()
        {
            if (term.Length == 0) return;
            bool exclude = term.Length > 1 && term[0] == '-';
            var value = term.ToString();
            var match = Compile(exclude ? value[1..] : value);
            rules.Add(exclude ? (name, folder) => !match(name, folder) : match);
            term.Clear();
        }
    }

    public bool Matches(string name, bool folder)
    {
        foreach (var rule in rules)
            if (!rule(name, folder)) return false;
        return true;
    }

    private static Func<string, bool, bool> Compile(string term)
    {
        if (term.Equals("folder:", StringComparison.OrdinalIgnoreCase)) return (_, folder) => folder;
        if (term.Equals("file:", StringComparison.OrdinalIgnoreCase)) return (_, folder) => !folder;
        if (term.StartsWith("ext:", StringComparison.OrdinalIgnoreCase))
        {
            var extensions = term[4..].Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(value => "." + value.TrimStart('.')).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return (name, folder) => !folder && extensions.Contains(Path.GetExtension(name));
        }
        if (term.Contains('*') || term.Contains('?'))
            return (name, _) => FileSystemName.MatchesSimpleExpression(term, name);
        return (name, _) => name.Contains(term, StringComparison.OrdinalIgnoreCase);
    }
}
