namespace Nelsar.Axia.PluginSdk;

/// <summary>
/// Declarative metadata loaded from <c>manifest.json</c> inside a <c>.axia-pkg</c> archive.
/// </summary>
public sealed class PluginManifest
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string? MinAxiaVersion { get; set; }
    public string? Author { get; set; }
    public string? Description { get; set; }

    public PluginBackendManifest? Backend { get; set; }
    public PluginFrontendManifest? Frontend { get; set; }

    /// <summary>Permissions declared by this plugin (must use the <c>mod.&lt;id&gt;.</c> prefix).</summary>
    public List<string> Permissions { get; set; } = [];

    /// <summary>Host capabilities requested by this plugin (e.g. <c>users.read</c>, <c>storage.kv</c>).</summary>
    public List<string> Capabilities { get; set; } = [];

    public PluginUiManifest? Ui { get; set; }
}

public sealed class PluginBackendManifest
{
    public string Assembly { get; set; } = string.Empty;
    public string EntryType { get; set; } = string.Empty;
}

public sealed class PluginFrontendManifest
{
    public string Entry { get; set; } = string.Empty;
    public List<string> Styles { get; set; } = [];
}

public sealed class PluginUiManifest
{
    public List<string> Routes { get; set; } = [];
    public List<string> PageOverrides { get; set; } = [];
    public List<string> Slots { get; set; } = [];
}
