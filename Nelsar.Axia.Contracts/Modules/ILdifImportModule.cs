namespace Nelsar.Axia.Contracts.Modules;

public enum LdifDirectoryDialect
{
    Auto = 0,
    ActiveDirectory = 1,
    OpenLdap = 2,
    NovellEDirectory = 3,
    GenericLdap = 4
}

public enum LdifConflictMode
{
    Skip = 0,
    Fail = 1,
    Update = 2
}

public sealed class LdifImportRequest
{
    public string LdifContent { get; set; } = string.Empty;
    public LdifDirectoryDialect Dialect { get; set; } = LdifDirectoryDialect.Auto;
    public LdifConflictMode ConflictMode { get; set; } = LdifConflictMode.Skip;
    public bool DryRun { get; set; }
}

public sealed record LdifRecordOutcome(
    string Dn,
    string Operation,
    string Status,
    string? Message = null);

public sealed record LdifImportResponse(
    string DetectedDialect,
    bool DryRun,
    int TotalRecords,
    int CreatedCount,
    int UpdatedCount,
    int DeletedCount,
    int SkippedCount,
    int FailedCount,
    IReadOnlyList<LdifRecordOutcome> Results);

/// <summary>
/// Host capability for importing RFC 2849 LDIF records into the active directory provider
/// (Active Directory, OpenLDAP, Novell eDirectory, or generic LDAPv3).
/// </summary>
public interface ILdifImportModule
{
    Task<LdifImportResponse> ImportAsync(LdifImportRequest request, CancellationToken cancellationToken = default);
}
