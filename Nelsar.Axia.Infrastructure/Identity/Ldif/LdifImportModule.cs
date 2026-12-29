using Microsoft.AspNetCore.Http;
using Nelsar.Axia.Application.Interfaces;
using Nelsar.Axia.Contracts.Abstractions;
using Nelsar.Axia.Contracts.Modules;
using Nelsar.Axia.Domain.Exceptions;
using Nelsar.Axia.Infrastructure.Identity.Abstractions;

namespace Nelsar.Axia.Infrastructure.Identity.Ldif;

/// <summary>
/// Host implementation of <see cref="ILdifImportModule"/>, scoped per request so it targets
/// the active <c>X-LDAP-Provider-Id</c> directory and records an audit entry on non-dry runs.
/// </summary>
internal sealed class LdifImportModule : ILdifImportModule
{
    private readonly ILdapProviderFactory _providerFactory;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _currentUser;

    public LdifImportModule(
        ILdapProviderFactory providerFactory,
        IHttpContextAccessor httpContextAccessor,
        IAuditService audit,
        ICurrentUser currentUser)
    {
        _providerFactory = providerFactory;
        _httpContextAccessor = httpContextAccessor;
        _audit = audit;
        _currentUser = currentUser;
    }

    public async Task<LdifImportResponse> ImportAsync(LdifImportRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.LdifContent))
            throw new DomainValidationException("LDIF content is required.");

        var provider = _providerFactory.Resolve(_httpContextAccessor.HttpContext);
        var response = provider.ImportLdif(request);

        if (!request.DryRun)
        {
            var actor = _currentUser.DistinguishedName ?? "unknown";
            await _audit.LogModificationAsync(
                null,
                response.DetectedDialect,
                actor,
                "ldif.import",
                response.FailedCount == 0,
                $"total={response.TotalRecords}, created={response.CreatedCount}, updated={response.UpdatedCount}, deleted={response.DeletedCount}, skipped={response.SkippedCount}, failed={response.FailedCount}");
        }

        return response;
    }
}
