# Trading partners

One profile per partner, `{id}.json`, next to its item cross-reference file. A partner is
configuration: the profile, the cross-reference and a seeded customer in `src/Domain/Seed`. Adding
one needs no code change; `dotnet run --project src/Api -- edi certify <id>` proves it.

| Field | Meaning |
|---|---|
| `customerId` | The seeded customer the partner's orders belong to |
| `interchange`, `group` | ISA and GS ids and qualifiers, both directions; `usageIndicator` is ISA15 |
| `delimiters` | What we write outbound; inbound documents declare their own in the ISA |
| `requiredSegments` | Segments an 850 must carry; a missing one rejects the transaction set on the 997 |
| `itemCrossReference` | CSV keyed on the buyer's part number (`PO1` qualifier `BP`) |
| `unitOfMeasureMap` | Partner unit code to ours. A value is either our unit code (`"CA": "CT"`, factor 1) or `{ "uom": "EA", "factor": 6 }`, where the factor is how many of our unit one partner unit holds: the quantity is multiplied by it and the PO price divided by it before the price check. Codes not listed pass through unchanged; a unit we do not sell rejects the line |
| `priceTolerancePercent`, `priceVarianceAction` | Beyond the tolerance: `accept-at-contract`, `reject-line` or `hold` |
| `withinTolerancePrice` | Inside the tolerance: `contract` (the value when the field is left out) acknowledges the contract price on the 855 as `IP`, the price the order carries and the 810 bills; `po` acknowledges the PO price as written, so the invoice differs from the 855 by the variance. `BIGBOX` says `po`, so its recorded documents stand |
| `shipNotice.gs1CompanyPrefix`, `extensionDigit` | What the Api builds SSCC-18 numbers from (synthetic prefix) |
| `invoice` | 810 terms |

The partner name, ids and prefix are synthetic. `BIGBOX` is the demo partner from the seed.
