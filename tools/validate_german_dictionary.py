#!/usr/bin/env python3
"""Validate the shape and basic invariants of the bundled German noun dictionary."""

import json
import sys
from pathlib import Path


ALLOWED_ARTICLES = {"der", "die", "das"}
ALLOWED_LEVELS = {"A1", "A2", "B1", "B2", "C1"}
REQUIRED_FIELDS = {
    "word",
    "article",
    "plural",
    "meaningVi",
    "meaningEn",
    "example",
    "level",
}


def validate(paths: list[Path]) -> list[str]:
    errors: list[str] = []
    seen: dict[str, Path] = {}
    total = 0
    for path in paths:
        try:
            entries = json.loads(path.read_text(encoding="utf-8"))
        except (OSError, UnicodeError, json.JSONDecodeError) as error:
            errors.append(f"{path}: cannot read dictionary JSON: {error}")
            continue

        if not isinstance(entries, list):
            errors.append(f"{path}: dictionary root must be a JSON array")
            continue

        total += len(entries)
        for index, entry in enumerate(entries):
            label = f"{path.name}:entry {index + 1}"
            if not isinstance(entry, dict):
                errors.append(f"{label}: expected an object")
                continue

            missing = REQUIRED_FIELDS - entry.keys()
            extra = entry.keys() - REQUIRED_FIELDS
            if missing:
                errors.append(f"{label}: missing fields {', '.join(sorted(missing))}")
            if extra:
                errors.append(f"{label}: unexpected fields {', '.join(sorted(extra))}")
            if missing:
                continue

            word = entry["word"]
            if not isinstance(word, str) or not word.strip():
                errors.append(f"{label}: word must be a non-empty string")
                continue

            key = word.strip().casefold()
            if key in seen:
                errors.append(f"{label} ({word}): duplicate of {seen[key].name}")
            else:
                seen[key] = path

            for field in ("article", "plural", "meaningVi", "meaningEn", "example", "level"):
                if not isinstance(entry[field], str) or not entry[field].strip():
                    errors.append(f"{label} ({word}): {field} must be a non-empty string")

            article = entry["article"]
            if isinstance(article, str) and article not in ALLOWED_ARTICLES:
                errors.append(f"{label} ({word}): article must be der, die, or das")
            plural = entry["plural"]
            if isinstance(plural, str) and plural != "-" and not plural.startswith("die "):
                errors.append(f"{label} ({word}): plural must be '-' or include the plural article 'die'")
            level = entry["level"]
            if isinstance(level, str) and level not in ALLOWED_LEVELS:
                errors.append(f"{label} ({word}): level must be A1, A2, B1, B2, or C1")

    if errors:
        return errors
    print(f"Validated {total} German noun entries across {len(paths)} files.")
    return []


if __name__ == "__main__":
    root = Path(__file__).parents[1]
    dictionaries = (
        [Path(path) for path in sys.argv[1:]]
        if len(sys.argv) > 1
        else [
            root / "src/GVAKey.Core/Data/german_nouns.json",
            root / "src/GVAKey.Core/Data/german_nouns_wiktionary.json",
        ]
    )
    problems = validate(dictionaries)
    if problems:
        print("\n".join(problems), file=sys.stderr)
        sys.exit(1)
