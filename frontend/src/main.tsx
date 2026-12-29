// The console's typefaces, bundled rather than fetched from Google Fonts: that sent every
// administrator's browser to Google on each visit, which a privacy review asks about and a
// network with no way out cannot do at all. Each file carries every script the family covers,
// Cyrillic with Kazakh letters included; the browser downloads only the ones a page uses.
import "@fontsource/ibm-plex-sans/400.css";
import "@fontsource/ibm-plex-sans/500.css";
import "@fontsource/ibm-plex-sans/600.css";
import "@fontsource/ibm-plex-sans/700.css";
import "@fontsource/ibm-plex-mono/400.css";
import "@fontsource/ibm-plex-mono/500.css";
import { createRoot } from "react-dom/client";
import type { ReactElement } from "react";
import type { Root } from "react-dom/client";
import type { Permission } from "./api/dto";
import { isAuthenticated } from "./lib/auth";
import { can } from "./lib/permissions";
import { navigate, onNotFound, route, startRouter } from "./lib/router";
import { applyStoredLanguage, t as translate } from "./lib/i18n";
import {
  getPluginRoutes,
  loadActivePlugins,
  resolvePageOverride,
  usePluginRegistryVersion,
} from "./lib/plugins";
import { applyStoredTheme } from "./lib/theme";
import { PluginErrorBoundary } from "./components/plugins/PluginErrorBoundary";
import { AppShellContainer } from "./containers/AppShellContainer";
import { AuditPage } from "./containers/AuditPage";
import { ComputersPage } from "./containers/ComputersPage";
import { DashboardPage } from "./containers/DashboardPage";
import { GroupsPage } from "./containers/GroupsPage";
import { LoginPage } from "./containers/LoginPage";
import { OrgUnitsPage } from "./containers/OrgUnitsPage";
import { PluginsPage } from "./containers/PluginsPage";
import { ProvidersPage } from "./containers/ProvidersPage";
import { RateLimitsPage } from "./containers/RateLimitsPage";
import { RoleMappingsPage } from "./containers/RoleMappingsPage";
import { RolesPage } from "./containers/RolesPage";
import { UsersPage } from "./containers/UsersPage";

const app = document.getElementById("app");
if (app === null) throw new Error(translate("shell.mountPointMissing"));
const appRoot: HTMLElement = app;

/**
 * The entry point is responsible for exactly two things: the access rules for a route, and
 * mounting the React root. The shell's markup is in <AppShellContainer>, its state in useAppShell.
 *
 * Every navigation mounts a fresh root, so the previous one has to be unmounted: otherwise its
 * effects (timers, the bulk-job poll) outlive leaving the page.
 */
let activeRoot: Root | null = null;

function mount(element: ReactElement): void {
  if (activeRoot !== null) activeRoot.unmount();
  const root = createRoot(appRoot);
  root.render(element);
  activeRoot = root;
}

function guardOrRedirect(): boolean {
  if (!isAuthenticated()) {
    navigate("/login");
    return false;
  }
  return true;
}

function requirePermissionOr(permission: Permission, fallback = "/"): boolean {
  if (!can(permission)) {
    navigate(fallback);
    return false;
  }
  return true;
}

function PluginPageHost({
  path,
  fallback,
}: {
  readonly path: string;
  readonly fallback: () => ReactElement;
}): ReactElement {
  usePluginRegistryVersion();
  const override = resolvePageOverride(path);
  if (override === null) return fallback();

  const Override = override.component;
  const OriginalPage = (): ReactElement => fallback();
  return (
    <PluginErrorBoundary fallback={fallback()}>
      <Override OriginalPage={OriginalPage} />
    </PluginErrorBoundary>
  );
}

/**
 * A page route: the guard, the shell, and the page inside it. `permission` is the one the page's
 * own listing needs — the same one its menu item is shown for (see lib/navigation).
 */
function page(path: string, element: () => ReactElement, permission?: Permission): void {
  route(path, () => {
    if (!guardOrRedirect()) return;
    if (permission !== undefined && !requirePermissionOr(permission)) return;
    mount(
      <AppShellContainer activePath={path}>
        <PluginPageHost path={path} fallback={element} />
      </AppShellContainer>
    );
  });
}

// Sign-in is the only screen without the shell: there is nothing to fill the sidebar with until there is a session.
route("/login", () => {
  if (isAuthenticated()) {
    navigate("/");
    return;
  }
  mount(<LoginPage />);
});

page("/", () => <DashboardPage />);
page("/users", () => <UsersPage />);
page("/groups", () => <GroupsPage />);
page("/org-units", () => <OrgUnitsPage />);
page("/computers", () => <ComputersPage />);
page("/providers", () => <ProvidersPage />, "providers.manage");
page("/role-mappings", () => <RoleMappingsPage />, "roles.manage");
page("/roles", () => <RolesPage />, "roles.manage");
page("/rate-limits", () => <RateLimitsPage />, "ratelimits.manage");
page("/plugins", () => <PluginsPage />, "plugins.manage");
page("/audit", () => <AuditPage />, "audit.read");

onNotFound(() => {
  if (!guardOrRedirect()) return;
  const hash = location.hash.slice(1) || "/";
  const path = hash.split("?")[0] ?? "/";
  const pluginRoute = getPluginRoutes().find((r) => r.path === path);
  if (pluginRoute === undefined) {
    navigate("/");
    return;
  }
  if (pluginRoute.permission !== undefined && !requirePermissionOr(pluginRoute.permission)) return;
  const PluginPage = pluginRoute.component;
  mount(
    <AppShellContainer activePath={path}>
      <PluginErrorBoundary>
        <PluginPage />
      </PluginErrorBoundary>
    </AppShellContainer>
  );
});

applyStoredTheme();
applyStoredLanguage();
if (isAuthenticated()) void loadActivePlugins();
startRouter();
