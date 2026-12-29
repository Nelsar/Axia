using System.Text;
using Nelsar.Axia.Contracts.Modules;
using Novell.Directory.Ldap;

namespace Nelsar.Axia.Infrastructure.Identity.Ldif;

/// <summary>
/// Executes parsed RFC 2849 LDIF records against Active Directory, OpenLDAP,
/// Novell eDirectory, or any standard LDAPv3 server.
/// </summary>
internal static class LdifDirectoryExecutor
{
    public static LdifImportResponse Execute(LdapConnectionFactory connectionFactory, LdifImportRequest request)
    {
        var records = LdifParser.Parse(request.LdifContent);

        using var conn = connectionFactory.CreateAdminConnection();
        var dialect = ResolveDialect(conn, request.Dialect);

        var outcomes = new List<LdifRecordOutcome>(records.Count);
        int created = 0, updated = 0, deleted = 0, skipped = 0, failed = 0;

        foreach (var record in records)
        {
            var opName = record.Operation.ToString().ToLowerInvariant();
            try
            {
                var outcome = request.DryRun
                    ? PreviewRecord(conn, record, request.ConflictMode)
                    : ApplyRecord(conn, record, dialect, request.ConflictMode);

                outcomes.Add(outcome);
                switch (outcome.Status)
                {
                    case "created" or "would_add": created++; break;
                    case "updated" or "would_update": updated++; break;
                    case "deleted" or "would_delete": deleted++; break;
                    case "skipped" or "would_skip": skipped++; break;
                    default: failed++; break;
                }
            }
            catch (LdapException ex)
            {
                failed++;
                outcomes.Add(new LdifRecordOutcome(record.Dn, opName, "failed", ex.LdapErrorMessage ?? ex.Message));
            }
            catch (Exception ex)
            {
                failed++;
                outcomes.Add(new LdifRecordOutcome(record.Dn, opName, "failed", ex.Message));
            }
        }

        return new LdifImportResponse(
            dialect.ToString(),
            request.DryRun,
            records.Count,
            created,
            updated,
            deleted,
            skipped,
            failed,
            outcomes);
    }

    internal static LdifDirectoryDialect ResolveDialect(LdapConnection conn, LdifDirectoryDialect requested)
    {
        if (requested != LdifDirectoryDialect.Auto)
            return requested;

        try
        {
            var rootDse = conn.Read("", ["rootDomainNamingContext", "forestFunctionality", "vendorName", "objectClass"]);
            var attrs = rootDse.GetAttributeSet();
            if (attrs.ContainsKey("rootDomainNamingContext") ||
                attrs.ContainsKey("forestFunctionality"))
            {
                return LdifDirectoryDialect.ActiveDirectory;
            }

            var vendor = attrs.TryGetValue("vendorName", out var vendorAttr) ? vendorAttr.StringValue : string.Empty;
            if (vendor.Contains("Novell", StringComparison.OrdinalIgnoreCase) ||
                vendor.Contains("NetIQ", StringComparison.OrdinalIgnoreCase) ||
                vendor.Contains("eDirectory", StringComparison.OrdinalIgnoreCase))
            {
                return LdifDirectoryDialect.NovellEDirectory;
            }

            var objClasses = attrs.TryGetValue("objectClass", out var ocAttr) ? ocAttr.StringValueArray : [];
            if (vendor.Contains("OpenLDAP", StringComparison.OrdinalIgnoreCase) ||
                objClasses.Any(c => string.Equals(c, "OpenLDAProotDSE", StringComparison.OrdinalIgnoreCase)))
            {
                return LdifDirectoryDialect.OpenLdap;
            }
        }
        catch (LdapException)
        {
            // Fall back to generic LDAPv3 if RootDSE is restricted.
        }

        return LdifDirectoryDialect.GenericLdap;
    }

    private static LdifRecordOutcome PreviewRecord(
        LdapConnection conn,
        LdifRecord record,
        LdifConflictMode conflictMode)
    {
        var exists = EntryExists(conn, record.Dn);
        return record.Operation switch
        {
            LdifOperationType.Add when !exists =>
                new LdifRecordOutcome(record.Dn, "add", "would_add"),
            LdifOperationType.Add when conflictMode == LdifConflictMode.Skip =>
                new LdifRecordOutcome(record.Dn, "add", "would_skip", "Entry already exists."),
            LdifOperationType.Add when conflictMode == LdifConflictMode.Update =>
                new LdifRecordOutcome(record.Dn, "add", "would_update", "Entry exists and will be updated."),
            LdifOperationType.Add =>
                new LdifRecordOutcome(record.Dn, "add", "would_fail", "Entry already exists."),
            LdifOperationType.Modify when exists =>
                new LdifRecordOutcome(record.Dn, "modify", "would_update"),
            LdifOperationType.Modify =>
                new LdifRecordOutcome(record.Dn, "modify", "would_fail", "Entry does not exist."),
            LdifOperationType.Delete when exists =>
                new LdifRecordOutcome(record.Dn, "delete", "would_delete"),
            LdifOperationType.Delete when conflictMode == LdifConflictMode.Skip =>
                new LdifRecordOutcome(record.Dn, "delete", "would_skip", "Entry does not exist."),
            _ =>
                new LdifRecordOutcome(record.Dn, "delete", "would_fail", "Entry does not exist.")
        };
    }

