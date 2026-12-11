const moneyFormats = new Map<string, Intl.NumberFormat>()

/** Formats an amount as currency (USD unless told otherwise). */
export function formatMoney(amount: number, currency = 'USD'): string {
  let format = moneyFormats.get(currency)
  if (!format) {
    format = new Intl.NumberFormat('en-US', { style: 'currency', currency })
    moneyFormats.set(currency, format)
  }
  return format.format(amount)
}

const dateFormat = new Intl.DateTimeFormat('en-US', { dateStyle: 'medium', timeStyle: 'medium' })

/** Formats an ISO timestamp for display. */
export function formatDateTime(iso: string): string {
  const date = new Date(iso)
  return Number.isNaN(date.getTime()) ? iso : dateFormat.format(date)
}

/** Formats an amount with an explicit sign: `+$56.40`, `-$80.00`, `$0.00`. */
export function formatSignedMoney(amount: number, currency = 'USD'): string {
  const text = formatMoney(amount, currency)
  return amount > 0 ? `+${text}` : text
}
