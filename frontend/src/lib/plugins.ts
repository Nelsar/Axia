import React, { useSyncExternalStore } from "react";
import * as ReactDOM from "react-dom";
import type { ComponentType, ReactNode } from "react";
import { api } from "../api";
import { request } from "../api/client";
import type { Permission } from "../api/dto";
import { getApiBaseUrl } from "./config";
import { t } from "./i18n";
import { currentQuery, navigate } from "./router";

export interface PluginNavItem {
  readonly groupId: string;
  readonly path: string;
  readonly label: string;
  readonly icon: string;
  readonly permission?: Permission | undefined;
}

export interface PluginRouteDefinition {
  readonly path: string;
  readonly permission?: Permission | undefined;
  readonly component: ComponentType;
}

export interface PluginPageOverrideProps {
  readonly OriginalPage: ComponentType;
}

export interface PluginPageOverride {
  readonly priority: number;
  readonly component: ComponentType<PluginPageOverrideProps>;
}

export interface PluginSlotRegistration<TProps = Record<string, unknown>> {
  readonly id: string;
  readonly order?: number | undefined;
  readonly render: (props: TProps) => ReactNode;
}

export interface AxiaPluginDefinition {
  readonly id: string;
  readonly navItems?: readonly PluginNavItem[] | undefined;
  readonly routes?: readonly PluginRouteDefinition[] | undefined;
  readonly pageOverrides?: Readonly<Record<string, PluginPageOverride>> | undefined;
  readonly slots?: Readonly<Record<string, readonly PluginSlotRegistration[]>> | undefined;
}

const FORBIDDEN_OVERRIDE_PREFIXES = ["/login", "/plugins"];

interface LoadedPluginState {
  readonly definition: AxiaPluginDefinition;
  readonly styleElements: HTMLLinkElement[];
}

const loadedPlugins = new Map<string, LoadedPluginState>();
const listeners = new Set<() => void>();
let registryVersion = 0;
let loadedOnce = false;
let loadPromise: Promise<void> | null = null;

function notify(): void {
  registryVersion += 1;
  for (const listener of listeners) listener();
}

export function isSafeMode(): boolean {
  const topQuery = new URLSearchParams(location.search);
  return topQuery.get("safeMode") === "1" || currentQuery().get("safeMode") === "1";
}

function ensureHostBridge(): void {
  const host = window as unknown as Record<string, unknown>;
  if (host["__AXIA_HOST__"] !== undefined) return;

  host["__AXIA_HOST__"] = {
    React,
    ReactDOM,
    t,
    navigate,
    requestPluginApi: <T>(pluginId: string, path: string, method: "GET" | "POST" | "PUT" | "DELETE" = "GET", body?: unknown) =>
      request<T>(`/api/v1/plugins/${encodeURIComponent(pluginId)}/${path.replace(/^\/+/, "")}`, {
        method,
        body,
      }),
  };
}

function clearLoadedPlugins(): void {
  for (const state of loadedPlugins.values()) {
    for (const el of state.styleElements) el.remove();
  }
  loadedPlugins.clear();
}

function normalizeAssetUrl(relativeOrRootUrl: string): string {
  if (/^https?:\/\//i.test(relativeOrRootUrl)) return relativeOrRootUrl;
  const base = getApiBaseUrl().replace(/\/+$/, "");
  return `${base}${relativeOrRootUrl}`;
}

export async function loadActivePlugins(): Promise<void> {
  loadedOnce = true;
  if (isSafeMode()) {
    clearLoadedPlugins();
    notify();
    return;
  }

  ensureHostBridge();

  try {
    const manifest = await api.plugins.runtimeManifest();
    clearLoadedPlugins();

    for (const item of manifest) {
      if (item.entryUrl === null) continue;

      const styleElements: HTMLLinkElement[] = [];
      for (const styleUrl of item.styleUrls) {
        const link = document.createElement("link");
        link.rel = "stylesheet";
        link.href = normalizeAssetUrl(styleUrl);
        document.head.appendChild(link);
        styleElements.push(link);
      }

      try {
        const mod = (await import(/* @vite-ignore */ normalizeAssetUrl(item.entryUrl))) as {
          default?: AxiaPluginDefinition | undefined;
        };
        if (mod.default !== undefined) {
          loadedPlugins.set(item.id, { definition: mod.default, styleElements });
        }
      } catch (err) {
        for (const el of styleElements) el.remove();
        console.error(`Failed to load plugin bundle '${item.id}':`, err);
      }
    }
  } catch (err) {
    console.warn("Unable to load plugin runtime manifest:", err);
  }

  notify();
}

export async function ensurePluginsLoaded(): Promise<void> {
  if (loadedOnce) return;
  if (loadPromise === null) {
    loadPromise = loadActivePlugins().finally(() => {
      loadPromise = null;
    });
  }
  await loadPromise;
}

export function resetLoadedPlugins(): void {
  loadedOnce = false;
  clearLoadedPlugins();
  notify();
}

export async function reloadPlugins(): Promise<void> {
  await loadActivePlugins();
}

export function subscribeToPlugins(listener: () => void): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

export function usePluginRegistryVersion(): number {
  return useSyncExternalStore(subscribeToPlugins, () => registryVersion);
}

export function getPluginNavItems(): readonly PluginNavItem[] {
  if (isSafeMode()) return [];
  const items: PluginNavItem[] = [];
  for (const state of loadedPlugins.values()) {
    if (state.definition.navItems !== undefined) {
      items.push(...state.definition.navItems);
    }
  }
  return items;
}

export function getPluginRoutes(): readonly PluginRouteDefinition[] {
  if (isSafeMode()) return [];
  const routes: PluginRouteDefinition[] = [];
  for (const state of loadedPlugins.values()) {
    if (state.definition.routes !== undefined) {
      for (const route of state.definition.routes) {
        if (!FORBIDDEN_OVERRIDE_PREFIXES.some((p) => route.path.startsWith(p))) {
          routes.push(route);
        }
      }
    }
  }
  return routes;
}

export function resolvePageOverride(path: string): PluginPageOverride | null {
  if (isSafeMode()) return null;
  if (FORBIDDEN_OVERRIDE_PREFIXES.some((p) => path.startsWith(p))) return null;

  let winner: PluginPageOverride | null = null;
  for (const state of loadedPlugins.values()) {
    const candidate = state.definition.pageOverrides?.[path];
    if (candidate !== undefined && (winner === null || candidate.priority > winner.priority)) {
      winner = candidate;
    }
  }
  return winner;
}

export function getSlotItems<TProps = Record<string, unknown>>(
  slotId: string
): readonly PluginSlotRegistration<TProps>[] {
  if (isSafeMode()) return [];
  const items: PluginSlotRegistration<TProps>[] = [];
  for (const state of loadedPlugins.values()) {
    const list = state.definition.slots?.[slotId];
    if (list !== undefined) {
      items.push(...(list as readonly PluginSlotRegistration<TProps>[]));
    }
  }
  return items.sort((a, b) => (a.order ?? 100) - (b.order ?? 100));
}
