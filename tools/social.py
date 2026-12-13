"""Build normalized tools/data/social.json from TLGuildContractInfo.json and TLSocialMotion.json."""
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

    for key, val in _extract_rows(load_json_if_exists(table_dir / "TLSocialMotion.json")).items():
        if not isinstance(val, dict):
            continue
        uid = int(val.get("UID", 0) or 0)
        sid = uid if uid > 0 else stable_int_id(f"motion:{key}")
        if sid in seen:
            continue
        seen.add(sid)
        records.append({
            "social_id": sid,
            "name_key": str(key),
            "kind": "SocialMotion",
            "sub_type": str(val.get("SocialMotionType", "")),
            "duration_ms": int(val.get("DurationMS", 0) or 0),
            "max_members": int(val.get("MaxMember", 1) or 1),
        })

    for key, val in _extract_rows(load_json_if_exists(table_dir / "TLGuildContractInfo.json")).items():
        if not isinstance(val, dict):
            continue
        sid = stable_int_id(f"guild_contract:{key}")
        if sid in seen:
            continue
        seen.add(sid)
        records.append({
            "social_id": sid,
            "name_key": str(key),
            "kind": "GuildContract",
            "sub_type": str(val.get("ContractType", "")),
            "duration_ms": 0,
            "max_members": 0,
        })

    records.sort(key=lambda r: r["social_id"])
    write_json_table(repo_root / "tools" / "data" / "social.json", "social", records)
    return len(records)


def main() -> None:
    parser = argparse.ArgumentParser(description="Build tools/data/social.json")
    parser.add_argument("--repo-root", type=Path, default=None)
    args = parser.parse_args()
    count = build(args.repo_root or find_repo_root())
    print(f"social.json: {count} records")


if __name__ == "__main__":
    main()
