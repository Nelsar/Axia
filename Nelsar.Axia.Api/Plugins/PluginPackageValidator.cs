using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nelsar.Axia.Domain.Exceptions;
using Nelsar.Axia.PluginSdk;

namespace Nelsar.Axia.Api.Plugins;

/// <summary>
/// Validates <c>.axia-pkg</c> ZIP archives against path traversal, manifest rules,
/// and optional cryptographic signatures before extraction.
/// </summary>
public static partial class PluginPackageValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] ForbiddenRoutePrefixes =
    [
        "/login",
        "/api/v1/auth",
        "/api/v1/plugins",
        "/api/v1/roles",
        "/api/v1/role-mappings"
    ];

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{1,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex PluginIdPattern();

    public sealed record ValidatedPackage(PluginManifest Manifest, string PackageSha256);

    public static ValidatedPackage ValidateAndExtract(
        Stream archiveStream,
        string stagingDirectory,
        PluginsOptions options)
    {
        ArgumentNullException.ThrowIfNull(archiveStream);
        ArgumentException.ThrowIfNullOrWhiteSpace(stagingDirectory);

        if (archiveStream.CanSeek && archiveStream.Length > options.MaxPackageBytes)
            throw new DomainValidationException($"Package exceeds maximum allowed size ({options.MaxPackageBytes} bytes).");

        using var buffer = new MemoryStream();
        archiveStream.CopyTo(buffer);
        if (buffer.Length > options.MaxPackageBytes)
            throw new DomainValidationException($"Package exceeds maximum allowed size ({options.MaxPackageBytes} bytes).");

        var packageHash = Convert.ToHexString(SHA256.HashData(buffer.ToArray())).ToLowerInvariant();
        buffer.Position = 0;

        using var zip = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true);

        var stagingFullRoot = Path.GetFullPath(stagingDirectory);
        if (Directory.Exists(stagingFullRoot))
            Directory.Delete(stagingFullRoot, recursive: true);
        Directory.CreateDirectory(stagingFullRoot);

        foreach (var entry in zip.Entries)
        {
            var normalized = entry.FullName.Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(normalized) || normalized.EndsWith('/'))
                continue;

            if (Path.IsPathRooted(normalized) || normalized.Contains("..", StringComparison.Ordinal))
                throw new DomainValidationException($"Unsafe archive entry path: {entry.FullName}");

            var targetPath = Path.GetFullPath(Path.Combine(stagingFullRoot, normalized));
            if (!targetPath.StartsWith(stagingFullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new DomainValidationException($"Unsafe archive entry path: {entry.FullName}");

            var parent = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(parent))
                Directory.CreateDirectory(parent);

            entry.ExtractToFile(targetPath, overwrite: true);
        }

        var manifestPath = Path.Combine(stagingFullRoot, "manifest.json");
        if (!File.Exists(manifestPath))
            throw new DomainValidationException("Package is missing manifest.json.");

        var manifestBytes = File.ReadAllBytes(manifestPath);
        if (manifestBytes.Length >= 3 && manifestBytes[0] == 0xEF && manifestBytes[1] == 0xBB && manifestBytes[2] == 0xBF)
            manifestBytes = manifestBytes[3..];
        var manifest = JsonSerializer.Deserialize<PluginManifest>(manifestBytes, JsonOptions)
            ?? throw new DomainValidationException("Invalid manifest.json.");

        ValidateManifest(manifest);

        if (options.RequireSignature)
            VerifySignature(stagingFullRoot, manifestBytes, options.TrustedPublicKeys);

        return new ValidatedPackage(manifest, packageHash);
    }

    public static void ValidateManifest(PluginManifest manifest)
    {
        if (!PluginIdPattern().IsMatch(manifest.Id))
            throw new DomainValidationException("Plugin id must match ^[a-z0-9][a-z0-9._-]{1,63}$.");

        if (string.IsNullOrWhiteSpace(manifest.Name))
            throw new DomainValidationException("Plugin name is required.");

        if (string.IsNullOrWhiteSpace(manifest.Version))
            throw new DomainValidationException("Plugin version is required.");

        var prefix = $"mod.{manifest.Id}.";
        foreach (var permission in manifest.Permissions)
        {
            if (string.IsNullOrWhiteSpace(permission) || !permission.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new DomainValidationException($"Plugin permission '{permission}' must start with '{prefix}'.");
        }

        if (manifest.Ui is not null)
        {
            foreach (var route in manifest.Ui.Routes.Concat(manifest.Ui.PageOverrides))
            {
                if (ForbiddenRoutePrefixes.Any(p => route.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                    throw new DomainValidationException($"Plugin cannot register or override protected route '{route}'.");
            }
        }
    }

    private static void VerifySignature(string rootDir, byte[] manifestBytes, string[] trustedPublicKeys)
    {
        var sigPath = Path.Combine(rootDir, "manifest.sig");
        if (!File.Exists(sigPath))
            throw new DomainValidationException("Package signature (manifest.sig) is required.");

        if (trustedPublicKeys.Length == 0)
            throw new DomainValidationException("No trusted plugin public keys are configured.");

        var sigBytes = Convert.FromBase64String(File.ReadAllText(sigPath, Encoding.UTF8).Trim());

        foreach (var keyText in trustedPublicKeys)
        {
            if (string.IsNullOrWhiteSpace(keyText))
                continue;

            byte[] spki;
            try
            {
                spki = Convert.FromBase64String(keyText.Trim());
            }
            catch (FormatException)
            {
                continue;
            }

            if (TryVerifyWithEcdsa(spki, manifestBytes, sigBytes) || TryVerifyWithRsa(spki, manifestBytes, sigBytes))
                return;
        }

        throw new DomainValidationException("Package signature verification failed.");
    }

    private static bool TryVerifyWithEcdsa(byte[] spki, byte[] data, byte[] signature)
    {
        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(spki, out _);
            return ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static bool TryVerifyWithRsa(byte[] spki, byte[] data, byte[] signature)
    {
        try
        {
            using var rsa = RSA.Create();
            rsa.ImportSubjectPublicKeyInfo(spki, out _);
            return rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
