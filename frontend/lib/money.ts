/**
 * Rand amounts the South African way: "R3 147.00", with a non-breaking space between thousands so an amount never
 * splits across lines. Formatted by hand rather than with Intl, whose en-ZA output (a comma decimal) differs between
 * Node and browsers and would cause hydration mismatches.
 */
export function formatRand(amount: number): string {
  const [whole, cents] = Math.abs(amount).toFixed(2).split(".");
  const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, " ");
  return `${amount < 0 ? "-" : ""}R${grouped}.${cents}`;
}
