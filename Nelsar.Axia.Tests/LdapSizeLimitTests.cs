using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nelsar.Axia.Application.Configuration;
using Nelsar.Axia.Domain.ValueObjects;
using Nelsar.Axia.Infrastructure.Identity;
using Novell.Directory.Ldap;

namespace Nelsar.Axia.Tests;

/// <summary>
/// The size limit every search asks the directory for.
///
/// The LDAP library sends MaxResults as the sizeLimit of each search request, and its default is
/// 1000. A directory applies that limit to a paged search as a whole, so every listing — users,
/// groups, units, computers — stopped at the thousandth entry with "Size Limit Exceeded" and came
/// back truncated. Against the local test directory that was 1000 of 1526 accounts and 1000 of
/// 2076 computers, and an account created a moment earlier could not be found to edit or delete.
/// </summary>
public sealed class LdapSizeLimitTests : IDisposable
{
    // Nothing is read from it: Open() only connects when the directory is plain LDAP, and the
    // listener's backlog completes the TCP handshake without anyone calling Accept.
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    public LdapSizeLimitTests() => _listener.Start();

    private LdapConnectionFactory Factory() =>
        new(Options.Create(new LdapSettings
        {
            Server = "127.0.0.1",
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port,
            Security = LdapSecurity.None,
            AdminUsername = "cn=admin,dc=example,dc=org",
            AdminPassword = "not-a-real-password",
            ConnectTimeoutSeconds = 1,
            OperationTimeoutSeconds = 1
        }), NullLogger<LdapConnectionFactory>.Instance);

    [Fact]
    public void AConnection_AsksForNoSizeLimit()
    {
        using var conn = Factory().Open();

        Assert.Equal(0, conn.SearchConstraints.MaxResults);
    }

    [Fact]
    public void APagedListing_KeepsNoSizeLimit()
    {
        // The listings clone the connection's constraints to add the paging control, so the clone
        // is what actually goes out.
        using var conn = Factory().Open();

        var constraints = (LdapSearchConstraints)conn.SearchConstraints.Clone();

        Assert.Equal(0, constraints.MaxResults);
    }

    [Fact]
    public void TheTimeLimits_StillApply()
    {
        // Lifting the size limit must not lift the others with it.
        using var conn = Factory().Open();

        Assert.Equal(1000, conn.SearchConstraints.TimeLimit);
        Assert.Equal(1, conn.SearchConstraints.ServerTimeLimit);
    }

    public void Dispose() => _listener.Stop();
}
