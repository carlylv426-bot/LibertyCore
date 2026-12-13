"""Build normalized tools/data/teleports.json from TLTeleportList.json."""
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
    src = repo_root / "data" / "probe_out" / "assets" / "TL" / "Content" / "Game" / "Client" / "Table" / "TLTeleportList.json"
    rows = _extract_rows(load_json_if_exists(src))
    records = []
    seen: set[int] = set()

    for key, val in rows.items():
        if not isinstance(val, dict):
            continue
        tid = stable_int_id(key)
        if tid in seen:
            continue
        seen.add(tid)
        pos = val.get("Position") if isinstance(val.get("Position"), dict) else {}
        records.append({
            "teleport_id": tid,
            "name_key": str(key),
            "map_id": int(val.get("MapId", 0) or 0),
            "pos_x": round(float(pos.get("X", 0.0) or 0.0), 4),
            "pos_y": round(float(pos.get("Y", 0.0) or 0.0), 4),
            "pos_z": round(float(pos.get("Z", 0.0) or 0.0), 4),
        })

    records.sort(key=lambda r: r["teleport_id"])
    write_json_table(repo_root / "tools" / "data" / "teleports.json", "teleports", records)
    return len(records)


def main() -> None:
    parser = argparse.ArgumentParser(description="Build tools/data/teleports.json")
    parser.add_argument("--repo-root", type=Path, default=None)
    args = parser.parse_args()
    count = build(args.repo_root or find_repo_root())
    print(f"teleports.json: {count} records")


if __name__ == "__main__":
    main()
