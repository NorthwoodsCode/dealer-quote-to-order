import type {
  ConfigurationResult,
  EdiPlaygroundResult,
  PricingResponse,
} from '../api/storefrontApi'
import { runPlayground } from '../backend/local/edi'
import type { PreviewRuntime } from './wasm'

/** The browser global the parity test uses to reach the C# rules directly. */
export interface NorthwoodsPreview {
  /** Validates (and, with a customer, prices) an entry-door configuration. */
  validate(
    selections: Record<string, string>,
    qty?: number,
    customerId?: string | null,
  ): Promise<ConfigurationResult>
  /** Prices lines for a customer. */
  price(request: {
    customerId: string
    lines: { productId: string; uom: string; qty: number }[]
    asOf?: string
  }): Promise<PricingResponse>
  /** Parses an 850 for a bundled partner and returns the playground result with its 997 and 855. */
  edi(partnerId: string, content: string): Promise<EdiPlaygroundResult>
}

declare global {
  interface Window {
    /** Present in preview builds only; exists for the parity test. */
    northwoodsPreview?: NorthwoodsPreview
  }
}

/** Builds the global over a runtime loader. */
export function createPreviewGlobal(loadRuntime: () => Promise<PreviewRuntime>): NorthwoodsPreview {
  return {
    async validate(selections, qty = 1, customerId = null) {
      const runtime = await loadRuntime()
      return JSON.parse(
        runtime.validateConfiguration(
          JSON.stringify({
            model: 'entry-door',
            selections,
            qty,
            customerId,
            asOf: new Date().toISOString(),
          }),
        ),
      ) as ConfigurationResult
    },
    async price(request) {
      const runtime = await loadRuntime()
      return JSON.parse(
        runtime.priceLines(JSON.stringify({ asOf: new Date().toISOString(), ...request })),
      ) as PricingResponse
    },
    edi(partnerId, content) {
      return runPlayground(loadRuntime, { partnerId, content }, new Date().toISOString())
    },
  }
}
