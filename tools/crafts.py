"""Build normalized tools/data/crafts.json from TLCraftingRecipe.json and TLCookingRecipe.json."""
from __future__ import annotations

import argparse
from pathlib import Path
from table_utils import find_repo_root, load_json_if_exists, stable_int_id, write_json_table


def _extract_rows(data) -> dict:
    if isinstance(data, list) and data and isinstance(data[0], dict):
        return data[0].get("Rows", {}) or {}
    if isinstance(data, dict):
        return data.get("Rows", {}) or {}
    return {}


def build(repo_root: Path) -> int:
    table_dir = repo_root / "data" / "probe_out" / "assets" / "TL" / "Content" / "Game" / "Client" / "Table"
    records = []
    seen: set[int] = set()

    for filename, craft_type in [("TLCraftingRecipe.json", "Crafting"), ("TLCookingRecipe.json", "Cooking")]:
        rows = _extract_rows(load_json_if_exists(table_dir / filename))
        for key, val in rows.items():
            if not isinstance(val, dict):
                continue
            uid = int(val.get("UID", 0) or 0)
            cid = uid if uid > 0 else stable_int_id(f"{craft_type}:{key}")
            if cid in seen:
                continue
            seen.add(cid)
            result_item = val.get("ResultItem", "")
            if isinstance(result_item, dict):
                result_item = result_item.get("RowName", "")
            records.append({
                "craft_id": cid,
                "name_key": str(key),
                "craft_type": craft_type,
                "result_item": str(result_item or ""),
                "max_count": int(val.get("MaxCount", 1) or 1),
                "critical_rate": float(val.get("CriticalSuccessRate", 0.0) or 0.0),
                "failure_rate": float(val.get("FailureRate", 0.0) or 0.0),
            })

    records.sort(key=lambda r: r["craft_id"])
    write_json_table(repo_root / "tools" / "data" / "crafts.json", "crafts", records)
    return len(records)


def main() -> None:
    parser = argparse.ArgumentParser(description="Build tools/data/crafts.json")
    parser.add_argument("--repo-root", type=Path, default=None)
    args = parser.parse_args()
    count = build(args.repo_root or find_repo_root())
    print(f"crafts.json: {count} records")


if __name__ == "__main__":
    main()
