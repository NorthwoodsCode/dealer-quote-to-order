import { createApi } from '@reduxjs/toolkit/query/react'
import { backend } from '../backend'
import { createBackendBaseQuery } from '../backend/baseQuery'
import type { components } from './schema'

export type Health = components['schemas']['Health']
export type Settings = components['schemas']['Settings']
export type SessionOption = components['schemas']['SessionOption']
export type Session = components['schemas']['Session']
export type CreateSessionRequest = components['schemas']['CreateSessionRequest']
export type Problem = components['schemas']['Problem']
export type Product = components['schemas']['Product']
export type ProductPage = components['schemas']['ProductPage']
export type ProductCategory = components['schemas']['ProductCategory']
export type UnitOfMeasure = components['schemas']['UnitOfMeasure']
export type PricingLine = components['schemas']['PricingLine']
export type PricingRequest = components['schemas']['PricingRequest']
export type PriceResult = components['schemas']['PriceResult']
export type PricingResponse = components['schemas']['PricingResponse']
export type InventoryResult = components['schemas']['InventoryResult']
export type InventoryResponse = components['schemas']['InventoryResponse']
export type ConfiguratorSchema = components['schemas']['ConfiguratorSchema']
export type OptionDefinition = components['schemas']['OptionDefinition']
export type ConfigurationResult = components['schemas']['ConfigurationResult']
export type Violation = components['schemas']['Violation']
export type ConfiguredPrice = components['schemas']['ConfiguredPrice']
export type LineConfiguration = components['schemas']['LineConfiguration']
export type Cart = components['schemas']['Cart']
export type CartLine = components['schemas']['CartLine']
export type AddCartLineRequest = components['schemas']['AddCartLineRequest']
export type SubmitOrderRequest = components['schemas']['SubmitOrderRequest']
export type OrderSubmitted = components['schemas']['OrderSubmitted']
export type OrderSummary = components['schemas']['OrderSummary']
export type OrderStatus = components['schemas']['OrderStatus']
export type Order = components['schemas']['Order']
export type IntegrationLogEntry = components['schemas']['IntegrationLogEntry']
export type IntegrationOutcome = components['schemas']['IntegrationOutcome']
export type OutboxEntry = components['schemas']['OutboxEntry']
export type OutboxStatus = components['schemas']['OutboxStatus']
export type ChaosSettings = components['schemas']['ChaosSettings']
export type DemoMode = components['schemas']['DemoMode']
export type ErpOrdersSnapshot = components['schemas']['ErpOrdersSnapshot']
export type ErpConfirmedOrder = components['schemas']['ErpConfirmedOrder']
export type ResetResult = components['schemas']['ResetResult']
export type OrderShipment = components['schemas']['OrderShipment']
export type OrderInvoice = components['schemas']['OrderInvoice']
export type ShipOrderOutcome = components['schemas']['ShipOrderOutcome']
export type ShipOrderRequest = components['schemas']['ShipOrderRequest']
export type EdiPartner = components['schemas']['EdiPartner']
export type EdiFixture = components['schemas']['EdiFixture']
export type EdiPlaygroundRequest = components['schemas']['EdiPlaygroundRequest']
export type EdiPlaygroundResult = components['schemas']['EdiPlaygroundResult']
export type EdiSegment = components['schemas']['EdiSegment']
export type EdiEnvelopeValidation = components['schemas']['EdiEnvelopeValidation']
export type EdiPurchaseOrder = components['schemas']['EdiPurchaseOrder']
export type EdiMapping = components['schemas']['EdiMapping']
export type EdiMappedLine = components['schemas']['EdiMappedLine']
export type EdiLineStatus = components['schemas']['EdiLineStatus']
export type EdiDirection = components['schemas']['EdiDirection']
export type EdiDocumentType = components['schemas']['EdiDocumentType']
export type EdiDocumentStatus = components['schemas']['EdiDocumentStatus']
export type EdiDocumentSummary = components['schemas']['EdiDocumentSummary']
export type EdiDocumentDetail = components['schemas']['EdiDocumentDetail']
export type EdiVarianceRow = components['schemas']['EdiVarianceRow']
export type EdiComparison = components['schemas']['EdiComparison']
export type EdiReconciliationRow = components['schemas']['EdiReconciliationRow']
export type EdiReconciliationPartner = components['schemas']['EdiReconciliationPartner']
export type EdiReconciliation = components['schemas']['EdiReconciliation']
/** The filters of GET /api/v1/ops/edi/reconciliation. */
export interface EdiReconciliationFilter {
  partnerId?: string
  documentId?: number
}
export type EdiInboxDrop = components['schemas']['EdiInboxDrop']
export type EdiInboxDropped = components['schemas']['EdiInboxDropped']
export type AgentChannel = components['schemas']['AgentChannel']
export type AgentTool = components['schemas']['AgentTool']
export type AgentCaps = components['schemas']['AgentCaps']
export type AgentContext = components['schemas']['AgentContext']
export type AgentProductSearch = components['schemas']['AgentProductSearch']
export type AgentCartChange = components['schemas']['AgentCartChange']
export type SetCartLinesRequest = components['schemas']['SetCartLinesRequest']
export type AgentReplayStatus = components['schemas']['AgentReplayStatus']
export type AgentStatus = components['schemas']['AgentStatus']
export type AgentSettings = components['schemas']['AgentSettings']
export type AgentSettingsUpdate = components['schemas']['AgentSettingsUpdate']
export type AgentAuditOutcome = components['schemas']['AgentAuditOutcome']
export type AgentAuditEntry = components['schemas']['AgentAuditEntry']
export type DealerToken = components['schemas']['DealerToken']
export type AgentReplayTask = components['schemas']['AgentReplayTask']
export type AgentReplayStarted = components['schemas']['AgentReplayStarted']

