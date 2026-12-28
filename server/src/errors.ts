// Error helper on top of the protocol ErrorObj contract.
// protocol.ts is the type contract and stays untouched; helpers live here.

import type { ErrorCode, ErrorObj } from "./protocol.js";

/** Unity has the request, but its answer did not come in time. */
export const REQUEST_TIMED_OUT = "request timed out";

/** Error carrying a wire-shaped ErrorObj; everything user-facing flows through this. */
export class UnityMcpError extends Error {
  readonly obj: ErrorObj;

  constructor(obj: ErrorObj) {
    super(`[${obj.code}] ${obj.message}`);
    this.name = "UnityMcpError";
    this.obj = obj;
  }

  get code(): ErrorCode {
    return this.obj.code;
  }

  get retryable(): boolean {
    return this.obj.retryable;
  }
}

export function makeError(
  code: ErrorCode,
  message: string,
  extra?: Partial<Omit<ErrorObj, "code" | "message">>,
): UnityMcpError {
  return new UnityMcpError({
    code,
    message,
    retryable: extra?.retryable ?? false,
    ...(extra?.detail !== undefined ? { detail: extra.detail } : {}),
    ...(extra?.unityStack !== undefined ? { unityStack: extra.unityStack } : {}),
    ...(extra?.consoleErrors !== undefined ? { consoleErrors: extra.consoleErrors } : {}),
    ...(extra?.diagnostics !== undefined ? { diagnostics: extra.diagnostics } : {}),
  });
}

/** Wrap any thrown value into a UnityMcpError without losing an existing one. */
export function toUnityMcpError(err: unknown): UnityMcpError {
  if (err instanceof UnityMcpError) return err;
  const message = err instanceof Error ? err.message : String(err);
  return makeError("HANDLER_EXCEPTION", message);
}

/** The plugin says that nothing of the request ran (2.7.0+): sending it again repeats nothing. */
export function nothingRan(err: UnityMcpError): boolean {
  const detail = err.obj.detail as { started?: unknown } | null | undefined;
  return detail?.started === false;
}

export function errorMessage(err: unknown): string {
  return err instanceof Error ? err.message : String(err);
}

/**
 * Next-step hint appended to the client-facing error text for codes whose
 * plugin message states the fact but not the remedy (F-B/F-C, 2026-08-08).
 * Kept server-side so a fix ships via npm without touching the Unity plugin.
 */
export function hintFor(obj: ErrorObj): string | undefined {
  if (obj.code === "LEASE_HELD") {
    return (
      "Hint: a live session holds the write lease and keeps renewing it - " +
      'waiting will not free it. Take it over with session_lease {action:"takeover"} ' +
      "(or release it from the session that holds it)."
    );
  }
  // execute_editor_command adds what it knows to the message itself.
  if (obj.code === "TIMEOUT" && obj.message === REQUEST_TIMED_OUT) {
    return (
      "Hint: Unity has the request and may still be working on it. See with unity_health_check " +
      '{wait:"compile_idle"} when it is done, and look at the state before you send it again.'
    );
  }
  if (obj.code === "PROJECT_NOT_FOUND") {
    return (
      "Hint: unity_health_check lists the Unity editors that are open on this PC and says " +
      "what keeps each of them from connecting."
    );
  }
  if (obj.code === "METHOD_NOT_FOUND" && obj.message.includes("ndmf.bake")) {
    return (
      "Hint: this usually means NDMF is not installed in that project - " +
      "install nadena.dev.ndmf (ships with Modular Avatar) and the bake " +
      "executor registers automatically after the domain reload."
    );
  }
  if (obj.code === "METHOD_NOT_FOUND" && /'vrc\.|SDK not present/.test(obj.message)) {
    return (
      "Hint: this project does not have the VRChat SDK that the tool needs - " +
      "com.vrchat.avatars for avatars, com.vrchat.worlds for worlds " +
      '(vcc_project {action:"info"} lists what is there). If it does have it, ' +
      "look for compile errors with get_logs."
    );
  }
  return undefined;
}
