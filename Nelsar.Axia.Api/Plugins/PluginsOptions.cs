namespace Nelsar.Axia.Api.Plugins;

/// <summary>
/// Configuration for runtime plugin loading, hot installation, and signature verification.
/// </summary>
public sealed class PluginsOptions
{
    public const string SectionName = "Plugins";

    public bool Enabled { get; set; } = true;

    /// <summary>Directory where installed plugin packages are unpacked and stored.</summary>
    public string Directory { get; set; } = "runtime-plugins";

    /// <summary>Whether packages can be uploaded and hot-installed over HTTP.</summary>
    public bool AllowHotUpload { get; set; } = false;

    /// <summary>Whether packages must carry a valid cryptographic signature in <c>manifest.sig</c>.</summary>
    public bool RequireSignature { get; set; } = true;

    /// <summary>
    /// Base64-encoded SubjectPublicKeyInfo (SPKI) keys (ECDSA P-256 or RSA) trusted to sign packages.
    /// </summary>
    public string[] TrustedPublicKeys { get; set; } = [];

    /// <summary>Maximum allowed <c>.axia-pkg</c> upload size in bytes (default 20 MB).</summary>
    public long MaxPackageBytes { get; set; } = 20 * 1024 * 1024;

    /// <summary>Whether built-in modules (e.g. <c>axia.ldif-import</c>) are seeded on first start.</summary>
    public bool SeedBuiltInModules { get; set; } = true;
}
