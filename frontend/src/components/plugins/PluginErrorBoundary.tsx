import { Component } from "react";
import type { ErrorInfo, ReactNode } from "react";

export interface PluginErrorBoundaryProps {
  readonly pluginName?: string | undefined;
  readonly fallback?: ReactNode | undefined;
  readonly children: ReactNode;
}

interface State {
  readonly hasError: boolean;
  readonly message: string | null;
}

/**
 * Isolates rendering errors thrown by runtime plugins so a broken plugin slot or page
 * override never crashes the host console.
 */
export class PluginErrorBoundary extends Component<PluginErrorBoundaryProps, State> {
  override state: State = { hasError: false, message: null };

  static getDerivedStateFromError(error: Error): State {
    return { hasError: true, message: error.message };
  }

  override componentDidCatch(error: Error, info: ErrorInfo): void {
    console.error("Plugin render failure:", error, info);
  }

  override render(): ReactNode {
    if (!this.state.hasError) return this.props.children;

    return (
      <div className="banner banner--error">
        <div>
          <strong>Plugin error{this.props.pluginName !== undefined ? ` (${this.props.pluginName})` : ""}:</strong>{" "}
          {this.state.message ?? "Unexpected failure"}
          {" — "}
          <a href="?safeMode=1">Open Safe Mode</a>
        </div>
        {this.props.fallback}
      </div>
    );
  }
}
