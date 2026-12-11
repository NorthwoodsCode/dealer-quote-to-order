const COOKIE_NAME = 'XSRF-TOKEN'

export function readXsrfToken(cookie: string = document.cookie): string | undefined {
  for (const part of cookie.split(';')) {
    const separator = part.indexOf('=')
    if (separator < 0) continue
    if (part.slice(0, separator).trim() === COOKIE_NAME) {
      return decodeURIComponent(part.slice(separator + 1).trim())
    }
  }
  return undefined
}
