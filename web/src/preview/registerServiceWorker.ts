/**
 * Registers the offline service worker. It runs only in preview builds that are served for real
 * (production builds), so the dev server and full mode never see a worker.
 * @returns True when a registration was requested.
 */
export function registerServiceWorker(
  preview: boolean,
  production: boolean,
  baseUrl: string,
  serviceWorker: Pick<ServiceWorkerContainer, 'register'> | undefined = navigator.serviceWorker,
): boolean {
  if (!preview || !production || !serviceWorker) return false
  void serviceWorker.register(`${baseUrl}sw.js`, { scope: baseUrl }).catch(() => undefined)
  return true
}
