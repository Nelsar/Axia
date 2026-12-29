import { useCallback, useEffect, useState } from "react";
import type { JSX } from "react";
import { api } from "../api";
import type { InstalledPluginDto } from "../api/dto";
import { PluginsView } from "../components/plugins/PluginsView";
import { messageOf } from "../lib/errors";
import { t } from "../lib/i18n";
import { isSafeMode, reloadPlugins } from "../lib/plugins";
import { toast } from "../lib/ui";

export function PluginsPage(): JSX.Element {
  const [plugins, setPlugins] = useState<readonly InstalledPluginDto[]>([]);
  const [status, setStatus] = useState<"loading" | "ready" | "error">("loading");
  const [error, setError] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [isBusy, setIsBusy] = useState(false);
  const [busyPluginId, setBusyPluginId] = useState<string | null>(null);

  const load = useCallback(async (): Promise<void> => {
    setStatus("loading");
    setError(null);
    try {
      const list = await api.plugins.list();
      setPlugins(list);
      setStatus("ready");
    } catch (err) {
      setError(messageOf(err, t("api.requestFailed", { status: 0 })));
      setStatus("error");
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  const runAction = useCallback(
    async (pluginId: string | null, fn: () => Promise<void>, successMessage: string): Promise<void> => {
      setIsBusy(true);
      setBusyPluginId(pluginId);
      setActionError(null);
      try {
        await fn();
        await reloadPlugins();
        await load();
        toast(successMessage, { type: "success" });
      } catch (err) {
        setActionError(messageOf(err, t("api.requestFailed", { status: 0 })));
      } finally {
        setIsBusy(false);
        setBusyPluginId(null);
      }
    },
    [load]
  );

  return (
    <PluginsView
      safeMode={isSafeMode()}
      plugins={plugins}
      status={status}
      error={error}
      actionError={actionError}
      isBusy={isBusy}
      busyPluginId={busyPluginId}
      onRefresh={() => void load()}
      onInstallFile={(file) =>
        void runAction(null, async () => {
          await api.plugins.install(file);
        }, t("plugins.installedToast"))
      }
      onEnable={(id) =>
        void runAction(id, async () => {
          await api.plugins.enable(id);
        }, t("plugins.enabledToast"))
      }
      onDisable={(id) =>
        void runAction(id, async () => {
          await api.plugins.disable(id);
        }, t("plugins.disabledToast"))
      }
      onUninstall={(id) =>
        void runAction(id, async () => {
          await api.plugins.uninstall(id);
        }, t("plugins.uninstalledToast"))
      }
    />
  );
}
