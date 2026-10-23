# Campus placements reconciliation report

Generated: 2026-10-20T00:31:02Z
Source artifact: `docs/fixtures/campus-placements-sanitized.json` (privacy: identifiers + legend only).

## Totals

| Prefix | Name | Class standing | Placements |
| --- | --- | --- | ---: |
| BA | Baldwin | Upperclassman | 58 |
| FA | Faulkner | Upperclassman | 62 |
| RC | Reed Coit | Upperclassman | 99 |
| RI | Rice | Upperclassman | 109 |
| CA | Cather | Upperclassman | 46 |
| FI | Fitz | Upperclassman | 46 |
| ST | Stein (Townhouse) | Upperclassman | 36 |
| ME | Melville (Townhouse) | Upperclassman | 36 |
| HE | Hemingway (Townhouse) | Upperclassman | 36 |
| EL | Elliot (Townhouse) | Upperclassman | 36 |
| LA | Livingston Alexander | Freshman | 176 |
| FE | Fesermayer | Freshman | 144 |
| DN | Dorn | Upperclassman | 93 |
| | **Total unique** | | **977** |

## Prior inventory reconciliation (identifier-only)

| Building | Prior | New | Added | Removed |
| --- | ---: | ---: | ---: | ---: |
| FE Fesermayer (was Fezermayer fixture) | 124 | 144 | 20 | 0 |
| DN Dorn | 93 | 93 | 0 | 0 |
| LA Livingston Alexander | 176 | 176 | 1 | 1 |

### FE additions (20)
- `FE-101D-A`
- `FE-109D-A`
- `FE-111C-A`
- `FE-111C-B`
- `FE-201D-A`
- `FE-203D-A`
- `FE-206D-A`
- `FE-210D-A`
- `FE-212C-A`
- `FE-212C-B`
- `FE-213C-A`
- `FE-213C-B`
- `FE-301D-A`
- `FE-303D-A`
- `FE-306D-A`
- `FE-310D-A`
- `FE-312C-A`
- `FE-312C-B`
- `FE-313C-A`
- `FE-313C-B`

### FE removals
(none)

### DN delta
Added: (none); Removed: (none)

### LA delta
Added:
- `LA-154-A`
Removed:
- `LA-114-B`

## Floor mapping notes

- FE, DN, RC, RI, LA: floor inferred from leading digit of the numeric room (`1xx`/`2xx`/`3xx`). Floor dropdown required.
- BA, FA, CA, FI, EL, HE, ME, ST: workbook has **no** explicit floor labels for two-digit unit codes. Catalog is **floorless**: empty `floors`, rooms/units on the house, API accepts only absent/null `floorCode` and rejects supplied floors. No `unspecified` / **Floor not specified** sentinel in UI or storage.

## Stable house codes

- `FE` → `fesermayer`
- `LA` → `livingston-alexander`
- `DN` → `dorn`
- `BA` → `baldwin`
- `FA` → `faulkner`
- `RC` → `reed-coit`
- `RI` → `rice`
- `CA` → `cather`
- `FI` → `fitz`
- `ST` → `stein`
- `ME` → `melville`
- `HE` → `hemingway`
- `EL` → `elliot`
