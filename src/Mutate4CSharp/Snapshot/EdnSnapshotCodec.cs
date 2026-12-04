namespace Microsoft.Mutate4CSharp.Snapshot;

using System.Globalization;
using System.Text;
using Microsoft.Mutate4CSharp.Model;

/// <summary>
/// Serializes and deserializes <see cref="NamespaceSnapshot"/> documents using the single-line
/// EDN schema shared with Python <c>mutator</c> and Clojure <c>uml-viewer</c>.
/// </summary>
public static class EdnSnapshotCodec
{
    /// <summary>
    /// Formats a <see cref="NamespaceSnapshot"/> as a deterministic single-line EDN document ending
    /// with <c>\n</c>.
    /// </summary>
    /// <param name="snapshot">The snapshot to serialize.</param>
    /// <returns>The formatted EDN text.</returns>
    public static string Serialize(NamespaceSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        StringBuilder builder = new();
        builder.Append("{:version ");
        builder.Append(snapshot.Version.ToString(CultureInfo.InvariantCulture));
        builder.Append(" :tested-at ");
        AppendEdnString(builder, snapshot.TestedAt);
        builder.Append(" :source ");
        AppendEdnString(builder, snapshot.Source);
        builder.Append(" :namespace ");
        AppendEdnString(builder, snapshot.Namespace);
        builder.Append(" :outcomes {");

        bool firstOutcome = true;
        foreach (KeyValuePair<string, string> entry in snapshot.Outcomes.OrderBy(e => e.Key, StringComparer.Ordinal))
        {
            if (!firstOutcome)
            {
                builder.Append(' ');
            }

            firstOutcome = false;
            AppendEdnString(builder, entry.Key);
            builder.Append(" :");
            builder.Append(entry.Value);
        }

        builder.Append("} :forms [");
        bool firstForm = true;
        foreach (SnapshotForm form in snapshot.Forms)
        {
            if (!firstForm)
            {
                builder.Append(' ');
            }

            firstForm = false;
            AppendForm(builder, form);
        }

        builder.Append("]}\n");
        return builder.ToString();
    }

    /// <summary>
    /// Parses an EDN snapshot document, returning <see langword="null"/> if the document is invalid
    /// or missing required snapshot structure.
    /// </summary>
    /// <param name="text">The EDN text to parse.</param>
    /// <returns>The parsed snapshot, or <see langword="null"/> when invalid.</returns>
    public static NamespaceSnapshot? TryDeserialize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            EdnParser parser = new(text);
            object? value = parser.ReadTopLevel();
            if (value is not Dictionary<string, object?> map)
            {
                return null;
            }

            string? @namespace = AsString(GetMapValue(map, "namespace"));
            if (string.IsNullOrWhiteSpace(@namespace))
            {
                return null;
            }

            int version = AsInt(GetMapValue(map, "version"), 1);
            string testedAt = AsString(GetMapValue(map, "tested-at")) ?? string.Empty;
            string source = (AsString(GetMapValue(map, "source")) ?? string.Empty).Replace('\\', '/');

            Dictionary<string, string> outcomes = new(StringComparer.Ordinal);
            if (GetMapValue(map, "outcomes") is Dictionary<string, object?> rawOutcomes)
            {
                foreach (KeyValuePair<string, object?> entry in rawOutcomes)
                {
                    if (AsString(entry.Value) is { } status)
                    {
                        outcomes[entry.Key] = status;
                    }
                }
            }

            List<SnapshotForm> forms = [];
            if (GetMapValue(map, "forms") is List<object?> rawForms)
            {
                foreach (object? item in rawForms)
                {
                    if (item is Dictionary<string, object?> formMap
                        && TryBuildForm(formMap, source) is { } form)
                    {
                        forms.Add(form);
                    }
                }
            }

            return new NamespaceSnapshot(version, testedAt, source, @namespace, outcomes, forms);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static SnapshotForm? TryBuildForm(Dictionary<string, object?> map, string fallbackSource)
    {
        string? id = AsString(GetMapValue(map, "id"));
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        string kind = AsString(GetMapValue(map, "kind")) ?? (id.StartsWith("defn-/", StringComparison.Ordinal) ? "defn-" : "defn");
        string file = (AsString(GetMapValue(map, "file")) ?? fallbackSource).Replace('\\', '/');
        int line = AsInt(GetMapValue(map, "line"), 0);
        int endLine = AsInt(GetMapValue(map, "end-line"), line);
        string hash = AsString(GetMapValue(map, "hash")) ?? string.Empty;
        int killed = AsInt(GetMapValue(map, "killed"), 0);
        int survived = AsInt(GetMapValue(map, "survived"), 0);
        int uncovered = AsInt(GetMapValue(map, "uncovered"), 0);
        int sites = AsInt(GetMapValue(map, "sites"), 0);
        return new SnapshotForm(id, kind, file, line, endLine, hash, killed, survived, uncovered, sites);
    }

    private static object? GetMapValue(Dictionary<string, object?> map, string key)
    {
        return map.TryGetValue(key, out object? value) ? value : null;
    }

    private static string? AsString(object? value) => value switch
    {
        string text => text,
        EdnKeyword keyword => keyword.Name,
        _ => null,
    };

