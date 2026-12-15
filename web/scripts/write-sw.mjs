// Fills the precache list and version into dist/sw.js after `vite build`. No dependencies.
import { createHash } from 'node:crypto'
import { readdir, readFile, writeFile } from 'node:fs/promises'
import { join, relative, sep } from 'node:path'
import { fileURLToPath } from 'node:url'

const COMPRESSED = /\.(br|gz)$/
const SERVICE_WORKER = 'sw.js'

/**
 * The base path the build used: VITE_BASE_PATH, else the Pages path for a local-backend build.
 * Mirrors vite.config.ts.
 */
export function resolveBasePath(env = process.env) {
  return env.VITE_BASE_PATH ?? (env.VITE_BACKEND === 'local' ? '/dealer-quote-to-order/' : '/')
}

async function walk(directory) {
  const entries = await readdir(directory, { withFileTypes: true })
  const files = []
  for (const entry of entries) {
    const path = join(directory, entry.name)
    if (entry.isDirectory()) files.push(...(await walk(path)))
    else files.push(path)
  }
  return files
}

/**
 * Lists the files of a build that the worker precaches, as URL paths under the base path.
 * Compressed twins, the worker itself and the on-demand `_framework` runtime are left out; the
 * base path itself is listed so the bare URL works offline.
 * @param {string} distDirectory The build output folder.
 * @param {string} basePath The Vite base path, with leading and trailing slash.
 * @returns {Promise<string[]>} Sorted URL paths.
 */
export async function listPrecache(distDirectory, basePath) {
  const files = await walk(distDirectory)
  const urls = files
    .map((file) => relative(distDirectory, file).split(sep).join('/'))
    .filter(
      (name) =>
        name !== SERVICE_WORKER &&
        !COMPRESSED.test(name) &&
        !name.startsWith('_framework/') &&
        // Optional analytics must never block service worker installation.
        name !== 'analytics.js' &&
        !name.startsWith('umami/'),
    )
    .map((name) => basePath + name)
  return [basePath, ...urls].sort()
}

/**
 * Writes the precache list and a version into `sw.js` in the build folder. The version is a hash
 * of the list and of the files' bytes, so a changed `index.html` replaces the old cache.
 * @param {string} distDirectory The build output folder.
 * @param {string} basePath The Vite base path.
 * @returns {Promise<{ version: string, files: string[] }>} What was written.
 */
export async function writeServiceWorker(distDirectory, basePath) {
  const files = await listPrecache(distDirectory, basePath)
  const hash = createHash('sha256')
  for (const url of files) {
    hash.update(url)
    if (url !== basePath) {
      hash.update(await readFile(join(distDirectory, url.slice(basePath.length))))
    }
  }
  const version = hash.digest('hex').slice(0, 12)

  const target = join(distDirectory, SERVICE_WORKER)
  const source = await readFile(target, 'utf8')
  const withVersion = source.replace(/^const VERSION = .*$/m, `const VERSION = '${version}'`)
  const result = withVersion.replace(
    /^const PRECACHE = .*$/m,
    `const PRECACHE = ${JSON.stringify(files)}`,
  )
  if (result === source) throw new Error('sw.js has no VERSION and PRECACHE lines to fill.')
  await writeFile(target, result)
  return { version, files }
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const distDirectory = fileURLToPath(new URL('../dist', import.meta.url))
  const { version, files } = await writeServiceWorker(distDirectory, resolveBasePath())
  console.log(`sw.js: version ${version}, ${files.length} files precached`)
}
