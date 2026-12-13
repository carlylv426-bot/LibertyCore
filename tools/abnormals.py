"""Build normalized tools/data/abnormals.json from TLAbnormalState_Common.json."""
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
    src = repo_root / "data" / "probe_out" / "assets" / "TL" / "Content" / "Game" / "Client" / "Table" / "TLAbnormalState_Common.json"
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
        good_or_bad = str(val.get("GoodOrBad", ""))
        is_debuff = "Bad" in good_or_bad or "Debuff" in good_or_bad
        disables_move = bool(val.get("DisableMoveSkill", False))
        disables_attack = bool(val.get("DisableSkillMelee", False) or val.get("DisableSkillRange", False) or val.get("DisableSkillMagic", False))
        records.append({
            "abnormal_id": aid,
            "name_key": str(key),
            "good_or_bad": good_or_bad,
            "is_debuff": is_debuff,
            "stack_cap": int(val.get("StackCap", 1) or 1),
            "priority": int(val.get("PriorityInGroup", 0) or 0),
            "disables_move": disables_move,
            "disables_attack": disables_attack,
            "disables_defense": bool(val.get("DisableDefenseAction", False)),
        })
    records.sort(key=lambda r: r["abnormal_id"])
    write_json_table(repo_root / "tools" / "data" / "abnormals.json", "abnormals", records)
    return len(records)


def main() -> None:
    parser = argparse.ArgumentParser(description="Build tools/data/abnormals.json")
    parser.add_argument("--repo-root", type=Path, default=None)
    args = parser.parse_args()
    count = build(args.repo_root or find_repo_root())
    print(f"abnormals.json: {count} records")


if __name__ == "__main__":
    main()
