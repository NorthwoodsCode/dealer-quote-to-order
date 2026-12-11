/** The C# exports of `Domain.Wasm`: JSON string in, JSON string out. */
export interface PreviewRuntime {
  /** Validates a configuration and, with a customer, prices it. */
  validateConfiguration(json: string): string
  /** Prices cart or catalog lines with contract prices and quantity breaks. */
  priceLines(json: string): string
  /** Reads an X12 interchange: segments, envelope validation and the first 850. */
  parseInterchange(json: string): string
  /** Parses an 850 for a partner and writes the 997 and 855 it would be answered with. */
  buildAcknowledgments(json: string): string
}

interface DotnetLoader {
  dotnet: {
    create(): Promise<{
      getAssemblyExports(assemblyName: string): Promise<unknown>
      getConfig(): { mainAssemblyName: string }
    }>
  }
}

type ExportFunction = (json: string) => string

/** Imports a module by URL; replaced in tests. */
export type ModuleImporter = (url: string) => Promise<unknown>

const EXPORT_NAMES = [
  'ValidateConfiguration',
  'PriceLines',
  'ParseInterchange',
  'BuildAcknowledgments',
] as const

function isFunctionTable(value: unknown): value is Record<string, ExportFunction> {
  return (
    typeof value === 'object' &&
    value !== null &&
    EXPORT_NAMES.every((name) => typeof (value as Record<string, unknown>)[name] === 'function')
  )
}

/** Finds the object holding both exports; the namespace around it is the C# project's business. */
function findExports(node: unknown, depth = 0): Record<string, ExportFunction> | undefined {
  if (isFunctionTable(node)) return node
  if (typeof node !== 'object' || node === null || depth > 4) return undefined
  for (const child of Object.values(node)) {
    const found = findExports(child, depth + 1)
    if (found) return found
  }
  return undefined
}

/**
 * Makes a loader for the published runtime. The loader imports `dotnet.js` from the
 * `_framework` folder next to the app, starts the runtime once, and answers the same promise
 * to every later caller.
 * @param baseUrl The Vite base path, such as `/dealer-quote-to-order/`.
 * @param importModule How to import a module by URL.
 */
export function createRuntimeLoader(
  baseUrl: string,
  importModule: ModuleImporter,
): () => Promise<PreviewRuntime> {
  let pending: Promise<PreviewRuntime> | undefined
  return () => {
    pending ??= (async () => {
      const loader = (await importModule(`${baseUrl}_framework/dotnet.js`)) as DotnetLoader
      const { getAssemblyExports, getConfig } = await loader.dotnet.create()
      const exports = findExports(await getAssemblyExports(getConfig().mainAssemblyName))
      if (!exports) throw new Error(`The runtime does not export ${EXPORT_NAMES.join(', ')}.`)
      return {
        validateConfiguration: (json) => exports.ValidateConfiguration(json),
        priceLines: (json) => exports.PriceLines(json),
        parseInterchange: (json) => exports.ParseInterchange(json),
        buildAcknowledgments: (json) => exports.BuildAcknowledgments(json),
      }
    })()
    // A failed start must not be remembered: the next call (for example back online) retries.
    pending.catch(() => {
      pending = undefined
    })
    return pending
  }
}

/** Loads the runtime from this app's own `_framework` folder. */
export const loadPreviewRuntime: () => Promise<PreviewRuntime> = createRuntimeLoader(
  import.meta.env.BASE_URL,
  (url) => import(/* @vite-ignore */ url),
)
