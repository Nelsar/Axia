import type * as ReactType from "react";
import type { ComponentType, ReactNode } from "react";

export type PluginPermission = `mod.${string}`;

export interface PluginNavItem {
  readonly groupId: string;
  readonly path: string;
  readonly label: string;
  readonly icon: string;
  readonly permission?: PluginPermission | undefined;
}

export interface PluginRouteDefinition {
  readonly path: string;
  readonly permission?: PluginPermission | undefined;
  readonly component: ComponentType;
}

export interface PluginPageOverrideProps {
  readonly OriginalPage: ComponentType;
}

export interface PluginPageOverride {
  readonly priority: number;
  readonly component: ComponentType<PluginPageOverrideProps>;
}

export interface UserFormFieldSlotContext {
  readonly isEdit: boolean;
  readonly values: {
    readonly name: string;
    readonly email: string;
    readonly password: string;
  };
  readonly extraAttributes: Readonly<Record<string, string>>;
  readonly onExtraChange: (key: string, value: string) => void;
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
  readonly slots?: {
    readonly "users.form.fields"?: readonly PluginSlotRegistration<UserFormFieldSlotContext>[] | undefined;
    readonly [slotId: string]: readonly PluginSlotRegistration<never>[] | undefined;
  } | undefined;
}

export interface AxiaHostBridge {
  readonly React: typeof ReactType;
  readonly t: (key: string, params?: Record<string, string | number>) => string;
  readonly navigate: (path: string) => void;
  readonly requestPluginApi: <T>(
    pluginId: string,
    path: string,
    method?: "GET" | "POST" | "PUT" | "DELETE",
    body?: unknown
  ) => Promise<T>;
}

export function getAxiaHost(): AxiaHostBridge {
  const host = (window as unknown as Record<string, unknown>)["__AXIA_HOST__"] as AxiaHostBridge | undefined;
  if (host === undefined) {
    throw new Error("Nelsar.Axia host bridge (__AXIA_HOST__) is not initialized.");
  }
  return host;
}

export function defineAxiaPlugin(definition: AxiaPluginDefinition): AxiaPluginDefinition {
  return definition;
}