    private static int AsInt(object? value, int fallback) => value switch
    {
        int number => number,
        long big when big >= int.MinValue && big <= int.MaxValue => (int)big,
        _ => fallback,
    };

    private static void AppendForm(StringBuilder builder, SnapshotForm form)
    {
        builder.Append("{:id ");
        AppendEdnString(builder, form.Id);
        builder.Append(" :kind ");
        AppendEdnString(builder, form.Kind);
        builder.Append(" :file ");
        AppendEdnString(builder, form.File.Replace('\\', '/'));
        builder.Append(" :line ");
        builder.Append(form.Line.ToString(CultureInfo.InvariantCulture));
        builder.Append(" :end-line ");
        builder.Append(form.EndLine.ToString(CultureInfo.InvariantCulture));
        builder.Append(" :hash ");
        AppendEdnString(builder, form.Hash);
        builder.Append(" :killed ");
        builder.Append(form.Killed.ToString(CultureInfo.InvariantCulture));
        builder.Append(" :survived ");
        builder.Append(form.Survived.ToString(CultureInfo.InvariantCulture));
        builder.Append(" :uncovered ");
        builder.Append(form.Uncovered.ToString(CultureInfo.InvariantCulture));
        builder.Append(" :sites ");
        builder.Append(form.Sites.ToString(CultureInfo.InvariantCulture));
        builder.Append('}');
    }

    private static void AppendEdnString(StringBuilder builder, string value)
    {
        builder.Append('"');
        foreach (char ch in value)
        {
            switch (ch)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    builder.Append(ch);
                    break;
            }
        }

        builder.Append('"');
    }

    private sealed record EdnKeyword(string Name);

    private sealed class EdnParser(string source)
    {
        private readonly string _source = source;
        private int _index;

        public object? ReadTopLevel()
        {
            SkipIgnored();
            if (_index >= _source.Length)
            {
                return null;
            }

            object? result = ReadForm();
            SkipIgnored();
            return _index < _source.Length ? throw new FormatException("Unexpected trailing EDN content.") : result;
        }

        private object? ReadForm()
        {
            SkipIgnored();
            if (_index >= _source.Length)
            {
                throw new FormatException("Unexpected end of EDN input.");
            }

            return _source[_index] switch
            {
                '{' => ReadMap(),
                '[' => ReadVector(),
                '"' => ReadString(),
                ':' => ReadKeyword(),
                _ => ReadAtom(),
            };
        }

        private Dictionary<string, object?> ReadMap()
        {
            _index++;
            Dictionary<string, object?> result = new(StringComparer.Ordinal);
            while (true)
            {
                SkipIgnored();
                if (_index >= _source.Length)
                {
                    throw new FormatException("Unterminated EDN map.");
                }

                if (_source[_index] == '}')
                {
                    _index++;
                    return result;
                }

                object? rawKey = ReadForm();
                string key = AsString(rawKey) ?? throw new FormatException("Unsupported EDN map key.");
                object? val = ReadForm();
                result[key] = val;
            }
        }

        private List<object?> ReadVector()
        {
            _index++;
            List<object?> result = [];
            while (true)
            {
                SkipIgnored();
                if (_index >= _source.Length)
                {
                    throw new FormatException("Unterminated EDN vector.");
                }

                if (_source[_index] == ']')
                {
                    _index++;
                    return result;
                }

                result.Add(ReadForm());
            }
        }

        private string ReadString()
        {
            _index++;
            StringBuilder builder = new();
            while (_index < _source.Length)
            {
                char ch = _source[_index++];
                if (ch == '"')
                {
                    return builder.ToString();
                }

                if (ch != '\\')
                {
                    builder.Append(ch);
                    continue;
                }

                if (_index >= _source.Length)
                {
                    throw new FormatException("Unterminated EDN escape.");
                }

                char esc = _source[_index++];
                builder.Append(esc switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    'b' => '\b',
                    'f' => '\f',
                    '"' => '"',
                    '\\' => '\\',
                    _ => esc,
                });
            }

            throw new FormatException("Unterminated EDN string.");
        }

        private EdnKeyword ReadKeyword()
        {
            _index++;
            int start = _index;
            while (_index < _source.Length && !IsTerminator(_source[_index]))
            {
                _index++;
            }

            if (_index == start)
            {
                throw new FormatException("Empty EDN keyword.");
            }

            return new EdnKeyword(_source[start.._index]);
        }

        private object? ReadAtom()
        {
            int start = _index;
            while (_index < _source.Length && !IsTerminator(_source[_index]))
            {
                _index++;
            }

            string token = _source[start.._index];
            return token switch
            {
                "nil" => null,
                "true" => true,
                "false" => false,
                _ when long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long num) => num,
                _ => token,
            };
        }

        private void SkipIgnored()
        {
            while (_index < _source.Length)
            {
                char ch = _source[_index];
                if (char.IsWhiteSpace(ch) || ch == ',')
                {
                    _index++;
                    continue;
                }

                if (ch == ';')
                {
                    while (_index < _source.Length && _source[_index] != '\n')
                    {
                        _index++;
                    }

                    continue;
                }

                break;
            }
        }

        private static bool IsTerminator(char ch) =>
            char.IsWhiteSpace(ch) || ch is '{' or '}' or '[' or ']' or '"' or ',' or ';';
    }
}
