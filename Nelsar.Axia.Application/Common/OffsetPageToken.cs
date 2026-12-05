using System.Globalization;

namespace Nelsar.Axia.Application.Common;

// Opaque page token backed by a plain integer offset — shared by any service that
// pages a list via Skip/Take (LDAP search results, audit log, ...).
internal static class OffsetPageToken
{
    /// <summary>
    /// Whether <paramref name="pageToken"/> is one this API could have issued: absent, for the
    /// first page, or the digits of a non-negative offset. Anything else is refused by
    /// <see cref="Validation.PagingRules"/> rather than read as the first page — which a client
    /// with a broken token mistook for the next page and requested again, forever.
    /// </summary>
    public static bool IsValid(string? pageToken) => TryParse(pageToken, out _);

    /// <summary>The offset a valid token stands for; 0 for anything else, which validation has
    /// already refused before a handler gets here.</summary>
    public static int Parse(string? pageToken) => TryParse(pageToken, out var offset) ? offset : 0;

    public static string Build(int offset) => offset.ToString(CultureInfo.InvariantCulture);

    private static bool TryParse(string? pageToken, out int offset)
    {
        offset = 0;
        return string.IsNullOrEmpty(pageToken)
            || int.TryParse(pageToken, NumberStyles.None, CultureInfo.InvariantCulture, out offset);
    }
}
