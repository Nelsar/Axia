using System.Text;

namespace Nelsar.Axia.Infrastructure.Identity.Ldif;

public enum LdifOperationType
{
    Add,
    Modify,
    Delete
}

public enum LdifModifyAction
{
    Add,
    Replace,
    Delete
}

public sealed record LdifAttributeValue(string Name, byte[] RawValue, string TextValue);

public sealed record LdifModification(
    LdifModifyAction Action,
    string AttributeName,
    IReadOnlyList<byte[]> Values);

public sealed class LdifRecord
{
    public required string Dn { get; init; }
    public required LdifOperationType Operation { get; init; }
    public List<LdifAttributeValue> Attributes { get; } = [];
    public List<LdifModification> Modifications { get; } = [];
}

/// <summary>
/// RFC 2849 LDIF parser supporting line folding, base64 values (<c>::</c>),
/// entry records, and <c>changetype</c> (<c>add</c>, <c>modify</c>, <c>delete</c>).
/// </summary>
public static class LdifParser
{
    public static IReadOnlyList<LdifRecord> Parse(string ldifContent)
    {
        if (string.IsNullOrWhiteSpace(ldifContent))
            return [];

        var unfolded = UnfoldLines(ldifContent);
        var blocks = SplitBlocks(unfolded);
        var records = new List<LdifRecord>();

        foreach (var block in blocks)
        {
            if (block.Count == 1 && block[0].StartsWith("version:", StringComparison.OrdinalIgnoreCase))
                continue;

            records.Add(ParseBlock(block));
        }

        return records;
    }

    private static List<string> UnfoldLines(string content)
    {
        var rawLines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var result = new List<string>(rawLines.Length);

        foreach (var line in rawLines)
        {
            if (line.Length > 0 && line[0] == ' ' && result.Count > 0)
            {
                // RFC 2849: a single leading space continues the previous line.
                result[^1] += line[1..];
            }
            else
            {
                result.Add(line);
            }
        }

        return result;
    }

    private static List<List<string>> SplitBlocks(List<string> lines)
    {
        var blocks = new List<List<string>>();
        var current = new List<string>();

        foreach (var line in lines)
        {
            if (line.StartsWith('#'))
                continue;

            if (string.IsNullOrWhiteSpace(line))
            {
                if (current.Count > 0)
                {
                    blocks.Add(current);
                    current = [];
                }
                continue;
            }

            current.Add(line);
        }

        if (current.Count > 0)
            blocks.Add(current);

        return blocks;
    }

    private static LdifRecord ParseBlock(List<string> lines)
    {
        var startIndex = 0;
        if (lines[0].StartsWith("version:", StringComparison.OrdinalIgnoreCase))
            startIndex = 1;

        var first = ParseAttrLine(lines[startIndex]);
        if (!string.Equals(first.Name, "dn", StringComparison.OrdinalIgnoreCase))
            throw new FormatException($"LDIF record must start with 'dn:', found '{lines[startIndex]}'.");

        var dn = first.TextValue.Trim();
        if (string.IsNullOrWhiteSpace(dn))
            throw new FormatException("LDIF record has an empty 'dn:'.");

        var index = startIndex + 1;
        var operation = LdifOperationType.Add;
        if (index < lines.Count)
        {
            var maybeChangeType = ParseAttrLine(lines[index]);
            if (string.Equals(maybeChangeType.Name, "changetype", StringComparison.OrdinalIgnoreCase))
            {
                operation = maybeChangeType.TextValue.Trim().ToLowerInvariant() switch
                {
                    "add" => LdifOperationType.Add,
                    "modify" => LdifOperationType.Modify,
                    "delete" => LdifOperationType.Delete,
                    var other => throw new FormatException($"Unsupported LDIF changetype '{other}' for '{dn}'.")
                };
                index++;
            }
        }

        var record = new LdifRecord { Dn = dn, Operation = operation };

        if (operation == LdifOperationType.Delete)
            return record;

        if (operation == LdifOperationType.Add)
        {
            for (; index < lines.Count; index++)
            {
                var attr = ParseAttrLine(lines[index]);
                record.Attributes.Add(attr);
            }
            return record;
        }

        // Modify record: action: attrName \n attrName: val \n ... \n -
        while (index < lines.Count)
        {
            var header = ParseAttrLine(lines[index++]);
            var modAction = header.Name.ToLowerInvariant() switch
            {
                "add" => LdifModifyAction.Add,
                "replace" => LdifModifyAction.Replace,
                "delete" => LdifModifyAction.Delete,
                var other => throw new FormatException($"Invalid modify operation '{other}' in '{dn}'.")
            };

            var targetAttr = header.TextValue.Trim();
            var values = new List<byte[]>();

            while (index < lines.Count && lines[index].Trim() != "-")
            {
                var valAttr = ParseAttrLine(lines[index++]);
                if (!string.Equals(valAttr.Name, targetAttr, StringComparison.OrdinalIgnoreCase))
                    throw new FormatException($"Expected attribute '{targetAttr}' in modify block for '{dn}', found '{valAttr.Name}'.");

                values.Add(valAttr.RawValue);
            }

            if (index < lines.Count && lines[index].Trim() == "-")
                index++;

            record.Modifications.Add(new LdifModification(modAction, targetAttr, values));
        }

        return record;
    }

    private static LdifAttributeValue ParseAttrLine(string line)
    {
        var colon = line.IndexOf(':');
        if (colon <= 0)
            throw new FormatException($"Invalid LDIF line (missing ':'): '{line}'.");

        var name = line[..colon].Trim();
        var rest = line[(colon + 1)..];

        if (rest.StartsWith(':'))
        {
            var b64 = rest[1..].Trim();
            var raw = Convert.FromBase64String(b64);
            return new LdifAttributeValue(name, raw, Encoding.UTF8.GetString(raw));
        }

        var text = rest.TrimStart(' ');
        return new LdifAttributeValue(name, Encoding.UTF8.GetBytes(text), text);
    }
}
