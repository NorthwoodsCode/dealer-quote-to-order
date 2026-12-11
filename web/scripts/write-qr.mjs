// Writes docs/preview-qr.svg: a QR code for the published preview, for the printed one-pager.
// Usage: node scripts/write-qr.mjs [url]
import { writeFile } from 'node:fs/promises'
import QRCode from 'qrcode'

const url = process.argv[2] ?? 'https://northwoodscode.github.io/dealer-quote-to-order/'
const target = new URL('../../docs/preview-qr.svg', import.meta.url)
const svg = await QRCode.toString(url, { type: 'svg', errorCorrectionLevel: 'M', margin: 2 })
await writeFile(target, `<!-- ${url} -->\n${svg}`)
console.log(`wrote ${target.pathname} for ${url}`)
