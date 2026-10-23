"""Import sanitized campus placements into repo fixtures (identifiers only)."""
from __future__ import annotations

import json
import re
import shutil
from collections import OrderedDict, defaultdict
from datetime import datetime, timezone
from pathlib import Path

SRC = Path(r"C:/Users/andre/AppData/Local/hermes/cache/scratch/campus-placements-sanitized.json")
REPO = Path(r"C:/Users/andre/Documents/GitHub/FindMyRA")


def main() -> None:
    raw = SRC.read_text(encoding="utf-8")
    san = json.loads(raw)
    assert set(san.keys()) <= {"source", "privacy", "buildings"}
    for building in san["buildings"]:
        assert set(building.keys()) <= {"prefix", "name", "classStanding", "placements"}
        for placement in building["placements"]:
            assert isinstance(placement, str)
            assert "@" not in placement
            assert re.fullmatch(r"[A-Z]{2}-[A-Z0-9-]+", placement), placement

    targets = [
        REPO / "docs/fixtures/campus-placements-sanitized.json",
        REPO / "backend/src/HousingApp.Application/Catalog/campus-placements-sanitized.json",
        REPO / "tests/HousingApp.Tests/Fixtures/campus-placements-sanitized.json",
        REPO / "mobile/test/fixtures/campus_placements_sanitized.json",
    ]
    for target in targets:
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(SRC, target)
        print("copied", target)

    def expand_old(fixture: dict, prefix: str, *, la: bool = False) -> set[str]:
        ids: set[str] = set()
        for rooms in fixture["floors"].values():
            for room, spaces in rooms.items():
                for space in spaces:
                    if la:
                        ids.add(f"{prefix}-{room}-{space}")
                    else:
                        ids.add(f"{prefix}-{room}{space}")
        return ids

    old_fe = json.loads(
        (REPO / "tests/HousingApp.Tests/Fixtures/fezermayer-catalog-verified.json").read_text(
            encoding="utf-8"
        )
    )
    old_dn = json.loads(
        (REPO / "tests/HousingApp.Tests/Fixtures/dorn-catalog-verified.json").read_text(
            encoding="utf-8"
        )
    )
    old_la = json.loads(
        (
            REPO / "tests/HousingApp.Tests/Fixtures/livingston-alexander-catalog-verified.json"
        ).read_text(encoding="utf-8")
    )

    # If already regenerated, prefer scratch prior snapshots when present.
    scratch_old_fe = Path(
        r"C:/Users/andre/AppData/Local/hermes/cache/scratch/fezermayer-catalog-verified.json"
    )
    scratch_old_dn = Path(
        r"C:/Users/andre/AppData/Local/hermes/cache/scratch/dorn-catalog-verified.json"
    )
    scratch_old_la = Path(
        r"C:/Users/andre/AppData/Local/hermes/cache/scratch/la-catalog-verified.json"
    )
    if scratch_old_fe.exists():
        old_fe = json.loads(scratch_old_fe.read_text(encoding="utf-8"))
    if scratch_old_dn.exists():
        old_dn = json.loads(scratch_old_dn.read_text(encoding="utf-8"))
    if scratch_old_la.exists():
        old_la = json.loads(scratch_old_la.read_text(encoding="utf-8"))

    fe_old = expand_old(old_fe, "FE")
    dn_old = expand_old(old_dn, "DN")
    la_old = expand_old(old_la, "LA", la=True)
    by_prefix = {b["prefix"]: set(b["placements"]) for b in san["buildings"]}
    fe_new, dn_new, la_new = by_prefix["FE"], by_prefix["DN"], by_prefix["LA"]

    report: list[str] = [
        "# Campus placements reconciliation report",
        "",
        f"Generated: {datetime.now(timezone.utc).strftime('%Y-%m-%dT%H:%M:%SZ')}",
        "Source artifact: `docs/fixtures/campus-placements-sanitized.json` "
        "(privacy: identifiers + legend only).",
        "",
        "## Totals",
        "",
        "| Prefix | Name | Class standing | Placements |",
        "| --- | --- | --- | ---: |",
    ]
    total = 0
    for building in san["buildings"]:
        count = len(building["placements"])
        total += count
        report.append(
            f"| {building['prefix']} | {building['name']} | "
            f"{building['classStanding']} | {count} |"
        )
    report.append(f"| | **Total unique** | | **{total}** |")
    report.extend(
        [
            "",
            "## Prior inventory reconciliation (identifier-only)",
            "",
            "| Building | Prior | New | Added | Removed |",
            "| --- | ---: | ---: | ---: | ---: |",
        ]
    )
    for label, old, new in [
        ("FE Fesermayer (was Fezermayer fixture)", fe_old, fe_new),
        ("DN Dorn", dn_old, dn_new),
        ("LA Livingston Alexander", la_old, la_new),
    ]:
        report.append(
            f"| {label} | {len(old)} | {len(new)} | {len(new - old)} | {len(old - new)} |"
        )
    report.append("")
    report.append("### FE additions (20)")
    for item in sorted(fe_new - fe_old):
        report.append(f"- `{item}`")
    report.append("")
    report.append("### FE removals")
    removals = sorted(fe_old - fe_new)
    report.append("(none)" if not removals else "\n".join(f"- `{x}`" for x in removals))
    report.append("")
    report.append("### DN delta")
    report.append(
        f"Added: {sorted(dn_new - dn_old) or '(none)'}; "
        f"Removed: {sorted(dn_old - dn_new) or '(none)'}"
    )
    report.append("")
    report.append("### LA delta")
    report.append("Added:")
    for item in sorted(la_new - la_old):
        report.append(f"- `{item}`")
    report.append("Removed:")
    for item in sorted(la_old - la_new):
        report.append(f"- `{item}`")
    report.extend(
        [
            "",
            "## Floor mapping notes",
            "",
            "- FE, DN, RC, RI, LA: floor inferred from leading digit of the numeric room "
            "(`1xx`/`2xx`/`3xx`).",
            "- BA, FA, CA, FI, EL, HE, ME, ST: workbook has **no** explicit floor labels for "
            "two-digit unit codes. Catalog uses sentinel floor code `unspecified` / display "
            "**Floor not specified**. Physical floor mapping is unresolved pending user "
            "confirmation.",
            "",
            "## Stable house codes",
            "",
        ]
    )
    for prefix, code in [
        ("FE", "fesermayer"),
        ("LA", "livingston-alexander"),
        ("DN", "dorn"),
        ("BA", "baldwin"),
        ("FA", "faulkner"),
        ("RC", "reed-coit"),
        ("RI", "rice"),
        ("CA", "cather"),
        ("FI", "fitz"),
        ("ST", "stein"),
        ("ME", "melville"),
        ("HE", "hemingway"),
        ("EL", "elliot"),
    ]:
        report.append(f"- `{prefix}` → `{code}`")
    report.append("")
    (REPO / "docs/fixtures/campus-placements-reconciliation.md").write_text(
        "\n".join(report), encoding="utf-8"
    )
    print("wrote reconciliation")

    def suite_floors(placements: list[str], prefix: str) -> OrderedDict:
        rooms: dict[str, list[str]] = defaultdict(list)
        for placement in placements:
            match = re.fullmatch(rf"{prefix}-(\d+)(.+)", placement)
            assert match, placement
            rooms[match.group(1)].append(match.group(2))
        floors: OrderedDict = OrderedDict()
        for room in sorted(rooms, key=int):
            floor = room[0]
            floors.setdefault(floor, OrderedDict())
            floors[floor][room] = rooms[room]
        return floors

    def la_floors(placements: list[str]) -> OrderedDict:
        rooms: dict[str, list[str]] = defaultdict(list)
        for placement in placements:
            match = re.fullmatch(r"LA-(\d+)-([A-Z])", placement)
            assert match, placement
            rooms[match.group(1)].append(match.group(2))
        floors: OrderedDict = OrderedDict()
        for room in sorted(rooms, key=int):
            floor = room[0]
            floors.setdefault(floor, OrderedDict())
            floors[floor][room] = rooms[room]
        return floors

    fe = next(b for b in san["buildings"] if b["prefix"] == "FE")
    dn = next(b for b in san["buildings"] if b["prefix"] == "DN")
    la = next(b for b in san["buildings"] if b["prefix"] == "LA")
    fe_floors = suite_floors(fe["placements"], "FE")
    dn_floors = suite_floors(dn["placements"], "DN")
    la_floor_map = la_floors(la["placements"])

    incomplete = []
    for rooms in la_floor_map.values():
        for room, spaces in rooms.items():
            if len(spaces) < 2:
                incomplete.append(
                    {
                        "room": room,
                        "spaces": spaces,
                        "classification": "incomplete_screenshot_evidence",
                        "note": (
                            "Opposite slot not present in sanitized placement "
                            "identifiers; not inferred."
                        ),
                    }
                )

    fez_doc = {
        "building": "Fesermayer",
        "code": "fesermayer",
        "classStanding": "Freshman",
        "floors": fe_floors,
        "roomCount": sum(len(rooms) for rooms in fe_floors.values()),
        "spaceCount": len(fe["placements"]),
        "provenance": {
            "screenshotIds": old_fe.get("provenance", {}).get("screenshotIds", []),
            "priorScreenshotSpaceCount": 124,
            "correctedSpaceCount": 144,
            "correctionSource": "campus-placements-sanitized.json",
            "identifierAdditions": sorted(fe_new - fe_old),
            "spelling": "Fesermayer (corrected from Fezermayer display label)",
            "floorAssumption": "Floor inferred from room number prefix",
        },
    }
    dorn_doc = {
        "building": "Dorn",
        "code": "dorn",
        "classStanding": "Upperclassman",
        "floors": dn_floors,
        "roomCount": sum(len(rooms) for rooms in dn_floors.values()),
        "spaceCount": len(dn["placements"]),
        "provenance": {
            "screenshotIds": old_dn.get("provenance", {}).get("screenshotIds", []),
            "correctedSpaceCount": 93,
            "correctionSource": "campus-placements-sanitized.json",
            "identifierAdditions": [],
            "identifierRemovals": [],
            "floorAssumption": "Floor inferred from room number prefix",
        },
    }
    la_doc = {
        "building": "Livingston Alexander",
        "code": "livingston-alexander",
        "classStanding": "Freshman",
        "floors": la_floor_map,
        "roomCount": sum(len(rooms) for rooms in la_floor_map.values()),
        "spaceCount": len(la["placements"]),
        "incompleteScreenshotEvidence": incomplete,
        "provenance": {
            "screenshotIds": old_la.get("provenance", {}).get("screenshotIds", []),
            "correctedSpaceCount": 176,
            "correctionSource": "campus-placements-sanitized.json",
            "identifierAdditions": sorted(la_new - la_old),
            "identifierRemovals": sorted(la_old - la_new),
            "displayName": "Livingston Alexander (sanitized legend)",
            "floorAssumption": "Floor inferred from room number prefix",
        },
    }

    def write_fixture(doc: dict, *paths: Path) -> None:
        text = json.dumps(doc, indent=2) + "\n"
        for path in paths:
            path.write_text(text, encoding="utf-8")
            print("wrote", path)

    write_fixture(
        fez_doc,
        REPO / "docs/fixtures/fezermayer-catalog-verified.json",
        REPO / "tests/HousingApp.Tests/Fixtures/fezermayer-catalog-verified.json",
        REPO / "mobile/test/fixtures/fezermayer_catalog_verified.json",
    )
    write_fixture(
        dorn_doc,
        REPO / "docs/fixtures/dorn-catalog-verified.json",
        REPO / "tests/HousingApp.Tests/Fixtures/dorn-catalog-verified.json",
        REPO / "mobile/test/fixtures/dorn_catalog_verified.json",
    )
    write_fixture(
        la_doc,
        REPO / "docs/fixtures/livingston-alexander-catalog-verified.json",
        REPO / "tests/HousingApp.Tests/Fixtures/livingston-alexander-catalog-verified.json",
        REPO / "mobile/test/fixtures/livingston_alexander_catalog_verified.json",
    )
    print(
        "counts",
        fez_doc["roomCount"],
        fez_doc["spaceCount"],
        dorn_doc["roomCount"],
        dorn_doc["spaceCount"],
        la_doc["roomCount"],
        la_doc["spaceCount"],
        "incomplete",
        len(incomplete),
    )


if __name__ == "__main__":
    main()
