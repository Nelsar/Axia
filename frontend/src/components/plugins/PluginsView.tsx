import { useRef } from "react";
import type { ChangeEvent, JSX } from "react";
import type { InstalledPluginDto } from "../../api/dto";
import { t } from "../../lib/i18n";
import { PageHeader } from "../PageHeader";
import { Badge, Card, ErrorBanner, InfoBanner, Muted } from "../primitives";

export interface PluginsViewProps {
  readonly safeMode: boolean;
  readonly plugins: readonly InstalledPluginDto[];
  readonly status: "loading" | "ready" | "error";
  readonly error: string | null;
  readonly actionError: string | null;
  readonly isBusy: boolean;
  readonly busyPluginId: string | null;
  readonly onRefresh: () => void;
  readonly onInstallFile: (file: File) => void;
  readonly onEnable: (pluginId: string) => void;
  readonly onDisable: (pluginId: string) => void;
  readonly onUninstall: (pluginId: string) => void;
}

export function PluginsView({
  safeMode,
  plugins,
  status,
  error,
  actionError,
  isBusy,
  busyPluginId,
  onRefresh,
  onInstallFile,
  onEnable,
  onDisable,
  onUninstall,
}: PluginsViewProps): JSX.Element {
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  const handleFileChange = (event: ChangeEvent<HTMLInputElement>): void => {
    const file = event.target.files?.[0];
    if (file !== undefined) {
      onInstallFile(file);
      event.target.value = "";
    }
  };

  return (
    <div className="page">
      <PageHeader title={t("plugins.title")} hint={t("plugins.subtitle")}>
        <input
          ref={fileInputRef}
          type="file"
          accept=".axia-pkg,.zip"
          style={{ display: "none" }}
          onChange={handleFileChange}
        />
        <button
          type="button"
          className="btn btn--primary"
          disabled={isBusy}
          onClick={() => fileInputRef.current?.click()}
        >
          {isBusy ? t("common.saving") : t("plugins.install")}
        </button>
        <button type="button" className="btn" disabled={isBusy} onClick={onRefresh}>
          {t("common.refresh")}
        </button>
      </PageHeader>

      {safeMode && (
        <InfoBanner>
          {t("plugins.safeModeBanner")}{" "}
          <a href="#/plugins" onClick={() => { location.search = ""; }}>
            {t("plugins.exitSafeMode")}
          </a>
        </InfoBanner>
      )}

      {error !== null && <ErrorBanner>{error}</ErrorBanner>}
      {actionError !== null && <ErrorBanner>{actionError}</ErrorBanner>}

      {status === "ready" && plugins.length === 0 ? (
        <Card>
          <Card.Body>
            <Muted>{t("plugins.empty")}</Muted>
          </Card.Body>
        </Card>
      ) : (
        <div style={{ display: "grid", gap: "14px" }}>
          {plugins.map((plugin) => {
            const busyHere = isBusy && busyPluginId === plugin.id;
            return (
              <Card key={plugin.id}>
                <Card.Header>
                  <div>
                    <strong>{plugin.name}</strong>{" "}
                    <Muted>({plugin.id} v{plugin.version})</Muted>
                  </div>
                  <Badge tone={plugin.enabled ? "success" : "neutral"}>
                    {plugin.enabled ? t("plugins.enabled") : t("plugins.disabled")}
                  </Badge>
                </Card.Header>

                <Card.Body>
                  {plugin.description !== null && (
                    <p className="mt-0">
                      <Muted>{plugin.description}</Muted>
                    </p>
                  )}

                  <div style={{ fontSize: "12.5px", marginBottom: "12px" }}>
                    <div><Muted>SHA-256: <span className="cell-mono">{plugin.packageSha256.slice(0, 16)}…</span></Muted></div>
                    {plugin.permissions.length > 0 && (
                      <div><Muted>{t("plugins.permissions")}: {plugin.permissions.join(", ")}</Muted></div>
                    )}
                    {plugin.ui !== null && plugin.ui.pageOverrides.length > 0 && (
                      <div><Muted>{t("plugins.overrides")}: {plugin.ui.pageOverrides.join(", ")}</Muted></div>
                    )}
                  </div>

                  <div className="form-actions" style={{ justifyContent: "flex-start" }}>
                    {plugin.enabled ? (
                      <button
                        type="button"
                        className="btn"
                        disabled={busyHere}
                        onClick={() => onDisable(plugin.id)}
                      >
                        {t("plugins.disable")}
                      </button>
                    ) : (
                      <button
                        type="button"
                        className="btn btn--primary"
                        disabled={busyHere}
                        onClick={() => onEnable(plugin.id)}
                      >
                        {t("plugins.enable")}
                      </button>
                    )}
                    <button
                      type="button"
                      className="btn btn--danger"
                      disabled={busyHere}
                      onClick={() => onUninstall(plugin.id)}
                    >
                      {t("common.delete")}
                    </button>
                  </div>
                </Card.Body>
              </Card>
            );
          })}
        </div>
      )}
    </div>
  );
}
