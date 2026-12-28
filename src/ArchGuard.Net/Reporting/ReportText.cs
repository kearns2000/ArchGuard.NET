using System.Net;
using System.Text;

namespace ArchGuard.Reporting;

internal static class ReportText
{
    public const int DefaultMaxGraphNodes = 80;

    public static string Html(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    public static string MermaidLabel(string? value)
    {
        var text = value ?? string.Empty;
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            builder.Append(c switch
            {
                '"' => '\'',
                '[' => '(',
                ']' => ')',
                '{' => '(',
                '}' => ')',
                '<' => '(',
                '>' => ')',
                '|' => '/',
                '\r' => ' ',
                '\n' => ' ',
                _ => c
            });
        }

        return builder.ToString();
    }

    public static string StableNodeId(string name)
    {
        var sanitised = new string((name ?? string.Empty)
            .Select(c => char.IsLetterOrDigit(c) ? c : '_')
            .ToArray());

        if (sanitised.Length == 0)
        {
            sanitised = "Node";
        }

        if (char.IsDigit(sanitised[0]))
        {
            sanitised = "N_" + sanitised;
        }

        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(name ?? string.Empty)))
            [..8]
            .ToLowerInvariant();
        return sanitised + "_" + hash;
    }
}
