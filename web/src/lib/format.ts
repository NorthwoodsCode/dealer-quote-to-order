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

const dayFormat = new Intl.DateTimeFormat('en-US', { dateStyle: 'medium' })

/** Formats a calendar date (`YYYY-MM-DD`) for display, as a local date so no time zone moves it. */
export function formatDate(isoDate: string): string {
  const [year, month, day] = isoDate.split('-').map(Number)
  if (!year || !month || !day) return isoDate
  return dayFormat.format(new Date(year, month - 1, day))
}