/** The audit log filter; `limit` caps the rows the Api returns. */
export interface AgentAuditFilter {
  outcome?: AgentAuditOutcome
  tool?: AgentTool
  channel?: AgentChannel
  customerId?: string
  limit?: number
}

/** The header the storefront's WebMCP tools send so the audit log can tell the channels apart. */
const WEBMCP_CHANNEL = { 'X-Agent-Channel': 'webmcp' }

export interface EdiDocumentFilter {
  partnerId?: string
  direction?: EdiDirection
  type?: EdiDocumentType
  status?: EdiDocumentStatus
  webOrderNumber?: string
  limit?: number
}

export interface IntegrationLogFilter {
  traceId?: string
  transaction?: string
  outcome?: IntegrationOutcome
  webOrderNumber?: string
  limit?: number
}

export interface ProductSearch {
  q?: string
  category?: ProductCategory
  page?: number
  pageSize?: number
}

const baseQuery = createBackendBaseQuery(backend)

export const storefrontApi = createApi({
  reducerPath: 'storefrontApi',
  baseQuery,
  tagTypes: ['Session', 'Cart', 'Orders', 'Ops', 'Outbox', 'Chaos', 'DemoMode', 'Edi', 'Agent'],
  endpoints: (build) => ({
    getHealth: build.query<Health, void>({ query: () => 'health' }),
    getSettings: build.query<Settings, void>({ query: () => 'api/v1/settings' }),
    getSessionOptions: build.query<SessionOption[], void>({
      query: () => 'api/v1/sessions/options',
    }),
    // The contract answers 401 when nobody is signed in; the UI treats that as data null.
    getCurrentSession: build.query<Session | null, void>({
      queryFn: async (_arg, api, extraOptions) => {
        const result = await baseQuery('api/v1/sessions/current', api, extraOptions)
        if (result.error && result.error.status === 401) {
          return { data: null }
        }
        return result.error ? { error: result.error } : { data: result.data as Session }
      },
      providesTags: ['Session'],
    }),
    createSession: build.mutation<Session, CreateSessionRequest>({
      query: (body) => ({ url: 'api/v1/sessions', method: 'POST', body }),
      invalidatesTags: ['Session'],
    }),
    deleteSession: build.mutation<void, void>({
      query: () => ({ url: 'api/v1/sessions/current', method: 'DELETE' }),
      invalidatesTags: ['Session', 'Cart', 'Orders'],
    }),
    listProducts: build.query<ProductPage, ProductSearch>({
      query: ({ q, category, page, pageSize }) => ({
        url: 'api/v1/products',
        params: { q: q || undefined, category, page, pageSize },
      }),
    }),
    getProduct: build.query<Product, string>({
      query: (id) => `api/v1/products/${encodeURIComponent(id)}`,
    }),
    // Prices depend on who is signed in, so they refetch when the session changes.
    getRealTimePricing: build.query<PricingResponse, PricingRequest>({
      query: (body) => ({ url: 'api/v1/realtimepricing', method: 'POST', body }),
      providesTags: ['Session'],
    }),
    getRealTimeInventory: build.query<InventoryResponse, string[]>({
      query: (productIds) => ({
        url: 'api/v1/realtimeinventory',
        method: 'POST',
        body: { productIds },
      }),
    }),
    getConfiguratorSchema: build.query<ConfiguratorSchema, string>({
      query: (model) => `api/v1/configurator/${encodeURIComponent(model)}/schema`,
    }),
    validateConfiguration: build.query<
      ConfigurationResult,
      { model: string; selections: Record<string, string> }
    >({
      query: ({ model, selections }) => ({
        url: `api/v1/configurator/${encodeURIComponent(model)}/validate`,
        method: 'POST',
        body: { selections },
      }),
      providesTags: ['Session'],
    }),
    getCurrentCart: build.query<Cart, void>({
      query: () => 'api/v1/carts/current',
      providesTags: ['Cart'],
    }),
    addCartLine: build.mutation<CartLine, AddCartLineRequest>({
      query: (body) => ({ url: 'api/v1/carts/current/cartlines', method: 'POST', body }),
      invalidatesTags: ['Cart'],
    }),
    updateCartLine: build.mutation<CartLine, { id: string; qty: number }>({
      query: ({ id, qty }) => ({
        url: `api/v1/carts/current/cartlines/${encodeURIComponent(id)}`,
        method: 'PATCH',
        body: { qty },
      }),
      invalidatesTags: ['Cart'],
    }),
    removeCartLine: build.mutation<void, string>({
      query: (id) => ({
        url: `api/v1/carts/current/cartlines/${encodeURIComponent(id)}`,
        method: 'DELETE',
      }),
      invalidatesTags: ['Cart'],
    }),
    submitOrder: build.mutation<
      OrderSubmitted,
      { body: SubmitOrderRequest; idempotencyKey: string }
    >({
      query: ({ body, idempotencyKey }) => ({
        url: 'api/v1/orders',
        method: 'POST',
        body,
        headers: { 'Idempotency-Key': idempotencyKey },
      }),
      invalidatesTags: ['Cart', 'Orders'],
    }),
    listOrders: build.query<OrderSummary[], void>({
      query: () => 'api/v1/orders',
      providesTags: ['Orders'],
    }),
    getOrder: build.query<Order, string>({
      query: (webOrderNumber) => `api/v1/orders/${encodeURIComponent(webOrderNumber)}`,
      providesTags: ['Orders'],
    }),
    listIntegrationLog: build.query<IntegrationLogEntry[], IntegrationLogFilter>({
      query: (params) => ({ url: 'api/v1/ops/integration-log', params }),
      providesTags: ['Ops'],
    }),
    listOutbox: build.query<OutboxEntry[], { status?: OutboxStatus } | void>({
      query: (arg) => ({
        url: 'api/v1/ops/outbox',
        params: arg ? { status: arg.status } : undefined,
      }),
      providesTags: ['Outbox'],
    }),
    retryOutbox: build.mutation<OutboxEntry, number>({
      query: (id) => ({ url: `api/v1/ops/outbox/${id}/retry`, method: 'POST' }),
      invalidatesTags: ['Outbox', 'Orders', 'Ops'],
    }),
    getChaos: build.query<ChaosSettings, void>({
      query: () => 'api/v1/ops/chaos',
      providesTags: ['Chaos'],
    }),
    setChaos: build.mutation<ChaosSettings, ChaosSettings>({
      query: (body) => ({ url: 'api/v1/ops/chaos', method: 'PUT', body }),
      invalidatesTags: ['Chaos'],
    }),
    getDemoMode: build.query<DemoMode, void>({
      query: () => 'api/v1/ops/demo-mode',
      providesTags: ['DemoMode'],
    }),
    setDemoMode: build.mutation<DemoMode, DemoMode>({
      query: (body) => ({ url: 'api/v1/ops/demo-mode', method: 'PUT', body }),
      invalidatesTags: ['DemoMode'],
    }),
    listErpOrders: build.query<ErpOrdersSnapshot, void>({
      query: () => 'api/v1/ops/erp-orders',
      providesTags: ['Ops'],
    }),
    resetDemo: build.mutation<ResetResult, void>({
      query: () => ({ url: 'api/v1/ops/reset', method: 'POST' }),
      invalidatesTags: [
        'Session',
        'Cart',
        'Orders',
        'Ops',
        'Outbox',
        'Chaos',
        'DemoMode',
        'Edi',
        'Agent',
      ],
    }),
    shipErpOrder: build.mutation<ShipOrderOutcome, string>({
      query: (orderNo) => ({
        url: `api/v1/ops/erp-orders/${encodeURIComponent(orderNo)}/ship`,
        method: 'POST',
      }),
      invalidatesTags: ['Ops', 'Orders', 'Edi'],
    }),
    listEdiPartners: build.query<EdiPartner[], void>({
      query: () => 'api/v1/edi/partners',
      providesTags: ['Edi'],
    }),
    listEdiFixtures: build.query<EdiFixture[], void>({
      query: () => 'api/v1/edi/fixtures',
      providesTags: ['Edi'],
    }),
    runEdiPlayground: build.mutation<EdiPlaygroundResult, EdiPlaygroundRequest>({
      query: (body) => ({ url: 'api/v1/edi/playground', method: 'POST', body }),
    }),
    listEdiDocuments: build.query<EdiDocumentSummary[], EdiDocumentFilter>({
      query: (params) => ({ url: 'api/v1/ops/edi/documents', params }),
      providesTags: ['Edi'],
    }),
    getEdiDocument: build.query<EdiDocumentDetail, number>({
      query: (id) => `api/v1/ops/edi/documents/${id}`,
      providesTags: ['Edi'],
    }),
    getEdiVarianceReport: build.query<EdiVarianceRow[], string | void>({
      query: (partnerId) => ({
        url: 'api/v1/ops/edi/variance-report',
        params: partnerId ? { partnerId } : undefined,
      }),
      providesTags: ['Edi'],
    }),
    getEdiReconciliation: build.query<EdiReconciliation, EdiReconciliationFilter>({
      query: (params) => ({ url: 'api/v1/ops/edi/reconciliation', params }),
      providesTags: ['Edi'],
    }),
    dropEdiDocument: build.mutation<EdiInboxDropped, { partnerId: string; body: EdiInboxDrop }>({
      query: ({ partnerId, body }) => ({
        url: `api/v1/ops/edi/inbox/${encodeURIComponent(partnerId)}`,
        method: 'POST',
        body,
      }),
      invalidatesTags: ['Edi'],
    }),
    getAgentStatus: build.query<AgentStatus, void>({
      query: () => 'api/v1/agent/status',
      providesTags: ['Agent'],
    }),
    getAgentSettings: build.query<AgentSettings, void>({
      query: () => 'api/v1/ops/agent/settings',
      providesTags: ['Agent'],
    }),
    setAgentSettings: build.mutation<AgentSettings, AgentSettingsUpdate>({
      query: (body) => ({ url: 'api/v1/ops/agent/settings', method: 'PUT', body }),
      invalidatesTags: ['Agent'],
    }),
    listAgentAudit: build.query<AgentAuditEntry[], AgentAuditFilter>({
      query: (params) => ({ url: 'api/v1/ops/agent/audit', params }),
      providesTags: ['Agent'],
    }),
    listDealerTokens: build.query<DealerToken[], void>({
      query: () => 'api/v1/ops/agent/tokens',
      providesTags: ['Agent'],
    }),
    listAgentReplayTasks: build.query<AgentReplayTask[], void>({
      query: () => 'api/v1/ops/agent/replay-tasks',
      providesTags: ['Agent'],
    }),
    startAgentReplay: build.mutation<AgentReplayStarted, string>({
      query: (taskId) => ({ url: 'api/v1/ops/agent/replay', method: 'POST', body: { taskId } }),
      invalidatesTags: ['Agent'],
    }),
    // The four routes below are what the WebMCP tools call; they send the webmcp channel header.
    getAgentContext: build.query<AgentContext, void>({
      query: () => ({ url: 'api/v1/agent/context', headers: WEBMCP_CHANNEL }),
    }),
    searchAgentProducts: build.query<AgentProductSearch, { q: string; limit?: number }>({
      query: ({ q, limit }) => ({
        url: 'api/v1/agent/products',
        params: { q, limit },
        headers: WEBMCP_CHANNEL,
      }),
    }),
    getAgentCart: build.query<Cart, void>({
      query: () => ({ url: 'api/v1/agent/cart', headers: WEBMCP_CHANNEL }),
    }),
    setAgentCartLines: build.mutation<Cart, SetCartLinesRequest>({
      query: (body) => ({
        url: 'api/v1/agent/cart/lines',
        method: 'PUT',
        body,
        headers: WEBMCP_CHANNEL,
      }),
      invalidatesTags: ['Cart', 'Agent'],
    }),
  }),
})

