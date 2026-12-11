import { mkdir, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { listPrecache, resolveBasePath, writeServiceWorker } from '../../scripts/write-sw.mjs'
import { createPreviewGlobal } from './previewGlobal'
import { registerServiceWorker } from './registerServiceWorker'
import { createRuntimeLoader } from './wasm'

function fakeDotnet(exportsTree: unknown) {
  const create = vi.fn(async () => ({
    getAssemblyExports: vi.fn(async () => exportsTree),
    getConfig: () => ({ mainAssemblyName: 'Preview.dll' }),
  }))
  return { create, module: { dotnet: { create } } }
}

describe('createRuntimeLoader', () => {
  const tree = {
    Ns: {
      PreviewExports: {
        ValidateConfiguration: (json: string) => `v:${json}`,
        PriceLines: (json: string) => `p:${json}`,
      },
    },
  }

  it('imports dotnet.js from the base path, starts it once and exposes both exports', async () => {
    const { create, module } = fakeDotnet(tree)
    const importModule = vi.fn(async () => module)
    const load = createRuntimeLoader('/app/', importModule)

    const [first, second] = await Promise.all([load(), load()])
    expect(first).toBe(second)
    expect(await load()).toBe(first)
    expect(importModule).toHaveBeenCalledTimes(1)
    expect(importModule).toHaveBeenCalledWith('/app/_framework/dotnet.js')
    expect(create).toHaveBeenCalledTimes(1)
    expect(first.validateConfiguration('a')).toBe('v:a')
    expect(first.priceLines('b')).toBe('p:b')
  })

  it('fails clearly when the exports are missing, and retries after a failure', async () => {
    const { module } = fakeDotnet({ Other: {} })
    const importModule = vi.fn(async () => module)
    const load = createRuntimeLoader('/', importModule)
    await expect(load()).rejects.toThrow(/ValidateConfiguration and PriceLines/)
    await expect(load()).rejects.toThrow(/ValidateConfiguration and PriceLines/)
    expect(importModule).toHaveBeenCalledTimes(2)
  })
})

describe('createPreviewGlobal', () => {
  it('validates and prices through the runtime with the documented inputs', async () => {
    const validateConfiguration = vi.fn((json: string) => (json ? '{"valid":true}' : ''))
    const priceLines = vi.fn((json: string) => (json ? '{"results":[]}' : ''))
    const preview = createPreviewGlobal(async () => ({ validateConfiguration, priceLines }))

    expect(await preview.validate({ glass: 'none' }, 2, 'HOMETOWN')).toEqual({ valid: true })
    expect(JSON.parse(validateConfiguration.mock.calls[0][0])).toMatchObject({
      model: 'entry-door',
      selections: { glass: 'none' },
      qty: 2,
      customerId: 'HOMETOWN',
    })
    await preview.validate({})
    expect(JSON.parse(validateConfiguration.mock.calls[1][0])).toMatchObject({
      qty: 1,
      customerId: null,
    })

    expect(
      await preview.price({ customerId: 'HOMETOWN', lines: [], asOf: '2026-12-10T00:00:00Z' }),
    ).toEqual({
      results: [],
    })
    expect(JSON.parse(priceLines.mock.calls[0][0])).toMatchObject({
      customerId: 'HOMETOWN',
      asOf: '2026-12-10T00:00:00Z',
    })
  })
})

describe('registerServiceWorker', () => {
  it('registers sw.js under the base path only for production preview builds', () => {
    const register = vi.fn(async () => ({}) as ServiceWorkerRegistration)
    expect(registerServiceWorker(true, true, '/app/', { register })).toBe(true)
    expect(register).toHaveBeenCalledWith('/app/sw.js', { scope: '/app/' })
  })

  it.each([
    [false, true],
    [true, false],
  ])('does nothing when preview=%s and production=%s', (preview, production) => {
    const register = vi.fn()
    expect(registerServiceWorker(preview, production, '/', { register })).toBe(false)
    expect(register).not.toHaveBeenCalled()
  })

  it('does nothing without service worker support', () => {
    expect(registerServiceWorker(true, true, '/', undefined)).toBe(false)
  })
})

describe('write-sw.mjs', () => {
  let directory: string | undefined

  afterEach(async () => {
    if (directory) await rm(directory, { recursive: true, force: true })
    directory = undefined
  })

  async function buildFolder(): Promise<string> {
    directory = await mkdtemp(join(tmpdir(), 'write-sw-'))
    await mkdir(join(directory, 'assets'))
    await mkdir(join(directory, '_framework'))
    await writeFile(join(directory, 'index.html'), '<html></html>')
    await writeFile(join(directory, 'favicon.svg'), '<svg/>')
    await writeFile(join(directory, 'assets', 'app-abc.js'), 'console.log(1)')
    await writeFile(join(directory, 'assets', 'app-abc.js.br'), 'compressed')
    await writeFile(join(directory, 'assets', 'app-abc.js.gz'), 'compressed')
    await writeFile(join(directory, '_framework', 'dotnet.js'), 'runtime')
    await writeFile(
      join(directory, 'sw.js'),
      "const VERSION = 'dev'\nconst PRECACHE = []\nself.addEventListener('fetch', () => {})\n",
    )
    return directory
  }

  it('lists files under the base path, without compressed twins, the worker or the runtime', async () => {
    const dist = await buildFolder()
    expect(await listPrecache(dist, '/dealer-quote-to-order/')).toEqual([
      '/dealer-quote-to-order/',
      '/dealer-quote-to-order/assets/app-abc.js',
      '/dealer-quote-to-order/favicon.svg',
      '/dealer-quote-to-order/index.html',
    ])
  })

  it('injects the list and a version, leaving the rest of the worker alone', async () => {
    const dist = await buildFolder()
    const { version, files } = await writeServiceWorker(dist, '/base/')
    const text = await readFile(join(dist, 'sw.js'), 'utf8')
    expect(text).toContain(`const VERSION = '${version}'`)
    expect(text).toContain(`const PRECACHE = ${JSON.stringify(files)}`)
    expect(text).toContain("self.addEventListener('fetch'")
    expect(version).toMatch(/^[0-9a-f]{12}$/)
    expect(files).toContain('/base/index.html')
  })

  it('changes the version when a file changes', async () => {
    const dist = await buildFolder()
    const before = (await writeServiceWorker(dist, '/base/')).version
    await writeFile(join(dist, 'sw.js'), "const VERSION = 'dev'\nconst PRECACHE = []\n")
    await writeFile(join(dist, 'index.html'), '<html>changed</html>')
    const after = (await writeServiceWorker(dist, '/base/')).version
    expect(after).not.toBe(before)
  })

  it('refuses a worker without the lines to fill', async () => {
    const dist = await buildFolder()
    await writeFile(join(dist, 'sw.js'), 'self.skipWaiting()\n')
    await expect(writeServiceWorker(dist, '/')).rejects.toThrow(/no VERSION and PRECACHE/)
  })

  it('resolves the base path like vite.config.ts', () => {
    expect(resolveBasePath({})).toBe('/')
    expect(resolveBasePath({ VITE_BACKEND: 'local' })).toBe('/dealer-quote-to-order/')
    expect(resolveBasePath({ VITE_BACKEND: 'local', VITE_BASE_PATH: '/x/' })).toBe('/x/')
  })
})
