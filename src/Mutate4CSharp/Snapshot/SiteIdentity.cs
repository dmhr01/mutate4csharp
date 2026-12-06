namespace Microsoft.Mutate4CSharp.Snapshot;

using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Mutate4CSharp.Model;

/// <summary>
/// Builds and parses compact RFC-8259 JSON-array site identity keys for snapshot
/// <c>:outcomes</c> maps:
/// <c>["&lt;file&gt;","&lt;namespace&gt;","&lt;formId&gt;",&lt;start&gt;,&lt;end&gt;,"&lt;original&gt;","&lt;replacement&gt;"]</c>.
/// </summary>
public static class SiteIdentity
{
    /// <summary>
    /// Formats a site's stable outcome key using the workspace-relative <c>/</c>-separated path.
    /// </summary>
    /// <param name="workspaceRoot">The workspace root used to compute the relative path.</param>
    /// <param name="site">The mutation site.</param>
    /// <returns>The compact JSON-array site identity string.</returns>
    public static string Format(string workspaceRoot, MutationSite site)
    {
        ArgumentNullException.ThrowIfNull(workspaceRoot);
        ArgumentNullException.ThrowIfNull(site);
        string relativeFile = SnapshotPaths.NormalizeRelativePath(workspaceRoot, site.File);
        return Format(
            relativeFile,
            site.FormNamespace,
            site.FormId,
            site.Start,
            site.End,
            site.OriginalText,
            site.ReplacementText);
    }

    /// <summary>
    /// Formats a site's stable outcome key from its individual identity fields.
    /// </summary>
    /// <param name="relativeFile">The workspace-relative file path (normalized with <c>/</c>).</param>
    /// <param name="namespace">The dotted enclosing type namespace.</param>
    /// <param name="formId">The EDN form identifier (for example <c>defn/Add</c>).</param>
    /// <param name="start">The inclusive character start offset.</param>
    /// <param name="end">The exclusive character end offset.</param>
    /// <param name="original">The original source slice.</param>
    /// <param name="replacement">The replacement source slice.</param>
    /// <returns>The compact JSON-array site identity string.</returns>
    public static string Format(
        string relativeFile,
        string @namespace,
        string formId,
        int start,
        int end,
        string original,
        string replacement)
    {
        ArgumentNullException.ThrowIfNull(relativeFile);
        ArgumentNullException.ThrowIfNull(@namespace);
        ArgumentNullException.ThrowIfNull(formId);
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(replacement);

        StringBuilder builder = new();
        builder.Append('[');
        AppendJsonString(builder, relativeFile.Replace('\\', '/'));
        builder.Append(',');
        AppendJsonString(builder, @namespace);
        builder.Append(',');
        AppendJsonString(builder, formId);
        builder.Append(',');
        builder.Append(start.ToString(CultureInfo.InvariantCulture));
        builder.Append(',');
        builder.Append(end.ToString(CultureInfo.InvariantCulture));
        builder.Append(',');
        AppendJsonString(builder, original);
        builder.Append(',');
        AppendJsonString(builder, replacement);
        builder.Append(']');
        return builder.ToString();
    }

    /// <summary>
    /// Extracts the file path, namespace, and character start offset from a serialized site identity.
    /// </summary>
    /// <param name="siteId">The serialized site identity string.</param>
    /// <param name="file">The parsed workspace-relative file path.</param>
    /// <param name="namespace">The parsed enclosing type namespace.</param>
    /// <param name="startOffset">The parsed character start offset.</param>
    /// <returns><see langword="true"/> when the identity was a valid 7-element JSON array.</returns>
    public static bool TryParseFields(
        string siteId,
        out string file,
        out string @namespace,
        out int startOffset)
    {
        return TryParseFields(siteId, out file, out @namespace, out _, out startOffset);
    }

    /// <summary>
    /// Extracts the file path, namespace, form identifier, and character start offset from a site
    /// identity.
    /// </summary>
    /// <param name="siteId">The serialized site identity string.</param>
    /// <param name="file">The parsed workspace-relative file path.</param>
    /// <param name="namespace">The parsed enclosing type namespace.</param>
    /// <param name="formId">The parsed EDN form identifier.</param>
    /// <param name="startOffset">The parsed character start offset.</param>
    /// <returns><see langword="true"/> when the identity contains the required fields.</returns>
    public static bool TryParseFields(
        string siteId,
        out string file,
        out string @namespace,
        out string formId,
        out int startOffset)
    {
        file = string.Empty;
        @namespace = string.Empty;
        formId = string.Empty;
        startOffset = -1;
        if (string.IsNullOrEmpty(siteId))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(siteId);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() < 7)
            {
                return false;
            }

            if (root[0].ValueKind != JsonValueKind.String
                || root[1].ValueKind != JsonValueKind.String
                || root[2].ValueKind != JsonValueKind.String
                || root[3].ValueKind != JsonValueKind.Number
                || !root[3].TryGetInt32(out int parsedStart))
            {
                return false;
            }

            file = root[0].GetString()!.Replace('\\', '/');
            @namespace = root[1].GetString()!;
            formId = root[2].GetString()!;
            startOffset = parsedStart;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static void AppendJsonString(StringBuilder builder, string value)
    {
        builder.Append('"');
        foreach (char ch in value)
        {
            switch (ch)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\b':
                    builder.Append("\\b");
                    break;
                case '\f':
                    builder.Append("\\f");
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
                    if (ch < ' ' || ch > '~')
                    {
                        builder.Append("\\u");
                        builder.Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(ch);
                    }

                    break;
            }
        }

        builder.Append('"');
    }
}