export const {
  useGetHealthQuery,
  useGetSettingsQuery,
  useGetSessionOptionsQuery,
  useGetCurrentSessionQuery,
  useCreateSessionMutation,
  useDeleteSessionMutation,
  useListProductsQuery,
  useGetProductQuery,
  useGetRealTimePricingQuery,
  useGetRealTimeInventoryQuery,
  useGetConfiguratorSchemaQuery,
  useValidateConfigurationQuery,
  useGetCurrentCartQuery,
  useAddCartLineMutation,
  useUpdateCartLineMutation,
  useRemoveCartLineMutation,
  useSubmitOrderMutation,
  useListOrdersQuery,
  useGetOrderQuery,
  useListIntegrationLogQuery,
  useListOutboxQuery,
  useRetryOutboxMutation,
  useGetChaosQuery,
  useSetChaosMutation,
  useGetDemoModeQuery,
  useSetDemoModeMutation,
  useListErpOrdersQuery,
  useResetDemoMutation,
  useShipErpOrderMutation,
  useListEdiPartnersQuery,
  useListEdiFixturesQuery,
  useRunEdiPlaygroundMutation,
  useListEdiDocumentsQuery,
  useGetEdiDocumentQuery,
  useGetEdiVarianceReportQuery,
  useGetEdiReconciliationQuery,
  useDropEdiDocumentMutation,
  useGetAgentStatusQuery,
  useGetAgentSettingsQuery,
  useSetAgentSettingsMutation,
  useListAgentAuditQuery,
  useListDealerTokensQuery,
  useListAgentReplayTasksQuery,
  useStartAgentReplayMutation,
} = storefrontApi

/** The problem body of a failed request, when the Api answered with one. */
export function problemOf(error: unknown): Partial<Problem> | undefined {
  if (typeof error === 'object' && error !== null && 'data' in error) {
    const data = (error as { data?: unknown }).data
    if (typeof data === 'object' && data !== null) return data as Partial<Problem>
  }
  return undefined
}

/** True when no response arrived at all (offline, refused, timed out). */
export function isNetworkError(error: unknown): boolean {
  if (typeof error !== 'object' || error === null || !('status' in error)) return false
  const status = (error as { status: unknown }).status
  return status === 'FETCH_ERROR' || status === 'TIMEOUT_ERROR'
}

/** The problem's title and detail as one sentence, or the generic one when the Api sent none. */
export function problemSentence(error: unknown): string {
  const data = problemOf(error)
  if (data && typeof data.title === 'string') {
    return data.detail ? `${data.title}: ${data.detail}` : data.title
  }
  return 'The request failed. Check that the Api is running.'
}

/** One sentence for an alert: the problem's title and detail, plus the trace id if sent. */
export function describeProblem(error: unknown): string {
  const text = problemSentence(error)
  const traceId = problemOf(error)?.traceId
  return typeof traceId === 'string' ? `${text} Trace id: ${traceId}` : text
}
