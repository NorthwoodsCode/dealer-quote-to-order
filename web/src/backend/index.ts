import { createPreviewGlobal } from '../preview/previewGlobal'
import { loadPreviewRuntime } from '../preview/wasm'
import type { Backend } from './Backend'
import { httpBackend } from './httpBackend'
import { createLocalBackend } from './local/localBackend'

/** True when this build runs entirely in the browser (`VITE_BACKEND=local`). */
export const isPreview: boolean = import.meta.env.VITE_BACKEND === 'local'

/** The backend this build was made with. */
export const backend: Backend = isPreview
  ? createLocalBackend({ store: window.localStorage, loadRuntime: loadPreviewRuntime })
  : httpBackend

if (isPreview) {
  window.northwoodsPreview = createPreviewGlobal(loadPreviewRuntime)
}
