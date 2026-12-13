"""Build normalized tools/data/achievements.json from TLAchievement.json."""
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
    src = repo_root / "data" / "probe_out" / "assets" / "TL" / "Content" / "Game" / "Client" / "Table" / "TLAchievement.json"
    rows = _extract_rows(load_json_if_exists(src))
    records = []
    seen: set[int] = set()

    for key, val in rows.items():
        if not isinstance(val, dict):
            continue
        aid = stable_int_id(key)
        if aid in seen:
            continue
        seen.add(aid)
        reward = val.get("RewardTableId", "")
        if isinstance(reward, dict):
            reward = reward.get("RowName", "")
        records.append({
            "achievement_id": aid,
            "guid_hex": str(key),
            "achievement_type": str(val.get("Type", "")),
            "reward_key": str(reward or ""),
            "goal_point": int(val.get("GoalPoint", 0) or 0),
            "is_hidden": bool(val.get("IsHidden", False)),
        })

    records.sort(key=lambda r: r["achievement_id"])
    write_json_table(repo_root / "tools" / "data" / "achievements.json", "achievements", records)
    return len(records)


def main() -> None:
    parser = argparse.ArgumentParser(description="Build tools/data/achievements.json")
    parser.add_argument("--repo-root", type=Path, default=None)
    args = parser.parse_args()
    count = build(args.repo_root or find_repo_root())
    print(f"achievements.json: {count} records")


if __name__ == "__main__":
    main()
