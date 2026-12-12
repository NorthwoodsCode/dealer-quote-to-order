// Writes a QR code into docs/ for the printed one-pager (docs/ONE_PAGER.md).
// Usage: node scripts/write-qr.mjs [url] [file-name]
//   default: the published preview into docs/preview-qr.svg
//   repo:    node scripts/write-qr.mjs https://github.com/NorthwoodsCode/dealer-quote-to-order repo-qr.svg
import { writeFile } from 'node:fs/promises'
import QRCode from 'qrcode'

const url = process.argv[2] ?? 'https://northwoodscode.github.io/dealer-quote-to-order/'
const fileName = process.argv[3] ?? 'preview-qr.svg'
if (!/^[a-z0-9-]+\.svg$/.test(fileName)) {
  throw new Error(
    `file name must be lowercase letters, digits and hyphens ending in .svg: ${fileName}`,
  )
}
const target = new URL(`../../docs/${fileName}`, import.meta.url)
const svg = await QRCode.toString(url, { type: 'svg', errorCorrectionLevel: 'M', margin: 2 })
await writeFile(target, `<!-- ${url} -->\n${svg}`)
console.log(`wrote ${target.pathname} for ${url}`)
