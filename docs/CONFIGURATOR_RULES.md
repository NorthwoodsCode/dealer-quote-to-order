# Entry Door System: configurator rules

The one table the rules are built from. `src/Domain/Configurator/EntryDoor/EntryDoorRules.cs`
holds every row and `EntryDoorModel.cs` runs them; `tests/Domain.Tests/Configurator` holds a passing and a violating case for each
excludes and requires rule and expected-value tests for each derived and adder rule. The model id
is `entry-door`; the ERP prices the base product `ENTRY-DOOR-SYS` and the Domain adds the adders.

## Options

| Option id | Values (default first) | Notes |
|---|---|---|
| `material` | steel, fiberglass | |
| `slabWidth` | 36, 30, 32, 34 | inches |
| `height` | 80, 96 | inches |
| `handing` | right, left | |
| `swing` | inswing, outswing | |
| `glass` | none, halfLite, fullLite, decorative | |
| `sidelites` | none, left, right, both | |
| `sideliteWidth` | none, 12, 14 | inches; required when sidelites are chosen |
| `transom` | no, yes | |
| `jambDepth` | 4.5625, 6.5625 | labelled 4-9/16" and 6-9/16" |
| `bore` | single, double | |
| `hingeType` | standard, spring | |
| `finish` | primed, painted, stained | |
| `brickMold` | yes, no | |
| `fireRating` | none, 20min | |

## Constants

| Constant | Value | Used by |
|---|---|---|
| `jambAllowanceIn` | 2.0 | DV-UNIT-WIDTH |
| `mullionIn` | 1.25 | DV-UNIT-WIDTH (per sidelite) |
| `thresholdIn` | 1.5 | DV-UNIT-HEIGHT |
| `headJambIn` | 0.75 | DV-UNIT-HEIGHT |
| `transomHeightIn` | 14 | DV-UNIT-HEIGHT |
| `roughOpeningMarginIn` | 0.5 | DV-ROUGH-OPENING (width and height) |

Base lead time: 10 days.

## Rules

| Rule id | Kind | Condition | Effect or message |
|---|---|---|---|
| EX-FIRE-GLASS | excludes | `fireRating=20min` with `glass` in {fullLite, decorative} | "A 20-minute fire rating cannot be combined with full-lite or decorative glass." |
| EX-STAIN-STEEL | excludes | `finish=stained` with `material=steel` | "A stained finish is only available on fiberglass." |
| EX-FIRE-SIDELITES | excludes | `fireRating=20min` with `sidelites` other than none | "Fire-rated units ship as a single door. Remove the sidelites." |
| EX-FIRE-TRANSOM | excludes | `fireRating=20min` with `transom=yes` | "Fire-rated units cannot take a transom." |
| EX-DECOR-30 | excludes | `glass=decorative` with `slabWidth=30` | "Decorative glass needs a 32-inch or wider slab." |
| RQ-FIRE-STEEL | requires | `fireRating=20min` needs `material=steel` | "A 20-minute fire rating requires a steel slab." |
| RQ-FIRE-SPRING | requires | `fireRating=20min` needs `hingeType=spring` | "A 20-minute fire rating requires spring hinges." |
| RQ-TRANSOM-80 | requires | `transom=yes` needs `height=80` | "A transom fits the 80-inch height only." |
| RQ-SIDELITE-WIDTH | requires | sidelites chosen needs a `sideliteWidth`; no sidelites needs `sideliteWidth=none` | "Choose a sidelite width." / "Sidelite width applies only when sidelites are selected." |
| RQ-SPRING-STEEL | requires | `hingeType=spring` needs `material=steel` | "Spring hinges are fitted to steel slabs only." |
| DV-UNIT-WIDTH | derived | always | `unitWidthIn = slabWidth + sideliteCount × (sideliteWidth + mullionIn) + jambAllowanceIn` |
| DV-UNIT-HEIGHT | derived | always | `unitHeightIn = height + thresholdIn + headJambIn + (transom ? transomHeightIn : 0)` |
| DV-ROUGH-OPENING | derived | always | `roughOpeningWidthIn = unitWidthIn + roughOpeningMarginIn`; `roughOpeningHeightIn = unitHeightIn + roughOpeningMarginIn` |
| AD-MATERIAL | adder | `material=fiberglass` | +180.00 |
| AD-WIDTH | adder | `slabWidth=34` | +15.00 (30, 32 and the default 36 add nothing) |
| AD-HEIGHT | adder | `height=96` | +90.00, +2 days |
| AD-GLASS | adder | `glass=halfLite` / `fullLite` / `decorative` | +95.00 / +140.00 / +260.00 and +3 days |
| AD-SIDELITES | adder | per sidelite (left or right 1, both 2) | +210.00 each; `sideliteWidth=14` adds +20.00 each |
| AD-TRANSOM | adder | `transom=yes` | +190.00, +2 days |
| AD-JAMB | adder | `jambDepth=6.5625` | +45.00 |
| AD-BORE | adder | `bore=double` | +35.00 |
| AD-HINGE | adder | `hingeType=spring` | +60.00 |
| AD-FINISH | adder | `finish=painted` / `stained` | +120.00 and +3 days / +160.00 and +5 days |
| AD-BRICKMOLD | adder | `brickMold=no` | 0.00 (brick mold is included; listed so the table is complete) |
| AD-FIRE | adder | `fireRating=20min` | +150.00, +7 days |

Derived values also include `slabSku` (the slab line of the bill of materials) and `unitLabel`
("36 x 80 steel, right-hand inswing"). Numbers are formatted with up to four decimals and no
trailing zeros.

## Bill of materials

| Part | SKU | Qty |
|---|---|---|
| Slab | `SLAB-ST-{w}-{h}` or `SLAB-FG-{w}-{h}` by material | 1 |
| Frame kit | `FRAME-4916` or `FRAME-6916` by jamb depth | 1 |
| Hinge kit | `HINGE-STD-3` or `HINGE-SPR-3` | 1 |
| Bore prep | `BORE-SGL` or `BORE-DBL` | 1 |
| Glass insert | `GLS-HALF`, `GLS-FULL` or `GLS-DECOR` when glass is chosen | 1 |
| Sidelite panel | `SIDELITE-12` or `SIDELITE-14` | sidelite count |
| Transom | `TRANSOM-14` when `transom=yes` | 1 |
| Brick mold | `BRICKMOLD-SET` when `brickMold=yes` | 1 |
| Finish kit | `FINISH-PAINT` or `FINISH-STAIN` when finish is not primed | 1 |
| Fire label kit | `FIRE-20-KIT` when `fireRating=20min` | 1 |
| Always | `WSTRIP-SET`, `SILL-ADJ` | 1 each |

Every SKU is a sellable accessory in the catalog; `SeedData.Validate` fails if one is missing.

## Price composition

`total = contractBase + Σ adders`, `contractAdjustment = contractBase − listBase`. The ERP
stand-in supplies `listBase` and `contractBase` for `ENTRY-DOOR-SYS`; the Domain supplies the
adders and never invents a base price.
