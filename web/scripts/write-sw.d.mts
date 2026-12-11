/** The base path the build used. */
export function resolveBasePath(env?: Record<string, string | undefined>): string

/** Lists the files of a build that the service worker precaches, as URL paths. */
export function listPrecache(distDirectory: string, basePath: string): Promise<string[]>

/** Writes the precache list and version into the build's `sw.js`. */
export function writeServiceWorker(
  distDirectory: string,
  basePath: string,
): Promise<{ version: string; files: string[] }>
