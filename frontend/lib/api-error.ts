/** Turns an apiFetch/platformFetch error into a message fit to show a person. */
export function apiErrorMessage(err: unknown, fallback = "Something went wrong. Please try again."): string {
  if (!(err instanceof Error)) return fallback;
  if (err.message.startsWith("API error 429")) return "Too many attempts. Please wait a few minutes and try again.";
  if (err.message.startsWith("API error 503")) return "We couldn't send the email right now. Please try again shortly.";
  if (!err.message.startsWith("API error 400")) return fallback;
  const detail = err.message.replace(/^API error \d+: /, "").trim();
  // Validation failures for missing fields come back as a JSON problem; show the plain message otherwise.
  return detail && !detail.startsWith("{") ? detail : fallback;
}
