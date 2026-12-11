/** The shape of the `window.northwoodsPreview` test hook that preview builds expose. */
interface NorthwoodsPreviewHook {
  validate(selections: Record<string, unknown>, qty?: number, customerId?: string): Promise<unknown>
  price(request: unknown): Promise<unknown>
}

interface Window {
  northwoodsPreview: NorthwoodsPreviewHook
}
