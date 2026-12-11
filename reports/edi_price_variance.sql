-- EDI price variance report. The Api runs this file as is (SqlQueryRaw) behind
-- GET /api/v1/ops/edi/variance-report and maps the columns below by name onto
-- EdiVarianceRow; the integration tests in tests/Api.IntegrationTests/Edi pin
-- the shape. Dialect: SQLite.
--
-- Input:  @partnerId  TEXT, NULL for every partner.
--
-- Tables:
--   EdiLineVariances  one row per PO line whose price differed from the contract price
--                     (Id, DocumentId, PartnerId, PoNumber, OrderId NULL-able, LineNumber,
--                     BuyerPartNumber, ProductId, Qty, Uom, PoUnitPrice, ContractUnitPrice,
--                     VariancePercent, DollarImpact, Action, WithinTolerance, ReceivedAt);
--                     PartnerId, PoNumber and ReceivedAt are copied from the inbound 850, so
--                     EdiDocuments is not needed here.
--   Orders            the order the 850 produced, when it did (Id, WebOrderNumber, ...)
--
-- Output columns, in this order, newest received first then by line number:
--   PartnerId, PoNumber, WebOrderNumber (NULL when no order), ReceivedAt, LineNumber,
--   BuyerPartNumber, ProductId, Qty, Uom, PoUnitPrice, ContractUnitPrice, VariancePercent,
--   DollarImpact  = (PoUnitPrice - ContractUnitPrice) * Qty, signed, stored on the row,
--   Action, WithinTolerance,
--   PartnerRunningImpact = running SUM(DollarImpact) OVER (PARTITION BY PartnerId ORDER BY ReceivedAt, LineNumber),
--   PartnerTotalImpact   = SUM(DollarImpact) OVER (PARTITION BY PartnerId).
--
-- The running sum uses a ROWS frame so two lines received in the same instant are
-- accumulated one after the other instead of as one peer group. LineNumber is PO101,
-- an alphanumeric id, so lines are ordered by length first and then by text: 2 before 10.

SELECT
    v.PartnerId,
    v.PoNumber,
    o.WebOrderNumber,
    v.ReceivedAt,
    v.LineNumber,
    v.BuyerPartNumber,
    v.ProductId,
    v.Qty,
    v.Uom,
    v.PoUnitPrice,
    v.ContractUnitPrice,
    v.VariancePercent,
    v.DollarImpact,
    v.Action,
    v.WithinTolerance,
    SUM(v.DollarImpact) OVER (
        PARTITION BY v.PartnerId
        ORDER BY v.ReceivedAt, LENGTH(v.LineNumber), v.LineNumber
        ROWS UNBOUNDED PRECEDING) AS PartnerRunningImpact,
    SUM(v.DollarImpact) OVER (PARTITION BY v.PartnerId) AS PartnerTotalImpact
FROM EdiLineVariances v
LEFT JOIN Orders o ON o.Id = v.OrderId
WHERE @partnerId IS NULL OR v.PartnerId = @partnerId
ORDER BY v.ReceivedAt DESC, LENGTH(v.LineNumber), v.LineNumber;