    private static LdifRecordOutcome ApplyRecord(
        LdapConnection conn,
        LdifRecord record,
        LdifDirectoryDialect dialect,
        LdifConflictMode conflictMode)
    {
        switch (record.Operation)
        {
            case LdifOperationType.Add:
                var attrs = BuildAttributeSet(record.Attributes, dialect);
                try
                {
                    conn.Add(new LdapEntry(record.Dn, attrs));
                    return new LdifRecordOutcome(record.Dn, "add", "created");
                }
                catch (LdapException ex) when (ex.ResultCode == LdapException.EntryAlreadyExists)
                {
                    if (conflictMode == LdifConflictMode.Skip)
                        return new LdifRecordOutcome(record.Dn, "add", "skipped", "Entry already exists.");

                    if (conflictMode == LdifConflictMode.Fail)
                        return new LdifRecordOutcome(record.Dn, "add", "failed", ex.LdapErrorMessage ?? ex.Message);

                    var replaceMods = BuildReplaceModifications(record.Attributes, dialect);
                    if (replaceMods.Length > 0)
                        conn.Modify(record.Dn, replaceMods);
                    return new LdifRecordOutcome(record.Dn, "add", "updated", "Existing entry updated.");
                }

            case LdifOperationType.Modify:
                var mods = record.Modifications
                    .Select(m =>
                    {
                        var op = m.Action switch
                        {
                            LdifModifyAction.Add => Novell.Directory.Ldap.LdapModification.Add,
                            LdifModifyAction.Replace => Novell.Directory.Ldap.LdapModification.Replace,
                            _ => Novell.Directory.Ldap.LdapModification.Delete
                        };
                        var attr = new LdapAttribute(m.AttributeName);
                        foreach (var val in m.Values)
                            attr.AddValue(EncodeValueForDialect(m.AttributeName, val, dialect));
                        return new Novell.Directory.Ldap.LdapModification(op, attr);
                    })
                    .ToArray();

                conn.Modify(record.Dn, mods);
                return new LdifRecordOutcome(record.Dn, "modify", "updated");

            case LdifOperationType.Delete:
                try
                {
                    conn.Delete(record.Dn);
                    return new LdifRecordOutcome(record.Dn, "delete", "deleted");
                }
                catch (LdapException ex) when (ex.ResultCode == LdapException.NoSuchObject && conflictMode == LdifConflictMode.Skip)
                {
                    return new LdifRecordOutcome(record.Dn, "delete", "skipped", "Entry does not exist.");
                }

            default:
                throw new InvalidOperationException($"Unsupported LDIF operation: {record.Operation}");
        }
    }

    private static LdapAttributeSet BuildAttributeSet(
        IReadOnlyList<LdifAttributeValue> attributes,
        LdifDirectoryDialect dialect)
    {
        var set = new LdapAttributeSet();
        var grouped = attributes.GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var group in grouped)
        {
            var ldapAttr = new LdapAttribute(group.Key);
            foreach (var item in group)
                ldapAttr.AddValue(EncodeValueForDialect(group.Key, item.RawValue, dialect));
            set.Add(ldapAttr);
        }

        // Active Directory convenience: if userPassword was given without unicodePwd, encode unicodePwd.
        if (dialect == LdifDirectoryDialect.ActiveDirectory &&
            set.GetAttribute("unicodePwd") is null &&
            set.GetAttribute("userPassword") is { StringValue: { Length: > 0 } plainPw } &&
            set.GetAttribute("objectClass")?.StringValueArray.Any(c =>
                string.Equals(c, "user", StringComparison.OrdinalIgnoreCase)) == true)
        {
            set.Add(new LdapAttribute("unicodePwd", Encoding.Unicode.GetBytes($"\"{plainPw}\"")));
        }

        return set;
    }

    private static Novell.Directory.Ldap.LdapModification[] BuildReplaceModifications(
        IReadOnlyList<LdifAttributeValue> attributes,
        LdifDirectoryDialect dialect)
    {
        return attributes
            .Where(a => !string.Equals(a.Name, "objectClass", StringComparison.OrdinalIgnoreCase))
            .GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var attr = new LdapAttribute(group.Key);
                foreach (var item in group)
                    attr.AddValue(EncodeValueForDialect(group.Key, item.RawValue, dialect));
                return new Novell.Directory.Ldap.LdapModification(Novell.Directory.Ldap.LdapModification.Replace, attr);
            })
            .ToArray();
    }

    private static byte[] EncodeValueForDialect(string attributeName, byte[] rawValue, LdifDirectoryDialect dialect)
    {
        if (dialect == LdifDirectoryDialect.ActiveDirectory &&
            string.Equals(attributeName, "unicodePwd", StringComparison.OrdinalIgnoreCase))
        {
            // If caller provided plain UTF-8 text rather than already-quoted UTF-16LE bytes, encode it.
            var text = Encoding.UTF8.GetString(rawValue);
            var looksUtf16 = rawValue.Length >= 4 && rawValue.Length % 2 == 0 && rawValue[0] == '"' && rawValue[1] == 0;
            if (!looksUtf16)
                return Encoding.Unicode.GetBytes($"\"{text}\"");
        }

        return rawValue;
    }

    private static bool EntryExists(LdapConnection conn, string dn)
    {
        try
        {
            conn.Read(dn, ["dn"]);
            return true;
        }
        catch (LdapException ex) when (ex.ResultCode == LdapException.NoSuchObject)
        {
            return false;
        }
    }
}
