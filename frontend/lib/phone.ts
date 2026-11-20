/** A stored phone number (+27821234567) the way people read it: +27 82 123 4567. Others as stored. */
export function displayPhone(phone: string): string {
  return phone.startsWith("+27") && phone.length === 12
    ? `+27 ${phone.slice(3, 5)} ${phone.slice(5, 8)} ${phone.slice(8)}`
    : phone;
}

/** A WhatsApp chat with that number (wa.me takes the digits without the +). */
export function whatsAppLink(phone: string): string {
  return `https://wa.me/${phone.replace(/\D/g, "")}`;
}
