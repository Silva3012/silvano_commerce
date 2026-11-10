import "server-only";

/** Path of the tester guide on the platform (app/(platform)/beta). */
export const TESTER_GUIDE_PATH = "/beta";

/**
 * The beta feedback form (FEEDBACK_URL on the frontend, e.g. a Google Form link). Read at request time,
 * so it can be set or changed without a rebuild. Null when unset or not an https link, in which case the
 * feedback buttons are hidden rather than pointing nowhere.
 */
export function feedbackUrl(): string | null {
  const url = process.env.FEEDBACK_URL?.trim();
  return url && url.startsWith("https://") ? url : null;
}
