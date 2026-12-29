import type { JSX } from "react";
import { getSlotItems, usePluginRegistryVersion } from "../../lib/plugins";
import { PluginErrorBoundary } from "./PluginErrorBoundary";

export interface PluginSlotProps<TProps = Record<string, unknown>> {
  readonly slotId: string;
  readonly context: TProps;
}

/**
 * Renders all active plugin extensions registered for <paramref name="slotId" />,
 * each isolated in its own error boundary.
 */
export function PluginSlot<TProps = Record<string, unknown>>({
  slotId,
  context,
}: PluginSlotProps<TProps>): JSX.Element | null {
  usePluginRegistryVersion();
  const items = getSlotItems<TProps>(slotId);
  if (items.length === 0) return null;

  return (
    <>
      {items.map((item) => (
        <PluginErrorBoundary key={item.id} pluginName={item.id}>
          {item.render(context)}
        </PluginErrorBoundary>
      ))}
    </>
  );
}
