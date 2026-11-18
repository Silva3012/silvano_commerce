/**
 * Drop dates are stored in UTC and shown, and entered, in South African time (the platform's market: ZAR, PayFast).
 * South Africa has no daylight saving, so the offset is always +02:00.
 */
export const STORE_TIME_ZONE = "Africa/Johannesburg";
const OFFSET = "+02:00";
const OFFSET_MS = 2 * 60 * 60 * 1000;

/** "Sat, 12 December 2026, 20:00" in South African time. */
export function formatDropDate(iso: string): string {
  return new Date(iso).toLocaleString("en-ZA", {
    timeZone: STORE_TIME_ZONE,
    weekday: "short",
    day: "numeric",
    month: "long",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
}

/** The day and short month of a drop in South African time, for a date tile: { day: "12", month: "Dec" }. */
export function dropDayAndMonth(iso: string): { day: string; month: string } {
  const date = new Date(iso);
  return {
    day: date.toLocaleString("en-ZA", { timeZone: STORE_TIME_ZONE, day: "numeric" }),
    month: date.toLocaleString("en-ZA", { timeZone: STORE_TIME_ZONE, month: "short" }),
  };
}

/** A UTC ISO time as the value of a `datetime-local` input, in South African time ("2026-12-12T20:00"). */
export function toDateTimeLocal(iso: string | null): string {
  if (!iso) return "";
  return new Date(Date.parse(iso) + OFFSET_MS).toISOString().slice(0, 16);
}

/** A `datetime-local` value, read as South African time, as a UTC ISO time; null when empty or not a time. */
export function fromDateTimeLocal(value: string): string | null {
  if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(value)) return null;
  const time = new Date(`${value}:00${OFFSET}`);
  return Number.isNaN(time.getTime()) ? null : time.toISOString();
}
